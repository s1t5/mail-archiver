using MailArchiver.Models;
using MailArchiver.Services.Providers.Graph;
using MailArchiver.Services.Shared;
using Microsoft.Graph.Models;
using Moq;
using Xunit;

namespace MailArchiver.Tests.Services;

public class GraphDraftServiceTests
{
    private static MailAccount Account() => new()
    {
        Name = "Test",
        EmailAddress = "owner@example.com",
        Provider = ProviderType.M365
    };

    [Fact]
    public async Task CreateDraftAsync_PostsIsDraftMessageToDraftsFolder()
    {
        var draftsFolder = new MailFolder { Id = "drafts-folder", DisplayName = "Drafts" };
        Message captured = null!;
        MailFolder capturedFolder = null!;

        var service = new GraphDraftService(
            Mock.Of<Microsoft.Extensions.Logging.ILogger<GraphDraftService>>(),
            folderResolver: (_, _) => Task.FromResult<MailFolder?>(draftsFolder),
            post: (folder, message) =>
            {
                capturedFolder = folder;
                captured = message;
                return Task.FromResult<Message?>(message);
            });

        var mime = DraftMessageBuilder.Build("owner@example.com", "sender@example.com", null, "Hello", "Body.", null, null);

        var result = await service.CreateDraftAsync(Account(), mime);

        Assert.Equal("Drafts", result);
        Assert.Same(draftsFolder, capturedFolder);
        Assert.NotNull(captured);
        Assert.True(captured.IsDraft);
        Assert.False(captured.IsRead);
        Assert.Equal("owner@example.com", captured.Sender?.EmailAddress?.Address);
        Assert.Equal("sender@example.com", Assert.Single(captured.ToRecipients!).EmailAddress!.Address);
        Assert.Equal("Hello", captured.Subject);
        Assert.Equal(BodyType.Text, captured.Body?.ContentType);
        Assert.Equal("Body.", captured.Body?.Content);
    }

    [Fact]
    public async Task CreateDraftAsync_ReturnsNullWhenNoDraftsFolder()
    {
        var service = new GraphDraftService(
            Mock.Of<Microsoft.Extensions.Logging.ILogger<GraphDraftService>>(),
            folderResolver: (_, _) => Task.FromResult<MailFolder?>(null),
            post: (_, _) => Task.FromResult<Message?>(null));

        var mime = DraftMessageBuilder.Build("owner@example.com", "sender@example.com", null, "Hello", "Body.", null, null);

        var result = await service.CreateDraftAsync(Account(), mime);

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateDraftAsync_UsesHtmlBodyTypeWhenHtmlProvided()
    {
        Message? captured = null;
        var service = new GraphDraftService(
            Mock.Of<Microsoft.Extensions.Logging.ILogger<GraphDraftService>>(),
            folderResolver: (_, _) => Task.FromResult<MailFolder?>(new MailFolder { Id = "drafts", DisplayName = "Drafts" }),
            post: (_, message) =>
            {
                captured = message;
                return Task.FromResult<Message?>(message);
            });

        var mime = DraftMessageBuilder.Build("owner@example.com", "sender@example.com", null, "Hello", null, "<p>Hello</p>", null);

        var result = await service.CreateDraftAsync(Account(), mime);

        Assert.Equal("Drafts", result);
        Assert.Equal(BodyType.Html, captured?.Body?.ContentType);
        Assert.Equal("<p>Hello</p>", captured?.Body?.Content);
    }

    [Fact]
    public async Task CreateDraftAsync_PassesSelectedFolderToResolverAndReportsIt()
    {
        string? capturedPick = null;
        var entwürfe = new MailFolder { Id = "entwuerfe", DisplayName = "Entwürfe" };
        var service = new GraphDraftService(
            Mock.Of<Microsoft.Extensions.Logging.ILogger<GraphDraftService>>(),
            folderResolver: (_, pick) =>
            {
                capturedPick = pick;
                return Task.FromResult<MailFolder?>(entwürfe);
            },
            post: (_, message) => Task.FromResult<Message?>(message));

        var mime = DraftMessageBuilder.Build("owner@example.com", "sender@example.com", null, "Hello", "Body.", null, null);

        var result = await service.CreateDraftAsync(Account(), mime, "Entwürfe");

        Assert.Equal("Entwürfe", capturedPick);
        Assert.Equal("Entwürfe", result);
    }

    [Fact]
    public void ResolveSelectedFolder_MatchesCaseInsensitiveAndReturnsNullWhenAbsent()
    {
        var folders = new List<MailFolder>
        {
            new() { Id = "inbox", DisplayName = "INBOX" },
            new() { Id = "drafts", DisplayName = "Drafts" },
            new() { Id = "entwuerfe", DisplayName = "Entwürfe" }
        };

        Assert.Equal("Drafts", GraphDraftService.ResolveSelectedFolder(folders, "drafts")!.DisplayName);
        Assert.Equal("Entwürfe", GraphDraftService.ResolveSelectedFolder(folders, "ENTWÜRFE")!.DisplayName);
        Assert.Null(GraphDraftService.ResolveSelectedFolder(folders, "Archive"));
        Assert.Null(GraphDraftService.ResolveSelectedFolder(folders, null));
        Assert.Null(GraphDraftService.ResolveSelectedFolder(folders, "  "));
    }
}
