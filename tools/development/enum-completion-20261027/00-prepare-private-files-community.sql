-- REVIEW ONLY. Add references; keep all original bytes until verified copy.
BEGIN;
ALTER TABLE "public"."article_files" ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
ALTER TABLE "t_4e397744db2c488da270ad33e23740b2"."article_files" ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
ALTER TABLE "t_b40289785aa95815b9eab247f4d583f3"."article_files" ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
COMMIT;
