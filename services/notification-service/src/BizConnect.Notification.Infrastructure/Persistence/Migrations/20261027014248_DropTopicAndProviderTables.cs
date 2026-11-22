using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Topic and provider rows only mirrored the code catalog (InAppTopics, the e-mail templates, the single platform SMTP
    /// sender). Notifications, preferences and templates now store the topic code; delivery attempts and the e-mail
    /// configuration no longer reference a provider row. Every registered association schema is converted here too,
    /// because its rows still reference public.notification_topic; its own migration then finds the work done.
    /// </summary>
    public partial class DropTopicAndProviderTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS tr_email_provider_channel ON email_configuration;
                DROP TRIGGER IF EXISTS tr_provider_email_channel ON notification_provider;
                DROP FUNCTION IF EXISTS enforce_email_provider_channel();

                DO $$
                DECLARE target text;
                BEGIN
                  FOREACH target IN ARRAY ARRAY['notification', 'notification_preference', 'notification_template'] LOOP
                    EXECUTE format('ALTER TABLE public.%I ADD COLUMN topic_code character varying(120)', target);
                    EXECUTE format('UPDATE public.%I x SET topic_code = t.code FROM public.notification_topic t
                                    WHERE t.notification_topic_id = x.notification_topic_id', target);
                    EXECUTE format('ALTER TABLE public.%I ALTER COLUMN topic_code SET NOT NULL', target);
                    -- Dropping the id column also drops its foreign key and indexes.
                    EXECUTE format('ALTER TABLE public.%I DROP COLUMN notification_topic_id', target);
                    EXECUTE format('ALTER TABLE public.%I ADD CONSTRAINT %I CHECK (length(btrim(topic_code)) > 0)',
                                   target, 'ck_' || target || '_topiccode_text');
                  END LOOP;
                END $$;
                CREATE UNIQUE INDEX "IX_notification_preference_account_id_topic_code_channel"
                    ON public.notification_preference (account_id, topic_code, channel);

                ALTER TABLE public.delivery_attempt DROP CONSTRAINT ck_delivery_attempt_provider;
                ALTER TABLE public.delivery_attempt DROP COLUMN notification_provider_id;
                ALTER TABLE public.email_configuration DROP COLUMN notification_provider_id;

                DO $$
                DECLARE s text;
                BEGIN
                  FOR s IN SELECT schema_name FROM public.notification_tenant_schemas LOOP
                    IF EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_schema = s AND table_name = 'notification' AND column_name = 'notification_topic_id') THEN
                      EXECUTE format('ALTER TABLE %I.notification ADD COLUMN topic_code character varying(120)', s);
                      EXECUTE format('UPDATE %I.notification x SET topic_code = t.code FROM public.notification_topic t
                                      WHERE t.notification_topic_id = x.notification_topic_id', s);
                      EXECUTE format('ALTER TABLE %I.notification ALTER COLUMN topic_code SET NOT NULL', s);
                      EXECUTE format('ALTER TABLE %I.notification DROP COLUMN notification_topic_id', s);
                      EXECUTE format('ALTER TABLE %I.notification ADD CONSTRAINT ck_notification_topiccode_text CHECK (length(btrim(topic_code)) > 0)', s);
                    END IF;
                    IF EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_schema = s AND table_name = 'delivery_attempt' AND column_name = 'notification_provider_id') THEN
                      EXECUTE format('ALTER TABLE %I.delivery_attempt DROP CONSTRAINT IF EXISTS ck_delivery_attempt_provider', s);
                      EXECUTE format('ALTER TABLE %I.delivery_attempt DROP COLUMN notification_provider_id', s);
                    END IF;
                  END LOOP;
                END $$;

                DROP TABLE public.notification_topic;
                DROP TABLE public.notification_provider;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Topic and provider rows are not recreated; restore a database backup to roll back.");
    }
}
