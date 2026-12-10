using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Monitoring;
using MailArchiver.Services.Shared;
using MailArchiver.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using System.Text;

namespace MailArchiver.Services.Providers.Graph
{
    /// <summary>
    /// Archives a single Microsoft Graph email into the database
    /// body cleaning/truncation, duplicate detection, attachment processing, and memory cleanup.
    /// </summary>
    public class GraphMailArchiver
    {
        private readonly MailArchiverDbContext _context;
        private readonly ILogger<GraphMailArchiver> _logger;
        private readonly DateTimeHelper _dateTimeHelper;
        private readonly IRawMessageStore _rawMessageStore;
        private readonly RawMessageOptions _rawMessageOptions;
        private readonly IMetricsRecorder? _metricsRecorder;

        public GraphMailArchiver(
            MailArchiverDbContext context,
            ILogger<GraphMailArchiver> logger,
            DateTimeHelper dateTimeHelper,
            IRawMessageStore rawMessageStore,
            IOptions<RawMessageOptions>? rawMessageOptions = null,
            IMetricsRecorder? metricsRecorder = null)
        {
            _context = context;
            _logger = logger;
            _dateTimeHelper = dateTimeHelper;
            _rawMessageStore = rawMessageStore;
            _rawMessageOptions = rawMessageOptions?.Value ?? new RawMessageOptions();
            _metricsRecorder = metricsRecorder;
        }

        /// <summary>
        /// Archives a single Graph API message. Returns true if the email was newly archived.
        /// </summary>
        /// <param name="graphClient">Authenticated Graph client (used only for attachment loading).</param>
        /// <param name="account">The mail account.</param>
        /// <param name="message">The Graph message to archive.</param>
        /// <param name="isOutgoing">Whether the folder indicates outgoing mail.</param>
        /// <param name="folderName">The folder path for storage.</param>
        /// <param name="skipDuplicateCheck">Set to true when the caller has already performed the duplicate check.</param>
        /// <returns>
        /// True if a new email was archived, false if it already existed. A mail that could not
        /// be archived throws, so the caller can count the failure instead of reading it as a
        /// duplicate. The same contract as EmailCoreService.ArchiveEmailAsync.
        /// </returns>
        public async Task<bool> ArchiveGraphEmailAsync(
            GraphServiceClient graphClient,
            MailAccount account,
            Message message,
            bool isOutgoing,
            string folderName,
            bool skipDuplicateCheck = false)
        {
            var messageId = ResolveMessageId(message);

            _logger.LogDebug("Processing message {MessageId} for account {AccountName}, Subject: {Subject}",
                messageId, account.Name, message.Subject ?? "No Subject");

            // Duplicate check (unless the caller already checked before enriching the message)
            if (!skipDuplicateCheck)
            {
                var isDuplicate = await IsDuplicateAsync(account.Id, messageId, message, folderName);
                if (isDuplicate)
                    return false;
            }

            // Build and persist the archived email
            ArchivedEmail? archivedEmail = null;

            // Set once the email row is committed. A failure before that point means the mail
            // is not archived and reaches the caller as a failure. A failure after it leaves an
            // archived mail without its stored original, which is kept as it is.
            var emailRowCommitted = false;

            try
            {
                _logger.LogDebug("Archiving new email {MessageId} for account {AccountName}", messageId, account.Name);

                var (builtEmail, rawCapture) = await BuildArchivedEmailAsync(graphClient, account, message, messageId, isOutgoing, folderName);
                archivedEmail = builtEmail;

                _context.ArchivedEmails.Add(archivedEmail);
                await _context.SaveChangesAsync();
                emailRowCommitted = true;

                // The id exists now, so a filesystem-backed original can be written and its
                // metadata row added.
                var storedRaw = _rawMessageStore.CreateRow(archivedEmail.Id, rawCapture);
                if (storedRaw != null)
                {
                    archivedEmail.RawMessage = storedRaw;
                    try
                    {
                        await _rawMessageStore.PersistAsync(storedRaw, rawCapture);
                        await _context.SaveChangesAsync();
                    }
                    catch (Exception rawEx)
                    {
                        RawMessageLogging.LogPersistFailure(
                            _logger, rawEx, archivedEmail.Id, archivedEmail.Subject, storedRaw.StorageType,
                            _metricsRecorder);
                        throw;
                    }
                }
                else
                {
                    RawMessageLogging.LogNotStored(
                        _logger, archivedEmail.Id, archivedEmail.Subject, rawCapture,
                        _rawMessageOptions, _rawMessageOptions.IncludeGraph, _metricsRecorder);
                }

                var attachmentCount = archivedEmail.Attachments?.Count ?? 0;

                // Release large payloads to avoid LOH fragmentation.
                ReleaseLargePayloads(archivedEmail);
                _context.ChangeTracker.Clear();

                _logger.LogInformation("Archived Graph API email: {Subject}, From: {From}, To: {To}, Account: {AccountName}, Attachments: {AttachmentCount}",
                    archivedEmail.Subject, archivedEmail.From, archivedEmail.To, account.Name, attachmentCount);

                return true;
            }
            catch (Exception ex) when (emailRowCommitted)
            {
                // The row exists, so the mail is archived; only its original is missing.
                // Release whatever is still pending so the next save does not retry it.
                if (archivedEmail != null)
                {
                    ArchivedEmailChangeTracker.DetachFailedSave(_context, archivedEmail);
                }

                _logger.LogError(ex, "Error archiving Graph API email: Subject={Subject}, From={From}, Error={Message}",
                    message.Subject, message.From?.EmailAddress?.Address, ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                // Nothing was committed. Take the failed mail out of the change tracker,
                // otherwise every later SaveChanges retries the insert and fails the same way.
                if (archivedEmail != null)
                {
                    ArchivedEmailChangeTracker.DetachFailedSave(_context, archivedEmail);
                }

                _logger.LogError(ex, "Error archiving Graph API email: Subject={Subject}, From={From}, Error={Message}",
                    message.Subject, message.From?.EmailAddress?.Address, ex.Message);
                throw;
            }
        }

        /// <summary>
        /// Resolves the MessageId for a Graph message: InternetMessageId, falling back to the
        /// Graph message Id, falling back to a deterministic generated id.
        /// The resolved value is normalized to the bracket-free canonical form so the stored
        /// value matches what the retention lookup computes via NormalizeMessageId, regardless
        /// of whether Graph returns the Message-ID with or without surrounding angle brackets.
        /// </summary>
        public static string ResolveMessageId(Message message)
        {
            var messageId = MailContentHelper.NormalizeMessageId(message.InternetMessageId ?? message.Id);

            // Generate a deterministic MessageId when Graph doesn't provide one.
            if (string.IsNullOrEmpty(messageId))
            {
                messageId = GenerateMessageId(message);
            }

            return messageId;
        }

        /// <summary>
        /// Generates a deterministic MessageId using SHA-256 over From|To|Subject|Ticks.
        /// Delegates to the shared generator (same algorithm across IMAP, import and M365 pipelines).
        /// </summary>
        public static string GenerateMessageId(Message message)
        {
            return MailContentHelper.GenerateFallbackMessageId(
                message.From?.EmailAddress?.Address ?? "",
                string.Join(",", message.ToRecipients?.Select(r => r.EmailAddress?.Address) ?? new List<string>()),
                message.Subject,
                message.SentDateTime?.Ticks ?? 0L);
        }

        /// <summary>
        /// Checks whether an email with the given criteria already exists in the archive.
        /// Returns true if a duplicate was found (and optionally updates the folder name).
        /// Note: the fuzzy From/To/Subject/Date fallback requires From and ToRecipients to be
        /// populated on the message; the MessageId comparison works regardless.
        /// </summary>
        public async Task<bool> IsDuplicateAsync(int accountId, string messageId, Message message, string folderName)
        {
            try
            {
                // Normalized into the format the row was written in, because the column side of
                // the comparison is already fixed. Joining with "," where the row holds ", " or
                // comparing an uncleaned subject silently disables this criterion for any
                // message with two or more recipients.
                var checkFrom = MailMatchKey.NormalizeAddresses(
                    new[] { message.From?.EmailAddress?.Address }.Where(a => a != null)!,
                    MailMatchKey.FromMaxBytes);
                var checkTo = MailMatchKey.NormalizeAddresses(
                    message.ToRecipients?.Select(r => r.EmailAddress?.Address).Where(a => a != null)!,
                    MailMatchKey.ToMaxBytes);
                var checkSubject = MailMatchKey.NormalizeSubject(message.Subject);

                // Same value the write path stores.
                var checkDate = StoredSentDateOrNow(message);

                // Legacy rows archived before the write-side normalization may store the
                // Message-ID with surrounding angle brackets - match every variant so
                // existing archives are still recognized as duplicates.
                var messageIdCandidates = MailContentHelper.MessageIdMatchCandidates(messageId).ToList();

                var messageIdMatch = CreateMessageIdMatch(message, messageIdCandidates);

                // Two real but different Message-IDs identify two different mails (#637). The
                // envelope fingerprint may only decide a duplicate when at least one side has no
                // real ID: the incoming message here, or a stored row the archive generated an
                // ID for. Otherwise the Message-ID arm stands alone.
                var fingerprint = messageIdMatch.IsHeaderMessageId
                    ? ArchivedEmailMatch.ByFingerprintForFallbackStoredId(
                        checkFrom, checkTo, checkSubject, checkDate)
                    : ArchivedEmailMatch.ByFingerprint(checkFrom, checkTo, checkSubject, checkDate);

                var existingInfo = await messageIdMatch.FirstConfirmedAsync(
                    _context.ArchivedEmails
                        .AsNoTracking()
                        .Where(e => e.MailAccountId == accountId)
                        .Where(ArchivedEmailMatch.Or(messageIdMatch.Candidates, fingerprint))
                        .Select(e => new { e.Id, e.FolderName, e.Subject }),
                    e => e.Subject);

                if (existingInfo != null)
                {
                    var cleanFolderName = MailContentHelper.CleanText(folderName);
                    if (existingInfo.FolderName != cleanFolderName)
                    {
                        var existingEmail = await _context.ArchivedEmails.FindAsync(existingInfo.Id);
                        if (existingEmail != null)
                        {
                            var oldFolder = existingEmail.FolderName;
                            existingEmail.FolderName = cleanFolderName;
                            await _context.SaveChangesAsync();
                            _logger.LogDebug("Updated folder for existing email: {Subject} from '{OldFolder}' to '{NewFolder}'",
                                existingEmail.Subject, oldFolder, cleanFolderName);
                            _context.ChangeTracker.Clear();
                        }
                    }
                    _logger.LogDebug("Email already exists (duplicate) - MessageId: {MessageId}, Subject: {Subject}, From: {From}",
                        messageId, checkSubject, checkFrom);
                    return true;
                }
            }
            catch (Exception ex)
            {
                // A failed check is not a duplicate. Returning true here "to be safe" skipped
                // the mail without archiving it, and the sync moved past it. The caller counts
                // the failed check like any other failed mail.
                _logger.LogError(ex, "Error checking if email {MessageId} exists for account {AccountName}: {Message}",
                    messageId, accountId, ex.Message);
                throw;
            }

            return false;
        }

        /// <summary>
        /// Message-ID check for a Graph message, used by the duplicate check and by the deletion
        /// after archiving. Only an InternetMessageId counts as a header ID.
        /// </summary>
        internal MessageIdMatch CreateMessageIdMatch(Message message, IEnumerable<string> messageIdCandidates)
            => new(
                messageIdCandidates,
                isHeaderMessageId: !string.IsNullOrEmpty(MailContentHelper.NormalizeMessageId(message.InternetMessageId)),
                message.Subject,
                StoredSentDate(message));

        /// <summary>
        /// SentDateTime in display timezone, or null. Converts the offset, not
        /// SentDateTime.DateTime, which would be returned unconverted.
        /// </summary>
        private DateTime? StoredSentDate(Message message)
            => message.SentDateTime.HasValue
                ? _dateTimeHelper.ConvertToDisplayTimeZone(message.SentDateTime.Value)
                : null;

        /// <summary>The stored SentDate: <see cref="StoredSentDate"/>, or now if missing.</summary>
        private DateTime StoredSentDateOrNow(Message message)
            => StoredSentDate(message) ?? _dateTimeHelper.ConvertToDisplayTimeZone(DateTime.UtcNow);

        /// <summary>
        /// Builds an ArchivedEmail entity from a Graph message, including attachments
        /// </summary>
        private async Task<(ArchivedEmail Email, RawMessageCapture? RawCapture)> BuildArchivedEmailAsync(
            GraphServiceClient graphClient,
            MailAccount account,
            Message message,
            string messageId,
            bool isOutgoing,
            string folderName)
        {
            RawMessageCapture? rawCapture = null;

            var convertedSentDate = StoredSentDateOrNow(message);

            var subject = MailContentHelper.CleanText(message.Subject ?? "(No Subject)");
            var from = MailContentHelper.CleanText(message.From?.EmailAddress?.Address ?? string.Empty);
            var to = MailContentHelper.CleanText(string.Join(", ", message.ToRecipients?.Select(r => r.EmailAddress?.Address) ?? new List<string>()));
            var cc = MailContentHelper.CleanText(string.Join(", ", message.CcRecipients?.Select(r => r.EmailAddress?.Address) ?? new List<string>()));
            var bcc = MailContentHelper.CleanText(string.Join(", ", message.BccRecipients?.Select(r => r.EmailAddress?.Address) ?? new List<string>()));

            // Extract display names for faithful restore/export
            var fromDisplayName = MailContentHelper.CleanText(message.From?.EmailAddress?.Name ?? string.Empty);
            var toDisplayNames = MailContentHelper.CleanText(string.Join(", ",
                message.ToRecipients?.Select(r => r.EmailAddress?.Name)
                        .Where(n => !string.IsNullOrEmpty(n)) ?? Enumerable.Empty<string>()));
            var ccDisplayNames = MailContentHelper.CleanText(string.Join(", ",
                message.CcRecipients?.Select(r => r.EmailAddress?.Name)
                        .Where(n => !string.IsNullOrEmpty(n)) ?? Enumerable.Empty<string>()));
            var bccDisplayNames = MailContentHelper.CleanText(string.Join(", ",
                message.BccRecipients?.Select(r => r.EmailAddress?.Name)
                        .Where(n => !string.IsNullOrEmpty(n)) ?? Enumerable.Empty<string>()));

            var (body, htmlBody) = ExtractBody(message);
            var originalTextBody = message.Body?.ContentType == BodyType.Text ? message.Body?.Content : (message.BodyPreview ?? "");
            var originalHtmlBody = message.Body?.ContentType == BodyType.Html ? message.Body?.Content : null;

            var hasNullBytesInText = !string.IsNullOrEmpty(originalTextBody) && originalTextBody.Contains('\0');
            var hasNullBytesInHtml = !string.IsNullOrEmpty(originalHtmlBody) && originalHtmlBody.Contains('\0');

            var cleanMessageId = MailContentHelper.CleanText(messageId);
            var cleanFolderName = MailContentHelper.CleanText(folderName);

            // Truncate individual fields for tsvector safety
            subject = MailContentHelper.TruncateFieldForTsvector(subject, 50_000);
            from = MailContentHelper.TruncateFieldForTsvector(from, 10_000);
            to = MailContentHelper.TruncateFieldForTsvector(to, 50_000);
            cc = MailContentHelper.TruncateFieldForTsvector(cc, 50_000);
            bcc = MailContentHelper.TruncateFieldForTsvector(bcc, 50_000);

            fromDisplayName = MailContentHelper.TruncateFieldForTsvector(fromDisplayName, 50_000);
            toDisplayNames = MailContentHelper.TruncateFieldForTsvector(toDisplayNames, 50_000);
            ccDisplayNames = MailContentHelper.TruncateFieldForTsvector(ccDisplayNames, 50_000);
            bccDisplayNames = MailContentHelper.TruncateFieldForTsvector(bccDisplayNames, 50_000);

            // Final safety check: ensure total tsvector size doesn't exceed limit
            var totalTsvectorSize = Encoding.UTF8.GetByteCount(subject) +
                                   Encoding.UTF8.GetByteCount(body) +
                                   Encoding.UTF8.GetByteCount(from) +
                                   Encoding.UTF8.GetByteCount(to) +
                                   Encoding.UTF8.GetByteCount(cc) +
                                   Encoding.UTF8.GetByteCount(bcc);

            const int maxTsvectorSize = 900_000;
            if (totalTsvectorSize > maxTsvectorSize)
            {
                _logger.LogWarning("Email fields exceed tsvector limit ({TotalSize} > {MaxSize}), truncating body further",
                    totalTsvectorSize, maxTsvectorSize);

                var otherFieldsSize = totalTsvectorSize - Encoding.UTF8.GetByteCount(body);
                var maxBodySize = maxTsvectorSize - otherFieldsSize - 10_000;

                if (maxBodySize > 0 && Encoding.UTF8.GetByteCount(body) > maxBodySize)
                {
                    body = MailContentHelper.TruncateTextForStorage(body, maxBodySize);
                }
                else if (maxBodySize <= 0)
                {
                    _logger.LogError("Other email fields alone exceed tsvector limit, body will be saved as attachment only");
                    body = "[Body too large - saved as attachment]";
                }
            }

            body = MailContentHelper.SanitizeLongTokens(body);

            // Determine if the email is outgoing
            bool isOutgoingEmail = !string.IsNullOrEmpty(from) &&
                                  !string.IsNullOrEmpty(account.EmailAddress) &&
                                  from.Equals(account.EmailAddress, StringComparison.OrdinalIgnoreCase);

            var archivedEmail = new ArchivedEmail
            {
                MailAccountId = account.Id,
                MessageId = cleanMessageId,
                Subject = subject,
                From = from,
                To = to,
                Cc = cc,
                Bcc = bcc,
                FromDisplayName = string.IsNullOrEmpty(fromDisplayName) ? null : fromDisplayName,
                ToDisplayNames = string.IsNullOrEmpty(toDisplayNames) ? null : toDisplayNames,
                CcDisplayNames = string.IsNullOrEmpty(ccDisplayNames) ? null : ccDisplayNames,
                BccDisplayNames = string.IsNullOrEmpty(bccDisplayNames) ? null : bccDisplayNames,
                SentDate = convertedSentDate,
                ReceivedDate = DateTime.UtcNow,
                IsOutgoing = isOutgoingEmail || isOutgoing,
                HasAttachments = false, // Set after attachment loading
                Body = body ?? string.Empty,
                HtmlBody = htmlBody,
                BodyUntruncatedText = null,
                BodyUntruncatedHtml = null,
                OriginalBodyText = (hasNullBytesInText || (!string.IsNullOrEmpty(originalTextBody) && originalTextBody != body))
                    ? Encoding.UTF8.GetBytes(originalTextBody!)
                    : null,
                OriginalBodyHtml = (hasNullBytesInHtml || (!string.IsNullOrEmpty(originalHtmlBody) && originalHtmlBody != htmlBody))
                    ? Encoding.UTF8.GetBytes(originalHtmlBody!)
                    : null,
                FolderName = cleanFolderName,
                Attachments = new List<EmailAttachment>(),
                RawHeaders = ExtractGraphRawHeaders(message)
            };

            // Load attachments before hash calculation
            await LoadAttachmentsAsync(graphClient, account.EmailAddress, message.Id ?? throw new InvalidOperationException("Graph message has no id."), archivedEmail);

            archivedEmail.HasAttachments = archivedEmail.Attachments != null && archivedEmail.Attachments.Count > 0;

            if (_rawMessageOptions.Enabled && _rawMessageOptions.IncludeGraph)
            {
                rawCapture = await LoadRawMessageAsync(graphClient, account.EmailAddress, message.Id);
            }

            // Outlook/M365 meeting invitations: Graph exposes the iCalendar payload as a
            // FileAttachment with ContentType "text/calendar" (or a .ics file name) but does
            // not populate the message body with the event details. When the body is empty,
            // synthesise a readable summary from the .ics attachment so the archived email is
            // not displayed without any content.
            if (string.IsNullOrEmpty(archivedEmail.Body) && archivedEmail.Attachments != null)
            {
                var icsAttachment = archivedEmail.Attachments.FirstOrDefault(a =>
                    (a.ContentType != null && a.ContentType.StartsWith("text/calendar", StringComparison.OrdinalIgnoreCase))
                    || (a.FileName != null && a.FileName.EndsWith(".ics", StringComparison.OrdinalIgnoreCase)));

                if (icsAttachment?.Content != null)
                {
                    try
                    {
                        var icsContent = Encoding.UTF8.GetString(icsAttachment.Content);
                        var summary = CalendarContentHelper.ParseICalSummary(icsContent);
                        if (!string.IsNullOrEmpty(summary))
                        {
                            archivedEmail.Body = summary;
                            archivedEmail.OriginalBodyText = Encoding.UTF8.GetBytes(summary);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to parse iCalendar attachment for Graph message {MessageId}", messageId);
                    }
                }
            }

            return (archivedEmail, rawCapture);
        }

        /// <summary>
        /// Extracts the text and HTML body from a Graph message, applying cleaning and truncation.
        /// </summary>
        private static (string body, string htmlBody) ExtractBody(Message message)
        {
            var body = string.Empty;
            var htmlBody = string.Empty;

            if (message.Body?.Content != null)
            {
                if (message.Body.ContentType == BodyType.Html)
                {
                    var cleanedHtmlBody = MailContentHelper.CleanText(message.Body.Content);

                    if (Encoding.UTF8.GetByteCount(cleanedHtmlBody) > 1_000_000)
                    {
                        htmlBody = MailContentHelper.CleanHtmlForStorage(cleanedHtmlBody);
                    }
                    else
                    {
                        htmlBody = cleanedHtmlBody;
                    }

                    var bodyPreview = MailContentHelper.CleanText(message.BodyPreview ?? "");
                    if (Encoding.UTF8.GetByteCount(bodyPreview) > 500_000)
                    {
                        body = MailContentHelper.TruncateTextForStorage(bodyPreview, 500_000);
                    }
                    else
                    {
                        body = bodyPreview;
                    }
                }
                else
                {
                    var cleanedTextBody = MailContentHelper.CleanText(message.Body.Content);
                    if (Encoding.UTF8.GetByteCount(cleanedTextBody) > 500_000)
                    {
                        body = MailContentHelper.TruncateTextForStorage(cleanedTextBody, 500_000);
                    }
                    else
                    {
                        body = cleanedTextBody;
                    }
                }
            }
            else if (!string.IsNullOrEmpty(message.BodyPreview))
            {
                var bodyPreview = MailContentHelper.CleanText(message.BodyPreview);
                if (Encoding.UTF8.GetByteCount(bodyPreview) > 500_000)
                {
                    body = MailContentHelper.TruncateTextForStorage(bodyPreview, 500_000);
                }
                else
                {
                    body = bodyPreview;
                }
            }

            return (body, htmlBody);
        }

        /// <summary>
        /// Extracts raw internet headers from a Graph message in the same "Name: Value\r\n"
        /// line-per-header format used by the IMAP path (EmailCoreService.ExtractRawHeaders),
        /// so downstream consumers see an identical shape regardless of provider.
        /// Graph returns these only when "internetMessageHeaders" is explicitly $select-ed.
        /// </summary>
        private string? ExtractGraphRawHeaders(Message message)
        {
            try
            {
                if (message.InternetMessageHeaders == null || message.InternetMessageHeaders.Count == 0)
                {
                    return null;
                }

                var headersBuilder = new StringBuilder();
                foreach (var header in message.InternetMessageHeaders)
                {
                    if (header == null || string.IsNullOrEmpty(header.Name))
                    {
                        continue;
                    }
                    headersBuilder.AppendLine($"{header.Name}: {header.Value}");
                }

                var rawHeaders = headersBuilder.ToString();
                if (string.IsNullOrEmpty(rawHeaders))
                {
                    return null;
                }

                const int maxHeaderSize = 100_000;
                if (rawHeaders.Length > maxHeaderSize)
                {
                    _logger.LogWarning("Graph raw headers exceed {MaxSize} bytes, truncating", maxHeaderSize);
                    rawHeaders = rawHeaders.Substring(0, maxHeaderSize) + "\r\n[... Headers truncated due to size ...]";
                }

                _logger.LogDebug("Extracted {Count} raw headers ({Size} bytes) from Graph email",
                    message.InternetMessageHeaders.Count, rawHeaders.Length);

                return rawHeaders;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to extract raw headers from Graph email: {Message}", ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Loads all file attachments for a Graph message and adds them to the archived email.
        /// </summary>
        private async Task LoadAttachmentsAsync(
            GraphServiceClient graphClient,
            string userPrincipalName,
            string messageId,
            ArchivedEmail archivedEmail)
        {
            try
            {
                _logger.LogDebug("Loading attachments for Graph API message {MessageId} before hash calculation", messageId);

                var attachmentsResponse = await graphClient.Users[userPrincipalName].Messages[messageId].Attachments.GetAsync();

                if (attachmentsResponse?.Value != null)
                {
                    _logger.LogDebug("Found {Count} attachments for message {MessageId}", attachmentsResponse.Value.Count, messageId);

                    foreach (var attachment in attachmentsResponse.Value)
                    {
                        try
                        {
                            if (attachment is FileAttachment fileAttachment && fileAttachment.ContentBytes != null)
                            {
                                var cleanFileName = MailContentHelper.CleanText(fileAttachment.Name ?? "attachment");
                                var contentType = MailContentHelper.CleanText(fileAttachment.ContentType ?? "application/octet-stream");

                                var contentId = !string.IsNullOrEmpty(fileAttachment.ContentId)
                                    ? fileAttachment.ContentId.Trim().Trim('<', '>')
                                    : null;

                                bool isInlineContent = MailContentHelper.IsGraphInlineContent(
                                    fileAttachment.ContentId, fileAttachment.ContentType, fileAttachment.Name);

                                if (isInlineContent && (string.IsNullOrEmpty(cleanFileName) || cleanFileName == "attachment"))
                                {
                                    var extension = MailContentHelper.GetExtensionFromContentType(contentType);
                                    if (!string.IsNullOrEmpty(contentId))
                                    {
                                        var cidPart = contentId.Trim('<', '>').Split('@')[0];
                                        cleanFileName = $"inline_{cidPart}{extension}";
                                    }
                                    else
                                    {
                                        cleanFileName = $"inline_image_{Guid.NewGuid().ToString("N")[..8]}{extension}";
                                    }
                                }

                                var emailAttachment = new EmailAttachment
                                {
                                    FileName = cleanFileName,
                                    ContentType = contentType,
                                    Content = fileAttachment.ContentBytes,
                                    Size = fileAttachment.ContentBytes.Length,
                                    ContentId = contentId
                                };

                                archivedEmail.Attachments!.Add(emailAttachment);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Failed to process Graph API attachment: {AttachmentName}", attachment.Name);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load attachments for Graph API message {MessageId} before hash calculation", messageId);
            }
        }

        /// <summary>
        /// Loads the MIME content of a Graph message (GET /messages/{id}/$value). Returns null
        /// on failure: the email is still archived, just without its original.
        /// </summary>
        private async Task<RawMessageCapture?> LoadRawMessageAsync(
            GraphServiceClient graphClient,
            string userPrincipalName,
            string messageId)
        {
            try
            {
                await using var mimeStream = await graphClient.Users[userPrincipalName].Messages[messageId].Content.GetAsync();
                if (mimeStream == null)
                {
                    return null;
                }

                using var buffered = new MemoryStream();
                await mimeStream.CopyToAsync(buffered);
                return new RawMessageCapture(buffered.ToArray(), RawMessageSource.Graph);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load MIME content for Graph API message {MessageId}; archiving without original", messageId);
                return null;
            }
        }

        /// <summary>
        /// Releases large payload references to mitigate Large Object Heap fragmentation.
        /// </summary>
        private static void ReleaseLargePayloads(ArchivedEmail archivedEmail)
        {
            if (archivedEmail.Attachments != null)
            {
                foreach (var att in archivedEmail.Attachments)
                {
                    att.Content = null!;
                }
                archivedEmail.Attachments = null!;
            }
            archivedEmail.Body = null!;
            archivedEmail.HtmlBody = null!;
            archivedEmail.OriginalBodyText = null;
            archivedEmail.OriginalBodyHtml = null;
            archivedEmail.RawMessage = null;
            archivedEmail.BodyUntruncatedText = null;
            archivedEmail.BodyUntruncatedHtml = null;
        }
    }
}