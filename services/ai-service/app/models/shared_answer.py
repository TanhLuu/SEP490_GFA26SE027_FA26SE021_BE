"""Short-lived, tenant-scoped shared document answers."""
from datetime import datetime
from uuid import UUID

from sqlalchemy import DateTime, Index, String, Uuid
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base


class AiSharedAnswer(Base):
    __tablename__ = 'ai_shared_answers'
    __table_args__ = (Index('ix_ai_shared_answers_expires_at', 'expires_at'),)
    key: Mapped[str] = mapped_column(String(64), primary_key=True)
    tenant_id: Mapped[UUID] = mapped_column(Uuid, index=True)
    payload: Mapped[dict] = mapped_column(JSONB)
    expires_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
