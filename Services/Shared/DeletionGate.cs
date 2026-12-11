// Services/Shared/DeletionGate.cs
using MailArchiver.Models;
using Microsoft.EntityFrameworkCore;

namespace MailArchiver.Services.Shared
{
    /// <summary>
    /// The only decision point for removing a message from the source mailbox after archiving.
    /// It deliberately accepts a <see cref="MessageIdMatch"/> and applies only
    /// <see cref="MessageIdMatch.Candidates"/>. The envelope fingerprint is a heuristic for the
    /// archive and must never authorize a deletion (#637).
    /// </summary>
    public static class DeletionGate
    {
        /// <summary>
        /// Whether the account already holds the message, confirmed by its own Message-ID.
        /// <paramref name="archivedEmails"/> is the unfiltered set; the account filter and the
        /// Message-ID predicate are applied here so a caller cannot add the fingerprint.
        /// </summary>
        public static Task<bool> IsArchivedAsync(
            IQueryable<ArchivedEmail> archivedEmails,
            int accountId,
            MessageIdMatch match,
            CancellationToken cancellationToken = default)
            => match.AnyConfirmedAsync(
                archivedEmails.AsNoTracking()
                    .Where(e => e.MailAccountId == accountId)
                    .Where(match.Candidates),
                cancellationToken);

        /// <summary>
        /// Batch form of <see cref="IsArchivedAsync"/>: one query for the whole set of matches
        /// instead of one query per message. Returns the indexes into <paramref name="matches"/>
        /// whose message is already archived. The date window and subject rules are the same,
        /// applied in memory by <see cref="MessageIdMatch.MatchesStored"/>.
        /// </summary>
        public static async Task<HashSet<int>> GetArchivedMatchIndexesAsync(
            IQueryable<ArchivedEmail> archivedEmails,
            int accountId,
            IReadOnlyList<MessageIdMatch> matches,
            CancellationToken cancellationToken = default)
        {
            var archivedIndexes = new HashSet<int>();
            if (matches.Count == 0)
                return archivedIndexes;

            var candidateIds = matches
                .SelectMany(m => m.CandidateIds)
                .Distinct()
                .ToList();

            var rows = await archivedEmails
                .AsNoTracking()
                .Where(e => e.MailAccountId == accountId)
                .Where(e => candidateIds.Contains(e.MessageId))
                .Select(e => new { e.MessageId, e.Subject, e.SentDate })
                .ToListAsync(cancellationToken);

            for (var i = 0; i < matches.Count; i++)
            {
                foreach (var row in rows)
                {
                    if (matches[i].MatchesStored(row.MessageId, row.Subject, row.SentDate))
                    {
                        archivedIndexes.Add(i);
                        break;
                    }
                }
            }

            return archivedIndexes;
        }
    }
}
