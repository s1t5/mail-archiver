using MailArchiver.Models;
using MailArchiver.Services.Shared;
using MimeKit;
using Xunit;

namespace MailArchiver.Tests.Shared;

public class DraftMessageBuilderTests
{
    private static ArchivedEmail Original() => new()
    {
        Id = 42,
        From = "sender@example.com",
        To = "owner@example.com",
        Subject = "Invoice question",
        MessageId = "<abc123@mail.example.com>"
    };

    [Fact]
    public void Build_SetsFromToCcSubjectAndTextBody()
    {
        var message = DraftMessageBuilder.Build(
            "owner@example.com",
            "sender@example.com",
            "copy@example.com",
            "Re: Invoice question",
            "Here is my reply.",
            null,
            null);

        Assert.Equal("owner@example.com", message.From.Mailboxes.Single().Address);
        Assert.Equal("sender@example.com", message.To.Mailboxes.Single().Address);
        Assert.Equal("copy@example.com", message.Cc.Mailboxes.Single().Address);
        Assert.Equal("Re: Invoice question", message.Subject);
        Assert.Equal("Here is my reply.", message.TextBody);
        Assert.Null(message.HtmlBody);
    }

    [Fact]
    public void Build_DerivesReSubjectAndThreadingHeadersFromOriginal()
    {
        var message = DraftMessageBuilder.Build(
            "owner@example.com",
            "sender@example.com",
            null,
            null,
            "Reply body.",
            null,
            Original());

        Assert.Equal("Re: Invoice question", message.Subject);
        Assert.Equal("abc123@mail.example.com", message.InReplyTo);
        Assert.Contains("abc123@mail.example.com", message.References);
    }

    [Fact]
    public void Build_UsesHtmlBodyWhenHtmlProvided()
    {
        var message = DraftMessageBuilder.Build(
            "owner@example.com",
            "sender@example.com",
            null,
            "Hello",
            null,
            "<p>Hello</p>",
            null);

        Assert.Equal("<p>Hello</p>", message.HtmlBody);
        Assert.Null(message.TextBody);
    }

    [Fact]
    public void Build_GeneratesMessageIdAndOmitsDate()
    {
        var message = DraftMessageBuilder.Build(
            "owner@example.com",
            "sender@example.com",
            null,
            "Hello",
            "Body.",
            null,
            null);

        Assert.False(string.IsNullOrEmpty(message.MessageId));
        Assert.Equal(DateTimeOffset.MinValue, message.Date);
    }

    [Fact]
    public void Build_ExplicitSubjectWinsOverDerivedReSubject()
    {
        var message = DraftMessageBuilder.Build(
            "owner@example.com",
            "sender@example.com",
            null,
            "Custom subject",
            "Body.",
            null,
            Original());

        Assert.Equal("Custom subject", message.Subject);
        Assert.Equal("abc123@mail.example.com", message.InReplyTo);
    }
}
