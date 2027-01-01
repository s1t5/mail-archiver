namespace MailArchiver.Services.Shared;

/// <summary>
/// Ranks folder candidates for the drafts folder of a mailbox.
/// A well-known draft marker (Graph well-known folder or IMAP special-use)
/// is authoritative; a localized name match is the fallback. Single source
/// of truth for draft folder names, reused by GraphFolderService.
/// </summary>
public static class DraftFolderResolver
{
    public static readonly string[] DraftFolderNameTokens =
    {
        "drafts", "entwürfe", "entwurfe", "brouillons", "bozze"
    };

    public sealed class DraftFolderInput
    {
        public string Name { get; init; } = string.Empty;
        public string FullPath { get; init; } = string.Empty;
        public bool IsWellKnownDrafts { get; init; }
        public bool HasDraftSpecialUse { get; init; }
    }

    public sealed class DraftFolderCandidate
    {
        public required string Name { get; init; }
        public required string FullPath { get; init; }
        public required int Score { get; init; }
    }

    public static bool IsDraftsFolderName(string? folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
        {
            return false;
        }

        var lower = folderName.ToLowerInvariant();
        return DraftFolderNameTokens.Any(name => lower.Contains(name));
    }

    public static List<DraftFolderCandidate> Rank(IEnumerable<DraftFolderInput> folders)
    {
        var scored = new List<DraftFolderCandidate>();
        foreach (var folder in folders)
        {
            var score = Score(folder);
            if (score > 0)
            {
                scored.Add(new DraftFolderCandidate
                {
                    Name = folder.Name,
                    FullPath = folder.FullPath,
                    Score = score
                });
            }
        }

        return scored
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.FullPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static int Score(DraftFolderInput folder)
    {
        if (folder.IsWellKnownDrafts || folder.HasDraftSpecialUse)
        {
            return 100;
        }

        if (IsDraftsFolderName(folder.Name) || IsDraftsFolderName(folder.FullPath))
        {
            return 50;
        }

        return 0;
    }
}
