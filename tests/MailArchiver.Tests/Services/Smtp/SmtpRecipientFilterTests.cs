using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Smtp;
using MailArchiver.Tests.Infrastructure;
using MailArchiver.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MailArchiver.Tests.Services.Smtp;

[Collection(TestDbFixture.CollectionName)]
public class SmtpRecipientFilterTests
{
    private readonly TestDbFixture _fixture;

    public SmtpRecipientFilterTests(TestDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CanDeliverToAsync_StrictMode_RejectsUnmappedRecipient()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"filter-{marker}.test.local";
        var known = $"known@{domain}";
        var unknown = $"unknown@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        using var provider = SmtpTestSupport.BuildServices(
            _fixture.ConnectionString,
            new SmtpIngestOptions { AcceptUnknownRecipients = false });
        try
        {
            await using var db = _fixture.CreateContext();
            var account = new MailAccount
            {
                Name = known,
                EmailAddress = known,
                Provider = ProviderType.IMPORT,
                IsEnabled = true,
                LastSync = DateTime.UtcNow
            };
            db.MailAccounts.Add(account);
            await db.SaveChangesAsync();
            accountIds.Add(account.Id);

            var mapping = new SmtpRecipientMapping
            {
                Pattern = known,
                Kind = SmtpMappingKind.Account,
                MailAccountId = account.Id,
                IsEnabled = true
            };
            db.SmtpRecipientMappings.Add(mapping);
            await db.SaveChangesAsync();
            mappingIds.Add(mapping.Id);

            var filter = provider.GetRequiredService<SmtpRecipientFilter>();
            var sender = SmtpTestSupport.Mailbox($"sender@{domain}");

            Assert.True(await filter.CanDeliverToAsync(
                null!, SmtpTestSupport.Mailbox(known.ToUpperInvariant()), sender, CancellationToken.None));
            Assert.False(await filter.CanDeliverToAsync(
                null!, SmtpTestSupport.Mailbox(unknown), sender, CancellationToken.None));
        }
        finally
        {
            await using var cleanup = _fixture.CreateContext();
            if (mappingIds.Count > 0)
            {
                await cleanup.SmtpRecipientMappings
                    .Where(m => mappingIds.Contains(m.Id))
                    .ExecuteDeleteAsync();
            }
            await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
        }
    }

    [Fact]
    public async Task CanDeliverToAsync_AcceptUnknown_ReturnsTrue()
    {
        using var provider = SmtpTestSupport.BuildServices(
            _fixture.ConnectionString,
            new SmtpIngestOptions { AcceptUnknownRecipients = true });
        var filter = provider.GetRequiredService<SmtpRecipientFilter>();

        Assert.True(await filter.CanDeliverToAsync(
            null!,
            SmtpTestSupport.Mailbox($"unknown@{Guid.NewGuid():N}.test.local"),
            SmtpTestSupport.Mailbox("sender@test.local"),
            CancellationToken.None));
    }
}
