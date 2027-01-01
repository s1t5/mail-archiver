using MailArchiver.Attributes;
using MailArchiver.Models;
using MailArchiver.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Moq;
using Xunit;

namespace MailArchiver.Tests.Controllers;

/// <summary>
/// UserAccessRequiredAttribute must check every accountId the request carries,
/// not just the first source. The action binds a simple parameter with form
/// preferred over query, so a check that only looked at the query would pass
/// on ?accountId=OWN while serving the accountId=OTHER from a form body.
/// </summary>
public class UserAccessRequiredAttributeTests
{
    private const int OwnAccountId = 11;
    private const int ForeignAccountId = 22;

    private sealed class TestServices : IServiceProvider
    {
        private readonly IAuthenticationService _auth;
        private readonly IUserService _users;

        public TestServices(IAuthenticationService auth, IUserService users)
        {
            _auth = auth;
            _users = users;
        }

        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(IAuthenticationService)) return _auth;
            if (serviceType == typeof(IUserService)) return _users;
            return null;
        }
    }

    private static ActionExecutingContext CreateContext(
        string? queryString = null,
        string? formAccountId = null,
        int? routeAccountId = null)
    {
        var auth = new Mock<IAuthenticationService>();
        auth.Setup(a => a.IsAuthenticated(It.IsAny<HttpContext>())).Returns(true);
        auth.Setup(a => a.IsCurrentUserAdmin(It.IsAny<HttpContext>())).Returns(false);
        auth.Setup(a => a.GetCurrentUserId(It.IsAny<HttpContext>())).Returns(7);

        var users = new Mock<IUserService>();
        users.Setup(u => u.GetUserByIdAsync(7)).ReturnsAsync(new User { Id = 7, Username = "bob" });
        users.Setup(u => u.IsUserAuthorizedForAccountAsync(7, It.IsAny<int>()))
            .ReturnsAsync((int _, int accountId) => accountId == OwnAccountId);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = new TestServices(auth.Object, users.Object)
        };
        if (!string.IsNullOrEmpty(queryString))
        {
            httpContext.Request.QueryString = new QueryString(queryString);
        }
        if (formAccountId != null)
        {
            httpContext.Request.ContentType = "application/x-www-form-urlencoded";
            httpContext.Request.Form = new FormCollection(new Dictionary<string, StringValues>
            {
                ["accountId"] = new StringValues(formAccountId)
            });
        }

        var routeData = new RouteData();
        if (routeAccountId.HasValue)
        {
            routeData.Values["accountId"] = routeAccountId.Value;
        }

        var actionContext = new ActionContext(httpContext, routeData, new ActionDescriptor());
        return new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller: new object());
    }

    private static void AssertAllowed(ActionExecutingContext context)
    {
        new UserAccessRequiredAttribute().OnActionExecuting(context);
        Assert.Null(context.Result);
    }

    private static void AssertDenied(ActionExecutingContext context)
    {
        new UserAccessRequiredAttribute().OnActionExecuting(context);
        var redirect = Assert.IsType<RedirectToActionResult>(context.Result);
        Assert.Equal("AccessDenied", redirect.ActionName);
    }

    [Fact]
    public void QueryOwnAccount_Allows()
    {
        AssertAllowed(CreateContext(queryString: "?accountId=11"));
    }

    [Fact]
    public void QueryForeignAccount_Denies()
    {
        AssertDenied(CreateContext(queryString: "?accountId=22"));
    }

    [Fact]
    public void QueryOwnWithFormBodyForeign_Denies()
    {
        AssertDenied(CreateContext(queryString: "?accountId=11", formAccountId: "22"));
    }

    [Fact]
    public void RouteOwnWithQueryForeign_Denies()
    {
        AssertDenied(CreateContext(queryString: "?accountId=22", routeAccountId: OwnAccountId));
    }

    [Fact]
    public void SameAccountRepeatedInQuery_Allows()
    {
        AssertAllowed(CreateContext(queryString: "?accountId=11&accountId=11"));
    }

    [Fact]
    public void NoAccountId_AllowsGeneralAccess()
    {
        AssertAllowed(CreateContext());
    }
}
