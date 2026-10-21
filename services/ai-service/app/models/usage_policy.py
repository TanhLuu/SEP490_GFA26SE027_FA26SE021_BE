"""Global, immutable administrator policy revisions and short-lived shared answers."""
from datetime import datetime
from uuid import UUID

from sqlalchemy import CheckConstraint, DateTime, Index, Integer, String, Uuid
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base


class AiUsagePolicyRevision(Base):
    __tablename__ = 'ai_usage_policy_revisions'
    __table_args__ = (CheckConstraint('version > 0', name='ck_ai_usage_policy_version'),)
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True)
    version: Mapped[int] = mapped_column(Integer, unique=True)
    actor_account_id: Mapped[UUID] = mapped_column(Uuid)
    restored_from: Mapped[int | None] = mapped_column(Integer)
    configuration: Mapped[dict] = mapped_column(JSONB)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))


class AiSharedAnswer(Base):
    __tablename__ = 'ai_shared_answers'
    __table_args__ = (Index('ix_ai_shared_answers_expires_at', 'expires_at'),)
    key: Mapped[str] = mapped_column(String(64), primary_key=True)
    tenant_id: Mapped[UUID] = mapped_column(Uuid, index=True)
    payload: Mapped[dict] = mapped_column(JSONB)
    expires_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
