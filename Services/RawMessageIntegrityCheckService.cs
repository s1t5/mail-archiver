using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MailArchiver.Services
{
    /// <summary>
    /// Periodically verifies every stored original message against the checksum recorded at
    /// archive time. The per-read check only covers messages that are actually opened; this
    /// service sweeps the whole archive, both storage backends included.
    /// <para>
    /// The pass is batched and restart-safe: the cursor over <c>RawMessages.ArchivedEmailId</c>
    /// and the counters of the pass in flight live in
    /// <c>mail_archiver."RawMessageIntegrityState"</c> (a single row), so an application
    /// restart simply continues where the previous run stopped. A completed pass is reset
    /// before the next interval, which makes every run a full sweep of the archive.
    /// </para>
    /// <para>
    /// Off by default (<c>RawMessages:IntegrityCheck:Enabled</c>). Mismatches, missing files and
    /// originals that cannot be read or decompressed are logged at error level with the email
    /// id and the reason; the pass summary carries the counts. A pass that fails as a whole
    /// keeps its checkpoint and is retried shortly after instead of after the interval.
    /// </para>
    /// </summary>
    public class RawMessageIntegrityCheckService : BackgroundService
    {
        private static readonly TimeSpan DelayBetweenBatches = TimeSpan.FromMilliseconds(200);

        /// <summary>
        /// Wait before a failed pass is tried again. A failed pass keeps its checkpoint, so
        /// it can resume right away; waiting for the full interval would turn a transient
        /// database error into a week without a check.
        /// </summary>
        private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IOptions<RawMessageOptions> _options;
        private readonly ILogger<RawMessageIntegrityCheckService> _logger;

        public RawMessageIntegrityCheckService(
            IServiceScopeFactory scopeFactory,
            IOptions<RawMessageOptions> options,
            ILogger<RawMessageIntegrityCheckService> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var check = _options.Value.IntegrityCheck;

            if (!check.Enabled)
            {
                _logger.LogInformation(
                    "Raw message integrity check is disabled (RawMessages:IntegrityCheck:Enabled=false)");
                return;
            }

            try
            {
                // Let startup and any pending storage migration finish first.
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, check.StartupDelaySeconds)), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            var interval = TimeSpan.FromHours(Math.Max(1, check.IntervalHours));
            var batchSize = Math.Max(1, check.BatchSize);

            while (!stoppingToken.IsCancellationRequested)
            {
                var failed = false;
                try
                {
                    await RunPassAsync(batchSize, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    failed = true;
                    _logger.LogError(ex,
                        "Raw message integrity check failed: {Message}. It resumes from the last " +
                        "checkpoint in {Minutes} minute(s).", ex.Message, RetryDelay.TotalMinutes);
                }

                // A failed pass resumes from its checkpoint soon; only a completed pass waits
                // for the configured interval.
                try
                {
                    await Task.Delay(failed ? RetryDelay : interval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Verifies the archive from the persisted checkpoint to the end and records the
        /// completion. An interrupted pass keeps its checkpoint and continues there on the
        /// next run; a completed pass is reset first, so every run sweeps the whole archive.
        /// </summary>
        internal async Task RunPassAsync(int batchSize, CancellationToken token)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<MailArchiverDbContext>();
            var store = scope.ServiceProvider.GetRequiredService<IRawMessageStore>();

            await EnsureStateRowAsync(context, token);
            var state = await LoadStateAsync(context, token);

            if (state.IsCompleted)
            {
                await ResetStateAsync(context, token);
                _logger.LogInformation("Raw message integrity check: starting a new pass over the archive");
                state = await LoadStateAsync(context, token);
            }
            else if (state.LastProcessedEmailId > 0)
            {
                _logger.LogInformation(
                    "Raw message integrity check: resuming at email {LastProcessedEmailId} " +
                    "({Verified} verified, {Mismatch} mismatch(es) so far)",
                    state.LastProcessedEmailId, state.VerifiedCount, state.MismatchCount);
            }

            var lastProcessed = state.LastProcessedEmailId;
            var verified = state.VerifiedCount;
            var mismatches = state.MismatchCount;

            while (!token.IsCancellationRequested)
            {
                // Only the ids of the batch are selected here; each row is loaded on its own
                // below, so the memory of a batch is one message rather than the whole batch
                // (the Postgres backend keeps the compressed bytes in the row itself).
                var ids = await context.RawMessages
                    .AsNoTracking()
                    .Where(r => r.ArchivedEmailId > lastProcessed)
                    .OrderBy(r => r.ArchivedEmailId)
                    .Select(r => r.ArchivedEmailId)
                    .Take(batchSize)
                    .ToListAsync(token);

                if (ids.Count == 0)
                {
                    await SaveStateAsync(context, lastProcessed, verified, mismatches, completed: true, token);
                    _logger.LogInformation(
                        "Raw message integrity check COMPLETED: {Verified} message(s) verified, " +
                        "{Mismatch} mismatch(es)", verified, mismatches);
                    return;
                }

                var checkedRows = 0;
                var failures = 0;
                foreach (var id in ids)
                {
                    var row = await context.RawMessages
                        .AsNoTracking()
                        .FirstOrDefaultAsync(r => r.ArchivedEmailId == id, token);

                    // Deleted between the selection of the ids and now: nothing left to check.
                    if (row == null)
                    {
                        continue;
                    }

                    checkedRows++;
                    var failure = await store.VerifyRowAsync(row, token);
                    if (failure != null)
                    {
                        failures++;
                        _logger.LogError(
                            "Raw message integrity check: email {EmailId}: {Reason}",
                            failure.EmailId, failure.Reason);
                    }
                }

                lastProcessed = ids[ids.Count - 1];
                verified += checkedRows - failures;
                mismatches += failures;

                // The checkpoint advances with every batch, so a restart in the middle of a
                // pass re-verifies only what this batch and the ones after it had not covered.
                // Saved with no cancellation token: a run cancelled between the verification
                // and this write must still leave its checkpoint behind.
                await SaveStateAsync(context, lastProcessed, verified, mismatches, completed: false, CancellationToken.None);

                if (ids.Count < batchSize)
                {
                    // The next iteration finds nothing left and completes the pass.
                    continue;
                }

                try
                {
                    await Task.Delay(DelayBetweenBatches, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private async Task EnsureStateRowAsync(MailArchiverDbContext context, CancellationToken token)
            => await context.Database.ExecuteSqlAsync(
                $@"INSERT INTO mail_archiver.""RawMessageIntegrityState""
                      (""Id"", ""LastProcessedEmailId"", ""VerifiedCount"", ""MismatchCount"", ""IsCompleted"", ""StartedAt"", ""UpdatedAt"")
                  VALUES (1, 0, 0, 0, false, now(), now())
                  ON CONFLICT (""Id"") DO NOTHING", token);

        private static async Task<IntegrityState> LoadStateAsync(MailArchiverDbContext context, CancellationToken token)
        {
            const string sql = @"
                SELECT ""LastProcessedEmailId"", ""VerifiedCount"", ""MismatchCount"", ""IsCompleted""
                FROM mail_archiver.""RawMessageIntegrityState""
                WHERE ""Id"" = 1;";

            var rows = await context.Database.SqlQueryRaw<IntegrityStateRow>(sql).ToListAsync(token);
            var row = rows.Count > 0 ? rows[0] : new IntegrityStateRow();

            return new IntegrityState
            {
                LastProcessedEmailId = row.LastProcessedEmailId,
                VerifiedCount = row.VerifiedCount,
                MismatchCount = row.MismatchCount,
                IsCompleted = row.IsCompleted
            };
        }

        private static async Task SaveStateAsync(
            MailArchiverDbContext context,
            int lastProcessed,
            long verified,
            long mismatches,
            bool completed,
            CancellationToken token)
            => await context.Database.ExecuteSqlAsync(
                $@"UPDATE mail_archiver.""RawMessageIntegrityState""
                  SET ""LastProcessedEmailId"" = {lastProcessed},
                      ""VerifiedCount"" = {verified},
                      ""MismatchCount"" = {mismatches},
                      ""IsCompleted"" = {completed},
                      ""UpdatedAt"" = now(),
                      ""CompletedAt"" = CASE WHEN {completed} THEN now() ELSE ""CompletedAt"" END
                  WHERE ""Id"" = 1;",
                token);

        private static async Task ResetStateAsync(MailArchiverDbContext context, CancellationToken token)
            => await context.Database.ExecuteSqlAsync(
                $@"UPDATE mail_archiver.""RawMessageIntegrityState""
                  SET ""LastProcessedEmailId"" = 0,
                      ""VerifiedCount"" = 0,
                      ""MismatchCount"" = 0,
                      ""IsCompleted"" = false,
                      ""StartedAt"" = now(),
                      ""UpdatedAt"" = now(),
                      ""CompletedAt"" = NULL
                  WHERE ""Id"" = 1;",
                token);

        /// <summary>Row shape of the state table as returned by <c>SqlQueryRaw</c>.</summary>
        private sealed class IntegrityStateRow
        {
            public int LastProcessedEmailId { get; set; }
            public long VerifiedCount { get; set; }
            public long MismatchCount { get; set; }
            public bool IsCompleted { get; set; }
        }

        private sealed class IntegrityState
        {
            public int LastProcessedEmailId { get; set; }
            public long VerifiedCount { get; set; }
            public long MismatchCount { get; set; }
            public bool IsCompleted { get; set; }
        }
    }
}