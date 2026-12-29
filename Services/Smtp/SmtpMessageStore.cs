using System.Buffers;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Core;
using MailArchiver.Services.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
using SmtpServer;
using SmtpServer.Mail;
using SmtpServer.Protocol;
using SmtpServer.Storage;

namespace MailArchiver.Services.Smtp
{
    /// <summary>
    /// Receives the DATA content of an SMTP transaction, resolves the target accounts and
    /// archives one copy per account through the same <see cref="EmailCoreService.ArchiveEmailAsync"/>
    /// path that IMAP and Graph use. Never sends outbound mail.
    /// </summary>
    public sealed class SmtpMessageStore : IMessageStore
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly SmtpIngestOptions _options;
        private readonly SmtpIngestStatus _status;
        private readonly ILogger<SmtpMessageStore> _logger;

        public SmtpMessageStore(
            IServiceScopeFactory scopeFactory,
            IOptions<SmtpIngestOptions> options,
            SmtpIngestStatus status,
            ILogger<SmtpMessageStore> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
            _status = status;
            _logger = logger;
        }

        public async Task<SmtpResponse> SaveAsync(
            ISessionContext context,
            IMessageTransaction transaction,
            ReadOnlySequence<byte> buffer,
            CancellationToken cancellationToken)
        {
            var bytes = buffer.ToArray();
            var envelopeFrom = FormatMailbox(transaction.From);
            var recipients = transaction.To
                .Select(FormatMailbox)
                .Where(a => a != null)
                .Select(a => a!)
                .ToList();
            var envelopeTo = string.Join(", ", recipients);

            MimeMessage message;
            try
            {
                message = await MimeMessage.LoadAsync(new MemoryStream(bytes), cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMTP ingest: could not parse message from {From} to {To}", envelopeFrom, envelopeTo);
                _status.Record(SmtpDeliveryResult.Failed);
                await RecordDeliveryAsync(envelopeFrom, envelopeTo, null, bytes.Length, null,
                    SmtpDeliveryResult.Failed, "Unparseable message", cancellationToken);
                return SmtpResponse.Ok;
            }

            IReadOnlyList<MailAccount> targets;
            try
            {
                using var resolveScope = _scopeFactory.CreateScope();
                var resolver = resolveScope.ServiceProvider.GetRequiredService<SmtpRecipientResolver>();
                targets = await resolver.ResolveAsync(recipients, message, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMTP ingest: recipient resolution failed for {To}", envelopeTo);
                return new SmtpResponse(SmtpReplyCode.Aborted, "4.3.0 Temporary failure");
            }

            if (targets.Count == 0)
            {
                _logger.LogWarning("SMTP ingest: no mapping for recipients {To}; message dropped", envelopeTo);
                _status.Record(SmtpDeliveryResult.Unmapped);
                await RecordDeliveryAsync(envelopeFrom, envelopeTo, message.MessageId, bytes.Length, null,
                    SmtpDeliveryResult.Unmapped, null, cancellationToken);
                return SmtpResponse.Ok;
            }

            foreach (var target in targets)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
                    var account = await db.MailAccounts
                        .AsNoTracking()
                        .FirstOrDefaultAsync(a => a.Id == target.Id, cancellationToken);
                    if (account == null)
                    {
                        continue;
                    }

                    var core = scope.ServiceProvider.GetRequiredService<EmailCoreService>();
                    var rawMessage = core.StoresRawMessages
                        ? new RawMessageCapture(bytes, RawMessageSource.Smtp)
                        : null;

                    // ArchiveEmailAsync also returns false when the email row was stored but
                    // its original was not; that case is reported as a new delivery, not as
                    // a duplicate.
                    var originalMissing = false;
                    var isNew = await core.ArchiveEmailAsync(
                        account, message, MailImporter.DetermineIfOutgoing(message, account, _options.DefaultFolder),
                        _options.DefaultFolder, rawMessage, () => originalMissing = true);
                    var result = isNew || originalMissing
                        ? SmtpDeliveryResult.Stored
                        : SmtpDeliveryResult.Duplicate;
                    _status.Record(result);
                    await RecordDeliveryAsync(envelopeFrom, envelopeTo, message.MessageId, bytes.Length,
                        account.Id, result, originalMissing ? OriginalPersistFailedDetail : null, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "SMTP ingest: storing message for account {AccountId} failed", target.Id);
                    _status.Record(SmtpDeliveryResult.Failed);
                    await RecordDeliveryAsync(envelopeFrom, envelopeTo, message.MessageId, bytes.Length,
                        target.Id, SmtpDeliveryResult.Failed, ex.Message, cancellationToken);
                    return new SmtpResponse(SmtpReplyCode.Aborted, "4.3.0 Temporary failure");
                }
            }

            return SmtpResponse.Ok;
        }

        private const string OriginalPersistFailedDetail =
            "Archived, but the original message could not be stored";

        private async Task RecordDeliveryAsync(
            string? envelopeFrom,
            string envelopeTo,
            string? messageId,
            long size,
            int? accountId,
            SmtpDeliveryResult result,
            string? detail,
            CancellationToken cancellationToken)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
                db.SmtpDeliveries.Add(new SmtpDelivery
                {
                    ReceivedAt = DateTime.UtcNow,
                    EnvelopeFrom = envelopeFrom,
                    EnvelopeTo = envelopeTo,
                    MessageId = messageId,
                    Size = size,
                    MailAccountId = accountId,
                    Result = result,
                    Detail = detail
                });
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SMTP ingest: could not write delivery log row");
            }
        }

        private static string? FormatMailbox(IMailbox? mailbox)
        {
            if (mailbox == null)
            {
                return null;
            }

            if (string.IsNullOrEmpty(mailbox.User) && string.IsNullOrEmpty(mailbox.Host))
            {
                return null;
            }

            return string.IsNullOrEmpty(mailbox.Host)
                ? mailbox.User
                : $"{mailbox.User}@{mailbox.Host}";
        }
    }
}
