using MailArchiver.Data;
using MailArchiver.Models;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace MailArchiver.Services.Smtp
{
    /// <summary>
    /// Maps SMTP recipients to archive accounts using the <see cref="SmtpRecipientMapping"/>
    /// rules. Exact address rules win over domain rules. HeaderRouting expands the recipients
    /// from the message headers and resolves every candidate again; an AutoProvision rule then
    /// only reuses an existing account, because header addresses are supplied by the sender.
    /// </summary>
    public sealed class SmtpRecipientResolver
    {
        private static readonly string[] EnvelopeHeaderNames =
        {
            "Delivered-To", "X-Original-To", "X-Envelope-To", "Envelope-To", "X-Rcpt-To"
        };

        private readonly MailArchiverDbContext _db;
        private readonly SmtpAccountProvisioner _provisioner;
        private readonly ILogger<SmtpRecipientResolver> _logger;

        public SmtpRecipientResolver(
            MailArchiverDbContext db,
            SmtpAccountProvisioner provisioner,
            ILogger<SmtpRecipientResolver> logger)
        {
            _db = db;
            _provisioner = provisioner;
            _logger = logger;
        }

        public async Task<IReadOnlyList<MailAccount>> ResolveAsync(
            IReadOnlyList<string> envelopeRecipients,
            MimeMessage message,
            CancellationToken cancellationToken)
        {
            var recipients = envelopeRecipients
                .Select(SmtpAddressNormalizer.Normalize)
                .Where(a => a != null)
                .Select(a => a!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (recipients.Count == 0)
            {
                return Array.Empty<MailAccount>();
            }

            var mappings = await _db.SmtpRecipientMappings
                .AsNoTracking()
                .Where(m => m.IsEnabled)
                .ToListAsync(cancellationToken);

            var accountIds = mappings
                .Where(m => m.MailAccountId.HasValue)
                .Select(m => m.MailAccountId!.Value)
                .Distinct()
                .ToList();

            var accountsById = await _db.MailAccounts
                .AsNoTracking()
                .Where(a => accountIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, cancellationToken);

            var results = new Dictionary<int, MailAccount>();
            foreach (var recipient in recipients)
            {
                await ResolveAddressAsync(
                    recipient, mappings, accountsById, message, results,
                    allowHeaderRouting: true, cancellationToken);
            }

            return results.Values.ToList();
        }

        private async Task<bool> ResolveAddressAsync(
            string address,
            IReadOnlyList<SmtpRecipientMapping> mappings,
            IReadOnlyDictionary<int, MailAccount> accountsById,
            MimeMessage message,
            Dictionary<int, MailAccount> results,
            bool allowHeaderRouting,
            CancellationToken cancellationToken)
        {
            var mapping = FindExact(mappings, address) ?? FindDomain(mappings, address);
            if (mapping == null)
            {
                _logger.LogDebug("SMTP ingest: no mapping for recipient {Address}", address);
                return false;
            }

            switch (mapping.Kind)
            {
                case SmtpMappingKind.Account:
                    if (mapping.MailAccountId is int accountId
                        && accountsById.TryGetValue(accountId, out var account))
                    {
                        results[account.Id] = account;
                        return true;
                    }
                    return false;

                case SmtpMappingKind.AutoProvision:
                    if (!allowHeaderRouting)
                    {
                        // A header candidate is supplied by the sender: deliver to the account
                        // if it exists already, but never create one for a header address.
                        var existingAccount = await _provisioner.FindExistingAsync(address, cancellationToken);
                        if (existingAccount == null)
                        {
                            return false;
                        }

                        results[existingAccount.Id] = existingAccount;
                        return true;
                    }

                    var provisioned = await _provisioner.GetOrCreateAsync(
                        address, mapping.OwnerUserId, cancellationToken);
                    results[provisioned.Id] = provisioned;
                    return true;

                case SmtpMappingKind.HeaderRouting:
                    if (!allowHeaderRouting)
                    {
                        return false;
                    }

                    var resolved = false;
                    foreach (var candidate in CollectHeaderCandidates(message))
                    {
                        if (await ResolveAddressAsync(
                                candidate, mappings, accountsById, message, results,
                                allowHeaderRouting: false, cancellationToken))
                        {
                            resolved = true;
                        }
                    }

                    if (!resolved
                        && mapping.MailAccountId is int fallbackId
                        && accountsById.TryGetValue(fallbackId, out var fallback))
                    {
                        results[fallback.Id] = fallback;
                        return true;
                    }

                    return resolved;
            }

            return false;
        }

        private static SmtpRecipientMapping? FindExact(
            IReadOnlyList<SmtpRecipientMapping> mappings, string address)
            => mappings.FirstOrDefault(m =>
                string.Equals(m.Pattern, address, StringComparison.OrdinalIgnoreCase));

        private static SmtpRecipientMapping? FindDomain(
            IReadOnlyList<SmtpRecipientMapping> mappings, string address)
        {
            var at = address.LastIndexOf('@');
            if (at <= 0 || at == address.Length - 1)
            {
                return null;
            }

            var domainPattern = "@" + address[(at + 1)..];
            return mappings.FirstOrDefault(m =>
                string.Equals(m.Pattern, domainPattern, StringComparison.OrdinalIgnoreCase));
        }

        private IEnumerable<string> CollectHeaderCandidates(MimeMessage message)
        {
            var candidates = new List<string>();

            void AddAddress(string? address)
            {
                var normalized = SmtpAddressNormalizer.Normalize(address);
                if (normalized != null)
                {
                    candidates.Add(normalized);
                }
            }

            foreach (var mailbox in message.To.Mailboxes)
            {
                AddAddress(mailbox.Address);
            }

            foreach (var mailbox in message.Cc.Mailboxes)
            {
                AddAddress(mailbox.Address);
            }

            foreach (var mailbox in message.Bcc.Mailboxes)
            {
                AddAddress(mailbox.Address);
            }

            foreach (var header in message.Headers)
            {
                if (!EnvelopeHeaderNames.Contains(header.Field, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (InternetAddressList.TryParse(header.Value, out var list))
                {
                    foreach (var mailbox in list.Mailboxes)
                    {
                        AddAddress(mailbox.Address);
                    }
                }
                else
                {
                    AddAddress(header.Value);
                }
            }

            return candidates.Distinct(StringComparer.OrdinalIgnoreCase);
        }
    }
}
