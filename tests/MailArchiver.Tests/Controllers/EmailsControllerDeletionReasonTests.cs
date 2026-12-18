using MailArchiver.Controllers;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.ViewModels;
using MailArchiver.Services;
using MailArchiver.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace MailArchiver.Tests.Controllers;

/// <summary>
/// Covers the optional deletion reason: when DeletionPolicy:RequireReason is on, a manual
/// deletion without a reason is rejected and nothing is deleted or queued. With a reason the
/// trimmed value ends up on the access log entry (directly or via the deletion job). When the
/// switch is off the existing behavior without a reason stays unchanged.
/// </summary>
[Collection(TestDbFixture.CollectionName)]
public class EmailsControllerDeletionReasonTests
{
    private readonly TestDbFixture _fixture;

    public EmailsControllerDeletionReasonTests(TestDbFixture fixture) => _fixture = fixture;

    private static IStringLocalizer<SharedResource> BuildLocalizer()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        return services.BuildServiceProvider().GetRequiredService<IStringLocalizer<SharedResource>>();
    }

    private static Mock<IAuthenticationService> AdminAuth()
    {
        var auth = new Mock<IAuthenticationService>();
        auth.Setup(a => a.IsCurrentUserAdmin(It.IsAny<HttpContext>())).Returns(true);
        auth.Setup(a => a.GetCurrentUserDisplayName(It.IsAny<HttpContext>())).Returns("admin");
        return auth;
    }

    private static EmailsController CreateController(
        MailArchiverDbContext ctx,
        DeletionPolicyOptions policy,
        IAuthenticationService auth,
        IEmailDeletionService? deletionService = null,
        IAccessLogService? accessLogService = null)
    {
        var http = new DefaultHttpContext();
        var services = new ServiceCollection();
        http.RequestServices = services.BuildServiceProvider();

        var controller = new EmailsController(
            ctx,
            ServiceFactory.CreateEmailCoreService(ctx),
            providerFactory: null!,
            graphEmailService: null!,
            logger: NullLogger<EmailsController>.Instance,
            batchOptions: Options.Create(new BatchRestoreOptions()),
            selectionOptions: Options.Create(new SelectionOptions()),
            viewOptions: Options.Create(new ViewOptions()),
            deletionPolicy: Options.Create(policy),
            localizer: BuildLocalizer(),
            accessLogService: accessLogService,
            serviceScopeFactory: services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            authService: auth,
            emailDeletionService: deletionService);

        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.Url = new StubUrlHelper();
        controller.TempData = new TempDataDictionary(http, Mock.Of<ITempDataProvider>());
        return controller;
    }

    private sealed class StubUrlHelper : Microsoft.AspNetCore.Mvc.IUrlHelper
    {
        public Microsoft.AspNetCore.Mvc.ActionContext ActionContext => new();

        public string? Action(Microsoft.AspNetCore.Mvc.Routing.UrlActionContext actionContext) => "/stub";

        public string? Content(string? contentPath) => contentPath;

        public bool IsLocalUrl(string? url) => true;

        public string? Link(string? routeName, object? values) => "/stub";

        public string? RouteUrl(Microsoft.AspNetCore.Mvc.Routing.UrlRouteContext routeContext) => "/stub";
    }

    private static async Task<(MailAccount Account, ArchivedEmail Email)> SeedOneAsync(MailArchiverDbContext ctx, string subject = "to delete")
    {
        var account = new MailAccount
        {
            Name = "reason-" + Guid.NewGuid().ToString("N")[..8],
            EmailAddress = $"{Guid.NewGuid():N}@reason.local",
            Username = "reason@reason.local",
            Password = "x",
            Provider = ProviderType.IMPORT,
            IsEnabled = false,
            LastSync = DateTime.UtcNow
        };
        ctx.MailAccounts.Add(account);
        await ctx.SaveChangesAsync();

        var email = new ArchivedEmail
        {
            MailAccountId = account.Id,
            MessageId = $"<{Guid.NewGuid():N}@reason.local>",
            Subject = subject,
            Body = "body",
            HtmlBody = string.Empty,
            From = "sender@reason.local",
            To = "rcpt@reason.local",
            Cc = string.Empty,
            Bcc = string.Empty,
            FolderName = "INBOX",
            SentDate = DateTime.UtcNow.AddDays(-1),
            ReceivedDate = DateTime.UtcNow
        };
        ctx.ArchivedEmails.Add(email);
        await ctx.SaveChangesAsync();
        return (account, email);
    }

    [Fact]
    public async Task Delete_RequireReason_MissingReason_DeletesNothingAndLogsNothing()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (_, email) = await SeedOneAsync(ctx);
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                accessLogService: new AccessLogService(ctx));

            var result = await controller.Delete(email.Id, returnUrl: "/Emails", deletionReason: null);

            Assert.IsType<RedirectResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
            Assert.True(await ctx.ArchivedEmails.AnyAsync(e => e.Id == email.Id));
            Assert.False(await ctx.AccessLogs.AnyAsync(l => l.EmailId == email.Id));
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task Delete_RequireReason_WhitespaceOnly_DeletesNothing()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (_, email) = await SeedOneAsync(ctx);
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                accessLogService: new AccessLogService(ctx));

            var result = await controller.Delete(email.Id, returnUrl: "/Emails", deletionReason: "   ");

            Assert.IsType<RedirectResult>(result);
            Assert.True(await ctx.ArchivedEmails.AnyAsync(e => e.Id == email.Id));
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task Delete_RequireReason_TooLong_DeletesNothing()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (_, email) = await SeedOneAsync(ctx);
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                accessLogService: new AccessLogService(ctx));

            var result = await controller.Delete(email.Id, returnUrl: "/Emails", deletionReason: new string('x', 501));

            Assert.IsType<RedirectResult>(result);
            Assert.True(await ctx.ArchivedEmails.AnyAsync(e => e.Id == email.Id));
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task Delete_RequireReason_WithReason_DeletesAndLogsTrimmedReason()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (_, email) = await SeedOneAsync(ctx);
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                accessLogService: new AccessLogService(ctx));

            var result = await controller.Delete(email.Id, returnUrl: "/Emails", deletionReason: "  DSGVO-Löschantrag  ");

            Assert.IsType<RedirectResult>(result);
            Assert.False(await ctx.ArchivedEmails.AnyAsync(e => e.Id == email.Id));
            var log = await ctx.AccessLogs.AsNoTracking().SingleAsync(l => l.EmailId == email.Id);
            Assert.Equal(AccessLogType.Deletion, log.Type);
            Assert.Equal("DSGVO-Löschantrag", log.DeletionReason);
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task Delete_WithoutRequireReason_KeepsExistingBehavior()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (_, email) = await SeedOneAsync(ctx);
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = false }, AdminAuth().Object,
                accessLogService: new AccessLogService(ctx));

            var result = await controller.Delete(email.Id, returnUrl: "/Emails");

            Assert.IsType<RedirectResult>(result);
            Assert.False(await ctx.ArchivedEmails.AnyAsync(e => e.Id == email.Id));
            var log = await ctx.AccessLogs.AsNoTracking().SingleAsync(l => l.EmailId == email.Id);
            Assert.Null(log.DeletionReason);
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task DeleteSelected_RequireReason_MissingReason_DoesNotDeleteOrQueue()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (_, email) = await SeedOneAsync(ctx);
            var deletion = new Mock<IEmailDeletionService>();
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                deletion.Object, new AccessLogService(ctx));

            var result = await controller.DeleteSelected(new List<int> { email.Id }, returnUrl: "/Emails");

            Assert.IsType<RedirectResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
            Assert.True(await ctx.ArchivedEmails.AnyAsync(e => e.Id == email.Id));
            deletion.Verify(s => s.QueueJob(It.IsAny<EmailDeletionJob>()), Times.Never);
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task DeleteSelected_Synchronous_WithReason_LogsReason()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (_, email) = await SeedOneAsync(ctx);
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                deletionService: null, accessLogService: new AccessLogService(ctx));

            var result = await controller.DeleteSelected(
                new List<int> { email.Id }, returnUrl: "/Emails", deletionReason: "Duplikat");

            Assert.IsType<RedirectResult>(result);
            Assert.False(await ctx.ArchivedEmails.AnyAsync(e => e.Id == email.Id));
            var log = await ctx.AccessLogs.AsNoTracking().SingleAsync(l => l.EmailId == email.Id);
            Assert.Equal("Duplikat", log.DeletionReason);
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task DeleteSelected_AsyncThreshold_PassesReasonToJob()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            EmailDeletionJob? queued = null;
            var deletion = new Mock<IEmailDeletionService>();
            deletion.Setup(s => s.QueueJob(It.IsAny<EmailDeletionJob>()))
                .Callback<EmailDeletionJob>(job => queued = job)
                .Returns("job-1");
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                deletion.Object, new AccessLogService(ctx));

            var ids = Enumerable.Range(1, 100).ToList();
            var result = await controller.DeleteSelected(ids, returnUrl: "/Emails", deletionReason: "Aufbewahrung");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("EmailDeletionStatus", redirect.ActionName);
            Assert.NotNull(queued);
            Assert.Equal("Aufbewahrung", queued!.DeletionReason);
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task DeleteByFilter_RequireReason_MissingReason_DoesNotQueue()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (account, _) = await SeedOneAsync(ctx, "invoice");
            var deletion = new Mock<IEmailDeletionService>();
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                deletion.Object, new AccessLogService(ctx));

            var result = await controller.DeleteByFilter(
                new SearchViewModel { SearchTerm = "invoice", SelectedAccountId = account.Id },
                confirmCount: 1, returnUrl: "/Emails", deletionReason: null);

            Assert.IsType<RedirectResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
            deletion.Verify(s => s.QueueJob(It.IsAny<EmailDeletionJob>()), Times.Never);
        }
        finally { await scope.RollbackAsync(); }
    }

    [Fact]
    public async Task DeleteByFilter_WithReason_SetsJobReasonAndSummaryLog()
    {
        await using var scope = await _fixture.CreateTransactionalContextAsync();
        var ctx = scope.Context;
        try
        {
            var (account, _) = await SeedOneAsync(ctx, "invoice");
            EmailDeletionJob? queued = null;
            var deletion = new Mock<IEmailDeletionService>();
            deletion.Setup(s => s.QueueJob(It.IsAny<EmailDeletionJob>()))
                .Callback<EmailDeletionJob>(job => queued = job)
                .Returns("job-1");
            var controller = CreateController(
                ctx, new DeletionPolicyOptions { RequireReason = true }, AdminAuth().Object,
                deletion.Object, new AccessLogService(ctx));

            var result = await controller.DeleteByFilter(
                new SearchViewModel { SearchTerm = "invoice", SelectedAccountId = account.Id },
                confirmCount: 1, returnUrl: "/Emails", deletionReason: "Altbestand");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("EmailDeletionStatus", redirect.ActionName);
            Assert.NotNull(queued);
            Assert.Equal("Altbestand", queued!.DeletionReason);

            var summary = await ctx.AccessLogs.AsNoTracking()
                .SingleAsync(l => l.Username == "admin" && l.Type == AccessLogType.Deletion);
            Assert.Equal("Altbestand", summary.DeletionReason);
        }
        finally { await scope.RollbackAsync(); }
    }
}
