-- REVIEW ONLY. Database: notification_db; schema: public.
SET search_path TO "public";
START TRANSACTION;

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

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027014248_DropTopicAndProviderTables', '8.0.11');

COMMIT;

START TRANSACTION;

DELETE FROM public.delivery_attempt a USING public.notification_recipient r, public.notification n
  WHERE a.notification_recipient_id=r.notification_recipient_id AND r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
DELETE FROM public.notification_recipient r USING public.notification n
  WHERE r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
DELETE FROM public.notification WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';
DELETE FROM public.notification_preference WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';
ALTER TABLE public.notification_template_version DISABLE TRIGGER tr_template_version_history;
DELETE FROM public.notification_template_version v USING public.notification_template t
  WHERE v.notification_template_id=t.notification_template_id AND t.topic_code='DEMO_COMMUNITY_ACTIVITY';
ALTER TABLE public.notification_template_version ENABLE TRIGGER tr_template_version_history;
DELETE FROM public.notification_template WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';

ALTER TABLE public.notification_template DROP CONSTRAINT ck_notification_template_topiccode_text;

ALTER TABLE public.notification_preference DROP CONSTRAINT ck_notification_preference_topiccode_text;

ALTER TABLE notification DROP CONSTRAINT ck_notification_topiccode_text;

ALTER TABLE public.notification_template ADD CONSTRAINT ck_notification_template_topiccode_text CHECK (topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED'));

ALTER TABLE public.notification_preference ADD CONSTRAINT ck_notification_preference_topiccode_text CHECK (topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED'));

ALTER TABLE notification ADD CONSTRAINT ck_notification_topiccode_text CHECK (topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027031629_ConstrainTopicCodes', '8.0.11');

COMMIT;


RESET search_path;
