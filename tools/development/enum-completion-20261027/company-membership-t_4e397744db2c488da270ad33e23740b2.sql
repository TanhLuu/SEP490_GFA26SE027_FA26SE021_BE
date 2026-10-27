-- REVIEW ONLY. Database: company_membership_db; schema: t_4e397744db2c488da270ad33e23740b2.
SET search_path TO "t_4e397744db2c488da270ad33e23740b2";
START TRANSACTION;

ALTER TABLE "AssociationKnowledgeDocument" ADD CONSTRAINT "CK_KnowledgeDocument_file_type" CHECK (detected_file_type IS NULL OR detected_file_type IN ('TXT','PDF','DOCX','DOC'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027031233_ConstrainKnowledgeFileType', '8.0.11');

COMMIT;


RESET search_path;
