"""Short-lived scoped application data; never provider envelopes or RAG bundles."""
from datetime import datetime
from uuid import UUID, uuid4

from sqlalchemy import Boolean, CHAR, CheckConstraint, DateTime, ForeignKey, Index, Integer, String, Text, UniqueConstraint, func, text
from sqlalchemy.orm import Mapped, mapped_column
from sqlalchemy.dialects.postgresql import JSONB
from app.db.base import Base, IdentityTimestamps, utc_now


class AiConversation(IdentityTimestamps, Base):
    __tablename__ = "ai_conversations"
    __table_args__ = (
        CheckConstraint("owner_service_subject ~ '^[A-Za-z0-9._:-]{1,128}$'", name="ck_ai_conversations_owner"),
        CheckConstraint("external_actor_id ~ '^[A-Za-z0-9._:-]{1,128}$'", name="ck_ai_conversations_actor"),
        CheckConstraint("expires_at > created_at AND expires_at <= created_at + interval '90 days'", name="ck_ai_conversations_expiry"),
        Index("ix_ai_conversations_ownership", "tenant_id", "owner_service_subject", "external_actor_id"),
        Index("ix_ai_conversations_active_expiry", "is_active", "expires_at"),
        Index("ix_ai_conversations_retention", "updated_at"),
    )
    tenant_id: Mapped[UUID] = mapped_column()
    owner_service_subject: Mapped[str] = mapped_column(String(128))
    external_actor_id: Mapped[str] = mapped_column(String(128))
    is_active: Mapped[bool] = mapped_column(Boolean, default=True, server_default=text("true"))
    expires_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))


class AiConversationMessage(Base):
    __tablename__ = "ai_conversation_messages"
    __table_args__ = (
        UniqueConstraint("conversation_id", "sequence_number", name="uq_ai_conversation_messages_sequence"),
        UniqueConstraint("conversation_id", "execution_id", "role", name="uq_ai_conversation_messages_turn"),
        CheckConstraint("sequence_number > 0", name="ck_ai_conversation_messages_sequence"),
        CheckConstraint("role IN ('USER','ASSISTANT')", name="ck_ai_conversation_messages_role"),
        CheckConstraint("content ~ '[^[:space:]]' AND char_length(content) <= 8000", name="ck_ai_conversation_messages_content"),
        CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_conversation_messages_hash"),
        Index("ix_ai_conversation_messages_execution", "execution_id"),
    )
    id: Mapped[UUID] = mapped_column(primary_key=True, default=uuid4)
    conversation_id: Mapped[UUID] = mapped_column(ForeignKey("ai_conversations.id", ondelete="RESTRICT"))
    sequence_number: Mapped[int] = mapped_column(Integer)
    role: Mapped[str] = mapped_column(String(16))
    content: Mapped[str] = mapped_column(Text)
    content_sha256: Mapped[str] = mapped_column(CHAR(64))
    citations: Mapped[list] = mapped_column(JSONB, default=list, server_default=text("'[]'::jsonb"))
    execution_id: Mapped[UUID] = mapped_column(ForeignKey("ai_executions.id", ondelete="RESTRICT"))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())
