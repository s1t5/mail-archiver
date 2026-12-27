using MailArchiver.Data;
using MailArchiver.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace MailArchiver.Attributes
{
    public class EmailAccessRequiredAttribute : ActionFilterAttribute
    {
        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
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
            if (authService.IsCurrentUserAdmin(context.HttpContext))
            {
                await next();
                return;
            }
            
            // For regular users, check if they have access to the email's account
            var userService = context.HttpContext.RequestServices.GetService<IUserService>();
            var dbContext = context.HttpContext.RequestServices.GetService<MailArchiverDbContext>();
            
            if (userService == null || dbContext == null)
            {
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }
            
            // Collect every email ID the request carries (route, query or form, key "id" or "emailId").
            // The attachment actions read their own emailId argument, so a request that carries two
            // different values would be checked on one email while the attachment is read from another.
            var logger = context.HttpContext.RequestServices.GetService<ILogger<EmailAccessRequiredAttribute>>();
            var candidates = GetEmailIdCandidates(context);
            if (candidates.Count > 1)
            {
                logger?.LogWarning("Request carries conflicting email IDs ({Candidates}), rejecting", string.Join(", ", candidates));
                context.Result = new NotFoundResult();
                return;
            }

            int? emailId = candidates.Count == 0 ? null : candidates[0];

            // Log the email ID we're checking
            if (logger != null)
            {
                logger.LogInformation("Checking access for email ID: {EmailId}", emailId);
            }
            
            // If no email ID is being accessed, allow general access
            // (the controller will handle filtering)
            if (!emailId.HasValue)
            {
                if (logger != null)
                {
                    logger.LogInformation("No email ID provided, allowing general access");
                }
                await next();
                return;
            }
            // Get the email and its associated account
            var email = await dbContext.ArchivedEmails
                .Where(e => e.Id == emailId.Value)
                .Select(e => new { e.Id, e.MailAccountId })
                .FirstOrDefaultAsync();
                
            if (email == null)
            {
                if (logger != null)
                {
                    logger.LogWarning("Email with ID {EmailId} not found", emailId.Value);
                }
                context.Result = new NotFoundResult();
                return;
            }
            
            if (logger != null)
            {
                logger.LogInformation("Email {EmailId} belongs to account {AccountId}", email.Id, email.MailAccountId);
            }
            // Check if the user has access to this email's account
            var userId = authService.GetCurrentUserId(context.HttpContext);
            if (!userId.HasValue)
            {
                logger?.LogWarning("Unable to determine user ID for email access check");
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }
            
            var user = await userService.GetUserByIdAsync(userId.Value);

            if (user == null)
            {
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", null);
                return;
            }
            
            var hasAccess = await userService.IsUserAuthorizedForAccountAsync(user.Id, email.MailAccountId);
            
            if (!hasAccess)
            {
                // Log for debugging purposes
                var accessLogger = context.HttpContext.RequestServices.GetService<ILogger<EmailAccessRequiredAttribute>>();
                if (accessLogger != null)
                {
                    accessLogger.LogWarning("User ID {UserId} attempted to access email {EmailId} from account {AccountId} but was denied access", 
                        user.Id, email.Id, email.MailAccountId);
                }
                
                // Return NotFound instead of AccessDenied to avoid revealing existence
                context.Result = new NotFoundResult();
                return;
            }
            
            await next();
        }
        
        private static List<int> GetEmailIdCandidates(ActionExecutingContext context)
        {
            // Gather every value the request carries under "id" or "emailId" so the access check
            // and the action argument can never disagree silently.
            var candidates = new List<int>();
            void Add(object? value)
            {
                if (value != null && int.TryParse(value.ToString(), out var parsed))
                {
                    candidates.Add(parsed);
                }
            }

            foreach (var key in new[] { "id", "emailId" })
            {
                if (context.RouteData.Values.TryGetValue(key, out var routeValue))
                {
                    Add(routeValue);
                }

                if (context.HttpContext.Request.Query.TryGetValue(key, out var queryValues))
                {
                    foreach (var queryValue in queryValues)
                    {
                        Add(queryValue);
                    }
                }
            }

            if (context.HttpContext.Request.HasFormContentType)
            {
                foreach (var key in new[] { "id", "emailId" })
                {
                    if (context.HttpContext.Request.Form.TryGetValue(key, out var formValues))
                    {
                        foreach (var formValue in formValues)
                        {
                            Add(formValue);
                        }
                    }
                }
            }

            return candidates.Distinct().ToList();
        }
    }
}
