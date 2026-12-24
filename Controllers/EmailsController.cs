using MailArchiver.Attributes;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.ViewModels;
using MailArchiver.Services;
using MailArchiver.Services.Providers;
using MailArchiver.Services.Shared;
using MailArchiver.Services.EInvoicing;
using MailArchiver.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Web;
using Microsoft.Extensions.Localization;
using Ganss.Xss;

namespace MailArchiver.Controllers
{
    [UserAccessRequired]
    public class EmailsController : Controller
    {
        private readonly MailArchiverDbContext _context;
        private readonly MailArchiver.Services.Core.EmailCoreService _emailCoreService;
        private readonly MailArchiver.Services.Factories.ProviderEmailServiceFactory _providerFactory;
        private readonly IGraphEmailService _graphEmailService;
        private readonly ILogger<EmailsController> _logger;
        private readonly IBatchRestoreService? _batchRestoreService;
        private readonly BatchRestoreOptions _batchOptions;
        private readonly ISyncJobService? _syncJobService;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly IExportService? _exportService;
        private readonly ISelectedEmailsExportService? _selectedEmailsExportService;
        private readonly SelectionOptions _selectionOptions;
        private readonly IAccessLogService? _accessLogService;
        private readonly IServiceScopeFactory? _serviceScopeFactory;
        private readonly MailArchiver.Services.IAuthenticationService? _authService;
        private readonly IEmailDeletionService? _emailDeletionService;
        private readonly ViewOptions _viewOptions;
        private readonly DeletionPolicyOptions _deletionPolicy;
        private readonly RawMessageOptions _rawMessageOptions;
        private readonly IRawMessageStore? _rawMessageStore;

        public EmailsController(
            MailArchiverDbContext context,
            MailArchiver.Services.Core.EmailCoreService emailCoreService,
            MailArchiver.Services.Factories.ProviderEmailServiceFactory providerFactory,
            IGraphEmailService graphEmailService,
            ILogger<EmailsController> logger,
            IOptions<BatchRestoreOptions> batchOptions,
            IOptions<SelectionOptions> selectionOptions,
            IOptions<ViewOptions> viewOptions,
            IOptions<DeletionPolicyOptions> deletionPolicy,
            IStringLocalizer<SharedResource> localizer,
            IBatchRestoreService? batchRestoreService = null,
            ISyncJobService? syncJobService = null,
            IExportService? exportService = null,
            ISelectedEmailsExportService? selectedEmailsExportService = null,
            IAccessLogService? accessLogService = null,
            IServiceScopeFactory? serviceScopeFactory = null,
            MailArchiver.Services.IAuthenticationService? authService = null,
            IEmailDeletionService? emailDeletionService = null,
            IOptions<RawMessageOptions>? rawMessageOptions = null,
            IRawMessageStore? rawMessageStore = null)

        {
            _context = context;
            _emailCoreService = emailCoreService;
            _providerFactory = providerFactory;
            _graphEmailService = graphEmailService;
            _logger = logger;
            _batchRestoreService = batchRestoreService;
            _syncJobService = syncJobService;
            _batchOptions = batchOptions.Value;
            _selectionOptions = selectionOptions.Value;
            _viewOptions = viewOptions.Value;
            _deletionPolicy = deletionPolicy.Value;
            _localizer = localizer;
            _exportService = exportService;
            _selectedEmailsExportService = selectedEmailsExportService;
            _accessLogService = accessLogService;
            _serviceScopeFactory = serviceScopeFactory;
            _authService = authService;
            _emailDeletionService = emailDeletionService;
            _rawMessageOptions = rawMessageOptions?.Value ?? new RawMessageOptions();
            _rawMessageStore = rawMessageStore;
        }

        // GET: Emails
        public async Task<IActionResult> Index(SearchViewModel model)
        {
            // Standardwerte für die Suche
            if (model == null)
            {
                model = new SearchViewModel();
            }
            if (model.PageNumber <= 0) model.PageNumber = 1;

            
            // Validate and set page size to allowed values
            var allowedPageSizes = new[] { 20, 50, 75, 100, 150 };
            if (!allowedPageSizes.Contains(model.PageSize))
            {
                model.PageSize = 20; // Default to 20 if invalid value
            }

            // Ensure DirectionOptions are localized if model was created by the binder (parameterless ctor)
            if (model.DirectionOptions == null || model.DirectionOptions.Count < 3)
            {
                model.DirectionOptions = new List<SelectListItem>
                {
                    new SelectListItem { Text = _localizer["All"], Value = "" },
                    new SelectListItem { Text = _localizer["Incoming"], Value = "false" },
                    new SelectListItem { Text = _localizer["Outgoing"], Value = "true" }
                };
            }
            else
            {
                // Refresh texts for localization
                model.DirectionOptions[0].Text = _localizer["All"];
                model.DirectionOptions[1].Text = _localizer["Incoming"];
                model.DirectionOptions[2].Text = _localizer["Outgoing"];
            }

            // Get current user's allowed accounts
            var allowedAccountIds = await GetAllowedAccountIdsAsync();

            // Konten für die Dropdown-Liste laden (nur erlaubte Konten für Nicht-Admins)
            var accountsQuery = _context.MailAccounts.AsQueryable();
            if (allowedAccountIds != null)
            {
                if (allowedAccountIds.Any())
                {
                    accountsQuery = accountsQuery.Where(a => allowedAccountIds.Contains(a.Id));
                }
                else
                {
                    // User has no access to any accounts, return empty list
                    accountsQuery = accountsQuery.Where(a => false);
                }
            }
            var accounts = await accountsQuery.OrderBy(a => a.Name).ToListAsync();
            
            model.AccountOptions = new List<SelectListItem>
            {
                new SelectListItem { Text = _localizer["AllAccounts"].Value, Value = "" }
            };
            model.AccountOptions.AddRange(accounts.Select(a =>
                new SelectListItem
                {
                    Text = $"{a.Name} ({a.EmailAddress})",
                    Value = a.Id.ToString(),
                    Selected = model.SelectedAccountId == a.Id
                }));

            // Folder options - only show if an account is selected
            model.FolderOptions = new List<SelectListItem>
            {
                new SelectListItem { Text = _localizer["AllFolders"], Value = "" }
            };
            
            if (model.SelectedAccountId.HasValue)
            {
                // Get distinct folders for the selected account from archived emails
                var distinctFolders = await _context.ArchivedEmails
                    .Where(e => e.MailAccountId == model.SelectedAccountId.Value)
                    .Select(e => e.FolderName)
                    .Distinct()
                    .Where(f => !string.IsNullOrEmpty(f))
                    .OrderBy(f => f)
                    .ToListAsync();
                
                model.FolderOptions.AddRange(distinctFolders.Select(f =>
                    new SelectListItem
                    {
                        Text = f,
                        Value = f,
                        Selected = model.SelectedFolder == f
                    }));
            }

            // Load folder tree for the selected account (or all accounts if none selected)
            model.FolderTree = await _emailCoreService.GetFolderTreeAsync(model.SelectedAccountId, allowedAccountIds);

            // For non-admin users, we need to ensure they only see emails from their assigned accounts
            // If they haven't selected a specific account, we still need to filter by their allowed accounts
            int? accountIdForSearch = model.SelectedAccountId;

            async Task<(List<ArchivedEmail> Emails, int TotalCount)> SearchPageAsync(int pageNumber)
            {
                return await _emailCoreService.SearchEmailsAsync(
                    model.SearchTerm,
                    model.FromDate,
                    model.ToDate,
                    accountIdForSearch,
                    model.SelectedFolder,
                    model.IsOutgoing,
                    (pageNumber - 1) * model.PageSize,
                    model.PageSize,
                    allowedAccountIds,
                    model.SortBy ?? "SentDate",
                    model.SortOrder ?? "desc");
            }

            // Suche durchführen
            var (emails, totalCount) = await SearchPageAsync(model.PageNumber);

            model.SearchResults = emails;
            model.TotalResults = totalCount;

            // A page number past the end (typed into the jump box, or a stale link after
            // the archive changed) would render an empty list although results exist.
            // Land on the last page instead.
            var lastPage = Math.Max(1, (int)Math.Ceiling(totalCount / (double)model.PageSize));
            if (totalCount > 0 && model.PageNumber > lastPage)
            {
                model.PageNumber = lastPage;
                (emails, totalCount) = await SearchPageAsync(lastPage);
                model.SearchResults = emails;
                model.TotalResults = totalCount;
            }

            // Store search state for return navigation, after the page number has been
            // clamped, so "back to the list" does not return to an empty page.
            StoreSearchState(model);

                    // Log the search action
                    if (_accessLogService != null && _serviceScopeFactory != null)
                    {
                        // Capture the current username before starting the background task
                        var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                        
                        if (!string.IsNullOrEmpty(currentUsername))
                        {
                            // Create a separate scope for logging to avoid DbContext concurrency issues
                            _ = Task.Run(async () =>
                            {
                                try
                                {
                                    using var scope = _serviceScopeFactory.CreateScope();
                                    var accessLogService = scope.ServiceProvider.GetRequiredService<IAccessLogService>();
                                    
                                    var searchParams = new List<string>();
                                    if (!string.IsNullOrEmpty(model.SearchTerm))
                                        searchParams.Add($"term:{model.SearchTerm}");
                                    if (model.FromDate.HasValue)
                                        searchParams.Add($"from:{model.FromDate.Value:yyyy-MM-dd}");
                                    if (model.ToDate.HasValue)
                                        searchParams.Add($"to:{model.ToDate.Value:yyyy-MM-dd}");
                                    if (model.SelectedAccountId.HasValue)
                                        searchParams.Add($"account:{model.SelectedAccountId}");
                                    if (!string.IsNullOrEmpty(model.SelectedFolder))
                                        searchParams.Add($"folder:{model.SelectedFolder}");
                                    if (model.IsOutgoing.HasValue)
                                        searchParams.Add($"direction:{(model.IsOutgoing.Value ? "out" : "in")}");
                                    
                                    var searchParamsString = string.Join(", ", searchParams);
                                    
                                    await accessLogService.LogAccessAsync(currentUsername, AccessLogType.Search, 
                                        searchParameters: searchParamsString.Length > 255 ? searchParamsString.Substring(0, 255) : searchParamsString);
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, "Error logging search action");
                                }
                            });
                        }
                    }

            // Log the state of ShowSelectionControls for debugging
            _logger.LogInformation("Selection mode is {SelectionMode}", model.ShowSelectionControls ? "enabled" : "disabled");

            // Batch-Optionen für die View verfügbar machen
            ViewBag.AsyncThreshold = _batchOptions.AsyncThreshold;
            ViewBag.MaxSyncEmails = _batchOptions.MaxSyncEmails;
            ViewBag.MaxAsyncEmails = _batchOptions.MaxAsyncEmails;
            
            // Selection-Optionen für die View verfügbar machen
            ViewBag.MaxSelectableEmails = _selectionOptions.MaxSelectableEmails;
            ViewBag.MaxBulkDeleteEmails = _deletionPolicy.MaxBulkDeleteEmails;

            // Aktive Jobs für die View
            if (_batchRestoreService != null)
            {
                var activeJobs = _batchRestoreService.GetActiveJobs();
                ViewBag.ActiveJobsCount = activeJobs.Count;
            }

            return View(model);
        }

        // GET: Emails/SelectAllMatchingIds
        // IDs of every email matching the current search, for "select all matching" in
        // selection mode. Capped at Selection:MaxSelectableEmails, the same limit the page
        // enforces when selecting by hand.
        [HttpGet]
        public async Task<JsonResult> SelectAllMatchingIds(SearchViewModel model)
        {
            model ??= new SearchViewModel();
            var allowedAccountIds = await GetAllowedAccountIdsAsync();

            var (ids, totalCount) = await _emailCoreService.SearchEmailIdsAsync(
                model.SearchTerm,
                model.FromDate,
                model.ToDate,
                model.SelectedAccountId,
                model.SelectedFolder,
                model.IsOutgoing,
                _selectionOptions.MaxSelectableEmails,
                allowedAccountIds,
                model.SortBy ?? "SentDate",
                model.SortOrder ?? "desc");

            return Json(new { ids, totalCount, truncated = totalCount > ids.Count });
        }

        /// <summary>
        /// Account IDs the current user may see, or null for admins (no restriction).
        /// An empty list means the user may see no emails at all.
        /// </summary>
        private async Task<List<int>?> GetAllowedAccountIdsAsync()
        {
            // Admins are unrestricted. A user we cannot resolve gets an empty list,
            // not null: null would silently widen the query to the whole archive.
            if (_authService == null || _authService.IsCurrentUserAdmin(HttpContext))
                return null;

            var userService = HttpContext.RequestServices.GetService<IUserService>();
            var username = _authService.GetCurrentUserDisplayName(HttpContext);
            if (userService == null || string.IsNullOrEmpty(username))
                return new List<int>();

            var user = await userService.GetUserByUsernameAsync(username);
            if (user == null)
            {
                _logger.LogWarning("User {Username} not found in database", username);
                return new List<int>();
            }

            var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
            var allowedAccountIds = userAccounts.Select(a => a.Id).ToList();

            _logger.LogInformation("User {Username} has access to {Count} accounts: {AccountIds}",
                username, allowedAccountIds.Count, string.Join(", ", allowedAccountIds));

            return allowedAccountIds;
        }

        /// <summary>
        /// True when the email belongs to an account the caller may access. Admins keep
        /// unrestricted access. Every copy/restore path must check the SOURCE email with
        /// this, not only the target account: without it a restricted user can restore any
        /// archived email into a mailbox they control.
        /// </summary>
        private async Task<bool> CanAccessEmailAsync(int emailId, List<int>? allowedAccountIds)
        {
            if (allowedAccountIds == null)
                return true;

            return await _context.ArchivedEmails
                .AnyAsync(e => e.Id == emailId && allowedAccountIds.Contains(e.MailAccountId));
        }

        /// <summary>
        /// Restricts a set of email ids to those in accounts the caller may access. Admins
        /// keep every id; an empty result means none of the requested ids is accessible.
        /// </summary>
        private async Task<List<int>> FilterAccessibleEmailIdsAsync(List<int> emailIds, List<int>? allowedAccountIds)
        {
            if (allowedAccountIds == null || emailIds.Count == 0)
                return emailIds;

            return await _context.ArchivedEmails
                .Where(e => emailIds.Contains(e.Id) && allowedAccountIds.Contains(e.MailAccountId))
                .Select(e => e.Id)
                .ToListAsync();
        }

        // GET: Emails/Details/5
        [EmailAccessRequired]
        public async Task<IActionResult> Details(int id, string? returnUrl = null)
        {
            _logger.LogInformation("User requesting details for email ID: {EmailId}", id);
            
            var email = await _context.ArchivedEmails
                .Include(e => e.MailAccount)
                .Include(e => e.Attachments)
                    .ThenInclude(a => a.AttachmentContent)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (email == null)
            {
                _logger.LogWarning("Email with ID {EmailId} not found", id);
                return View("Details404");
            }

            _logger.LogInformation("Found email with ID {EmailId} from account {AccountId}", 
                id, email.MailAccountId);


            // Use original body if available (preserves null bytes and truncation), with fallback to untruncated and regular body
            // Priority: OriginalBody (bytes with nulls/truncation) > BodyUntruncated (legacy) > Body
            var htmlBodyToDisplay = email.OriginalBodyHtml != null
                ? System.Text.Encoding.UTF8.GetString(email.OriginalBodyHtml)
                : (!string.IsNullOrEmpty(email.BodyUntruncatedHtml) 
                    ? email.BodyUntruncatedHtml 
                    : email.HtmlBody);
            
            var textBodyToDisplay = email.OriginalBodyText != null
                ? System.Text.Encoding.UTF8.GetString(email.OriginalBodyText)
                : (!string.IsNullOrEmpty(email.BodyUntruncatedText) 
                    ? email.BodyUntruncatedText 
                    : email.Body);

            var model = new EmailDetailViewModel
            {
                Email = email,
                AccountName = email.MailAccount?.Name ?? "Unknown account",
                HasRawMessage = _rawMessageStore != null
                    ? await _rawMessageStore.ExistsAsync(id)
                    : await _context.RawMessages.AnyAsync(r => r.ArchivedEmailId == id),
                RawMessagesEnabled = _rawMessageOptions.Enabled,
                FormattedHtmlBody = !string.IsNullOrEmpty(htmlBodyToDisplay) 
                    ? ResolveInlineImagesInHtml(SanitizeHtml(htmlBodyToDisplay, _viewOptions.BlockExternalResources), email.Attachments) 
                    : string.Empty,
                PlainTextBody = textBodyToDisplay ?? string.Empty,
                DefaultToPlainText = _viewOptions.DefaultToPlainText,
                BlockExternalResources = _viewOptions.BlockExternalResources,
                HasHtmlBody = !string.IsNullOrEmpty(htmlBodyToDisplay),
                HasPlainTextBody = !string.IsNullOrEmpty(textBodyToDisplay),
            };

            foreach (var attachment in email.Attachments)
            {
                if (!XRechnungDetector.LooksLikeXml(attachment.FileName, attachment.ContentType))
                    continue;

                var content = attachment.Content;
                if (content.Length == 0 || content.Length > XRechnungDetector.MaxBytes)
                    continue;

                if (XRechnungDetector.Detect(content) != null)
                    model.XRechnungAttachmentIds.Add(attachment.Id);
            }

            // Store return URL in ViewBag
            ViewBag.ReturnUrl = returnUrl ?? Url.Action("Index");

            // Log the email open action
            if (_accessLogService != null && _serviceScopeFactory != null)
            {
                // Capture the current username before starting the background task
                var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    // Create a separate scope for logging to avoid DbContext concurrency issues
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            using var scope = _serviceScopeFactory.CreateScope();
                            var accessLogService = scope.ServiceProvider.GetRequiredService<IAccessLogService>();
                            
                            await accessLogService.LogAccessAsync(currentUsername, AccessLogType.Open, 
                                emailId: email.Id, 
                                emailSubject: email.Subject.Length > 255 ? email.Subject.Substring(0, 255) : email.Subject,
                                emailFrom: email.From.Length > 255 ? email.From.Substring(0, 255) : email.From);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error logging email open action");
                        }
                    });
                }
            }

            return View(model);
        }

        // Helper method to store search state in session
        private void StoreSearchState(SearchViewModel searchModel)
        {
            try
            {
                var searchState = new
                {
                    SearchTerm = searchModel.SearchTerm,
                    FromDate = searchModel.FromDate?.ToString("yyyy-MM-dd"),
                    ToDate = searchModel.ToDate?.ToString("yyyy-MM-dd"),
                    SelectedAccountId = searchModel.SelectedAccountId,
                    SelectedFolder = searchModel.SelectedFolder,
                    IsOutgoing = searchModel.IsOutgoing,
                    PageNumber = searchModel.PageNumber,
                    PageSize = searchModel.PageSize,
                    SortBy = searchModel.SortBy,
                    SortOrder = searchModel.SortOrder,
                    ShowSelectionControls = searchModel.ShowSelectionControls
                };

                HttpContext.Session.SetString("LastSearchState",
                    System.Text.Json.JsonSerializer.Serialize(searchState));

                _logger.LogDebug("Stored search state in session");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to store search state in session");
            }
        }

        // Helper method to restore search state from session
        private string? GetStoredReturnUrl()
        {
            try
            {
                var searchStateJson = HttpContext.Session.GetString("LastSearchState");
                if (string.IsNullOrEmpty(searchStateJson))
                    return null;

                var searchState = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(searchStateJson) ?? new();

                var queryParams = new List<string>();

                foreach (var kvp in searchState)
                {
                    if (kvp.Value != null && !string.IsNullOrEmpty(kvp.Value.ToString()))
                    {
                        queryParams.Add($"{kvp.Key}={Uri.EscapeDataString(kvp.Value.ToString() ?? string.Empty)}");
                    }
                }

                if (queryParams.Any())
                {
                    return Url.Action("Index") + "?" + string.Join("&", queryParams);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to restore search state from session");
            }

            return Url.Action("Index");
        }

        // GET: Emails/Attachment/5/1
        [EmailAccessRequired]
        public async Task<IActionResult> Attachment(int emailId, int attachmentId)
        {
            var attachment = await _context.EmailAttachments
                .Include(a => a.ArchivedEmail)
                .Include(a => a.AttachmentContent)
                .FirstOrDefaultAsync(a => a.Id == attachmentId && a.ArchivedEmailId == emailId);

            if (attachment == null)
            {
                _logger.LogWarning("Attachment with ID {AttachmentId} for email {EmailId} not found", attachmentId, emailId);
                return View("Details404");
            }

            return File(attachment.Content, attachment.ContentType, attachment.FileName);
        }

        // GET: Emails/AttachmentPreview/5/1
        [EmailAccessRequired]
        public async Task<IActionResult> AttachmentPreview(int emailId, int attachmentId)
        {
            var attachment = await _context.EmailAttachments
                .Include(a => a.ArchivedEmail)
                .Include(a => a.AttachmentContent)
                .FirstOrDefaultAsync(a => a.Id == attachmentId && a.ArchivedEmailId == emailId);

            if (attachment == null)
            {
                _logger.LogWarning("Attachment with ID {AttachmentId} for email {EmailId} not found", attachmentId, emailId);
                return View("Details404");
            }

            // For PDF files, we need to ensure they can be displayed inline
            if (attachment.ContentType == "application/pdf")
            {
                // Add headers to ensure PDF can be displayed inline
                Response.Headers["Content-Disposition"] = "inline";
                Response.Headers["X-Content-Type-Options"] = "nosniff";
            }

            // Videos are streamed by the browser, which requests byte ranges for playback
            // and seeking. Without range support some browsers refuse to play the file at all.
            var videoContentType = MailContentHelper.GetInlineVideoContentType(attachment.ContentType, attachment.FileName);
            if (videoContentType != null)
            {
                Response.Headers["Content-Disposition"] = "inline";
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                return File(attachment.Content, videoContentType, enableRangeProcessing: true);
            }

            // SECURITY: the fallback serves the stored bytes with the stored ContentType. A
            // text/html or image/svg+xml attachment would then render as a document in the
            // application's origin and run its script (stored XSS), so those scriptable types
            // are forced to download instead. Every remaining type still gets nosniff and a
            // script-less CSP as defense in depth.
            if (MailContentHelper.IsScriptableDocumentContentType(attachment.ContentType))
            {
                Response.Headers["Content-Disposition"] = "attachment";
            }
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'none'; style-src 'unsafe-inline';";

            // Return the attachment content without forcing download
            return File(attachment.Content, attachment.ContentType);
        }

        // GET: Emails/AttachmentCalendarPreview/5/1
        [EmailAccessRequired]
        public async Task<IActionResult> AttachmentCalendarPreview(int emailId, int attachmentId)
        {
            var attachment = await _context.EmailAttachments
                .Include(a => a.ArchivedEmail)
                .Include(a => a.AttachmentContent)
                .FirstOrDefaultAsync(a => a.Id == attachmentId && a.ArchivedEmailId == emailId);

            if (attachment == null)
            {
                _logger.LogWarning("Attachment with ID {AttachmentId} for email {EmailId} not found", attachmentId, emailId);
                return View("Details404");
            }

            var ct = (attachment.ContentType ?? string.Empty).ToLowerInvariant();
            var isIcs = ct.StartsWith("text/calendar", StringComparison.OrdinalIgnoreCase)
                        || ct.StartsWith("application/ics", StringComparison.OrdinalIgnoreCase)
                        || (attachment.FileName?.EndsWith(".ics", StringComparison.OrdinalIgnoreCase) ?? false);
            if (!isIcs)
            {
                return NotFound();
            }

            string icsContent;
            try
            {
                icsContent = System.Text.Encoding.UTF8.GetString(attachment.Content);
            }
            catch
            {
                return Content("<div class=\"alert alert-warning m-3\">Unable to decode calendar content.</div>", "text/html");
            }

            var evt = MailArchiver.Services.Shared.CalendarContentHelper.ParseICalEvent(icsContent);
            if (evt == null)
            {
                return Content("<div class=\"alert alert-warning m-3\">" + EscapeHtml(_localizer["FileTypeCannotBePreviewed"].Value) + "</div>", "text/html");
            }

            var labels = new Dictionary<string, string>
            {
                { "MeetingInvitation", _localizer["MeetingInvitation"].Value },
                { "MeetingStart", _localizer["MeetingStart"].Value },
                { "MeetingEnd", _localizer["MeetingEnd"].Value },
                { "MeetingLocation", _localizer["MeetingLocation"].Value },
                { "MeetingOrganizer", _localizer["MeetingOrganizer"].Value },
                { "MeetingAttendees", _localizer["MeetingAttendees"].Value },
                { "MeetingDescription", _localizer["MeetingDescription"].Value }
            };

            var html = RenderCalendarCard(evt, labels);
            return Content(html, "text/html");
        }

        private static string RenderCalendarCard(
            MailArchiver.Services.Shared.CalendarContentHelper.CalendarEvent evt,
            IReadOnlyDictionary<string, string> labels)
        {
            string L(string key, string fallback) =>
                labels.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : fallback;

            var sb = new System.Text.StringBuilder();
            sb.Append("<div class=\"calendar-preview-card\">");

            // Header: icon + title + badge, all left-aligned
            sb.Append("<div class=\"d-flex align-items-start mb-4\">");
            sb.Append("<div class=\"calendar-preview-icon rounded-3 me-3 d-flex align-items-center justify-content-center flex-shrink-0\">");
            sb.Append("<i class=\"bi bi-calendar-event\"></i>");
            sb.Append("</div>");
            sb.Append("<div class=\"flex-grow-1 min-width-0\">");
            sb.Append("<span class=\"badge bg-primary mb-1\">").Append(EscapeHtml(L("MeetingInvitation", "Meeting Invitation"))).Append("</span>");
            if (!string.IsNullOrEmpty(evt.Summary))
            {
                sb.Append("<h4 class=\"mb-0 text-break\">").Append(EscapeHtml(evt.Summary)).Append("</h4>");
            }
            sb.Append("</div>");
            sb.Append("</div>");

            // Metadata: time and location
            if (!string.IsNullOrEmpty(evt.DtStart) || !string.IsNullOrEmpty(evt.DtEnd) || !string.IsNullOrEmpty(evt.Location))
            {
                sb.Append("<div class=\"calendar-preview-meta\">");

                if (!string.IsNullOrEmpty(evt.DtStart) || !string.IsNullOrEmpty(evt.DtEnd))
                {
                    sb.Append("<div class=\"d-flex align-items-start\">");
                    sb.Append("<div class=\"calendar-preview-meta-icon\"><i class=\"bi bi-clock\"></i></div>");
                    sb.Append("<div>");
                    if (!string.IsNullOrEmpty(evt.DtStart))
                    {
                        sb.Append("<span>").Append(EscapeHtml(evt.DtStart)).Append("</span>");
                    }
                    if (!string.IsNullOrEmpty(evt.DtStart) && !string.IsNullOrEmpty(evt.DtEnd))
                    {
                        sb.Append("<span class=\"text-muted mx-1\">–</span>");
                    }
                    if (!string.IsNullOrEmpty(evt.DtEnd))
                    {
                        sb.Append("<span>").Append(EscapeHtml(evt.DtEnd)).Append("</span>");
                    }
                    sb.Append("</div>");
                    sb.Append("</div>");
                }

                if (!string.IsNullOrEmpty(evt.Location))
                {
                    sb.Append("<div class=\"d-flex align-items-start\">");
                    sb.Append("<div class=\"calendar-preview-meta-icon\"><i class=\"bi bi-geo-alt\"></i></div>");
                    sb.Append("<div class=\"text-break\">").Append(EscapeHtml(evt.Location)).Append("</div>");
                    sb.Append("</div>");
                }

                sb.Append("</div>");
            }

            // People: organizer first, then attendees as compact chips
            if (!string.IsNullOrEmpty(evt.Organizer) || evt.Attendees.Count > 0)
            {
                sb.Append("<div class=\"calendar-preview-people\">");
                sb.Append("<div class=\"calendar-preview-section-label\">").Append(EscapeHtml(L("MeetingAttendees", "Attendees"))).Append("</div>");
                sb.Append("<div class=\"d-flex flex-wrap gap-2\">");

                if (!string.IsNullOrEmpty(evt.Organizer))
                {
                    sb.Append("<div class=\"calendar-preview-chip\">");
                    sb.Append("<i class=\"bi bi-person-badge me-1\"></i>");
                    sb.Append("<span class=\"text-break\">").Append(EscapeHtml(evt.Organizer)).Append("</span>");
                    sb.Append("<span class=\"badge bg-secondary ms-1\">").Append(EscapeHtml(L("MeetingOrganizer", "Organizer"))).Append("</span>");
                    sb.Append("</div>");
                }

                foreach (var attendee in evt.Attendees)
                {
                    sb.Append("<div class=\"calendar-preview-chip\">");
                    sb.Append("<i class=\"bi bi-person me-1\"></i>");
                    sb.Append("<span class=\"text-break\">").Append(EscapeHtml(attendee)).Append("</span>");
                    sb.Append("</div>");
                }

                sb.Append("</div>");
                sb.Append("</div>");
            }

            // Description
            if (!string.IsNullOrEmpty(evt.Description))
            {
                sb.Append("<div class=\"calendar-preview-description\">");
                sb.Append("<div class=\"calendar-preview-section-label\">").Append(EscapeHtml(L("MeetingDescription", "Description"))).Append("</div>");
                sb.Append("<div class=\"calendar-preview-description-text\">").Append(EscapeHtml(evt.Description)).Append("</div>");
                sb.Append("</div>");
            }

            sb.Append("</div>");
            return sb.ToString();
        }

        private static string EscapeHtml(string? text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return System.Web.HttpUtility.HtmlEncode(text);
        }

        // GET: Emails/DownloadAllAttachments/5
        [EmailAccessRequired]
        public async Task<IActionResult> DownloadAllAttachments(int id)
        {
            var email = await _context.ArchivedEmails
                .Include(e => e.MailAccount)
                .Include(e => e.Attachments)
                    .ThenInclude(a => a.AttachmentContent)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (email == null)
            {
                _logger.LogWarning("Email with ID {EmailId} not found", id);
                return View("Details404");
            }

            // Check if email has attachments
            if (!email.Attachments.Any())
            {
                TempData["ErrorMessage"] = "This email has no attachments.";
                return RedirectToAction(nameof(Details), new { id });
            }

            // Create a ZIP file containing all attachments
            using (var memoryStream = new MemoryStream())
            {
                using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                {
                    foreach (var attachment in email.Attachments)
                    {
                        var entry = archive.CreateEntry(attachment.FileName, CompressionLevel.Optimal);
                        using (var entryStream = entry.Open())
                        {
                            entryStream.Write(attachment.Content, 0, attachment.Content.Length);
                        }
                    }
                }

                var zipBytes = memoryStream.ToArray();
                var fileName = $"attachments-{email.Id}-{DateTime.Now:yyyyMMdd-HHmmss}.zip";

                Response.Headers["Content-Disposition"] = $"attachment; filename=\"{fileName}\"";
                return File(zipBytes, "application/zip", fileName);
            }
        }

        // GET: Emails/Export/5
        [EmailAccessRequired]
        public async Task<IActionResult> Export(int id, ExportFormat format = ExportFormat.Eml)
        {
            var email = await _context.ArchivedEmails
                .Include(e => e.MailAccount)
                .Include(e => e.Attachments)
                    .ThenInclude(a => a.AttachmentContent)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (email == null)
            {
                _logger.LogWarning("Email with ID {EmailId} not found", id);
                return View("Details404");
            }

            // Get current user's allowed accounts for filtering
            List<int>? allowedAccountIds = null;
            var authService = HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
            var userService = HttpContext.RequestServices.GetService<IUserService>();
            
            if (authService != null && userService != null && !authService.IsCurrentUserAdmin(HttpContext))
            {
                var username = authService.GetCurrentUserDisplayName(HttpContext);
                var user = await userService.GetUserByUsernameAsync(username);
                if (user != null)
                {
                    var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
                    allowedAccountIds = userAccounts.Select(a => a.Id).ToList();
                }
            }

            // Check if user has access to this email's account
            if (allowedAccountIds != null && !allowedAccountIds.Contains(email.MailAccountId))
            {
                TempData["ErrorMessage"] = "You do not have access to this email.";
                return RedirectToAction("Index");
            }

            try
            {
                var exportParams = new ExportViewModel
                {
                    Format = format,
                    EmailId = id
                };

                var result = await _emailCoreService.ExportEmailAsync(exportParams, allowedAccountIds);

                string contentType;
                string fileName;

                switch (format)
                {
                    case ExportFormat.Eml:
                        contentType = "message/rfc822";
                        // The suffix tells the recipient which of the two forms they got: the
                        // stored original, or a reconstruction that no longer carries a valid
                        // DKIM signature.
                        fileName = result.IsOriginal
                            ? $"email-{id}-original-{DateTime.Now:yyyyMMdd-HHmmss}.eml"
                            : $"email-{id}-{DateTime.Now:yyyyMMdd-HHmmss}.eml";
                        break;
                    default:
                        contentType = "application/octet-stream";
                        fileName = $"email-{id}.bin";
                        break;
                }

                if (result.IsOriginal)
                {
                    Response.Headers["X-Raw-Message-Sha256"] = result.Sha256;
                    Response.Headers["X-Raw-Message-Source"] = result.Source;
                    Response.Headers["X-Raw-Message-Storage"] = result.StorageType;
                }
                else
                {
                    Response.Headers["X-Raw-Message-Reconstructed"] = "true";
                }

                Response.Headers["Content-Disposition"] = $"attachment; filename=\"{fileName}\"";
                return File(result.Bytes, contentType, fileName);
            }
            catch (RawMessageIntegrityException ex)
            {
                // The stored original no longer matches the checksum taken at archive time.
                // Serving the reconstruction instead would hide that the archive was altered.
                _logger.LogError(ex, "Export of email {EmailId} refused: stored original failed its checksum", id);
                TempData["ErrorMessage"] = $"Export failed: the stored original of this email does not match its recorded checksum. {ex.Message}";
                return RedirectToAction("Details", new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting email {EmailId} as {Format}", id, format);
                TempData["ErrorMessage"] = $"Export failed: {ex.Message}";
                return RedirectToAction("Details", new { id });
            }
            finally
            {
                // Log the email export action
                if (_accessLogService != null && _serviceScopeFactory != null)
                {
                    // Capture the current username before starting the background task
                    var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                    
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        // Create a separate scope for logging to avoid DbContext concurrency issues
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                using var scope = _serviceScopeFactory.CreateScope();
                                var accessLogService = scope.ServiceProvider.GetRequiredService<IAccessLogService>();
                                
                                // Create a new context for this scope to avoid concurrency issues
                                using var newContext = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
                                var email = await newContext.ArchivedEmails.FindAsync(id);
                                if (email != null)
                                {
                                    await accessLogService.LogAccessAsync(currentUsername, AccessLogType.Download, 
                                        emailId: email.Id, 
                                        emailSubject: email.Subject.Length > 255 ? email.Subject.Substring(0, 255) : email.Subject,
                                        emailFrom: email.From.Length > 255 ? email.From.Substring(0, 255) : email.From);
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error logging email export action");
                            }
                        });
                    }
                }
            }
        }

        // GET: Emails/Restore/5
        [HttpGet]
        [EmailAccessRequired]
        public async Task<IActionResult> Restore(int id, string? returnUrl = null)
        {
            var email = await _context.ArchivedEmails
                .Include(e => e.MailAccount)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (email == null)
            {
                _logger.LogWarning("Email with ID {EmailId} not found", id);
                return View("Details404");
            }

            // Get current user's allowed accounts
            List<int>? allowedAccountIds = null;
            var authService = HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
            var userService = HttpContext.RequestServices.GetService<IUserService>();
            
            if (authService != null && userService != null && !authService.IsCurrentUserAdmin(HttpContext))
            {
                var username = authService.GetCurrentUserDisplayName(HttpContext);
                var user = await userService.GetUserByUsernameAsync(username);
                if (user != null)
                {
                    var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
                    allowedAccountIds = userAccounts.Select(a => a.Id).ToList();
                }
            }

            // Liste aller aktiven E-Mail-Konten abrufen (ohne IMPORT-Konten)
            IQueryable<MailAccount> accountsQuery = _context.MailAccounts
                .Where(a => a.IsEnabled && a.Provider != ProviderType.IMPORT)
                .OrderBy(a => a.Name);
            
            // Filter by allowed accounts for non-admin users
            if (allowedAccountIds != null)
            {
                if (allowedAccountIds.Any())
                {
                    accountsQuery = accountsQuery.Where(a => allowedAccountIds.Contains(a.Id));
                }
                else
                {
                    // User has no access to any accounts, return empty list
                    accountsQuery = accountsQuery.Where(a => false);
                }
            }
            
            var accounts = await accountsQuery.ToListAsync();

            var model = new EmailRestoreViewModel
            {
                EmailId = email.Id,
                ReturnUrl = IsLocalUrl(returnUrl) ? returnUrl! : string.Empty,
                EmailSubject = email.Subject,
                EmailDate = email.SentDate,
                EmailSender = email.From,
                AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})"
                }).ToList()
            };

            // Preselect the source account as the target when it is a valid restore target
            // (enabled, non-IMPORT and within the user's allowed accounts)
            var sourceAccountValid = accounts.Any(a => a.Id == email.MailAccountId);
            if (sourceAccountValid)
            {
                model.TargetAccountId = email.MailAccountId;
                var sourceItem = model.AvailableAccounts.First(a => a.Value == email.MailAccountId.ToString());
                sourceItem.Selected = true;

                var folders = await LoadFoldersForAccountAsync(email.MailAccountId);
                model.AvailableFolders = folders.Select(f => new SelectListItem
                {
                    Value = f,
                    Text = f
                }).ToList();

                // Preselect the source folder if present in the target, otherwise INBOX
                var preselectedFolderItem = !string.IsNullOrEmpty(email.FolderName)
                    ? model.AvailableFolders.FirstOrDefault(f => string.Equals(f.Value, email.FolderName, StringComparison.OrdinalIgnoreCase))
                    : null;
                if (preselectedFolderItem != null)
                {
                    preselectedFolderItem.Selected = true;
                    model.TargetFolder = preselectedFolderItem.Value;
                }
                else
                {
                    var inbox = model.AvailableFolders.FirstOrDefault(f => f.Value.ToUpper() == "INBOX");
                    if (inbox != null)
                    {
                        inbox.Selected = true;
                        model.TargetFolder = inbox.Value;
                    }
                }
            }
            // If there's only one account, select it by default and load its folders
            else if (model.AvailableAccounts.Count == 1)
            {
                model.TargetAccountId = int.Parse(model.AvailableAccounts[0].Value);
                model.AvailableAccounts[0].Selected = true;
                var folders = await LoadFoldersForAccountAsync(model.TargetAccountId);
                model.AvailableFolders = folders.Select(f => new SelectListItem
                {
                    Value = f,
                    Text = f
                }).ToList();
                // Select INBOX by default if available
                var inbox = model.AvailableFolders.FirstOrDefault(f => f.Value.ToUpper() == "INBOX");
                if (inbox != null)
                {
                    inbox.Selected = true;
                    model.TargetFolder = inbox.Value;
                }
            }

            return View(model);
        }

        // POST: Emails/Restore
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restore(EmailRestoreViewModel model)
        {
            _logger.LogInformation("Restore POST method called with Email ID: {EmailId}, Target Account ID: {AccountId}, Target Folder: {Folder}",
                model.EmailId, model.TargetAccountId, model.TargetFolder);

            // Ignore validation errors for the display-only fields
            if (ModelState.ContainsKey("EmailSender"))
                ModelState.Remove("EmailSender");
            if (ModelState.ContainsKey("EmailSubject"))
                ModelState.Remove("EmailSubject");

            // Accounts the caller may use. Null means admin (no restriction), an empty
            // list means the caller may access no account at all.
            var allowedAccountIds = await GetAllowedAccountIdsAsync();

            // Check if user is allowed to access the target account
            if (allowedAccountIds != null && !allowedAccountIds.Contains(model.TargetAccountId))
            {
                _logger.LogWarning("User {Username} attempted to restore email to account {AccountId} which they don't have access to", 
                    _authService?.GetCurrentUserDisplayName(HttpContext), model.TargetAccountId);
                TempData["ErrorMessage"] = "You do not have access to the selected account.";
                return RedirectToAction(nameof(Details), new { id = model.EmailId });
            }

            // SECURITY: the SOURCE email must also be in scope. Checking only the target
            // account let a restricted user copy any archived email into a mailbox they
            // control, which is a full archive exfiltration path (IDOR).
            if (!await CanAccessEmailAsync(model.EmailId, allowedAccountIds))
            {
                _logger.LogWarning("User {Username} attempted to restore email {EmailId} from an account they don't have access to",
                    _authService?.GetCurrentUserDisplayName(HttpContext), model.EmailId);
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Model validation failed for email restoration");
                foreach (var modelState in ModelState.Values)
                {
                    foreach (var error in modelState.Errors)
                    {
                        _logger.LogWarning("Validation error: {ErrorMessage}", error.ErrorMessage);
                    }
                }

                // Reload account list if validation fails
                var accounts = await _context.MailAccounts
                    .Where(a => a.IsEnabled)
                    .OrderBy(a => a.Name)
                    .ToListAsync();

                model.AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})",
                    Selected = a.Id == model.TargetAccountId
                }).ToList();

                // Reload folders for the selected account
                if (model.TargetAccountId > 0)
                {
                    var targetAccount = await _context.MailAccounts.FindAsync(model.TargetAccountId);
                    List<string> folders;
                    
                    if (targetAccount?.Provider == ProviderType.M365)
                    {
                        folders = await _graphEmailService.GetMailFoldersAsync(targetAccount);
                    }
                    else
                    {
                        var provider = await _providerFactory.GetServiceForAccountAsync(model.TargetAccountId);
                        folders = await provider.GetMailFoldersAsync(model.TargetAccountId);
                    }
                    
                    model.AvailableFolders = folders.Select(f => new SelectListItem
                    {
                        Value = f,
                        Text = f,
                        Selected = f == model.TargetFolder
                    }).ToList();
                }

                // Reload email details if needed
                var email = await _context.ArchivedEmails.FindAsync(model.EmailId);
                if (email != null)
                {
                    model.EmailSubject = email.Subject;
                    model.EmailSender = email.From;
                    model.EmailDate = email.SentDate;
                }

                return View(model);
            }

            try
            {
                _logger.LogInformation("Attempting to restore email {EmailId} to folder '{Folder}' of account {AccountId}",
                    model.EmailId, model.TargetFolder, model.TargetAccountId);

                // Get target account to check provider type
                var targetAccount = await _context.MailAccounts.FindAsync(model.TargetAccountId);
                bool result;

                // Route to appropriate service based on provider type
                if (targetAccount?.Provider == ProviderType.M365)
                {
                    _logger.LogInformation("Using Graph API service for M365 account {AccountId}", model.TargetAccountId);
                    var email = await _context.ArchivedEmails
                        .Include(e => e.Attachments)
                            .ThenInclude(a => a.AttachmentContent)
                        .FirstOrDefaultAsync(e => e.Id == model.EmailId);
                    
                    if (email == null)
                    {
                        _logger.LogError("Email with ID {EmailId} not found", model.EmailId);
                        TempData["ErrorMessage"] = "The email could not be found.";
                        return RedirectToAction(nameof(Details), new { id = model.EmailId });
                    }
                    
                    result = await _graphEmailService.RestoreEmailToFolderAsync(email, targetAccount, model.TargetFolder, model.PreserveFolderStructure);
                }
                else
                {
                    var restoreProvider = await _providerFactory.GetServiceForAccountAsync(model.TargetAccountId);
                    result = await restoreProvider.RestoreEmailToFolderAsync(
                        model.EmailId,
                        model.TargetAccountId,
                        model.TargetFolder,
                        model.PreserveFolderStructure);
                }

                if (result)
                {
                    _logger.LogInformation("Email restoration successful");
                    TempData["SuccessMessage"] = "The email has been successfully copied to the specified folder.";
                    
                    // Log the email restore action
                    if (_accessLogService != null && _serviceScopeFactory != null)
                    {
                        // Capture the current username before starting the background task
                        var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                        
                        if (!string.IsNullOrEmpty(currentUsername))
                        {
                            // Create a separate scope for logging to avoid DbContext concurrency issues
                            _ = Task.Run(async () =>
                            {
                                try
                                {
                                    using var scope = _serviceScopeFactory.CreateScope();
                                    var accessLogService = scope.ServiceProvider.GetRequiredService<IAccessLogService>();
                                    
                                    // Create a new context for this scope to avoid concurrency issues
                                    using var newContext = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
                                    var email = await newContext.ArchivedEmails.FindAsync(model.EmailId);
                                    if (email != null)
                                    {
                                        await accessLogService.LogAccessAsync(currentUsername, AccessLogType.Restore, 
                                            emailId: email.Id, 
                                            emailSubject: email.Subject.Length > 255 ? email.Subject.Substring(0, 255) : email.Subject,
                                            emailFrom: email.From.Length > 255 ? email.From.Substring(0, 255) : email.From,
                                            mailAccountId: model.TargetAccountId);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, "Error logging email restore action");
                                }
                            });
                        }
                    }
                    
                    return RedirectAfterRestore(model);
                }
                else
                {
                    _logger.LogWarning("Email restoration failed, but no exception was thrown");
                    TempData["ErrorMessage"] = "The email could not be copied to the specified folder. Please check the logs.";
                    return RedirectAfterRestore(model);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception occurred during email restoration");
                TempData["ErrorMessage"] = $"An error occurred: {ex.Message}";
                return RedirectAfterRestore(model);
            }
        }

        /// <summary>
        /// Redirects back to the view the user came from (e.g. the filtered list) when a valid
        /// local return URL was supplied, otherwise falls back to the email details page.
        /// </summary>
        private IActionResult RedirectAfterRestore(EmailRestoreViewModel model)
        {
            if (IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction(nameof(Details), new { id = model.EmailId });
        }

        private bool IsLocalUrl(string? url)
        {
            return !string.IsNullOrWhiteSpace(url) && Url.IsLocalUrl(url);
        }

        /// <summary>
        /// Redirects to returnUrl only when it is a local URL; otherwise falls back to
        /// the given local fallback URL. Prevents open redirects via returnUrl.
        /// </summary>
        private IActionResult SafeRedirect(string? returnUrl, string fallbackUrl)
        {
            if (IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl!);
            }

            return Redirect(fallbackUrl);
        }

        // POST: Emails/BatchRestoreStart - Startet Batch-Operation
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BatchRestoreStart(List<int> ids, string? returnUrl = null)
        {
            if (ids == null || !ids.Any())
            {
                TempData["ErrorMessage"] = "No emails selected for batch operation.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            // SECURITY: the ids come straight from the request. Restrict them to the
            // caller's account scope before they reach the session or a background job.
            var allowedAccountIds = await GetAllowedAccountIdsAsync();
            ids = await FilterAccessibleEmailIdsAsync(ids, allowedAccountIds);
            if (!ids.Any())
            {
                _logger.LogWarning("User {Username} attempted a batch restore of emails outside their account scope",
                    _authService?.GetCurrentUserDisplayName(HttpContext));
                TempData["ErrorMessage"] = "You do not have access to any of the selected emails.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            _logger.LogInformation("BatchRestoreStart called with {Count} emails. Thresholds: Async={AsyncThreshold}, MaxSync={MaxSync}, MaxAsync={MaxAsync}",
                ids.Count, _batchOptions.AsyncThreshold, _batchOptions.MaxSyncEmails, _batchOptions.MaxAsyncEmails);

            // Prüfe absolute Limits
            if (ids.Count > _batchOptions.MaxAsyncEmails)
            {
                TempData["ErrorMessage"] = $"Too many emails selected ({ids.Count:N0}). Maximum allowed is {_batchOptions.MaxAsyncEmails:N0} emails per operation.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            // Entscheide basierend auf konfigurierten Schwellenwerten
            var useBackgroundJob = ShouldUseBackgroundJob(ids.Count);

            if (useBackgroundJob)
            {
                _logger.LogInformation("Using background job for {Count} emails (threshold: {Threshold})",
                    ids.Count, _batchOptions.AsyncThreshold);
                return await StartAsyncBatchRestore(ids, returnUrl);
            }

            // Direkte Verarbeitung über Session
            _logger.LogInformation("Using direct processing for {Count} emails (threshold: {Threshold})",
                ids.Count, _batchOptions.AsyncThreshold);

            try
            {
                // Fresh user selection: clear any leftover preserve-folder default from a prior "copy all" flow
                HttpContext.Session.Remove("BatchRestorePreserveFolders");
                HttpContext.Session.SetString("BatchRestoreIds", string.Join(",", ids));
                HttpContext.Session.SetString("BatchRestoreReturnUrl", returnUrl ?? "");
                return RedirectToAction("BatchRestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to store {Count} email IDs in session", ids.Count);

                // Fallback zu Background Job wenn Session fehlschlägt
                if (_batchRestoreService != null && ids.Count <= _batchOptions.MaxAsyncEmails)
                {
                    _logger.LogWarning("Session storage failed, falling back to background job");
                    return await StartAsyncBatchRestore(ids, returnUrl);
                }
                else
                {
                    TempData["ErrorMessage"] = $"Too many emails selected for direct processing ({ids.Count:N0}). Maximum for direct processing is {_batchOptions.MaxSyncEmails:N0} emails.";
                    return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
                }
            }
        }

        private bool ShouldUseBackgroundJob(int emailCount)
        {
            // Background Job wenn:
            // 1. Service verfügbar ist UND
            // 2. Anzahl über AsyncThreshold liegt UND
            // 3. Anzahl unter MaxAsyncEmails liegt
            if (_batchRestoreService == null)
            {
                _logger.LogDebug("Background service not available, using direct processing");
                return false;
            }

            if (emailCount > _batchOptions.AsyncThreshold)
            {
                _logger.LogDebug("Email count {Count} exceeds async threshold {Threshold}, using background job",
                    emailCount, _batchOptions.AsyncThreshold);
                return true;
            }

            _logger.LogDebug("Email count {Count} below async threshold {Threshold}, using direct processing",
                emailCount, _batchOptions.AsyncThreshold);
            return false;
        }

        private async Task<List<string>> LoadFoldersForAccountAsync(int accountId)
        {
            try
            {
                var targetAccount = await _context.MailAccounts.FindAsync(accountId);
                if (targetAccount == null)
                {
                    return new List<string> { "INBOX" };
                }

                List<string> folders;
                if (targetAccount.Provider == ProviderType.M365)
                {
                    folders = await _graphEmailService.GetMailFoldersAsync(targetAccount);
                }
                else if (targetAccount.Provider == ProviderType.IMAP)
                {
                    var provider = await _providerFactory.GetServiceForAccountAsync(accountId);
                    folders = await provider.GetMailFoldersAsync(accountId);
                }
                else
                {
                    return new List<string> { "INBOX" };
                }

                if (folders == null || !folders.Any())
                {
                    return new List<string> { "INBOX" };
                }
                return folders;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while loading folders for account {AccountId}", accountId);
                return new List<string> { "INBOX" };
            }
        }

        // GET: Emails/BatchRestore - Zeigt das Form an
        [HttpGet]
        public async Task<IActionResult> BatchRestore()
        {
            var idsString = HttpContext.Session.GetString("BatchRestoreIds");
            var returnUrl = HttpContext.Session.GetString("BatchRestoreReturnUrl");

            if (string.IsNullOrEmpty(idsString))
            {
                TempData["ErrorMessage"] = "No emails selected for batch operation.";
                return RedirectToAction("Index");
            }

            var ids = idsString.Split(',').Select(int.Parse).ToList();

            // Preserve-folder-structure default (set by the "copy all emails of an account" flow)
            var preserveFoldersStr = HttpContext.Session.GetString("BatchRestorePreserveFolders");
            var preserveFolderStructureDefault = string.Equals(preserveFoldersStr, "true", StringComparison.OrdinalIgnoreCase);
            HttpContext.Session.Remove("BatchRestorePreserveFolders");

            // Get current user's allowed accounts
            List<int>? allowedAccountIds = null;
            var authService = HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
            var userService = HttpContext.RequestServices.GetService<IUserService>();
            
            if (authService != null && userService != null && !authService.IsCurrentUserAdmin(HttpContext))
            {
                var username = authService.GetCurrentUserDisplayName(HttpContext);
                var user = await userService.GetUserByUsernameAsync(username);
                if (user != null)
                {
                    var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
                    allowedAccountIds = userAccounts.Select(a => a.Id).ToList();
                }
            }

            // Get active email accounts for dropdown (without IMPORT accounts)
            IQueryable<MailAccount> accountsQuery = _context.MailAccounts
                .Where(a => a.IsEnabled && a.Provider != ProviderType.IMPORT)
                .OrderBy(a => a.Name);
            
            // Filter by allowed accounts for non-admin users
            if (allowedAccountIds != null)
            {
                if (allowedAccountIds.Any())
                {
                    accountsQuery = accountsQuery.Where(a => allowedAccountIds.Contains(a.Id));
                }
                else
                {
                    // User has no access to any accounts, return empty list
                    accountsQuery = accountsQuery.Where(a => false);
                }
            }
            
            var accounts = await accountsQuery.ToListAsync();

            // Detect source mailbox(es) of the selected emails to preselect the target
            var sourceInfo = await _context.ArchivedEmails
                .Where(e => ids.Contains(e.Id))
                .Select(e => new { e.MailAccountId, e.FolderName })
                .ToListAsync();

            var distinctSourceAccounts = sourceInfo.Select(s => s.MailAccountId).Distinct().ToList();
            var distinctSourceFolders = sourceInfo.Select(s => s.FolderName ?? "")
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            _logger.LogInformation("BatchRestore GET: {EmailCount} emails from {SourceCount} distinct source account(s): [{Accounts}], {FolderCount} distinct folder(s), {AvailableCount} available target account(s): [{AvailableAccounts}]",
                ids.Count, distinctSourceAccounts.Count, string.Join(",", distinctSourceAccounts),
                distinctSourceFolders.Count, accounts.Count, string.Join(",", accounts.Select(a => a.Id)));

            // Preselect the source account as target when all emails come from one valid source account
            var preselectedAccountId = 0;
            string? preselectedFolder = null;
            if (distinctSourceAccounts.Count == 1)
            {
                var sourceAccountId = distinctSourceAccounts[0];
                var sourceInAccounts = accounts.Any(a => a.Id == sourceAccountId);
                _logger.LogInformation("BatchRestore GET: single source account {AccountId}, in available targets: {InAccounts}", sourceAccountId, sourceInAccounts);
                if (sourceInAccounts)
                {
                    preselectedAccountId = sourceAccountId;
                    if (distinctSourceFolders.Count == 1 && !string.IsNullOrEmpty(distinctSourceFolders[0]))
                    {
                        preselectedFolder = distinctSourceFolders[0];
                    }
                }
            }
            else
            {
                _logger.LogInformation("BatchRestore GET: not preselecting target (sourceAccounts={Count})", distinctSourceAccounts.Count);
            }

            var model = new BatchRestoreViewModel
            {
                SelectedEmailIds = ids,
                ReturnUrl = returnUrl ?? string.Empty,
                PreserveFolderStructure = preserveFolderStructureDefault,
                AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})"
                }).ToList()
            };

            // Preselect the source account as the target if all emails come from one valid source account
            if (preselectedAccountId > 0)
            {
                model.TargetAccountId = preselectedAccountId;
                var sourceItem = model.AvailableAccounts.First(a => a.Value == preselectedAccountId.ToString());
                sourceItem.Selected = true;

                var folders = await LoadFoldersForAccountAsync(preselectedAccountId);
                model.AvailableFolders = folders.Select(f => new SelectListItem
                {
                    Value = f,
                    Text = f
                }).ToList();

                SelectListItem? preselectedFolderItem = null;
                if (!string.IsNullOrEmpty(preselectedFolder))
                {
                    preselectedFolderItem = model.AvailableFolders.FirstOrDefault(f => string.Equals(f.Value, preselectedFolder, StringComparison.OrdinalIgnoreCase));
                }
                if (preselectedFolderItem != null)
                {
                    preselectedFolderItem.Selected = true;
                    model.TargetFolder = preselectedFolderItem.Value;
                }
                else
                {
                    var inbox = model.AvailableFolders.FirstOrDefault(f => f.Value.ToUpper() == "INBOX");
                    if (inbox != null)
                    {
                        inbox.Selected = true;
                        model.TargetFolder = inbox.Value;
                    }
                }
            }
            // If there's only one account, select it by default and load its folders
            else if (model.AvailableAccounts.Count == 1)
            {
                model.TargetAccountId = int.Parse(model.AvailableAccounts[0].Value);
                var folders = await LoadFoldersForAccountAsync(model.TargetAccountId);
                model.AvailableFolders = folders.Select(f => new SelectListItem
                {
                    Value = f,
                    Text = f
                }).ToList();

                // Select INBOX by default if available
                var inbox = model.AvailableFolders.FirstOrDefault(f => f.Value.ToUpper() == "INBOX");
                if (inbox != null)
                {
                    inbox.Selected = true;
                    model.TargetFolder = inbox.Value;
                }
            }

            return View(model);
        }

        // POST: Emails/BatchRestore
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BatchRestore(BatchRestoreViewModel model)
        {
            _logger.LogInformation("BatchRestore POST method called with {Count} emails, Target Account ID: {AccountId}, Target Folder: {Folder}",
                model.SelectedEmailIds.Count, model.TargetAccountId, model.TargetFolder);

            // Accounts the caller may use. Null means admin (no restriction), an empty
            // list means the caller may access no account at all.
            var allowedAccountIds = await GetAllowedAccountIdsAsync();

            // Check if user is allowed to access the target account
            if (allowedAccountIds != null && !allowedAccountIds.Contains(model.TargetAccountId))
            {
                _logger.LogWarning("User {Username} attempted to restore emails to account {AccountId} which they don't have access to", 
                    _authService?.GetCurrentUserDisplayName(HttpContext), model.TargetAccountId);
                TempData["ErrorMessage"] = "You do not have access to the selected account.";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }

            // Hole IDs aus Session falls sie nicht im Model sind
            if (!model.SelectedEmailIds.Any())
            {
                var idsString = HttpContext.Session.GetString("BatchRestoreIds");
                if (!string.IsNullOrEmpty(idsString))
                {
                    model.SelectedEmailIds = idsString.Split(',').Select(int.Parse).ToList();
                }
            }

            // SECURITY: only copy emails the caller may read. The target check above
            // protects the destination, not the source; without this filter a restricted
            // user could post arbitrary email ids and exfiltrate them.
            model.SelectedEmailIds = await FilterAccessibleEmailIdsAsync(model.SelectedEmailIds, allowedAccountIds);
            if (!model.SelectedEmailIds.Any())
            {
                _logger.LogWarning("User {Username} attempted a batch restore of emails outside their account scope",
                    _authService?.GetCurrentUserDisplayName(HttpContext));
                TempData["ErrorMessage"] = "You do not have access to any of the selected emails.";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Model validation failed for batch email restoration");
                // Reload account list if validation fails
                var accounts = await _context.MailAccounts
                    .Where(a => a.IsEnabled)
                    .OrderBy(a => a.Name)
                    .ToListAsync();

                model.AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})",
                    Selected = a.Id == model.TargetAccountId
                }).ToList();

                // Reload folders for the selected account
                if (model.TargetAccountId > 0)
                {
                    var targetAccount = await _context.MailAccounts.FindAsync(model.TargetAccountId);
                    List<string> folders;
                    
                    if (targetAccount?.Provider == ProviderType.M365)
                    {
                        folders = await _graphEmailService.GetMailFoldersAsync(targetAccount);
                    }
                    else
                    {
                        var provider = await _providerFactory.GetServiceForAccountAsync(model.TargetAccountId);
                        folders = await provider.GetMailFoldersAsync(model.TargetAccountId);
                    }
                    
                    model.AvailableFolders = folders.Select(f => new SelectListItem
                    {
                        Value = f,
                        Text = f,
                        Selected = f == model.TargetFolder
                    }).ToList();
                }

                return View(model);
            }

            try
            {
                _logger.LogInformation("Attempting to restore {Count} emails to folder '{Folder}' of account {AccountId}",
                    model.SelectedEmailIds.Count, model.TargetFolder, model.TargetAccountId);

                // Log the batch restore action
                var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername) && _accessLogService != null)
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Restore, 
                        searchParameters: $"Started batch restore for {model.SelectedEmailIds.Count} emails to account {model.TargetAccountId} in folder {model.TargetFolder}");
                }

                // Get target account to check provider type
                var targetAccount = await _context.MailAccounts.FindAsync(model.TargetAccountId);
                int successful, failed;

                // Route to appropriate service based on provider type
                if (targetAccount?.Provider == ProviderType.M365)
                {
                    _logger.LogInformation("Using Graph API service for M365 account {AccountId}, preserveFolderStructure={Preserve}", model.TargetAccountId, model.PreserveFolderStructure);
                    
                    // For M365, we need to restore emails one by one using the Graph API
                    successful = 0;
                    failed = 0;
                    
                    foreach (var emailId in model.SelectedEmailIds)
                    {
                        try
                        {
                            var email = await _context.ArchivedEmails
                                .Include(e => e.Attachments)
                                    .ThenInclude(a => a.AttachmentContent)
                                .FirstOrDefaultAsync(e => e.Id == emailId);
                            
                            if (email == null)
                            {
                                _logger.LogWarning("Email with ID {EmailId} not found during batch restore", emailId);
                                failed++;
                                continue;
                            }
                            
                            var result = await _graphEmailService.RestoreEmailToFolderAsync(email, targetAccount, model.TargetFolder, model.PreserveFolderStructure);
                            if (result)
                            {
                                successful++;
                                _logger.LogInformation("Successfully restored email {EmailId} to M365 account {AccountId}", emailId, model.TargetAccountId);
                            }
                            else
                            {
                                failed++;
                                _logger.LogWarning("Failed to restore email {EmailId} to M365 account {AccountId}", emailId, model.TargetAccountId);
                            }
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            _logger.LogError(ex, "Exception occurred during batch email restoration of email {EmailId} to M365 account {AccountId}", emailId, model.TargetAccountId);
                        }
                    }
                }
                else
                {
                    var batchProvider = await _providerFactory.GetServiceForAccountAsync(model.TargetAccountId);
                    var result = await batchProvider.RestoreMultipleEmailsWithProgressAsync(
                        model.SelectedEmailIds,
                        model.TargetAccountId,
                        model.TargetFolder,
                        model.PreserveFolderStructure,
                        (processed, successCount, failedCount) => {
                            // Empty progress callback for synchronous processing
                        });
                    
                    successful = result.Successful;
                    failed = result.Failed;
                }

                if (successful > 0)
                {
                    if (failed == 0)
                    {
                        TempData["SuccessMessage"] = $"All {successful} emails have been successfully copied to the specified folder.";
                    }
                    else
                    {
                        TempData["SuccessMessage"] = $"{successful} emails have been copied, but {failed} could not be copied. Check the logs for details.";
                    }
                }
                else
                {
                    TempData["ErrorMessage"] = "None of the selected emails could be copied. Please check the logs for details.";
                }

                // Session-Daten löschen
                HttpContext.Session.Remove("BatchRestoreIds");
                HttpContext.Session.Remove("BatchRestoreReturnUrl");

                // Redirect to the return URL if provided, otherwise to the index
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception occurred during batch email restoration");
                TempData["ErrorMessage"] = $"An error occurred: {ex.Message}";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }
        }

        // GET: Emails/StartAsyncBatchRestoreFromAccount
        [HttpGet]
        public async Task<IActionResult> StartAsyncBatchRestoreFromAccount(int accountId, string? returnUrl = null, bool preserveFolders = false)
        {
            // SECURITY: this action loads every email id of the account into the session
            // and is the source side of the restore flow. Without the account check a
            // restricted user could select an account they cannot read.
            var allowedAccountIds = await GetAllowedAccountIdsAsync();
            if (allowedAccountIds != null && !allowedAccountIds.Contains(accountId))
            {
                _logger.LogWarning("User {Username} attempted an account restore for account {AccountId} outside their scope",
                    _authService?.GetCurrentUserDisplayName(HttpContext), accountId);
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(accountId);
            if (account == null)
            {
                TempData["ErrorMessage"] = "Mail account not found.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            var emailIds = await _context.ArchivedEmails
                .Where(e => e.MailAccountId == accountId)
                .Select(e => e.Id)
                .ToListAsync();

            if (!emailIds.Any())
            {
                TempData["ErrorMessage"] = "No emails found to copy for this account.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            _logger.LogInformation("Account {AccountId} has {Count} emails to process", accountId, emailIds.Count);

            // Prüfe absolute Limits
            if (emailIds.Count > _batchOptions.MaxAsyncEmails)
            {
                TempData["ErrorMessage"] = $"Too many emails in this account ({emailIds.Count:N0}). Maximum allowed is {_batchOptions.MaxAsyncEmails:N0} emails per operation.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            // Für Account-Restores: Verwende Background-Job wenn verfügbar und sinnvoll
            // Session-basierte Verarbeitung nur für sehr kleine Accounts (< 50 Emails)
            var useBackgroundJob = _batchRestoreService != null && emailIds.Count >= _batchOptions.AsyncThreshold;

            if (useBackgroundJob)
            {
                _logger.LogInformation("Using background job for account restore with {Count} emails", emailIds.Count);
                return await StartAsyncBatchRestore(emailIds, returnUrl, preserveFolderStructureDefault: preserveFolders);
            }
            else
            {
                // Verwende normale Session-basierte Verarbeitung nur für sehr kleine Accounts
                // Berechne ungefähre Session-Größe (jede ID ca. 10 Zeichen + Komma)
                var estimatedSessionSize = emailIds.Count * 11; // konservative Schätzung
                var maxSafeSessionSize = 3000; // Sicherer Grenzwert unter typischen 4KB Session-Limits

                if (estimatedSessionSize > maxSafeSessionSize)
                {
                    _logger.LogWarning("Email count {Count} would exceed safe session size ({EstimatedSize} bytes), forcing background job", 
                        emailIds.Count, estimatedSessionSize);
                    
                    if (_batchRestoreService != null)
                    {
                        return await StartAsyncBatchRestore(emailIds, returnUrl, preserveFolderStructureDefault: preserveFolders);
                    }
                    else
                    {
                        TempData["ErrorMessage"] = $"Too many emails ({emailIds.Count:N0}) for direct processing and background service is not available. Please contact your administrator.";
                        return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
                    }
                }

                try
                {
                    HttpContext.Session.SetString("BatchRestoreIds", string.Join(",", emailIds));
                    HttpContext.Session.SetString("BatchRestoreReturnUrl", returnUrl ?? "");
                    if (preserveFolders)
                    {
                        HttpContext.Session.SetString("BatchRestorePreserveFolders", "true");
                    }
                    _logger.LogInformation("Using session-based processing for {Count} emails", emailIds.Count);
                    return RedirectToAction("BatchRestore");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to store {Count} email IDs in session", emailIds.Count);

                    if (_batchRestoreService != null)
                    {
                        _logger.LogWarning("Session storage failed, falling back to background job");
                        return await StartAsyncBatchRestore(emailIds, returnUrl, preserveFolderStructureDefault: preserveFolders);
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Too many emails to process. Please try with a smaller selection.";
                        return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
                    }
                }
            }
        }

        // Asynchrone Batch-Restore-Methoden (nur wenn Service verfügbar)
        private async Task<IActionResult> StartAsyncBatchRestore(List<int> ids, string? returnUrl, bool preserveFolderStructureDefault = false)
        {
            if (_batchRestoreService == null)
            {
                // Fallback zur Session-basierten Verarbeitung
                try
                {
                    HttpContext.Session.SetString("BatchRestoreIds", string.Join(",", ids));
                    HttpContext.Session.SetString("BatchRestoreReturnUrl", returnUrl ?? "");
                    if (preserveFolderStructureDefault)
                    {
                        HttpContext.Session.SetString("BatchRestorePreserveFolders", "true");
                    }
                    return RedirectToAction("BatchRestore");
                }
                catch
                {
                    TempData["ErrorMessage"] = "Too many emails selected. Please select fewer emails and try again.";
                    return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
                }
            }

            // Speichere die Email-IDs in der Session um HTTP 400-Fehler bei großen Listen zu vermeiden
            try
            {
                HttpContext.Session.SetString("AsyncBatchRestoreIds", string.Join(",", ids));
                HttpContext.Session.SetString("AsyncBatchRestoreReturnUrl", returnUrl ?? "");
                _logger.LogInformation("Stored {Count} email IDs in session for async batch restore", ids.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to store {Count} email IDs in session for async batch restore", ids.Count);
                TempData["ErrorMessage"] = "Too many emails to process. Please contact your administrator.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            // Get current user's allowed accounts
            List<int>? allowedAccountIds = null;
            var authService = HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
            var userService = HttpContext.RequestServices.GetService<IUserService>();
            
            if (authService != null && userService != null && !authService.IsCurrentUserAdmin(HttpContext))
            {
                var username = authService.GetCurrentUserDisplayName(HttpContext);
                var user = await userService.GetUserByUsernameAsync(username);
                if (user != null)
                {
                    var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
                    allowedAccountIds = userAccounts.Select(a => a.Id).ToList();
                }
            }

            // Get active email accounts (without IMPORT accounts)
            IQueryable<MailAccount> accountsQuery = _context.MailAccounts
                .Where(a => a.IsEnabled && a.Provider != ProviderType.IMPORT)
                .OrderBy(a => a.Name);
            
            // Filter by allowed accounts for non-admin users
            if (allowedAccountIds != null)
            {
                if (allowedAccountIds.Any())
                {
                    accountsQuery = accountsQuery.Where(a => allowedAccountIds.Contains(a.Id));
                }
                else
                {
                    // User has no access to any accounts, return empty list
                    accountsQuery = accountsQuery.Where(a => false);
                }
            }
            
            var accounts = await accountsQuery.ToListAsync();

            if (!accounts.Any())
            {
                TempData["ErrorMessage"] = "No enabled email accounts found.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            // Detect source mailbox(es) of the selected emails to preselect the target.
            // Chunked to avoid huge IN-clauses for large async batches (up to MaxAsyncEmails).
            var sourceAccountIds = new HashSet<int>();
            var sourceFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            const int chunkSize = 1000;
            for (int i = 0; i < ids.Count; i += chunkSize)
            {
                var chunk = ids.Skip(i).Take(chunkSize).ToList();
                var chunkInfo = await _context.ArchivedEmails
                    .Where(e => chunk.Contains(e.Id))
                    .Select(e => new { e.MailAccountId, e.FolderName })
                    .ToListAsync();
                foreach (var info in chunkInfo)
                {
                    sourceAccountIds.Add(info.MailAccountId);
                    sourceFolders.Add(info.FolderName ?? "");
                }
            }

            var distinctSourceAccounts = sourceAccountIds.ToList();
            var distinctSourceFolders = sourceFolders.ToList();

            // Preselect the source account as target when all emails come from one valid source account
            var preselectedAccountId = 0;
            string? preselectedFolder = null;
            if (distinctSourceAccounts.Count == 1)
            {
                var sourceAccountId = distinctSourceAccounts[0];
                if (accounts.Any(a => a.Id == sourceAccountId))
                {
                    preselectedAccountId = sourceAccountId;
                    if (distinctSourceFolders.Count == 1 && !string.IsNullOrEmpty(distinctSourceFolders[0]))
                    {
                        preselectedFolder = distinctSourceFolders[0];
                    }
                }
            }

            var model = new AsyncBatchRestoreViewModel
            {
                // Nicht die IDs im ViewModel speichern, um HTTP 400 bei POST zu vermeiden
                EmailIds = new List<int>(),
                ReturnUrl = returnUrl ?? string.Empty,
                PreserveFolderStructure = preserveFolderStructureDefault,
                AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})"
                }).ToList()
            };

            // Setze EmailCount für die View
            ViewBag.EmailCount = ids.Count;

            // Preselect the source account as the target if all emails come from one valid source account
            if (preselectedAccountId > 0)
            {
                model.TargetAccountId = preselectedAccountId;
                var sourceItem = model.AvailableAccounts.First(a => a.Value == preselectedAccountId.ToString());
                sourceItem.Selected = true;

                var folders = await LoadFoldersForAccountAsync(preselectedAccountId);
                model.AvailableFolders = folders.Select(f => new SelectListItem
                {
                    Value = f,
                    Text = f
                }).ToList();

                SelectListItem? preselectedFolderItem = null;
                if (!string.IsNullOrEmpty(preselectedFolder))
                {
                    preselectedFolderItem = model.AvailableFolders.FirstOrDefault(f => string.Equals(f.Value, preselectedFolder, StringComparison.OrdinalIgnoreCase));
                }
                if (preselectedFolderItem != null)
                {
                    preselectedFolderItem.Selected = true;
                    model.TargetFolder = preselectedFolderItem.Value;
                }
                else
                {
                    var inbox = model.AvailableFolders.FirstOrDefault(f => f.Value.ToUpper() == "INBOX");
                    if (inbox != null)
                    {
                        inbox.Selected = true;
                        model.TargetFolder = inbox.Value;
                    }
                }
            }
            // Auto-select single account
            else if (model.AvailableAccounts.Count == 1)
            {
                model.TargetAccountId = int.Parse(model.AvailableAccounts[0].Value);
                var folders = await LoadFoldersForAccountAsync(model.TargetAccountId);
                model.AvailableFolders = folders.Select(f => new SelectListItem
                {
                    Value = f,
                    Text = f
                }).ToList();

                var inbox = model.AvailableFolders.FirstOrDefault(f => f.Value.ToUpper() == "INBOX");
                if (inbox != null)
                {
                    inbox.Selected = true;
                    model.TargetFolder = inbox.Value;
                }
            }

            return View("AsyncBatchRestore", model);
        }

        // POST: Emails/StartAsyncBatchRestore
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartAsyncBatchRestore(AsyncBatchRestoreViewModel model)
        {
            if (_batchRestoreService == null)
            {
                TempData["ErrorMessage"] = "Asynchronous batch restore is not available.";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }

            // Hole IDs aus Session (sie wurden dort gespeichert um HTTP 400 zu vermeiden)
            var idsString = HttpContext.Session.GetString("AsyncBatchRestoreIds");
            if (string.IsNullOrEmpty(idsString))
            {
                TempData["ErrorMessage"] = "No emails selected for async batch restore.";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }

            var emailIds = idsString.Split(',').Select(int.Parse).ToList();
            _logger.LogInformation("Retrieved {Count} email IDs from session for async batch restore", emailIds.Count);

            // Accounts the caller may use. Null means admin (no restriction), an empty
            // list means the caller may access no account at all.
            var allowedAccountIds = await GetAllowedAccountIdsAsync();

            // Check if user is allowed to access the target account
            if (allowedAccountIds != null && !allowedAccountIds.Contains(model.TargetAccountId))
            {
                _logger.LogWarning("User {Username} attempted to restore emails to account {AccountId} which they don't have access to", 
                    _authService?.GetCurrentUserDisplayName(HttpContext), model.TargetAccountId);
                TempData["ErrorMessage"] = "You do not have access to the selected account.";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }

            // SECURITY: the session can carry ids that were planted before this action
            // (or by a caller that skipped the earlier filter). Restrict them again.
            emailIds = await FilterAccessibleEmailIdsAsync(emailIds, allowedAccountIds);
            if (emailIds.Count == 0)
            {
                _logger.LogWarning("User {Username} attempted an async batch restore of emails outside their account scope",
                    _authService?.GetCurrentUserDisplayName(HttpContext));
                TempData["ErrorMessage"] = "You do not have access to any of the selected emails.";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }

            if (!ModelState.IsValid)
            {
                // Reload data
                var accounts = await _context.MailAccounts
                    .Where(a => a.IsEnabled)
                    .OrderBy(a => a.Name)
                    .ToListAsync();

                model.AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})",
                    Selected = a.Id == model.TargetAccountId
                }).ToList();

                if (model.TargetAccountId > 0)
                {
                    var provider = await _providerFactory.GetServiceForAccountAsync(model.TargetAccountId);
                    var folders = await provider.GetMailFoldersAsync(model.TargetAccountId);
                    model.AvailableFolders = folders.Select(f => new SelectListItem
                    {
                        Value = f,
                        Text = f,
                        Selected = f == model.TargetFolder
                    }).ToList();
                }

                // Setze EmailCount für die View
                ViewBag.EmailCount = emailIds.Count;

                return View("AsyncBatchRestore", model);
            }

            try
            {
                var job = new BatchRestoreJob
                {
                    EmailIds = emailIds, // Verwende IDs aus Session
                    TargetAccountId = model.TargetAccountId,
                    TargetFolder = model.TargetFolder,
                    PreserveFolderStructure = model.PreserveFolderStructure,
                    ReturnUrl = model.ReturnUrl ?? "",
                    UserId = HttpContext.User.Identity?.Name ?? "Anonymous"
                };

                var jobId = _batchRestoreService.QueueJob(job);

                // Log the batch restore action
                var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername) && _accessLogService != null)
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Restore, 
                        searchParameters: $"Started batch restore for {emailIds.Count} emails to account {model.TargetAccountId} in folder {model.TargetFolder}");
                }

                // Session-Daten löschen
                HttpContext.Session.Remove("AsyncBatchRestoreIds");
                HttpContext.Session.Remove("AsyncBatchRestoreReturnUrl");

                TempData["SuccessMessage"] = $"Batch restore job started with {emailIds.Count:N0} emails. Job ID: {jobId}";

                return RedirectToAction("BatchRestoreStatus", new { jobId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start async batch restore");
                TempData["ErrorMessage"] = $"Failed to start batch restore: {ex.Message}";
                return SafeRedirect(model.ReturnUrl, Url.Action("Index") ?? "/");
            }
        }

        // GET: Emails/BatchRestoreStatus
        [HttpGet]
        public IActionResult BatchRestoreStatus(string jobId)
        {
            _logger.LogDebug("BatchRestoreStatus called with jobId: {JobId}", jobId ?? "null");

            if (_batchRestoreService == null)
            {
                _logger.LogWarning("Batch restore service is not available");
                TempData["ErrorMessage"] = "Batch restore service is not available.";
                return RedirectToAction("Index");
            }

            if (string.IsNullOrEmpty(jobId))
            {
                _logger.LogWarning("Empty or null jobId provided to BatchRestoreStatus");
                TempData["ErrorMessage"] = "Invalid job ID.";
                return RedirectToAction("Index");
            }

            var job = _batchRestoreService.GetJob(jobId);
            if (job == null)
            {
                _logger.LogWarning("Job with ID {JobId} not found in BatchRestoreService", jobId);
                TempData["ErrorMessage"] = "Batch restore job not found. The job may have been completed or cleaned up.";
                return RedirectToAction("Jobs");
            }

            _logger.LogDebug("Successfully retrieved job {JobId} with status {Status}", jobId, job.Status);
            return View(job);
        }

        // POST: Emails/CancelBatchRestore
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelBatchRestore(string jobId, string? returnUrl = null)
        {
            if (_batchRestoreService == null)
            {
                TempData["ErrorMessage"] = "Batch restore service is not available.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = "Invalid job ID.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            var job = _batchRestoreService.GetJob(jobId);
            var actingUser = _authService?.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = _authService?.IsCurrentUserAdmin(HttpContext) ?? false;

            // P2: only the job's owner (or an admin) may cancel it.
            if (job == null || !JobOwnership.MayCancel(actingUser, isAdmin, job.UserId))
            {
                TempData["ErrorMessage"] = "You may only cancel your own jobs.";
                return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
            }

            var success = _batchRestoreService.CancelJob(jobId);

            if (success)
            {
                TempData["SuccessMessage"] = "Batch restore job has been cancelled.";
            }
            else
            {
                TempData["ErrorMessage"] = "Could not cancel the batch restore job.";
            }

            return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
        }

        // POST: Emails/CancelSyncJob
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelSyncJob(string jobId, string? returnUrl = null)
        {
            if (_syncJobService == null)
            {
                TempData["ErrorMessage"] = "Sync job service is not available.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            var job = _syncJobService.GetJob(jobId);
            var actingUser = _authService?.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = _authService?.IsCurrentUserAdmin(HttpContext) ?? false;

            // P2: only the job's owner (or an admin) may cancel it.
            if (job == null || !JobOwnership.MayCancel(actingUser, isAdmin, job.UserId))
            {
                TempData["ErrorMessage"] = "You may only cancel your own jobs.";
                return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
            }

            var success = _syncJobService.CancelJob(jobId);

            if (success)
            {
                TempData["SuccessMessage"] = "Sync job has been cancelled.";
                
                // Log the cancellation
                var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername) && _accessLogService != null && job != null)
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.SyncCancel,
                        searchParameters: $"Cancelled sync job for account: {job.AccountName}",
                        mailAccountId: job.MailAccountId);
                }
            }
            else
            {
                TempData["ErrorMessage"] = "Could not cancel the sync job.";
            }

            return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
        }

        // POST: Emails/AcknowledgeSyncFailures
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcknowledgeSyncFailures(string jobId, string? returnUrl = null)
        {
            if (_syncJobService == null)
            {
                TempData["ErrorMessage"] = "Sync job service is not available.";
                return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
            }

            var job = _syncJobService.GetJob(jobId);
            var success = _syncJobService.AcknowledgeJobFailures(jobId);

            if (success)
            {
                TempData["SuccessMessage"] = _localizer["AcknowledgeFailuresSuccess"].Value;

                var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername) && _accessLogService != null && job != null)
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.SyncAcknowledgeFailures,
                        searchParameters: $"Acknowledged {job.FailedEmails} failed emails for account: {job.AccountName}",
                        mailAccountId: job.MailAccountId);
                }
            }
            else
            {
                TempData["ErrorMessage"] = "Could not acknowledge the sync failures. The job may no longer be available or has no failed emails.";
            }

            return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
        }

        // Helper method to get all batch jobs from the service
        private List<BatchRestoreJob> GetAllBatchJobsFromService()
        {
            var jobs = new List<BatchRestoreJob>();
            
            if (_batchRestoreService != null)
            {
                // Get all jobs including completed ones
                jobs = _batchRestoreService.GetAllJobs();
            }
            
            return jobs;
        }

        // GET: Emails/Jobs
        [HttpGet]
        [AdminRequired]
        public IActionResult Jobs()
        {
            var batchJobs = new List<BatchRestoreJob>();
            var syncJobs = new List<SyncJob>();
            var mboxJobs = new List<MBoxImportJob>();
            var exportJobs = new List<AccountExportJob>();
            var selectedEmailsExportJobs = new List<SelectedEmailsExportJob>();
            var emlImportJobs = new List<EmlImportJob>();
            var accountDeletionJobs = new List<MailAccountDeletionJob>();
            var emailDeletionJobs = new List<EmailDeletionJob>();

            if (_batchRestoreService != null)
            {
                // Get all jobs including finished ones to keep them in the list
                // We'll get all jobs from the service and sort them appropriately
                var allBatchJobs = GetAllBatchJobsFromService();
                batchJobs = allBatchJobs
                    .OrderByDescending(j => j.Status == BatchRestoreJobStatus.Queued || j.Status == BatchRestoreJobStatus.Running)
                    .ThenByDescending(j => j.Completed ?? j.Created)
                    .Take(20) // Apply top 20 restriction
                    .ToList();
            }

            if (_syncJobService != null)
            {
                // Get all jobs but prioritize running jobs at the top
                var allSyncJobs = _syncJobService.GetAllJobs();
                syncJobs = allSyncJobs
                    .OrderByDescending(j => j.Status == SyncJobStatus.Running) // Running jobs first
                    // Then by when they ended, not when they began. Sorting finished jobs by start
                    // time pushes the long ones to the back the moment they finish: a run that took
                    // an hour started earlier than everything that started and finished while it was
                    // still going. With a sync timeout that is not a near miss but a guarantee, and
                    // the timed-out runs are exactly the ones worth seeing.
                    .ThenByDescending(j => j.Completed ?? j.Started)
                    .Take(20) // Apply top 20 restriction
                    .ToList();
            }

            // MBox Import Jobs hinzufügen
            try
            {
                var mboxService = HttpContext.RequestServices.GetService<IMBoxImportService>();
                if (mboxService != null)
                {
                    mboxJobs = mboxService.GetAllJobs()
                        .OrderByDescending(j => j.Status == MBoxImportJobStatus.Running || j.Status == MBoxImportJobStatus.Queued)
                        .ThenByDescending(j => j.Completed ?? j.Created)
                        .Take(20) // Apply top 20 restriction
                        .ToList();
                }
            }
            catch
            {
                // Ignore if service not available
            }

            // Account Export Jobs hinzufügen
            if (_exportService != null)
            {
                try
                {
                    exportJobs = _exportService.GetAllJobs()
                        .OrderByDescending(j => j.Status == AccountExportJobStatus.Running || j.Status == AccountExportJobStatus.Queued)
                        .ThenByDescending(j => j.Completed ?? j.Created)
                        .Take(20) // Apply top 20 restriction
                        .ToList();
                }
                catch
                {
                    // Ignore if service not available
                }
            }

            // Selected Emails Export Jobs hinzufügen
            try
            {
                var selectedEmailsExportService = HttpContext.RequestServices.GetService<ISelectedEmailsExportService>();
                if (selectedEmailsExportService != null)
                {
                    selectedEmailsExportJobs = selectedEmailsExportService.GetAllJobs()
                        .OrderByDescending(j => j.Status == SelectedEmailsExportJobStatus.Running || j.Status == SelectedEmailsExportJobStatus.Queued)
                        .ThenByDescending(j => j.Completed ?? j.Created)
                        .Take(20) // Apply top 20 restriction
                        .ToList();
                }
            }
            catch
            {
                // Ignore if service not available
            }

            // EML Import Jobs hinzufügen
            try
            {
                var emlImportService = HttpContext.RequestServices.GetService<IEmlImportService>();
                if (emlImportService != null)
                {
                    emlImportJobs = emlImportService.GetAllJobs()
                        .OrderByDescending(j => j.Status == EmlImportJobStatus.Running || j.Status == EmlImportJobStatus.Queued)
                        .ThenByDescending(j => j.Completed ?? j.Created)
                        .Take(20) // Apply top 20 restriction consistent with other job types
                        .ToList();
                }
            }
            catch
            {
                // Ignore if service not available
            }

            // Deletion jobs. Both kinds have had their own status page since they were introduced,
            // reachable only through the redirect that starts them — close the window and there was
            // no way back, and the job is dropped after 24 hours anyway.
            try
            {
                var accountDeletionService = HttpContext.RequestServices.GetService<IMailAccountDeletionService>();
                if (accountDeletionService != null)
                {
                    accountDeletionJobs = accountDeletionService.GetAllJobs()
                        .OrderByDescending(j => j.Status == MailAccountDeletionJobStatus.Running || j.Status == MailAccountDeletionJobStatus.Queued)
                        // By when they ended, like every other panel: an account deletion can run
                        // for hours, and sorting it by its start time would sink it below quick
                        // jobs the moment it finishes — with the cap of 20 it would never show.
                        .ThenByDescending(j => j.Completed ?? j.Created)
                        .Take(20) // Apply top 20 restriction consistent with other job types
                        .ToList();
                }
            }
            catch
            {
                // Ignore if service not available
            }

            try
            {
                if (_emailDeletionService != null)
                {
                    emailDeletionJobs = _emailDeletionService.GetAllJobs()
                        .OrderByDescending(j => j.Status == EmailDeletionJobStatus.Running || j.Status == EmailDeletionJobStatus.Queued)
                        // By when they ended, like every other panel (see the account deletion list above)
                        .ThenByDescending(j => j.Completed ?? j.Created)
                        .Take(20) // Apply top 20 restriction consistent with other job types
                        .ToList();
                }
            }
            catch
            {
                // Ignore if service not available
            }

            ViewBag.BatchJobs = batchJobs;
            ViewBag.SyncJobs = syncJobs;
            ViewBag.MBoxJobs = mboxJobs;
            ViewBag.ExportJobs = exportJobs;
            ViewBag.SelectedEmailsExportJobs = selectedEmailsExportJobs;
            ViewBag.EmlImportJobs = emlImportJobs;
            ViewBag.AccountDeletionJobs = accountDeletionJobs;
            ViewBag.EmailDeletionJobs = emailDeletionJobs;

            return View(batchJobs);
        }

        // GET: Emails/SelectedEmailsExportStatus
        [HttpGet]
        public IActionResult SelectedEmailsExportStatus(string jobId)
        {
            _logger.LogDebug("SelectedEmailsExportStatus called with jobId: {JobId}", jobId ?? "null");

            if (_selectedEmailsExportService == null)
            {
                _logger.LogWarning("Selected emails export service is not available");
                TempData["ErrorMessage"] = "Selected emails export service is not available.";
                return RedirectToAction("Index");
            }

            if (string.IsNullOrEmpty(jobId))
            {
                _logger.LogWarning("Empty or null jobId provided to SelectedEmailsExportStatus");
                TempData["ErrorMessage"] = "Invalid job ID.";
                return RedirectToAction("Index");
            }

            var job = _selectedEmailsExportService.GetJob(jobId);
            if (job == null)
            {
                _logger.LogWarning("Job with ID {JobId} not found in SelectedEmailsExportService", jobId);
                TempData["ErrorMessage"] = "Selected emails export job not found.";
                return RedirectToAction("Index");
            }

            _logger.LogDebug("Successfully retrieved job {JobId} with status {Status}", jobId, job.Status);
            return View(job);
        }

        // POST: Emails/CancelSelectedEmailsExport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelSelectedEmailsExport(string jobId, string? returnUrl = null)
        {
            if (_selectedEmailsExportService == null)
            {
                TempData["ErrorMessage"] = "Selected emails export service is not available.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = "Invalid job ID.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            var job = _selectedEmailsExportService.GetJob(jobId);
            var actingUser = _authService?.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = _authService?.IsCurrentUserAdmin(HttpContext) ?? false;

            // P2: only the job's owner (or an admin) may cancel it.
            if (job == null || !JobOwnership.MayCancel(actingUser, isAdmin, job.UserId))
            {
                TempData["ErrorMessage"] = "You may only cancel your own jobs.";
                return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
            }

            var success = _selectedEmailsExportService.CancelJob(jobId);

            if (success)
            {
                TempData["SuccessMessage"] = "Selected emails export job has been cancelled.";
            }
            else
            {
                TempData["ErrorMessage"] = "Could not cancel the selected emails export job.";
            }

            return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
        }

        // GET: Emails/DownloadSelectedEmailsExport
        [HttpGet]
        public IActionResult DownloadSelectedEmailsExport(string jobId)
        {
            if (_selectedEmailsExportService == null)
            {
                TempData["ErrorMessage"] = "Selected emails export service is not available.";
                return RedirectToAction("Index");
            }

            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = "Invalid job ID.";
                return RedirectToAction("Index");
            }

            var job = _selectedEmailsExportService.GetJob(jobId);
            if (job == null)
            {
                TempData["ErrorMessage"] = "Selected emails export job not found.";
                return RedirectToAction("Index");
            }

            // Check if job is completed
            if (job.Status != SelectedEmailsExportJobStatus.Completed)
            {
                TempData["ErrorMessage"] = "Selected emails export job is not completed yet.";
                return RedirectToAction("Index");
            }

            try
            {
                var fileResult = _selectedEmailsExportService.GetExportForDownload(jobId);
                if (fileResult == null || string.IsNullOrEmpty(fileResult.FilePath) || !System.IO.File.Exists(fileResult.FilePath))
                {
                    TempData["ErrorMessage"] = "Export file not found.";
                    return RedirectToAction("Index");
                }

                // Stream the file directly without loading it into memory
                var fileStream = new FileStream(fileResult.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);

                // Mark as downloaded (this will delete the file after download)
                _selectedEmailsExportService.MarkAsDownloaded(jobId);

                return File(fileStream, fileResult.ContentType, fileResult.FileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading selected emails export file for job {JobId}", jobId);
                TempData["ErrorMessage"] = "Error downloading export file.";
                return RedirectToAction("Index");
            }
        }

        // API endpoint for AJAX status updates
        [HttpGet]
        public JsonResult GetBatchRestoreStatus(string jobId)
        {
            if (_batchRestoreService == null)
            {
                return Json(new { error = "Batch restore service not available" });
            }

            if (string.IsNullOrEmpty(jobId))
            {
                return Json(new { error = "Invalid job ID" });
            }

            var job = _batchRestoreService.GetJob(jobId);
            if (job == null)
            {
                return Json(new { error = "Job not found" });
            }

            return Json(new
            {
                jobId = job.JobId,
                status = job.Status.ToString(),
                processed = job.ProcessedCount,
                total = job.EmailIds.Count,
                success = job.SuccessCount,
                failed = job.FailedCount,
                progressPercent = job.EmailIds.Count > 0 ? (job.ProcessedCount * 100.0 / job.EmailIds.Count) : 0,
                started = job.Started?.ToString("yyyy-MM-dd HH:mm:ss"),
                completed = job.Completed?.ToString("yyyy-MM-dd HH:mm:ss"),
                errorMessage = job.ErrorMessage
            });
        }

        [HttpGet]
        public async Task<JsonResult> GetFolders(int accountId)
        {
            _logger.LogInformation("GetFolders called with accountId: {AccountId}", accountId);

            if (accountId <= 0)
            {
                _logger.LogWarning("Invalid accountId provided: {AccountId}", accountId);
                return Json(new List<string>());
            }

            try
            {
                // Get the target account to check provider type
                var targetAccount = await _context.MailAccounts.FindAsync(accountId);
                if (targetAccount == null)
                {
                    _logger.LogWarning("Account {AccountId} not found", accountId);
                    return Json(new List<string> { "INBOX" });
                }

                // Get folders from the mail server using appropriate service
                List<string> folders;
                
                if (targetAccount.Provider == ProviderType.M365)
                {
                    _logger.LogInformation("Using Graph API service to get folders for M365 account {AccountId}", accountId);
                    folders = await _graphEmailService.GetMailFoldersAsync(targetAccount);
                }
                else if (targetAccount.Provider == ProviderType.IMAP || targetAccount.Provider == ProviderType.MSA)
                {
                    _logger.LogInformation("Using Email service to get folders for {Provider} account {AccountId}", targetAccount.Provider, accountId);
                    var tmpProvider = await _providerFactory.GetServiceForAccountAsync(accountId); folders = await tmpProvider.GetMailFoldersAsync(accountId);
                }
                else
                {
                    // For IMPORT accounts or unknown providers, return INBOX as default
                    _logger.LogWarning("Account {AccountId} has provider type {Provider}, returning default INBOX",
                        accountId, targetAccount.Provider);
                    return Json(new List<string> { "INBOX" });
                }

                if (folders == null || !folders.Any())
                {
                    _logger.LogWarning("No folders found for account {AccountId}, returning default INBOX", accountId);
                    return Json(new List<string> { "INBOX" });
                }

                _logger.LogInformation("Successfully retrieved {Count} folders for account {AccountId}",
                    folders.Count, accountId);
                return Json(folders);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while retrieving folders for account {AccountId}", accountId);
                return Json(new List<string> { "INBOX" });
            }
        }

        // GET: Emails/GetFolderTree
        [HttpGet]
        public async Task<JsonResult> GetFolderTree(int? accountId)
        {
            var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext) ?? "Unknown";
            _logger.LogInformation("GetFolderTree called by user {Username} for account {AccountId}", 
                currentUsername, accountId);

            try
            {
                // Get current user's allowed accounts
                List<int>? allowedAccountIds = null;
                var authService = HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
                var userService = HttpContext.RequestServices.GetService<IUserService>();
                
                if (authService != null && userService != null && !authService.IsCurrentUserAdmin(HttpContext))
                {
                    var username = authService.GetCurrentUserDisplayName(HttpContext);
                    var user = await userService.GetUserByUsernameAsync(username);
                    if (user != null)
                    {
                        var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
                        allowedAccountIds = userAccounts.Select(a => a.Id).ToList();
                        
                        // Security: Log if user requests folder tree for an account they don't have access to
                        if (accountId.HasValue && !allowedAccountIds.Contains(accountId.Value))
                        {
                            _logger.LogWarning("User {Username} attempted to access folder tree for unauthorized account {AccountId}", 
                                username, accountId.Value);
                        }
                    }
                }

                // Get folder tree
                var folderTree = await _emailCoreService.GetFolderTreeAsync(accountId, allowedAccountIds);

                _logger.LogDebug("Returning {Count} folders for user {Username}", folderTree.Count, currentUsername);

                return Json(folderTree);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while retrieving folder tree for account {AccountId} by user {Username}", 
                    accountId, currentUsername);
                return Json(new List<FolderTreeNode>());
            }
        }

        // GET: Emails/RawContent/5
        [EmailAccessRequired]
        public async Task<IActionResult> RawContent(int id, bool plainText = false)
        {
            var email = await _context.ArchivedEmails
                .Include(e => e.Attachments)
                    .ThenInclude(a => a.AttachmentContent)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (email == null)
            {
                _logger.LogWarning("Email with ID {EmailId} not found", id);
                return View("Details404");
            }

            // Use original body if available (preserves null bytes and truncation), with fallback to untruncated and regular body
            // Priority: OriginalBody (bytes with nulls/truncation) > BodyUntruncated (legacy) > Body
            var htmlBodyToDisplay = email.OriginalBodyHtml != null
                ? System.Text.Encoding.UTF8.GetString(email.OriginalBodyHtml)
                : (!string.IsNullOrEmpty(email.BodyUntruncatedHtml) 
                    ? email.BodyUntruncatedHtml 
                    : email.HtmlBody);
            
            var textBodyToDisplay = email.OriginalBodyText != null
                ? System.Text.Encoding.UTF8.GetString(email.OriginalBodyText)
                : (!string.IsNullOrEmpty(email.BodyUntruncatedText) 
                    ? email.BodyUntruncatedText 
                    : email.Body);

            string html;

            // If plain text is requested or if there's no HTML body
            if (plainText || string.IsNullOrEmpty(htmlBodyToDisplay))
            {
                // Display plain text
                html = $@"<!DOCTYPE html>
                <html>
                <head>
                    <meta charset=""utf-8"">
                    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
                    <style>
                        body {{ font-family: Arial, sans-serif; margin: 15px; background-color: #f8f9fa; }}
                        pre {{ 
                            white-space: pre-wrap; 
                            word-wrap: break-word;
                            background-color: white;
                            padding: 20px;
                            border: 1px solid #dee2e6;
                            border-radius: 4px;
                        }}
                    </style>
                </head>
                <body>
                    <pre>{HttpUtility.HtmlEncode(textBodyToDisplay ?? "[No content available]")}</pre>
                </body>
                </html>";
            }
            else
            {
                // Display HTML with external resource blocking if configured
                html = ResolveInlineImagesInHtml(SanitizeHtml(htmlBodyToDisplay, _viewOptions.BlockExternalResources), email.Attachments);

                // Fügen Sie die Basis-HTML-Struktur hinzu, wenn sie fehlt
                if (!html.Contains("<!DOCTYPE") && !html.Contains("<html"))
                {
                    html = $@"<!DOCTYPE html>
                    <html>
                    <head>
                        <meta charset=""utf-8"">
                        <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
                        <base target=""_blank"">
                        <style>
                            body {{ font-family: Arial, sans-serif; margin: 15px; }}
                            pre {{ white-space: pre-wrap; }}
                        </style>
                    </head>
                    <body>
                        {html}
                    </body>
                    </html>";
                }
            }

            // Set proper content type with UTF-8 encoding to ensure correct character display
            // SECURITY: strict CSP blocks any residual script execution even if the sanitizer
            // is ever bypassed. Inline styles are allowed for email rendering fidelity.
            // When BlockExternalResources is true (privacy mode), only inline/data:/cid: content
            // is allowed. When false (default), external images, styles and fonts are also
            // permitted, matching what SanitizeHtml preserves in that mode.
            if (_viewOptions.BlockExternalResources)
            {
                Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self' data: cid:; style-src 'unsafe-inline'; font-src 'self' data:;";
            }
            else
            {
                Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self' data: cid: http: https:; style-src 'unsafe-inline' http: https:; font-src 'self' data: http: https:;";
            }
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return Content(html, "text/html; charset=utf-8");
        }

        // Allowlist-based HTML sanitizer (replaces the previous regex approach which was
        // trivially bypassable and led to stored XSS via archived email HTML bodies).
        private static readonly HtmlSanitizer _htmlSanitizer = BuildSanitizer();

        private static HtmlSanitizer BuildSanitizer()
        {
            var sanitizer = new HtmlSanitizer();

            // Allow safe inline styling (kept for email rendering fidelity)
            sanitizer.AllowedAttributes.Add("style");
            sanitizer.AllowedAttributes.Add("align");
            sanitizer.AllowedAttributes.Add("valign");
            sanitizer.AllowedAttributes.Add("width");
            sanitizer.AllowedAttributes.Add("height");
            sanitizer.AllowedAttributes.Add("color");
            sanitizer.AllowedAttributes.Add("face");
            sanitizer.AllowedAttributes.Add("size");
            sanitizer.AllowedAttributes.Add("target");
            sanitizer.AllowedAttributes.Add("cellpadding");
            sanitizer.AllowedAttributes.Add("cellspacing");
            sanitizer.AllowedAttributes.Add("border");
            sanitizer.AllowedAttributes.Add("colspan");
            sanitizer.AllowedAttributes.Add("rowspan");
            sanitizer.AllowedAttributes.Add("bgcolor");
            sanitizer.AllowedAttributes.Add("background");
            sanitizer.AllowedAttributes.Add("alt");
            sanitizer.AllowedAttributes.Add("title");

            // Allow cid: inline-image references and data:image/... URIs
            sanitizer.AllowedSchemes.Add("cid");
            // data: is allowed by default only for images; keep default behavior

            // Allow <style> tags in addition to style attributes (email styling)
            sanitizer.AllowedTags.Add("style");
            sanitizer.AllowedTags.Add("font");
            sanitizer.AllowedTags.Add("center");
            sanitizer.AllowedTags.Add("hr");
            sanitizer.AllowedTags.Add("u");

            // Keep <base target="_blank"> capability: allow the base tag
            sanitizer.AllowedTags.Add("base");
            sanitizer.AllowedAttributes.Add("href"); // already allowed but explicit

            // Never allow scripts, event handlers, javascript:/vbscript: URIs.
            // HtmlSanitizer removes <script>, on* attributes, and dangerous URI schemes by default.

            // Remove <form> to prevent javascript: action / cross-site POSTs from email body
            sanitizer.AllowedTags.Remove("form");
            sanitizer.AllowedTags.Remove("iframe");
            sanitizer.AllowedTags.Remove("object");
            sanitizer.AllowedTags.Remove("embed");
            sanitizer.AllowedTags.Remove("base"); // we add our own <base> after sanitizing

            return sanitizer;
        }

        // Hilfsmethode zur Bereinigung von HTML für die sichere Darstellung
        private string SanitizeHtml(string html, bool blockExternalResources = false)
        {
            if (string.IsNullOrEmpty(html))
                return string.Empty;

            // Allowlist-based sanitization (removes scripts, on* handlers, javascript: URIs,
            // <iframe>, <object>, <embed>, <form>, etc.) — robust against bypass vectors that
            // defeated the previous regex approach.
            html = _htmlSanitizer.Sanitize(html);

            // Block external resources if configured
            if (blockExternalResources)
            {
                // Block external images (except data: URIs and cid: references for inline images)
                html = Regex.Replace(html,
                    @"<img\s+([^>]*\s+)?src\s*=\s*([""'])(?!data:|cid:)https?://[^""']+\2",
                    "<img $1src=$2$2",
                    RegexOptions.IgnoreCase);

                // Block external stylesheets
                html = Regex.Replace(html,
                    @"<link\s+([^>]*\s+)?href\s*=\s*([""'])https?://[^""']+\2[^>]*>",
                    "",
                    RegexOptions.IgnoreCase);

                // Block external CSS imports in style tags
                html = Regex.Replace(html,
                    @"@import\s+url\s*\(\s*[""']?https?://[^)]+\)?",
                    "",
                    RegexOptions.IgnoreCase);

                // Block external fonts
                html = Regex.Replace(html,
                    @"@font-face\s*\{[^}]*url\s*\(\s*[""']?https?://[^)]+\)[^}]*\}",
                    "",
                    RegexOptions.IgnoreCase);

                // Block external background images in inline styles (but keep data: URIs)
                html = Regex.Replace(html,
                    @"(style\s*=\s*[""'][^""']*)(background(?:-image)?\s*:\s*url\s*\(\s*[""']?)(?!data:)https?://[^)]+\)",
                    "$1none)",
                    RegexOptions.IgnoreCase);
            }

            // Einfügen einer Base-URL für Bilder, die relativen Pfade verwenden
            if (!html.Contains("<base "))
            {
                html = Regex.Replace(html, @"<head>", "<head><base target=\"_blank\">", RegexOptions.IgnoreCase);
            }

            return html;
        }

        // Hilfsmethode zur Auflösung von Inline-Bildern in HTML
        private string ResolveInlineImagesInHtml(string htmlBody, ICollection<EmailAttachment> attachments)
        {
            if (string.IsNullOrEmpty(htmlBody) || attachments == null || !attachments.Any())
                return htmlBody;

            var resultHtml = htmlBody;

            // Finde alle cid: Referenzen im HTML
            var cidMatches = Regex.Matches(htmlBody, @"src\s*=\s*[""']cid:([^""']+)[""']", RegexOptions.IgnoreCase);

            foreach (Match match in cidMatches)
            {
                var cid = match.Groups[1].Value;

                // Finde den entsprechenden Attachment
                var attachment = attachments.FirstOrDefault(a => 
                    !string.IsNullOrEmpty(a.ContentId) && 
                    (a.ContentId.Equals($"<{cid}>", StringComparison.OrdinalIgnoreCase) ||
                     a.ContentId.Equals(cid, StringComparison.OrdinalIgnoreCase)));

                // Wenn kein Attachment mit dem ContentId gefunden wird, versuche es mit dem Dateinamen
                if (attachment == null)
                {
                    attachment = attachments.FirstOrDefault(a => 
                        !string.IsNullOrEmpty(a.FileName) && 
                        (a.FileName.Equals($"inline_{cid}", StringComparison.OrdinalIgnoreCase) ||
                         a.FileName.StartsWith($"inline_{cid}.", StringComparison.OrdinalIgnoreCase) ||
                         a.FileName.Contains($"_{cid}")));
                }

                if (attachment != null && attachment.Content != null && attachment.Content.Length > 0)
                {
                    try
                    {
                        // Erstelle eine data URL für das Inline-Bild
                        var base64Content = Convert.ToBase64String(attachment.Content);
                        var dataUrl = $"data:{attachment.ContentType ?? "image/png"};base64,{base64Content}";
                        
                        // Ersetze die cid: Referenz mit der data URL
                        resultHtml = resultHtml.Replace(match.Groups[0].Value, $"src=\"{dataUrl}\"");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to resolve inline image with CID: {Cid}", cid);
                    }
                }
                else
                {
                    _logger.LogWarning("Could not find attachment for CID: {Cid}", cid);
                }
            }

            return resultHtml;
        }

        // POST: Emails/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        [SelfManagerRequired]
        [EmailAccessRequired]
        public async Task<IActionResult> Delete(int id, string? returnUrl = null, string? deletionReason = null)
        {
            _logger.LogInformation("Admin user requesting to delete email ID: {EmailId}", id);

            if (!_deletionPolicy.DeletionAllowed)
            {
                _logger.LogWarning("Email deletion blocked by policy (DeletionPolicy:DeletionAllowed=false). Email ID: {EmailId}", id);
                TempData["ErrorMessage"] = _localizer?["DeletionDisabledMessage"] ?? "Email deletion is disabled by configuration.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (!TryGetDeletionReason(deletionReason, out var reason, out var reasonError))
            {
                TempData["ErrorMessage"] = reasonError;
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            var email = await _context.ArchivedEmails
                .Include(e => e.MailAccount)
                .FirstOrDefaultAsync(e => e.Id == id);
            
            if (email == null)
            {
                _logger.LogWarning("Email with ID {EmailId} not found for deletion", id);
                TempData["ErrorMessage"] = "Email not found.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }
            
            // Store email information for logging before deletion
            var emailSubject = email.Subject;
            var emailFrom = email.From;
            var emailAccountId = email.MailAccountId;
            
            try
            {
                _context.ArchivedEmails.Remove(email);
                await _context.SaveChangesAsync();

                await DeleteStoredOriginalAsync(id);
                
                _logger.LogInformation("Email with ID {EmailId} successfully deleted by admin", id);
                
                // Log the deletion action
                if (_accessLogService != null && _serviceScopeFactory != null)
                {
                    var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Deletion,
                            emailId: id,
                            emailSubject: emailSubject.Length > 255 ? emailSubject.Substring(0, 255) : emailSubject,
                            emailFrom: emailFrom.Length > 255 ? emailFrom.Substring(0, 255) : emailFrom,
                            mailAccountId: emailAccountId,
                            deletionReason: reason);
                    }
                }
                
                TempData["SuccessMessage"] = "Email successfully deleted.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting email with ID {EmailId}", id);
                TempData["ErrorMessage"] = "An error occurred while deleting the email.";
            }
            
            return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
        }
        
        // POST: Emails/DeleteSelected
        [HttpPost]
        [ValidateAntiForgeryToken]
        [SelfManagerRequired]
        public async Task<IActionResult> DeleteSelected(List<int> ids, string? returnUrl = null, string? deletionReason = null)
        {
            if (ids == null || !ids.Any())
            {
                TempData["ErrorMessage"] = "No emails selected for deletion.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (!_deletionPolicy.DeletionAllowed)
            {
                _logger.LogWarning("Bulk email deletion blocked by policy (DeletionPolicy:DeletionAllowed=false). Requested count: {Count}", ids.Count);
                TempData["ErrorMessage"] = _localizer?["DeletionDisabledMessage"] ?? "Email deletion is disabled by configuration.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (!TryGetDeletionReason(deletionReason, out var reason, out var reasonError))
            {
                TempData["ErrorMessage"] = reasonError;
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            _logger.LogInformation("Admin user requesting to delete {Count} emails", ids.Count);

            // SECURITY: filter the requested ids to those the current user is authorized to
            // access (account membership). Admins retain full access. Prevents IDOR where a
            // SelfManager could delete emails from accounts they are not assigned to.
            if (!(_authService?.IsCurrentUserAdmin(HttpContext) ?? false))
            {
                var userService = HttpContext.RequestServices.GetService<IUserService>();
                var username = _authService?.GetCurrentUserDisplayName(HttpContext);
                if (userService != null && !string.IsNullOrEmpty(username))
                {
                    var user = await userService.GetUserByUsernameAsync(username);
                    if (user != null)
                    {
                        var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
                        var allowedAccountIds = userAccounts.Select(a => a.Id).ToList();
                        if (allowedAccountIds.Any())
                        {
                            ids = await _context.ArchivedEmails
                                .Where(e => ids.Contains(e.Id) && allowedAccountIds.Contains(e.MailAccountId))
                                .Select(e => e.Id)
                                .ToListAsync();
                        }
                        else
                        {
                            ids = new List<int>();
                        }
                    }
                    else
                    {
                        ids = new List<int>();
                    }
                }
                else
                {
                    ids = new List<int>();
                }

                if (!ids.Any())
                {
                    TempData["ErrorMessage"] = "You do not have access to any of the selected emails.";
                    return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
                }
            }
            
            // Check if we should use async deletion for large selections (threshold: 100 emails)
            const int asyncThreshold = 100;
            if (ids.Count >= asyncThreshold && _emailDeletionService != null)
            {
                _logger.LogInformation("Using async deletion for {Count} emails (threshold: {Threshold})", ids.Count, asyncThreshold);
                
                var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                var job = new EmailDeletionJob
                {
                    EmailIds = ids,
                    UserId = currentUsername ?? "Anonymous",
                    DeletionReason = reason
                };
                
                var jobId = _emailDeletionService.QueueJob(job);
                TempData["SuccessMessage"] = $"Email deletion job started for {ids.Count:N0} emails. Job ID: {jobId}";
                
                return RedirectToAction("EmailDeletionStatus", new { jobId });
            }
            
            // Synchronous deletion for smaller selections
            _logger.LogInformation("Using synchronous deletion for {Count} emails", ids.Count);
            
            var deletedCount = 0;
            var errorCount = 0;
            
            try
            {
                foreach (var id in ids)
                {
                    var email = await _context.ArchivedEmails
                        .Include(e => e.MailAccount)
                        .FirstOrDefaultAsync(e => e.Id == id);
                    
                    if (email == null)
                    {
                        _logger.LogWarning("Email with ID {EmailId} not found for deletion", id);
                        errorCount++;
                        continue;
                    }
                    
                    // Store email information for logging before deletion
                    var emailSubject = email.Subject;
                    var emailFrom = email.From;
                    var emailAccountId = email.MailAccountId;
                    
                    try
                    {
                        _context.ArchivedEmails.Remove(email);
                        await _context.SaveChangesAsync();
                        deletedCount++;

                        await DeleteStoredOriginalAsync(id);
                        
                        _logger.LogInformation("Email with ID {EmailId} successfully deleted by admin", id);
                        
                        // Log the deletion action for each email
                        if (_accessLogService != null && _serviceScopeFactory != null)
                        {
                            var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                            if (!string.IsNullOrEmpty(currentUsername))
                            {
                                await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Deletion,
                                    emailId: id,
                                    emailSubject: emailSubject.Length > 255 ? emailSubject.Substring(0, 255) : emailSubject,
                                    emailFrom: emailFrom.Length > 255 ? emailFrom.Substring(0, 255) : emailFrom,
                                    mailAccountId: emailAccountId,
                                    deletionReason: reason);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error deleting email with ID {EmailId}", id);
                        errorCount++;
                    }
                }
                
                if (deletedCount > 0)
                {
                    TempData["SuccessMessage"] = $"{deletedCount} email(s) successfully deleted.";
                }
                
                if (errorCount > 0)
                {
                    TempData["ErrorMessage"] = $"{errorCount} email(s) could not be deleted. Please check the logs.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting selected emails");
                TempData["ErrorMessage"] = "An error occurred while deleting the emails.";
            }
            
            return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
        }
        
        // GET: Emails/DeletionPreview
        [HttpGet]
        [SelfManagerRequired]
        public async Task<IActionResult> DeletionPreview(SearchViewModel model)
        {
            var filter = BuildDeletionFilter(model, await GetAllowedAccountIdsAsync());
            var (deletable, locked, _) = await _emailCoreService.CountEmailsForDeletionAsync(filter);

            return Json(new
            {
                deletable,
                locked,
                max = _deletionPolicy.MaxBulkDeleteEmails
            });
        }

        // POST: Emails/DeleteByFilter
        [HttpPost]
        [ValidateAntiForgeryToken]
        [SelfManagerRequired]
        public async Task<IActionResult> DeleteByFilter(SearchViewModel model, int confirmCount, string? returnUrl = null, string? deletionReason = null)
        {
            if (!_deletionPolicy.DeletionAllowed)
            {
                _logger.LogWarning("Bulk email deletion by filter blocked by policy (DeletionPolicy:DeletionAllowed=false).");
                TempData["ErrorMessage"] = _localizer?["DeletionDisabledMessage"] ?? "Email deletion is disabled by configuration.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (!TryGetDeletionReason(deletionReason, out var reason, out var reasonError))
            {
                TempData["ErrorMessage"] = reasonError;
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (!HasDeletionFilter(model))
            {
                TempData["ErrorMessage"] = _localizer?["DeleteAllMatchesFilterRequired"]
                    ?? "Narrow the result set first (search term, date, folder or account).";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (_emailDeletionService == null)
            {
                TempData["ErrorMessage"] = "Email deletion service is not available.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            var filter = BuildDeletionFilter(model, await GetAllowedAccountIdsAsync());
            var (deletable, locked, maxId) = await _emailCoreService.CountEmailsForDeletionAsync(filter);

            if (deletable == 0)
            {
                TempData["ErrorMessage"] = locked > 0
                    ? _localizer["DeleteAllMatchesNoMatchesLocked", locked].Value
                    : _localizer["DeleteAllMatchesNoMatches"].Value;
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            if (deletable > _deletionPolicy.MaxBulkDeleteEmails)
            {
                TempData["ErrorMessage"] = _localizer["DeleteAllMatchesCapExceeded",
                    deletable, _deletionPolicy.MaxBulkDeleteEmails].Value;
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            // The confirmation is the number the user typed. A mismatch means the
            // result set changed since the preview (for example a running sync), so
            // the user has to look at it again instead of deleting a different set.
            if (deletable != confirmCount)
            {
                _logger.LogWarning(
                    "Bulk deletion by filter aborted: confirmed {Confirmed}, current {Current}",
                    confirmCount, deletable);
                TempData["ErrorMessage"] = _localizer["DeleteAllMatchesCountChanged", confirmCount, deletable].Value;
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            filter.UpperBoundId = maxId;
            filter.Description = DescribeFilter(model);

            var username = _authService?.GetCurrentUserDisplayName(HttpContext);
            var job = new EmailDeletionJob
            {
                Filter = filter,
                TotalEmails = deletable,
                UserId = username ?? "Anonymous",
                DeletionReason = reason
            };

            var jobId = _emailDeletionService.QueueJob(job);

            if (_accessLogService != null && !string.IsNullOrEmpty(username))
            {
                await _accessLogService.LogAccessAsync(username, AccessLogType.Deletion,
                    searchParameters: Truncate($"Queued bulk deletion by filter ({deletable:N0} emails): {filter.Description}", 255),
                    deletionReason: reason);
            }

            _logger.LogInformation(
                "Queued bulk deletion by filter for {Count} emails (job {JobId})", deletable, jobId);

            TempData["SuccessMessage"] = _localizer["DeleteAllMatchesQueued", deletable, jobId].Value;

            return RedirectToAction("EmailDeletionStatus", new { jobId });
        }

        /// <summary>
        /// An empty filter would mean "every email in the archive". Require at least
        /// one narrowing criterion so a forgotten filter cannot turn into a full wipe.
        /// </summary>
        private static bool HasDeletionFilter(SearchViewModel model)
            => !string.IsNullOrWhiteSpace(model.SearchTerm)
               || model.FromDate.HasValue
               || model.ToDate.HasValue
               || model.SelectedAccountId.HasValue
               || !string.IsNullOrWhiteSpace(model.SelectedFolder);

        private static EmailDeletionFilter BuildDeletionFilter(SearchViewModel model, List<int>? allowedAccountIds)
            => new()
            {
                SearchTerm = string.IsNullOrWhiteSpace(model.SearchTerm) ? null : model.SearchTerm.Trim(),
                FromDate = model.FromDate,
                ToDate = model.ToDate,
                AccountId = model.SelectedAccountId,
                FolderName = string.IsNullOrWhiteSpace(model.SelectedFolder) ? null : model.SelectedFolder,
                IsOutgoing = model.IsOutgoing,
                AllowedAccountIds = allowedAccountIds
            };

        private static string DescribeFilter(SearchViewModel model)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(model.SearchTerm))
                parts.Add($"term:{model.SearchTerm.Trim()}");
            if (model.FromDate.HasValue)
                parts.Add($"from:{model.FromDate:yyyy-MM-dd}");
            if (model.ToDate.HasValue)
                parts.Add($"to:{model.ToDate:yyyy-MM-dd}");
            if (model.SelectedAccountId.HasValue)
                parts.Add($"account:{model.SelectedAccountId}");
            if (!string.IsNullOrWhiteSpace(model.SelectedFolder))
                parts.Add($"folder:{model.SelectedFolder}");
            if (model.IsOutgoing.HasValue)
                parts.Add($"direction:{(model.IsOutgoing.Value ? "out" : "in")}");
            return string.Join(", ", parts);
        }

        private static string Truncate(string value, int maxLength)
            => value.Length <= maxLength ? value : value.Substring(0, maxLength);

        private const int MaxDeletionReasonLength = 500;

        /// <summary>
        /// Validates the deletion reason against the policy and returns the trimmed value.
        /// Returns false with a user-facing error message when a reason is required but
        /// missing, or when the input exceeds the allowed length.
        /// </summary>
        private bool TryGetDeletionReason(string? input, out string? reason, out string? error)
        {
            reason = string.IsNullOrWhiteSpace(input) ? null : input.Trim();
            error = null;

            if (_deletionPolicy.RequireReason && reason == null)
            {
                error = _localizer["DeletionReasonRequired"].Value;
                return false;
            }

            if (reason != null && reason.Length > MaxDeletionReasonLength)
            {
                error = _localizer["DeletionReasonTooLong", MaxDeletionReasonLength].Value;
                return false;
            }

            return true;
        }

        // GET: Emails/EmailDeletionStatus
        [HttpGet]
        [SelfManagerRequired]
        public IActionResult EmailDeletionStatus(string jobId)
        {
            if (_emailDeletionService == null)
            {
                TempData["ErrorMessage"] = "Email deletion service is not available.";
                return RedirectToAction("Index");
            }
            
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = "Invalid job ID.";
                return RedirectToAction("Index");
            }
            
            var job = _emailDeletionService.GetJob(jobId);
            if (job == null)
            {
                TempData["ErrorMessage"] = "Email deletion job not found.";
                return RedirectToAction("Jobs");
            }
            
            return View(job);
        }
        
        // POST: Emails/CancelEmailDeletion
        [HttpPost]
        [ValidateAntiForgeryToken]
        [SelfManagerRequired]
        public IActionResult CancelEmailDeletion(string jobId, string? returnUrl = null)
        {
            if (_emailDeletionService == null)
            {
                TempData["ErrorMessage"] = "Email deletion service is not available.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }
            
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = "Invalid job ID.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            var job = _emailDeletionService.GetJob(jobId);
            var actingUser = _authService?.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = _authService?.IsCurrentUserAdmin(HttpContext) ?? false;

            // P2: only the job's owner (or an admin) may cancel it.
            if (job == null || !JobOwnership.MayCancel(actingUser, isAdmin, job.UserId))
            {
                TempData["ErrorMessage"] = "You may only cancel your own jobs.";
                return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
            }
            
            var success = _emailDeletionService.CancelJob(jobId);
            
            if (success)
            {
                TempData["SuccessMessage"] = "Email deletion job has been cancelled.";
            }
            else
            {
                TempData["ErrorMessage"] = "Could not cancel the email deletion job.";
            }
            
            return SafeRedirect(returnUrl, Url.Action("Jobs") ?? "/");
        }
        
        // POST: Emails/ExportSelected
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExportSelected(List<int> ids, string format = "EML", string? returnUrl = null)
        {
            if (ids == null || !ids.Any())
            {
                TempData["ErrorMessage"] = "No emails selected for export.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            _logger.LogInformation("ExportSelected called with {Count} emails in {Format} format", ids.Count, format);

            // Check if the selected emails export service is available
            if (_selectedEmailsExportService == null)
            {
                TempData["ErrorMessage"] = "Selected emails export is not available.";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }

            try
            {
                // Parse format parameter
                AccountExportFormat exportFormat;
                if (!Enum.TryParse<AccountExportFormat>(format, true, out exportFormat))
                {
                    exportFormat = AccountExportFormat.EML; // Default fallback
                    _logger.LogWarning("Invalid export format '{Format}' provided, falling back to EML", format);
                }

                // Get current user's allowed accounts for filtering
                List<int>? allowedAccountIds = null;
                var authService = HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
                var userService = HttpContext.RequestServices.GetService<IUserService>();

                if (authService != null && userService != null && !authService.IsCurrentUserAdmin(HttpContext))
                {
                    var username = authService.GetCurrentUserDisplayName(HttpContext);
                    var user = await userService.GetUserByUsernameAsync(username);
                    if (user != null)
                    {
                        var userAccounts = await userService.GetUserMailAccountsAsync(user.Id);
                        allowedAccountIds = userAccounts.Select(a => a.Id).ToList();
                    }
                }

                // Filter the email IDs based on user's allowed accounts
                if (allowedAccountIds != null)
                {
                    var allowedEmailIds = await _context.ArchivedEmails
                        .Where(e => ids.Contains(e.Id) && allowedAccountIds.Contains(e.MailAccountId))
                        .Select(e => e.Id)
                        .ToListAsync();

                    ids = allowedEmailIds;
                }

                if (!ids.Any())
                {
                    TempData["ErrorMessage"] = "You do not have access to any of the selected emails.";
                    return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
                }

                // Log the export action
                var currentUsername = _authService?.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername) && _accessLogService != null)
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Download, 
                        searchParameters: $"Started export of {ids.Count} selected emails in {exportFormat} format");
                }

                // Queue the export job with selected format
                var userId = HttpContext.User.Identity?.Name ?? "Anonymous";
                var jobId = _selectedEmailsExportService.QueueExport(ids, exportFormat, userId);

                TempData["SuccessMessage"] = $"Export job started with {ids.Count:N0} emails in {exportFormat} format. Job ID: {jobId}";

                return RedirectToAction("SelectedEmailsExportStatus", new { jobId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start selected emails export");
                TempData["ErrorMessage"] = $"Failed to start export: {ex.Message}";
                return SafeRedirect(returnUrl, Url.Action("Index") ?? "/");
            }
        }

        /// <summary>
        /// Removes the stored original of an email. Called <b>after</b> its row has been deleted:
        /// the metadata row goes with the email through the cascade, but a filesystem-backed
        /// original is a file outside the database that no cascade can reach. Deleting the bytes
        /// first would lose the original if the email deletion failed.
        /// </summary>
        private async Task DeleteStoredOriginalAsync(int emailId)
        {
        var rawMessageStore = HttpContext.RequestServices.GetService<IRawMessageStore>();
        if (rawMessageStore == null)
        {
            return;
        }

        try
        {
            await rawMessageStore.DeleteAsync(new[] { emailId });
        }
        catch (Exception ex)
        {
            // The email deletion must not fail because of this; the orphan collector
            // removes the leftover file on its next run.
            _logger.LogError(ex, "Could not delete the stored original of email {EmailId}", emailId);
        }
    }
}
}
