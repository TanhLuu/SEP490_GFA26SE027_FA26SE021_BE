from datetime import datetime
from uuid import UUID

from sqlalchemy import CheckConstraint, DateTime, ForeignKey, Index, Integer, String, Uuid, text
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base, IdentityTimestamps


class AiExecution(IdentityTimestamps, Base):
    """Execution metadata only; no prompt, response or raw context retention."""
    __tablename__ = "ai_executions"
    __table_args__ = (
        CheckConstraint("status IN ('PENDING', 'RUNNING', 'SUCCEEDED', 'FAILED', 'CANCELLED')", name="ck_ai_executions_status"),
        CheckConstraint("input_tokens >= 0", name="ck_ai_executions_input_tokens"),
        CheckConstraint("output_tokens >= 0", name="ck_ai_executions_output_tokens"),
        CheckConstraint("total_tokens >= 0", name="ck_ai_executions_total_tokens"),
        CheckConstraint("completed_at >= started_at", name="ck_ai_executions_time_order"),
        CheckConstraint("retrieved_chunk_count >= 0", name="ck_ai_executions_retrieved_chunk_count"),
        CheckConstraint("(prompt_key IS NULL AND prompt_version IS NULL) OR (prompt_key IS NOT NULL AND prompt_version IS NOT NULL AND prompt_key ~ '[^[:space:]]' AND prompt_version ~ '[^[:space:]]')", name="ck_ai_executions_prompt_pair"),
        Index("uq_ai_executions_tenant_capability_idempotency", "tenant_id", "capability", "idempotency_key",
              unique=True, postgresql_where=text("idempotency_key IS NOT NULL")),
        Index("ix_ai_executions_tenant_id", "tenant_id"),
        Index("ix_ai_executions_correlation_id", "correlation_id"),
    )
    tenant_id: Mapped[UUID] = mapped_column(Uuid)  # External identifier, never an external FK.
    capability: Mapped[str] = mapped_column(String(64))
    provider_id: Mapped[UUID | None] = mapped_column(ForeignKey("ai_providers.id", ondelete="RESTRICT"))
    model_id: Mapped[UUID | None] = mapped_column(ForeignKey("ai_models.id", ondelete="RESTRICT"))
    correlation_id: Mapped[str] = mapped_column(String(128))
    idempotency_key: Mapped[str | None] = mapped_column(String(128))
    request_fingerprint: Mapped[str | None] = mapped_column(String(64))
    context_fingerprint: Mapped[str | None] = mapped_column(String(64))
    retrieved_chunk_count: Mapped[int | None] = mapped_column(Integer)
    prompt_key: Mapped[str | None] = mapped_column(String(64))
    prompt_version: Mapped[str | None] = mapped_column(String(32))
    status: Mapped[str] = mapped_column(String(16))
    started_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    completed_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    input_tokens: Mapped[int | None] = mapped_column(Integer)
    output_tokens: Mapped[int | None] = mapped_column(Integer)
    total_tokens: Mapped[int | None] = mapped_column(Integer)
    error_code: Mapped[str | None] = mapped_column(String(64))
    resolution_kind: Mapped[str | None] = mapped_column(String(16))
    provider_attempts: Mapped[int | None] = mapped_column(Integer)
    policy_version: Mapped[int | None] = mapped_column(Integer)
