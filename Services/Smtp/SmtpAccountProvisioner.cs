using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using MailArchiver.Data;
using MailArchiver.Models;
using Microsoft.EntityFrameworkCore;

namespace MailArchiver.Services.Smtp
{
    /// <summary>
    /// Finds or creates the archive account for an auto-provisioned recipient. There is no
    /// unique index on <see cref="MailAccount.EmailAddress"/>, so two concurrent deliveries to
    /// a new address could create two accounts. The lookup and insert are serialized per
    /// address with a PostgreSQL transaction-scoped advisory lock.
    /// </summary>
    public sealed class SmtpAccountProvisioner
    {
        private readonly MailArchiverDbContext _db;
        private readonly ILogger<SmtpAccountProvisioner> _logger;

        public SmtpAccountProvisioner(MailArchiverDbContext db, ILogger<SmtpAccountProvisioner> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>
        /// Returns the account with the given normalized address, or null. Creates nothing, so it
        /// is safe for recipients taken from message headers.
        /// </summary>
        public Task<MailAccount?> FindExistingAsync(string normalizedAddress, CancellationToken cancellationToken)
            => _db.MailAccounts
                .Where(a => a.EmailAddress.ToLower() == normalizedAddress)
                .OrderBy(a => a.Id)
                .FirstOrDefaultAsync(cancellationToken);

        public async Task<MailAccount> GetOrCreateAsync(
            string normalizedAddress, int? ownerUserId, CancellationToken cancellationToken)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var lockKey = ComputeLockKey(normalizedAddress);
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({lockKey})", cancellationToken);

            var existing = await FindExistingAsync(normalizedAddress, cancellationToken);

            if (existing != null)
            {
                await transaction.CommitAsync(cancellationToken);
                return existing;
            }

            var account = new MailAccount
            {
                Name = normalizedAddress,
                EmailAddress = normalizedAddress,
                Provider = ProviderType.IMPORT,
                IsEnabled = true,
                UseSSL = false,
                LastSync = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                ExcludedFolders = string.Empty
            };

            _db.MailAccounts.Add(account);
            await _db.SaveChangesAsync(cancellationToken);

            if (ownerUserId.HasValue
                && await _db.Users.AnyAsync(u => u.Id == ownerUserId.Value, cancellationToken))
            {
                _db.UserMailAccounts.Add(new UserMailAccount
                {
                    UserId = ownerUserId.Value,
                    MailAccountId = account.Id
                });
                await _db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("Auto-provisioned archive account for {Address}", normalizedAddress);
            return account;
        }

        private static long ComputeLockKey(string address)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes("smtp-ingest:" + address));
            return BinaryPrimitives.ReadInt64LittleEndian(hash);
        }
    }
}
