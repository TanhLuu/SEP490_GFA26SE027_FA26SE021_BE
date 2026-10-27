-- REVIEW ONLY. Database: platform_tenant_db; schema: public.
SET search_path TO "public";
START TRANSACTION;

ALTER TABLE tenants ADD CONSTRAINT ck_tenants_status_enum CHECK ("status" IN ('PENDING', 'PROVISIONING', 'ACTIVE', 'SUSPENDED', 'CLOSING', 'CLOSED'));

ALTER TABLE tenant_subscriptions ADD CONSTRAINT ck_tenant_subscriptions_operation_enum CHECK ("operation" IN ('INITIAL', 'RENEW', 'CHANGE_PLAN'));

ALTER TABLE tenant_subscriptions ADD CONSTRAINT ck_tenant_subscriptions_status_enum CHECK ("status" IN ('PENDING_PAYMENT', 'ACTIVE', 'PAST_DUE', 'SUSPENDED', 'CANCELLED', 'EXPIRED'));

ALTER TABLE tenant_status_history ADD CONSTRAINT ck_tenant_status_history_from_status_enum CHECK ("from_status" IN ('PENDING', 'PROVISIONING', 'ACTIVE', 'SUSPENDED', 'CLOSING', 'CLOSED'));

ALTER TABLE tenant_status_history ADD CONSTRAINT ck_tenant_status_history_to_status_enum CHECK ("to_status" IN ('PENDING', 'PROVISIONING', 'ACTIVE', 'SUSPENDED', 'CLOSING', 'CLOSED'));

ALTER TABLE platform_plans ADD CONSTRAINT ck_platform_plans_status_enum CHECK ("status" IN ('ACTIVE', 'INACTIVE'));

ALTER TABLE outbox_messages ADD CONSTRAINT ck_outbox_messages_status_enum CHECK ("status" IN ('PENDING', 'PUBLISHED', 'FAILED'));

ALTER TABLE inbox_messages ADD CONSTRAINT ck_inbox_messages_status_enum CHECK ("status" IN ('PENDING', 'PROCESSED', 'FAILED'));

ALTER TABLE feature_definitions ADD CONSTRAINT ck_feature_definitions_status_enum CHECK ("status" IN ('ACTIVE', 'INACTIVE'));

ALTER TABLE association_registrations ADD CONSTRAINT ck_association_registrations_status_enum CHECK ("status" IN ('PENDING_CREATION', 'ESTABLISHED'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027005623_AddEnumCheckConstraints', '8.0.8');

COMMIT;

START TRANSACTION;

LOCK TABLE tenant_change_attachments IN ACCESS EXCLUSIVE MODE;
ALTER TABLE tenant_change_attachments ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM tenant_change_attachments WHERE object_key IS NULL OR checksum_sha256 IS NULL OR size IS NULL
      OR size <> octet_length(content) OR checksum_sha256 <> encode(sha256(content),'hex')) THEN
    RAISE EXCEPTION 'Private file cutover incomplete for tenant_change_attachments: copy and verify every object before dropping content';
  END IF;
END $$;
ALTER TABLE tenant_change_attachments ALTER COLUMN object_key SET NOT NULL, ALTER COLUMN checksum_sha256 SET NOT NULL, ALTER COLUMN size SET NOT NULL;
ALTER TABLE tenant_change_attachments DROP CONSTRAINT ck_tenant_change_attachment_size;
ALTER TABLE tenant_change_attachments DROP COLUMN content;
ALTER TABLE tenant_change_attachments ADD CONSTRAINT ck_tenant_change_attachment_size CHECK(size BETWEEN 12 AND 5242880 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256));

LOCK TABLE support_attachments IN ACCESS EXCLUSIVE MODE;
ALTER TABLE support_attachments ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM support_attachments WHERE object_key IS NULL OR checksum_sha256 IS NULL OR size IS NULL
      OR size <> octet_length(content) OR checksum_sha256 <> encode(sha256(content),'hex')) THEN
    RAISE EXCEPTION 'Private file cutover incomplete for support_attachments: copy and verify every object before dropping content';
  END IF;
END $$;
ALTER TABLE support_attachments ALTER COLUMN object_key SET NOT NULL, ALTER COLUMN checksum_sha256 SET NOT NULL, ALTER COLUMN size SET NOT NULL;
ALTER TABLE support_attachments DROP CONSTRAINT ck_support_attachment_size;
ALTER TABLE support_attachments DROP COLUMN content;
ALTER TABLE support_attachments ADD CONSTRAINT ck_support_attachment_size CHECK(size BETWEEN 12 AND 2097152 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256));
DO $$ BEGIN
 IF EXISTS(SELECT 1 FROM support_attachments a JOIN support_messages m ON m.message_id=a.message_id WHERE m.kind IN ('LEGACY_ACCESS','LEGACY_METADATA')) THEN
  RAISE EXCEPTION 'Legacy support notes still own attachments; stop and review them before deletion';
 END IF;
END $$;
DELETE FROM support_messages WHERE kind IN ('LEGACY_ACCESS','LEGACY_METADATA');
ALTER TABLE support_messages ADD CONSTRAINT ck_support_messages_kind_enum CHECK(kind IN ('CREATED','REPLY','RESOLVE','REOPEN','REMINDER','AUTO_CLOSED'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027022735_CompleteSupportEnumsAndPrivateFileStorage', '8.0.8');

COMMIT;


RESET search_path;
