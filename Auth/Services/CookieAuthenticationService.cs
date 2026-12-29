using MailArchiver.Auth.Helpers;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace MailArchiver.Auth.Services
{
    public class CookieAuthenticationService : MailArchiver.Services.IAuthenticationService
    {
        private readonly Models.AuthenticationOptions _authOptions;
        private readonly IUserService _userService;
        private readonly MailArchiverDbContext _dbContext;
        private readonly ILogger<CookieAuthenticationService> _logger;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CookieAuthenticationService(
            IOptions<Models.AuthenticationOptions> authOptions,
            IUserService userService,
            MailArchiverDbContext dbContext,
            ILogger<CookieAuthenticationService> logger,
            IHttpContextAccessor httpContextAccessor)
        {
            _authOptions = authOptions.Value;
            _userService = userService;
            _dbContext = dbContext;
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
        }

        public bool IsAuthenticationRequired()
        {
            return true; // Always require authentication
        }

        public bool ValidateCredentials(string username, string password)
        {
            // All authentication should go through the database user system
            return _userService.AuthenticateUserAsync(username, password).Result;
        }

        public async Task StartUserSessionAsync(
            User user
            , bool rememberMe = false)
        {
            // Get the user to build claims
            if (user == null)
            {
                _logger.LogWarning("Attempt to sign in non-existent user");
                return;
            }

            await SignInAsync(user, rememberMe);

            _logger.LogInformation("User '{Username}' signed in successfully", user.Username);
        }

        /// <summary>
        /// Re-issues the current browser's cookie after its security stamp was rotated
        /// (self-service password change). Other sessions keep the old stamp and are
        /// rejected on their next request.
        /// </summary>
        public async Task RefreshSessionAsync(User user)
        {
            if (user == null)
            {
                return;
            }

            var context = _httpContextAccessor.HttpContext;
            if (context == null)
            {
                return;
            }

            // Preserve the lifetime the caller already chose (remember-me or session cookie).
            // Read it from the principal that was validated at the start of this request;
            // re-authenticating here would run the stamp check against the value that was
            // just rotated and reject the very cookie we are about to replace.
            var rememberMe = string.Equals(
                context.User?.FindFirst(AuthClaimTypes.RememberMe)?.Value,
                bool.TrueString,
                StringComparison.OrdinalIgnoreCase);

            await SignInAsync(user, rememberMe);

            _logger.LogInformation("Session for user '{Username}' re-issued after security stamp rotation", user.Username);
        }

        private async Task SignInAsync(User user, bool rememberMe)
        {
            var mustChangePassword = UsesBootstrapPassword(user);

            if (mustChangePassword)
            {
                _logger.LogWarning(
                    "User '{Username}' signed in with the bootstrap password from the configuration; " +
                    "the password has to be changed before anything else",
                    user.Username);
            }

            var claimsPrincipal = BuildPrincipal(user, rememberMe, mustChangePassword);

            // Configure authentication properties
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = rememberMe,
                ExpiresUtc = rememberMe ? DateTimeOffset.UtcNow.AddDays(7) : DateTimeOffset.UtcNow.AddMinutes(_authOptions.SessionTimeoutMinutes),
                IssuedUtc = DateTimeOffset.UtcNow
            };

            // Sign in the user using ASP.NET Core authentication
            var httpContext = _httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("No HttpContext available while signing in.");
            await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, claimsPrincipal, authProperties);
        }

        /// <summary>
        /// Whether the account still signs in with the password configured as
        /// <c>Authentication:Password</c>. That password is published together with the
        /// application and is only ever assigned to the first admin account, so an account
        /// that still uses it has to change it. It is decided here for every sign-in, which
        /// covers the password login and both two-factor logins alike.
        /// </summary>
        private bool UsesBootstrapPassword(User user)
            => UsesBootstrapPassword(user, _authOptions.Password, _userService);

        internal static bool UsesBootstrapPassword(User user, string? bootstrapPassword, IUserService userService)
        {
            // The comparison against the stored hash costs a PBKDF2 run, so the cheap cases are
            // answered first. An account without a password (OIDC) never uses it.
            if (string.IsNullOrEmpty(user.PasswordHash) || string.IsNullOrEmpty(bootstrapPassword))
            {
                return false;
            }

            return userService.VerifyPassword(bootstrapPassword, user.PasswordHash);
        }

        /// <summary>
        /// The principal a sign-in issues. Kept apart from the sign-in itself so the claims
        /// can be checked without the authentication handler.
        /// </summary>
        internal static ClaimsPrincipal BuildPrincipal(User user, bool rememberMe, bool mustChangePassword)
        {
            // Create claims for the user
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(AuthClaimTypes.UserId, user.Id.ToString()),
                new Claim(AuthClaimTypes.SecurityStamp, user.SecurityStamp),
                new Claim(AuthClaimTypes.RememberMe, rememberMe.ToString())
            };

            // Add role claims
            if (user.IsAdmin)
            {
                claims.Add(new Claim(ClaimTypes.Role, "Admin"));
            }

            if (user.IsSelfManager)
            {
                claims.Add(new Claim(ClaimTypes.Role, "SelfManager"));
            }

            // The password-change requirement travels in the cookie. It used to be a session
            // flag, which was gone with the session cookie, after every restart and whenever
            // the bootstrap username was typed in another case than the configuration.
            if (mustChangePassword)
            {
                claims.Add(new Claim(AuthClaimTypes.MustChangePassword, bool.TrueString));
            }

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return new ClaimsPrincipal(claimsIdentity);
        }

        public void SignOut(HttpContext context)
        {
            var username = GetCurrentUserDisplayName(context);
            context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).Wait();

            if (!string.IsNullOrEmpty(username))
            {
                _logger.LogInformation("User '{Username}' signed out", username);
            }
        }

        public bool IsAuthenticated(HttpContext context)
        {
            // Check if user is in 2FA verification process
            var twoFactorUsername = context.Session.GetString("TwoFactorUsername");
            if (!string.IsNullOrEmpty(twoFactorUsername))
            {
                // User is in 2FA process, not fully authenticated yet
                return false;
            }

            // Check if the user is authenticated through the framework
            return context.User?.Identity?.IsAuthenticated ?? false;
        }

        public string GetCurrentUserDisplayName(HttpContext context)
        {
            // Get username from claims
            var username = context.User?.Identity?.Name;
            
            // If we don't have a username from claims, return an empty name; callers
            // treat null and empty the same way.
            return username ?? string.Empty;
        }

        public int? GetCurrentUserId(HttpContext context)
        {
            // Get UserId from claims
            var userIdClaim = context.User?.FindFirst(AuthClaimTypes.UserId)?.Value;
            
            if (string.IsNullOrEmpty(userIdClaim))
                return null;
                
            if (int.TryParse(userIdClaim, out var userId))
                return userId;
                
            return null;
        }

        public bool IsCurrentUserAdmin(HttpContext context)
        {
            var username = GetCurrentUserDisplayName(context);
            _logger.LogDebug("Checking if user '{Username}' is admin", username);

            if (string.IsNullOrEmpty(username))
            {
                _logger.LogDebug("Username is null or empty, returning false for admin check");
                return false;
            }

            // Check if user has admin role in claims
            var isAdmin = context.User?.IsInRole("Admin") ?? false;
            _logger.LogDebug("User '{Username}' claims admin status: {IsAdmin}", username, isAdmin);
            return isAdmin;
        }

        public bool IsCurrentUserSelfManager(HttpContext context)
        {
            var username = GetCurrentUserDisplayName(context);
            _logger.LogDebug("Checking if user '{Username}' is self-manager", username);

            if (string.IsNullOrEmpty(username))
            {
                _logger.LogDebug("Username is null or empty, returning false for self-manager check");
                return false;
            }

            // Check if user has self-manager role in claims
            var isSelfManager = context.User?.IsInRole("SelfManager") ?? false;
            _logger.LogDebug("User '{Username}' claims self-manager status: {IsSelfManager}", username, isSelfManager);
            return isSelfManager;
        }
    }
}
