from uuid import UUID

from sqlalchemy import Boolean, CheckConstraint, ForeignKey, Integer, String, UniqueConstraint, false, text
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base, IdentityTimestamps


class AiProvider(IdentityTimestamps, Base):
    __tablename__ = "ai_providers"
    __table_args__ = (
        UniqueConstraint("code", name="uq_ai_providers_code"),
        CheckConstraint("provider_kind IN ('REMOTE', 'LOCAL')", name="ck_ai_providers_kind"),
        CheckConstraint("adapter_type = 'OPENAI_COMPATIBLE'", name="ck_ai_providers_adapter_type"),
    )
    code: Mapped[str] = mapped_column(String(64))
    display_name: Mapped[str] = mapped_column(String(128))
    provider_kind: Mapped[str] = mapped_column(String(16))
    adapter_type: Mapped[str] = mapped_column(
        String(32), default="OPENAI_COMPATIBLE", server_default=text("'OPENAI_COMPATIBLE'")
    )
    base_url: Mapped[str | None] = mapped_column(String(512))
    secret_reference: Mapped[str | None] = mapped_column(String(255))
    is_enabled: Mapped[bool] = mapped_column(Boolean, default=False, server_default=false())


class AiModel(IdentityTimestamps, Base):
    __tablename__ = "ai_models"
    __table_args__ = (
        UniqueConstraint("provider_id", "code", name="uq_ai_models_provider_code"),
        UniqueConstraint("provider_id", "provider_model_name", name="uq_ai_models_provider_identity"),
        CheckConstraint("model_kind IN ('CHAT', 'EMBEDDING')", name="ck_ai_models_kind"),
        CheckConstraint("context_window > 0", name="ck_ai_models_context_window"),
        CheckConstraint("max_output_tokens > 0", name="ck_ai_models_max_output_tokens"),
    )
    provider_id: Mapped[UUID] = mapped_column(ForeignKey("ai_providers.id", ondelete="RESTRICT"))
    code: Mapped[str] = mapped_column(String(64))
    display_name: Mapped[str] = mapped_column(String(128))
    provider_model_name: Mapped[str] = mapped_column(String(128))
    model_kind: Mapped[str] = mapped_column(String(32))
    context_window: Mapped[int | None] = mapped_column(Integer)
    max_output_tokens: Mapped[int | None] = mapped_column(Integer)
    is_enabled: Mapped[bool] = mapped_column(Boolean, default=False, server_default=false())
