using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Shared;
using MailArchiver.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Kiota.Abstractions;
using System.Text;

namespace MailArchiver.Services.Providers.Graph
{
    /// <summary>
    /// Restores archived emails back to a Microsoft Graph (M365) mailbox, including
    /// attachment restoration, inline image processing, and folder hierarchy resolution.
    /// </summary>
    public class GraphMailRestorer
    {
        private readonly GraphAuthClientFactory _authFactory;
        private readonly IGraphFolderService _folderService;
        private readonly MailArchiverDbContext _context;
        private readonly ILogger<GraphMailRestorer> _logger;
        private readonly DateTimeHelper _dateTimeHelper;
        private readonly IRawMessageStore? _rawMessageStore;

        public GraphMailRestorer(
            GraphAuthClientFactory authFactory,
            IGraphFolderService folderService,
            MailArchiverDbContext context,
            ILogger<GraphMailRestorer> logger,
            DateTimeHelper dateTimeHelper,
            IRawMessageStore? rawMessageStore = null)
        {
            _authFactory = authFactory;
            _folderService = folderService;
            _context = context;
            _logger = logger;
            _dateTimeHelper = dateTimeHelper;
            _rawMessageStore = rawMessageStore;
        }

        /// <summary>
        /// Restores a single archived email to a specific folder in the target M365 mailbox.
        /// </summary>
        public async Task<bool> RestoreEmailToFolderAsync(
            ArchivedEmail email,
            MailAccount targetAccount,
            string folderName,
            bool preserveFolderStructure = false)
        {
            _logger.LogInformation("RestoreEmailToFolderAsync via Graph API called for email {EmailId} to folder {FolderName}, preserveFolderStructure={Preserve}",
                email.Id, folderName, preserveFolderStructure);

            var graphClient = _authFactory.CreateGraphClient(targetAccount);
            var folders = await _folderService.GetAllMailFoldersAsync(graphClient, targetAccount.EmailAddress);

            return await RestoreEmailToFolderInternalAsync(email, targetAccount, folderName, preserveFolderStructure, graphClient, folders);
        }

        /// <summary>
        /// Internal implementation that accepts pre-fetched folders and Graph client to avoid
        /// redundant API calls when restoring many emails in a batch.
        /// </summary>
        private async Task<bool> RestoreEmailToFolderInternalAsync(
            ArchivedEmail email,
            MailAccount targetAccount,
            string folderName,
            bool preserveFolderStructure,
            GraphServiceClient graphClient,
            List<MailFolder> folders)
        {
            try
            {
                // Determine the desired full target path
                string targetFolderPath;
                if (preserveFolderStructure)
                {
                    var originalFolderName = email.FolderName ?? "INBOX";
                    targetFolderPath = string.IsNullOrWhiteSpace(folderName)
                        ? originalFolderName
                        : $"{folderName.Trim().TrimEnd('/', '\\')}/{originalFolderName.Trim().TrimStart('/', '\\')}";

                    _logger.LogInformation("Preserving folder structure: original folder '{OriginalFolder}' -> target '{TargetPath}'",
                        originalFolderName, targetFolderPath);
                }
                else
                {
                    targetFolderPath = folderName;
                }

                // Resolve / create the folder hierarchy
                MailFolder? targetFolder = await _folderService.EnsureFolderPathAsync(
                    graphClient,
                    targetAccount.EmailAddress,
                    targetFolderPath,
                    folders,
                    createIfMissing: preserveFolderStructure);

                if (targetFolder == null && preserveFolderStructure)
                {
                    _logger.LogWarning("Could not create folder structure for {TargetPath}, falling back to base folder {FolderName}",
                        targetFolderPath, folderName);
                    targetFolder = await _folderService.EnsureFolderPathAsync(
                        graphClient,
                        targetAccount.EmailAddress,
                        folderName,
                        folders,
                        createIfMissing: true);
                }

                if (targetFolder == null)
                {
                    targetFolder = await _folderService.GetWellKnownInboxAsync(graphClient, targetAccount.EmailAddress, folders);
                    if (targetFolder == null)
                    {
                        _logger.LogError("Could not find target folder {FolderName} or Inbox for account {AccountName}",
                            targetFolderPath, targetAccount.Name);
                        return false;
                    }
                    _logger.LogWarning("Target folder {FolderName} not found, using Inbox instead", targetFolderPath);
                }

                // A stored original is appended as-is when one exists, the same cascade the
                // single-email export and the IMAP restore use: it carries the headers and the
                // MIME structure that arrived, which a rebuild from the archived fields cannot
                // reproduce. ReadAsync throws RawMessageIntegrityException when the bytes no
                // longer match their checksum; the outer catch then fails this email instead of
                // silently replacing the original with a reconstruction.
                var original = _rawMessageStore == null ? null : await _rawMessageStore.ReadAsync(email.Id);
                if (original != null &&
                    await TryCreateFromMimeAsync(graphClient, targetAccount, targetFolder, email, original))
                {
                    return true;
                }

                // Process the HTML body to ensure inline images are properly referenced
                var processedHtmlBody = email.HtmlBody;
                if (!string.IsNullOrEmpty(email.HtmlBody) && email.Attachments != null && email.Attachments.Any(a => !string.IsNullOrEmpty(a.ContentId)))
                {
                    processedHtmlBody = MailContentHelper.ProcessHtmlBodyForInlineImages(email.HtmlBody, email.Attachments);
                }

                // Create the message to restore.
                // Normalize the stored Message-ID (legacy Graph rows may carry surrounding
                // angle brackets) and re-emit it in the bracketed RFC 2822 form that Exchange
                // itself generates, so a restored message roundtrips to the same canonical id.
                var restorableMessageId = MailContentHelper.ToRestorableMessageId(email.MessageId);
                var internetMessageId = string.IsNullOrEmpty(restorableMessageId) ? null : "<" + restorableMessageId + ">";

                var message = new Message
                {
                    Subject = email.Subject ?? "(No Subject)",
                    Body = new ItemBody
                    {
                        ContentType = !string.IsNullOrEmpty(processedHtmlBody) ? BodyType.Html : BodyType.Text,
                        Content = !string.IsNullOrEmpty(processedHtmlBody) ? processedHtmlBody : (email.Body ?? "(No Content)")
                    },
                    From = new Recipient
                    {
                        EmailAddress = new Microsoft.Graph.Models.EmailAddress
                        {
                            Address = email.From ?? "unknown@unknown.com",
                            Name = !string.IsNullOrEmpty(email.FromDisplayName) ? email.FromDisplayName : (email.From ?? "Unknown Sender")
                        }
                    },
                    ToRecipients = ParseEmailAddressesWithDisplayNames(email.To, email.ToDisplayNames),
                    CcRecipients = ParseEmailAddressesWithDisplayNames(email.Cc, email.CcDisplayNames),
                    BccRecipients = ParseEmailAddressesWithDisplayNames(email.Bcc, email.BccDisplayNames),
                    SentDateTime = email.SentDate,
                    ReceivedDateTime = email.SentDate,
                    InternetMessageId = internetMessageId,
                    IsRead = false,
                    Importance = Importance.Normal,
                    InferenceClassification = InferenceClassificationType.Focused,
                    SingleValueExtendedProperties = new List<SingleValueLegacyExtendedProperty>
                    {
                        new SingleValueLegacyExtendedProperty
                        {
                            Id = "Integer 0x0E07", // PidTagMessageFlags
                            Value = "1" // Mark as not a draft (MSGFLAG_READ)
                        },
                        new SingleValueLegacyExtendedProperty
                        {
                            Id = "SystemTime 0x0039", // PidTagClientSubmitTime -> SentDateTime
                            Value = NormalizeToUtcIso8601(email.SentDate)
                        },
                        new SingleValueLegacyExtendedProperty
                        {
                            Id = "SystemTime 0x0E06", // PidTagMessageDeliveryTime
                            Value = NormalizeToUtcIso8601(email.SentDate)
                        }
                    }
                };

                _logger.LogDebug("Creating message with Subject: {Subject}, From: {From}, To: {To}, Body length: {BodyLength}",
                    message.Subject, message.From?.EmailAddress?.Address,
                    string.Join(", ", message.ToRecipients?.Select(r => r.EmailAddress?.Address) ?? new List<string>()),
                    message.Body?.Content?.Length ?? 0);

                var createdMessage = await graphClient.Users[targetAccount.EmailAddress].MailFolders[targetFolder.Id].Messages.PostAsync(message);

                if (createdMessage != null)
                {
                    _logger.LogInformation("Message created successfully with ID: {MessageId}", createdMessage.Id);

                    if (email.Attachments != null && email.Attachments.Any())
                    {
                        await RestoreAttachmentsAsync(graphClient, email, targetAccount, createdMessage.Id ?? throw new InvalidOperationException("Created Graph message has no id."));
                    }

                    _logger.LogInformation("Successfully restored email {EmailId} to folder {FolderName} via Graph API.", 
                        email.Id, folderName);
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring email {EmailId} to folder {FolderName} via Graph API: {Message}",
                    email.Id, folderName, ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Creates the message in the target folder from the stored RFC 5322 bytes. Graph takes
        /// MIME on the same endpoint as the JSON form: <c>Content-Type: text/plain</c> with the
        /// base64 encoded message as the body. Headers, body, attachments and inline images all
        /// travel inside the MIME, so nothing is restored a second time.
        /// <para>
        /// Returns false when Graph rejects the request for a reason other than message
        /// integrity, so the caller can fall back to a rebuild from the archived fields. That
        /// keeps a restore working when, for example, the MIME exceeds a mailbox limit.
        /// </para>
        /// </summary>
        internal async Task<bool> TryCreateFromMimeAsync(
            GraphServiceClient graphClient,
            MailAccount targetAccount,
            MailFolder targetFolder,
            ArchivedEmail email,
            RawMessageContent original)
        {
            try
            {
                var request = graphClient.Users[targetAccount.EmailAddress]
                    .MailFolders[targetFolder.Id]
                    .Messages
                    .ToPostRequestInformation(new Message());

                // ToPostRequestInformation presets a JSON body. The MIME form needs the raw
                // payload and its own content type, so the preset headers are dropped first.
                request.Headers.Clear();

                var encoded = Convert.ToBase64String(original.Bytes);
                request.SetStreamContent(
                    new MemoryStream(Encoding.ASCII.GetBytes(encoded), writable: false),
                    "text/plain");

                var created = await graphClient.RequestAdapter.SendAsync(
                    request, Message.CreateFromDiscriminatorValue);

                if (created == null)
                {
                    _logger.LogWarning(
                        "Graph returned no message when restoring email {EmailId} from its stored original; " +
                        "rebuilding it from the archived fields instead", email.Id);
                    return false;
                }

                _logger.LogInformation(
                    "Restored email {EmailId} from its stored original (source {Source}, storage {Storage}), " +
                    "message id {MessageId}",
                    email.Id, original.Source, original.StorageType, created.Id);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Restoring email {EmailId} from its stored original failed; rebuilding it from the " +
                    "archived fields instead", email.Id);
                return false;
            }
        }

        /// <summary>
        /// Restores multiple emails with progress tracking.
        /// Fetches the folder hierarchy once and reuses it, avoiding redundant Graph API calls.
        /// </summary>
        public async Task<(int Successful, int Failed)> RestoreMultipleEmailsWithProgressAsync(
            List<int> emailIds,
            int targetAccountId,
            string folderName,
            bool preserveFolderStructure,
            Action<int, int, int> progressCallback,
            CancellationToken cancellationToken = default)
        {
            int successCount = 0;
            int failCount = 0;

            var targetAccount = await _context.MailAccounts.FindAsync(targetAccountId);
            if (targetAccount == null)
            {
                _logger.LogError("Target account with ID {AccountId} not found", targetAccountId);
                return (0, emailIds.Count);
            }

            // Pre-fetch Graph client and folders once for the entire batch
            var graphClient = _authFactory.CreateGraphClient(targetAccount);
            var folders = await _folderService.GetAllMailFoldersAsync(graphClient, targetAccount.EmailAddress);

            foreach (var emailId in emailIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    // MEMORY FIX: Restore only reads the entity – load without tracking so the
                    // change tracker does not accumulate emails and attachment byte arrays
                    // across the entire batch.
                    var email = await _context.ArchivedEmails
                        .AsNoTracking()
                        .Include(e => e.Attachments)
                            .ThenInclude(a => a.AttachmentContent)
                        .FirstOrDefaultAsync(e => e.Id == emailId, cancellationToken);

                    if (email == null)
                    {
                        _logger.LogWarning("Email with ID {EmailId} not found during batch restore", emailId);
                        failCount++;
                        continue;
                    }

                    var result = await RestoreEmailToFolderInternalAsync(email, targetAccount, folderName, preserveFolderStructure, graphClient, folders);
                    if (result)
                        successCount++;
                    else
                        failCount++;
                }
                catch (Exception ex)
                {
                    failCount++;
                    _logger.LogError(ex, "Error restoring email {EmailId} to account {AccountId}", emailId, targetAccountId);
                }

                progressCallback?.Invoke(successCount + failCount, successCount, failCount);
            }

            return (successCount, failCount);
        }

        /// <summary>
        /// Restores attachments for a newly created message.
        /// </summary>
        private async Task RestoreAttachmentsAsync(
            GraphServiceClient graphClient,
            ArchivedEmail email,
            MailAccount targetAccount,
            string messageId)
        {
            try
            {
                foreach (var attachment in email.Attachments!)
                {
                    try
                    {
                        var fileAttachment = new Microsoft.Graph.Models.FileAttachment
                        {
                            OdataType = "#microsoft.graph.fileAttachment",
                            Name = attachment.FileName,
                            ContentType = attachment.ContentType,
                            ContentBytes = attachment.Content
                        };

                        if (!string.IsNullOrEmpty(attachment.ContentId))
                        {
                            var contentId = attachment.ContentId;
                            if (contentId.StartsWith("<") && contentId.EndsWith(">"))
                            {
                                contentId = contentId.Trim('<', '>');
                            }
                            fileAttachment.ContentId = contentId;
                        }

                        await graphClient.Users[targetAccount.EmailAddress]
                            .Messages[messageId]
                            .Attachments
                            .PostAsync(fileAttachment);

                        _logger.LogInformation("Successfully restored attachment {AttachmentName} for email {EmailId}",
                            attachment.FileName, email.Id);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error restoring attachment {AttachmentName} for email {EmailId}",
                            attachment.FileName, email.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring attachments for email {EmailId}", email.Id);
            }
        }

        /// <summary>
        /// Parses a comma-separated string of email addresses into a list of Graph Recipients.
        /// </summary>
        private static List<Recipient> ParseEmailAddresses(string? emailAddresses)
        {
            var recipients = new List<Recipient>();

            if (string.IsNullOrEmpty(emailAddresses))
                return recipients;

            var addresses = emailAddresses.Split(',', StringSplitOptions.RemoveEmptyEntries);

            foreach (var address in addresses)
            {
                var cleanAddress = address.Trim();
                if (!string.IsNullOrEmpty(cleanAddress))
                {
                    recipients.Add(new Recipient
                    {
                        EmailAddress = new Microsoft.Graph.Models.EmailAddress
                        {
                            Address = cleanAddress,
                            Name = cleanAddress
                        }
                    });
                }
            }

            return recipients;
        }

        /// <summary>
        /// Parses a comma-separated string of email addresses into a list of Graph Recipients,
        /// applying the stored display names when the count matches the number of addresses.
        /// Falls back to ParseEmailAddresses behavior when display names are missing or mismatched.
        /// </summary>
        private static List<Recipient> ParseEmailAddressesWithDisplayNames(string? emailAddresses, string? displayNamesCsv)
        {
            var recipients = ParseEmailAddresses(emailAddresses);

            if (string.IsNullOrEmpty(displayNamesCsv) || recipients.Count == 0)
                return recipients;

            var names = displayNamesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries)
                                       .Select(s => s.Trim())
                                       .ToArray();

            if (names.Length != recipients.Count)
                return recipients;

            for (int i = 0; i < recipients.Count; i++)
            {
                if (!string.IsNullOrEmpty(names[i]))
                    recipients[i].EmailAddress!.Name = names[i];
            }

            return recipients;
        }
        private string NormalizeToUtcIso8601(DateTime value)
        {
            var utc = _dateTimeHelper.ConvertFromDisplayTimeZoneToUtc(value);
            return utc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}