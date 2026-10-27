-- REVIEW ONLY. Add references; keep all original bytes until verified copy.
BEGIN;
ALTER TABLE "public"."tenant_change_attachments" ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
ALTER TABLE "public"."support_attachments" ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
COMMIT;
