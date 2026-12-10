using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Providers.Eml;
using MailArchiver.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
using System.Text;

namespace MailArchiver.Services.Shared
{
    public class MailImporter
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<MailImporter> _logger;
        private readonly EmlAttachmentCollector _attachmentCollector;
        private readonly RawMessageOptions _rawMessageOptions;
        private readonly IRawMessageStore _rawMessageStore;

        public MailImporter(IServiceProvider serviceProvider, ILogger<MailImporter> logger,
            EmlAttachmentCollector attachmentCollector, IRawMessageStore rawMessageStore,
            IOptions<RawMessageOptions>? rawMessageOptions = null)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _attachmentCollector = attachmentCollector;
            _rawMessageStore = rawMessageStore;
            _rawMessageOptions = rawMessageOptions?.Value ?? new RawMessageOptions();
        }

        /// <summary>Whether callers should capture the original message bytes for ImportEmailToDatabase.</summary>
        public bool StoresRawMessages => _rawMessageOptions.Enabled;

        public async Task<ImportResult> ImportEmailToDatabase(MimeMessage message, MailAccount account, string jobId, string targetFolder,
            RawMessageCapture? rawMessage = null)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();

                var messageId = GenerateMessageId(message, jobId);

                // The fingerprint has to be expressed in the format the row was written in,
                // not in the format the message arrived in, because the column side of the
                // comparison is already fixed. Building it any other way silently disables the
                // criterion: joining with "," where the row holds ", " never matches a message
                // with two or more senders or recipients, and an uncleaned subject never
                // matches a column that went through CleanText.
                var checkFrom = MailMatchKey.NormalizeAddresses(
                    message.From.Mailboxes.Select(m => m.Address), MailMatchKey.FromMaxBytes);
                var checkTo = MailMatchKey.NormalizeAddresses(
                    message.To.Mailboxes.Select(m => m.Address), MailMatchKey.ToMaxBytes);
                var checkSubject = MailMatchKey.NormalizeSubject(message.Subject);

                // SentDate is stored converted into the display timezone, so the incoming date
                // has to be converted the same way before the two-second window is applied.
                // Comparing the raw value disabled the criterion outright anywhere the display
                // timezone was not UTC.
                //
                // The date comes from the shared fallback chain, not from message.Date directly:
                // MimeKit collapses an unparsable or out-of-range Date header to
                // DateTimeOffset.MinValue (year 1) instead of throwing, and year 1 next to a
                // stored SentDate is what pushed this subtraction past the range of PostgreSQL's
                // interval type (22008: interval out of range, aborting the import job).
                var dateTimeHelper = scope.ServiceProvider.GetRequiredService<DateTimeHelper>();
                var checkSentDate = dateTimeHelper.ConvertToDisplayTimeZone(
                    MailContentHelper.ExtractEmailDate(message.Date, message.Headers));

                var messageIdCandidates = MailContentHelper.MessageIdMatchCandidates(messageId).ToList();

                var messageIdMatch = new MessageIdMatch(
                    messageIdCandidates, isHeaderMessageId: !string.IsNullOrEmpty(message.MessageId),
                    checkSubject, checkSentDate);

                // Two real but different Message-IDs identify two different mails (#637). The
                // envelope fingerprint may only decide a duplicate when at least one side has no
                // real ID: the incoming message here, or a stored row the archive generated an
                // ID for. Otherwise the Message-ID arm stands alone.
                var fingerprint = messageIdMatch.IsHeaderMessageId
                    ? ArchivedEmailMatch.ByFingerprintForFallbackStoredId(
                        checkFrom, checkTo, checkSubject, checkSentDate)
                    : ArchivedEmailMatch.ByFingerprint(checkFrom, checkTo, checkSubject, checkSentDate);

                var exists = await messageIdMatch.AnyConfirmedAsync(context.ArchivedEmails
                    .Where(e => e.MailAccountId == account.Id)
                    .Where(ArchivedEmailMatch.Or(messageIdMatch.Candidates, fingerprint)));

                if (exists)
                {
                    _logger.LogInformation(
                        "Job {JobId}: Skipping duplicate email. Subject: '{Subject}', From: '{From}', MessageId: '{MessageId}'",
                        jobId, checkSubject, checkFrom, messageId);
                    return ImportResult.CreateAlreadyExists();
                }

                var rawTextBody = message.TextBody;
                var rawHtmlBody = message.HtmlBody;
                var hasNullBytesInText = !string.IsNullOrEmpty(rawTextBody) && rawTextBody.Contains('\0');
                var hasNullBytesInHtml = !string.IsNullOrEmpty(rawHtmlBody) && rawHtmlBody.Contains('\0');
                var originalTextBody = !string.IsNullOrEmpty(rawTextBody) ? MailContentHelper.CleanText(rawTextBody) : null;
                var originalHtmlBody = !string.IsNullOrEmpty(rawHtmlBody) ? MailContentHelper.CleanText(rawHtmlBody) : null;

                var body = string.Empty;
                if (!string.IsNullOrEmpty(message.TextBody))
                {
                    var cleaned = MailContentHelper.CleanText(message.TextBody);
                    body = Encoding.UTF8.GetByteCount(cleaned) > 500_000
                        ? MailContentHelper.TruncateTextForStorage(cleaned, 500_000) : cleaned;
                }
                else if (!string.IsNullOrEmpty(message.HtmlBody))
                {
                    var cleaned = MailContentHelper.CleanText(message.HtmlBody);
                    if (Encoding.UTF8.GetByteCount(cleaned) > 500_000)
                    {
                        originalTextBody = message.HtmlBody;
                        body = MailContentHelper.TruncateTextForStorage(cleaned, 500_000);
                    }
                    else body = cleaned;
                }

                var htmlBody = string.Empty;
                if (!string.IsNullOrEmpty(message.HtmlBody))
                {
                    var cleaned = MailContentHelper.CleanText(message.HtmlBody);
                    htmlBody = Encoding.UTF8.GetByteCount(cleaned) > 1_000_000
                        ? MailContentHelper.CleanHtmlForStorage(cleaned) : cleaned;
                }

                var allAttachments = new List<MimePart>();
                _attachmentCollector.CollectAllAttachments(message.Body, allAttachments);

                var convertedSentDate = dateTimeHelper.ConvertToDisplayTimeZone(
                    MailContentHelper.ExtractEmailDate(message.Date, message.Headers));

                var subject = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(message.Subject ?? "(No Subject)"), 50_000);
                var from = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(string.Join(", ", message.From.Mailboxes.Select(m => m.Address))), 10_000);
                var to = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(string.Join(", ", message.To.Mailboxes.Select(m => m.Address))), 50_000);
                var cc = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(string.Join(", ", message.Cc?.Mailboxes.Select(m => m.Address) ?? Enumerable.Empty<string>())), 50_000);
                var bcc = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(string.Join(", ", message.Bcc?.Mailboxes.Select(m => m.Address) ?? Enumerable.Empty<string>())), 50_000);

                var fromDisplayName = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(message.From.Mailboxes.FirstOrDefault()?.Name ?? string.Empty), 50_000);
                var toDisplayNames = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(string.Join(", ",
                        message.To.Mailboxes.Select(m => m.Name).Where(n => !string.IsNullOrEmpty(n)))), 50_000);
                var ccDisplayNames = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(string.Join(", ",
                        (message.Cc ?? new InternetAddressList()).Mailboxes.Select(m => m.Name).Where(n => !string.IsNullOrEmpty(n)))), 50_000);
                var bccDisplayNames = MailContentHelper.TruncateFieldForTsvector(
                    MailContentHelper.CleanText(string.Join(", ",
                        (message.Bcc ?? new InternetAddressList()).Mailboxes.Select(m => m.Name).Where(n => !string.IsNullOrEmpty(n)))), 50_000);

                var totalTsvectorSize = Encoding.UTF8.GetByteCount(subject + body + from + to + cc + bcc);
                if (totalTsvectorSize > 900_000)
                {
                    var otherFieldsSize = totalTsvectorSize - Encoding.UTF8.GetByteCount(body);
                    var maxBodySize = 900_000 - otherFieldsSize - 10_000;
                    if (maxBodySize > 0 && Encoding.UTF8.GetByteCount(body) > maxBodySize)
                        body = MailContentHelper.TruncateTextForStorage(body, maxBodySize);
                    else if (maxBodySize <= 0)
                        body = "[Body too large - saved as attachment]";
                }

                body = MailContentHelper.SanitizeLongTokens(body);

                var rawHeaders = ExtractRawHeaders(message);
                if (!string.IsNullOrEmpty(rawHeaders))
                    rawHeaders = MailContentHelper.CleanText(rawHeaders);

                var archivedEmail = new ArchivedEmail
                {
                    MailAccountId = account.Id, MessageId = messageId,
                    Subject = subject, From = from, To = to, Cc = cc, Bcc = bcc,
                    FromDisplayName = string.IsNullOrEmpty(fromDisplayName) ? null : fromDisplayName,
                    ToDisplayNames = string.IsNullOrEmpty(toDisplayNames) ? null : toDisplayNames,
                    CcDisplayNames = string.IsNullOrEmpty(ccDisplayNames) ? null : ccDisplayNames,
                    BccDisplayNames = string.IsNullOrEmpty(bccDisplayNames) ? null : bccDisplayNames,
                    SentDate = convertedSentDate, ReceivedDate = DateTime.UtcNow,
                    IsOutgoing = DetermineIfOutgoing(message, account, targetFolder),
                    HasAttachments = allAttachments.Any(), Body = body ?? string.Empty, HtmlBody = htmlBody,
                    BodyUntruncatedText = null, BodyUntruncatedHtml = null,
                    OriginalBodyText = (hasNullBytesInText || (!string.IsNullOrEmpty(originalTextBody) && originalTextBody != body))
                        ? Encoding.UTF8.GetBytes(hasNullBytesInText ? rawTextBody! : originalTextBody!) : null,
                    OriginalBodyHtml = (hasNullBytesInHtml || (!string.IsNullOrEmpty(originalHtmlBody) && originalHtmlBody != htmlBody))
                        ? Encoding.UTF8.GetBytes(hasNullBytesInHtml ? rawHtmlBody! : originalHtmlBody!) : null,
                    FolderName = targetFolder, RawHeaders = rawHeaders,
                    Attachments = new List<EmailAttachment>()
                };

                if (allAttachments.Any())
                {
                    foreach (var attachment in allAttachments)
                    {
                        try
                        {
                            using var ms = new MemoryStream();
                            await attachment.Content!.DecodeToAsync(ms);
                            var fileName = GetAttachmentFileName(attachment);
                            archivedEmail.Attachments.Add(new EmailAttachment
                            {
                                FileName = MailContentHelper.CleanText(fileName),
                                ContentType = MailContentHelper.CleanText(attachment.ContentType?.MimeType ?? "application/octet-stream"),
                                ContentId = !string.IsNullOrEmpty(attachment.ContentId) ? MailContentHelper.CleanText(attachment.ContentId) : null,
                                Content = ms.ToArray(), Size = ms.Length
                            });
                        }
                        catch (Exception ex) { _logger.LogWarning(ex, "Job {JobId}: Failed to process attachment", jobId); }
                    }
                }

                // Rescue floating text/calendar parts (Outlook/M365 meeting invitations).
                var calendarExtraction = CalendarContentHelper.TryExtractCalendar(message);
                if (calendarExtraction != null)
                {
                    if (string.IsNullOrEmpty(body))
                    {
                        body = CalendarContentHelper.ParseICalSummary(calendarExtraction.Content);
                        originalTextBody = body;
                        archivedEmail.Body = body;
                        archivedEmail.OriginalBodyText = Encoding.UTF8.GetBytes(body);
                    }

                    var icsBytes = Encoding.UTF8.GetBytes(calendarExtraction.Content);
                    archivedEmail.Attachments.Add(new EmailAttachment
                    {
                        FileName = MailContentHelper.CleanText(calendarExtraction.FileName),
                        ContentType = MailContentHelper.CleanText(calendarExtraction.MimeType),
                        ContentId = null,
                        Content = icsBytes,
                        Size = icsBytes.Length
                    });
                    archivedEmail.HasAttachments = true;
                }

                // The row goes in first: the filesystem backend keys its file by the email id,
                // which the database assigns. A Postgres-backed row carries its bytes along.
                //
                // A mail that could not be saved is taken out of the change tracker before its
                // failure is reported. A pending insert would otherwise be retried by the next
                // import's SaveChanges and fail there as well.
                try
                {
                    context.ArchivedEmails.Add(archivedEmail);
                    await context.SaveChangesAsync();

                    var storedRaw = _rawMessageStore.CreateRow(archivedEmail.Id, rawMessage);
                    if (storedRaw != null)
                    {
                        archivedEmail.RawMessage = storedRaw;
                        await _rawMessageStore.PersistAsync(storedRaw, rawMessage);
                        await context.SaveChangesAsync();
                    }
                }
                catch
                {
                    ArchivedEmailChangeTracker.DetachFailedSave(context, archivedEmail);
                    throw;
                }

                return ImportResult.CreateSuccess();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Job {JobId}: Failed to import email", jobId);
                return ImportResult.CreateFailed(ex.Message);
            }
        }

        private string GenerateMessageId(MimeMessage message, string jobId)
        {
            var messageId = message.MessageId;
            if (!string.IsNullOrEmpty(messageId)) return messageId;

            // Shared deterministic fallback ID (same algorithm across IMAP, import and M365 pipelines).
            // The date goes through the same fallback chain as the stored SentDate so that the key
            // computed here and the one the sync pipeline computes for the same message agree.
            return MailContentHelper.GenerateFallbackMessageId(
                string.Join(",", message.From.Mailboxes.Select(m => m.Address)),
                string.Join(",", message.To.Mailboxes.Select(m => m.Address)),
                message.Subject,
                MailContentHelper.ExtractEmailDate(message.Date, message.Headers).Ticks);
        }

        private static string GetAttachmentFileName(MimePart attachment)
        {
            if (!string.IsNullOrEmpty(attachment.FileName)) return attachment.FileName;
            var ext = EmlAttachmentCollector.GetFileExtensionFromContentType(attachment.ContentType?.MimeType);
            return !string.IsNullOrEmpty(attachment.ContentId)
                ? $"inline_{attachment.ContentId.Trim('<', '>')}{ext}"
                : $"attachment_{Guid.NewGuid().ToString("N").Substring(0, 8)}{ext}";
        }

        public static string? ExtractRawHeaders(MimeMessage message)
        {
            try
            {
                if (message.Headers == null || !message.Headers.Any()) return null;
                var sb = new StringBuilder();
                foreach (var h in message.Headers) sb.AppendLine($"{h.Field}: {h.Value}");
                var raw = sb.ToString();
                return raw.Length > 100_000 ? raw.Substring(0, 100_000) + "\r\n[...truncated...]" : raw;
            }
            catch { return null; }
        }

        public static bool DetermineIfOutgoing(MimeMessage message, MailAccount account, string folderName)
        {
            var fromAddr = message.From.Mailboxes.FirstOrDefault()?.Address;
            bool isOutgoingEmail = !string.IsNullOrEmpty(fromAddr) &&
                fromAddr.Equals(account.EmailAddress, StringComparison.OrdinalIgnoreCase);
            bool isOutgoingFolder = IsOutgoingFolderByName(folderName);
            bool isDrafts = IsDraftsFolder(folderName);
            return (isOutgoingEmail || isOutgoingFolder) && !isDrafts;
        }

        public static bool IsOutgoingFolderByName(string folderName)
        {
            var names = new[] { "sent", "gesendet", "enviado", "inviato", "verzonden", "envoye",
                "wyslane", "skickat", "trimise", "elkuldott", "odeslane", "poslano" };
            var lower = folderName?.ToLowerInvariant() ?? "";
            return names.Any(n => lower.Contains(n));
        }

        public static bool IsDraftsFolder(string folderName)
        {
            var names = new[] { "drafts", "entwurfe", "brouillons", "bozze", "draft" };
            var lower = folderName?.ToLowerInvariant() ?? "";
            return names.Any(n => lower.Contains(n));
        }
    }

    public class ImportResult
    {
        public bool Success { get; set; }
        public bool AlreadyExists { get; set; }
        public string? Error { get; set; }

        public static ImportResult CreateSuccess() => new ImportResult { Success = true };
        public static ImportResult CreateAlreadyExists() => new ImportResult { AlreadyExists = true };
        public static ImportResult CreateFailed(string error) => new ImportResult { Error = error };
    }
}