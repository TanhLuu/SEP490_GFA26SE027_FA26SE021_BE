from datetime import datetime
from uuid import UUID

from sqlalchemy import BigInteger, Boolean, CheckConstraint, DateTime, String, Uuid, func
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base


class AiEntitlementProjection(Base):
    """Platform authority only. No config/usage ownership and no external FK."""
    __tablename__ = "ai_entitlement_projections"
    __table_args__ = (
        CheckConstraint("ai_token_policy IS NULL OR jsonb_typeof(ai_token_policy) = 'object'", name="ck_ai_entitlement_projections_token_policy"),
        CheckConstraint("ai_models IS NULL OR (jsonb_typeof(ai_models) = 'array' AND jsonb_array_length(ai_models) <= 8)", name="ck_ai_entitlement_projections_models"),
        CheckConstraint("capability_code = 'AI_ACCESS'", name="ck_ai_entitlement_projections_capability"),
        CheckConstraint("source_revision > 0", name="ck_ai_entitlement_projections_revision"),
        CheckConstraint("effective_until IS NULL OR effective_from IS NULL OR effective_until > effective_from", name="ck_ai_entitlement_projections_window"),
        CheckConstraint("NOT is_entitled OR (effective_until IS NOT NULL AND source_subscription_id IS NOT NULL AND source_plan_version_id IS NOT NULL)", name="ck_ai_entitlement_projections_allow"),
    )
    tenant_id: Mapped[UUID] = mapped_column(Uuid, primary_key=True)
    capability_code: Mapped[str] = mapped_column(String(120), primary_key=True)
    is_entitled: Mapped[bool] = mapped_column(Boolean)
    effective_from: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    effective_until: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    source_subscription_id: Mapped[UUID | None] = mapped_column(Uuid)
    source_plan_version_id: Mapped[UUID | None] = mapped_column(Uuid)
    ai_models: Mapped[list[dict] | None] = mapped_column(JSONB(none_as_null=True), nullable=True)
    ai_token_policy: Mapped[dict | None] = mapped_column(JSONB(none_as_null=True), nullable=True)
    source_revision: Mapped[int] = mapped_column(BigInteger)
    source_evaluated_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    synced_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
