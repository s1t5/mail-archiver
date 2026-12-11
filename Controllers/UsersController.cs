using MailArchiver.Attributes;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.ViewModels;
using MailArchiver.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace MailArchiver.Controllers
{
    public class UsersController : Controller
    {
        private readonly IUserService _userService;
        private readonly MailArchiverDbContext _context;
        private readonly ILogger<UsersController> _logger;
        private readonly MailArchiver.Services.IAuthenticationService _authService;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly IAccessLogService _accessLogService;
        private readonly IServiceScopeFactory _serviceScopeFactory;

        public UsersController(IUserService userService, MailArchiverDbContext context, ILogger<UsersController> logger, MailArchiver.Services.IAuthenticationService authService, IStringLocalizer<SharedResource> localizer, IAccessLogService accessLogService, IServiceScopeFactory serviceScopeFactory)
        {
            _userService = userService;
            _context = context;
            _logger = logger;
            _authService = authService;
            _localizer = localizer;
            _accessLogService = accessLogService;
            _serviceScopeFactory = serviceScopeFactory;
        }

        // GET: Users
        [AdminRequired]
        public async Task<IActionResult> Index()
        {
            var users = await _userService.GetAllUsersAsync();
            return View(users);
        }

        // GET: Users/Details/5
        [AdminRequired]
        public async Task<IActionResult> Details(int id)
        {
            var user = await _userService.GetUserByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            // Get user's mail accounts
            var mailAccounts = await _userService.GetUserMailAccountsAsync(id);
            ViewBag.MailAccounts = mailAccounts;

            return View(user);
        }

        // GET: Users/Create
        [AdminRequired]
        public IActionResult Create()
        {
            return View(new CreateUserViewModel());
        }

        // POST: Users/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdminRequired]
        public async Task<IActionResult> Create(CreateUserViewModel model, string password)
        {
            if (model == null)
                return BadRequest();

            _logger.LogInformation("Create user called with Username: {Username}, Email: {Email}, Password length: {PasswordLength}",
                model.Username, model.Email, password?.Length ?? 0);

            // Validate password
            if (string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning("Password is null or empty");
                ModelState.AddModelError("password", _localizer["PasswordRequired"]);
            }
            else if (!ValidatePasswordRequirements(password, out var passwordErrors))
            {
                _logger.LogWarning("Password does not meet requirements");
                foreach (var error in passwordErrors)
                {
                    ModelState.AddModelError("password", error);
                }
            }

            // Check if username or email already exists only if other validations pass
            if (ModelState.IsValid)
            {
                var existingUser = await _userService.GetUserByUsernameAsync(model.Username);
                if (existingUser != null)
                {
                    ModelState.AddModelError("Username", _localizer["UsernameExists"]);
                }

                var existingEmailUser = await _userService.GetUserByEmailAsync(model.Email);
                if (existingEmailUser != null)
                {
                    ModelState.AddModelError("Email", _localizer["EmailExists"]);
                }
            }

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("ModelState is invalid. Errors: {Errors}",
                    string.Join(", ", ModelState.SelectMany(x => x.Value?.Errors.Select(e => $"{x.Key}: {e.ErrorMessage}") ?? Enumerable.Empty<string>())));
                // Pass the password back to the view for form retention
                ViewBag.Password = password;
                return View(model);
            }

            try
            {
                // Create the user
                var newUser = await _userService.CreateUserAsync(
                    model.Username,
                    model.Email,
                    password!,
                    model.IsAdmin);

                // Set self-manager flag if specified
                if (model.IsSelfManager)
                {
                    newUser.IsSelfManager = true;
                    await _userService.UpdateUserAsync(newUser);
                }

                    // Log the user creation action using a separate task to avoid DbContext concurrency issues
                    var currentUsername = _authService.GetCurrentUserDisplayName(HttpContext);
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                using var scope = _serviceScopeFactory.CreateScope();
                                var accessLogService = scope.ServiceProvider.GetRequiredService<IAccessLogService>();
                                await accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                                    searchParameters: $"Created user: {newUser.Username}");
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error logging user creation action by {Username}", currentUsername);
                            }
                        });
                    }

                TempData["SuccessMessage"] = _localizer["UserCreatedSuccess", newUser.Username].Value;
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating user: {Message}", ex.Message);
                ModelState.AddModelError("", $"{_localizer["ErrorOccurred"]}: {ex.Message}");
                return View(model);
            }
        }

        // GET: Users/Edit/5
        [AdminRequired]
        public async Task<IActionResult> Edit(int id)
        {
            var user = await _userService.GetUserByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var model = new EditUserViewModel
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                IsAdmin = user.IsAdmin,
                IsSelfManager = user.IsSelfManager,
                IsActive = user.IsActive
            };

            ViewBag.IsOidcUser = !string.IsNullOrEmpty(user.OAuthRemoteUserId);
            ViewBag.IsTwoFactorEnabled = user.IsTwoFactorEnabled;

            return View(model);
        }

        // POST: Users/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdminRequired]
        public async Task<IActionResult> Edit(int id, EditUserViewModel model, string? newPassword)
        {
            if (model == null)
                return BadRequest();

            _logger.LogInformation("Edit POST called with id: {Id}, user: {User}, newPassword length: {PasswordLength}",
                id, model.Username, newPassword?.Length ?? 0);

            if (id != model.Id)
            {
                _logger.LogWarning("ID mismatch: route id {RouteId} != model.Id {UserId}", id, model.Id);
                return NotFound();
            }

            // Get existing user to check if it's an OIDC user
            var existingUser = await _userService.GetUserByIdAsync(id);
            if (existingUser == null)
            {
                _logger.LogWarning("User not found with id: {Id}", id);
                return NotFound();
            }

            ViewBag.IsOidcUser = !string.IsNullOrEmpty(existingUser.OAuthRemoteUserId);
            ViewBag.IsTwoFactorEnabled = existingUser.IsTwoFactorEnabled;

            // SECURITY: OIDC users cannot have passwords set
            if (!string.IsNullOrEmpty(existingUser.OAuthRemoteUserId) && !string.IsNullOrWhiteSpace(newPassword))
            {
                _logger.LogWarning("Attempted to set password for OIDC user {Username} (ID: {UserId}) - denied", 
                    existingUser.Username, existingUser.Id);
                ModelState.AddModelError("newPassword", _localizer["OidcUserCannotHavePassword" ]);
            }

            // SECURITY: OIDC users cannot have their username changed
            if (!string.IsNullOrEmpty(existingUser.OAuthRemoteUserId) && existingUser.Username != model.Username)
            {
                _logger.LogWarning("Attempted to change username for OIDC user {Username} (ID: {UserId}) - denied", 
                    existingUser.Username, existingUser.Id);
                ModelState.AddModelError("Username", _localizer["OidcUserCannotChangeUsername"]);
            }

            // Validate new password if provided (and not an OIDC user)
            if (!string.IsNullOrWhiteSpace(newPassword))
            {
                if (!ValidatePasswordRequirements(newPassword, out var passwordErrors))
                {
                    _logger.LogWarning("New password does not meet requirements");
                    foreach (var error in passwordErrors)
                    {
                        ModelState.AddModelError("newPassword", error);
                    }
                }
            }

            _logger.LogInformation("ModelState.IsValid: {IsValid}", ModelState.IsValid);
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("ModelState is invalid. Errors: {Errors}",
                    string.Join(", ", ModelState.SelectMany(x => x.Value?.Errors.Select(e => $"{x.Key}: {e.ErrorMessage}") ?? Enumerable.Empty<string>())));
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _logger.LogInformation("Attempting to update user with id: {Id}", id);

                    // Check if trying to remove admin rights from the last admin
                    if (existingUser.IsAdmin && !model.IsAdmin)
                    {
                        var adminCount = await _userService.GetAdminCountAsync();
                        if (adminCount <= 1)
                        {
                            _logger.LogWarning("Cannot remove admin rights. At least one admin must exist.");
                            ModelState.AddModelError("IsAdmin", _localizer["CannotRemoveAdmin"]);
                            return View(model);
                        }
                    }

                    // Update user properties
                    _logger.LogInformation("Updating user properties for user: {Username}", existingUser.Username);

                    // A changed role, activation status or password is detected by
                    // UserService.UpdateUserAsync, which rotates the security stamp so the
                    // cookies issued for the old state stop working.

                    existingUser.Username = model.Username;
                    existingUser.Email = model.Email;
                    existingUser.IsAdmin = model.IsAdmin;
                    existingUser.IsSelfManager = model.IsSelfManager;
                    existingUser.IsActive = model.IsActive;

                    // SECURITY: When activating an OIDC user, also clear the RequiresApproval flag
                    if (model.IsActive && existingUser.RequiresApproval)
                    {
                        existingUser.RequiresApproval = false;
                        _logger.LogInformation("Clearing RequiresApproval flag for activated OIDC user {Username} (ID: {UserId})",
                            existingUser.Username, existingUser.Id);
                    }

                    // Update password if provided
                    if (!string.IsNullOrWhiteSpace(newPassword))
                    {
                        _logger.LogInformation("Updating password for user: {Username}", existingUser.Username);
                        existingUser.PasswordHash = _userService.HashPassword(newPassword);
                    }

                    _logger.LogInformation("Attempting to update user: {Username}", existingUser.Username);
                    var result = await _userService.UpdateUserAsync(existingUser);
                    if (result)
                    {
                    _logger.LogInformation("User '{Username}' updated successfully.", existingUser.Username);
                    
                    // Log the user update action using a separate task to avoid DbContext concurrency issues
                    var currentUsername = _authService.GetCurrentUserDisplayName(HttpContext);
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                using var scope = _serviceScopeFactory.CreateScope();
                                var accessLogService = scope.ServiceProvider.GetRequiredService<IAccessLogService>();
                                await accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                                    searchParameters: $"Updated user: {existingUser.Username}");
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error logging user update action by {Username}", currentUsername);
                            }
                        });
                    }
                    
                    TempData["SuccessMessage"] = _localizer["UserUpdated", existingUser.Username].Value;
                    return RedirectToAction(nameof(Index));
                    }
                    else
                    {
                        _logger.LogWarning("Failed to update user: {Username}", existingUser.Username);
                        ModelState.AddModelError("", _localizer["UserUpdateFailed"]);
                        return View(model);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error updating user: {Message}", ex.Message);
                    ModelState.AddModelError("", $"{_localizer["ErrorOccurred"]}: {ex.Message}");
                    return View(model);
                }
            }

            // If we get here, something went wrong with validation or model binding
            // Preserve the values that the user entered in the form
            _logger.LogInformation("Returning view with validation errors");
            return View(model);
        }

        // POST: Users/ResetTwoFactor/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdminRequired]
        public async Task<IActionResult> ResetTwoFactor(int id)
        {
            try
            {
                var user = await _userService.GetUserByIdAsync(id);
                if (user == null)
                {
                    TempData["ErrorMessage"] = _localizer["UserNotFound"].Value;
                    return RedirectToAction(nameof(Index));
                }

                // Reset 2FA properties
                user.IsTwoFactorEnabled = false;
                user.TwoFactorSecret = null;
                user.TwoFactorBackupCodes = null;

                var result = await _userService.UpdateUserAsync(user);
                if (result)
                {
                    TempData["SuccessMessage"] = _localizer["TwoFactorResetSuccess", user.Username].Value;
                }
                else
                {
                    TempData["ErrorMessage"] = _localizer["TwoFactorResetFail", user.Username].Value;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resetting 2FA for user: {Message}", ex.Message);
                TempData["ErrorMessage"] = $"{_localizer["ErrorOccurred"]}: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: Users/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AdminRequired]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var user = await _userService.GetUserByIdAsync(id);
                if (user == null)
                {
                    TempData["ErrorMessage"] = _localizer["UserNotFound"].Value;
                    return RedirectToAction(nameof(Index));
                }

                // Prevent deleting the last admin user
                if (user.IsAdmin)
                {
                    var adminCount = await _userService.GetAdminCountAsync();
                    if (adminCount <= 1)
                    {
                        TempData["ErrorMessage"] = _localizer["UserDeleteAdmin"].Value;
                        return RedirectToAction(nameof(Index));
                    }
                }

                var result = await _userService.DeleteUserAsync(id);
                if (result)
                {
                    // Log the user deletion action using a separate task to avoid DbContext concurrency issues
                    var currentUsername = _authService.GetCurrentUserDisplayName(HttpContext);
                    if (!string.IsNullOrEmpty(currentUsername))
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                using var scope = _serviceScopeFactory.CreateScope();
                                var accessLogService = scope.ServiceProvider.GetRequiredService<IAccessLogService>();
                                await accessLogService.LogAccessAsync(currentUsername, AccessLogType.Account, 
                                    searchParameters: $"Deleted user: {user.Username}");
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error logging user deletion action by {Username}", currentUsername);
                            }
                        });
                    }
                    
                    TempData["SuccessMessage"] = _localizer["UserDeleteSuccess", user.Username].Value;
                }
                else
                {
                    TempData["ErrorMessage"] = _localizer["UserDeleteFail", user.Username].Value;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting user: {Message}", ex.Message);
                TempData["ErrorMessage"] = $"{_localizer["ErrorOccurred"]}: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Users/AssignAccounts/5
        [AdminRequired]
        public async Task<IActionResult> AssignAccounts(int id)
        {
            var user = await _userService.GetUserByIdAsync(id);
            if (user == null)
            {
                TempData["ErrorMessage"] = _localizer["UserNotFound"].Value;
                return RedirectToAction(nameof(Index));
            }

            // Get all mail accounts
            var allAccounts = await _context.MailAccounts.OrderBy(a => a.Name).ToListAsync();

            // Get currently assigned accounts
            var assignedAccounts = await _userService.GetUserMailAccountsAsync(id);
            var assignedAccountIds = assignedAccounts.Select(a => a.Id).ToList();

            var model = new UserMailAccountViewModel
            {
                User = user,
                AllMailAccounts = allAccounts,
                AssignedAccountIds = assignedAccountIds
            };

            return View(model);
        }

        // POST: Users/AssignAccounts/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdminRequired]
        public async Task<IActionResult> AssignAccounts(int id, int[] selectedAccountIds)
        {
            try
            {
                var user = await _userService.GetUserByIdAsync(id);
                if (user == null)
                {
                    TempData["ErrorMessage"] = _localizer["UserNotFound"].Value;
                    return RedirectToAction(nameof(Index));
                }

                // Get currently assigned accounts
                var currentAssignedAccounts = await _userService.GetUserMailAccountsAsync(id);
                var currentAssignedIds = currentAssignedAccounts.Select(a => a.Id).ToList();

                // Remove accounts that are no longer selected
                foreach (var accountId in currentAssignedIds)
                {
                    if (!selectedAccountIds.Contains(accountId))
                    {
                        await _userService.RemoveMailAccountFromUserAsync(id, accountId);
                    }
                }

                // Add newly selected accounts
                foreach (var accountId in selectedAccountIds)
                {
                    if (!currentAssignedIds.Contains(accountId))
                    {
                        await _userService.AssignMailAccountToUserAsync(id, accountId);
                    }
                }

                TempData["SuccessMessage"] = _localizer["AccountAssignmentSuccess", user.Username].Value;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating mail account assignments: {Message}", ex.Message);
                TempData["ErrorMessage"] = $"{_localizer["ErrorOccurred"]}: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Users/ChangePassword
        [HttpGet]
        public async Task<IActionResult> ChangePassword()
        {
            // Get the current user's information
            var currentUsername = _authService.GetCurrentUserDisplayName(HttpContext);
            var currentUser = await _userService.GetUserByUsernameAsync(currentUsername);
            if (currentUser == null)
            {
                TempData["ErrorMessage"] = _localizer["UserNotFound"].Value;
                return RedirectToAction("Index", "Home");
            }

            // SECURITY: OIDC users cannot change their password (they authenticate via OIDC provider)
            if (!string.IsNullOrEmpty(currentUser.OAuthRemoteUserId))
            {
                TempData["ErrorMessage"] = _localizer["OidcUserCannotChangePassword"].Value;
                return RedirectToAction("Index", "Home");
            }

            // For security reasons, we don't want to pass the full user object to the view
            // Instead, we'll create a simple view model with just the username
            ViewBag.Username = currentUser.Username;
            ViewBag.UserHasPassword = !string.IsNullOrEmpty(currentUser.PasswordHash);
            ViewBag.MustChangePassword = HttpContext.User.HasClaim(MailArchiver.Auth.Helpers.AuthClaimTypes.MustChangePassword, bool.TrueString);
            return View();
        }

        // POST: Users/ChangePassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string? currentPassword, string newPassword, string confirmNewPassword)
        {
            // Get the current user's information
            var currentUsername = _authService.GetCurrentUserDisplayName(HttpContext);
            var currentUser = await _userService.GetUserByUsernameAsync(currentUsername);
            if (currentUser == null)
            {
                TempData["ErrorMessage"] = _localizer["UserNotFound"].Value;
                return RedirectToAction("Index", "Home");
            }

            // Check if password change is forced. The requirement is a claim of the auth cookie.
            var mustChangePassword = HttpContext.User.HasClaim(MailArchiver.Auth.Helpers.AuthClaimTypes.MustChangePassword, bool.TrueString);
            var userHasPassword = !string.IsNullOrEmpty(currentUser.PasswordHash);

            // Validate input
            if (userHasPassword && string.IsNullOrWhiteSpace(currentPassword))
            {
                ModelState.AddModelError("currentPassword", _localizer["PasswordCurrentRequired"]);
            }

            if (string.IsNullOrWhiteSpace(newPassword))
            {
                ModelState.AddModelError("newPassword", _localizer["PasswordNewRequired"]);
            }
            else if (!ValidatePasswordRequirements(newPassword, out var passwordErrors))
            {
                foreach (var error in passwordErrors)
                {
                    ModelState.AddModelError("newPassword", error);
                }
            }
            else if (newPassword != confirmNewPassword)
            {
                ModelState.AddModelError("confirmNewPassword", _localizer["PasswordNotMatch"]);
            }

            // If validation passes, check current password
            if (ModelState.IsValid)
            {
                // Verify current password if user has a password
                var isCurrentPasswordValid = !userHasPassword || await _userService.AuthenticateUserAsync(currentUser.Username, currentPassword!);
                if (!isCurrentPasswordValid)
                {
                    ModelState.AddModelError("currentPassword", _localizer["PasswordCurrentIncorrect"]);
                }
                else
                {
                    // If forced password change, ensure new password is different from current
                    if (mustChangePassword && currentPassword == newPassword)
                    {
                        ModelState.AddModelError("newPassword", _localizer["PasswordMustBeDifferent"]);
                    }
                    else
                    {
                        // Update password
                        try
                        {
                            // SECURITY: UpdateUserAsync rotates the security stamp because the
                            // password hash changed, so every other session for this user is
                            // rejected on its next request. The current session is re-issued
                            // below with the new stamp and stays signed in.
                            currentUser.PasswordHash = _userService.HashPassword(newPassword);
                            var result = await _userService.UpdateUserAsync(currentUser);

                            if (result)
                            {
                                await _authService.RefreshSessionAsync(currentUser);

                                // A forced change is over with the re-issued cookie: the claim is only
                                // issued while the account still uses the bootstrap password.
                                if (mustChangePassword)
                                {
                                    _logger.LogInformation("User {Username} successfully changed password after initial setup", currentUser.Username);
                                }
                                
                                TempData["SuccessMessage"] = _localizer["PasswordChangeSuccess"].Value;
                                return RedirectToAction("Index", "Home");
                            }
                            else
                            {
                                ModelState.AddModelError("", _localizer["PasswordChangeFail"]);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error updating password for user: {Username}", currentUser.Username);
                            ModelState.AddModelError("", $"{_localizer["ErrorOccurred"]}: {ex.Message}");
                        }
                    }
                }
            }

            // If we get here, something went wrong
            ViewBag.Username = currentUser.Username;
            ViewBag.MustChangePassword = mustChangePassword;
            ViewBag.UserHasPassword = !string.IsNullOrEmpty(currentUser.PasswordHash);
            return View();
        }

        // POST: Users/ToggleActive/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdminRequired]
        public async Task<IActionResult> ToggleActive(int id)
        {
            try
            {
                var user = await _userService.GetUserByIdAsync(id);
                if (user == null)
                {
                    TempData["ErrorMessage"] = _localizer["UserNotFound"].Value;
                    return RedirectToAction(nameof(Index));
                }

                // Prevent disabling the last admin user
                if (user.IsAdmin && user.IsActive)
                {
                    var adminCount = await _userService.GetAdminCountAsync();
                    if (adminCount <= 1)
                    {
                        TempData["ErrorMessage"] = _localizer["CannotDisableAdmin"].Value;
                        return RedirectToAction(nameof(Index));
                    }
                }

                var result = await _userService.SetUserActiveStatusAsync(id, !user.IsActive);
                if (result)
                {
                    TempData["SuccessMessage"] = _localizer["UserChangeActiveSuccess", user.Username, (user.IsActive ? _localizer["UserEnabled"] : _localizer["UserDisabled"])].Value;
                }
                else
                {
                    TempData["ErrorMessage"] = _localizer["UserChangeActiveFail", user.Username, (user.IsActive ? _localizer["UserEnabled"] : _localizer["UserDisabled"])].Value;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling user active status: {Message}", ex.Message);
                TempData["ErrorMessage"] = $"{_localizer["ErrorOccurred"]}: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // Helper method to validate password requirements
        private bool ValidatePasswordRequirements(string password, out List<string> errors)
        {
            errors = new List<string>();
            
            if (password.Length < 10)
            {
                errors.Add(_localizer["PasswordMinLength"].Value);
            }
            
            if (!password.Any(char.IsUpper))
            {
                errors.Add(_localizer["PasswordRequiresUppercase"].Value);
            }
            
            if (!password.Any(char.IsLower))
            {
                errors.Add(_localizer["PasswordRequiresLowercase"].Value);
            }
            
            if (!password.Any(char.IsDigit))
            {
                errors.Add(_localizer["PasswordRequiresNumber"].Value);
            }
            
            if (!password.Any(ch => !char.IsLetterOrDigit(ch)))
            {
                errors.Add(_localizer["PasswordRequiresSpecialChar"].Value);
            }
            
            return errors.Count == 0;
        }
    }
}
