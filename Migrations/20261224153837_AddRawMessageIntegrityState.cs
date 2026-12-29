using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailArchiver.Migrations
{
    /// <inheritdoc />
    public partial class AddRawMessageIntegrityState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // State table that makes the periodic integrity check (RawMessageIntegrityCheckService)
            // resumable across restarts. A single row (Id = 1) carries the cursor over
            // RawMessages.ArchivedEmailId and the counters of the pass in flight, the same
            // shape as AttachmentDeduplicationState. The table is not an EF entity; the
            // service manages it with raw SQL.
            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 
                        FROM information_schema.tables 
                        WHERE table_schema = 'mail_archiver' 
                        AND table_name = 'RawMessageIntegrityState'
                    ) THEN
                        CREATE TABLE mail_archiver.""RawMessageIntegrityState"" (
                            ""Id"" integer PRIMARY KEY,
                            ""LastProcessedEmailId"" integer NOT NULL DEFAULT 0,
                            ""VerifiedCount"" bigint NOT NULL DEFAULT 0,
                            ""MismatchCount"" bigint NOT NULL DEFAULT 0,
                            ""IsCompleted"" boolean NOT NULL DEFAULT false,
                            ""StartedAt"" timestamp without time zone NOT NULL DEFAULT now(),
                            ""UpdatedAt"" timestamp without time zone NOT NULL DEFAULT now(),
                            ""CompletedAt"" timestamp without time zone NULL
                        );

                        INSERT INTO mail_archiver.""RawMessageIntegrityState""
                            (""Id"", ""LastProcessedEmailId"", ""VerifiedCount"", ""MismatchCount"", ""IsCompleted"", ""StartedAt"", ""UpdatedAt"")
                        VALUES (1, 0, 0, 0, false, now(), now());
                    END IF;
                END $$;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DROP TABLE IF EXISTS mail_archiver.""RawMessageIntegrityState"";
            ");
        }
    }
}
