-- REVIEW ONLY. Explicit initial policy for the new contract. NOT APPLIED.
-- Existing revisions stay immutable; no SaaS package limits are assigned here.
BEGIN;
SELECT pg_advisory_xact_lock(419520261020);
DO $policy$
BEGIN
    IF (SELECT max(version) FROM public.ai_usage_policy_revisions) IS DISTINCT FROM 7 THEN
        RAISE EXCEPTION 'AI policy changed after SQL review; regenerate preview';
    END IF;
    IF EXISTS (SELECT 1 FROM public.ai_models m JOIN public.ai_providers p ON p.id=m.provider_id
        WHERE m.is_enabled AND p.is_enabled AND m.model_kind='CHAT'
        AND (m.max_output_tokens IS NULL OR m.max_output_tokens < 768 OR m.context_window IS NULL OR m.context_window < 2768)) THEN
        RAISE EXCEPTION 'Reviewed AI policy exceeds enabled model capabilities';
    END IF;
    INSERT INTO public.ai_usage_policy_revisions(id,version,actor_account_id,configuration,created_at)
    SELECT gen_random_uuid(),version+1,actor_account_id,'{"answer_style": "STANDARD", "chat_output_tokens": 384, "summary_output_tokens": 768, "matching_output_tokens": 512, "engagement_output_tokens": 512, "dialogue_output_tokens": 96, "planning_output_tokens": 256, "clarification_output_tokens": 128, "question_max_chars": 2000, "context_max_chars": 6000, "history_max_chars": 3000, "cache_enabled": true, "cache_seconds": 604800, "max_failovers": 1, "matching_requests_per_company_minute": 10, "model_max_concurrency": 2}'::jsonb,now()
    FROM public.ai_usage_policy_revisions WHERE version=7;
END $policy$;
COMMIT;
