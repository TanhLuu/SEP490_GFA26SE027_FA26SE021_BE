"""Minimal durable SA cache reset audit; contains no cached/user content."""
from datetime import datetime
from uuid import UUID
from sqlalchemy import DateTime, Uuid
from sqlalchemy.orm import Mapped, mapped_column
from app.db.base import Base


class AiCacheReset(Base):
    __tablename__ = 'ai_cache_resets'
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True)
    tenant_id: Mapped[UUID | None] = mapped_column(Uuid)
    actor_account_id: Mapped[UUID] = mapped_column(Uuid)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
