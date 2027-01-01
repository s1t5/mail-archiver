using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.ViewModels;
using MailArchiver.ViewModels;
using MailArchiver.Services;
using MailArchiver.Services.Providers;
using MailArchiver.Services.Shared;
using MailArchiver.Services.Mailcow;
using MailArchiver.Utilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Localization;

using MailArchiver.Attributes;

namespace MailArchiver.Controllers
{
    [SelfManagerRequired]
    public class MailAccountsController : Controller
    {
    private readonly MailArchiverDbContext _context;
    private readonly MailArchiver.Services.Core.EmailCoreService _emailCoreService;
    private readonly MailArchiver.Services.Factories.ProviderEmailServiceFactory _providerFactory;
    private readonly IGraphEmailService _graphEmailService;
    private readonly ILogger<MailAccountsController> _logger;
    private readonly BatchRestoreOptions _batchOptions;
    private readonly TenantManagementOptions _tenantManagementOptions;
    private readonly MailSyncOptions _mailSyncOptions;
    private readonly ISyncJobService _syncJobService;
    private readonly IMBoxImportService _mboxImportService;
    private readonly IEmlImportService _emlImportService;
    private readonly UploadOptions _uploadOptions;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IExportService _exportService;
    private readonly IAccessLogService _accessLogService;
    private readonly IMailAccountDeletionService _mailAccountDeletionService;
    private readonly IMsaOAuthService _msaOAuthService;
    private readonly MsaOAuthOptions _msaOptions;
    private readonly IAccountStorageService _accountStorageService;
    private readonly CsvImportOptions _csvImportOptions;
    private readonly MailcowProvisioningService _mailcowProvisioning;

    public MailAccountsController(
        MailArchiverDbContext context,
        MailArchiver.Services.Core.EmailCoreService emailCoreService,
        MailArchiver.Services.Factories.ProviderEmailServiceFactory providerFactory,
        IGraphEmailService graphEmailService,
        ILogger<MailAccountsController> logger,
        IOptions<BatchRestoreOptions> batchOptions,
        IOptions<TenantManagementOptions> tenantManagementOptions,
        ISyncJobService syncJobService,
        IMBoxImportService mboxImportService,
        IEmlImportService emlImportService,
        IOptions<UploadOptions> uploadOptions,
        IStringLocalizer<SharedResource> localizer,
        IServiceScopeFactory serviceScopeFactory,
        IExportService exportService,
        IAccessLogService accessLogService,
        IMailAccountDeletionService mailAccountDeletionService,
        IMsaOAuthService msaOAuthService,
        IOptions<MsaOAuthOptions> msaOptions,
        IAccountStorageService accountStorageService,
        IOptions<CsvImportOptions> csvImportOptions,
        IOptions<OffloadOptions> offloadOptions,
        IOptions<MailSyncOptions> mailSyncOptions,
        IBatchRestoreService batchRestoreService,
        MailcowProvisioningService mailcowProvisioning,
        MailArchiver.Utilities.DateTimeHelper dateTimeHelper)
    {
        _context = context;
        _emailCoreService = emailCoreService;
        _providerFactory = providerFactory;
        _graphEmailService = graphEmailService;
        _logger = logger;
        _batchOptions = batchOptions.Value;
        _tenantManagementOptions = tenantManagementOptions.Value;
        _mailSyncOptions = mailSyncOptions.Value;
        _syncJobService = syncJobService;
        _mboxImportService = mboxImportService;
        _emlImportService = emlImportService;
        _uploadOptions = uploadOptions.Value;
        _localizer = localizer;
        _serviceScopeFactory = serviceScopeFactory;
        _exportService = exportService;
        _accessLogService = accessLogService;
        _mailAccountDeletionService = mailAccountDeletionService;
        _msaOAuthService = msaOAuthService;
        _msaOptions = msaOptions.Value;
        _accountStorageService = accountStorageService;
        _csvImportOptions = csvImportOptions.Value;
        _offloadOptions = offloadOptions.Value;
        _batchRestoreService = batchRestoreService;
        _mailcowProvisioning = mailcowProvisioning;
        _dateTimeHelper = dateTimeHelper;
    }

        private readonly OffloadOptions _offloadOptions;
        private readonly IBatchRestoreService _batchRestoreService;
        private readonly MailArchiver.Utilities.DateTimeHelper _dateTimeHelper;

        private async Task PopulateMailcowViewDataAsync()
        {
            var authService = HttpContext.RequestServices.GetService<IAuthenticationService>();
            var isAdmin = authService?.IsCurrentUserAdmin(HttpContext) ?? false;
            ViewBag.IsAdmin = isAdmin;
            ViewBag.MailcowInstances = isAdmin
                ? await _context.MailcowInstances.OrderBy(x => x.Name).ToListAsync()
                : new List<MailcowInstance>();
        }

        private async Task PopulateMailcowAccountStateAsync(MailAccountViewModel model, int accountId)
        {
            model.IsMailcowManaged = false;
            var binding = await _context.MailcowMailboxes.Include(x => x.Instance)
                .FirstOrDefaultAsync(x => x.MailAccountId == accountId && !x.IsRevoked);
            if (binding == null) return;
            model.IsMailcowManaged = true;
            model.MailcowInstanceId = binding.InstanceId;
            model.MailcowInstanceName = binding.Instance?.Name;
        }

        private string LocalizeMailcow(MailcowException e)
            => _localizer[e.ResourceKey, e.ResourceArgs].Value;

        /// <summary>
        /// True when the caller may add a mail account. The documented role model
        /// (doc/UserManagement.md) grants this to admins and self-managers only.
        /// Fails closed when the authentication service is unavailable.
        /// </summary>
        private bool MayCreateMailAccount(IAuthenticationService? authService)
        {
            if (authService == null)
                return false;

            return authService.IsCurrentUserAdmin(HttpContext)
                || authService.IsCurrentUserSelfManager(HttpContext);
        }

        private async Task<bool> HasAccessToAccountAsync(int accountId)
        {
            // Use the authentication service to get user info properly. GetService instead of
            // GetRequiredService: the null case below is the documented fail-closed path.
            var authService = HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
            if (authService == null)
            {
                // Fails closed: without the authentication service the role of the caller is
                // unknown, so no account may be touched.
                _logger.LogWarning(
                    "Account access check without an authentication service; denying access to account {AccountId}",
                    accountId);
                return false;
            }

            var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = authService.IsCurrentUserAdmin(HttpContext);
            var isSelfManager = authService.IsCurrentUserSelfManager(HttpContext);

            _logger.LogInformation("HasAccessToAccountAsync - Current username: {Username}, IsAdmin: {IsAdmin}, IsSelfManager: {IsSelfManager}", 
                currentUsername, isAdmin, isSelfManager);

            // Admin users have access to all accounts
            if (isAdmin)
            {
                _logger.LogInformation("User is admin, granting access to account {AccountId}", accountId);
                return true;
            }

            // SelfManager users have access only to assigned accounts
            if (isSelfManager)
            {
                var hasAccess = await _context.MailAccounts
                    .AnyAsync(ma => ma.Id == accountId && ma.UserMailAccounts.Any(uma => uma.User.Username.ToLower() == currentUsername.ToLower()));
                _logger.LogInformation("User is SelfManager, access to account {AccountId}: {HasAccess}", accountId, hasAccess);
                return hasAccess;
            }

            // Other users have no access
            _logger.LogInformation("User has no special permissions, denying access to account {AccountId}", accountId);
            return false;
        }

        /// <summary>
        /// The acting user's account scope, taken from the resolver the REST API and the MCP
        /// server already delegate to, so the offload form does not grow a second notion of who
        /// may use which mailbox. Null means admin, i.e. every account; an empty list means none.
        /// </summary>
        private async Task<List<int>?> GetAllowedAccountIdsAsync()
            => await HttpContext.RequestServices.GetRequiredService<IAccountAccessResolver>()
                .GetAllowedAccountIdsAsync(HttpContext);

        // GET: MailAccounts
        public async Task<IActionResult> Index()
        {
            // Use the authentication service to get user info properly
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = authService.IsCurrentUserAdmin(HttpContext);
            var isSelfManager = authService.IsCurrentUserSelfManager(HttpContext);
            
            _logger.LogInformation("Current username: {Username}, IsAdmin: {IsAdmin}, IsSelfManager: {IsSelfManager}", 
                currentUsername, isAdmin, isSelfManager);

            IQueryable<MailAccount> mailAccountsQuery;

            // Check if user is admin (including legacy admin)
            if (isAdmin)
            {
                _logger.LogInformation("User is admin, showing all accounts");
                mailAccountsQuery = _context.MailAccounts;
            }
            else if (isSelfManager)
            {
                _logger.LogInformation("User is SelfManager, showing only assigned accounts");
                mailAccountsQuery = _context.MailAccounts
                    .Where(ma => ma.UserMailAccounts.Any(uma => uma.User.Username.ToLower() == currentUsername.ToLower()));
            }
            else
            {
                _logger.LogInformation("User has no special permissions, showing no accounts");
                mailAccountsQuery = _context.MailAccounts.Where(ma => false); // Empty query
            }

            var accounts = await mailAccountsQuery
                .OrderBy(a => a.Name)
                .ThenBy(a => a.Id)
                .Select(a => new MailAccountViewModel
                {
                    Id = a.Id,
                    Name = a.Name,
                    EmailAddress = a.EmailAddress,
                    ImapServer = a.ImapServer,
                    ImapPort = a.ImapPort,
                    Username = a.Username,
                    UseSSL = a.UseSSL,
                    IsEnabled = a.IsEnabled,
                    LastSync = a.LastSync,
                    DeleteAfterDays = a.DeleteAfterDays,
                    Provider = a.Provider,
                    EmailCount = a.ArchivedEmails.Count
                })
                .ToListAsync();

            _logger.LogInformation("Returning {Count} accounts for user {Username}", accounts.Count, currentUsername);

            // Speicherverbrauch pro Account befuellen (aus Cache)
            if (accounts.Count > 0)
            {
                var accountIds = accounts.Select(a => a.Id).ToList();
                var storageMap = await _accountStorageService.GetStorageForAccountsAsync(accountIds);
                foreach (var account in accounts)
                {
                    account.StorageUsed = storageMap.TryGetValue(account.Id, out var storage)
                        ? storage
                        : AccountStorageService.FormatFileSize(0);

                    var isSyncing = _syncJobService.IsAccountSyncing(account.Id);
                    account.IsSyncing = isSyncing;
                    account.IsSyncPending = !isSyncing
                        && account.Provider != ProviderType.IMPORT
                        && account.LastSync.HasValue
                        && account.LastSync.Value <= new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

                    var lastRun = _syncJobService.GetLastCompletedJobForAccount(account.Id);
                    account.LastRunHadIssues = lastRun != null
                        && ((!lastRun.FailuresAcknowledged && (lastRun.FailedEmails > 0 || lastRun.FailedFolders > 0))
                            || lastRun.MissingFolders > 0);
                }

                var mailcowBindings = (await _context.MailcowMailboxes
                    .Where(x => x.MailAccountId != null && !x.IsRevoked && accountIds.Contains(x.MailAccountId.Value))
                    .Select(x => new { x.MailAccountId, x.InstanceId, InstanceName = x.Instance.Name })
                    .ToListAsync())
                    .GroupBy(x => x.MailAccountId!.Value)
                    .ToDictionary(g => g.Key, g => g.First());
                foreach (var account in accounts)
                {
                    if (!mailcowBindings.TryGetValue(account.Id, out var binding)) continue;
                    account.IsMailcowManaged = true;
                    account.MailcowInstanceId = binding.InstanceId;
                    account.MailcowInstanceName = binding.InstanceName;
                }
            }

            return View(accounts);
        }

        // GET: MailAccounts/Details/5
        public async Task<IActionResult> Details(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // E-Mail-Anzahl abrufen
            var emailCount = await _emailCoreService.GetEmailCountByAccountAsync(id);

            var storageMap = await _accountStorageService.GetStorageForAccountsAsync(new List<int> { id });
            var storageUsed = storageMap.TryGetValue(id, out var storage)
                ? storage
                : AccountStorageService.FormatFileSize(0);

            var model = new MailAccountViewModel
            {
                Id = account.Id,
                Name = account.Name,
                EmailAddress = account.EmailAddress,
                ImapServer = account.ImapServer,
                ImapPort = account.ImapPort,
                Username = account.Username,
                UseSSL = account.UseSSL,
                LastSync = account.LastSync,
                IsEnabled = account.IsEnabled,
                DeleteAfterDays = account.DeleteAfterDays,
                Provider = account.Provider,
                ClientId = account.ClientId,
                TenantId = account.TenantId,
                ExcludedFolders = account.ExcludedFolders,
                LocalRetentionDays = account.LocalRetentionDays,
                StorageUsed = storageUsed,
                MsaClientId = account.Provider == ProviderType.MSA ? account.ClientId : null,
                MsaIsAuthorized = account.Provider == ProviderType.MSA && !string.IsNullOrEmpty(account.OAuthRefreshToken),
                MsaTokenExpiry = account.OAuthTokenExpiry,
            };

            var isSyncing = _syncJobService.IsAccountSyncing(account.Id);
            model.IsSyncing = isSyncing;
            model.IsSyncPending = !isSyncing
                && account.Provider != ProviderType.IMPORT
                && account.LastSync <= new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            ViewBag.EmailCount = emailCount;

            // The installation-wide exclusions apply on top of the account's own and are otherwise
            // invisible, so a folder can go unsynced with no explanation anywhere in the UI.
            ViewBag.GlobalExcludedFolders = _mailSyncOptions.GlobalExcludedFolders;

            // Same reason: an entry reaching downwards is invisible in a list of bare folder names.
            ViewBag.ExcludeSubfolders = _mailSyncOptions.ExcludeSubfolders;

            // The last run that reached an end, so the page can say what happened rather than only
            // when it happened. Null right after a restart, which the view says out loud instead of
            // pretending the account is fine.
            ViewBag.LastRun = _syncJobService.GetLastCompletedJobForAccount(account.Id);

            return View(model);
        }

        // GET: MailAccounts/Create
        public async Task<IActionResult> Create()
        {
            // SECURITY: only administrators and self-managers may add mail accounts.
            var authService = HttpContext.RequestServices.GetService<IAuthenticationService>();
            if (!MayCreateMailAccount(authService))
            {
                _logger.LogWarning("User {Username} attempted to open the mail account form without the required role",
                    authService?.GetCurrentUserDisplayName(HttpContext));
                return Forbid();
            }

            await PopulateMailcowViewDataAsync();
            ViewBag.MsaHasDefaultClientId = _msaOptions.HasDefaultClientId;
            var model = new CreateMailAccountViewModel
            {
                ImapPort = 993, // Standard values
                UseSSL = true,
                Provider = ProviderType.IMAP,
                ImportEntireTenant = true,
                ImportAllTenantMailboxes = true,
                SkipDisabledMailboxes = true
            };
            return View(model);
        }

        // POST: MailAccounts/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateMailAccountViewModel model)
        {
            // SECURITY: the POST used to rely on the view hiding the button. A standard
            // user could post directly and create an account with an arbitrary IMAP
            // server, which also gives an outbound connection primitive.
            var roleAuthService = HttpContext.RequestServices.GetService<IAuthenticationService>();
            if (!MayCreateMailAccount(roleAuthService))
            {
                _logger.LogWarning("User {Username} attempted to create a mail account without the required role",
                    roleAuthService?.GetCurrentUserDisplayName(HttpContext));
                return Forbid();
            }

            if (model.MailcowSelected)
            {
                var mailcowAuth = HttpContext.RequestServices.GetService<IAuthenticationService>();
                if (mailcowAuth == null || !mailcowAuth.IsCurrentUserAdmin(HttpContext)) return Forbid();
                return model.MailcowInstanceId is int instanceId
                    ? RedirectToAction("Mailboxes", "Mailcow", new { id = instanceId })
                    : RedirectToAction("Index", "Mailcow");
            }

            await PopulateMailcowViewDataAsync();

            // When a default MSA ClientId is configured, per-account ClientId is optional.
            // When it is NOT configured, the per-account ClientId is required (validated below).
            if (model.Provider == ProviderType.MSA && !_msaOptions.HasDefaultClientId
                && string.IsNullOrWhiteSpace(model.MsaClientId))
            {
                ModelState.AddModelError("MsaClientId",
                    _localizer["MsaClientIdRequired"].Value);
            }

            ViewBag.MsaHasDefaultClientId = _msaOptions.HasDefaultClientId;

            if (ModelState.IsValid)
            {
                if (model.Provider == ProviderType.M365 && model.ImportEntireTenant)
                {
                    return await CreateM365TenantAccountsAsync(model);
                }

                var account = new MailAccount
                {
                    Name = model.Name ?? string.Empty,
                    EmailAddress = model.EmailAddress ?? string.Empty,
                    ImapServer = model.Provider == ProviderType.IMAP ? model.ImapServer
                                 : model.Provider == ProviderType.MSA ? "outlook.office365.com"
                                 : null,
                    ImapPort = model.Provider == ProviderType.IMAP ? model.ImapPort
                               : model.Provider == ProviderType.MSA ? 993
                               : null,
                    Username = model.Provider == ProviderType.IMAP ? model.Username : null,
                    Password = model.Provider == ProviderType.IMAP ? model.Password : null,
                    UseSSL = model.Provider == ProviderType.IMAP ? model.UseSSL : true,
                    IsEnabled = model.IsEnabled,
                    Provider = model.Provider,
                    // For MSA: store the per-account ClientId only when one was entered.
                    // When empty, the MsaOAuthService resolves the configured default at runtime.
                    ClientId = model.Provider == ProviderType.M365 ? model.ClientId
                               : model.Provider == ProviderType.MSA ? model.MsaClientId
                               : null,
                    ClientSecret = model.Provider == ProviderType.M365 ? model.ClientSecret
                                   : model.Provider == ProviderType.MSA ? model.MsaClientSecret
                                   : null,
                    TenantId = model.Provider == ProviderType.M365 ? model.TenantId : null,
                    ExcludedFolders = string.Empty,
                    DeleteAfterDays = model.DeleteAfterDays,
                    LocalRetentionDays = model.LocalRetentionDays,
                    SyncIntervalMinutes = model.SyncIntervalMinutes,
                    FullSyncIntervalHours = model.FullSyncIntervalHours,
                    LastSync = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                };

                // Validate local retention policy
                if (account.LocalRetentionDays.HasValue && !account.DeleteAfterDays.HasValue)
                {
                    ModelState.AddModelError("LocalRetentionDays", 
                        _localizer["LocalRetentionRequiresServerRetention"].Value);
                    return View(model);
                }
                
                if (account.LocalRetentionDays.HasValue && account.DeleteAfterDays.HasValue &&
                    account.LocalRetentionDays.Value < account.DeleteAfterDays.Value)
                {
                    ModelState.AddModelError("LocalRetentionDays", 
                        _localizer["LocalRetentionMustBeGreaterOrEqual"].Value);
                    return View(model);
                }

                // Copying a stored M365 app secret hands a tenant-wide credential to the new
                // mailbox, so only an administrator may create an account that way.
                if (model.Provider == ProviderType.M365
                    && model.CopyCredentialsFromAccountId.HasValue
                    && !(HttpContext.RequestServices.GetService<IAuthenticationService>()
                         ?.IsCurrentUserAdmin(HttpContext) ?? false))
                {
                    ModelState.AddModelError(nameof(model.CopyCredentialsFromAccountId),
                        _localizer["M365StoredSecretAdminOnly"].Value);
                    return View(model);
                }

                // SECURITY: If the user chose to copy credentials from an existing M365 account,
                // copy the client secret server-side so it never travels to the browser.
                if (model.Provider == ProviderType.M365 &&
                    model.CopyCredentialsFromAccountId.HasValue &&
                    string.IsNullOrWhiteSpace(model.ClientSecret))
                {
                    var sourceAccountId = model.CopyCredentialsFromAccountId.Value;
                    if (await HasAccessToAccountAsync(sourceAccountId))
                    {
                        var sourceAccount = await _context.MailAccounts.FindAsync(sourceAccountId);
                        if (sourceAccount != null && sourceAccount.Provider == ProviderType.M365)
                        {
                            account.ClientSecret = sourceAccount.ClientSecret;
                            _logger.LogInformation(
                                "Copying M365 client secret from account {SourceAccountId} to new account {NewAccountEmail}",
                                sourceAccountId, account.EmailAddress);
                        }
                        else
                        {
                            _logger.LogWarning(
                                "Cannot copy M365 credentials: source account {SourceAccountId} not found or not M365",
                                sourceAccountId);
                        }
                    }
                    else
                    {
                        _logger.LogWarning(
                            "User attempted to copy M365 credentials from account {SourceAccountId} without access",
                            sourceAccountId);
                    }
                }

                try
                {
                    _logger.LogInformation("Creating new account: {Name}, Provider: {Provider}",
                        model.Name, model.Provider);

                    // Test connection before saving (only for IMAP; M365 and MSA use OAuth and can't be tested this way)
                    if (account.Provider == ProviderType.IMAP)
                    {
                        _logger.LogInformation("Testing connection for account: {Name}, Server: {Server}:{Port}",
                            model.Name, model.ImapServer, model.ImapPort);
                        var imapService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.Providers.ImapEmailService>();
                        var connectionResult = await imapService.TestConnectionAsync(account);
                        if (!connectionResult)
                        {
                            _logger.LogWarning("Connection test failed for account {Name}", model.Name);
                            ModelState.AddModelError("", _localizer["EmailAccountError"]);
                            return View(model);
                        }
                    }

                    _logger.LogInformation("Saving account to database");
                    _context.MailAccounts.Add(account);
                    await _context.SaveChangesAsync();

                    // Auto-assign the account to the current user if they are a SelfManager (not Admin)
                    var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                    var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                    var currentUser = await _context.Users
                        .FirstOrDefaultAsync(u => u.Username.ToLower() == currentUsername.ToLower());
                    
                    if (currentUser != null && !currentUser.IsAdmin && currentUser.IsSelfManager)
                    {
                        var userMailAccount = new UserMailAccount
                        {
                            UserId = currentUser.Id,
                            MailAccountId = account.Id
                        };
                        _context.UserMailAccounts.Add(userMailAccount);
                        await _context.SaveChangesAsync();
                        _logger.LogInformation("Auto-assigned account {AccountName} to SelfManager user {Username}", 
                            account.Name, currentUser.Username);
                    }

                    // Log the account creation action
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                            searchParameters: $"Created mail account: {account.Name}",
                            mailAccountId: account.Id);
                    }
                    
                    TempData["SuccessMessage"] = _localizer["EmailAccountCreateSuccess"].Value;

                    // For MSA accounts, redirect directly to the device-code authorization page
                    // so the user can authenticate immediately — no Edit round-trip needed.
                    if (account.Provider == ProviderType.MSA)
                    {
                        return RedirectToAction(nameof(AuthorizeMsaDevice), new { id = account.Id });
                    }

                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating email account: {Message}", ex.Message);
                    ModelState.AddModelError("", $"{_localizer["ErrorOccurred"]}: {ex.Message}");
                    return View(model);
                }
            }

            // Wenn ModelState ungültig ist, zurück zur Ansicht mit Fehlern
            return View(model);
        }

        private async Task<IActionResult> CreateM365TenantAccountsAsync(CreateMailAccountViewModel model)
        {
            if (model.LocalRetentionDays.HasValue && !model.DeleteAfterDays.HasValue)
            {
                ModelState.AddModelError("LocalRetentionDays",
                    _localizer["LocalRetentionRequiresServerRetention"].Value);
                return View("Create", model);
            }

            if (model.LocalRetentionDays.HasValue && model.DeleteAfterDays.HasValue &&
                model.LocalRetentionDays.Value < model.DeleteAfterDays.Value)
            {
                ModelState.AddModelError("LocalRetentionDays",
                    _localizer["LocalRetentionMustBeGreaterOrEqual"].Value);
                return View("Create", model);
            }

            try
            {
                _logger.LogInformation("Importing all M365 tenant mailboxes for tenant {TenantId}", model.TenantId);

                // ModelState validated the M365 credential fields above; the action is only
                // reached when validation passed.
                var tenantUsers = await _graphEmailService.GetTenantMailboxUsersAsync(
                    model.ClientId!,
                    model.ClientSecret!,
                    model.TenantId!,
                    includeDisabled: !model.SkipDisabledMailboxes);

                var tenantMailboxes = tenantUsers
                    .Select(user => new
                    {
                        Name = string.IsNullOrWhiteSpace(user.DisplayName)
                            ? user.UserPrincipalName ?? user.Mail ?? model.Name ?? _localizer["M365MailboxDefaultName"].Value
                            : user.DisplayName,
                        EmailAddress = string.IsNullOrWhiteSpace(user.Mail)
                            ? user.UserPrincipalName
                            : user.Mail
                    })
                    .Where(user => !string.IsNullOrWhiteSpace(user.EmailAddress))
                    .GroupBy(user => user.EmailAddress!.Trim().ToLowerInvariant())
                    .Select(group => group.First())
                    .ToList();

                if (tenantMailboxes.Count == 0)
                {
                    ModelState.AddModelError("", _localizer["NoEnabledM365UsersFound"].Value);
                    return View("Create", model);
                }

                var mailboxAddresses = tenantMailboxes
                    .Select(mailbox => mailbox.EmailAddress!.Trim().ToLowerInvariant())
                    .ToList();

                var existingAddresses = await _context.MailAccounts
                    .Where(account => account.Provider == ProviderType.M365 && mailboxAddresses.Contains(account.EmailAddress.ToLower()))
                    .Select(account => account.EmailAddress.ToLower())
                    .ToListAsync();

                var selectedAddressSet = model.ImportAllTenantMailboxes
                    ? null
                    : model.SelectedM365Mailboxes
                        .Select(address => address.Trim().ToLowerInvariant())
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var selectedMailboxCount = selectedAddressSet?.Count ?? tenantMailboxes.Count;
                var accountNamePrefix = model.Name!.Trim();
                var existingAddressSet = existingAddresses.ToHashSet(StringComparer.OrdinalIgnoreCase);
                var accountsToCreate = tenantMailboxes
                    .Where(mailbox => selectedAddressSet == null || selectedAddressSet.Contains(mailbox.EmailAddress!.Trim().ToLowerInvariant()))
                    .Where(mailbox => !existingAddressSet.Contains(mailbox.EmailAddress!))
                    .Select(mailbox => new MailAccount
                    {
                        Name = $"{accountNamePrefix} - <{mailbox.EmailAddress}>",
                        EmailAddress = mailbox.EmailAddress!,
                        UseSSL = model.UseSSL,
                        IsEnabled = model.IsEnabled,
                        Provider = ProviderType.M365,
                        ClientId = model.ClientId,
                        ClientSecret = model.ClientSecret,
                        TenantId = model.TenantId,
                        ExcludedFolders = string.Empty,
                        DeleteAfterDays = model.DeleteAfterDays,
                        LocalRetentionDays = model.LocalRetentionDays,
                        SyncIntervalMinutes = model.SyncIntervalMinutes,
                        FullSyncIntervalHours = model.FullSyncIntervalHours,
                        LastSync = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                    })
                    .ToList();

                if (accountsToCreate.Count == 0)
                {
                    TempData["SuccessMessage"] = _localizer["AllSelectedM365TenantMailboxesAlreadyExist", selectedMailboxCount].Value;
                    return RedirectToAction(nameof(Index));
                }

                _context.MailAccounts.AddRange(accountsToCreate);
                await _context.SaveChangesAsync();

                var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                var currentUser = await _context.Users
                    .FirstOrDefaultAsync(user => user.Username.ToLower() == currentUsername.ToLower());

                if (currentUser != null && !currentUser.IsAdmin && currentUser.IsSelfManager)
                {
                    _context.UserMailAccounts.AddRange(accountsToCreate.Select(account => new UserMailAccount
                    {
                        UserId = currentUser.Id,
                        MailAccountId = account.Id
                    }));
                    await _context.SaveChangesAsync();

                    _logger.LogInformation("Auto-assigned {Count} M365 tenant accounts to SelfManager user {Username}",
                        accountsToCreate.Count, currentUser.Username);
                }

                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                        searchParameters: $"Imported {accountsToCreate.Count} M365 tenant mail accounts for tenant {model.TenantId}");
                }

                TempData["SuccessMessage"] = _localizer["ImportedM365TenantAccounts", accountsToCreate.Count, selectedMailboxCount - accountsToCreate.Count].Value;
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importing M365 tenant accounts: {Message}", ex.Message);
                ModelState.AddModelError("", _localizer["M365TenantAccountsCouldNotBeImported"].Value);
                return View("Create", model);
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ListM365TenantMailboxes(
            [FromForm] string clientId,
            [FromForm] string clientSecret,
            [FromForm] string tenantId,
            [FromForm] bool skipDisabledMailboxes = true)
        {
            if (string.IsNullOrWhiteSpace(clientId) ||
                string.IsNullOrWhiteSpace(clientSecret) ||
                string.IsNullOrWhiteSpace(tenantId))
            {
                return Json(new
                {
                    success = false,
                    message = _localizer["M365TenantCredentialsRequired"].Value
                });
            }

            try
            {
                var tenantUsers = await _graphEmailService.GetTenantMailboxUsersAsync(
                    clientId,
                    clientSecret,
                    tenantId,
                    includeDisabled: !skipDisabledMailboxes);

                var tenantMailboxes = tenantUsers
                    .Select(user => new
                    {
                        DisplayName = string.IsNullOrWhiteSpace(user.DisplayName)
                            ? user.UserPrincipalName ?? user.Mail ?? _localizer["M365MailboxDefaultName"].Value
                            : user.DisplayName,
                        EmailAddress = string.IsNullOrWhiteSpace(user.Mail)
                            ? user.UserPrincipalName
                            : user.Mail,
                        IsDisabled = user.AccountEnabled == false
                    })
                    .Where(user => !string.IsNullOrWhiteSpace(user.EmailAddress))
                    .GroupBy(user => user.EmailAddress!.Trim().ToLowerInvariant())
                    .Select(group => group.First())
                    .OrderBy(user => user.EmailAddress)
                    .ToList();

                var mailboxAddresses = tenantMailboxes
                    .Select(mailbox => mailbox.EmailAddress!.Trim().ToLowerInvariant())
                    .ToList();

                var existingAddresses = await _context.MailAccounts
                    .Where(account => account.Provider == ProviderType.M365 && mailboxAddresses.Contains(account.EmailAddress.ToLower()))
                    .Select(account => account.EmailAddress.ToLower())
                    .ToListAsync();
                var existingAddressSet = existingAddresses.ToHashSet(StringComparer.OrdinalIgnoreCase);

                return Json(new
                {
                    success = true,
                    mailboxes = tenantMailboxes.Select(mailbox => new
                    {
                        displayName = mailbox.DisplayName,
                        emailAddress = mailbox.EmailAddress,
                        isDisabled = mailbox.IsDisabled,
                        alreadyExists = existingAddressSet.Contains(mailbox.EmailAddress!)
                    })
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing M365 tenant mailboxes: {Message}", ex.Message);
                return Json(new
                {
                    success = false,
                    message = _localizer["M365TenantMailboxesCouldNotBeListed"].Value
                });
            }
        }

        // GET: MailAccounts/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            var model = new MailAccountViewModel
            {
                Id = account.Id,
                Name = account.Name,
                EmailAddress = account.EmailAddress,
                ImapServer = account.ImapServer,
                ImapPort = account.ImapPort,
                Username = account.Username,
                UseSSL = account.UseSSL,
                IsEnabled = account.IsEnabled,
                LastSync = account.LastSync,
                ExcludedFolders = account.ExcludedFolders,
                DeleteAfterDays = account.DeleteAfterDays,
                LocalRetentionDays = account.LocalRetentionDays,
                SyncIntervalMinutes = account.SyncIntervalMinutes,
                FullSyncIntervalHours = account.FullSyncIntervalHours,
                Provider = account.Provider,
                ClientId = account.ClientId,
                ClientSecret = account.ClientSecret,
                TenantId = account.TenantId,
                MsaClientId = account.Provider == ProviderType.MSA ? account.ClientId : null,
                MsaIsAuthorized = account.Provider == ProviderType.MSA && !string.IsNullOrEmpty(account.OAuthRefreshToken),
                MsaTokenExpiry = account.OAuthTokenExpiry,
            };

            var isSyncing = _syncJobService.IsAccountSyncing(account.Id);
            model.IsSyncing = isSyncing;
            model.IsSyncPending = !isSyncing
                && account.Provider != ProviderType.IMPORT
                && account.LastSync <= new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            // Set ViewBag properties
            ViewBag.Provider = account.Provider;
            ViewBag.MsaHasDefaultClientId = _msaOptions.HasDefaultClientId;
            
            // Note: Folders are now loaded on-demand via AJAX to improve page load performance
            // The GetFoldersForExclusion endpoint handles folder loading when the user clicks the
            // "Load Folders" button, and marks the ones the installation-wide list already covers.

            // Shown read-only next to the account's own list: this is where somebody asks whether
            // they still need to add Kalender, and the answer is usually no.
            ViewBag.GlobalExcludedFolders = _mailSyncOptions.GlobalExcludedFolders;

            // The picker decides in the browser which folders the account's own entries already
            // cover, because that list changes with every click and a round trip per click would be
            // absurd. It needs the same switch the matcher gets, or it would claim a reach the sync
            // does not have.
            ViewBag.ExcludeSubfolders = _mailSyncOptions.ExcludeSubfolders;

            await PopulateMailcowViewDataAsync();
            await PopulateMailcowAccountStateAsync(model, id);

            return View(model);
        }

        // POST: MailAccounts/ToggleEnabled/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleEnabled(int id)
        {
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // Store the current status before toggling for logging
            bool wasEnabled = account.IsEnabled;

            // Toggle the enabled status
            account.IsEnabled = !account.IsEnabled;
            await _context.SaveChangesAsync();

            // Log the account enable/disable action
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
            if (!string.IsNullOrEmpty(currentUsername))
            {
                await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                    searchParameters: $"{(account.IsEnabled ? "Enabled" : "Disabled")} mail account: {account.Name}",
                    mailAccountId: account.Id);
            }

            // Correct message based on the NEW status (after toggling)
            TempData["SuccessMessage"] = account.IsEnabled
                ? _localizer["EmailAccountEnabled", account.Name].Value
                : _localizer["EmailAccountDisabled", account.Name].Value;

            return RedirectToAction(nameof(Index));
        }

        // POST: MailAccounts/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, MailAccountViewModel model, bool ApplyToAllDomainAccounts = false)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var isAdminUser = HttpContext.RequestServices.GetService<IAuthenticationService>()?
                .IsCurrentUserAdmin(HttpContext) ?? false;
            var activeMailcowBinding = await _context.MailcowMailboxes.Include(x => x.Instance)
                .FirstOrDefaultAsync(x => x.MailAccountId == id && !x.IsRevoked);
            var mailcowDetached = false;

            if (model.LocalRetentionDays.HasValue && !model.DeleteAfterDays.HasValue)
                ModelState.AddModelError(nameof(model.LocalRetentionDays), _localizer["LocalRetentionRequiresServerRetention"].Value);
            if (model.LocalRetentionDays.HasValue && model.DeleteAfterDays.HasValue &&
                model.LocalRetentionDays.Value < model.DeleteAfterDays.Value)
                ModelState.AddModelError(nameof(model.LocalRetentionDays), _localizer["LocalRetentionMustBeGreaterOrEqual"].Value);

            if (model.LinkToMailcow)
            {
                if (!isAdminUser) return Forbid();
                if (model.MailcowInstanceId is not int mailcowInstanceId)
                {
                    ModelState.AddModelError(nameof(model.MailcowInstanceId), _localizer["MailcowSelectInstance"].Value);
                }
                else
                {
                    var instance = await _context.MailcowInstances.FindAsync(mailcowInstanceId);
                    var account = await _context.MailAccounts.FindAsync(id);
                    if (account == null) return NotFound();
                    if (instance == null)
                    {
                        ModelState.AddModelError(nameof(model.MailcowInstanceId), _localizer["MailcowSelectInstance"].Value);
                    }
                    else
                    {
                        if (account.Provider != ProviderType.IMAP)
                            ModelState.AddModelError("", _localizer["MailcowOnlyImapAccounts"].Value);
                        if (activeMailcowBinding != null && activeMailcowBinding.InstanceId != mailcowInstanceId)
                            ModelState.AddModelError("", _localizer["MailcowAccountAlreadyLinked"].Value);
                        model.Provider = ProviderType.IMAP;
                        model.EmailAddress = account.EmailAddress;
                        model.ImapServer = instance.ImapHost;
                        model.ImapPort = instance.ImapPort;
                        model.Username = account.EmailAddress;
                        model.Password = null;
                        model.UseSSL = true;
                        ModelState.Remove(nameof(model.EmailAddress));
                        ModelState.Remove(nameof(model.ImapServer));
                        ModelState.Remove(nameof(model.ImapPort));
                        ModelState.Remove(nameof(model.Username));
                        ModelState.Remove(nameof(model.Password));
                    }
                }
            }
            else if (activeMailcowBinding != null && model.LeaveMailcow)
            {
                if (!isAdminUser) return Forbid();
                if (model.Provider == ProviderType.IMAP && string.IsNullOrEmpty(model.Password))
                {
                    ModelState.AddModelError(nameof(model.Password), _localizer["MailcowNewImapPasswordRequired"].Value);
                }
                else if (ModelState.IsValid)
                {
                    var account = await _context.MailAccounts.FindAsync(id);
                    if (account == null) return NotFound();
                    try
                    {
                        await _mailcowProvisioning.DetachAsync(account, HttpContext.RequestAborted);
                        mailcowDetached = true;
                        var username = HttpContext.RequestServices
                            .GetService<MailArchiver.Services.IAuthenticationService>()?
                            .GetCurrentUserDisplayName(HttpContext);
                        if (!string.IsNullOrEmpty(username))
                        {
                            await _accessLogService.LogAccessAsync(username, AccessLogType.Account,
                                searchParameters: $"Detached mail account '{account.Name}' from Mailcow (app password revoked)",
                                mailAccountId: account.Id);
                        }
                    }
                    catch (MailcowException e)
                    {
                        _logger.LogWarning(e, "Detaching mail account {AccountId} from Mailcow failed", id);
                        ModelState.AddModelError("", LocalizeMailcow(e));
                    }
                    catch (DbUpdateException)
                    {
                        _logger.LogWarning("Detaching mail account {AccountId} from Mailcow conflicted", id);
                        ModelState.AddModelError("", _localizer["MailcowConcurrentChange"].Value);
                    }
                }
            }
            else if (activeMailcowBinding != null)
            {
                // Keep the account Mailcow-managed while editing non-credential fields.
                var account = await _context.MailAccounts.FindAsync(id);
                if (account == null) return NotFound();
                model.Provider = account.Provider;
                model.EmailAddress = account.EmailAddress;
                model.ImapServer = account.ImapServer;
                model.ImapPort = account.ImapPort;
                model.Username = account.Username;
                model.Password = null;
                model.UseSSL = account.UseSSL;
                ModelState.Remove(nameof(model.EmailAddress));
                ModelState.Remove(nameof(model.ImapServer));
                ModelState.Remove(nameof(model.ImapPort));
                ModelState.Remove(nameof(model.Username));
                ModelState.Remove(nameof(model.Password));
            }

            // Remove password validation if left blank
            if (string.IsNullOrEmpty(model.Password))
            {
                ModelState.Remove("Password");
            }

            ViewBag.MsaHasDefaultClientId = _msaOptions.HasDefaultClientId;
            ViewBag.GlobalExcludedFolders = _mailSyncOptions.GlobalExcludedFolders;
            ViewBag.ExcludeSubfolders = _mailSyncOptions.ExcludeSubfolders;

            // For MSA without a configured default ClientId, a per-account ClientId is required.
            if (model.Provider == ProviderType.MSA && !_msaOptions.HasDefaultClientId
                && string.IsNullOrWhiteSpace(model.MsaClientId)
                && string.IsNullOrWhiteSpace(model.ClientId))
            {
                ModelState.AddModelError("MsaClientId",
                    _localizer["MsaClientIdRequired"].Value);
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var account = await _context.MailAccounts.FindAsync(id);
                    if (account == null)
                    {
                        return NotFound();
                    }

                    // Read the provider that was stored before this edit: the branches below need it to
                    // decide whether a credential left behind by the old provider has to be dropped.
                    var previousProvider = account.Provider;

                    // A stored M365 app secret is tenant-wide: retargeting the mailbox of an
                    // account that carries one is an administrator action, not a self-manager one.
                    if (!isAdminUser
                        && previousProvider == ProviderType.M365
                        && !string.IsNullOrEmpty(account.ClientSecret)
                        && !string.Equals(model.EmailAddress, account.EmailAddress, StringComparison.OrdinalIgnoreCase))
                    {
                        ModelState.AddModelError(nameof(model.EmailAddress),
                            _localizer["M365StoredSecretAdminOnly"].Value);
                        return View(model);
                    }

                    account.Name = model.Name;
                    account.EmailAddress = model.EmailAddress;
                    account.ImapServer = model.Provider == ProviderType.IMAP ? model.ImapServer
                                         : model.Provider == ProviderType.MSA ? "outlook.office365.com"
                                         : null;
                    account.ImapPort = model.Provider == ProviderType.IMAP ? model.ImapPort
                                       : model.Provider == ProviderType.MSA ? 993
                                       : null;
                    // For MSA the Username holds the authorized identity captured from the
                    // OAuth id_token — it must survive edits and is never user-editable.
                    account.Username = model.Provider == ProviderType.IMAP ? model.Username
                                       : model.Provider == ProviderType.MSA ? account.Username
                                       : null;
                    account.IsEnabled = model.IsEnabled;
                    account.Provider = model.Provider;

                    // Remember whether the M365 secret came from the submitted form or fell back to the
                    // stored value below: the domain bulk update may only forward a stored secret
                    // for an administrator, a self-manager only forwards a secret they entered.
                    var submittedSecret = model.Provider == ProviderType.M365
                        && !string.IsNullOrEmpty(model.ClientSecret);

                    if (model.Provider == ProviderType.M365)
                    {
                        account.ClientId = model.ClientId;
                        account.TenantId = model.TenantId;
                        if (!string.IsNullOrEmpty(model.ClientSecret))
                            account.ClientSecret = model.ClientSecret;
                        // Switching away from MSA: invalidate cached MSA OAuth tokens
                        account.OAuthAccessToken = null;
                        account.OAuthRefreshToken = null;
                        account.OAuthTokenExpiry = null;
                    }
                    else if (model.Provider == ProviderType.MSA)
                    {
                        var clientSecretChanged = !string.IsNullOrEmpty(model.MsaClientSecret);

                        if (!string.IsNullOrEmpty(model.MsaClientId))
                        {
                            // User entered an override ClientId. Clear tokens only if it changed.
                            var clientIdChanged = model.MsaClientId != account.ClientId;
                            account.ClientId = model.MsaClientId;
                            if (clientIdChanged)
                            {
                                // New app registration — all tokens are invalid
                                account.OAuthAccessToken = null;
                                account.OAuthTokenExpiry = null;
                                account.OAuthRefreshToken = null;
                            }
                            else if (clientSecretChanged)
                            {
                                // New secret — only cached access token needs refresh
                                account.OAuthAccessToken = null;
                                account.OAuthTokenExpiry = null;
                            }
                        }
                        else if (_msaOptions.HasDefaultClientId)
                        {
                            // No override entered → fall back to the shared default ClientId.
                            // Clearing a previous override is itself a credential change.
                            var clientIdChanged = account.ClientId != null;
                            account.ClientId = null;
                            if (clientIdChanged)
                            {
                                account.OAuthAccessToken = null;
                                account.OAuthTokenExpiry = null;
                                account.OAuthRefreshToken = null;
                            }
                        }
                        // else: no override entered and no default configured → keep existing account.ClientId.

                        if (clientSecretChanged)
                        {
                            account.ClientSecret = model.MsaClientSecret;
                        }
                        else if (_msaOptions.HasDefaultClientId || previousProvider != ProviderType.MSA)
                        {
                            // No new secret entered. The stored one must not survive this edit when
                            //   - the shared default ClientId is used (a public client takes no secret), or
                            //   - the account comes from another provider (e.g. an M365 secret never
                            //     belongs to an MSA app registration).
                            // Otherwise the old secret would be sent as client_secret on every refresh.
                            account.ClientSecret = null;
                        }
                        account.TenantId = null;
                    }
                    else
                    {
                        account.ClientId = null;
                        account.ClientSecret = null;
                        account.TenantId = null;
                        // Switching away from MSA: invalidate cached MSA OAuth tokens
                        account.OAuthAccessToken = null;
                        account.OAuthRefreshToken = null;
                        account.OAuthTokenExpiry = null;
                    }

                    // Only update password if provided
                    if (!string.IsNullOrEmpty(model.Password))
                    {
                        account.Password = model.Password;
                    }

                    account.UseSSL = model.Provider == ProviderType.MSA ? true : model.UseSSL;
                    account.ExcludedFolders = model.ExcludedFolders ?? string.Empty;
                    account.DeleteAfterDays = model.DeleteAfterDays;
                    account.LocalRetentionDays = model.LocalRetentionDays;
                    account.SyncIntervalMinutes = model.SyncIntervalMinutes;
                    account.FullSyncIntervalHours = model.FullSyncIntervalHours;

                    // Validate local retention policy
                    if (account.LocalRetentionDays.HasValue && !account.DeleteAfterDays.HasValue)
                    {
                        ModelState.AddModelError("LocalRetentionDays", 
                            _localizer["LocalRetentionRequiresServerRetention"].Value);
                        return View(model);
                    }
                    
                    if (account.LocalRetentionDays.HasValue && account.DeleteAfterDays.HasValue &&
                        account.LocalRetentionDays.Value < account.DeleteAfterDays.Value)
                    {
                        ModelState.AddModelError("LocalRetentionDays", 
                            _localizer["LocalRetentionMustBeGreaterOrEqual"].Value);
                        return View(model);
                    }

                    // Test connection before saving (only for IMAP accounts)
                    if (!string.IsNullOrEmpty(model.Password) && account.Provider == ProviderType.IMAP)
                    {
                        var provider = await _providerFactory.GetServiceForAccountAsync(account.Id);

                        var connectionResult = await provider.TestConnectionAsync(account);
                        if (!connectionResult)
                        {
                            ModelState.AddModelError("", _localizer["EmailAccountError"]);
                            return View(model);
                        }
                    }

                    await _context.SaveChangesAsync();
                    
                    // Log the account update action
                    var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                    var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                            searchParameters: $"Updated mail account: {account.Name}",
                            mailAccountId: account.Id);
                    }
                    
                    // Handle bulk update if requested
                    if (ApplyToAllDomainAccounts && account.Provider == ProviderType.M365)
                    {
                        _logger.LogInformation("Bulk update requested for account {AccountId} ({AccountName})", account.Id, account.Name);
                        
                        var domain = ExtractDomain(account.EmailAddress);
                        if (!string.IsNullOrEmpty(domain))
                        {
                            // Get user info for permission checking
                            var isAdmin = authService.IsCurrentUserAdmin(HttpContext);
                            var isSelfManager = authService.IsCurrentUserSelfManager(HttpContext);

                            IQueryable<MailAccount> accountsQuery = _context.MailAccounts
                                .Where(ma => ma.Provider == ProviderType.M365 &&
                                             ma.EmailAddress.ToLower().Contains("@" + domain) &&
                                             ma.Id != account.Id);

                            // Apply security filter for Self Manager users
                            if (!isAdmin && isSelfManager)
                            {
                                accountsQuery = accountsQuery
                                    .Where(ma => ma.UserMailAccounts.Any(uma => uma.User.Username.ToLower() == currentUsername.ToLower()));
                            }

                            var accountsToUpdate = await accountsQuery.ToListAsync();
                            
                            if (accountsToUpdate.Any())
                            {
                                _logger.LogInformation("Updating {Count} accounts in domain {Domain}", accountsToUpdate.Count, domain);
                                
                                foreach (var acc in accountsToUpdate)
                                {
                                    acc.ClientId = account.ClientId;
                                    // A stored secret is tenant-wide: forward it only for an administrator
                                    // or when the caller entered a new secret themselves.
                                    if (!string.IsNullOrEmpty(account.ClientSecret)
                                        && (isAdmin || submittedSecret))
                                    {
                                        acc.ClientSecret = account.ClientSecret;
                                    }
                                    acc.TenantId = account.TenantId;
                                }
                                
                                await _context.SaveChangesAsync();
                                
                                // Log the bulk update
                                if (!string.IsNullOrEmpty(currentUsername))
                                {
                                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                                        searchParameters: $"Bulk updated M365 credentials for {accountsToUpdate.Count} accounts in domain {domain}");
                                }
                                
                                TempData["SuccessMessage"] = _localizer["EmailAccountUpdateSuccess"].Value + 
                                    $" Updated credentials for {accountsToUpdate.Count} additional account(s) in the same domain.";
                            }
                            else
                            {
                                TempData["SuccessMessage"] = _localizer["EmailAccountUpdateSuccess"].Value;
                            }
                        }
                        else
                        {
                            TempData["SuccessMessage"] = _localizer["EmailAccountUpdateSuccess"].Value;
                        }
                    }
                    else
                    {
                        TempData["SuccessMessage"] = _localizer["EmailAccountUpdateSuccess"].Value;
                    }

                    if (model.LinkToMailcow && model.MailcowInstanceId is int linkInstanceId)
                    {
                        try
                        {
                            var instance = await _context.MailcowInstances.FindAsync(linkInstanceId);
                            if (instance != null)
                            {
                                await _mailcowProvisioning.LinkAsync(instance, account.Id, HttpContext.RequestAborted);
                                account.IsEnabled = model.IsEnabled;
                                await _context.SaveChangesAsync();
                                TempData["SuccessMessage"] = _localizer["MailcowLinkSuccess", instance.Name].Value;
                                if (!string.IsNullOrEmpty(currentUsername))
                                {
                                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                                        searchParameters: $"Linked mail account '{account.Name}' to Mailcow instance '{instance.Name}'",
                                        mailAccountId: account.Id);
                                }
                            }
                        }
                        catch (MailcowException e)
                        {
                            _logger.LogWarning(e, "Linking mail account {AccountId} to Mailcow instance {InstanceId} failed",
                                id, linkInstanceId);
                            ModelState.AddModelError("", LocalizeMailcow(e));
                            await PopulateMailcowViewDataAsync();
                            await PopulateMailcowAccountStateAsync(model, id);
                            return View(model);
                        }
                        catch (DbUpdateException)
                        {
                            _logger.LogWarning("Linking mail account {AccountId} to Mailcow instance {InstanceId} conflicted",
                                id, linkInstanceId);
                            ModelState.AddModelError("", _localizer["MailcowConcurrentChange"].Value);
                            await PopulateMailcowViewDataAsync();
                            await PopulateMailcowAccountStateAsync(model, id);
                            return View(model);
                        }
                    }
                    else if (mailcowDetached)
                    {
                        TempData["SuccessMessage"] = _localizer["MailcowDetachSuccess"].Value;
                    }

                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await _context.MailAccounts.AnyAsync(e => e.Id == id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
            }

            await PopulateMailcowViewDataAsync();
            await PopulateMailcowAccountStateAsync(model, id);
            if (mailcowDetached)
            {
                model.MailcowInstanceId = null;
                model.MailcowInstanceName = null;
                model.LinkToMailcow = false;
            }
            return View(model);
        }

        // GET: MailAccounts/Delete/5
        public async Task<IActionResult> Delete(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // E-Mail-Anzahl abrufen (use EmailCoreService to support all provider types including IMPORT)
            var emailCount = await _emailCoreService.GetEmailCountByAccountAsync(id);

            var model = new MailAccountViewModel
            {
                Id = account.Id,
                Name = account.Name,
                EmailAddress = account.EmailAddress
            };

            // ViewBag für die E-Mail-Anzahl setzen
            ViewBag.EmailCount = emailCount;

            return View(model);
        }

        // POST: MailAccounts/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // Determine number of emails to delete
            var emailCount = await _context.ArchivedEmails.CountAsync(e => e.MailAccountId == id);

            _logger.LogInformation("Account {AccountId} has {Count} emails. Deletion threshold: {Threshold}",
                id, emailCount, _batchOptions.AsyncThreshold);

            // Get current user info for logging
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);

            // Check if async deletion is needed (for large accounts)
            if (emailCount > _batchOptions.AsyncThreshold)
            {
                _logger.LogInformation("Using async deletion for {Count} emails from account {AccountId}", emailCount, id);

                // Queue async deletion
                var jobId = _mailAccountDeletionService.QueueDeletion(id, account.Name, currentUsername ?? "System");

                // Log the deletion request
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                        searchParameters: $"Queued async deletion for mail account: {account.Name} with {emailCount} emails",
                        mailAccountId: account.Id);
                }

                TempData["SuccessMessage"] = _localizer["AccountDeletionQueued", account.Name].Value;
                return RedirectToAction("DeletionStatus", new { jobId });
            }

            // For smaller accounts, delete synchronously (original logic)
            _logger.LogInformation("Using sync deletion for {Count} emails from account {AccountId}", emailCount, id);

            // Cancel any running sync jobs for this account before deletion
            _syncJobService.CancelJobsForAccount(id);
            _logger.LogInformation("Cancelled any running sync jobs for account {AccountId} ({AccountName}) before deletion", id, account.Name);

            // Log sync job cancellations
            if (!string.IsNullOrEmpty(currentUsername))
            {
                await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.SyncCancel,
                    searchParameters: $"Cancelled sync jobs for account: {account.Name} (account deletion)",
                    mailAccountId: account.Id);
            }

            // Unlock all emails for this account (required for compliance mode)
            var lockedEmails = await _context.ArchivedEmails
                .Where(e => e.MailAccountId == id && e.IsLocked)
                .ToListAsync();

            if (lockedEmails.Any())
            {
                _logger.LogInformation("Unlocking {Count} locked emails for account {AccountId} ({AccountName}) before deletion", 
                    lockedEmails.Count, id, account.Name);
                
                foreach (var email in lockedEmails)
                {
                    email.IsLocked = false;
                }
                await _context.SaveChangesAsync();
            }

            // First delete attachments
            var emailIds = await _context.ArchivedEmails
                .Where(e => e.MailAccountId == id)
                .Select(e => e.Id)
                .ToListAsync();

            var attachments = await _context.EmailAttachments
                .Where(a => emailIds.Contains(a.ArchivedEmailId))
                .ToListAsync();

            _context.EmailAttachments.RemoveRange(attachments);

            // Then delete emails
            var emails = await _context.ArchivedEmails
                .Where(e => e.MailAccountId == id)
                .ToListAsync();

            _context.ArchivedEmails.RemoveRange(emails);

            // Finally delete the account
            _context.MailAccounts.Remove(account);

            await _context.SaveChangesAsync();

            // The original files go after the rows are gone; see IRawMessageStore.DeleteAsync.
            var rawMessageStore = HttpContext.RequestServices.GetService<IRawMessageStore>();
            if (rawMessageStore != null)
            {
                try
                {
                    await rawMessageStore.DeleteAsync(emailIds);
                }
                catch (Exception rawEx)
                {
                    _logger.LogError(rawEx,
                        "Could not delete the stored originals of account {AccountId}", id);
                }
            }

            // Log the account deletion action
            if (!string.IsNullOrEmpty(currentUsername))
            {
                await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                    searchParameters: $"Deleted mail account: {account.Name} with {emailCount} emails",
                    mailAccountId: account.Id);
            }

            TempData["SuccessMessage"] = _localizer["EmailAccountDeleteSuccess", emailCount].Value;

            return RedirectToAction(nameof(Index));
        }

        // GET: MailAccounts/DeletionStatus
        [HttpGet]
        public async Task<IActionResult> DeletionStatus(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidDeletionJobID"].Value;
                return RedirectToAction(nameof(Index));
            }

            var job = _mailAccountDeletionService.GetJob(jobId);
            if (job == null)
            {
                TempData["ErrorMessage"] = _localizer["DeletionJobNotFound"].Value;
                return RedirectToAction(nameof(Index));
            }

            // Check if user had access to the account (if account still exists)
            if (!job.IsCompleted)
            {
                if (!await HasAccessToAccountAsync(job.MailAccountId))
                {
                    return NotFound();
                }
            }

            return View(job);
        }

        // POST: MailAccounts/CancelDeletion
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CancelDeletion(string jobId, string? returnUrl = null)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidDeletionJobID"].Value;
                return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
            }

            var success = _mailAccountDeletionService.CancelJob(jobId);
            if (success)
            {
                TempData["SuccessMessage"] = _localizer["DeletionCancelled"].Value;
            }
            else
            {
                TempData["ErrorMessage"] = _localizer["DeletionCancelError"].Value;
            }

            return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
        }

        // POST: MailAccounts/Sync/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Sync(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // Prevent sync for import-only accounts
            if (account.Provider == ProviderType.IMPORT)
            {
                TempData["ErrorMessage"] = _localizer["ImportOnlyAccountNoSync"].Value;
                return RedirectToAction(nameof(Details), new { id });
            }

            // MSA accounts require OAuth authorization before they can sync.
            // Block the sync early with a helpful redirect instead of letting it fail
            // deep in the IMAP connection factory with a cryptic exception.
            if (account.Provider == ProviderType.MSA && string.IsNullOrEmpty(account.OAuthRefreshToken))
            {
                TempData["ErrorMessage"] = _localizer["MsaNotAuthorizedSync"].Value;
                return RedirectToAction(nameof(Edit), new { id });
            }

            try
            {
                // Use the sync job service to start a sync with validation. The acting
                // user is carried on the job so cancel rights can be enforced (P2).
                var authServiceForSync = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var jobId = await _syncJobService.StartSyncAsync(
                    id, account.Name, userId: authServiceForSync.GetCurrentUserDisplayName(HttpContext));
                if (!string.IsNullOrEmpty(jobId))
                {
                    // Actually perform the sync based on provider type
                    if (account.Provider == ProviderType.M365)
                    {
                        // For M365 accounts, use GraphEmailService
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                using var scope = _serviceScopeFactory.CreateScope();
                                var graphEmailService = scope.ServiceProvider.GetRequiredService<IGraphEmailService>();
                                var dbContext = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
                                var freshAccount = await dbContext.MailAccounts
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync(a => a.Id == account.Id);
                                if (freshAccount != null)
                                    await graphEmailService.SyncMailAccountAsync(freshAccount, jobId);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error during M365 sync for account {AccountName}: {Message}", account.Name, ex.Message);
                                _syncJobService.CompleteJob(jobId, false, ex.Message);
                            }
                        });
                    }
                    else
                    {
                        // For IMAP and MSA accounts, use ImapEmailService
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                using var scope = _serviceScopeFactory.CreateScope();
                                var imapService = scope.ServiceProvider.GetRequiredService<MailArchiver.Services.Providers.ImapEmailService>();
                                var dbContext = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
                                var freshAccount = await dbContext.MailAccounts
                                    .FirstOrDefaultAsync(a => a.Id == account.Id);
                                if (freshAccount != null)
                                    await imapService.SyncMailAccountAsync(freshAccount, jobId);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error during IMAP/MSA sync for account {AccountName}: {Message}", account.Name, ex.Message);
                                _syncJobService.CompleteJob(jobId, false, ex.Message);
                            }
                        });
                    }
                    
                    // Log the sync action
                    var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                    var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                            searchParameters: $"Started sync for mail account: {account.Name}",
                            mailAccountId: account.Id);
                    }
                    
                    TempData["SuccessMessage"] = _localizer["SyncStarted", account.Name].Value;
                }
                else
                {
                    TempData["ErrorMessage"] = _localizer["SyncFailed", account.Name].Value;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting sync job for account {AccountName}: {Message}", account.Name, ex.Message);
                TempData["ErrorMessage"] = $"{_localizer["SyncFailed"]}: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: MailAccounts/Resync/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resync(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // Prevent resync for import-only accounts
            if (account.Provider == ProviderType.IMPORT)
            {
                TempData["ErrorMessage"] = _localizer["ImportOnlyAccountNoSync"].Value;
                return RedirectToAction(nameof(Details), new { id });
            }

            try
            {
                var provider = await _providerFactory.GetServiceForAccountAsync(id);
                var success = await provider.ResyncAccountAsync(id);
                if (success)
                {
                    // Log the resync action
                    var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                    var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                            searchParameters: $"Started resync for mail account: {account.Name}",
                            mailAccountId: account.Id);
                    }
                    
                    TempData["SuccessMessage"] = _localizer["FullSyncStarted", account.Name].Value;
                }
                else
                {
                    TempData["ErrorMessage"] = _localizer["FullSyncFailed", account.Name].Value;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting resync for account {AccountName}: {Message}", account.Name, ex.Message);
                TempData["ErrorMessage"] = $"{_localizer["FullSyncError"]}: {ex.Message}";
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: MailAccounts/Offload/5
        [HttpGet]
        public async Task<IActionResult> Offload(int id)
        {
            if (!await HasAccessToAccountAsync(id)) return NotFound();

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null) return NotFound();

            var model = await BuildOffloadViewModelAsync(account);
            return View(model);
        }

        // POST: MailAccounts/Offload/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Offload(int id, OffloadViewModel model)
        {
            if (!await HasAccessToAccountAsync(id)) return NotFound();

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null) return NotFound();

            // This is the boundary, not the dropdown. A post can name any account ID, so the
            // target is decided here, through the same rules that filtered the list.
            var allowedAccountIds = await GetAllowedAccountIdsAsync();
            var target = await _context.MailAccounts.FindAsync(model.TargetAccountId);
            var rejection = OffloadTargetEligibility.Evaluate(
                target == null ? null : new OffloadTargetCandidate
                {
                    Id = target.Id,
                    // The Graph restore path is untouched by this feature.
                    Provider = target.Provider,
                    IsAccessible = OffloadTargetEligibility.IsAccessible(target.Id, allowedAccountIds),
                },
                id);

            if (rejection != OffloadTargetRejection.None)
            {
                // Being handed a target one may not use is worth noticing, and worth noticing
                // repeatedly; picking the source is an ordinary form slip.
                _logger.Log(
                    rejection == OffloadTargetRejection.NotAccessible ? LogLevel.Warning : LogLevel.Information,
                    "Rejected offload target {TargetId} for source {SourceId} requested by {User}: {Reason}",
                    model.TargetAccountId, id, User?.Identity?.Name ?? "unknown", rejection);
                ModelState.AddModelError(
                    nameof(model.TargetAccountId),
                    _localizer[OffloadTargetEligibility.MessageKey(rejection)].Value);
            }

            // Resolved to an absolute date here, once, so a repeat of this job selects the same
            // mail even if it runs days later. OffloadCutoff expects a moment in the configured
            // display timezone, the same one SentDate is stored in; using UTC would shift the
            // window by the timezone offset (M1).
            var nowDisplay = _dateTimeHelper.ConvertToDisplayTimeZone(DateTimeOffset.UtcNow);
            DateTime cutoffFrom;
            if (model.CutoffFrom.HasValue)
            {
                cutoffFrom = MailArchiver.Services.Shared.OffloadCutoff.FromAbsolute(model.CutoffFrom.Value);
            }
            else if (model.WindowMonths > 0)
            {
                cutoffFrom = MailArchiver.Services.Shared.OffloadCutoff.FromRelativeMonths(nowDisplay, model.WindowMonths);
            }
            else
            {
                ModelState.AddModelError(nameof(model.CutoffFrom), _localizer["OffloadCutoffRequired"].Value);
                cutoffFrom = default;
            }

            if (model.CutoffTo.HasValue && model.CutoffTo.Value.Date < cutoffFrom.Date)
            {
                ModelState.AddModelError(nameof(model.CutoffTo), _localizer["OffloadCutoffToBeforeFrom"].Value);
            }

            if (!ModelState.IsValid)
            {
                var redisplay = await BuildOffloadViewModelAsync(account);
                redisplay.TargetAccountId = model.TargetAccountId;
                redisplay.TargetFolder = model.TargetFolder;
                redisplay.PreserveFolderStructure = model.PreserveFolderStructure;
                redisplay.WindowMonths = model.WindowMonths;
                redisplay.CutoffFrom = model.CutoffFrom;
                redisplay.CutoffTo = model.CutoffTo;
                redisplay.DryRun = model.DryRun;
                redisplay.MarkAsSeen = model.MarkAsSeen;
                return View(redisplay);
            }

            var upper = model.CutoffTo?.Date.AddDays(1).AddSeconds(-1);
            var countQuery = _context.ArchivedEmails
                .Where(e => e.MailAccountId == id && e.SentDate >= cutoffFrom);
            if (upper.HasValue) countQuery = countQuery.Where(e => e.SentDate <= upper.Value);
            var resolvedCount = await countQuery.CountAsync();

            if (resolvedCount == 0)
            {
                TempData["ErrorMessage"] = _localizer["OffloadNothingInWindow"].Value;
                return RedirectToAction(nameof(Offload), new { id });
            }

            // Kept as a sanity guard rather than the binding constraint it used to be: a date
            // window brings even a very large mailbox well under this.
            if (resolvedCount > _batchOptions.MaxAsyncEmails)
            {
                TempData["ErrorMessage"] = _localizer["TooManyEmailsInAccount", resolvedCount, _batchOptions.MaxAsyncEmails].Value;
                return RedirectToAction(nameof(Offload), new { id });
            }

            var job = new BatchRestoreJob
            {
                TargetAccountId = model.TargetAccountId,
                TargetFolder = string.IsNullOrWhiteSpace(model.TargetFolder) ? "INBOX" : model.TargetFolder.Trim(),
                PreserveFolderStructure = model.PreserveFolderStructure,
                UserId = User?.Identity?.Name ?? "System",
                ReturnUrl = Url.Action(nameof(Details), new { id }) ?? "/",
                Offload = new OffloadCriteria
                {
                    SourceAccountId = id,
                    CutoffFrom = cutoffFrom,
                    CutoffTo = model.CutoffTo,
                    ExcludedSourceFolders = _offloadOptions.ExcludedSourceFolders,
                    FolderRenameMap = _offloadOptions.FolderRenameMap,
                    MarkAsSeen = model.MarkAsSeen,
                    DryRun = model.DryRun,
                },
            };

            var jobId = _batchRestoreService.QueueJob(job);

            _logger.LogInformation(
                "Queued offload job {JobId}: {Count} mails from account {SourceId} to {TargetId}, window {Window}, dry run {DryRun}",
                jobId, resolvedCount, id, model.TargetAccountId, job.Offload.DescribeWindow(), model.DryRun);

            TempData["SuccessMessage"] = model.DryRun
                ? _localizer["OffloadDryRunQueued", resolvedCount].Value
                : _localizer["OffloadQueued", resolvedCount].Value;

            return RedirectToAction("BatchRestoreStatus", "Emails", new { jobId });
        }

        private async Task<OffloadViewModel> BuildOffloadViewModelAsync(MailAccount account)
        {
            // Narrowed in SQL first, so a mailbox the user may not use is never even
            // materialised, and then decided by OffloadTargetEligibility, so what this list
            // offers and what the post accepts cannot drift apart.
            var allowedAccountIds = await GetAllowedAccountIdsAsync();
            var candidateQuery = _context.MailAccounts.AsQueryable();
            if (allowedAccountIds != null)
            {
                candidateQuery = candidateQuery.Where(a => allowedAccountIds.Contains(a.Id));
            }

            var candidates = await candidateQuery
                .OrderBy(a => a.Name)
                .Select(a => new { a.Id, a.Name, a.EmailAddress, a.Provider })
                .ToListAsync();

            var targets = candidates
                .Where(a => OffloadTargetEligibility.IsEligible(
                    new OffloadTargetCandidate
                    {
                        Id = a.Id,
                        Provider = a.Provider,
                        IsAccessible = OffloadTargetEligibility.IsAccessible(a.Id, allowedAccountIds),
                    },
                    account.Id))
                .Select(a => new OffloadViewModel.TargetAccountOption
                {
                    Id = a.Id,
                    Name = a.Name,
                    EmailAddress = a.EmailAddress,
                })
                .ToList();

            return new OffloadViewModel
            {
                SourceAccountId = account.Id,
                SourceAccountName = account.Name,
                SourceTotalEmails = await _context.ArchivedEmails.CountAsync(e => e.MailAccountId == account.Id),
                AvailableTargets = targets,
                TargetsAreScopedToUser = allowedAccountIds != null,
                ExcludedSourceFolders = _offloadOptions.ExcludedSourceFolders,
                FolderRenameMap = _offloadOptions.FolderRenameMap,
                MarkAsSeen = _offloadOptions.MarkAsSeen,
            };
        }

        // POST: MailAccounts/MoveAllEmails/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MoveAllEmails(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null) return NotFound();

            var emailIds = await _context.ArchivedEmails
                .Where(e => e.MailAccountId == id)
                .Select(e => e.Id)
                .ToListAsync();

            if (!emailIds.Any())
            {
                TempData["ErrorMessage"] = _localizer["MoveEmailsNotFound"].Value;
                return RedirectToAction(nameof(Details), new { id });
            }

            _logger.LogInformation("Account {AccountId} has {Count} emails. Thresholds: Async={AsyncThreshold}, MaxAsync={MaxAsync}",
                id, emailIds.Count, _batchOptions.AsyncThreshold, _batchOptions.MaxAsyncEmails);

            // Prüfe absolute Limits
            if (emailIds.Count > _batchOptions.MaxAsyncEmails)
            {
                TempData["ErrorMessage"] = _localizer["TooManyEmailsInAccount", emailIds.Count, _batchOptions.MaxAsyncEmails].Value;
                return RedirectToAction(nameof(Details), new { id });
            }

            // Entscheide basierend auf Schwellenwert
            if (emailIds.Count > _batchOptions.AsyncThreshold)
            {
                // Für große Mengen: Direkt zum asynchronen Batch-Restore
                _logger.LogInformation("Using background job for {Count} emails from account {AccountId}", emailIds.Count, id);
                return RedirectToAction("StartAsyncBatchRestoreFromAccount", "Emails", new
                {
                    accountId = id,
                    returnUrl = Url.Action("Details", new { id }),
                    preserveFolders = true
                });
            }
            else
            {
                // Für kleinere Mengen: Session-basierte Verarbeitung
                _logger.LogInformation("Using direct processing for {Count} emails from account {AccountId}", emailIds.Count, id);
                try
                {
                    HttpContext.Session.SetString("BatchRestoreIds", string.Join(",", emailIds));
                    HttpContext.Session.SetString("BatchRestoreReturnUrl", Url.Action("Details", new { id }) ?? string.Empty);
                    HttpContext.Session.SetString("BatchRestorePreserveFolders", "true");
                    return RedirectToAction("BatchRestore", "Emails");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to store {Count} email IDs in session for account {AccountId}", emailIds.Count, id);
                    // Fallback zu Background Job
                    _logger.LogWarning("Session storage failed, redirecting to background job");
                    return RedirectToAction("StartAsyncBatchRestoreFromAccount", "Emails", new
                    {
                        accountId = id,
                        returnUrl = Url.Action("Details", new { id }),
                        preserveFolders = true
                    });
                }
            }
        }

        // GET: MailAccounts/ImportMBox
        public async Task<IActionResult> ImportMBox()
        {
            // Use the authentication service to get user info properly
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = authService.IsCurrentUserAdmin(HttpContext);
            var isSelfManager = authService.IsCurrentUserSelfManager(HttpContext);

            IQueryable<MailAccount> mailAccountsQuery;

            // Check if user is admin (including legacy admin)
            if (isAdmin)
            {
                _logger.LogInformation("User is admin, showing all accounts");
                mailAccountsQuery = _context.MailAccounts;
            }
            else if (isSelfManager)
            {
                _logger.LogInformation("User is SelfManager, showing only assigned accounts");
                mailAccountsQuery = _context.MailAccounts
                    .Where(ma => ma.UserMailAccounts.Any(uma => uma.User.Username.ToLower() == currentUsername.ToLower()));
            }
            else
            {
                _logger.LogInformation("User has no special permissions, showing no accounts");
                mailAccountsQuery = _context.MailAccounts.Where(ma => false); // Empty query
            }

            var accounts = await mailAccountsQuery
                .Where(a => a.IsEnabled)
                .OrderBy(a => a.Name)
                .ToListAsync();

            var model = new MBoxImportViewModel
            {
                AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})"
                }).ToList(),
                MaxFileSize = _uploadOptions.MaxFileSizeBytes,
                AccountProviders = accounts.ToDictionary(a => a.Id, a => a.Provider)
            };

            return View(model);
        }

        // POST: MailAccounts/ImportMBox
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(long.MaxValue)]
        [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue)]
        public async Task<IActionResult> ImportMBox(MBoxImportViewModel model)
        {
            // Reload accounts for validation failure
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

            // Ensure MaxFileSize is set for validation failures
            model.MaxFileSize = _uploadOptions.MaxFileSizeBytes;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Validate file
            if (model.MBoxFile == null || model.MBoxFile.Length == 0)
            {
                ModelState.AddModelError("MBoxFile", _localizer["SelectValidMBoxFile"]);
                return View(model);
            }

            if (model.MBoxFile.Length > model.MaxFileSize)
            {
                ModelState.AddModelError("MBoxFile", _localizer["MBoxFileTooLarge", model.MaxFileSizeFormatted].Value);
                return View(model);
            }

            // Validate file extension
            if (!FileUploadHelper.IsAllowedImportExtension(model.MBoxFile.FileName))
            {
                ModelState.AddModelError("MBoxFile", _localizer["InvalidImportFileType"].Value);
                return View(model);
            }

            // Validate target account
            var targetAccount = await _context.MailAccounts.FindAsync(model.TargetAccountId);
            if (targetAccount == null)
            {
                ModelState.AddModelError("TargetAccountId", _localizer["SelectedAccountNotFound"]);
                return View(model);
            }

            // SECURITY: the target account must be one the caller may use. Without this
            // check any authenticated user could import forged mail into another account,
            // which corrupts that mailbox's archive.
            if (!await HasAccessToAccountAsync(model.TargetAccountId))
            {
                _logger.LogWarning("User {Username} attempted an import into account {AccountId} without access",
                    HttpContext.RequestServices.GetService<IAuthenticationService>()?.GetCurrentUserDisplayName(HttpContext),
                    model.TargetAccountId);
                return NotFound();
            }

            try
            {
                // Save uploaded file
                var filePath = await _mboxImportService.SaveUploadedFileAsync(model.MBoxFile);

                // Create import job
                var job = new MBoxImportJob
                {
                    FileName = model.MBoxFile.FileName,
                    FilePath = filePath,
                    FileSize = model.MBoxFile.Length,
                    TargetAccountId = model.TargetAccountId,
                    TargetFolder = model.TargetFolder,
                    UserId = HttpContext.User.Identity?.Name ?? "Anonymous"
                };

                // Estimate email count
                job.TotalEmails = await _mboxImportService.EstimateEmailCountAsync(filePath);

                // Queue the job
                var jobId = _mboxImportService.QueueImport(job);

                // Log the MBox import action
                var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                        searchParameters: $"Started MBox import for mail account: {targetAccount.Name}",
                        mailAccountId: targetAccount.Id);
                }

                TempData["SuccessMessage"] = _localizer["MBoxImportStarted", model.MBoxFile.FileName, job.TotalEmails].Value;
                return RedirectToAction("MBoxImportStatus", new { jobId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting MBox import for file {FileName}", model.MBoxFile.FileName);
                ModelState.AddModelError("", $"{_localizer["MBoxImportError"]}: {ex.Message}");
                return View(model);
            }
        }

        // GET: MailAccounts/MBoxImportStatus
        [HttpGet]
        public async Task<IActionResult> MBoxImportStatus(string jobId)
        {
            // Validate jobId parameter
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidMBoxID"].Value;
                return RedirectToAction(nameof(Index));
            }

            var job = _mboxImportService.GetJob(jobId);
            if (job == null)
            {
                TempData["ErrorMessage"] = _localizer["MBoxImportJobNotFound"].Value;
                return RedirectToAction(nameof(Index));
            }

            // Check if user has access to the target account
            if (!await HasAccessToAccountAsync(job.TargetAccountId))
            {
                return NotFound();
            }

            return View(job);
        }

        // POST: MailAccounts/CancelMBoxImport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelMBoxImport(string jobId, string? returnUrl = null)
        {
            // Validate jobId parameter
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidMBoxID"].Value;
                // Wenn returnUrl angegeben ist, leite dorthin weiter, sonst zur Index-Seite
                return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
            }

            var job = _mboxImportService.GetJob(jobId);
            if (job != null)
            {
                // Check if user has access to the target account
                if (!await HasAccessToAccountAsync(job.TargetAccountId))
                {
                    return NotFound();
                }
            }

            var success = _mboxImportService.CancelJob(jobId);
            if (success)
            {
                TempData["SuccessMessage"] = _localizer["MBoxImportCancelled"].Value;
            }
            else
            {
                TempData["ErrorMessage"] = _localizer["MBoxImportCancelError"].Value;
            }

            // Wenn returnUrl angegeben ist, leite dorthin weiter, sonst zur Index-Seite
            return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
        }

        // POST: MailAccounts/ResetSyncTime/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetSyncTime(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // Set LastSync to current time
            account.LastSync = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = _localizer["SyncTimeResetSuccess"].Value;
            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: MailAccounts/EditSyncTime/5
        public async Task<IActionResult> EditSyncTime(int id)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            var model = new EditSyncTimeViewModel
            {
                Id = account.Id,
                AccountName = account.Name,
                CurrentSyncTime = account.LastSync,
                NewSyncTime = account.LastSync
            };

            return View(model);
        }

        // POST: MailAccounts/EditSyncTime/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditSyncTime(int id, EditSyncTimeViewModel model)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                // Reload account name for display
                var account = await _context.MailAccounts.FindAsync(id);
                if (account != null)
                {
                    model.AccountName = account.Name;
                }
                return View(model);
            }

            var accountToUpdate = await _context.MailAccounts.FindAsync(id);
            if (accountToUpdate == null)
            {
                return NotFound();
            }

            // Set LastSync to the specified time (treat as local time and convert to UTC)
            accountToUpdate.LastSync = model.NewSyncTime.ToUniversalTime();
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = _localizer["SyncTimeUpdatedSuccess"].Value;
            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: MailAccounts/ImportEml
        public async Task<IActionResult> ImportEml()
        {
            // Use the authentication service to get user info properly
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
            var isAdmin = authService.IsCurrentUserAdmin(HttpContext);
            var isSelfManager = authService.IsCurrentUserSelfManager(HttpContext);

            IQueryable<MailAccount> mailAccountsQuery;

            // Check if user is admin (including legacy admin)
            if (isAdmin)
            {
                _logger.LogInformation("User is admin, showing all accounts");
                mailAccountsQuery = _context.MailAccounts;
            }
            else if (isSelfManager)
            {
                _logger.LogInformation("User is SelfManager, showing only assigned accounts");
                mailAccountsQuery = _context.MailAccounts
                    .Where(ma => ma.UserMailAccounts.Any(uma => uma.User.Username.ToLower() == currentUsername.ToLower()));
            }
            else
            {
                _logger.LogInformation("User has no special permissions, showing no accounts");
                mailAccountsQuery = _context.MailAccounts.Where(ma => false); // Empty query
            }

            var accounts = await mailAccountsQuery
                .Where(a => a.IsEnabled)
                .OrderBy(a => a.Name)
                .ToListAsync();

            var model = new EmlImportViewModel
            {
                AvailableAccounts = accounts.Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = $"{a.Name} ({a.EmailAddress})"
                }).ToList(),
                MaxFileSize = _uploadOptions.MaxFileSizeBytes
            };

            return View(model);
        }

        // POST: MailAccounts/ImportEml
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(long.MaxValue)]
        [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue)]
        public async Task<IActionResult> ImportEml(EmlImportViewModel model)
        {
            // Reload accounts for validation failure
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

            // Ensure MaxFileSize is set for validation failures
            model.MaxFileSize = _uploadOptions.MaxFileSizeBytes;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Validate file
            if (model.EmlFile == null || model.EmlFile.Length == 0)
            {
                ModelState.AddModelError("EmlFile", _localizer["SelectValidEmlFile"]);
                return View(model);
            }

            if (model.EmlFile.Length > model.MaxFileSize)
            {
                ModelState.AddModelError("EmlFile", _localizer["EmlFileTooLarge", model.MaxFileSizeFormatted].Value);
                return View(model);
            }

            // Validate file extension
            if (!FileUploadHelper.IsAllowedImportExtension(model.EmlFile.FileName))
            {
                ModelState.AddModelError("EmlFile", _localizer["InvalidImportFileType"].Value);
                return View(model);
            }

            // Validate target account
            var targetAccount = await _context.MailAccounts.FindAsync(model.TargetAccountId);
            if (targetAccount == null)
            {
                ModelState.AddModelError("TargetAccountId", _localizer["SelectedAccountNotFound"]);
                return View(model);
            }

            // SECURITY: the target account must be one the caller may use. Without this
            // check any authenticated user could import forged mail into another account,
            // which corrupts that mailbox's archive.
            if (!await HasAccessToAccountAsync(model.TargetAccountId))
            {
                _logger.LogWarning("User {Username} attempted an import into account {AccountId} without access",
                    HttpContext.RequestServices.GetService<IAuthenticationService>()?.GetCurrentUserDisplayName(HttpContext),
                    model.TargetAccountId);
                return NotFound();
            }

            try
            {
                // Save uploaded file
                var filePath = await _emlImportService.SaveUploadedFileAsync(model.EmlFile);

                // Create import job
                var job = new EmlImportJob
                {
                    FileName = model.EmlFile.FileName,
                    FilePath = filePath,
                    FileSize = model.EmlFile.Length,
                    TargetAccountId = model.TargetAccountId,
                    UserId = HttpContext.User.Identity?.Name ?? "Anonymous"
                };

                // Estimate email count
                job.TotalEmails = await _emlImportService.EstimateEmailCountAsync(filePath);

                // Queue the job
                var jobId = _emlImportService.QueueImport(job);

                // Log the EML import action
                var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                        searchParameters: $"Started EML import for mail account: {targetAccount.Name}",
                        mailAccountId: targetAccount.Id);
                }

                TempData["SuccessMessage"] = _localizer["EmlImportStarted", model.EmlFile.FileName, job.TotalEmails].Value;
                return RedirectToAction("EmlImportStatus", new { jobId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting EML import for file {FileName}", model.EmlFile.FileName);
                ModelState.AddModelError("", $"{_localizer["EmlImportError"]}: {ex.Message}");
                return View(model);
            }
        }

        // GET: MailAccounts/EmlImportStatus
        [HttpGet]
        public async Task<IActionResult> EmlImportStatus(string jobId)
        {
            // Validate jobId parameter
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidEmlID"].Value;
                return RedirectToAction(nameof(Index));
            }

            var job = _emlImportService.GetJob(jobId);
            if (job == null)
            {
                TempData["ErrorMessage"] = _localizer["EmlImportJobNotFound"].Value;
                return RedirectToAction(nameof(Index));
            }

            // Check if user has access to the target account
            if (!await HasAccessToAccountAsync(job.TargetAccountId))
            {
                return NotFound();
            }

            return View(job);
        }

        // POST: MailAccounts/CancelEmlImport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelEmlImport(string jobId, string? returnUrl = null)
        {
            // Validate jobId parameter
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidEmlID"].Value;
                // Wenn returnUrl angegeben ist, leite dorthin weiter, sonst zur Index-Seite
                return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
            }

            var job = _emlImportService.GetJob(jobId);
            if (job != null)
            {
                // Check if user has access to the target account
                if (!await HasAccessToAccountAsync(job.TargetAccountId))
                {
                    return NotFound();
                }
            }

            var success = _emlImportService.CancelJob(jobId);
            if (success)
            {
                TempData["SuccessMessage"] = _localizer["EmlImportCancelled"].Value;
            }
            else
            {
                TempData["ErrorMessage"] = _localizer["EmlImportCancelError"].Value;
            }

            // Wenn returnUrl angegeben ist, leite dorthin weiter, sonst zur Index-Seite
            return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
        }

        // GET: MailAccounts/Export/5
        [SelfManagerRequired]
        public async Task<IActionResult> Export(int id)
        {
            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
            {
                return NotFound();
            }

            // Get email counts
            var emailCount = await _emailCoreService.GetEmailCountByAccountAsync(id);
            var incomingCount = await _context.ArchivedEmails
                .CountAsync(e => e.MailAccountId == id && !e.IsOutgoing);
            var outgoingCount = await _context.ArchivedEmails
                .CountAsync(e => e.MailAccountId == id && e.IsOutgoing);

            if (emailCount == 0)
            {
                TempData["ErrorMessage"] = _localizer["NoEmailsToExport"].Value;
                return RedirectToAction(nameof(Details), new { id });
            }

            var model = new AccountExportViewModel
            {
                MailAccountId = id,
                MailAccountName = account.Name,
                TotalEmailsCount = emailCount,
                IncomingEmailsCount = incomingCount,
                OutgoingEmailsCount = outgoingCount
            };

            return View(model);
        }

        // POST: MailAccounts/Export
        [HttpPost]
        [ValidateAntiForgeryToken]
        [SelfManagerRequired]
        public async Task<IActionResult> Export(AccountExportViewModel model)
        {
            if (!await HasAccessToAccountAsync(model.MailAccountId))
            {
                return NotFound();
            }

            var account = await _context.MailAccounts.FindAsync(model.MailAccountId);
            if (account == null)
            {
                return NotFound();
            }

            // Validate email count
            var emailCount = await _emailCoreService.GetEmailCountByAccountAsync(model.MailAccountId);
            if (emailCount == 0)
            {
                TempData["ErrorMessage"] = _localizer["NoEmailsToExport"].Value;
                return RedirectToAction(nameof(Details), new { id = model.MailAccountId });
            }

            try
            {
                // Get current user info
                var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);

                    // Log the export action
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Download, 
                            searchParameters: $"Started export for mail account: {account.Name} in {model.Format} format",
                            mailAccountId: model.MailAccountId);
                    }

                // Queue the job
                var jobId = _exportService.QueueExport(model.MailAccountId, model.Format, currentUsername ?? "Anonymous");

                TempData["SuccessMessage"] = _localizer["ExportStarted", account.Name, model.Format].Value;
                return RedirectToAction("ExportStatus", new { jobId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting export for account {AccountName}", account.Name);
                TempData["ErrorMessage"] = $"{_localizer["ExportError"]}: {ex.Message}";
                return RedirectToAction(nameof(Details), new { id = model.MailAccountId });
            }
        }

        // GET: MailAccounts/ExportStatus
        [HttpGet]
        [SelfManagerRequired]
        public async Task<IActionResult> ExportStatus(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidExportID"].Value;
                return RedirectToAction(nameof(Index));
            }

            var job = _exportService.GetJob(jobId);
            if (job == null)
            {
                TempData["ErrorMessage"] = _localizer["ExportJobNotFound"].Value;
                return RedirectToAction(nameof(Index));
            }

            // Check if user has access to the account
            if (!await HasAccessToAccountAsync(job.MailAccountId))
            {
                return NotFound();
            }

            return View(job);
        }

        // GET: MailAccounts/DownloadExport
        [HttpGet]
        [SelfManagerRequired]
        public async Task<IActionResult> DownloadExport(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidExportID"].Value;
                return RedirectToAction(nameof(Index));
            }

            var job = _exportService.GetJob(jobId);
            if (job == null)
            {
                TempData["ErrorMessage"] = _localizer["ExportJobNotFound"].Value;
                return RedirectToAction(nameof(Index));
            }

            // Check if user has access to the account
            if (!await HasAccessToAccountAsync(job.MailAccountId))
            {
                return NotFound();
            }

            if (job.Status != AccountExportJobStatus.Completed)
            {
                TempData["ErrorMessage"] = _localizer["ExportFileNotFound"].Value;
                return RedirectToAction("ExportStatus", new { jobId });
            }

            try
            {
                var fileResult = _exportService.GetExportForDownload(jobId);
                if (fileResult == null || string.IsNullOrEmpty(fileResult.FilePath) || !System.IO.File.Exists(fileResult.FilePath))
                {
                    TempData["ErrorMessage"] = _localizer["ExportFileNotFound"].Value;
                    return RedirectToAction("ExportStatus", new { jobId });
                }
                
                // Stream the file directly without loading it into memory
                var fileStream = new FileStream(fileResult.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
                
                // Mark as downloaded - the file will be deleted after download completes
                _exportService.MarkAsDownloaded(jobId);

                return File(fileStream, fileResult.ContentType, fileResult.FileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading export {JobId}", jobId);
                TempData["ErrorMessage"] = _localizer["ExportDownloadError"].Value;
                return RedirectToAction("ExportStatus", new { jobId });
            }
        }

        // POST: MailAccounts/CancelExport
        [HttpPost]
        [ValidateAntiForgeryToken]
        [SelfManagerRequired]
        public async Task<IActionResult> CancelExport(string jobId, string? returnUrl = null)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                TempData["ErrorMessage"] = _localizer["InvalidExportID"].Value;
                return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
            }

            var job = _exportService.GetJob(jobId);
            if (job != null)
            {
                // Check if user has access to the account
                if (!await HasAccessToAccountAsync(job.MailAccountId))
                {
                    return NotFound();
                }
            }

            var success = _exportService.CancelJob(jobId);
            if (success)
            {
                TempData["SuccessMessage"] = _localizer["ExportCancelled"].Value;
            }
            else
            {
                TempData["ErrorMessage"] = _localizer["ExportCancelError"].Value;
            }

            return Redirect(returnUrl ?? Url.Action(nameof(Index)) ?? "/");
        }

        /// <summary>
        /// The folder picker for the exclusion editor. Separate from <see cref="GetFolders"/>, which
        /// three other views consume as a plain string list and which must keep that shape.
        ///
        /// Each folder carries whether the installation-wide list already covers it. That has to be
        /// decided here rather than in the browser: the matching rules include an unanchored suffix
        /// match on the folder's own name, so a global entry "Kontakte" also excludes
        /// "Vorgeschlagene Kontakte" — a name comparison in JavaScript would miss exactly the cases
        /// worth showing.
        /// </summary>
        [HttpGet]
        public async Task<JsonResult> GetFoldersForExclusion(int accountId)
        {
            if (!await HasAccessToAccountAsync(accountId))
            {
                return Json(new List<MailFolderInfo>());
            }

            var account = await _context.MailAccounts.FindAsync(accountId);
            if (account == null || account.Provider == ProviderType.IMPORT)
            {
                return Json(new List<MailFolderInfo>());
            }

            try
            {
                List<MailFolderInfo> folders;
                if (account.Provider == ProviderType.M365)
                {
                    folders = await _graphEmailService.GetMailFolderDetailsAsync(account);
                }
                else
                {
                    var provider = await _providerFactory.GetServiceForAccountAsync(accountId);
                    folders = await provider.GetMailFolderDetailsAsync(accountId);
                }

                FolderExclusionMarking.MarkGloballyExcluded(
                    folders, _mailSyncOptions.GlobalExcludedFolders,
                    _mailSyncOptions.ExcludeSubfolders);

                // coveredBy, not just the flag: an entry covers what lies underneath it, so the
                // folder the picker strikes through is often named nowhere in the list and the
                // user would be hunting for an entry that does not exist.
                return Json(folders.Select(f => new
                {
                    fullName = f.FullName,
                    name = f.Name,
                    globallyExcluded = f.GloballyExcluded,
                    coveredBy = f.GloballyExcludedBy
                }));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading folder details for account {AccountId}", accountId);
                return Json(new List<MailFolderInfo>());
            }
        }

        // AJAX endpoint for folder loading
        [HttpGet]
        public async Task<JsonResult> GetFolders(int accountId)
        {
            // Use proper authentication service
            if (!await HasAccessToAccountAsync(accountId))
            {
                return Json(new List<string> { "INBOX" });
            }

            try
            {
                var account = await _context.MailAccounts.FindAsync(accountId);
                if (account == null)
                {
                    return Json(new List<string> { "INBOX" });
                }

                if (account.Provider == ProviderType.IMPORT)
                {
                    // Für IMPORT-Konten: Existierende Ordner aus der Datenbank abrufen
                    var folders = await _context.ArchivedEmails
                        .Where(e => e.MailAccountId == accountId && !string.IsNullOrEmpty(e.FolderName))
                        .Select(e => e.FolderName)
                        .Distinct()
                        .OrderBy(f => f)
                        .ToListAsync();
                    
                    // IMMER "INBOX" als Standardoption hinzufügen
                    if (!folders.Contains("INBOX"))
                    {
                        folders.Insert(0, "INBOX");
                    }
                    
                    return Json(folders);
                }
                else if (account.Provider == ProviderType.M365)
                {
                    // Für M365-Konten den GraphEmailService verwenden
                    var folders = await _graphEmailService.GetMailFoldersAsync(account);
                    if (!folders.Any())
                    {
                        return Json(new List<string> { "INBOX" });
                    }
                    return Json(folders);
                }
                else
                {
                    // Für IMAP-Konten den bestehenden EmailService verwenden
                    var provider = await _providerFactory.GetServiceForAccountAsync(accountId);
                    var folders = await provider.GetMailFoldersAsync(accountId);
                    if (!folders.Any())
                    {
                        return Json(new List<string> { "INBOX" });
                    }
                    return Json(folders);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading folders for account {AccountId}", accountId);
                return Json(new List<string> { "INBOX" });
            }
        }

        // GET: MailAccounts/AuthorizeMsaDevice/5 — start Device Code Flow (no public URL required)
        [HttpGet]
        public async Task<IActionResult> AuthorizeMsaDevice(int id)
        {
            if (!await HasAccessToAccountAsync(id))
                return NotFound();

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
                return NotFound();

            // Note: we deliberately do NOT check account.Provider here. The user may have
            // switched the provider to MSA in the Edit form but not yet saved. The device-code
            // flow only needs a ClientId (per-account or default); the DB provider value is
            // irrelevant at this point and will be updated when the Edit form is saved.
            if (string.IsNullOrEmpty(account.ClientId) && !_msaOptions.HasDefaultClientId)
            {
                TempData["ErrorMessage"] = _localizer["MsaClientIdNotConfigured"].Value;
                return RedirectToAction(nameof(Edit), new { id });
            }

            try
            {
                // The service resolves the per-account ClientId, falling back to the configured default.
                var result = await _msaOAuthService.StartDeviceCodeAsync(account.ClientId);
                HttpContext.Session.SetString($"MsaDeviceCode_{id}", result.DeviceCode);
                // Persist the initial polling interval so the poll endpoint can adapt it on slow_down.
                HttpContext.Session.SetInt32($"MsaInterval_{id}", result.Interval);

                return View(new MsaDeviceCodeViewModel
                {
                    AccountId = id,
                    AccountName = account.Name,
                    UserCode = result.UserCode,
                    VerificationUri = result.VerificationUri,
                    ExpiresIn = result.ExpiresIn,
                    PollIntervalSeconds = result.Interval,
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start MSA device code flow for account {AccountId}", id);
                TempData["ErrorMessage"] = string.Format(_localizer["MsaAuthorizationFailed"].Value, ex.Message);
                return RedirectToAction(nameof(Edit), new { id });
            }
        }

        // GET: MailAccounts/PollMsaDeviceCode?id=5 — called by browser JS every N seconds
        [HttpGet]
        public async Task<IActionResult> PollMsaDeviceCode(int id)
        {
            if (!await HasAccessToAccountAsync(id))
                return Json(new { status = "error", message = _localizer["MsaAccessDenied"].Value });

            var deviceCode = HttpContext.Session.GetString($"MsaDeviceCode_{id}");
            if (string.IsNullOrEmpty(deviceCode))
                return Json(new { status = "error", message = _localizer["MsaSessionExpired"].Value });

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
                return Json(new { status = "error", message = _localizer["MsaAccountNotFound"].Value });

            var currentInterval = HttpContext.Session.GetInt32($"MsaInterval_{id}") ?? 5;

            try
            {
                var poll = await _msaOAuthService.PollDeviceCodeAsync(account.ClientId, deviceCode, currentInterval);

                if (poll.Status == MsaPollStatus.Pending)
                {
                    return Json(new { status = "pending", interval = poll.IntervalSeconds });
                }
                if (poll.Status == MsaPollStatus.SlowDown)
                {
                    // RFC 8628 §3.5: increase the polling interval and keep polling.
                    HttpContext.Session.SetInt32($"MsaInterval_{id}", poll.IntervalSeconds);
                    return Json(new { status = "pending", interval = poll.IntervalSeconds });
                }

                // Success — save tokens
                HttpContext.Session.Remove($"MsaDeviceCode_{id}");
                HttpContext.Session.Remove($"MsaInterval_{id}");

                account.OAuthAccessToken = poll.Token!.AccessToken;
                account.OAuthRefreshToken = poll.Token.RefreshToken;
                account.OAuthTokenExpiry = poll.Token.Expiry;

                // Store the primary login name of the account that was actually authorized.
                // Outlook rejects XOAUTH2 when the SASL username is a secondary alias or does
                // not match the authorized account, so the id_token identity takes precedence
                // over the user-entered email address.
                if (!string.IsNullOrEmpty(poll.Token.AuthorizedUsername))
                {
                    if (!string.Equals(poll.Token.AuthorizedUsername, account.EmailAddress, StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning(
                            "MSA account {AccountName}: authorized identity '{AuthorizedUsername}' differs from entered email address '{EmailAddress}'. Using authorized identity for IMAP authentication.",
                            account.Name, poll.Token.AuthorizedUsername, account.EmailAddress);
                    }
                    account.Username = poll.Token.AuthorizedUsername;
                }
                await _context.SaveChangesAsync();

                var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var currentUsername = authService?.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                        searchParameters: $"Authorized MSA account via device code: {account.Name}",
                        mailAccountId: account.Id);
                }

                return Json(new { status = "success" });
            }
            catch (MsaDeviceCodeTerminalException ex)
            {
                // Terminal OAuth errors (expired_token, access_denied, invalid_grant, ...):
                // the flow cannot continue — clear the session so the user must restart.
                _logger.LogWarning("MSA device code terminal error for account {AccountId}: {Code} — {Message}",
                    id, ex.ErrorCode, ex.Message);
                HttpContext.Session.Remove($"MsaDeviceCode_{id}");
                HttpContext.Session.Remove($"MsaInterval_{id}");
                return Json(new { status = "error", message = ex.Message });
            }
            catch (Exception ex)
            {
                // Transient failure (network blip, DNS, TLS, 5xx, non-JSON error page, ...):
                // keep the device code in session and report pending so the browser keeps polling.
                // The device code is still valid server-side; only the polling request failed.
                _logger.LogWarning(ex, "MSA device code transient poll error for account {AccountId}; will retry", id);
                return Json(new { status = "pending", interval = currentInterval });
            }
        }

        // GET: MailAccounts/CancelMsaAuthorization/5 — called by the Cancel button on the
        // device-code authorization page. Cleans up pending session state and returns to
        // the Edit page. The account is never deleted here.
        [HttpGet]
        public async Task<IActionResult> CancelMsaAuthorization(int id)
        {
            if (!await HasAccessToAccountAsync(id))
                return NotFound();

            var account = await _context.MailAccounts.FindAsync(id);
            if (account == null)
                return RedirectToAction(nameof(Index));

            // Clean up any pending device code session state.
            HttpContext.Session.Remove($"MsaDeviceCode_{id}");
            HttpContext.Session.Remove($"MsaInterval_{id}");

            return RedirectToAction(nameof(Edit), new { id });
        }

        // Helper method to extract domain from email address
        private string ExtractDomain(string emailAddress)
        {
            if (string.IsNullOrWhiteSpace(emailAddress))
                return string.Empty;

            var atIndex = emailAddress.IndexOf('@');
            if (atIndex > 0 && atIndex < emailAddress.Length - 1)
            {
                return emailAddress.Substring(atIndex + 1).ToLowerInvariant();
            }
            return string.Empty;
        }

        // AJAX endpoint to check for existing M365 accounts with same domain
        [HttpGet]
        public async Task<JsonResult> CheckM365AccountsForDomain(string emailAddress, int? excludeAccountId = null)
        {
            try
            {
                var domain = ExtractDomain(emailAddress);
                if (string.IsNullOrEmpty(domain))
                {
                    return Json(new { exists = false });
                }

                // Get user info for permission checking
                var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                var isAdmin = authService.IsCurrentUserAdmin(HttpContext);
                var isSelfManager = authService.IsCurrentUserSelfManager(HttpContext);

                IQueryable<MailAccount> accountsQuery = _context.MailAccounts
                    .Where(ma => ma.Provider == ProviderType.M365 &&
                                 ma.EmailAddress.ToLower().Contains("@" + domain) &&
                                 ma.ClientId != null);

                // Apply security filter for Self Manager users
                if (!isAdmin && isSelfManager)
                {
                    accountsQuery = accountsQuery
                        .Where(ma => ma.UserMailAccounts.Any(uma => uma.User.Username.ToLower() == currentUsername.ToLower()));
                }

                // Exclude current account if editing
                if (excludeAccountId.HasValue)
                {
                    accountsQuery = accountsQuery.Where(ma => ma.Id != excludeAccountId.Value);
                }

                var existingAccounts = await accountsQuery
                    .Select(ma => new
                    {
                        id = ma.Id,
                        name = ma.Name,
                        emailAddress = ma.EmailAddress,
                        hasCredentials = !string.IsNullOrEmpty(ma.ClientId) &&
                                        !string.IsNullOrEmpty(ma.ClientSecret) &&
                                        !string.IsNullOrEmpty(ma.TenantId)
                    })
                    .ToListAsync();

                return Json(new
                {
                    exists = existingAccounts.Any(),
                    accounts = existingAccounts,
                    domain = domain
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking M365 accounts for email {EmailAddress}", emailAddress);
                return Json(new { exists = false, error = ex.Message });
            }
        }

        // AJAX endpoint to get M365 credentials from an existing account
        [HttpGet]
        public async Task<JsonResult> GetM365Credentials(int accountId)
        {
            try
            {
                // Check if user has access to this account
                if (!await HasAccessToAccountAsync(accountId))
                {
                    return Json(new { success = false, message = "Access denied" });
                }

                var account = await _context.MailAccounts
                    .Where(ma => ma.Id == accountId && ma.Provider == ProviderType.M365)
                    .FirstOrDefaultAsync();

                if (account == null)
                {
                    return Json(new { success = false, message = "Account not found" });
                }

                return Json(new
                {
                    success = true,
                    clientId = account.ClientId,
                    tenantId = account.TenantId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting M365 credentials for account {AccountId}", accountId);
                return Json(new { success = false, message = ex.Message });
            }
        }

        // AJAX endpoint to update M365 credentials for all accounts in a domain
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<JsonResult> UpdateM365CredentialsForDomain(int accountId, string clientId, string clientSecret, string tenantId)
        {
            try
            {
                // Check if user has access to the source account
                if (!await HasAccessToAccountAsync(accountId))
                {
                    return Json(new { success = false, message = "Access denied to source account" });
                }

                var sourceAccount = await _context.MailAccounts.FindAsync(accountId);
                if (sourceAccount == null || sourceAccount.Provider != ProviderType.M365)
                {
                    return Json(new { success = false, message = "Source account not found or not M365" });
                }

                var domain = ExtractDomain(sourceAccount.EmailAddress);
                if (string.IsNullOrEmpty(domain))
                {
                    return Json(new { success = false, message = "Could not extract domain from email" });
                }

                // Get user info for permission checking
                var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                var isAdmin = authService.IsCurrentUserAdmin(HttpContext);
                var isSelfManager = authService.IsCurrentUserSelfManager(HttpContext);

                // Get all M365 accounts with same domain
                IQueryable<MailAccount> accountsQuery = _context.MailAccounts
                    .Where(ma => ma.Provider == ProviderType.M365 &&
                                 ma.EmailAddress.ToLower().Contains("@" + domain) &&
                                 ma.Id != accountId); // Exclude the source account

                // Apply security filter for Self Manager users
                if (!isAdmin && isSelfManager)
                {
                    accountsQuery = accountsQuery
                        .Where(ma => ma.UserMailAccounts.Any(uma => uma.User.Username.ToLower() == currentUsername.ToLower()));
                }

                var accountsToUpdate = await accountsQuery.ToListAsync();

                if (!accountsToUpdate.Any())
                {
                    return Json(new { success = true, updatedCount = 0, message = "No other accounts to update" });
                }

                // Update credentials
                int updatedCount = 0;
                foreach (var account in accountsToUpdate)
                {
                    account.ClientId = clientId;
                    if (!string.IsNullOrEmpty(clientSecret))
                    {
                        account.ClientSecret = clientSecret;
                    }
                    account.TenantId = tenantId;
                    updatedCount++;
                }

                await _context.SaveChangesAsync();

                // Log the bulk update action
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                        searchParameters: $"Updated M365 credentials for {updatedCount} accounts in domain {domain}");
                }

                return Json(new
                {
                    success = true,
                    updatedCount = updatedCount,
                    message = $"Updated credentials for {updatedCount} account(s)",
                    accountNames = accountsToUpdate.Select(a => a.Name).ToList()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating M365 credentials for domain");
                return Json(new { success = false, message = ex.Message });
            }
        }

        // Shared helper: lists tenant mailboxes and marks already-imported ones.
        private async Task<List<TenantMailboxViewModel>> GetTenantMailboxesWithExistingAsync(
            string clientId, string clientSecret, string tenantId, bool includeDisabled)
        {
            var tenantUsers = await _graphEmailService.GetTenantMailboxUsersAsync(
                clientId, clientSecret, tenantId, includeDisabled: includeDisabled);

            var tenantMailboxes = tenantUsers
                .Select(user => new
                {
                    DisplayName = string.IsNullOrWhiteSpace(user.DisplayName)
                        ? user.UserPrincipalName ?? user.Mail ?? _localizer["M365MailboxDefaultName"].Value
                        : user.DisplayName,
                    EmailAddress = string.IsNullOrWhiteSpace(user.Mail)
                        ? user.UserPrincipalName
                        : user.Mail,
                    IsDisabled = user.AccountEnabled == false
                })
                .Where(user => !string.IsNullOrWhiteSpace(user.EmailAddress))
                .GroupBy(user => user.EmailAddress!.Trim().ToLowerInvariant())
                .Select(group => group.First())
                .ToList();

            var mailboxAddresses = tenantMailboxes
                .Select(mailbox => mailbox.EmailAddress!.Trim().ToLowerInvariant())
                .ToList();

            var existingAddresses = await _context.MailAccounts
                .Where(account => account.Provider == ProviderType.M365 &&
                                  account.EmailAddress != null &&
                                  mailboxAddresses.Contains(account.EmailAddress.ToLower()))
                .Select(account => account.EmailAddress.ToLower())
                .ToListAsync();
            var existingAddressSet = existingAddresses.ToHashSet(StringComparer.OrdinalIgnoreCase);

            return tenantMailboxes
                .Select(mailbox => new TenantMailboxViewModel
                {
                    DisplayName = mailbox.DisplayName,
                    EmailAddress = mailbox.EmailAddress!,
                    IsDisabled = mailbox.IsDisabled,
                    AlreadyExists = existingAddressSet.Contains(mailbox.EmailAddress!)
                })
                .OrderBy(m => m.AlreadyExists)
                .ThenBy(m => m.EmailAddress, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // GET: MailAccounts/TenantManagement/5
        public async Task<IActionResult> TenantManagement(int id)
        {
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            if (authService == null || !authService.IsCurrentUserAdmin(HttpContext))
            {
                return Forbid();
            }

            if (!await HasAccessToAccountAsync(id))
            {
                return NotFound();
            }

            var sourceAccount = await _context.MailAccounts
                .Where(a => a.Id == id && a.Provider == ProviderType.M365)
                .FirstOrDefaultAsync();

            if (sourceAccount == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(sourceAccount.ClientId) ||
                string.IsNullOrWhiteSpace(sourceAccount.ClientSecret) ||
                string.IsNullOrWhiteSpace(sourceAccount.TenantId))
            {
                _logger.LogWarning("Source account {AccountId} has incomplete M365 credentials", id);
                var missingModel = new TenantManagementViewModel
                {
                    SourceAccountId = sourceAccount.Id,
                    SourceAccountName = sourceAccount.Name ?? string.Empty,
                    SourceEmailAddress = sourceAccount.EmailAddress ?? string.Empty,
                    ErrorMessage = _localizer["M365TenantCredentialsRequired"].Value
                };
                return View(missingModel);
            }

            var sourceName = sourceAccount.Name ?? string.Empty;
            var separatorIndex = sourceName.IndexOf(" - <");
            var defaultPrefix = separatorIndex >= 0
                ? sourceName.Substring(0, separatorIndex).Trim()
                : sourceName.Trim();

            var model = new TenantManagementViewModel
            {
                SourceAccountId = sourceAccount.Id,
                SourceAccountName = sourceAccount.Name ?? string.Empty,
                SourceEmailAddress = sourceAccount.EmailAddress ?? string.Empty,
                Name = defaultPrefix
            };

            try
            {
                model.Mailboxes = await GetTenantMailboxesWithExistingAsync(
                    sourceAccount.ClientId!,
                    sourceAccount.ClientSecret!,
                    sourceAccount.TenantId!,
                    includeDisabled: false);

                _logger.LogInformation("Loaded {Count} tenant mailboxes for account {AccountId}",
                    model.Mailboxes.Count, id);

                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                        searchParameters: $"Listed {model.Mailboxes.Count} M365 tenant mailboxes for source account {sourceAccount.EmailAddress}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading tenant mailboxes for account {AccountId}", id);
                model.ErrorMessage = _localizer["M365TenantMailboxesCouldNotBeListed"].Value;
            }

            return View(model);
        }

        // POST: MailAccounts/AddTenantMailboxes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddTenantMailboxes(TenantManagementViewModel model)
        {
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            if (authService == null || !authService.IsCurrentUserAdmin(HttpContext))
            {
                return Forbid();
            }

            if (!await HasAccessToAccountAsync(model.SourceAccountId))
            {
                return NotFound();
            }

            var sourceAccount = await _context.MailAccounts
                .Where(a => a.Id == model.SourceAccountId && a.Provider == ProviderType.M365)
                .FirstOrDefaultAsync();

            if (sourceAccount == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(sourceAccount.ClientId) ||
                string.IsNullOrWhiteSpace(sourceAccount.ClientSecret) ||
                string.IsNullOrWhiteSpace(sourceAccount.TenantId))
            {
                ModelState.AddModelError("", _localizer["M365TenantCredentialsRequired"].Value);
                await PopulateMailboxesForPostErrorAsync(model, sourceAccount);
                return View("TenantManagement", model);
            }

            var maxSelected = _tenantManagementOptions.MaxSelectedMailboxes;
            if (maxSelected > 0 && model.SelectedMailboxes != null && model.SelectedMailboxes.Count > maxSelected)
            {
                ModelState.AddModelError("SelectedMailboxes",
                    _localizer["SelectAtMostMailboxes", maxSelected].Value);
            }

            if (!ModelState.IsValid)
            {
                await PopulateMailboxesForPostErrorAsync(model, sourceAccount);
                return View("TenantManagement", model);
            }

            try
            {
                // Re-fetch the tenant list to validate the selected addresses against it.
                var tenantMailboxes = await GetTenantMailboxesWithExistingAsync(
                    sourceAccount.ClientId!,
                    sourceAccount.ClientSecret!,
                    sourceAccount.TenantId!,
                    includeDisabled: false);

                var tenantAddressSet = tenantMailboxes
                    .Select(m => m.EmailAddress.Trim().ToLowerInvariant())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var selectedNormalized = (model.SelectedMailboxes ?? new List<string>())
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => a.Trim().ToLowerInvariant())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // Only accept addresses that are actually part of the tenant and not already imported.
                var toAdd = tenantMailboxes
                    .Where(m => selectedNormalized.Contains(m.EmailAddress.Trim().ToLowerInvariant()) && !m.AlreadyExists)
                    .ToList();

                if (toAdd.Count == 0 && !model.RenameExistingAccounts)
                {
                    TempData["ErrorMessage"] = _localizer["NoNewMailboxesToAdd"].Value;
                    return RedirectToAction(nameof(TenantManagement), new { id = model.SourceAccountId });
                }

                var accountNamePrefix = model.Name!.Trim();
                var addedCount = 0;
                var renamedCount = 0;

                if (toAdd.Count > 0)
                {
                    var accountsToCreate = toAdd.Select(mailbox => new MailAccount
                    {
                        Name = $"{accountNamePrefix} - <{mailbox.EmailAddress}>",
                        EmailAddress = mailbox.EmailAddress,
                        UseSSL = sourceAccount.UseSSL,
                        IsEnabled = true,
                        Provider = ProviderType.M365,
                        ClientId = sourceAccount.ClientId,
                        ClientSecret = sourceAccount.ClientSecret,
                        TenantId = sourceAccount.TenantId,
                        ExcludedFolders = string.Empty,
                        DeleteAfterDays = model.DeleteAfterDays,
                        LocalRetentionDays = model.LocalRetentionDays,
                        LastSync = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                    }).ToList();

                    _context.MailAccounts.AddRange(accountsToCreate);
                    await _context.SaveChangesAsync();
                    addedCount = accountsToCreate.Count;

                    // SelfManager auto-assignment (consistent with Create flow)
                    var currentUsernameForAssignment = authService.GetCurrentUserDisplayName(HttpContext);
                    var currentUser = await _context.Users
                        .FirstOrDefaultAsync(user => user.Username.ToLower() == currentUsernameForAssignment.ToLower());
                    if (currentUser != null && !currentUser.IsAdmin && currentUser.IsSelfManager)
                    {
                        _context.UserMailAccounts.AddRange(accountsToCreate.Select(account => new UserMailAccount
                        {
                            UserId = currentUser.Id,
                            MailAccountId = account.Id
                        }));
                        await _context.SaveChangesAsync();

                        _logger.LogInformation("Auto-assigned {Count} tenant accounts to SelfManager user {Username}",
                            accountsToCreate.Count, currentUser.Username);
                    }
                }

                if (model.RenameExistingAccounts)
                {
                    var accountsToRename = await _context.MailAccounts
                        .Where(a => a.Provider == ProviderType.M365
                                 && a.ClientId == sourceAccount.ClientId
                                 && a.TenantId == sourceAccount.TenantId
                                 && a.EmailAddress != null)
                        .ToListAsync();

                    foreach (var account in accountsToRename)
                    {
                        account.Name = $"{accountNamePrefix} - <{account.EmailAddress}>";
                    }
                    await _context.SaveChangesAsync();
                    renamedCount = accountsToRename.Count;

                    _logger.LogInformation("Renamed {Count} M365 accounts to schema '{Prefix} - <email>' for app registration {ClientId}",
                        renamedCount, accountNamePrefix, sourceAccount.ClientId);
                }

                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);

                if (!string.IsNullOrEmpty(currentUsername))
                {
                    var logParts = new List<string>();
                    if (addedCount > 0)
                    {
                        logParts.Add($"Added {addedCount} M365 tenant mailboxes via Tenant Management from source account {sourceAccount.EmailAddress}");
                    }
                    if (renamedCount > 0)
                    {
                        logParts.Add($"Renamed {renamedCount} M365 accounts to schema '{accountNamePrefix} - <email>' for app registration {sourceAccount.ClientId}");
                    }
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                        searchParameters: string.Join("; ", logParts));
                }

                if (addedCount > 0 && renamedCount > 0)
                {
                    TempData["SuccessMessage"] = _localizer["MailboxesAddedAndAccountsRenamed", addedCount, renamedCount].Value;
                }
                else if (addedCount > 0)
                {
                    TempData["SuccessMessage"] = _localizer["MailboxesAdded", addedCount].Value;
                }
                else if (renamedCount > 0)
                {
                    TempData["SuccessMessage"] = _localizer["AccountsRenamed", renamedCount].Value;
                }

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding tenant mailboxes from source account {AccountId}", model.SourceAccountId);
                ModelState.AddModelError("", _localizer["M365TenantAccountsCouldNotBeImported"].Value);
                await PopulateMailboxesForPostErrorAsync(model, sourceAccount);
                return View("TenantManagement", model);
            }
        }

        // Rebuilds the mailbox list for the view when a POST validation fails.
        private async Task PopulateMailboxesForPostErrorAsync(TenantManagementViewModel model, MailAccount sourceAccount)
        {
            model.SourceAccountName = sourceAccount.Name;
            model.SourceEmailAddress = sourceAccount.EmailAddress;
            try
            {
                model.Mailboxes = await GetTenantMailboxesWithExistingAsync(
                    sourceAccount.ClientId!,
                    sourceAccount.ClientSecret!,
                    sourceAccount.TenantId!,
                    includeDisabled: false);

                // Preserve the user's selection state on the rendered checkboxes.
                var selectedSet = (model.SelectedMailboxes ?? new List<string>())
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => a.Trim().ToLowerInvariant())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var mailbox in model.Mailboxes)
                {
                    if (selectedSet.Contains(mailbox.EmailAddress.Trim().ToLowerInvariant()) && !mailbox.AlreadyExists)
                    {
                        // Marking via a transient flag is not available; the view relies on SelectedMailboxes.
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reloading tenant mailboxes after POST validation failure");
                model.Mailboxes = new List<TenantMailboxViewModel>();
                model.ErrorMessage = _localizer["M365TenantMailboxesCouldNotBeListed"].Value;
            }
        }

        // GET: MailAccounts/ImportCsv
        [HttpGet]
        public IActionResult ImportCsv()
        {
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            if (!authService.IsCurrentUserAdmin(HttpContext))
            {
                _logger.LogWarning("Non-admin user attempted to access CSV bulk import page");
                TempData["ErrorMessage"] = _localizer["CsvImportAdminOnly"].Value;
                return RedirectToAction(nameof(Index));
            }

            var model = new BulkImportImapViewModel
            {
                ImapPort = 993,
                UseSSL = true,
                IsEnabled = true,
                SkipExisting = true
            };
            return View(model);
        }

        // POST: MailAccounts/ImportCsv
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportCsv(BulkImportImapViewModel model)
        {
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            if (!authService.IsCurrentUserAdmin(HttpContext))
            {
                _logger.LogWarning("Non-admin user attempted CSV bulk import");
                TempData["ErrorMessage"] = _localizer["CsvImportAdminOnly"].Value;
                return RedirectToAction(nameof(Index));
            }

            if (model.CsvFile == null || model.CsvFile.Length == 0)
            {
                ModelState.AddModelError("CsvFile", _localizer["CsvImportNoFile"].Value);
            }

            if (model.CsvFile != null && model.CsvFile.Length > _csvImportOptions.MaxFileSizeBytes)
            {
                ModelState.AddModelError("CsvFile",
                    _localizer["CsvImportFileTooLarge",
                        Math.Round(model.CsvFile.Length / 1_000_000.0, 1),
                        Math.Round(_csvImportOptions.MaxFileSizeBytes / 1_000_000.0, 1)].Value);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var result = new CsvImportResultViewModel();

            try
            {
                var rows = new List<CsvParsedRow>();
                var failedRows = new List<CsvImportFailedRow>();

                // ModelState rejected a missing file above, so it is present here.
                using (var stream = model.CsvFile!.OpenReadStream())
                using (var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true))
                {
                    int lineNumber = 0;
                    string[]? headers = null;
                    var headerIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                    using (var parser = new Microsoft.VisualBasic.FileIO.TextFieldParser(reader))
                    {
                        parser.SetDelimiters(",");
                        parser.HasFieldsEnclosedInQuotes = true;

                        while (!parser.EndOfData)
                        {
                            lineNumber++;
                            string[]? fields;

                            try
                            {
                                fields = parser.ReadFields();
                            }
                            catch (Microsoft.VisualBasic.FileIO.MalformedLineException ex)
                            {
                                failedRows.Add(new CsvImportFailedRow
                                {
                                    LineNumber = lineNumber,
                                    Email = string.Empty,
                                    Reason = _localizer["CsvImportMalformedLine"].Value
                                });
                                _logger.LogWarning(ex, "Malformed CSV line {LineNumber}", lineNumber);
                                continue;
                            }

                            if (fields == null) continue;

                            if (lineNumber == 1)
                            {
                                var trimmed = fields.Select(f => f?.Trim() ?? string.Empty).ToArray();
                                if (trimmed.Any(h => h.Length > 0))
                                {
                                    headers = trimmed;
                                    for (int i = 0; i < headers.Length; i++)
                                    {
                                        headerIndex[headers[i]] = i;
                                    }
                                    continue;
                                }
                            }

                            var row = ParseCsvRow(fields, headerIndex, model, lineNumber, failedRows, _localizer);
                            if (row != null)
                            {
                                rows.Add(row);
                            }
                        }
                    }
                }

                result.FailedRows.AddRange(failedRows);
                result.FailedCount = failedRows.Count;

                if (rows.Count == 0)
                {
                    result.FailedRows.Insert(0, new CsvImportFailedRow
                    {
                        LineNumber = 0,
                        Email = string.Empty,
                        Reason = _localizer["CsvImportNoValidRows"].Value
                    });
                    result.FailedCount = result.FailedRows.Count;
                    return View("CsvImportResult", result);
                }

                if (rows.Count > _csvImportOptions.MaxRows)
                {
                    result.FailedRows.Insert(0, new CsvImportFailedRow
                    {
                        LineNumber = 0,
                        Email = string.Empty,
                        Reason = _localizer["CsvImportTooManyRows", rows.Count, _csvImportOptions.MaxRows].Value
                    });
                    result.FailedCount = result.FailedRows.Count;
                    return View("CsvImportResult", result);
                }

                var dedupedRows = rows
                    .GroupBy(r => r.Email!.Trim().ToLowerInvariant())
                    .Select(g => g.First())
                    .ToList();

                var dedupSkipped = rows.Count - dedupedRows.Count;
                if (dedupSkipped > 0)
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in rows)
                    {
                        var key = row.Email!.Trim().ToLowerInvariant();
                        if (!seen.Add(key))
                        {
                            result.SkippedRows.Add(new CsvImportSkippedRow
                            {
                                Email = row.Email,
                                Reason = _localizer["CsvImportDuplicateInFile"].Value
                            });
                        }
                    }
                }

                var incomingEmails = dedupedRows
                    .Select(r => r.Email!.Trim().ToLowerInvariant())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var existingEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                const int chunkSize = 500;
                var emailList = incomingEmails.ToList();
                for (int i = 0; i < emailList.Count; i += chunkSize)
                {
                    var chunk = emailList.Skip(i).Take(chunkSize).ToList();
                    var matches = await _context.MailAccounts
                        .Where(a => a.Provider == ProviderType.IMAP && chunk.Contains(a.EmailAddress.ToLower()))
                        .Select(a => a.EmailAddress.ToLower())
                        .ToListAsync();
                    foreach (var m in matches)
                    {
                        existingEmails.Add(m);
                    }
                }

                var accountsToCreate = new List<MailAccount>();
                var prefix = string.IsNullOrWhiteSpace(model.NamePrefix) ? "IMAP" : model.NamePrefix!.Trim();

                foreach (var row in dedupedRows)
                {
                    var emailLower = row.Email!.Trim().ToLowerInvariant();
                    if (existingEmails.Contains(emailLower))
                    {
                        if (model.SkipExisting)
                        {
                            result.SkippedRows.Add(new CsvImportSkippedRow
                            {
                                Email = row.Email,
                                Reason = _localizer["CsvImportAlreadyExists"].Value
                            });
                        }
                        else
                        {
                            result.FailedRows.Add(new CsvImportFailedRow
                            {
                                LineNumber = row.LineNumber,
                                Email = row.Email,
                                Reason = _localizer["CsvImportAlreadyExists"].Value
                            });
                            result.FailedCount++;
                        }
                        continue;
                    }

                    var server = row.ImapServer ?? model.ImapServer;
                    if (string.IsNullOrWhiteSpace(server))
                    {
                        result.FailedRows.Add(new CsvImportFailedRow
                        {
                            LineNumber = row.LineNumber,
                            Email = row.Email,
                            Reason = _localizer["CsvImportMissingServer", row.LineNumber].Value
                        });
                        result.FailedCount++;
                        continue;
                    }

                    var name = string.IsNullOrWhiteSpace(row.Name)
                        ? $"{prefix} - <{row.Email}>"
                        : row.Name!.Trim();

                    var account = new MailAccount
                    {
                        Name = name,
                        EmailAddress = row.Email!.Trim(),
                        ImapServer = server,
                        ImapPort = row.ImapPort ?? model.ImapPort,
                        Username = string.IsNullOrWhiteSpace(row.Username) ? row.Email!.Trim() : row.Username!.Trim(),
                        Password = row.Password,
                        UseSSL = row.UseSSL ?? model.UseSSL,
                        IsEnabled = model.IsEnabled,
                        Provider = ProviderType.IMAP,
                        ExcludedFolders = string.Empty,
                        DeleteAfterDays = model.DeleteAfterDays,
                        LocalRetentionDays = model.LocalRetentionDays,
                        LastSync = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                    };

                    accountsToCreate.Add(account);
                    result.CreatedRows.Add(new CsvImportCreatedRow
                    {
                        Email = account.EmailAddress,
                        Name = account.Name
                    });
                }

                if (accountsToCreate.Count == 0)
                {
                    result.CreatedCount = 0;
                    result.SkippedCount = result.SkippedRows.Count;
                    _logger.LogInformation("CSV bulk import produced no new accounts (all skipped or failed)");
                    return View("CsvImportResult", result);
                }

                _context.MailAccounts.AddRange(accountsToCreate);
                await _context.SaveChangesAsync();

                result.CreatedCount = accountsToCreate.Count;
                result.SkippedCount = result.SkippedRows.Count;

                var currentUsername = authService.GetCurrentUserDisplayName(HttpContext);
                if (!string.IsNullOrEmpty(currentUsername))
                {
                    await _accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account,
                        searchParameters: $"CSV bulk import: {result.CreatedCount} IMAP accounts created, {result.SkippedCount} skipped, {result.FailedCount} failed");
                }

                _logger.LogInformation("CSV bulk import completed: {Created} created, {Skipped} skipped, {Failed} failed",
                    result.CreatedCount, result.SkippedCount, result.FailedCount);

                return View("CsvImportResult", result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing CSV bulk import");
                ModelState.AddModelError("", $"{_localizer["CsvImportCouldNotBeProcessed"]}: {ex.Message}");
                return View(model);
            }
        }

        // GET: MailAccounts/DownloadExampleCsv
        [HttpGet]
        public IActionResult DownloadExampleCsv()
        {
            var authService = HttpContext.RequestServices.GetRequiredService<MailArchiver.Services.IAuthenticationService>();
            if (!authService.IsCurrentUserAdmin(HttpContext))
            {
                return RedirectToAction(nameof(Index));
            }

            var csv = "email,password,name,username,imap_server,imap_port,use_ssl\r\n"
                + "alice@firma.de,pass1,Alice Müller,,,993,\r\n"
                + "bob@firma.de,pass2,,bob@firma.de,,,,\r\n"
                + "charlie@extern.de,pass3,,charlie,mail.extern.de,143,false\r\n";
            var bytes = System.Text.Encoding.UTF8.GetBytes(csv);
            return File(bytes, "text/csv", "imap-import-example.csv");
        }

        private static CsvParsedRow? ParseCsvRow(string[] fields, Dictionary<string, int> headerIndex,
            BulkImportImapViewModel model, int lineNumber, List<CsvImportFailedRow> failedRows,
            IStringLocalizer<SharedResource> localizer)
        {
            string email = string.Empty;
            string password = string.Empty;
            string? name = null;
            string? username = null;
            string? imapServer = null;
            int? imapPort = null;
            bool? useSsl = null;

            if (headerIndex.Count > 0)
            {
                email = GetFieldValue(fields, headerIndex, "email");
                password = GetFieldValueRaw(fields, headerIndex, "password");
                name = GetFieldValueOrNull(fields, headerIndex, "name");
                username = GetFieldValueOrNull(fields, headerIndex, "username");
                imapServer = GetFieldValueOrNull(fields, headerIndex, "imap_server");
                var portStr = GetFieldValueOrNull(fields, headerIndex, "imap_port");
                if (!string.IsNullOrWhiteSpace(portStr))
                {
                    if (int.TryParse(portStr.Trim(), out var port) && port >= 1 && port <= 65535)
                    {
                        imapPort = port;
                    }
                    else
                    {
                        failedRows.Add(new CsvImportFailedRow
                        {
                            LineNumber = lineNumber,
                            Email = email,
                            Reason = localizer["CsvImportInvalidPort", lineNumber, portStr].Value
                        });
                        return null;
                    }
                }
                var sslStr = GetFieldValueOrNull(fields, headerIndex, "use_ssl");
                if (!string.IsNullOrWhiteSpace(sslStr))
                {
                    if (bool.TryParse(sslStr.Trim(), out var ssl))
                    {
                        useSsl = ssl;
                    }
                    else
                    {
                        failedRows.Add(new CsvImportFailedRow
                        {
                            LineNumber = lineNumber,
                            Email = email,
                            Reason = localizer["CsvImportInvalidUseSsl", lineNumber, sslStr].Value
                        });
                        return null;
                    }
                }
            }
            else if (fields.Length >= 2)
            {
                email = fields[0]?.Trim() ?? string.Empty;
                password = fields[1] ?? string.Empty;
                if (fields.Length >= 3) name = fields[2];
                if (fields.Length >= 4) username = fields[3];
                if (fields.Length >= 5) imapServer = fields[4];
                if (fields.Length >= 6 && int.TryParse(fields[5]?.Trim(), out var port) && port >= 1 && port <= 65535)
                    imapPort = port;
                if (fields.Length >= 7 && bool.TryParse(fields[6]?.Trim(), out var ssl))
                    useSsl = ssl;
            }

            if (string.IsNullOrWhiteSpace(email))
            {
                failedRows.Add(new CsvImportFailedRow
                {
                    LineNumber = lineNumber,
                    Email = string.Empty,
                    Reason = localizer["CsvImportMissingEmail", lineNumber].Value
                });
                return null;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                failedRows.Add(new CsvImportFailedRow
                {
                    LineNumber = lineNumber,
                    Email = email,
                    Reason = localizer["CsvImportMissingPassword", lineNumber].Value
                });
                return null;
            }

            return new CsvParsedRow
            {
                LineNumber = lineNumber,
                Email = email,
                Password = password,
                Name = name,
                Username = username,
                ImapServer = imapServer,
                ImapPort = imapPort,
                UseSSL = useSsl
            };
        }

        private static string GetFieldValue(string[] fields, Dictionary<string, int> headerIndex, string name)
        {
            if (headerIndex.TryGetValue(name, out var idx) && idx < fields.Length)
            {
                return fields[idx]?.Trim() ?? string.Empty;
            }
            return string.Empty;
        }

        private static string GetFieldValueRaw(string[] fields, Dictionary<string, int> headerIndex, string name)
        {
            if (headerIndex.TryGetValue(name, out var idx) && idx < fields.Length)
            {
                return fields[idx] ?? string.Empty;
            }
            return string.Empty;
        }

        private static string? GetFieldValueOrNull(string[] fields, Dictionary<string, int> headerIndex, string name)
        {
            if (headerIndex.TryGetValue(name, out var idx) && idx < fields.Length)
            {
                var val = fields[idx];
                return string.IsNullOrWhiteSpace(val) ? null : val.Trim();
            }
            return null;
        }
    }
}
