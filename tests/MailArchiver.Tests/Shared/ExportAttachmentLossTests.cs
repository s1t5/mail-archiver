using MailArchiver.Models;
using MailArchiver.Services.Shared;
using MailArchiver.Utilities;
using Microsoft.Extensions.Options;
using MimeKit;
using Xunit;

namespace MailArchiver.Tests.Shared;

// Regression tests for issue #662: exported EML files must keep attachments that
// carry a Content-ID even when the mail has no HTML body, and an attachment whose
// Content-ID is not referenced by the HTML body must stay a regular attachment.
public class ExportAttachmentLossTests
{
    private static MimeMessage Rebuild(string html, string? contentId)
    {
        var email = new ArchivedEmail
        {
            MessageId = "sample@example.org", Subject = "Sample",
            From = "a@example.org", To = "b@example.com", Cc = "", Bcc = "",
            Body = "hello", HtmlBody = html,
            SentDate = new DateTime(2026, 12, 1, 10, 0, 0),
            Attachments = new List<EmailAttachment>
            {
                new() { FileName = "report.pdf", ContentType = "application/pdf", ContentId = contentId,
                        Content = new byte[] { 1, 2, 3 }, Size = 3 }
            }
        };
        var helper = new DateTimeHelper(Options.Create(new TimeZoneOptions { DisplayTimeZoneId = "Europe/Berlin" }));
        var bytes = RawMessageCodec.Serialize(ArchivedEmailMimeBuilder.Build(email, helper));
        return MimeMessage.Load(new MemoryStream(bytes));
    }

    private static List<MimePart> Files(MimeMessage m) =>
        m.BodyParts.OfType<MimePart>().Where(p => p.FileName == "report.pdf").ToList();

    [Fact] // control: passes
    public void PlainText_WithoutContentId_KeepsAttachment() =>
        Assert.True(Assert.Single(Files(Rebuild("", null))).IsAttachment);

    [Fact] // fails on main before the fix: the file is not in the rebuilt mail at all
    public void PlainText_WithContentId_KeepsAttachment() =>
        Assert.Single(Files(Rebuild("", "pdf1@example.org")));

    [Fact] // fails on main before the fix: the file is there, but no longer as an attachment
    public void Html_WithUnreferencedContentId_StaysAttachment() =>
        Assert.True(Assert.Single(Files(Rebuild("<p>hello</p>", "pdf1@example.org"))).IsAttachment);
}