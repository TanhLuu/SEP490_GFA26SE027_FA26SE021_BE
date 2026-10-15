"""AI-owned derived context; tenant identifiers never reference an external DB."""
from datetime import datetime
from uuid import UUID, uuid4

from sqlalchemy import Boolean, CHAR, CheckConstraint, Computed, DateTime, ForeignKey, Index, Integer, String, Text, UniqueConstraint, Uuid, func, text, true
from sqlalchemy.dialects.postgresql import TSVECTOR
from sqlalchemy.orm import Mapped, mapped_column
from sqlalchemy.types import UserDefinedType

from app.db.base import Base, IdentityTimestamps, utc_now


class AiContextSource(IdentityTimestamps, Base):
    __tablename__ = "ai_context_sources"
    __table_args__ = (
        UniqueConstraint("tenant_id", "source_type", "external_source_id", name="uq_ai_context_sources_identity"),
        CheckConstraint("btrim(source_type) <> ''", name="ck_ai_context_sources_type"),
        CheckConstraint("btrim(external_source_id) <> ''", name="ck_ai_context_sources_external_id"),
        Index("ix_ai_context_sources_tenant_id", "tenant_id"),
    )
    tenant_id: Mapped[UUID] = mapped_column(Uuid)
    source_type: Mapped[str] = mapped_column(String(64))
    external_source_id: Mapped[str] = mapped_column(String(128))
    display_name: Mapped[str | None] = mapped_column(String(256))
    is_active: Mapped[bool] = mapped_column(Boolean, default=True, server_default=true())


class AiContextDocument(IdentityTimestamps, Base):
    __tablename__ = "ai_context_documents"
    __table_args__ = (
        UniqueConstraint("source_id", "external_document_id", "source_version", name="uq_ai_context_documents_version"),
        CheckConstraint("btrim(external_document_id) <> ''", name="ck_ai_context_documents_external_id"),
        CheckConstraint("btrim(source_version) <> ''", name="ck_ai_context_documents_version"),
        CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_context_documents_hash"),
        Index("uq_ai_context_documents_current", "source_id", "external_document_id", unique=True, postgresql_where=text("is_active")),
    )
    source_id: Mapped[UUID] = mapped_column(ForeignKey("ai_context_sources.id", ondelete="RESTRICT"))
    external_document_id: Mapped[str] = mapped_column(String(128))
    source_version: Mapped[str] = mapped_column(String(128))
    title: Mapped[str | None] = mapped_column(String(256))
    content_sha256: Mapped[str] = mapped_column(CHAR(64))
    is_active: Mapped[bool] = mapped_column(Boolean, default=True, server_default=true())
    expires_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))


class AiContextChunk(Base):
    __tablename__ = "ai_context_chunks"
    __table_args__ = (
        UniqueConstraint("document_id", "chunk_index", name="uq_ai_context_chunks_position"),
        CheckConstraint("chunk_index >= 0", name="ck_ai_context_chunks_index"),
        CheckConstraint("character_count > 0", name="ck_ai_context_chunks_count"),
        CheckConstraint("character_count = char_length(content)", name="ck_ai_context_chunks_length"),
        CheckConstraint("token_estimate >= 0", name="ck_ai_context_chunks_tokens"),
        CheckConstraint("content ~ '[^[:space:]]'", name="ck_ai_context_chunks_content"),
        CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_context_chunks_hash"),
        Index("ix_ai_context_chunks_search_vector", "search_vector", postgresql_using="gin"),
    )
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True, default=uuid4)
    document_id: Mapped[UUID] = mapped_column(ForeignKey("ai_context_documents.id", ondelete="RESTRICT"))
    chunk_index: Mapped[int] = mapped_column(Integer)
    content: Mapped[str] = mapped_column(Text)
    content_sha256: Mapped[str] = mapped_column(CHAR(64))
    character_count: Mapped[int] = mapped_column(Integer)
    token_estimate: Mapped[int | None] = mapped_column(Integer)
    search_vector: Mapped[str] = mapped_column(TSVECTOR, Computed("to_tsvector('simple'::regconfig, content)", persisted=True))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())


class ContextVectorType(UserDefinedType):
    cache_ok = True

    def get_col_spec(self, **kw):
        return "vector"

    def bind_processor(self, dialect):
        return lambda value: "[" + ",".join(str(float(item)) for item in value) + "]"


class AiContextEmbedding(Base):
    __tablename__ = "ai_context_embeddings"
    __table_args__ = (CheckConstraint("vector_dims(embedding) > 0", name="ck_ai_context_embeddings_dimension"),)
    chunk_id: Mapped[UUID] = mapped_column(ForeignKey("ai_context_chunks.id", ondelete="CASCADE"), primary_key=True)
    model_id: Mapped[UUID] = mapped_column(ForeignKey("ai_models.id", ondelete="RESTRICT"), primary_key=True)
    model_identity: Mapped[str] = mapped_column(CHAR(64), primary_key=True)
    embedding: Mapped[list[float]] = mapped_column(ContextVectorType())
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())
