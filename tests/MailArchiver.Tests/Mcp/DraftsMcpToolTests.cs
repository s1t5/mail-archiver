using MailArchiver.Data;
using MailArchiver.Mcp.Tools;
using MailArchiver.Models;
using MailArchiver.Services;
using MailArchiver.Services.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MimeKit;
using Moq;
using Xunit;

namespace MailArchiver.Tests.Mcp;

public class DraftsMcpToolTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly MailArchiverDbContext _context;
    private readonly HttpContext _httpContext;

    public DraftsMcpToolTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<MailArchiverDbContext>()
            .UseSqlite(_connection)
            .ConfigureWarnings(w => w.Ignore(
                Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning))
            .Options;
        _context = new MailArchiverDbContext(options);
        _context.Database.EnsureCreated();

        var resolver = new Mock<IAccountAccessResolver>();
        resolver.Setup(r => r.GetAllowedAccountIdsAsync(It.IsAny<HttpContext>())).ReturnsAsync((List<int>?)null);
        var services = new ServiceCollection();
        services.AddSingleton(resolver.Object);
        var provider = services.BuildServiceProvider();
        _httpContext = new DefaultHttpContext { RequestServices = provider };
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private MailAccount SeedAccount(int id = 1, ProviderType provider = ProviderType.IMAP) => new()
    {
        Id = id,
        Name = "Test",
        EmailAddress = "owner@example.com",
        Provider = provider,
        IsEnabled = true
    };

    private DraftsMcpTool CreateTool(
        bool allowDraftCreation = true,
        Func<MailAccount, Task<List<DraftFolderResolver.DraftFolderInput>>>? folderLister = null,
        Func<MailAccount, MimeMessage, string, Task<bool>>? imapCreator = null,
        Func<MailAccount, MimeMessage, string?, Task<string?>>? graphCreator = null)
    {
        var options = Options.Create(new McpOptions { AllowDraftCreation = allowDraftCreation });
        var accessor = new HttpContextAccessor { HttpContext = _httpContext };
        return new DraftsMcpTool(
            _context,
            options,
            Mock.Of<IAccessLogService>(),
            accessor,
            folderLister: folderLister,
            imapCreator: imapCreator,
            graphCreator: graphCreator);
    }

    private static List<DraftFolderResolver.DraftFolderInput> DraftsOnly() => new()
    {
        new DraftFolderResolver.DraftFolderInput
        {
            Name = "Drafts",
            FullPath = "Drafts",
            HasDraftSpecialUse = true
        },
        new DraftFolderResolver.DraftFolderInput { Name = "INBOX", FullPath = "INBOX" }
    };

    [Fact]
    public async Task CreateDraft_ReturnsErrorWhenGateDisabled()
    {
        _context.MailAccounts.Add(SeedAccount());
        await _context.SaveChangesAsync();

        var result = await CreateTool(allowDraftCreation: false).CreateDraftAsync(1, "Drafts", "sender@example.com", body: "Hi");

        Assert.False(result.Success);
        Assert.Contains("disabled", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDraft_ReturnsErrorWhenToOrBodyMissing()
    {
        var result = await CreateTool().CreateDraftAsync(1, "Drafts", "", body: null);

        Assert.False(result.Success);
        Assert.Contains("required", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDraft_RejectsNonDraftFolderWithCandidates()
    {
        _context.MailAccounts.Add(SeedAccount());
        await _context.SaveChangesAsync();

        var result = await CreateTool(folderLister: _ => Task.FromResult(DraftsOnly()))
            .CreateDraftAsync(1, "INBOX", "sender@example.com", body: "Hi");

        Assert.False(result.Success);
        Assert.Contains("Drafts", result.Candidates);
    }

    [Fact]
    public async Task CreateDraft_HappyPathCreatesDraftAndReturnsMessageId()
    {
        _context.MailAccounts.Add(SeedAccount());
        await _context.SaveChangesAsync();

        MimeMessage? captured = null;
        string? capturedFolder = null;
        var result = await CreateTool(
                folderLister: _ => Task.FromResult(DraftsOnly()),
                imapCreator: (_, message, folder) =>
                {
                    captured = message;
                    capturedFolder = folder;
                    return Task.FromResult(true);
                })
            .CreateDraftAsync(1, "Drafts", "sender@example.com", body: "Hi there");

        Assert.True(result.Success);
        Assert.Equal("IMAP", result.Provider);
        Assert.Equal("Drafts", capturedFolder);
        Assert.NotNull(captured);
        Assert.Equal("sender@example.com", captured.To.Mailboxes.Single().Address);
        Assert.False(string.IsNullOrEmpty(result.MessageId));
    }

    [Fact]
    public async Task CreateDraft_GraphPathPassesSelectedFolderToCreator()
    {
        _context.MailAccounts.Add(SeedAccount(provider: ProviderType.M365));
        await _context.SaveChangesAsync();

        string? capturedPick = null;
        MimeMessage? captured = null;
        var result = await CreateTool(
                folderLister: _ => Task.FromResult(new List<DraftFolderResolver.DraftFolderInput>
                {
                    new() { Name = "Entwürfe", FullPath = "Entwürfe", IsWellKnownDrafts = true },
                    new() { Name = "INBOX", FullPath = "INBOX" }
                }),
                graphCreator: (_, message, pick) =>
                {
                    captured = message;
                    capturedPick = pick;
                    return Task.FromResult<string?>("Entwürfe");
                })
            .CreateDraftAsync(1, "Entwürfe", "sender@example.com", body: "Hi there");

        Assert.True(result.Success);
        Assert.Equal("Graph", result.Provider);
        Assert.Equal("Entwürfe", capturedPick);
        Assert.Equal("Entwürfe", result.DraftFolder);
        Assert.NotNull(captured);
        Assert.False(string.IsNullOrEmpty(result.MessageId));
    }

    [Fact]
    public async Task CreateDraft_GraphPathReportsFolderTheDraftActuallyLandedIn()
    {
        _context.MailAccounts.Add(SeedAccount(provider: ProviderType.M365));
        await _context.SaveChangesAsync();

        var result = await CreateTool(
                folderLister: _ => Task.FromResult(new List<DraftFolderResolver.DraftFolderInput>
                {
                    new() { Name = "Entwürfe", FullPath = "Entwürfe", IsWellKnownDrafts = true }
                }),
                graphCreator: (_, _, _) => Task.FromResult<string?>("Drafts"))
            .CreateDraftAsync(1, "Entwürfe", "sender@example.com", body: "Hi there");

        Assert.True(result.Success);
        Assert.Equal("Drafts", result.DraftFolder);
    }
}
