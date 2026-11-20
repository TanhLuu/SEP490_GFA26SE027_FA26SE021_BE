using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.PublicMigrations
{
    /// <summary>Public holds only the association schema registry. Databases created before association schemas also
    /// carry every Community table in public; they are dropped here when empty (a table with rows stops the migration),
    /// together with the history of the association chain, which now runs only inside association schemas.</summary>
    [DbContext(typeof(CommunityPublicDbContext))]
    [Migration(Id)]
    public partial class KeepOnlyRegistryInPublic : Migration
    {
        private const string Id = "20261121090000_KeepOnlyRegistryInPublic";

        private const string AssociationTables = """
            'admin_activity', 'article_files', 'article_media', 'article_reads', 'article_revisions', 'articles',
            'association_notice_recipients', 'association_notices', 'attendances', 'ballots', 'event_registrations',
            'event_schedule_items', 'events', 'inbox_messages', 'outbox_messages', 'survey_answer_options', 'survey_answers',
            'survey_audiences', 'survey_options', 'survey_participations', 'survey_questions', 'survey_responses', 'surveys',
            'vote_eligibilities', 'vote_participations', 'voting_options', 'voting_sessions'
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS public.community_tenant_schemas (
                    tenant_id uuid PRIMARY KEY,
                    schema_name varchar(34) NOT NULL UNIQUE,
                    status varchar(20) NOT NULL,
                    applied_migrations integer NOT NULL DEFAULT 0,
                    failure_code varchar(64),
                    CONSTRAINT ck_community_tenant_schema_name CHECK (schema_name = 't_' || replace(tenant_id::text, '-', '')),
                    CONSTRAINT ck_community_tenant_schema_status CHECK (status IN ('PROVISIONING', 'READY', 'FAILED')),
                    CONSTRAINT ck_community_tenant_schema_migrations CHECK (applied_migrations >= 0)
                );
                """);
            migrationBuilder.Sql($$"""
                DO $$
                DECLARE name text; has_rows boolean;
                BEGIN
                    FOREACH name IN ARRAY ARRAY[{{AssociationTables}}] LOOP
                        IF to_regclass(format('public.%I', name)) IS NOT NULL THEN
                            EXECUTE format('SELECT EXISTS (SELECT 1 FROM public.%I)', name) INTO has_rows;
                            IF has_rows THEN
                                RAISE EXCEPTION 'public.% still holds association data; move it to the association schemas first.', name;
                            END IF;
                        END IF;
                    END LOOP;
                    FOREACH name IN ARRAY ARRAY[{{AssociationTables}}] LOOP
                        EXECUTE format('DROP TABLE IF EXISTS public.%I CASCADE', name);
                    END LOOP;
                    DROP FUNCTION IF EXISTS public.enforce_survey_rating();
                    DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId" <> '{{Id}}';
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Association data stays in the association schemas; the dropped public copies were empty.
        }
    }
}
