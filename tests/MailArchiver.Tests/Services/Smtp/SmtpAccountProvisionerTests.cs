using MailArchiver.Models;
using MailArchiver.Services.Smtp;
using MailArchiver.Tests.Infrastructure;
using MailArchiver.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MailArchiver.Tests.Services.Smtp;

[Collection(TestDbFixture.CollectionName)]
public class SmtpAccountProvisionerTests
{
    private readonly TestDbFixture _fixture;

    public SmtpAccountProvisionerTests(TestDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GetOrCreateAsync_CreatesImportAccount_AndReusesIt()
    {
        var address = $"provision-{Guid.NewGuid():N}@smtp.test.local";
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var provisioner = new SmtpAccountProvisioner(db, NullLogger<SmtpAccountProvisioner>.Instance);

            var first = await provisioner.GetOrCreateAsync(address, null, CancellationToken.None);
            accountIds.Add(first.Id);

            Assert.Equal(ProviderType.IMPORT, first.Provider);
            Assert.Equal(address, first.EmailAddress);
            Assert.Equal(address, first.Name);
            Assert.True(first.IsEnabled);
            Assert.Equal(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc), first.LastSync);

            var second = await provisioner.GetOrCreateAsync(address, null, CancellationToken.None);
            Assert.Equal(first.Id, second.Id);
        }
        finally
        {
            await using var cleanup = _fixture.CreateContext();
            await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
        }
    }

    [Fact]
    public async Task GetOrCreateAsync_UsesExistingAccountOfAnotherProvider()
    {
        var address = $"existing-{Guid.NewGuid():N}@smtp.test.local";
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var existing = new MailAccount
            {
                Name = "Existing IMAP",
                EmailAddress = address.ToUpperInvariant(),
                Provider = ProviderType.IMAP,
                IsEnabled = true,
                LastSync = DateTime.UtcNow
            };
            db.MailAccounts.Add(existing);
            await db.SaveChangesAsync();
            accountIds.Add(existing.Id);

            var provisioner = new SmtpAccountProvisioner(db, NullLogger<SmtpAccountProvisioner>.Instance);
            var result = await provisioner.GetOrCreateAsync(address, null, CancellationToken.None);

            Assert.Equal(existing.Id, result.Id);
            await using var verify = _fixture.CreateContext();
            Assert.Equal(1, await verify.MailAccounts.CountAsync(a => a.EmailAddress.ToLower() == address));
        }
        finally
        {
            await using var cleanup = _fixture.CreateContext();
            await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
        }
    }

    [Fact]
    public async Task GetOrCreateAsync_WithOwner_AddsUserMailAccount()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var address = $"owner-{suffix}@smtp.test.local";
        var accountIds = new List<int>();
        int? userId = null;
        try
        {
            await using var db = _fixture.CreateContext();
            var user = new User
            {
                Username = $"smtp-owner-{suffix}",
                Email = $"smtp-owner-{suffix}@test.local",
                IsAdmin = false,
                IsSelfManager = false,
                IsActive = true
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;

            var provisioner = new SmtpAccountProvisioner(db, NullLogger<SmtpAccountProvisioner>.Instance);
            var account = await provisioner.GetOrCreateAsync(address, userId, CancellationToken.None);
            accountIds.Add(account.Id);

            await using var verify = _fixture.CreateContext();
            Assert.True(await verify.UserMailAccounts.AnyAsync(
                link => link.UserId == userId.Value && link.MailAccountId == account.Id));
        }
        finally
        {
            await using var cleanup = _fixture.CreateContext();
            await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
            if (userId.HasValue)
            {
                await cleanup.Users.Where(u => u.Id == userId.Value).ExecuteDeleteAsync();
            }
        }
    }

    [Fact]
    public async Task GetOrCreateAsync_ConcurrentCalls_CreateOnlyOneAccount()
    {
        var address = $"race-{Guid.NewGuid():N}@smtp.test.local";
        var accountIds = new List<int>();
        try
        {
            async Task<MailAccount> ProvisionAsync()
            {
                await using var db = _fixture.CreateContext();
                var provisioner = new SmtpAccountProvisioner(db, NullLogger<SmtpAccountProvisioner>.Instance);
                return await provisioner.GetOrCreateAsync(address, null, CancellationToken.None);
            }

            var results = await Task.WhenAll(ProvisionAsync(), ProvisionAsync());
            accountIds.AddRange(results.Select(r => r.Id).Distinct());

            Assert.Single(accountIds);
            await using var verify = _fixture.CreateContext();
            Assert.Equal(1, await verify.MailAccounts.CountAsync(a => a.EmailAddress.ToLower() == address));
        }
        finally
        {
            await using var cleanup = _fixture.CreateContext();
            await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
        }
    }
}
