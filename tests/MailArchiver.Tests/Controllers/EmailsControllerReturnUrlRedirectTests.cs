using MailArchiver.Controllers;
using MailArchiver.Models;
using MailArchiver.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace MailArchiver.Tests.Controllers;

/// <summary>
/// Regression cover for the open redirect over returnUrl (hsf_fcf18355678713926267b9a4):
/// every EmailsController action routes returnUrl through SafeRedirect, which only
/// redirects to returnUrl when it is a local URL and otherwise falls back to the
/// action's local fallback URL.
/// </summary>
public class EmailsControllerReturnUrlRedirectTests
{
    private static EmailsController CreateController()
    {
        var http = new DefaultHttpContext();

        var controller = new EmailsController(
            context: null!,
            emailCoreService: null!,
            providerFactory: null!,
            graphEmailService: null!,
            logger: NullLogger<EmailsController>.Instance,
            batchOptions: Options.Create(new BatchRestoreOptions()),
            selectionOptions: Options.Create(new SelectionOptions()),
            viewOptions: Options.Create(new ViewOptions()),
            deletionPolicy: Options.Create(new DeletionPolicyOptions()),
            localizer: new StubLocalizer());

        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.Url = new StubUrlHelper();
        controller.TempData = new TempDataDictionary(http, new StubTempDataProvider());
        return controller;
    }

    /// <summary>Mirrors UrlHelper.IsLocalUrl locality semantics for the stub.</summary>
    private sealed class StubUrlHelper : IUrlHelper
    {
        public ActionContext ActionContext => new();

        public string? Action(UrlActionContext actionContext) => "/Emails";

        public string? Content(string? contentPath) => contentPath;

        public bool IsLocalUrl(string? url) =>
            !string.IsNullOrEmpty(url) && url[0] == '/' && url.Length > 1 && url[1] != '/' && url[1] != '\\';

        public string? Link(string? routeName, object? values) => "/stub";

        public string? RouteUrl(UrlRouteContext routeContext) => "/stub";
    }

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed class StubLocalizer : Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>
    {
        public Microsoft.Extensions.Localization.LocalizedString this[string name] => new(name, name);
        public Microsoft.Extensions.Localization.LocalizedString this[string name, params object[] arguments] => new(name, name);
        public IEnumerable<Microsoft.Extensions.Localization.LocalizedString> GetAllStrings(bool includeParentCultures) =>
            Enumerable.Empty<Microsoft.Extensions.Localization.LocalizedString>();
    }

    [Fact]
    public async Task BatchRestoreStart_ExternalReturnUrl_RedirectsToFallbackNotEvil()
    {
        var controller = CreateController();

        var result = await controller.BatchRestoreStart(null!, returnUrl: "https://evil.example");

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Emails", redirect.Url);
        Assert.DoesNotContain("evil.example", redirect.Url);
    }

    [Fact]
    public async Task BatchRestoreStart_ProtocolRelativeReturnUrl_RedirectsToFallback()
    {
        var controller = CreateController();

        var result = await controller.BatchRestoreStart(null!, returnUrl: "//evil.example");

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Emails", redirect.Url);
    }

    [Fact]
    public async Task BatchRestoreStart_LocalReturnUrl_KeepsLocalRedirect()
    {
        var controller = CreateController();

        var result = await controller.BatchRestoreStart(null!, returnUrl: "/Emails?folder=INBOX");

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Emails?folder=INBOX", redirect.Url);
    }
}