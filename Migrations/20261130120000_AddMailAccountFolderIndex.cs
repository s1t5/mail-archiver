using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailArchiver.Migrations
{
    /// <summary>
    /// Index for the folder tree and the folder dropdown of one account.
    /// </summary>
    public partial class AddMailAccountFolderIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The archive page builds its folder tree (and, when an account is selected,
            // the folder dropdown) from GROUP BY "FolderName" filtered by "MailAccountId".
            // Without a matching index the planner falls back to a sequential scan of the
            // whole table for both queries. Measured on 4.5 million rows, one account:
            //
            //   folder tree / dropdown   680 ms, 225,000 buffers read   ->   30 ms, index-only
            //
            // The index is also usable by the unfiltered tree through its leading column,
            // but the existing FolderName pattern index stays the better choice there.
            //
            // Not CONCURRENTLY: migrations run inside a transaction, which rules it out.
            // The build holds a write lock for a few seconds per million rows (5.7 s on
            // the installation measured above) while readers continue; it happens during
            // the startup migration, before the application serves anything.
            //
            // Idempotent, and deliberately SQL only: the other performance indexes on this
            // table are not declared on the model either.
            migrationBuilder.Sql(@"
                CREATE INDEX IF NOT EXISTS ix_archivedemails_mailaccountid_foldername
                    ON mail_archiver.""ArchivedEmails"" (""MailAccountId"", ""FolderName"");
            ");

            migrationBuilder.Sql(@"
                COMMENT ON INDEX mail_archiver.ix_archivedemails_mailaccountid_foldername IS
                    'Covers the per-account folder tree and folder dropdown (GROUP BY FolderName WHERE MailAccountId = ...).';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DROP INDEX IF EXISTS mail_archiver.ix_archivedemails_mailaccountid_foldername;
            ");
        }
    }
}
