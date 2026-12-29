using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailArchiver.Migrations
{
    /// <summary>
    /// Index for the retention check: account plus Message-ID.
    /// </summary>
    public partial class AddArchivedEmailMessageIdIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The retention pass checks every old message in the source mailbox against
            // the archive by account and Message-ID. Without this index that is a scan
            // over the whole account archive for every message, which turned a large
            // folder into hours of retention work.
            //
            // Not CONCURRENTLY: migrations run inside a transaction, which rules it out.
            // Idempotent, and deliberately SQL only like the other performance indexes
            // on this table.
            migrationBuilder.Sql(@"
                CREATE INDEX IF NOT EXISTS ix_archivedemails_mailaccountid_messageid
                    ON mail_archiver.""ArchivedEmails"" (""MailAccountId"", ""MessageId"");
            ");

            migrationBuilder.Sql(@"
                COMMENT ON INDEX mail_archiver.ix_archivedemails_mailaccountid_messageid IS
                    'Covers the retention archive check (MailAccountId + MessageId).';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DROP INDEX IF EXISTS mail_archiver.ix_archivedemails_mailaccountid_messageid;
            ");
        }
    }
}
