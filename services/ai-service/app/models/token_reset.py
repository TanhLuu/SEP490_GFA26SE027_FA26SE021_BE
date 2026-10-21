"""Immutable administrator actions; execution and provider usage history is never reset."""
from datetime import datetime
from uuid import UUID

from sqlalchemy import BigInteger, CheckConstraint, DateTime, Integer, String, Uuid
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column
from app.db.base import Base, utc_now


class AiTokenBudgetReset(Base):
    __tablename__ = "ai_token_budget_resets"
    __table_args__ = (
        CheckConstraint("period_kind IN ('DAILY','MONTHLY','BOTH')", name="ck_ai_token_budget_resets_kind"),
        CheckConstraint("affected_tenants >= 0 AND cleared_tokens >= 0", name="ck_ai_token_budget_resets_counts"),
    )
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True)  # Caller operation ID, also the idempotency key.
    actor_account_id: Mapped[UUID] = mapped_column(Uuid)
    tenant_id: Mapped[UUID | None] = mapped_column(Uuid)
    period_kind: Mapped[str] = mapped_column(String(8))
    affected_tenants: Mapped[int] = mapped_column(Integer)
    cleared_tokens: Mapped[int] = mapped_column(BigInteger)
    details: Mapped[list] = mapped_column(JSONB)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now)
