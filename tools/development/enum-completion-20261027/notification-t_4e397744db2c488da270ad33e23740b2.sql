-- REVIEW ONLY. Database: notification_db; schema: t_4e397744db2c488da270ad33e23740b2.
SET search_path TO "t_4e397744db2c488da270ad33e23740b2";
START TRANSACTION;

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

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027014251_DropTopicAndProviderTables', '8.0.11');

COMMIT;

START TRANSACTION;

DELETE FROM delivery_attempt a USING notification_recipient r, notification n
  WHERE a.notification_recipient_id=r.notification_recipient_id AND r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
DELETE FROM notification_recipient r USING notification n
  WHERE r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
DELETE FROM notification WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';

ALTER TABLE notification DROP CONSTRAINT ck_notification_topiccode_text;

ALTER TABLE notification ADD CONSTRAINT ck_notification_topiccode_text CHECK (topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027031634_ConstrainTopicCodes', '8.0.11');

COMMIT;


RESET search_path;
