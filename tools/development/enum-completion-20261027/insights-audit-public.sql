-- REVIEW ONLY. Database: insights_audit_db; schema: public.
SET search_path TO "public";
START TRANSACTION;

ALTER TABLE "EngagementNarrativeJob" ADD CONSTRAINT ck_engagement_narrative_rationale_source CHECK (rationale_source IS NULL OR rationale_source IN ('AI','RULES'));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261027010520_ConstrainNarrativeRationaleSource', '8.0.11');

COMMIT;


RESET search_path;
