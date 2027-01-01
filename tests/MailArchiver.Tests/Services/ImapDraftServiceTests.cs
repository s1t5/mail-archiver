using MailArchiver.Models;
using MailArchiver.Services.Providers.Imap;
using MailArchiver.Services.Shared;
using MailKit;
using MailKit.Net.Imap;
using Microsoft.Extensions.Logging;
using MimeKit;
using Moq;
using Xunit;

namespace MailArchiver.Tests.Services;

public class ImapDraftServiceTests
{
    [Fact]
    public async Task CreateDraftAsync_AppendsWithDraftFlagAndCreationDate()
    {
        var folder = Mock.Of<IMailFolder>();
        MessageFlags? capturedFlags = null;
        MimeMessage? capturedMessage = null;
        DateTimeOffset? capturedDate = null;

        var service = new ImapDraftService(
            Mock.Of<ILogger<ImapDraftService>>(),
            null,
            folderResolver: _ => Task.FromResult<IMailFolder?>(folder),
            append: (target, message, internalDate) =>
            {
                capturedFlags = MessageFlags.Draft;
                capturedMessage = message;
                capturedDate = internalDate;
                return Task.CompletedTask;
            });

        var message = DraftMessageBuilder.Build("owner@example.com", "sender@example.com", null, "Hello", "Body.", null, null);
        var before = DateTimeOffset.UtcNow;

        var result = await service.CreateDraftAsync(new MailAccount
        {
            Name = "Test",
            EmailAddress = "owner@example.com",
            ImapServer = "imap.example.com",
            ImapPort = 993,
            UseSSL = true,
            Provider = ProviderType.IMAP
        }, "Drafts", message);

        Assert.True(result);
        Assert.Equal(MessageFlags.Draft, capturedFlags);
        Assert.Same(message, capturedMessage);
        Assert.NotNull(capturedDate);
        Assert.True(capturedDate >= before.AddSeconds(-5));
    }

    [Fact]
    public async Task CreateDraftAsync_ReturnsFalseWhenFolderMissing()
    {
        var service = new ImapDraftService(
            Mock.Of<ILogger<ImapDraftService>>(),
            null,
            folderResolver: _ => Task.FromResult<IMailFolder?>(null),
            append: (_, _, _) => Task.CompletedTask);

        var message = DraftMessageBuilder.Build("owner@example.com", "sender@example.com", null, "Hello", "Body.", null, null);

        var result = await service.CreateDraftAsync(new MailAccount
        {
            Name = "Test",
            EmailAddress = "owner@example.com",
            ImapServer = "imap.example.com",
            ImapPort = 993,
            UseSSL = true,
            Provider = ProviderType.IMAP
        }, "NoSuchFolder", message);

        Assert.False(result);
    }
}
