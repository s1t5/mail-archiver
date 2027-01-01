using MailArchiver.Controllers;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.ViewModels;
using MailArchiver.ViewModels;
using MailArchiver.Services;
using MailArchiver.Services.Factories;
using MailArchiver.Services.Mailcow;
using MailArchiver.Services.Providers;
using MailArchiver.Services.Security;
using MailArchiver.Services.Shared;
using MailArchiver.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace MailArchiver.Tests.Controllers;

/// <summary>
/// Regression tests for the M365 mailbox-retarget authorization gap: a stored app secret is
/// tenant-wide, so a self-manager must not be able to point it at another mailbox (Edit) or
/// create a new account carrying it (Create). Only an administrator may do either.
/// SQLite in-memory, real controller, mocked identity.
/// </summary>
public class MailAccountsControllerRetargetAuthorizationTests
{
    private sealed class SqliteDb : IDisposable
    {
        private readonly SqliteConnection _connection;
        public MailArchiverDbContext Context { get; }

        public SqliteDb()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            var options = new DbContextOptionsBuilder<MailArchiverDbContext>()
                .UseSqlite(_connection)
                .ConfigureWarnings(w => w.Ignore(
                    Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning))
                .Options;
            Context = new MailArchiverDbContext(options);
            Context.Database.EnsureCreated();
        }

        public void Dispose()
        {
            Context.Dispose();
            _connection.Dispose();
        }
    }

    private sealed class PassThroughLocalizer : IStringLocalizer<SharedResource>
    {
        public LocalizedString this[string name] => new(name, name);
        public LocalizedString this[string name, params object[] arguments] => new(name, name);
        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => Array.Empty<LocalizedString>();
    }

    private sealed class AuthShim : IServiceProvider, IServiceScopeFactory
    {
        public IAuthenticationService Auth { get; }
        private readonly ITempDataDictionaryFactory _tempData =
            new TempDataDictionaryFactory(new Mock<ITempDataProvider>().Object);

        public AuthShim(IAuthenticationService auth) => Auth = auth;

        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(IAuthenticationService)) return Auth;
            if (serviceType == typeof(ITempDataDictionaryFactory)) return _tempData;
            return null;
        }

        public IServiceScope CreateScope() => new NoopScope(this);

        private sealed class NoopScope : IServiceScope
        {
            public IServiceProvider ServiceProvider { get; }
            public NoopScope(IServiceProvider p) => ServiceProvider = p;
            public void Dispose() { }
        }
    }

    private static IAuthenticationService Auth(string username, bool admin, bool selfManager)
    {
        var auth = new Mock<IAuthenticationService>();
        auth.Setup(a => a.IsCurrentUserAdmin(It.IsAny<HttpContext>())).Returns(admin);
        auth.Setup(a => a.IsCurrentUserSelfManager(It.IsAny<HttpContext>())).Returns(selfManager);
        auth.Setup(a => a.GetCurrentUserDisplayName(It.IsAny<HttpContext>())).Returns(username);
        return auth.Object;
    }

    private static MailAccountsController CreateController(MailArchiverDbContext context, IAuthenticationService auth)
    {
        var msaOptions = new MsaOAuthOptions { Authority = "https://login.microsoftonline.com/common/oauth2/v2.0" };
        var dateTimeHelper = new DateTimeHelper(Options.Create(new TimeZoneOptions()));
        var services = new AuthShim(auth);
        var httpContext = new DefaultHttpContext { RequestServices = services };

        var controller = new MailAccountsController(
            context,
            new MailArchiver.Services.Core.EmailCoreService(
                context, NullLogger<MailArchiver.Services.Core.EmailCoreService>.Instance,
                dateTimeHelper, Options.Create(new BatchOperationOptions())),
            new ProviderEmailServiceFactory(services, context, NullLogger<ProviderEmailServiceFactory>.Instance),
            Mock.Of<IGraphEmailService>(),
            NullLogger<MailAccountsController>.Instance,
            Options.Create(new BatchRestoreOptions()),
            Options.Create(new TenantManagementOptions()),
            Mock.Of<ISyncJobService>(),
            Mock.Of<IMBoxImportService>(),
            Mock.Of<IEmlImportService>(),
            Options.Create(new UploadOptions()),
            new PassThroughLocalizer(),
            services,
            Mock.Of<IExportService>(),
            Mock.Of<IAccessLogService>(),
            Mock.Of<IMailAccountDeletionService>(),
            Mock.Of<IMsaOAuthService>(),
            Options.Create(msaOptions),
            Mock.Of<IAccountStorageService>(),
            Options.Create(new CsvImportOptions()),
            Options.Create(new OffloadOptions()),
            Options.Create(new MailSyncOptions()),
            Mock.Of<IBatchRestoreService>(),
            new MailcowProvisioningService(
                context,
                new MailcowApiClient(new HttpClient(), NullLogger<MailcowApiClient>.Instance),
                NullCredentialProtector.Instance,
                NullLogger<MailcowProvisioningService>.Instance),
            dateTimeHelper);

        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.Url = new Mock<IUrlHelper>().Object;
        return controller;
    }

    private static MailAccount SeedM365(MailArchiverDbContext ctx, string email, string? secret)
    {
        var account = new MailAccount
        {
            Name = "m365",
            EmailAddress = email,
            Provider = ProviderType.M365,
            ClientId = "cid",
            ClientSecret = secret,
            TenantId = "tid",
            UseSSL = true,
            LastSync = DateTime.UtcNow,
        };
        ctx.MailAccounts.Add(account);
        ctx.SaveChanges();
        return account;
    }

    private static void Assign(MailArchiverDbContext ctx, MailAccount account, string username)
    {
        var user = ctx.Users.FirstOrDefault(u => u.Username == username)
                   ?? new User { Username = username };
        if (user.Id == 0) { ctx.Users.Add(user); ctx.SaveChanges(); }
        ctx.UserMailAccounts.Add(new UserMailAccount { UserId = user.Id, MailAccountId = account.Id });
        ctx.SaveChanges();
    }

    private static MailAccountViewModel EditModel(MailAccount account, string email, string? clientSecret = null) => new()
    {
        Id = account.Id,
        Name = account.Name,
        EmailAddress = email,
        Provider = ProviderType.M365,
        ClientId = account.ClientId,
        TenantId = account.TenantId,
        ClientSecret = clientSecret,
        IsEnabled = true,
        UseSSL = true,
        ExcludedFolders = string.Empty,
    };

    [Fact]
    public async Task Edit_SelfManagerRetarget_WithStoredSecret_Refused()
    {
        using var db = new SqliteDb();
        var account = SeedM365(db.Context, "alice@corp.example", "stored-secret");
        Assign(db.Context, account, "bob");
        var controller = CreateController(db.Context, Auth("bob", admin: false, selfManager: true));

        var result = await controller.Edit(account.Id, EditModel(account, "victim@corp.example"));

        Assert.IsType<ViewResult>(result);
        var stored = await db.Context.MailAccounts.AsNoTracking().SingleAsync(a => a.Id == account.Id);
        Assert.Equal("alice@corp.example", stored.EmailAddress);
    }

    [Fact]
    public async Task Edit_AdminRetarget_WithStoredSecret_Allowed()
    {
        using var db = new SqliteDb();
        var account = SeedM365(db.Context, "alice@corp.example", "stored-secret");
        var controller = CreateController(db.Context, Auth("root", admin: true, selfManager: false));

        await controller.Edit(account.Id, EditModel(account, "victim@corp.example"));

        var stored = await db.Context.MailAccounts.AsNoTracking().SingleAsync(a => a.Id == account.Id);
        Assert.Equal("victim@corp.example", stored.EmailAddress);
    }

    [Fact]
    public async Task Edit_SelfManagerSameMailbox_NotBlocked()
    {
        using var db = new SqliteDb();
        var account = SeedM365(db.Context, "bob@corp.example", "stored-secret");
        Assign(db.Context, account, "bob");
        var controller = CreateController(db.Context, Auth("bob", admin: false, selfManager: true));

        await controller.Edit(account.Id, EditModel(account, "bob@corp.example"));

        var stored = await db.Context.MailAccounts.AsNoTracking().SingleAsync(a => a.Id == account.Id);
        Assert.Equal("bob@corp.example", stored.EmailAddress);
    }

    [Fact]
    public async Task Create_SelfManagerCopyCredentials_Refused()
    {
        using var db = new SqliteDb();
        var source = SeedM365(db.Context, "alice@corp.example", "stored-secret");
        Assign(db.Context, source, "bob");
        var controller = CreateController(db.Context, Auth("bob", admin: false, selfManager: true));

        var model = new CreateMailAccountViewModel
        {
            Name = "new",
            EmailAddress = "victim@corp.example",
            Provider = ProviderType.M365,
            ClientId = "cid",
            TenantId = "tid",
            ClientSecret = null,
            CopyCredentialsFromAccountId = source.Id,
            ImportEntireTenant = false,
            IsEnabled = true,
        };
        var result = await controller.Create(model);

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, await db.Context.MailAccounts.CountAsync(a => a.EmailAddress == "victim@corp.example"));
    }

    [Fact]
    public async Task Create_AdminCopyCredentials_CopiesSecret()
    {
        using var db = new SqliteDb();
        var source = SeedM365(db.Context, "alice@corp.example", "stored-secret");
        var controller = CreateController(db.Context, Auth("root", admin: true, selfManager: false));

        var model = new CreateMailAccountViewModel
        {
            Name = "new",
            EmailAddress = "victim@corp.example",
            Provider = ProviderType.M365,
            ClientId = "cid",
            TenantId = "tid",
            ClientSecret = null,
            CopyCredentialsFromAccountId = source.Id,
            ImportEntireTenant = false,
            IsEnabled = true,
        };
        await controller.Create(model);

        var created = await db.Context.MailAccounts.AsNoTracking()
            .SingleAsync(a => a.EmailAddress == "victim@corp.example");
        Assert.Equal("stored-secret", created.ClientSecret);
    }

    [Fact]
    public async Task Edit_ApplyToAll_SelfManagerEmptySecret_DoesNotCopyStoredSecret()
    {
        using var db = new SqliteDb();
        var source = SeedM365(db.Context, "alice@corp.example", "stored-secret");
        var target = SeedM365(db.Context, "victim@corp.example", "dummy");
        Assign(db.Context, source, "bob");
        Assign(db.Context, target, "bob");
        var controller = CreateController(db.Context, Auth("bob", admin: false, selfManager: true));

        await controller.Edit(source.Id, EditModel(source, "alice@corp.example", clientSecret: ""), ApplyToAllDomainAccounts: true);

        var stored = await db.Context.MailAccounts.AsNoTracking().SingleAsync(a => a.Id == target.Id);
        Assert.Equal("dummy", stored.ClientSecret);
    }

    [Fact]
    public async Task Edit_ApplyToAll_SelfManagerNewSecret_CopiesOnlyEnteredSecret()
    {
        using var db = new SqliteDb();
        var source = SeedM365(db.Context, "alice@corp.example", "stored-secret");
        var target = SeedM365(db.Context, "victim@corp.example", "dummy");
        Assign(db.Context, source, "bob");
        Assign(db.Context, target, "bob");
        var controller = CreateController(db.Context, Auth("bob", admin: false, selfManager: true));

        await controller.Edit(source.Id, EditModel(source, "alice@corp.example", clientSecret: "rotated-secret"), ApplyToAllDomainAccounts: true);

        var stored = await db.Context.MailAccounts.AsNoTracking().SingleAsync(a => a.Id == target.Id);
        Assert.Equal("rotated-secret", stored.ClientSecret);
    }

    [Fact]
    public async Task Edit_ApplyToAll_AdminEmptySecret_CopiesStoredSecret()
    {
        using var db = new SqliteDb();
        var source = SeedM365(db.Context, "alice@corp.example", "stored-secret");
        var target = SeedM365(db.Context, "victim@corp.example", "dummy");
        var controller = CreateController(db.Context, Auth("root", admin: true, selfManager: false));

        await controller.Edit(source.Id, EditModel(source, "alice@corp.example", clientSecret: ""), ApplyToAllDomainAccounts: true);

        var stored = await db.Context.MailAccounts.AsNoTracking().SingleAsync(a => a.Id == target.Id);
        Assert.Equal("stored-secret", stored.ClientSecret);
    }
}