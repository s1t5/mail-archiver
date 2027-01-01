using MailArchiver.Models;
using MimeKit;

namespace MailArchiver.Services.Shared;

/// <summary>
/// Builds a fresh draft message from agent input. The original mail is only
/// used for threading headers and the derived Re: subject; it is never
/// modified and no Date header is set, a draft is not sent yet.
/// </summary>
public static class DraftMessageBuilder
{
    public static MimeMessage Build(
        string fromAddress,
        string? to,
        string? cc,
        string? subject,
        string? textBody,
        string? htmlBody,
        ArchivedEmail? originalEmail)
    {
        var message = new MimeMessage();

        message.From.Add(new MailboxAddress(string.Empty, fromAddress));

        if (!string.IsNullOrWhiteSpace(to))
        {
            AddAddresses(message.To, to);
        }

        if (!string.IsNullOrWhiteSpace(cc))
        {
            AddAddresses(message.Cc, cc);
        }

        var restorableId = originalEmail == null
            ? string.Empty
            : MailContentHelper.ToRestorableMessageId(originalEmail.MessageId);
        var bracketedId = string.IsNullOrEmpty(restorableId) ? null : $"<{restorableId}>";

        if (bracketedId != null)
        {
            message.InReplyTo = bracketedId;
            message.Headers.Add("References", bracketedId);
        }

        message.Subject = !string.IsNullOrWhiteSpace(subject)
            ? subject
            : originalEmail == null
                ? string.Empty
                : $"Re: {originalEmail.Subject}";

        var bodyBuilder = new BodyBuilder();
        if (!string.IsNullOrWhiteSpace(htmlBody))
        {
            bodyBuilder.HtmlBody = htmlBody;
        }
        else if (!string.IsNullOrWhiteSpace(textBody))
        {
            bodyBuilder.TextBody = textBody;
        }

        message.Body = bodyBuilder.ToMessageBody();

        message.MessageId = Guid.NewGuid().ToString("N") + "@mail-archiver.draft";
        message.Date = DateTimeOffset.MinValue;
        return message;
    }

    private static void AddAddresses(InternetAddressList list, string value)
    {
        foreach (var address in InternetAddressList.Parse(value))
        {
            list.Add(address);
        }
    }
}
