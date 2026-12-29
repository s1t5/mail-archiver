using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MailArchiver.Migrations
{
    /// <summary>
    /// Trigram GIN index over the same six-column concatenation the full-text GIN
    /// index covers, so the substring branch of the search (bare domain and address
    /// terms, issue #626) can be served by an index instead of a sequential scan.
    /// POSITION cannot use an index; the predicate is written as ILIKE over the
    /// indexed expression.
    /// </summary>
    public partial class AddTrgmSubstringSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");

            migrationBuilder.Sql(@"
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM pg_indexes
                        WHERE schemaname = 'mail_archiver'
                          AND tablename = 'ArchivedEmails'
                          AND indexname = 'idx_archivedemails_trgm_search'
                    ) THEN
                        CREATE INDEX ""idx_archivedemails_trgm_search""
                        ON mail_archiver.""ArchivedEmails""
                        USING GIN ((
                            COALESCE(""Subject"", '') || ' ' ||
                            COALESCE(""Body"", '') || ' ' ||
                            COALESCE(""From"", '') || ' ' ||
                            COALESCE(""To"", '') || ' ' ||
                            COALESCE(""Cc"", '') || ' ' ||
                            COALESCE(""Bcc"", '')
                        ) gin_trgm_ops);
                    END IF;
                END $$;
            ");

            migrationBuilder.Sql(@"
                COMMENT ON INDEX mail_archiver.""idx_archivedemails_trgm_search"" IS
                    'Trigram GIN index over the six searched columns; serves the ILIKE substring branch of the archive search for bare domain and address terms.';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM pg_indexes
                        WHERE schemaname = 'mail_archiver'
                          AND tablename = 'ArchivedEmails'
                          AND indexname = 'idx_archivedemails_trgm_search'
                    ) THEN
                        DROP INDEX IF EXISTS mail_archiver.""idx_archivedemails_trgm_search"";
                    END IF;
                END $$;
            ");
        }
    }
}