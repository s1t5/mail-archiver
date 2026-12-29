using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Core;
using MailArchiver.Services.Providers.Graph;
using MailArchiver.Services.Shared;
using MailArchiver.Tests.Infrastructure;
using MailArchiver.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using MimeKit;
using Moq;
using System.Data.Common;
using System.Text;
using Xunit;

namespace MailArchiver.Tests.Services;

/// <summary>
/// A mail that could not be saved is a failure, not a duplicate. The archivers used to
/// return false for it, which the sync pipelines read as "already archived": the sync
/// moved past the mail without a trace, and the failed insert stayed in the change tracker,
/// where every later save of the same batch retried it and failed the same way.
/// </summary>
[Collection(TestDbFixture.CollectionName)]
public class ArchiveSaveFailureTests
{
    private const string InsertArchivedEmails = "INSERT INTO mail_archiver.\"ArchivedEmails\"";
    private const string ReadArchivedEmails = "FROM mail_archiver.\"ArchivedEmails\"";

    private static readonly DateTimeHelper Helper =
        new(Options.Create(new TimeZoneOptions { DisplayTimeZoneId = "Europe/Berlin" }));

    private readonly TestDbFixture _fixture;
    public ArchiveSaveFailureTests(TestDbFixture fixture) => _fixture = fixture;

    [Fact]
    public Task FirstSaveFails_ReportsTheFailure_AndLeavesNothingPending() => RunAsync(async (ctx, account, failures) =>
    {
        var service = ServiceFactory.CreateEmailCoreService(ctx);
        failures.Enable(InsertArchivedEmails);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.ArchiveEmailAsync(account, Mail("first"), isOutgoing: false, folderName: "INBOX"));

        // The failed mail is not pending any more, so it is not retried by the next save.
        Assert.DoesNotContain(ctx.ChangeTracker.Entries(), e => e.State == EntityState.Added);
        Assert.False(await ctx.ArchivedEmails.AnyAsync(e => e.MailAccountId == account.Id));
    });

    [Fact]
    public Task FirstSaveFails_TheNextMailIsStillArchived() => RunAsync(async (ctx, account, failures) =>
    {
        var service = ServiceFactory.CreateEmailCoreService(ctx);
        failures.Enable(InsertArchivedEmails);
        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.ArchiveEmailAsync(account, Mail("first"), isOutgoing: false, folderName: "INBOX"));

        failures.Disable();

        Assert.True(await service.ArchiveEmailAsync(account, Mail("second"), isOutgoing: false, folderName: "INBOX"));
        Assert.Equal("second", await ctx.ArchivedEmails.Where(e => e.MailAccountId == account.Id).Select(e => e.Subject).SingleAsync());
    });

    [Fact]
    public Task GraphFirstSaveFails_ReportsTheFailure_AndLeavesNothingPending() => RunAsync(async (ctx, account, failures) =>
    {
        var archiver = CreateArchiver(ctx);
        failures.Enable(InsertArchivedEmails);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            archiver.ArchiveGraphEmailAsync(GraphClient, account, GraphMessage("first"), isOutgoing: false, folderName: "INBOX"));

        Assert.DoesNotContain(ctx.ChangeTracker.Entries(), e => e.State == EntityState.Added);
        Assert.False(await ctx.ArchivedEmails.AnyAsync(e => e.MailAccountId == account.Id));
    });

    [Fact]
    public Task GraphFirstSaveFails_TheNextMailIsStillArchived() => RunAsync(async (ctx, account, failures) =>
    {
        var archiver = CreateArchiver(ctx);
        failures.Enable(InsertArchivedEmails);
        await Assert.ThrowsAnyAsync<Exception>(() =>
            archiver.ArchiveGraphEmailAsync(GraphClient, account, GraphMessage("first"), isOutgoing: false, folderName: "INBOX"));

        failures.Disable();

        Assert.True(await archiver.ArchiveGraphEmailAsync(GraphClient, account, GraphMessage("second"), isOutgoing: false, folderName: "INBOX"));
        Assert.Equal("second", await ctx.ArchivedEmails.Where(e => e.MailAccountId == account.Id).Select(e => e.Subject).SingleAsync());
    });

    [Fact]
    public Task GraphDuplicateCheckFails_IsReportedAsFailure_NotAsDuplicate() => RunAsync(async (ctx, account, failures) =>
    {
        var archiver = CreateArchiver(ctx);
        failures.Enable(ReadArchivedEmails);

        // It used to answer "duplicate" here, and the sync skipped the mail without archiving it.
        await Assert.ThrowsAnyAsync<Exception>(() =>
            archiver.IsDuplicateAsync(account.Id, "save-failure@outlook.example", GraphMessage("unreadable"), folderName: "INBOX"));
    });

    private static GraphMailArchiver CreateArchiver(MailArchiverDbContext ctx)
        => new(ctx, NullLogger<GraphMailArchiver>.Instance, Helper, new Mock<IRawMessageStore>().Object);

    /// <summary>
    /// Only used to load attachments, and the loader reports a failed request and continues.
    /// The tests have no attachment to load.
    /// </summary>
    private static GraphServiceClient GraphClient => null!;

    private static MimeMessage Mail(string subject)
    {
        var text =
            "From: a@example.org\r\n" +
            "To: b@example.com\r\n" +
            $"Subject: {subject}\r\n" +
            "Date: Sat, 24 Oct 2026 10:00:00 +0200\r\n" +
            $"Message-ID: <{Guid.NewGuid():N}@example.org>\r\n" +
            "Content-Type: text/plain; charset=utf-8\r\n" +
            "\r\n" +
            $"body of {subject}\r\n";
        return MimeMessage.Load(new MemoryStream(Encoding.UTF8.GetBytes(text)));
    }

    private static Message GraphMessage(string subject) => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        InternetMessageId = $"<{Guid.NewGuid():N}@outlook.example>",
        Subject = subject,
        SentDateTime = new DateTimeOffset(2026, 10, 24, 10, 0, 0, TimeSpan.FromHours(2)),
        From = new Recipient { EmailAddress = new EmailAddress { Address = "sender@outlook.example" } },
        ToRecipients = new List<Recipient> { new() { EmailAddress = new EmailAddress { Address = "me@test.local" } } }
    };

    private async Task RunAsync(Func<MailArchiverDbContext, MailAccount, FailingCommandInterceptor, Task> test)
    {
        var failures = new FailingCommandInterceptor();

        // The fixture's options plus the interceptor that makes the configured statement fail.
        var options = new DbContextOptionsBuilder<MailArchiverDbContext>()
            .UseNpgsql(_fixture.ConnectionString, npgsql => npgsql.CommandTimeout(120))
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .AddInterceptors(failures)
            .Options;
        await using var ctx = new MailArchiverDbContext(options);

        var account = new MailAccount
        {
            Name = $"save-fail-{Guid.NewGuid():N}"[..25],
            EmailAddress = $"{Guid.NewGuid():N}@savefail.local",
            Provider = ProviderType.IMAP,
            IsEnabled = true,
            LastSync = DateTime.UtcNow
        };
        ctx.MailAccounts.Add(account);
        await ctx.SaveChangesAsync();

        try
        {
            await test(ctx, account, failures);
        }
        finally
        {
            failures.Disable();
            ctx.ChangeTracker.Clear();
            await ctx.ArchivedEmails.Where(e => e.MailAccountId == account.Id).ExecuteDeleteAsync();
            await ctx.MailAccounts.Where(a => a.Id == account.Id).ExecuteDeleteAsync();
        }
    }

    /// <summary>
    /// Makes every command whose SQL contains the enabled marker fail, the way a database
    /// outage or a rejected write does.
    /// </summary>
    private sealed class FailingCommandInterceptor : DbCommandInterceptor
    {
        private string? _marker;

        public void Enable(string marker) => _marker = marker;

        public void Disable() => _marker = null;

        public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
            => Fail(command, result);

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
            => new(Fail(command, result));

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
            => Fail(command, result);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
            => new(Fail(command, result));

        public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
            => Fail(command, result);

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
            => new(Fail(command, result));

        private InterceptionResult<T> Fail<T>(DbCommand command, InterceptionResult<T> result)
        {
            if (_marker != null && command.CommandText.Contains(_marker, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Simulated database failure");
            }

            return result;
        }
    }
}
