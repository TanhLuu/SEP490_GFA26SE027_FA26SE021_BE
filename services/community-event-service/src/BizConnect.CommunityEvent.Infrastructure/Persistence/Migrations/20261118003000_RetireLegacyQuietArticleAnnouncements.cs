using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;

/// <summary>Close legacy opt-out jobs before the article worker stops filtering that flag.
/// Unqualified tables follow the service's public/association migration search path.</summary>
[DbContext(typeof(CommunityEventDbContext))]
[Migration("20261118003000_RetireLegacyQuietArticleAnnouncements")]
public partial class RetireLegacyQuietArticleAnnouncements : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (
                    SELECT 1 FROM outbox_messages
                    WHERE event_type = 'CommunityArticlePublished' AND status IN ('PENDING', 'FAILED')
                    AND (payload_version NOT IN (1, 2) OR
                        (payload_version = 1 AND payload ? 'notifyReaders'
                         AND payload->'notifyReaders' NOT IN ('true'::jsonb, 'false'::jsonb)))
                ) THEN
                    RAISE EXCEPTION 'Unexpected article announcement payload; review before retiring legacy jobs.';
                END IF;
            END $$;

            UPDATE outbox_messages
            SET status = 'PUBLISHED', published_at = GREATEST(occurred_at, CURRENT_TIMESTAMP),
                next_attempt_at = NULL, last_error = 'LEGACY_ARTICLE_ANNOUNCEMENT_SKIPPED'
            WHERE event_type = 'CommunityArticlePublished' AND payload_version = 1
              AND status IN ('PENDING', 'FAILED')
              AND (NOT (payload ? 'notifyReaders') OR payload->'notifyReaders' = 'false'::jsonb);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep retired jobs closed. Only make current pending work readable by the previous worker.
        migrationBuilder.Sql("""
            UPDATE outbox_messages
            SET payload = jsonb_set(payload, '{notifyReaders}', 'true'::jsonb, true)
            WHERE event_type = 'CommunityArticlePublished' AND payload_version = 2
              AND status IN ('PENDING', 'FAILED');
            """);
    }
}
