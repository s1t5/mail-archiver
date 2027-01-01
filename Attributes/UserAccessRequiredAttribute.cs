using MailArchiver.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MailArchiver.Attributes
{
    public class UserAccessRequiredAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var authService = context.HttpContext.RequestServices.GetService<MailArchiver.Services.IAuthenticationService>();
            
            // First check if user is authenticated
            if (authService == null || !authService.IsAuthenticated(context.HttpContext))
            {
                // Redirect to login page
                var returnUrl = context.HttpContext.Request.Path + context.HttpContext.Request.QueryString;
                context.Result = new RedirectToActionResult("Login", "Auth", new { returnUrl });
                return;
            }
            
            // For admin users, allow access
            var isAdmin = authService.IsCurrentUserAdmin(context.HttpContext);
            var userId = authService.GetCurrentUserId(context.HttpContext);

            if (isAdmin)
            {
                var logger = context.HttpContext.RequestServices.GetService<ILogger<UserAccessRequiredAttribute>>();
                if (logger != null)
                {
                    logger.LogDebug("User {UserId} is admin, granting access", userId);
                }
                base.OnActionExecuting(context);
                return;
            }
            
            // For regular users, check if they're trying to access a specific account
            // and if they have access to that account
            var userService = context.HttpContext.RequestServices.GetService<IUserService>();
            if (userService == null)
            {
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }
            
            // Collect every account ID the request carries. Checking only the first
            // source (route, then query, then form) would let a request pass the check
            // on one value while the action binds another: for a simple parameter the
            // model binder prefers form over query, so ?accountId=OWN in the query with
            // accountId=OTHER in a form body checked OWN and served OTHER.
            var accountIds = GetAccountIdCandidates(context);

            // If no specific account is being accessed, allow general access
            // (but we'll filter the results in the controller)
            if (accountIds.Count == 0)
            {
                base.OnActionExecuting(context);
                return;
            }

            if (accountIds.Count > 1)
            {
                var logger = context.HttpContext.RequestServices.GetService<ILogger<UserAccessRequiredAttribute>>();
                logger?.LogWarning("Request carries conflicting account IDs ({AccountIds}), rejecting", string.Join(", ", accountIds));
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }

            var accountId = accountIds[0];
            
            // Check if the user has access to this specific account
            if (!userId.HasValue)
            {
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }
            
            var user = userService.GetUserByIdAsync(userId.Value).Result;
            
            if (user == null)
            {
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }
            
            var hasAccess = userService.IsUserAuthorizedForAccountAsync(user.Id, accountId).Result;
            
            if (!hasAccess)
            {
                var logger = context.HttpContext.RequestServices.GetService<ILogger<UserAccessRequiredAttribute>>();
                if (logger != null)
                {
                    logger.LogWarning("User ID {UserId} attempted to access account {AccountId} but was denied access", 
                        user.Id, accountId);
                }
                
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }
            else
            {
                var logger = context.HttpContext.RequestServices.GetService<ILogger<UserAccessRequiredAttribute>>();
                if (logger != null)
                {
                    logger.LogDebug("User ID {UserId} granted access to account {AccountId}", 
                        user.Id, accountId);
                }
            }
            
            base.OnActionExecuting(context);
        }
        
        private static List<int> GetAccountIdCandidates(ActionExecutingContext context)
        {
            // Gather every value the request carries under "accountId" (route, query or
            // form) so the access check and the action argument can never disagree
            // silently. Distinct keeps a repeated same value from looking like a conflict.
            var candidates = new List<int>();
            void Add(string? value)
            {
                if (value != null && int.TryParse(value, out var parsed))
                {
                    candidates.Add(parsed);
                }
            }

            if (context.RouteData.Values.TryGetValue("accountId", out var routeValue))
            {
                Add(routeValue?.ToString());
            }

            if (context.HttpContext.Request.Query.TryGetValue("accountId", out var queryValues))
            {
                foreach (var value in queryValues)
                {
                    Add(value);
                }
            }

            if (context.HttpContext.Request.HasFormContentType
                && context.HttpContext.Request.Form.TryGetValue("accountId", out var formValues))
            {
                foreach (var value in formValues)
                {
                    Add(value);
                }
            }

            return candidates.Distinct().ToList();
        }
    }
}
