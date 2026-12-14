from uuid import UUID

from sqlalchemy import Boolean, CheckConstraint, ForeignKey, Integer, String, UniqueConstraint, false
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base, IdentityTimestamps


class AiProvider(IdentityTimestamps, Base):
    __tablename__ = "ai_providers"
    __table_args__ = (
        UniqueConstraint("code", name="uq_ai_providers_code"),
        CheckConstraint("max_concurrency BETWEEN 1 AND 16", name="ck_ai_providers_max_concurrency"),
    )
    code: Mapped[str] = mapped_column(String(64))
    display_name: Mapped[str] = mapped_column(String(128))
    base_url: Mapped[str | None] = mapped_column(String(512))
    is_enabled: Mapped[bool] = mapped_column(Boolean, default=False, server_default=false())
    # Requests the model server runs at once: its OLLAMA_NUM_PARALLEL (or vLLM equivalent). Shared by every provider
    # registered for the same endpoint.
    max_concurrency: Mapped[int] = mapped_column(Integer, default=1, server_default="1")


class AiModel(IdentityTimestamps, Base):
    __tablename__ = "ai_models"
    __table_args__ = (
        UniqueConstraint("provider_id", "code", name="uq_ai_models_provider_code"),
        UniqueConstraint("provider_id", "provider_model_name", "model_kind", name="uq_ai_models_provider_identity"),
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
