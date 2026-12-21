using MailArchiver.Attributes;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Smtp;
using MailArchiver.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace MailArchiver.Controllers
{
    [AdminRequired]
    public class SmtpIngestController : Controller
    {
        private readonly MailArchiverDbContext _db;
        private readonly SmtpIngestStatus _status;
        private readonly SmtpIngestOptions _options;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly ILogger<SmtpIngestController> _logger;

        public SmtpIngestController(
            MailArchiverDbContext db,
            SmtpIngestStatus status,
            IOptions<SmtpIngestOptions> options,
            IStringLocalizer<SharedResource> localizer,
            ILogger<SmtpIngestController> logger)
        {
            _db = db;
            _status = status;
            _options = options.Value;
            _localizer = localizer;
            _logger = logger;
        }

        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var mappings = await _db.SmtpRecipientMappings
                .AsNoTracking()
                .OrderBy(m => m.Pattern)
                .ToListAsync(ct);

            var deliveries = await _db.SmtpDeliveries
                .AsNoTracking()
                .OrderByDescending(d => d.ReceivedAt)
                .ThenByDescending(d => d.Id)
                .Take(100)
                .ToListAsync(ct);

            var accountIds = mappings
                .Where(m => m.MailAccountId.HasValue)
                .Select(m => m.MailAccountId!.Value)
                .Concat(deliveries.Where(d => d.MailAccountId.HasValue).Select(d => d.MailAccountId!.Value))
                .Distinct()
                .ToList();

            var accountNames = await _db.MailAccounts
                .AsNoTracking()
                .Where(a => accountIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, a => a.EmailAddress, ct);

            var ownerIds = mappings
                .Where(m => m.OwnerUserId.HasValue)
                .Select(m => m.OwnerUserId!.Value)
                .Distinct()
                .ToList();

            var ownerNames = await _db.Users
                .AsNoTracking()
                .Where(u => ownerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username, ct);

            var model = new SmtpIngestIndexViewModel
            {
                Enabled = _options.Enabled,
                Endpoints = _options.Endpoints,
                Status = Snapshot(),
                Mappings = mappings,
                Deliveries = deliveries,
                AccountNames = accountNames,
                OwnerNames = ownerNames
            };
            return View(model);
        }

        public async Task<IActionResult> Create(CancellationToken ct)
        {
            var model = await BuildEditModelAsync(new SmtpMappingEditViewModel(), ct);
            return View("Edit", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SmtpMappingEditViewModel model, CancellationToken ct)
        {
            var mapping = new SmtpRecipientMapping();
            if (!await ApplyAsync(mapping, model, ct))
            {
                return View("Edit", await BuildEditModelAsync(model, ct));
            }

            _db.SmtpRecipientMappings.Add(mapping);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("SMTP ingest mapping created: {Pattern} ({Kind})", mapping.Pattern, mapping.Kind);
            TempData["SuccessMessage"] = _localizer["SmtpIngestSaved"].Value;
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id, CancellationToken ct)
        {
            var mapping = await _db.SmtpRecipientMappings
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id, ct);
            if (mapping == null)
            {
                return NotFound();
            }

            var model = new SmtpMappingEditViewModel
            {
                Id = mapping.Id,
                Pattern = mapping.Pattern,
                Kind = mapping.Kind,
                MailAccountId = mapping.MailAccountId,
                OwnerUserId = mapping.OwnerUserId,
                IsEnabled = mapping.IsEnabled
            };
            return View(await BuildEditModelAsync(model, ct));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, SmtpMappingEditViewModel model, CancellationToken ct)
        {
            var mapping = await _db.SmtpRecipientMappings.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (mapping == null)
            {
                return NotFound();
            }

            model.Id = id;
            if (!await ApplyAsync(mapping, model, ct))
            {
                return View("Edit", await BuildEditModelAsync(model, ct));
            }

            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("SMTP ingest mapping updated: {Pattern} ({Kind})", mapping.Pattern, mapping.Kind);
            TempData["SuccessMessage"] = _localizer["SmtpIngestSaved"].Value;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var mapping = await _db.SmtpRecipientMappings.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (mapping == null)
            {
                return NotFound();
            }

            _db.SmtpRecipientMappings.Remove(mapping);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("SMTP ingest mapping deleted: {Pattern}", mapping.Pattern);
            TempData["SuccessMessage"] = _localizer["SmtpIngestDeleted"].Value;
            return RedirectToAction(nameof(Index));
        }

        private SmtpIngestStatusSnapshot Snapshot() => new()
        {
            IsRunning = _status.IsRunning,
            Endpoints = _status.Endpoints.ToList(),
            Accepted = _status.Accepted,
            Stored = _status.Stored,
            Duplicate = _status.Duplicate,
            Unmapped = _status.Unmapped,
            Failed = _status.Failed,
            LastReceivedAt = _status.LastReceivedAt,
            LastError = _status.LastError,
            LastErrorAt = _status.LastErrorAt
        };

        private async Task<SmtpMappingEditViewModel> BuildEditModelAsync(
            SmtpMappingEditViewModel model, CancellationToken ct)
        {
            model.Accounts = await _db.MailAccounts
                .AsNoTracking()
                .OrderBy(a => a.Name)
                .Select(a => new SelectListItem($"{a.Name} ({a.EmailAddress})", a.Id.ToString()))
                .ToListAsync(ct);

            model.Users = await _db.Users
                .AsNoTracking()
                .OrderBy(u => u.Username)
                .Select(u => new SelectListItem(u.Username, u.Id.ToString()))
                .ToListAsync(ct);

            return model;
        }

        private async Task<bool> ApplyAsync(
            SmtpRecipientMapping mapping, SmtpMappingEditViewModel model, CancellationToken ct)
        {
            var pattern = SmtpAddressNormalizer.NormalizePattern(model.Pattern);
            if (pattern == null)
            {
                ModelState.AddModelError(nameof(model.Pattern), _localizer["SmtpIngestPatternInvalid"].Value);
            }
            else if (await _db.SmtpRecipientMappings.AnyAsync(
                         m => m.Pattern == pattern && m.Id != mapping.Id, ct))
            {
                ModelState.AddModelError(nameof(model.Pattern), _localizer["SmtpIngestPatternExists"].Value);
            }

            var isDomainPattern = pattern?.StartsWith('@') == true;
            switch (model.Kind)
            {
                case SmtpMappingKind.Account:
                    if (model.MailAccountId == null
                        || !await _db.MailAccounts.AnyAsync(a => a.Id == model.MailAccountId.Value, ct))
                    {
                        ModelState.AddModelError(
                            nameof(model.MailAccountId), _localizer["SmtpIngestAccountRequired"].Value);
                    }
                    model.OwnerUserId = null;
                    break;

                case SmtpMappingKind.AutoProvision:
                    if (!isDomainPattern)
                    {
                        ModelState.AddModelError(
                            nameof(model.Pattern), _localizer["SmtpIngestAutoProvisionDomainOnly"].Value);
                    }
                    model.MailAccountId = null;
                    if (model.OwnerUserId.HasValue
                        && !await _db.Users.AnyAsync(u => u.Id == model.OwnerUserId.Value, ct))
                    {
                        ModelState.AddModelError(
                            nameof(model.OwnerUserId), _localizer["SmtpIngestOwnerInvalid"].Value);
                    }
                    break;

                case SmtpMappingKind.HeaderRouting:
                    if (isDomainPattern)
                    {
                        ModelState.AddModelError(
                            nameof(model.Pattern), _localizer["SmtpIngestHeaderRoutingExactOnly"].Value);
                    }
                    model.OwnerUserId = null;
                    if (model.MailAccountId.HasValue
                        && !await _db.MailAccounts.AnyAsync(a => a.Id == model.MailAccountId.Value, ct))
                    {
                        ModelState.AddModelError(
                            nameof(model.MailAccountId), _localizer["SmtpIngestAccountRequired"].Value);
                    }
                    break;
            }

            if (!ModelState.IsValid)
            {
                return false;
            }

            mapping.Pattern = pattern!;
            mapping.Kind = model.Kind;
            mapping.MailAccountId = model.MailAccountId;
            mapping.OwnerUserId = model.OwnerUserId;
            mapping.IsEnabled = model.IsEnabled;
            return true;
        }
    }
}
