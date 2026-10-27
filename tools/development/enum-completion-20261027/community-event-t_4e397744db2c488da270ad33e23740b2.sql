-- REVIEW ONLY. Database: community_event_db; schema: t_4e397744db2c488da270ad33e23740b2.
SET search_path TO "t_4e397744db2c488da270ad33e23740b2";
START TRANSACTION;

LOCK TABLE article_files IN ACCESS EXCLUSIVE MODE;
ALTER TABLE article_files ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM article_files WHERE object_key IS NULL OR checksum_sha256 IS NULL OR size IS NULL
      OR size <> octet_length(content) OR checksum_sha256 <> encode(sha256(content),'hex')) THEN
    RAISE EXCEPTION 'Private file cutover incomplete for article_files: copy and verify every object before dropping content';
  END IF;
END $$;
ALTER TABLE article_files ALTER COLUMN object_key SET NOT NULL, ALTER COLUMN checksum_sha256 SET NOT NULL, ALTER COLUMN size SET NOT NULL;
ALTER TABLE article_files DROP CONSTRAINT ck_article_file_size;
ALTER TABLE article_files DROP COLUMN content;
ALTER TABLE article_files ADD CONSTRAINT ck_article_file_size CHECK(size BETWEEN 4 AND 10485760 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027022739_StoreArticleFilesOutsideDatabase', '8.0.18');

COMMIT;


RESET search_path;
