from datetime import datetime
from uuid import UUID

from sqlalchemy import BigInteger, CheckConstraint, DateTime, ForeignKey, Index, String, UniqueConstraint, Uuid
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base, IdentityTimestamps


class AiTokenUsagePeriod(IdentityTimestamps, Base):
    __tablename__ = "ai_token_usage_periods"
    __table_args__ = (
        UniqueConstraint("tenant_id", "period_kind", "period_start_utc", name="uq_ai_token_usage_periods_identity"),
        CheckConstraint("period_kind IN ('DAILY','MONTHLY')", name="ck_ai_token_usage_periods_kind"),
        CheckConstraint("period_end_utc > period_start_utc", name="ck_ai_token_usage_periods_dates"),
        CheckConstraint("used_tokens >= 0 AND reserved_tokens >= 0", name="ck_ai_token_usage_periods_counters"),
        Index("ix_ai_token_usage_periods_end", "period_end_utc"),
    )
    tenant_id: Mapped[UUID] = mapped_column(Uuid)  # External identity; never an external FK.
    period_kind: Mapped[str] = mapped_column(String(8))
    period_start_utc: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    period_end_utc: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    used_tokens: Mapped[int] = mapped_column(BigInteger, default=0, server_default="0")
    reserved_tokens: Mapped[int] = mapped_column(BigInteger, default=0, server_default="0")


class AiTokenBudgetReservation(IdentityTimestamps, Base):
    __tablename__ = "ai_token_budget_reservations"
    __table_args__ = (
        UniqueConstraint("execution_id", name="uq_ai_token_budget_reservations_execution"),
        CheckConstraint("status IN ('RESERVED','FINALIZED','RELEASED')", name="ck_ai_token_budget_reservations_status"),
        CheckConstraint("estimated_input_tokens >= 0 AND reserved_output_tokens >= 0 AND reserved_total_tokens = estimated_input_tokens + reserved_output_tokens", name="ck_ai_token_budget_reservations_amounts"),
        CheckConstraint("final_accounted_tokens >= 0", name="ck_ai_token_budget_reservations_final_amount"),
        CheckConstraint("(status = 'RESERVED' AND final_accounted_tokens IS NULL AND accounting_source IS NULL AND finalized_at IS NULL) OR (status = 'FINALIZED' AND final_accounted_tokens IS NOT NULL AND accounting_source IS NOT NULL AND accounting_source IN ('ACTUAL_PROVIDER_USAGE','ESTIMATED_RESERVATION') AND finalized_at IS NOT NULL) OR (status = 'RELEASED' AND final_accounted_tokens IS NOT NULL AND final_accounted_tokens = 0 AND accounting_source IS NULL AND finalized_at IS NOT NULL)", name="ck_ai_token_budget_reservations_state"),
        Index("ix_ai_token_budget_reservations_stale", "status", "updated_at"),
        Index("ix_ai_token_budget_reservations_tenant", "tenant_id"),
    )
    execution_id: Mapped[UUID] = mapped_column(ForeignKey("ai_executions.id", ondelete="RESTRICT"))
    tenant_id: Mapped[UUID] = mapped_column(Uuid)
    daily_period_id: Mapped[UUID] = mapped_column(ForeignKey("ai_token_usage_periods.id", ondelete="RESTRICT"))
    monthly_period_id: Mapped[UUID] = mapped_column(ForeignKey("ai_token_usage_periods.id", ondelete="RESTRICT"))
    estimated_input_tokens: Mapped[int] = mapped_column(BigInteger)
    reserved_output_tokens: Mapped[int] = mapped_column(BigInteger)
    reserved_total_tokens: Mapped[int] = mapped_column(BigInteger)
    final_accounted_tokens: Mapped[int | None] = mapped_column(BigInteger)
    accounting_source: Mapped[str | None] = mapped_column(String(32))
    status: Mapped[str] = mapped_column(String(16))
    finalized_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
