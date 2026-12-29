using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailArchiver.Migrations
{
    /// <summary>
    /// Adds the optional reason a user gave for a manual email deletion to the
    /// access log, so the Logs page and the admin API can show and audit it.
    /// </summary>
    public partial class AddAccessLogDeletionReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = 'mail_archiver'
                          AND table_name = 'AccessLogs'
                          AND column_name = 'DeletionReason'
                    ) THEN
                        ALTER TABLE mail_archiver.""AccessLogs""
                            ADD COLUMN ""DeletionReason"" text NULL;
                    END IF;
                END $$;
            ");

            migrationBuilder.Sql(@"
                COMMENT ON COLUMN mail_archiver.""AccessLogs"".""DeletionReason"" IS
                    'Optional reason the user gave for a manual email deletion.';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                ALTER TABLE mail_archiver.""AccessLogs"" DROP COLUMN IF EXISTS ""DeletionReason"";
            ");
        }
    }
}
