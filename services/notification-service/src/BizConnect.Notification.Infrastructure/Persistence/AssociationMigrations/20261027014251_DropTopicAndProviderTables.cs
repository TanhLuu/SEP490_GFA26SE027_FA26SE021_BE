using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.AssociationMigrations
{
    /// <summary>
    /// Association notifications store the topic code and delivery attempts no longer reference a provider row. The
    /// public migration already converts every registered schema; each step here is guarded so it is a no-op there and
    /// does the work for a schema built afterwards (a new schema has no topic rows to copy).
    /// </summary>
    public partial class DropTopicAndProviderTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE s text := current_schema();
                BEGIN
                  IF EXISTS (SELECT 1 FROM information_schema.columns
                             WHERE table_schema = s AND table_name = 'notification' AND column_name = 'notification_topic_id') THEN
                    EXECUTE format('ALTER TABLE %I.notification ADD COLUMN topic_code character varying(120)', s);
                    IF to_regclass('public.notification_topic') IS NOT NULL THEN
                      EXECUTE format('UPDATE %I.notification x SET topic_code = t.code FROM public.notification_topic t
                                      WHERE t.notification_topic_id = x.notification_topic_id', s);
                    END IF;
                    EXECUTE format('ALTER TABLE %I.notification ALTER COLUMN topic_code SET NOT NULL', s);
                    EXECUTE format('ALTER TABLE %I.notification DROP COLUMN notification_topic_id', s);
                    EXECUTE format('ALTER TABLE %I.notification ADD CONSTRAINT ck_notification_topiccode_text CHECK (length(btrim(topic_code)) > 0)', s);
                  END IF;
                  IF EXISTS (SELECT 1 FROM information_schema.columns
                             WHERE table_schema = s AND table_name = 'delivery_attempt' AND column_name = 'notification_provider_id') THEN
                    EXECUTE format('ALTER TABLE %I.delivery_attempt DROP CONSTRAINT IF EXISTS ck_delivery_attempt_provider', s);
                    EXECUTE format('ALTER TABLE %I.delivery_attempt DROP COLUMN notification_provider_id', s);
                  END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Topic and provider references are not recreated; restore a database backup to roll back.");
    }
}
