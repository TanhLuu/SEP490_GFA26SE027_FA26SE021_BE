"""Remove obsolete usage accounting from association storage.

Down restores the structure only. Deleted accounting requires an approved backup restore.
"""
from alembic import op

revision = 'c6b0d4e8f122'
down_revision = 'b2f4c7e1a903'
branch_labels = None
depends_on = None


def upgrade():
    op.execute('DROP TABLE IF EXISTS ai_token_budget_reservations')
    op.execute('DROP TABLE IF EXISTS ai_token_usage_periods')
    op.execute('ALTER TABLE ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_input_tokens')
    op.execute('ALTER TABLE ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_output_tokens')
    op.execute('ALTER TABLE ai_executions DROP CONSTRAINT IF EXISTS ck_ai_executions_total_tokens')
    op.execute('ALTER TABLE ai_executions DROP COLUMN IF EXISTS input_tokens')
    op.execute('ALTER TABLE ai_executions DROP COLUMN IF EXISTS output_tokens')
    op.execute('ALTER TABLE ai_executions DROP COLUMN IF EXISTS total_tokens')


def downgrade():
    op.execute('ALTER TABLE ai_executions ADD COLUMN input_tokens integer')
    op.execute('ALTER TABLE ai_executions ADD COLUMN output_tokens integer')
    op.execute('ALTER TABLE ai_executions ADD COLUMN total_tokens integer')
    op.execute('ALTER TABLE ai_executions ADD CONSTRAINT ck_ai_executions_input_tokens CHECK (input_tokens >= 0)')
    op.execute('ALTER TABLE ai_executions ADD CONSTRAINT ck_ai_executions_output_tokens CHECK (output_tokens >= 0)')
    op.execute('ALTER TABLE ai_executions ADD CONSTRAINT ck_ai_executions_total_tokens CHECK (total_tokens >= 0)')
    op.execute("CREATE TABLE ai_token_budget_reservations (\n    execution_id uuid NOT NULL,\n    tenant_id uuid NOT NULL,\n    daily_period_id uuid NOT NULL,\n    monthly_period_id uuid NOT NULL,\n    estimated_input_tokens bigint NOT NULL,\n    reserved_output_tokens bigint NOT NULL,\n    reserved_total_tokens bigint NOT NULL,\n    final_accounted_tokens bigint,\n    accounting_source character varying(32),\n    status character varying(16) NOT NULL,\n    finalized_at timestamp with time zone,\n    id uuid NOT NULL,\n    created_at timestamp with time zone DEFAULT now() NOT NULL,\n    updated_at timestamp with time zone DEFAULT now() NOT NULL,\n    CONSTRAINT ck_ai_token_budget_reservations_amounts CHECK (((estimated_input_tokens >= 0) AND (reserved_output_tokens >= 0) AND (reserved_total_tokens = (estimated_input_tokens + reserved_output_tokens)))),\n    CONSTRAINT ck_ai_token_budget_reservations_final_amount CHECK ((final_accounted_tokens >= 0)),\n    CONSTRAINT ck_ai_token_budget_reservations_state CHECK (((((status)::text = 'RESERVED'::text) AND (final_accounted_tokens IS NULL) AND (accounting_source IS NULL) AND (finalized_at IS NULL)) OR (((status)::text = 'FINALIZED'::text) AND (final_accounted_tokens IS NOT NULL) AND (accounting_source IS NOT NULL) AND ((accounting_source)::text = ANY ((ARRAY['ACTUAL_PROVIDER_USAGE'::character varying, 'ESTIMATED_RESERVATION'::character varying])::text[])) AND (finalized_at IS NOT NULL)) OR (((status)::text = 'RELEASED'::text) AND (final_accounted_tokens IS NOT NULL) AND (final_accounted_tokens = 0) AND (accounting_source IS NULL) AND (finalized_at IS NOT NULL)))),\n    CONSTRAINT ck_ai_token_budget_reservations_status CHECK (((status)::text = ANY ((ARRAY['RESERVED'::character varying, 'FINALIZED'::character varying, 'RELEASED'::character varying])::text[])))\n)")
    op.execute("CREATE TABLE ai_token_usage_periods (\n    tenant_id uuid NOT NULL,\n    period_kind character varying(8) NOT NULL,\n    period_start_utc timestamp with time zone NOT NULL,\n    period_end_utc timestamp with time zone NOT NULL,\n    used_tokens bigint DEFAULT '0'::bigint NOT NULL,\n    reserved_tokens bigint DEFAULT '0'::bigint NOT NULL,\n    id uuid NOT NULL,\n    created_at timestamp with time zone DEFAULT now() NOT NULL,\n    updated_at timestamp with time zone DEFAULT now() NOT NULL,\n    CONSTRAINT ck_ai_token_usage_periods_counters CHECK (((used_tokens >= 0) AND (reserved_tokens >= 0))),\n    CONSTRAINT ck_ai_token_usage_periods_dates CHECK ((period_end_utc > period_start_utc)),\n    CONSTRAINT ck_ai_token_usage_periods_kind CHECK (((period_kind)::text = ANY ((ARRAY['DAILY'::character varying, 'MONTHLY'::character varying])::text[])))\n)")
    op.execute('ALTER TABLE ONLY ai_token_budget_reservations\n    ADD CONSTRAINT pk_ai_token_budget_reservations PRIMARY KEY (id)')
    op.execute('ALTER TABLE ONLY ai_token_usage_periods\n    ADD CONSTRAINT pk_ai_token_usage_periods PRIMARY KEY (id)')
    op.execute('ALTER TABLE ONLY ai_token_budget_reservations\n    ADD CONSTRAINT uq_ai_token_budget_reservations_execution UNIQUE (execution_id)')
    op.execute('ALTER TABLE ONLY ai_token_usage_periods\n    ADD CONSTRAINT uq_ai_token_usage_periods_identity UNIQUE (tenant_id, period_kind, period_start_utc)')
    op.execute('CREATE INDEX ix_ai_token_budget_reservations_stale ON ai_token_budget_reservations USING btree (status, updated_at)')
    op.execute('CREATE INDEX ix_ai_token_budget_reservations_tenant ON ai_token_budget_reservations USING btree (tenant_id)')
    op.execute('CREATE INDEX ix_ai_token_usage_periods_end ON ai_token_usage_periods USING btree (period_end_utc)')
    op.execute('ALTER TABLE ONLY ai_token_budget_reservations\n    ADD CONSTRAINT fk_ai_token_budget_reservations_daily_period_id FOREIGN KEY (daily_period_id) REFERENCES ai_token_usage_periods(id) ON DELETE RESTRICT')
    op.execute('ALTER TABLE ONLY ai_token_budget_reservations\n    ADD CONSTRAINT fk_ai_token_budget_reservations_execution_id FOREIGN KEY (execution_id) REFERENCES ai_executions(id) ON DELETE RESTRICT')
    op.execute('ALTER TABLE ONLY ai_token_budget_reservations\n    ADD CONSTRAINT fk_ai_token_budget_reservations_monthly_period_id FOREIGN KEY (monthly_period_id) REFERENCES ai_token_usage_periods(id) ON DELETE RESTRICT')
