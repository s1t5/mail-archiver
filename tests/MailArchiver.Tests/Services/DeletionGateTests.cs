using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Shared;
using MailArchiver.Tests.Infrastructure;

namespace MailArchiver.Tests.Services;

/// <summary>
/// The deletion gate must only ever act on a confirmed Message-ID. The envelope fingerprint is
/// an archive heuristic and must never remove a mail from the source mailbox (#637).
/// </summary>
[Collection(TestDbFixture.CollectionName)]
public class DeletionGateTests
{
    private readonly TestDbFixture _fixture;
    public DeletionGateTests(TestDbFixture fixture) => _fixture = fixture;

    private static readonly DateTime Sent = new(2026, 3, 4, 9, 0, 0, DateTimeKind.Utc);

    private Task RunAsync(Func<MailArchiverDbContext, MailAccount, Task> test)
        => TestMailAccounts.RunWithAccountAsync(_fixture, ProviderType.M365, test);

    [Fact]
    public Task FingerprintMatchAlone_DoesNotAuthorizeDeletion() => RunAsync(async (ctx, account) =>
    {
        await TestMailAccounts.SeedRowAsync(ctx, account, "id-a@outlook.example", "Reminder", Sent);

        // Same From/To/Subject, one second apart, different real Message-ID.
        var match = new MessageIdMatch(
            new[] { "id-b@outlook.example" }, isHeaderMessageId: true, "Reminder", Sent.AddSeconds(1));

        Assert.False(await DeletionGate.IsArchivedAsync(ctx.ArchivedEmails, account.Id, match));
    });

    [Fact]
    public Task ConfirmedMessageId_AuthorizesDeletion() => RunAsync(async (ctx, account) =>
    {
        await TestMailAccounts.SeedRowAsync(ctx, account, "id-a@outlook.example", "Reminder", Sent);

        var match = new MessageIdMatch(
            new[] { "id-a@outlook.example" }, isHeaderMessageId: true, "Reminder", Sent);

        Assert.True(await DeletionGate.IsArchivedAsync(ctx.ArchivedEmails, account.Id, match));
    });

    [Fact]
    public Task ReusedMessageIdWithDifferentSubject_DoesNotAuthorizeDeletion() => RunAsync(async (ctx, account) =>
    {
        await TestMailAccounts.SeedRowAsync(ctx, account, "id-a@outlook.example", "Reminder: A", Sent);

        var match = new MessageIdMatch(
            new[] { "id-a@outlook.example" }, isHeaderMessageId: true, "Reminder: B", Sent.AddHours(1));

        Assert.False(await DeletionGate.IsArchivedAsync(ctx.ArchivedEmails, account.Id, match));
    });

    [Fact]
    public Task BatchCheck_ReturnsOnlyConfirmedMatches() => RunAsync(async (ctx, account) =>
    {
        await TestMailAccounts.SeedRowAsync(ctx, account, "id-a@outlook.example", "Reminder", Sent);

        var matches = new List<MessageIdMatch>
        {
            new(new[] { "id-a@outlook.example" }, isHeaderMessageId: true, "Reminder", Sent),
            new(new[] { "id-b@outlook.example" }, isHeaderMessageId: true, "Reminder", Sent),
            new(new[] { "id-a@outlook.example" }, isHeaderMessageId: true, "Other", Sent.AddHours(1))
        };

        var indexes = await DeletionGate.GetArchivedMatchIndexesAsync(ctx.ArchivedEmails, account.Id, matches);

        Assert.Equal(new[] { 0 }, indexes.OrderBy(i => i));
    });

    [Fact]
    public Task BatchCheck_EmptyList_ReturnsEmpty() => RunAsync(async (ctx, account) =>
    {
        var indexes = await DeletionGate.GetArchivedMatchIndexesAsync(
            ctx.ArchivedEmails, account.Id, Array.Empty<MessageIdMatch>());

        Assert.Empty(indexes);
    });
}
