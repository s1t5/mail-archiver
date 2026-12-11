using MailArchiver.Auth.Helpers;
using MailArchiver.Auth.Services;
using MailArchiver.Attributes;
using MailArchiver.Models;
using MailArchiver.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using System.Security.Claims;

namespace MailArchiver.Tests.Auth;

/// <summary>
/// An account that still signs in with the bootstrap password from <c>Authentication:Password</c>
/// has to change it, on every sign-in and not only on a brand new installation. The requirement
/// is a claim of the auth cookie, decided where the cookie is issued.
///
/// It used to be a session flag, which was gone with the session cookie, after every restart
/// and whenever the bootstrap username was typed in another case than the configuration
/// (the sign-in itself does not distinguish case). The two-factor sign-in never set it at all.
/// </summary>
public class BootstrapPasswordTests
{
    private const string BootstrapPassword = "secure123!";

    private static Mock<IUserService> UserService(string storedPasswordHash, string passwordMatchingStoredHash)
    {
        // The stored hash "belongs to" exactly one plaintext password. The test controls
        // which one, so the comparison is a plain equality rather than a real hash check.
        var userService = new Mock<IUserService>();
        userService
            .Setup(u => u.VerifyPassword(It.IsAny<string>(), It.IsAny<string>()))
            .Returns((string plain, string hash) =>
                hash == storedPasswordHash && plain == passwordMatchingStoredHash);
        return userService;
    }

    private static User Account(string username = "admin", string? passwordHash = "hash-of-bootstrap") => new()
    {
        Id = 1,
        Username = username,
        Email = $"{username}@local",
        PasswordHash = passwordHash,
        SecurityStamp = "stamp",
        IsAdmin = true,
        IsActive = true
    };

    private static ClaimsPrincipal Principal(bool mustChangePassword)
        => CookieAuthenticationService.BuildPrincipal(Account(), rememberMe: false, mustChangePassword);

    [Fact]
    public void BootstrapPassword_RequiresChange_EvenWithAnExistingInstallation()
    {
        var userService = UserService(storedPasswordHash: "hash-of-bootstrap", BootstrapPassword);

        var required = CookieAuthenticationService.UsesBootstrapPassword(Account(), BootstrapPassword, userService.Object);

        Assert.True(required);
    }

    [Fact]
    public void ChangedPassword_DoesNotRequireChange()
    {
        var userService = UserService(storedPasswordHash: "hash-of-changed", "the-password-the-user-chose");

        var required = CookieAuthenticationService.UsesBootstrapPassword(
            Account(passwordHash: "hash-of-changed"), BootstrapPassword, userService.Object);

        Assert.False(required);
    }

    [Fact]
    public void RotatedConfigValue_DoesNotRequireChange()
    {
        // The operator changed Authentication:Password, but the stored admin hash still holds
        // the shipped default. The comparison is against the configured value only.
        var userService = UserService(storedPasswordHash: "hash-of-shipped-default", "shipped-default");

        var required = CookieAuthenticationService.UsesBootstrapPassword(
            Account(passwordHash: "hash-of-shipped-default"), "some-new-config-value", userService.Object);

        Assert.False(required);
    }

    [Fact]
    public void UsernameInAnotherCase_StillRequiresChange()
    {
        // Regression: the sign-in is case-insensitive, the old comparison of the username was not.
        var userService = UserService(storedPasswordHash: "hash-of-bootstrap", BootstrapPassword);

        var required = CookieAuthenticationService.UsesBootstrapPassword(Account(username: "Admin"), BootstrapPassword, userService.Object);

        Assert.True(required);
    }

    [Fact]
    public void AccountWithoutPassword_DoesNotRequireChange_AndIsNotCompared()
    {
        var userService = UserService(storedPasswordHash: "unused", "unused");

        var required = CookieAuthenticationService.UsesBootstrapPassword(Account(passwordHash: null), BootstrapPassword, userService.Object);

        Assert.False(required);
        userService.Verify(u => u.VerifyPassword(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Principal_CarriesTheRequirement_OnlyWhenRequired()
    {
        Assert.True(Principal(mustChangePassword: true).HasClaim(AuthClaimTypes.MustChangePassword, bool.TrueString));
        Assert.False(Principal(mustChangePassword: false).HasClaim(AuthClaimTypes.MustChangePassword, bool.TrueString));
    }

    [Fact]
    public void Filter_BlocksAnyOtherAction()
    {
        // No session is involved: the requirement has to hold for the cookie alone.
        var context = Context(Principal(mustChangePassword: true), controller: "Emails", action: "Index");

        new PasswordChangeRequiredAttribute().OnActionExecuting(context);

        var redirect = Assert.IsType<RedirectToActionResult>(context.Result);
        Assert.Equal("ChangePassword", redirect.ActionName);
        Assert.Equal("Users", redirect.ControllerName);
    }

    [Fact]
    public void Filter_LetsThePasswordChangeThrough()
    {
        var context = Context(Principal(mustChangePassword: true), controller: "Users", action: "ChangePassword");

        new PasswordChangeRequiredAttribute().OnActionExecuting(context);

        Assert.Null(context.Result);
    }

    [Fact]
    public void Filter_DoesNothingWithoutTheRequirement()
    {
        var context = Context(Principal(mustChangePassword: false), controller: "Emails", action: "Index");

        new PasswordChangeRequiredAttribute().OnActionExecuting(context);

        Assert.Null(context.Result);
    }

    private static ActionExecutingContext Context(ClaimsPrincipal principal, string controller, string action)
    {
        var httpContext = new DefaultHttpContext { User = principal };
        var routeData = new RouteData();
        routeData.Values["controller"] = controller;
        routeData.Values["action"] = action;
        var actionContext = new ActionContext(httpContext, routeData, new ActionDescriptor());

        return new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller: new object());
    }
}
