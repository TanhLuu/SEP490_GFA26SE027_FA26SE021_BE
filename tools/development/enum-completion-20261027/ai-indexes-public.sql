-- REVIEW ONLY. ai_db, foreign-key indexes; no model/provider policy data changes.
BEGIN;
CREATE INDEX IF NOT EXISTS "ix_ai_executions_provider_id" ON "public"."ai_executions" ("provider_id");
CREATE INDEX IF NOT EXISTS "ix_ai_executions_model_id" ON "public"."ai_executions" ("model_id");
CREATE INDEX IF NOT EXISTS "ix_ai_context_embeddings_model_id" ON "public"."ai_context_embeddings" ("model_id");
CREATE INDEX IF NOT EXISTS "ix_ai_match_unit_embeddings_model_id" ON "public"."ai_match_unit_embeddings" ("model_id");
CREATE INDEX IF NOT EXISTS "ix_ai_recommendation_explanations_recommendation_run_id" ON "public"."ai_recommendation_explanations" ("recommendation_run_id");
CREATE INDEX IF NOT EXISTS "ix_ai_recommendation_explanations_recommendation_result_id" ON "public"."ai_recommendation_explanations" ("recommendation_result_id");
CREATE INDEX IF NOT EXISTS "ix_ai_recommendation_results_candidate_id" ON "public"."ai_recommendation_results" ("candidate_id");
CREATE INDEX IF NOT EXISTS "ix_ai_recommendation_results_matched_unit_id" ON "public"."ai_recommendation_results" ("matched_unit_id");
DO $$ BEGIN IF (SELECT version_num FROM "public".alembic_version) IS DISTINCT FROM 'f2a6c0d4e818' THEN RAISE EXCEPTION 'AI migration revision changed; review required'; END IF; END $$;
UPDATE "public".alembic_version SET version_num='a1c3e5f7b902' WHERE version_num='f2a6c0d4e818';
COMMIT;
