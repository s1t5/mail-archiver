using MailArchiver.Data;
using MailArchiver.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmtpServer;
using SmtpServer.Mail;
using SmtpServer.Storage;

namespace MailArchiver.Services.Smtp
{
    /// <summary>
    /// Accepts every sender. Recipients are accepted unconditionally unless
    /// <see cref="SmtpIngestOptions.AcceptUnknownRecipients"/> is false, in which case a
    /// recipient without a matching mapping is rejected at RCPT with 550.
    /// </summary>
    public sealed class SmtpRecipientFilter : IMailboxFilter
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly SmtpIngestOptions _options;

        public SmtpRecipientFilter(
            IServiceScopeFactory scopeFactory,
            IOptions<SmtpIngestOptions> options)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
        }

        public Task<bool> CanAcceptFromAsync(
            ISessionContext context, IMailbox from, int size, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public async Task<bool> CanDeliverToAsync(
            ISessionContext context, IMailbox to, IMailbox from, CancellationToken cancellationToken)
        {
            if (_options.AcceptUnknownRecipients)
            {
                return true;
            }

            var address = SmtpAddressNormalizer.Normalize($"{to.User}@{to.Host}");
            if (address == null)
            {
                return false;
            }

            var at = address.LastIndexOf('@');
            if (at <= 0)
            {
                return false;
            }

            var domainPattern = "@" + address[(at + 1)..];
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
            return await db.SmtpRecipientMappings
                .AsNoTracking()
                .AnyAsync(m => m.IsEnabled && (m.Pattern == address || m.Pattern == domainPattern), cancellationToken);
        }
    }
}
