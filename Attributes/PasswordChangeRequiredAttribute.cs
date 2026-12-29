using MailArchiver.Auth.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MailArchiver.Attributes
{
    /// <summary>
    /// Action filter that redirects users to the password change page while their account
    /// still uses the bootstrap password from the configuration. The requirement is a claim
    /// of the auth cookie (see CookieAuthenticationService), so it holds for as long as the
    /// cookie does and cannot be dropped by clearing the session.
    /// </summary>
    public class PasswordChangeRequiredAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var httpContext = context.HttpContext;

            // Set at sign-in while the account still signs in with the bootstrap password
            var mustChangePassword = httpContext.User.HasClaim(AuthClaimTypes.MustChangePassword, bool.TrueString);

            if (mustChangePassword)
            {
                // Allow access to ChangePassword, Logout, and Login actions
                var controller = context.RouteData.Values["controller"]?.ToString();
                var action = context.RouteData.Values["action"]?.ToString();

                if (controller == "Users" && action == "ChangePassword")
                {
                    // Allow access to change password page
                    return;
                }

                if (controller == "Auth" && (action == "Logout" || action == "Login"))
                {
                    // Allow logout
                    return;
                }

                // Redirect to change password page
                context.Result = new RedirectToActionResult("ChangePassword", "Users", null);
            }

            base.OnActionExecuting(context);
        }
    }
}
