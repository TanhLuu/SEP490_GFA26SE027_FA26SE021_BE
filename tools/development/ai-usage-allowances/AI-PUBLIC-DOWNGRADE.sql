-- REVIEW ONLY. NOT APPLIED.
BEGIN;

-- Running downgrade c5a9d3e7f021 -> a9d3e5b7c214

ALTER TABLE public.ai_entitlement_projections DROP CONSTRAINT ck_ai_entitlement_projections_usage_limits;

ALTER TABLE public.ai_entitlement_projections RENAME COLUMN ai_usage_limits TO ai_token_policy;

UPDATE public.ai_entitlement_projections SET ai_token_policy = NULL, is_entitled = false;

ALTER TABLE public.ai_entitlement_projections ADD CONSTRAINT ck_ai_entitlement_projections_token_policy CHECK (ai_token_policy IS NULL OR jsonb_typeof(ai_token_policy) = 'object');

ALTER TABLE public.ai_executions ADD COLUMN input_tokens integer;

ALTER TABLE public.ai_executions ADD COLUMN output_tokens integer;

ALTER TABLE public.ai_executions ADD COLUMN total_tokens integer;

ALTER TABLE public.ai_executions ADD CONSTRAINT ck_ai_executions_input_tokens CHECK (input_tokens >= 0);

ALTER TABLE public.ai_executions ADD CONSTRAINT ck_ai_executions_output_tokens CHECK (output_tokens >= 0);

ALTER TABLE public.ai_executions ADD CONSTRAINT ck_ai_executions_total_tokens CHECK (total_tokens >= 0);

CREATE TABLE public.ai_token_budget_reservations (
    execution_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    daily_period_id uuid NOT NULL,
    monthly_period_id uuid NOT NULL,
    estimated_input_tokens bigint NOT NULL,
    reserved_output_tokens bigint NOT NULL,
    reserved_total_tokens bigint NOT NULL,
    final_accounted_tokens bigint,
    accounting_source character varying(32),
    status character varying(16) NOT NULL,
    finalized_at timestamp with time zone,
    id uuid NOT NULL,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    updated_at timestamp with time zone DEFAULT now() NOT NULL,
    CONSTRAINT ck_ai_token_budget_reservations_amounts CHECK (((estimated_input_tokens >= 0) AND (reserved_output_tokens >= 0) AND (reserved_total_tokens = (estimated_input_tokens + reserved_output_tokens)))),
    CONSTRAINT ck_ai_token_budget_reservations_final_amount CHECK ((final_accounted_tokens >= 0)),
    CONSTRAINT ck_ai_token_budget_reservations_state CHECK (((((status)::text = 'RESERVED'::text) AND (final_accounted_tokens IS NULL) AND (accounting_source IS NULL) AND (finalized_at IS NULL)) OR (((status)::text = 'FINALIZED'::text) AND (final_accounted_tokens IS NOT NULL) AND (accounting_source IS NOT NULL) AND ((accounting_source)::text = ANY ((ARRAY['ACTUAL_PROVIDER_USAGE'::character varying, 'ESTIMATED_RESERVATION'::character varying])::text[])) AND (finalized_at IS NOT NULL)) OR (((status)::text = 'RELEASED'::text) AND (final_accounted_tokens IS NOT NULL) AND (final_accounted_tokens = 0) AND (accounting_source IS NULL) AND (finalized_at IS NOT NULL)))),
    CONSTRAINT ck_ai_token_budget_reservations_status CHECK (((status)::text = ANY ((ARRAY['RESERVED'::character varying, 'FINALIZED'::character varying, 'RELEASED'::character varying])::text[])))
);

CREATE TABLE public.ai_token_usage_periods (
    tenant_id uuid NOT NULL,
    period_kind character varying(8) NOT NULL,
    period_start_utc timestamp with time zone NOT NULL,
    period_end_utc timestamp with time zone NOT NULL,
    used_tokens bigint DEFAULT '0'::bigint NOT NULL,
    reserved_tokens bigint DEFAULT '0'::bigint NOT NULL,
    id uuid NOT NULL,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    updated_at timestamp with time zone DEFAULT now() NOT NULL,
    CONSTRAINT ck_ai_token_usage_periods_counters CHECK (((used_tokens >= 0) AND (reserved_tokens >= 0))),
    CONSTRAINT ck_ai_token_usage_periods_dates CHECK ((period_end_utc > period_start_utc)),
    CONSTRAINT ck_ai_token_usage_periods_kind CHECK (((period_kind)::text = ANY ((ARRAY['DAILY'::character varying, 'MONTHLY'::character varying])::text[])))
);

ALTER TABLE ONLY public.ai_token_budget_reservations
    ADD CONSTRAINT pk_ai_token_budget_reservations PRIMARY KEY (id);

ALTER TABLE ONLY public.ai_token_usage_periods
    ADD CONSTRAINT pk_ai_token_usage_periods PRIMARY KEY (id);

ALTER TABLE ONLY public.ai_token_budget_reservations
    ADD CONSTRAINT uq_ai_token_budget_reservations_execution UNIQUE (execution_id);

ALTER TABLE ONLY public.ai_token_usage_periods
    ADD CONSTRAINT uq_ai_token_usage_periods_identity UNIQUE (tenant_id, period_kind, period_start_utc);

CREATE INDEX ix_ai_token_budget_reservations_stale ON public.ai_token_budget_reservations USING btree (status, updated_at);

CREATE INDEX ix_ai_token_budget_reservations_tenant ON public.ai_token_budget_reservations USING btree (tenant_id);

CREATE INDEX ix_ai_token_usage_periods_end ON public.ai_token_usage_periods USING btree (period_end_utc);

ALTER TABLE ONLY public.ai_token_budget_reservations
    ADD CONSTRAINT fk_ai_token_budget_reservations_daily_period_id FOREIGN KEY (daily_period_id) REFERENCES ai_token_usage_periods(id) ON DELETE RESTRICT;

ALTER TABLE ONLY public.ai_token_budget_reservations
    ADD CONSTRAINT fk_ai_token_budget_reservations_execution_id FOREIGN KEY (execution_id) REFERENCES ai_executions(id) ON DELETE RESTRICT;

ALTER TABLE ONLY public.ai_token_budget_reservations
    ADD CONSTRAINT fk_ai_token_budget_reservations_monthly_period_id FOREIGN KEY (monthly_period_id) REFERENCES ai_token_usage_periods(id) ON DELETE RESTRICT;

CREATE TABLE ai_token_budget_resets (
    id UUID NOT NULL, 
    actor_account_id UUID NOT NULL, 
    tenant_id UUID, 
    period_kind VARCHAR(8) NOT NULL, 
    affected_tenants INTEGER NOT NULL, 
    cleared_tokens BIGINT NOT NULL, 
    details JSONB NOT NULL, 
    created_at TIMESTAMP WITH TIME ZONE NOT NULL, 
    CONSTRAINT pk_ai_token_budget_resets PRIMARY KEY (id), 
    CONSTRAINT ck_ai_token_budget_resets_kind CHECK (period_kind IN ('DAILY','MONTHLY','BOTH')), 
    CONSTRAINT ck_ai_token_budget_resets_counts CHECK (affected_tenants >= 0 AND cleared_tokens >= 0)
);

UPDATE alembic_version SET version_num='a9d3e5b7c214' WHERE alembic_version.version_num = 'c5a9d3e7f021';

COMMIT;

