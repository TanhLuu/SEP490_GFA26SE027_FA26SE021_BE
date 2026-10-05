"""Runtime tenant budgets and durable reservation accounting; preserve history."""
from alembic import op
import sqlalchemy as sa

revision = "b7d402ce18a9"
down_revision = "9bf31ea6c420"
branch_labels = None
depends_on = None


def upgrade():
    op.add_column("ai_tenant_configurations", sa.Column("daily_total_token_budget", sa.BigInteger(), nullable=True))
    op.add_column("ai_tenant_configurations", sa.Column("monthly_total_token_budget", sa.BigInteger(), nullable=True))
    op.create_check_constraint("ck_ai_tenant_configurations_daily_budget", "ai_tenant_configurations", "daily_total_token_budget > 0")
    op.create_check_constraint("ck_ai_tenant_configurations_monthly_budget", "ai_tenant_configurations", "monthly_total_token_budget > 0")
    op.create_table("ai_token_usage_periods",
        sa.Column("tenant_id", sa.Uuid(), nullable=False),
        sa.Column("period_kind", sa.String(8), nullable=False),
        sa.Column("period_start_utc", sa.DateTime(timezone=True), nullable=False),
        sa.Column("period_end_utc", sa.DateTime(timezone=True), nullable=False),
        sa.Column("used_tokens", sa.BigInteger(), server_default="0", nullable=False),
        sa.Column("reserved_tokens", sa.BigInteger(), server_default="0", nullable=False),
        sa.Column("id", sa.Uuid(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.Column("updated_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.CheckConstraint("period_kind IN ('DAILY','MONTHLY')", name="ck_ai_token_usage_periods_kind"),
        sa.CheckConstraint("period_end_utc > period_start_utc", name="ck_ai_token_usage_periods_dates"),
        sa.CheckConstraint("used_tokens >= 0 AND reserved_tokens >= 0", name="ck_ai_token_usage_periods_counters"),
        sa.PrimaryKeyConstraint("id", name="pk_ai_token_usage_periods"),
        sa.UniqueConstraint("tenant_id", "period_kind", "period_start_utc", name="uq_ai_token_usage_periods_identity"))
    op.create_index("ix_ai_token_usage_periods_end", "ai_token_usage_periods", ["period_end_utc"])
    op.create_table("ai_token_budget_reservations",
        sa.Column("execution_id", sa.Uuid(), nullable=False),
        sa.Column("tenant_id", sa.Uuid(), nullable=False),
        sa.Column("daily_period_id", sa.Uuid(), nullable=False),
        sa.Column("monthly_period_id", sa.Uuid(), nullable=False),
        sa.Column("estimated_input_tokens", sa.BigInteger(), nullable=False),
        sa.Column("reserved_output_tokens", sa.BigInteger(), nullable=False),
        sa.Column("reserved_total_tokens", sa.BigInteger(), nullable=False),
        sa.Column("final_accounted_tokens", sa.BigInteger(), nullable=True),
        sa.Column("accounting_source", sa.String(32), nullable=True),
        sa.Column("status", sa.String(16), nullable=False),
        sa.Column("finalized_at", sa.DateTime(timezone=True), nullable=True),
        sa.Column("id", sa.Uuid(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.Column("updated_at", sa.DateTime(timezone=True), server_default=sa.text("now()"), nullable=False),
        sa.CheckConstraint("status IN ('RESERVED','FINALIZED','RELEASED')", name="ck_ai_token_budget_reservations_status"),
        sa.CheckConstraint("estimated_input_tokens >= 0 AND reserved_output_tokens > 0 AND reserved_total_tokens = estimated_input_tokens + reserved_output_tokens", name="ck_ai_token_budget_reservations_amounts"),
        sa.CheckConstraint("final_accounted_tokens >= 0", name="ck_ai_token_budget_reservations_final_amount"),
        sa.CheckConstraint("(status = 'RESERVED' AND final_accounted_tokens IS NULL AND accounting_source IS NULL AND finalized_at IS NULL) OR (status = 'FINALIZED' AND final_accounted_tokens IS NOT NULL AND accounting_source IS NOT NULL AND accounting_source IN ('ACTUAL_PROVIDER_USAGE','ESTIMATED_RESERVATION') AND finalized_at IS NOT NULL) OR (status = 'RELEASED' AND final_accounted_tokens IS NOT NULL AND final_accounted_tokens = 0 AND accounting_source IS NULL AND finalized_at IS NOT NULL)", name="ck_ai_token_budget_reservations_state"),
        sa.ForeignKeyConstraint(["execution_id"], ["ai_executions.id"], name="fk_ai_token_budget_reservations_execution_id", ondelete="RESTRICT"),
        sa.ForeignKeyConstraint(["daily_period_id"], ["ai_token_usage_periods.id"], name="fk_ai_token_budget_reservations_daily_period_id", ondelete="RESTRICT"),
        sa.ForeignKeyConstraint(["monthly_period_id"], ["ai_token_usage_periods.id"], name="fk_ai_token_budget_reservations_monthly_period_id", ondelete="RESTRICT"),
        sa.PrimaryKeyConstraint("id", name="pk_ai_token_budget_reservations"),
        sa.UniqueConstraint("execution_id", name="uq_ai_token_budget_reservations_execution"))
    op.create_index("ix_ai_token_budget_reservations_stale", "ai_token_budget_reservations", ["status", "updated_at"])
    op.create_index("ix_ai_token_budget_reservations_tenant", "ai_token_budget_reservations", ["tenant_id"])


def downgrade():
    op.drop_table("ai_token_budget_reservations")
    op.drop_table("ai_token_usage_periods")
    op.drop_constraint("ck_ai_tenant_configurations_monthly_budget", "ai_tenant_configurations", type_="check")
    op.drop_constraint("ck_ai_tenant_configurations_daily_budget", "ai_tenant_configurations", type_="check")
    op.drop_column("ai_tenant_configurations", "monthly_total_token_budget")
    op.drop_column("ai_tenant_configurations", "daily_total_token_budget")
