using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services;
using MailArchiver.Services.Shared;
using MailArchiver.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MailArchiver.Tests.Services;

/// <summary>
/// Covers the periodic integrity check over the stored originals: the full pass, the
/// checkpoint that makes an interrupted pass resumable, the reset after a completed pass
/// and the reporting of a corrupted or missing original on both storage backends.
/// </summary>
[Collection(TestDbFixture.CollectionName)]
public class RawMessageIntegrityCheckServiceTests : IAsyncLifetime
{
    private readonly TestDbFixture _fixture;

    /// <summary>Emails this test seeded; they are removed again when the test is over.</summary>
    private readonly List<int> _seededEmailIds = new();

    public RawMessageIntegrityCheckServiceTests(TestDbFixture fixture) => _fixture = fixture;

    public Task InitializeAsync() => Task.CompletedTask;

    /// <summary>
    /// Removes the seeded emails, and with them their originals and accounts. They must not
    /// stay in the shared database: the storage migration test moves every Postgres-backed
    /// original it finds, so rows left behind here would change its result.
    /// </summary>
    public async Task DisposeAsync()
    {
        if (_seededEmailIds.Count == 0)
        {
            return;
        }

        await using var context = new MailArchiverDbContext(BuildOptions());
        var ids = _seededEmailIds.ToList();
        var accountIds = await context.ArchivedEmails
            .Where(e => ids.Contains(e.Id))
            .Select(e => e.MailAccountId)
            .Distinct()
            .ToListAsync();
        await context.ArchivedEmails.Where(e => ids.Contains(e.Id)).ExecuteDeleteAsync();
        await context.MailAccounts.Where(a => accountIds.Contains(a.Id)).ExecuteDeleteAsync();
    }

    private DbContextOptions<MailArchiverDbContext> BuildOptions()
        => new DbContextOptionsBuilder<MailArchiverDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

    private static byte[] SampleMessage(string marker)
        => System.Text.Encoding.ASCII.GetBytes(
            "From: a@x.com\r\nTo: b@y.com\r\nSubject: " + marker + "\r\n\r\nBody " + marker + "\r\n");

    private static MailAccount NewAccount() => new()
    {
        Name = "integ-" + Guid.NewGuid().ToString("N")[..8],
        EmailAddress = $"{Guid.NewGuid():N}@integ.local",
        Username = "integ@integ.local",
        Password = "x",
        Provider = ProviderType.IMPORT,
        IsEnabled = false,
        LastSync = DateTime.UtcNow
    };

    private static ArchivedEmail NewEmail(int accountId, string subject) => new()
    {
        MailAccountId = accountId,
        MessageId = $"<{Guid.NewGuid():N}@integ.local>",
        Subject = subject,
        Body = "body",
        HtmlBody = string.Empty,
        From = "sender@integ.local",
        To = "rcpt@integ.local",
        Cc = string.Empty,
        Bcc = string.Empty,
        FolderName = "INBOX",
        SentDate = DateTime.UtcNow.AddDays(-1),
        ReceivedDate = DateTime.UtcNow
    };

    /// <summary>Seeds one Postgres-backed original per message; returns the email ids in order.</summary>
    private async Task<List<int>> SeedPostgresEmailsAsync(
        MailArchiverDbContext context, int count, int corruptIndex = -1, int undecompressableIndex = -1)
    {
        var account = NewAccount();
        context.MailAccounts.Add(account);
        await context.SaveChangesAsync();

        var ids = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var email = NewEmail(account.Id, $"integ-{i}");
            context.ArchivedEmails.Add(email);
            await context.SaveChangesAsync();
            _seededEmailIds.Add(email.Id);

            var bytes = SampleMessage($"m{i}");
            context.RawMessages.Add(new RawMessage
            {
                ArchivedEmailId = email.Id,
                // Bytes that are not a gzip stream: a damaged original that cannot be
                // decompressed at all.
                Content = i == undecompressableIndex
                    ? new byte[] { 1, 2, 3, 4 }
                    : RawMessageCodec.Compress(bytes),
                Sha256 = i == corruptIndex
                    // A checksum that no longer matches the stored bytes.
                    ? new string('0', 64)
                    : RawMessageCodec.ComputeSha256(bytes),
                Size = bytes.Length,
                Source = RawMessageSource.Imap,
                StorageType = RawMessageStorage.Postgres
            });
            ids.Add(email.Id);
        }

        await context.SaveChangesAsync();
        return ids;
    }

    private async Task<List<int>> SeedFileSystemEmailsAsync(
        MailArchiverDbContext context, RawMessagePathResolver paths, int count, bool writeFiles = true)
    {
        var account = NewAccount();
        context.MailAccounts.Add(account);
        await context.SaveChangesAsync();

        var ids = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var email = NewEmail(account.Id, $"fs-integ-{i}");
            context.ArchivedEmails.Add(email);
            await context.SaveChangesAsync();
            _seededEmailIds.Add(email.Id);

            var bytes = SampleMessage($"fs{i}");
            var relative = paths.GetRelativePath(email.Id);
            if (writeFiles)
            {
                var absolute = paths.GetAbsolutePath(relative);
                Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
                await File.WriteAllBytesAsync(absolute, RawMessageCodec.Compress(bytes));
            }

            context.RawMessages.Add(new RawMessage
            {
                ArchivedEmailId = email.Id,
                Content = null,
                Sha256 = RawMessageCodec.ComputeSha256(bytes),
                Size = bytes.Length,
                Source = RawMessageSource.Imap,
                StorageType = RawMessageStorage.FileSystem,
                StoragePath = relative
            });
            ids.Add(email.Id);
        }

        await context.SaveChangesAsync();
        return ids;
    }

    private RawMessageIntegrityCheckService BuildService(
        MailArchiverDbContext context, RawMessageOptions rawOptions, bool enabled = true,
        RawMessagePathResolver? paths = null)
    {
        paths ??= new RawMessagePathResolver(rawOptions.FileSystem, Path.GetTempPath());
        var store = new RawMessageStoreRouter(
            context,
            Options.Create(rawOptions),
            new PostgresRawMessageStore(context, Options.Create(rawOptions)),
            new FileSystemRawMessageStore(context, Options.Create(rawOptions), paths,
                NullLogger<FileSystemRawMessageStore>.Instance));

        var provider = new SingleScopeProvider(context, store);
        return new RawMessageIntegrityCheckService(
            new SingleScopeFactory(provider),
            Options.Create(rawOptions),
            NullLogger<RawMessageIntegrityCheckService>.Instance);
    }

    private static RawMessageOptions BuildRawOptions() => new()
    {
        Enabled = true,
        Storage = RawMessageStorage.Postgres,
        IntegrityCheck = new RawMessageIntegrityCheckOptions
        {
            Enabled = true,
            IntervalHours = 1,
            BatchSize = 200,
            StartupDelaySeconds = 0
        }
    };

    private static async Task<(int LastProcessed, long Verified, long Mismatch, bool Completed)>
        ReadStateAsync(MailArchiverDbContext context)
    {
        const string sql = @"
            SELECT ""LastProcessedEmailId"", ""VerifiedCount"", ""MismatchCount"", ""IsCompleted""
            FROM mail_archiver.""RawMessageIntegrityState"" WHERE ""Id"" = 1;";
        var rows = await context.Database.SqlQueryRaw<StateRow>(sql).ToListAsync();
        var row = rows[0];
        return (row.LastProcessedEmailId, row.VerifiedCount, row.MismatchCount, row.IsCompleted);
    }

    private static async Task WriteStateAsync(
        MailArchiverDbContext context, int lastProcessed, long verified, bool completed)
        => await context.Database.ExecuteSqlAsync(
            $@"UPDATE mail_archiver.""RawMessageIntegrityState""
               SET ""LastProcessedEmailId"" = {lastProcessed},
                   ""VerifiedCount"" = {verified},
                   ""MismatchCount"" = 0,
                   ""IsCompleted"" = {completed}
               WHERE ""Id"" = 1;", CancellationToken.None);

    /// <summary>
    /// The state table holds a single row shared by every pass, and the pass sweeps the whole
    /// RawMessages table, so each test starts from a clean archive and cursor instead of
    /// inheriting rows and checkpoints from earlier tests of the same collection.
    /// </summary>
    private static async Task ClearStateAsync(MailArchiverDbContext context)
    {
        await context.Database.ExecuteSqlAsync(
            $@"DELETE FROM mail_archiver.""RawMessages"";", CancellationToken.None);
        await context.Database.ExecuteSqlAsync(
            $@"UPDATE mail_archiver.""RawMessageIntegrityState""
             SET ""LastProcessedEmailId"" = 0, ""VerifiedCount"" = 0, ""MismatchCount"" = 0,
                 ""IsCompleted"" = false, ""CompletedAt"" = NULL
             WHERE ""Id"" = 1;", CancellationToken.None);
    }

    private sealed class StateRow
    {
        public int LastProcessedEmailId { get; set; }
        public long VerifiedCount { get; set; }
        public long MismatchCount { get; set; }
        public bool IsCompleted { get; set; }
    }

    [Fact]
    public async Task Disabled_Service_DoesNotRun()
    {
        await using var context = new MailArchiverDbContext(BuildOptions());
        await ClearStateAsync(context);
        var ids = await SeedPostgresEmailsAsync(context, 2);

        var options = BuildRawOptions();
        options.IntegrityCheck.Enabled = false;
        var service = BuildService(context, options);

        // A disabled service returns from ExecuteAsync immediately; start and stop it so
        // the run is exercised without leaving a background task behind.
        await service.StartAsync(CancellationToken.None);
        await service.StopAsync(CancellationToken.None);

        var state = await ReadStateAsync(context);
        Assert.Equal(0, state.LastProcessed);
        Assert.False(state.Completed);
        Assert.Equal(0, state.Verified);
    }

    [Fact]
    public async Task FullPass_VerifiesEveryRow_AndCompletes()
    {
        await using var context = new MailArchiverDbContext(BuildOptions());
        await ClearStateAsync(context);
        var ids = await SeedPostgresEmailsAsync(context, 3, corruptIndex: 1);

        var service = BuildService(context, BuildRawOptions());
        await service.RunPassAsync(2, CancellationToken.None);

        var state = await ReadStateAsync(context);
        Assert.True(state.Completed);
        Assert.Equal(2, state.Verified);
        Assert.Equal(1, state.Mismatch);
        Assert.Equal(ids[2], state.LastProcessed);
    }

    [Fact]
    public async Task FullPass_ReportsRowThatCannotBeDecompressed_AndStillCompletes()
    {
        await using var context = new MailArchiverDbContext(BuildOptions());
        await ClearStateAsync(context);
        var ids = await SeedPostgresEmailsAsync(context, 3, undecompressableIndex: 1);

        var service = BuildService(context, BuildRawOptions());
        await service.RunPassAsync(2, CancellationToken.None);

        // The damaged row is counted as a failure, and the rows after it are still checked.
        var state = await ReadStateAsync(context);
        Assert.True(state.Completed);
        Assert.Equal(2, state.Verified);
        Assert.Equal(1, state.Mismatch);
        Assert.Equal(ids[2], state.LastProcessed);
    }

    [Fact]
    public async Task InterruptedPass_ResumesFromCheckpoint()
    {
        await using var context = new MailArchiverDbContext(BuildOptions());
        await ClearStateAsync(context);
        var ids = await SeedPostgresEmailsAsync(context, 3);

        // A previous run verified the first row and stopped.
        await WriteStateAsync(context, ids[0], 1, completed: false);

        var service = BuildService(context, BuildRawOptions());
        await service.RunPassAsync(10, CancellationToken.None);

        var state = await ReadStateAsync(context);
        Assert.True(state.Completed);
        // Only the two rows after the checkpoint were verified by this run.
        Assert.Equal(3, state.Verified);
        Assert.Equal(0, state.Mismatch);
        Assert.Equal(ids[2], state.LastProcessed);
    }

    [Fact]
    public async Task CompletedPass_ResetsBeforeTheNextRun()
    {
        await using var context = new MailArchiverDbContext(BuildOptions());
        await ClearStateAsync(context);
        await SeedPostgresEmailsAsync(context, 2);

        var service = BuildService(context, BuildRawOptions());
        await service.RunPassAsync(10, CancellationToken.None);
        var first = await ReadStateAsync(context);
        Assert.True(first.Completed);

        await service.RunPassAsync(10, CancellationToken.None);
        var second = await ReadStateAsync(context);
        Assert.True(second.Completed);
        Assert.Equal(first.Verified, second.Verified);
        Assert.Equal(first.LastProcessed, second.LastProcessed);
    }

    [Fact]
    public async Task BatchCheckpoint_AdvancesPerBatch()
    {
        await using var context = new MailArchiverDbContext(BuildOptions());
        await ClearStateAsync(context);
        var ids = await SeedPostgresEmailsAsync(context, 3);

        var options = BuildRawOptions();
        var paths = new RawMessagePathResolver(options.FileSystem, Path.GetTempPath());
        var router = new RawMessageStoreRouter(
            context,
            Options.Create(options),
            new PostgresRawMessageStore(context, Options.Create(options)),
            new FileSystemRawMessageStore(context, Options.Create(options), paths,
                NullLogger<FileSystemRawMessageStore>.Instance));

        // Cancel right after the first row of a batch of one, the shape of a restart in the
        // middle of a pass: the checkpoint must already carry that row.
        using var cts = new CancellationTokenSource();
        var store = new CancelAfterNStore(router, cts, 1);
        var service = new RawMessageIntegrityCheckService(
            new SingleScopeFactory(new SingleScopeProvider(context, store)),
            Options.Create(options),
            NullLogger<RawMessageIntegrityCheckService>.Instance);

        await service.RunPassAsync(1, cts.Token);

        var state = await ReadStateAsync(context);
        Assert.False(state.Completed);
        Assert.Equal(ids[0], state.LastProcessed);
        Assert.Equal(1, state.Verified);
    }

    /// <summary>Store wrapper that cancels the run after the n-th verified row.</summary>
    private sealed class CancelAfterNStore : IRawMessageStore
    {
        private readonly IRawMessageStore _inner;
        private readonly CancellationTokenSource _cts;
        private readonly int _n;
        private int _calls;

        public CancelAfterNStore(IRawMessageStore inner, CancellationTokenSource cts, int n)
        {
            _inner = inner;
            _cts = cts;
            _n = n;
        }

        public string StorageType => _inner.StorageType;

        public RawMessage? CreateRow(int emailId, RawMessageCapture? capture)
            => _inner.CreateRow(emailId, capture);

        public Task PersistAsync(RawMessage row, RawMessageCapture? capture)
            => _inner.PersistAsync(row, capture);

        public Task<bool> ExistsAsync(int emailId) => _inner.ExistsAsync(emailId);

        public Task<RawMessageContent?> ReadAsync(int emailId) => _inner.ReadAsync(emailId);

        public Task<string?> VerifyAsync(int emailId) => _inner.VerifyAsync(emailId);

        public async Task<RawMessageIntegrityFailure?> VerifyRowAsync(
            RawMessage row, CancellationToken cancellationToken = default)
        {
            var result = await _inner.VerifyRowAsync(row, cancellationToken);
            if (++_calls >= _n)
            {
                _cts.Cancel();
            }
            return result;
        }

        public Task DeleteAsync(IReadOnlyCollection<int> emailIds, CancellationToken cancellationToken = default)
            => _inner.DeleteAsync(emailIds, cancellationToken);
    }

    [Fact]
    public async Task FileSystemBackend_ReportsMissingFile()
    {
        var basePath = Path.Combine(Path.GetTempPath(), "integfs-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(basePath);
        try
        {
            await using var context = new MailArchiverDbContext(BuildOptions());
            var paths = new RawMessagePathResolver(
                new RawMessageFileSystemOptions { BasePath = basePath, ShardDepth = 2 }, basePath);

            // Two rows, but only the first one has a file on disk.
            await ClearStateAsync(context);
            var ids = await SeedFileSystemEmailsAsync(context, paths, 2, writeFiles: true);
            var missingRelative = context.RawMessages
                .Where(r => r.ArchivedEmailId == ids[1])
                .Select(r => r.StoragePath)
                .First()!;
            File.Delete(paths.GetAbsolutePath(missingRelative));

            var options = BuildRawOptions();
            var service = BuildService(context, options, paths: paths);
            await service.RunPassAsync(10, CancellationToken.None);

            var state = await ReadStateAsync(context);
            Assert.True(state.Completed);
            Assert.Equal(1, state.Verified);
            Assert.Equal(1, state.Mismatch);
        }
        finally
        {
            Directory.Delete(basePath, recursive: true);
        }
    }

    [Fact]
    public async Task FileSystemBackend_ReportsFileThatCannotBeDecompressed()
    {
        var basePath = Path.Combine(Path.GetTempPath(), "integfs-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(basePath);
        try
        {
            await using var context = new MailArchiverDbContext(BuildOptions());
            var paths = new RawMessagePathResolver(
                new RawMessageFileSystemOptions { BasePath = basePath, ShardDepth = 2 }, basePath);

            await ClearStateAsync(context);
            var ids = await SeedFileSystemEmailsAsync(context, paths, 2, writeFiles: true);
            var damagedRelative = context.RawMessages
                .Where(r => r.ArchivedEmailId == ids[1])
                .Select(r => r.StoragePath)
                .First()!;
            // Bytes that are not a gzip stream: overwritten outside the application.
            await File.WriteAllBytesAsync(paths.GetAbsolutePath(damagedRelative), new byte[] { 1, 2, 3, 4 });

            var options = BuildRawOptions();
            var service = BuildService(context, options, paths: paths);
            await service.RunPassAsync(10, CancellationToken.None);

            var state = await ReadStateAsync(context);
            Assert.True(state.Completed);
            Assert.Equal(1, state.Verified);
            Assert.Equal(1, state.Mismatch);
        }
        finally
        {
            Directory.Delete(basePath, recursive: true);
        }
    }

    /// <summary>One scope that hands out the same context and store, for a service under test.</summary>
    private sealed class SingleScopeProvider : IServiceProvider
    {
        private readonly MailArchiverDbContext _context;
        private readonly IRawMessageStore _store;

        public SingleScopeProvider(MailArchiverDbContext context, IRawMessageStore store)
        {
            _context = context;
            _store = store;
        }

        public object GetService(Type serviceType)
        {
            if (serviceType == typeof(MailArchiverDbContext))
            {
                return _context;
            }
            if (serviceType == typeof(IRawMessageStore))
            {
                return _store;
            }
            return null!;
        }
    }

    private sealed class SingleScopeFactory : IServiceScopeFactory
    {
        private readonly IServiceProvider _provider;

        public SingleScopeFactory(IServiceProvider provider) => _provider = provider;

        public IServiceScope CreateScope() => new SingleScope(_provider);
    }

    private sealed class SingleScope : IServiceScope
    {
        public SingleScope(IServiceProvider provider) => ServiceProvider = provider;

        public IServiceProvider ServiceProvider { get; }

        public void Dispose() { }
    }
}