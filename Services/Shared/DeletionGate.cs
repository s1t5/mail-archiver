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
    }
}
