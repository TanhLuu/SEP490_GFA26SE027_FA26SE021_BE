-- REVIEW ONLY. NOT APPLIED.
BEGIN;

-- Running upgrade a9d3e5b7c214 -> c5a9d3e7f021

DROP TABLE IF EXISTS public.ai_token_budget_resets;

ALTER TABLE public.ai_entitlement_projections DROP CONSTRAINT ck_ai_entitlement_projections_token_policy;

ALTER TABLE public.ai_entitlement_projections RENAME COLUMN ai_token_policy TO ai_usage_limits;

UPDATE public.ai_entitlement_projections SET ai_usage_limits = NULL, is_entitled = false;

ALTER TABLE public.ai_entitlement_projections ADD CONSTRAINT ck_ai_entitlement_projections_usage_limits CHECK (ai_usage_limits IS NULL OR jsonb_typeof(ai_usage_limits) = 'object');

DROP TABLE IF EXISTS public.ai_token_budget_reservations;

DROP TABLE IF EXISTS public.ai_token_usage_periods;

ALTER TABLE public.ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_input_tokens;

ALTER TABLE public.ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_output_tokens;

ALTER TABLE public.ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_total_tokens;

ALTER TABLE public.ai_executions DROP COLUMN IF EXISTS input_tokens;

ALTER TABLE public.ai_executions DROP COLUMN IF EXISTS output_tokens;

ALTER TABLE public.ai_executions DROP COLUMN IF EXISTS total_tokens;

UPDATE alembic_version SET version_num='c5a9d3e7f021' WHERE alembic_version.version_num = 'a9d3e5b7c214';

COMMIT;

