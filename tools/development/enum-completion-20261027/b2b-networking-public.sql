-- REVIEW ONLY. Database: b2b_networking_db; schema: public.
SET search_path TO "public";
START TRANSACTION;

ALTER TABLE "OutboxMessage" ADD CONSTRAINT ck_outboxmessage_status_enum CHECK ("Status" IN ('PENDING', 'PROCESSING', 'PUBLISHED', 'FAILED'));

ALTER TABLE "Message" ADD CONSTRAINT ck_message_messagetype_enum CHECK ("MessageType" IN ('TEXT', 'SYSTEM', 'FILE'));

ALTER TABLE "MeetingParticipant" ADD CONSTRAINT ck_meetingparticipant_responsestatus_enum CHECK ("ResponseStatus" IN ('PENDING', 'ACCEPTED', 'DECLINED'));

ALTER TABLE "Meeting" ADD CONSTRAINT ck_meeting_meetingtype_enum CHECK ("MeetingType" IN ('ONLINE', 'OFFLINE'));

ALTER TABLE "Meeting" ADD CONSTRAINT ck_meeting_status_enum CHECK ("Status" IN ('PROPOSED', 'CONFIRMED', 'COMPLETED', 'CANCELLED', 'NO_SHOW'));

ALTER TABLE "InboxMessage" ADD CONSTRAINT ck_inboxmessage_status_enum CHECK ("Status" IN ('PENDING', 'PROCESSED', 'FAILED'));

ALTER TABLE "Conversation" ADD CONSTRAINT ck_conversation_status_enum CHECK ("Status" IN ('ACTIVE', 'ARCHIVED', 'CLOSED'));

ALTER TABLE "ConnectionHistory" ADD CONSTRAINT ck_connectionhistory_fromstatus_enum CHECK ("FromStatus" IN ('PENDING', 'CONNECTED', 'DECLINED', 'BLOCKED', 'CLOSED', 'CANCELLED'));

ALTER TABLE "ConnectionHistory" ADD CONSTRAINT ck_connectionhistory_tostatus_enum CHECK ("ToStatus" IN ('PENDING', 'CONNECTED', 'DECLINED', 'BLOCKED', 'CLOSED', 'CANCELLED'));

ALTER TABLE "ConnectionContext" ADD CONSTRAINT ck_connectioncontext_sourcetype_enum CHECK ("SourceType" IN ('BUSINESS_NEED', 'INTRODUCTION', 'EVENT', 'DIRECT'));

ALTER TABLE "Connection" ADD CONSTRAINT ck_connection_status_enum CHECK ("Status" IN ('PENDING', 'CONNECTED', 'DECLINED', 'BLOCKED', 'CLOSED', 'CANCELLED'));

ALTER TABLE "BusinessNeed" ADD CONSTRAINT ck_businessneed_needtype_enum CHECK ("NeedType" IN ('BUY', 'SELL'));

ALTER TABLE "BusinessIntroduction" ADD CONSTRAINT ck_businessintroduction_introducertype_enum CHECK ("IntroducerType" IN ('BUSINESS'));

ALTER TABLE "BusinessIntroduction" ADD CONSTRAINT ck_businessintroduction_status_enum CHECK ("Status" IN ('PROPOSED', 'SENT', 'ACCEPTED', 'DECLINED', 'EXPIRED'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027012901_AddEnumCheckConstraints', '8.0.11');

COMMIT;


RESET search_path;
