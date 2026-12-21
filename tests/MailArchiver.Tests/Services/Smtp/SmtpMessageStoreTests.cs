using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Shared;
using MailArchiver.Services.Smtp;
using MailArchiver.Tests.Infrastructure;
using MailArchiver.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmtpServer.Protocol;
using Xunit;

namespace MailArchiver.Tests.Services.Smtp;

[Collection(TestDbFixture.CollectionName)]
public class SmtpMessageStoreTests
{
    private readonly TestDbFixture _fixture;

    public SmtpMessageStoreTests(TestDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task SaveAsync_MappedAccount_StoresEmailAndDelivery()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"store-{marker}.test.local";
        var address = $"alice@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString);
        try
        {
            await using var db = _fixture.CreateContext();
            var account = await SeedAccountAsync(db, address, ProviderType.IMPORT);
            accountIds.Add(account.Id);
            mappingIds.Add((await SeedMappingAsync(db, address, SmtpMappingKind.Account, account.Id)).Id);

            var bytes = SmtpTestSupport.BuildMessageBytes(
                $"sender@{domain}", new[] { address }, "SMTP Subject", "SMTP Body", messageId);
            var store = provider.GetRequiredService<SmtpMessageStore>();

            var response = await store.SaveAsync(
                null!,
                SmtpTestSupport.Transaction($"sender@{domain}", address),
                SmtpTestSupport.Sequence(bytes),
                CancellationToken.None);

            Assert.Equal(SmtpReplyCode.Ok, response.ReplyCode);
            await using var verify = _fixture.CreateContext();
            var email = await verify.ArchivedEmails.SingleAsync(
                e => e.MailAccountId == account.Id && e.MessageId == messageId);
            Assert.Equal("INBOX", email.FolderName);
            Assert.False(email.IsOutgoing);

            var delivery = await verify.SmtpDeliveries.SingleAsync(d => d.MessageId == messageId);
            Assert.Equal(SmtpDeliveryResult.Stored, delivery.Result);
            Assert.Equal(account.Id, delivery.MailAccountId);
            Assert.Equal(bytes.Length, delivery.Size);

            var status = provider.GetRequiredService<SmtpIngestStatus>();
            Assert.Equal(1, status.Accepted);
            Assert.Equal(1, status.Stored);
        }
        finally
        {
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task SaveAsync_DuplicateMessage_RecordsDuplicateAndKeepsOneRow()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"store-{marker}.test.local";
        var address = $"alice@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString);
        try
        {
            await using var db = _fixture.CreateContext();
            var account = await SeedAccountAsync(db, address, ProviderType.IMPORT);
            accountIds.Add(account.Id);
            mappingIds.Add((await SeedMappingAsync(db, address, SmtpMappingKind.Account, account.Id)).Id);

            var bytes = SmtpTestSupport.BuildMessageBytes(
                $"sender@{domain}", new[] { address }, "Duplicate", "Body", messageId);
            var store = provider.GetRequiredService<SmtpMessageStore>();
            var transaction = SmtpTestSupport.Transaction($"sender@{domain}", address);

            var first = await store.SaveAsync(null!, transaction, SmtpTestSupport.Sequence(bytes), CancellationToken.None);
            var second = await store.SaveAsync(null!, transaction, SmtpTestSupport.Sequence(bytes), CancellationToken.None);

            Assert.Equal(SmtpReplyCode.Ok, first.ReplyCode);
            Assert.Equal(SmtpReplyCode.Ok, second.ReplyCode);
            await using var verify = _fixture.CreateContext();
            Assert.Equal(1, await verify.ArchivedEmails.CountAsync(
                e => e.MailAccountId == account.Id && e.MessageId == messageId));
            var results = await verify.SmtpDeliveries
                .Where(d => d.MessageId == messageId)
                .OrderBy(d => d.Id)
                .Select(d => d.Result)
                .ToListAsync();
            Assert.Equal(new[] { SmtpDeliveryResult.Stored, SmtpDeliveryResult.Duplicate }, results);
        }
        finally
        {
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task SaveAsync_TwoMappedAccounts_StoresOneCopyPerAccount()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"store-{marker}.test.local";
        var alice = $"alice@{domain}";
        var bob = $"bob@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString);
        try
        {
            await using var db = _fixture.CreateContext();
            var aliceAccount = await SeedAccountAsync(db, alice, ProviderType.IMPORT);
            var bobAccount = await SeedAccountAsync(db, bob, ProviderType.IMPORT);
            accountIds.AddRange(new[] { aliceAccount.Id, bobAccount.Id });
            mappingIds.Add((await SeedMappingAsync(db, alice, SmtpMappingKind.Account, aliceAccount.Id)).Id);
            mappingIds.Add((await SeedMappingAsync(db, bob, SmtpMappingKind.Account, bobAccount.Id)).Id);

            var bytes = SmtpTestSupport.BuildMessageBytes(
                $"sender@{domain}", new[] { alice, bob }, "Two accounts", "Body", messageId);
            var store = provider.GetRequiredService<SmtpMessageStore>();

            var response = await store.SaveAsync(
                null!,
                SmtpTestSupport.Transaction($"sender@{domain}", alice, bob),
                SmtpTestSupport.Sequence(bytes),
                CancellationToken.None);

            Assert.Equal(SmtpReplyCode.Ok, response.ReplyCode);
            await using var verify = _fixture.CreateContext();
            var emails = await verify.ArchivedEmails
                .Where(e => e.MessageId == messageId)
                .ToListAsync();
            Assert.Equal(2, emails.Count);
            Assert.Equal(
                new[] { aliceAccount.Id, bobAccount.Id }.OrderBy(id => id),
                emails.Select(e => e.MailAccountId).OrderBy(id => id));

            var deliveries = await verify.SmtpDeliveries
                .Where(d => d.MessageId == messageId)
                .ToListAsync();
            Assert.Equal(2, deliveries.Count);
            Assert.All(deliveries, d => Assert.Equal(SmtpDeliveryResult.Stored, d.Result));
            Assert.Equal(
                new[] { aliceAccount.Id, bobAccount.Id }.OrderBy(id => id),
                deliveries.Select(d => d.MailAccountId!.Value).OrderBy(id => id));
        }
        finally
        {
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task SaveAsync_UnmappedRecipient_DropsMessageAndRecordsUnmapped()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"store-{marker}.test.local";
        var address = $"unknown@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString);
        try
        {
            var bytes = SmtpTestSupport.BuildMessageBytes(
                $"sender@{domain}", new[] { address }, "Unmapped", "Body", messageId);
            var store = provider.GetRequiredService<SmtpMessageStore>();

            var response = await store.SaveAsync(
                null!,
                SmtpTestSupport.Transaction($"sender@{domain}", address),
                SmtpTestSupport.Sequence(bytes),
                CancellationToken.None);

            Assert.Equal(SmtpReplyCode.Ok, response.ReplyCode);
            await using var verify = _fixture.CreateContext();
            Assert.False(await verify.ArchivedEmails.AnyAsync(e => e.MessageId == messageId));
            var delivery = await verify.SmtpDeliveries.SingleAsync(d => d.MessageId == messageId);
            Assert.Equal(SmtpDeliveryResult.Unmapped, delivery.Result);
            Assert.Null(delivery.MailAccountId);
            Assert.Equal(1, provider.GetRequiredService<SmtpIngestStatus>().Unmapped);
        }
        finally
        {
            await CleanupAsync(marker, new List<int>(), new List<int>());
        }
    }

    [Fact]
    public async Task SaveAsync_WithRawMessagesEnabled_StoresOriginalBytes()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"store-{marker}.test.local";
        var address = $"alice@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        using var provider = SmtpTestSupport.BuildServices(
            _fixture.ConnectionString,
            rawOptions: new RawMessageOptions { Enabled = true });
        try
        {
            await using var db = _fixture.CreateContext();
            var account = await SeedAccountAsync(db, address, ProviderType.IMPORT);
            accountIds.Add(account.Id);
            mappingIds.Add((await SeedMappingAsync(db, address, SmtpMappingKind.Account, account.Id)).Id);

            var bytes = SmtpTestSupport.BuildMessageBytes(
                $"sender@{domain}", new[] { address }, "Raw", "Body", messageId);
            var store = provider.GetRequiredService<SmtpMessageStore>();
            await store.SaveAsync(
                null!,
                SmtpTestSupport.Transaction($"sender@{domain}", address),
                SmtpTestSupport.Sequence(bytes),
                CancellationToken.None);

            await using var verify = _fixture.CreateContext();
            var email = await verify.ArchivedEmails.SingleAsync(e => e.MessageId == messageId);
            var raw = await verify.RawMessages.SingleAsync(r => r.ArchivedEmailId == email.Id);
            Assert.Equal(RawMessageSource.Smtp, raw.Source);
            Assert.Equal(bytes.Length, raw.Size);
            Assert.Equal(bytes, RawMessageCodec.Decompress(raw));
        }
        finally
        {
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task SaveAsync_OriginalPersistFailed_RecordsStoredWithDetail()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"store-{marker}.test.local";
        var address = $"alice@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        using var provider = SmtpTestSupport.BuildServices(
            _fixture.ConnectionString,
            rawOptions: new RawMessageOptions { Enabled = true },
            failRawPersist: true);
        try
        {
            await using var db = _fixture.CreateContext();
            var account = await SeedAccountAsync(db, address, ProviderType.IMPORT);
            accountIds.Add(account.Id);
            mappingIds.Add((await SeedMappingAsync(db, address, SmtpMappingKind.Account, account.Id)).Id);

            var bytes = SmtpTestSupport.BuildMessageBytes(
                $"sender@{domain}", new[] { address }, "Original failed", "Body", messageId);
            var store = provider.GetRequiredService<SmtpMessageStore>();

            var response = await store.SaveAsync(
                null!,
                SmtpTestSupport.Transaction($"sender@{domain}", address),
                SmtpTestSupport.Sequence(bytes),
                CancellationToken.None);

            // The email row exists, so the mail is new; only its original is missing.
            Assert.Equal(SmtpReplyCode.Ok, response.ReplyCode);
            await using var verify = _fixture.CreateContext();
            Assert.True(await verify.ArchivedEmails.AnyAsync(
                e => e.MailAccountId == account.Id && e.MessageId == messageId));
            var delivery = await verify.SmtpDeliveries.SingleAsync(d => d.MessageId == messageId);
            Assert.Equal(SmtpDeliveryResult.Stored, delivery.Result);
            Assert.Equal(account.Id, delivery.MailAccountId);
            Assert.False(string.IsNullOrEmpty(delivery.Detail));

            var status = provider.GetRequiredService<SmtpIngestStatus>();
            Assert.Equal(1, status.Stored);
            Assert.Equal(0, status.Duplicate);
        }
        finally
        {
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task SaveAsync_WithoutRawMessagesEnabled_StoresNoRawMessage()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"store-{marker}.test.local";
        var address = $"alice@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString);
        try
        {
            await using var db = _fixture.CreateContext();
            var account = await SeedAccountAsync(db, address, ProviderType.IMPORT);
            accountIds.Add(account.Id);
            mappingIds.Add((await SeedMappingAsync(db, address, SmtpMappingKind.Account, account.Id)).Id);

            var bytes = SmtpTestSupport.BuildMessageBytes(
                $"sender@{domain}", new[] { address }, "No raw", "Body", messageId);
            var store = provider.GetRequiredService<SmtpMessageStore>();
            await store.SaveAsync(
                null!,
                SmtpTestSupport.Transaction($"sender@{domain}", address),
                SmtpTestSupport.Sequence(bytes),
                CancellationToken.None);

            await using var verify = _fixture.CreateContext();
            var email = await verify.ArchivedEmails.SingleAsync(e => e.MessageId == messageId);
            Assert.False(await verify.RawMessages.AnyAsync(r => r.ArchivedEmailId == email.Id));
        }
        finally
        {
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    private static async Task<MailAccount> SeedAccountAsync(
        MailArchiverDbContext db, string address, ProviderType provider)
    {
        var account = new MailAccount
        {
            Name = address,
            EmailAddress = address,
            Provider = provider,
            IsEnabled = true,
            LastSync = DateTime.UtcNow
        };
        db.MailAccounts.Add(account);
        await db.SaveChangesAsync();
        return account;
    }

    private static async Task<SmtpRecipientMapping> SeedMappingAsync(
        MailArchiverDbContext db, string pattern, SmtpMappingKind kind, int accountId)
    {
        var mapping = new SmtpRecipientMapping
        {
            Pattern = pattern,
            Kind = kind,
            MailAccountId = accountId,
            IsEnabled = true
        };
        db.SmtpRecipientMappings.Add(mapping);
        await db.SaveChangesAsync();
        return mapping;
    }

    private async Task CleanupAsync(string marker, List<int> mappingIds, List<int> accountIds)
    {
        await using var cleanup = _fixture.CreateContext();
        await cleanup.SmtpDeliveries
            .Where(d => d.EnvelopeTo.Contains(marker))
            .ExecuteDeleteAsync();
        if (mappingIds.Count > 0)
        {
            await cleanup.SmtpRecipientMappings
                .Where(m => mappingIds.Contains(m.Id))
                .ExecuteDeleteAsync();
        }
        await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
    }
}
