// Services/Shared/ArchivedEmailChangeTracker.cs
using MailArchiver.Data;
using MailArchiver.Models;
using Microsoft.EntityFrameworkCore;

namespace MailArchiver.Services.Shared
{
    /// <summary>
    /// Removes an archived email, together with everything that was added to the change
    /// tracker along with it, from the context. It is used when saving the email failed.
    /// A failed insert stays pending otherwise, and every later SaveChanges on the same
    /// context retries it and fails the same way, so one bad mail takes the rest of the
    /// batch down with it. The mail is reported to the caller as a failure instead, and
    /// the next run reads it again.
    /// </summary>
    public static class ArchivedEmailChangeTracker
    {
        public static void DetachFailedSave(DbContext context, ArchivedEmail archivedEmail)
        {
            foreach (var attachment in archivedEmail.Attachments ?? Enumerable.Empty<EmailAttachment>())
            {
                context.Entry(attachment).State = EntityState.Detached;
            }

            if (archivedEmail.RawMessage != null)
            {
                context.Entry(archivedEmail.RawMessage).State = EntityState.Detached;
            }

            context.Entry(archivedEmail).State = EntityState.Detached;
        }
    }
}
