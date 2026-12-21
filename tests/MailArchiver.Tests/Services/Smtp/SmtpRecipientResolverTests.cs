using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Smtp;
using MailArchiver.Tests.Infrastructure;
using MailArchiver.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
using Xunit;

namespace MailArchiver.Tests.Services.Smtp;

[Collection(TestDbFixture.CollectionName)]
public class SmtpRecipientResolverTests
{
    private readonly TestDbFixture _fixture;

    public SmtpRecipientResolverTests(TestDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ResolveAsync_ExactMapping_ReturnsAccount()
    {
        var domain = UniqueDomain();
        var address = $"alice@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var account = await SeedAccountAsync(db, address, ProviderType.IMAP);
            accountIds.Add(account.Id);
            var mapping = await SeedMappingAsync(db, address, SmtpMappingKind.Account, account.Id);
            mappingIds.Add(mapping.Id);

            var result = await CreateResolver(db).ResolveAsync(
                new[] { address.ToUpperInvariant() }, new MimeMessage(), CancellationToken.None);

            var resolved = Assert.Single(result);
            Assert.Equal(account.Id, resolved.Id);
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task ResolveAsync_ExactRuleWinsOverDomainRule()
    {
        var domain = UniqueDomain();
        var address = $"alice@{domain}";
        var other = $"bob@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var exactAccount = await SeedAccountAsync(db, address, ProviderType.IMPORT);
            var domainAccount = await SeedAccountAsync(db, $"catchall@{domain}", ProviderType.IMPORT);
            accountIds.AddRange(new[] { exactAccount.Id, domainAccount.Id });

            mappingIds.Add((await SeedMappingAsync(db, address, SmtpMappingKind.Account, exactAccount.Id)).Id);
            mappingIds.Add((await SeedMappingAsync(db, "@" + domain, SmtpMappingKind.Account, domainAccount.Id)).Id);

            var resolver = CreateResolver(db);
            var exactResult = await resolver.ResolveAsync(new[] { address }, new MimeMessage(), CancellationToken.None);
            var domainResult = await resolver.ResolveAsync(new[] { other }, new MimeMessage(), CancellationToken.None);

            Assert.Equal(exactAccount.Id, Assert.Single(exactResult).Id);
            Assert.Equal(domainAccount.Id, Assert.Single(domainResult).Id);
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task ResolveAsync_DisabledRule_IsIgnored()
    {
        var domain = UniqueDomain();
        var address = $"alice@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var account = await SeedAccountAsync(db, address, ProviderType.IMPORT);
            accountIds.Add(account.Id);
            var mapping = await SeedMappingAsync(db, address, SmtpMappingKind.Account, account.Id, enabled: false);
            mappingIds.Add(mapping.Id);

            var result = await CreateResolver(db).ResolveAsync(
                new[] { address }, new MimeMessage(), CancellationToken.None);

            Assert.Empty(result);
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task ResolveAsync_NoMapping_ReturnsEmpty()
    {
        var address = $"nobody@{UniqueDomain()}";
        await using var db = _fixture.CreateContext();
        var result = await CreateResolver(db).ResolveAsync(
            new[] { address }, new MimeMessage(), CancellationToken.None);
        Assert.Empty(result);
    }

    [Fact]
    public async Task ResolveAsync_AutoProvision_CreatesImportAccount_AndReusesIt()
    {
        var domain = UniqueDomain();
        var address = $"new@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            mappingIds.Add((await SeedMappingAsync(db, "@" + domain, SmtpMappingKind.AutoProvision)).Id);

            var resolver = CreateResolver(db);
            var first = await resolver.ResolveAsync(new[] { address }, new MimeMessage(), CancellationToken.None);
            var firstAccount = Assert.Single(first);
            accountIds.Add(firstAccount.Id);
            Assert.Equal(ProviderType.IMPORT, firstAccount.Provider);
            Assert.Equal(address, firstAccount.EmailAddress);

            var second = await resolver.ResolveAsync(new[] { address }, new MimeMessage(), CancellationToken.None);
            Assert.Equal(firstAccount.Id, Assert.Single(second).Id);

            await using var verify = _fixture.CreateContext();
            Assert.Equal(1, await verify.MailAccounts.CountAsync(a => a.EmailAddress.ToLower() == address));
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task ResolveAsync_AutoProvision_UsesExistingAccountOfAnotherProvider()
    {
        var domain = UniqueDomain();
        var address = $"existing@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var existing = await SeedAccountAsync(db, address.ToUpperInvariant(), ProviderType.IMAP);
            accountIds.Add(existing.Id);
            mappingIds.Add((await SeedMappingAsync(db, "@" + domain, SmtpMappingKind.AutoProvision)).Id);

            var result = await CreateResolver(db).ResolveAsync(
                new[] { address }, new MimeMessage(), CancellationToken.None);

            Assert.Equal(existing.Id, Assert.Single(result).Id);
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task ResolveAsync_AutoProvision_WithOwner_AddsUserMailAccount()
    {
        var domain = UniqueDomain();
        var address = $"owned@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        int? userId = null;
        try
        {
            await using var db = _fixture.CreateContext();
            var suffix = Guid.NewGuid().ToString("N");
            var user = new User
            {
                Username = $"smtp-resolver-{suffix}",
                Email = $"smtp-resolver-{suffix}@test.local",
                IsAdmin = false,
                IsSelfManager = false,
                IsActive = true
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;

            mappingIds.Add((await SeedMappingAsync(
                db, "@" + domain, SmtpMappingKind.AutoProvision, ownerUserId: user.Id)).Id);

            var result = await CreateResolver(db).ResolveAsync(
                new[] { address }, new MimeMessage(), CancellationToken.None);
            var account = Assert.Single(result);
            accountIds.Add(account.Id);

            await using var verify = _fixture.CreateContext();
            Assert.True(await verify.UserMailAccounts.AnyAsync(
                link => link.UserId == userId.Value && link.MailAccountId == account.Id));
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds, userId);
        }
    }

    [Fact]
    public async Task ResolveAsync_HeaderRouting_ResolvesHeadersAndDeduplicates()
    {
        var domain = UniqueDomain();
        var archive = $"archive@{domain}";
        var bob = $"bob@{domain}";
        var carol = $"carol@{domain}";
        var dave = $"dave@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var bobAccount = await SeedAccountAsync(db, bob, ProviderType.IMPORT);
            var carolAccount = await SeedAccountAsync(db, carol, ProviderType.IMPORT);
            var daveAccount = await SeedAccountAsync(db, dave, ProviderType.IMPORT);
            accountIds.AddRange(new[] { bobAccount.Id, carolAccount.Id, daveAccount.Id });

            mappingIds.Add((await SeedMappingAsync(db, archive, SmtpMappingKind.HeaderRouting)).Id);
            mappingIds.Add((await SeedMappingAsync(db, bob, SmtpMappingKind.Account, bobAccount.Id)).Id);
            mappingIds.Add((await SeedMappingAsync(db, carol, SmtpMappingKind.Account, carolAccount.Id)).Id);
            mappingIds.Add((await SeedMappingAsync(db, dave, SmtpMappingKind.Account, daveAccount.Id)).Id);

            var message = new MimeMessage();
            message.To.Add(MailboxAddress.Parse(bob));
            message.To.Add(MailboxAddress.Parse(bob));
            message.Cc.Add(MailboxAddress.Parse(carol));
            message.Headers.Add("Delivered-To", dave);
            message.Headers.Add("X-Original-To", bob);

            var result = await CreateResolver(db).ResolveAsync(
                new[] { archive }, message, CancellationToken.None);

            Assert.Equal(
                new[] { bobAccount.Id, carolAccount.Id, daveAccount.Id }.OrderBy(id => id),
                result.Select(a => a.Id).OrderBy(id => id));
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task ResolveAsync_HeaderRouting_ReusesAutoProvisionAccountButCreatesNone()
    {
        var domain = UniqueDomain();
        var archive = $"archive@{domain}";
        var known = $"known@{domain}";
        var unknown = $"unknown@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var knownAccount = await SeedAccountAsync(db, known, ProviderType.IMPORT);
            accountIds.Add(knownAccount.Id);

            mappingIds.Add((await SeedMappingAsync(db, archive, SmtpMappingKind.HeaderRouting)).Id);
            mappingIds.Add((await SeedMappingAsync(db, $"@{domain}", SmtpMappingKind.AutoProvision)).Id);

            // Header addresses come from the sender; they must not spawn archive accounts.
            var message = new MimeMessage();
            message.To.Add(MailboxAddress.Parse(known));
            message.Headers.Add("X-Envelope-To", unknown);

            var result = await CreateResolver(db).ResolveAsync(
                new[] { archive }, message, CancellationToken.None);

            Assert.Equal(knownAccount.Id, Assert.Single(result).Id);
            await using var verify = _fixture.CreateContext();
            Assert.False(await verify.MailAccounts.AnyAsync(a => a.EmailAddress == unknown));
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task ResolveAsync_HeaderRouting_FallsBackToConfiguredAccount()
    {
        var domain = UniqueDomain();
        var archive = $"archive@{domain}";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        try
        {
            await using var db = _fixture.CreateContext();
            var fallback = await SeedAccountAsync(db, $"fallback@{domain}", ProviderType.IMPORT);
            accountIds.Add(fallback.Id);
            mappingIds.Add((await SeedMappingAsync(
                db, archive, SmtpMappingKind.HeaderRouting, fallback.Id)).Id);

            var message = new MimeMessage();
            message.To.Add(MailboxAddress.Parse($"unknown@{domain}"));

            var result = await CreateResolver(db).ResolveAsync(
                new[] { archive }, message, CancellationToken.None);

            Assert.Equal(fallback.Id, Assert.Single(result).Id);
        }
        finally
        {
            await CleanupAsync(mappingIds, accountIds);
        }
    }

    private static SmtpRecipientResolver CreateResolver(MailArchiverDbContext db)
        => new(db, new SmtpAccountProvisioner(db, NullLogger<SmtpAccountProvisioner>.Instance),
            NullLogger<SmtpRecipientResolver>.Instance);

    private static string UniqueDomain()
        => $"resolver-{Guid.NewGuid():N}.test.local";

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
        MailArchiverDbContext db,
        string pattern,
        SmtpMappingKind kind,
        int? accountId = null,
        int? ownerUserId = null,
        bool enabled = true)
    {
        var mapping = new SmtpRecipientMapping
        {
            Pattern = pattern,
            Kind = kind,
            MailAccountId = accountId,
            OwnerUserId = ownerUserId,
            IsEnabled = enabled
        };
        db.SmtpRecipientMappings.Add(mapping);
        await db.SaveChangesAsync();
        return mapping;
    }

    private async Task CleanupAsync(
        List<int> mappingIds, List<int> accountIds, int? userId = null)
    {
        await using var cleanup = _fixture.CreateContext();
        if (mappingIds.Count > 0)
        {
            await cleanup.SmtpRecipientMappings
                .Where(m => mappingIds.Contains(m.Id))
                .ExecuteDeleteAsync();
        }

        await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
        if (userId.HasValue)
        {
            await cleanup.Users.Where(u => u.Id == userId.Value).ExecuteDeleteAsync();
        }
    }
}
