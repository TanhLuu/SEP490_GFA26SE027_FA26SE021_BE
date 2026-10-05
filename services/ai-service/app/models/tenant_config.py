from uuid import UUID

from sqlalchemy import Boolean, CheckConstraint, ForeignKey, Integer, UniqueConstraint, Uuid, true
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base, IdentityTimestamps


class AiTenantConfiguration(IdentityTimestamps, Base):
    __tablename__ = "ai_tenant_configurations"
    __table_args__ = (
        UniqueConstraint("tenant_id", name="uq_ai_tenant_configurations_tenant_id"),
        CheckConstraint("max_output_tokens > 0", name="ck_ai_tenant_configurations_max_output_tokens"),
    )
    tenant_id: Mapped[UUID] = mapped_column(Uuid)  # Tenant context is not authorization.
    default_provider_id: Mapped[UUID | None] = mapped_column(ForeignKey("ai_providers.id", ondelete="RESTRICT"))
    default_model_id: Mapped[UUID | None] = mapped_column(ForeignKey("ai_models.id", ondelete="RESTRICT"))
    is_enabled: Mapped[bool] = mapped_column(Boolean, default=True, server_default=true())
    max_output_tokens: Mapped[int | None] = mapped_column(Integer)
