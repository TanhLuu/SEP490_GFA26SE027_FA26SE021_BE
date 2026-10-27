-- REVIEW ONLY. Database: company_membership_db; schema: public.
SET search_path TO "public";
START TRANSACTION;

ALTER TABLE "AssociationKnowledgeDocument" ADD CONSTRAINT "CK_KnowledgeDocument_file_type" CHECK (detected_file_type IS NULL OR detected_file_type IN ('TXT','PDF','DOCX','DOC'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027031218_ConstrainKnowledgeFileType', '8.0.11');

COMMIT;


RESET search_path;
