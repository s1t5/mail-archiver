using MailArchiver.Services.Shared;
using Xunit;

namespace MailArchiver.Tests.Shared;

public class DraftFolderResolverTests
{
    private static DraftFolderResolver.DraftFolderInput Input(string name, string fullPath, bool wellKnownDrafts = false, bool hasDraftSpecialUse = false)
        => new() { Name = name, FullPath = fullPath, IsWellKnownDrafts = wellKnownDrafts, HasDraftSpecialUse = hasDraftSpecialUse };

    [Fact]
    public void Rank_PicksExactDraftsFolder()
    {
        var candidates = DraftFolderResolver.Rank(new[]
        {
            Input("INBOX", "INBOX"),
            Input("Drafts", "Drafts"),
            Input("Sent Items", "Sent Items")
        });

        var top = Assert.Single(candidates);
        Assert.Equal("Drafts", top.FullPath);
    }

    [Fact]
    public void Rank_PrefersWellKnownDraftsOverNameMatch()
    {
        var candidates = DraftFolderResolver.Rank(new[]
        {
            Input("Entwurfsordner", "Entwurfsordner"),
            Input("Drafts", "Drafts", wellKnownDrafts: true)
        });

        Assert.Equal("Drafts", candidates[0].FullPath);
        Assert.True(candidates[0].Score > candidates[1].Score);
    }

    [Fact]
    public void Rank_PrefersSpecialUseOverNameMatch()
    {
        var candidates = DraftFolderResolver.Rank(new[]
        {
            Input("Entwürfe", "Entwürfe"),
            Input("DRAFT", "INBOX.DRAFT", hasDraftSpecialUse: true)
        });

        Assert.Equal("INBOX.DRAFT", candidates[0].FullPath);
    }

    [Fact]
    public void Rank_MatchesGermanEntwuerfe()
    {
        var candidates = DraftFolderResolver.Rank(new[] { Input("Entwürfe", "Entwürfe") });
        var top = Assert.Single(candidates);
        Assert.Equal("Entwürfe", top.FullPath);
    }

    [Fact]
    public void Rank_ReturnsAllMatchesWhenAmbiguous()
    {
        var candidates = DraftFolderResolver.Rank(new[]
        {
            Input("Drafts", "Drafts"),
            Input("Archiv/Drafts", "Archiv/Drafts")
        });

        Assert.Equal(2, candidates.Count);
    }

    [Fact]
    public void Rank_ExcludesInboxAndSent()
    {
        var candidates = DraftFolderResolver.Rank(new[]
        {
            Input("INBOX", "INBOX"),
            Input("Sent Items", "Sent Items"),
            Input("Gesendet", "Gesendet")
        });

        Assert.Empty(candidates);
    }

    [Fact]
    public void IsDraftsFolderName_MatchesKnownTokens()
    {
        Assert.True(DraftFolderResolver.IsDraftsFolderName("Drafts"));
        Assert.True(DraftFolderResolver.IsDraftsFolderName("Entwürfe"));
        Assert.True(DraftFolderResolver.IsDraftsFolderName("Brouillons"));
        Assert.True(DraftFolderResolver.IsDraftsFolderName("Bozze"));
        Assert.False(DraftFolderResolver.IsDraftsFolderName("INBOX"));
        Assert.False(DraftFolderResolver.IsDraftsFolderName(null));
    }
}
