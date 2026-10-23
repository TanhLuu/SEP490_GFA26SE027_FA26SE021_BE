-- REVIEW ONLY: NOT APPLIED.
BEGIN;
DO $guard$ BEGIN IF (SELECT version_num FROM public.alembic_version) IS DISTINCT FROM 'd7c1e5f9a233' THEN RAISE EXCEPTION 'AI head changed since review'; END IF; END $guard$;
DELETE FROM public.ai_entitlement_projections WHERE capability_code IN ('B2B_NETWORKING','ADVANCED_ANALYTICS');

ALTER TABLE public.ai_entitlement_projections DROP CONSTRAINT ck_ai_entitlement_projections_capability;

ALTER TABLE public.ai_entitlement_projections ADD CONSTRAINT ck_ai_entitlement_projections_capability CHECK (capability_code = 'AI_ACCESS');


UPDATE public.alembic_version SET version_num='c5a9d3e7f021' WHERE version_num='d7c1e5f9a233';
COMMIT;
