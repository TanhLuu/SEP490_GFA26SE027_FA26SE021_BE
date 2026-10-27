"""Approved advisory derivatives only; no raw prompt/context/response envelope."""
from datetime import datetime
from uuid import UUID, uuid4

from sqlalchemy import CHAR, CheckConstraint, DateTime, ForeignKey, Index, Integer, String, Text, UniqueConstraint, Uuid, func, text
from sqlalchemy.orm import Mapped, mapped_column
from sqlalchemy.dialects.postgresql import JSONB

from app.db.base import Base, utc_now


class AiRecommendationExplanation(Base):
    __tablename__ = "ai_recommendation_explanations"
    __table_args__ = (
        UniqueConstraint("execution_id", name="uq_ai_recommendation_explanations_execution"),
        Index("uq_ai_recommendation_explanations_idempotency", "tenant_id", "recommendation_result_id", "idempotency_key", unique=True, postgresql_where=text("idempotency_key IS NOT NULL")),
        CheckConstraint("input_fingerprint ~ '^[0-9a-f]{64}$'", name="ck_ai_recommendation_explanations_input_hash"),
        CheckConstraint("explanation_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_recommendation_explanations_output_hash"),
        CheckConstraint("prompt_key ~ '[^[:space:]]' AND prompt_version ~ '[^[:space:]]'", name="ck_ai_recommendation_explanations_prompt"),
        CheckConstraint("explanation_text ~ '[^[:space:]]' AND char_length(explanation_text) <= 8000", name="ck_ai_recommendation_explanations_text"),
    )
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True, default=uuid4)
    tenant_id: Mapped[UUID] = mapped_column(Uuid)
    recommendation_run_id: Mapped[UUID] = mapped_column(ForeignKey("ai_recommendation_runs.id", ondelete="RESTRICT"), index=True)
    recommendation_result_id: Mapped[UUID] = mapped_column(ForeignKey("ai_recommendation_results.id", ondelete="RESTRICT"), index=True)
    execution_id: Mapped[UUID] = mapped_column(ForeignKey("ai_executions.id", ondelete="RESTRICT"))
    idempotency_key: Mapped[str | None] = mapped_column(String(128))
    input_fingerprint: Mapped[str] = mapped_column(CHAR(64))
    prompt_key: Mapped[str] = mapped_column(String(64))
    prompt_version: Mapped[str] = mapped_column(String(32))
    explanation_text: Mapped[str] = mapped_column(Text)
    explanation_sha256: Mapped[str] = mapped_column(CHAR(64))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())


class AiEngagementAnalysis(Base):
    __tablename__ = "ai_engagement_analyses"
    __table_args__ = (
        UniqueConstraint("execution_id", name="uq_ai_engagement_analyses_execution"),
        Index("uq_ai_engagement_analyses_idempotency", "tenant_id", "subject_type", "external_subject_id", "idempotency_key", unique=True, postgresql_where=text("idempotency_key IS NOT NULL")),
        Index("ix_ai_engagement_analyses_cache", "tenant_id", "subject_type", "external_subject_id", "cache_fingerprint", "cache_expires_at", postgresql_where=text("cache_fingerprint IS NOT NULL")),
        CheckConstraint("(cache_fingerprint IS NULL AND cache_expires_at IS NULL) OR (cache_fingerprint IS NOT NULL AND cache_fingerprint ~ '^[0-9a-f]{64}$' AND cache_expires_at IS NOT NULL)", name="ck_ai_engagement_analyses_cache"),
        CheckConstraint("request_fingerprint IS NULL OR request_fingerprint ~ '^[0-9a-f]{64}$'", name="ck_ai_engagement_analyses_request_hash"),
        CheckConstraint("btrim(subject_type) <> '' AND btrim(external_subject_id) <> '' AND btrim(subject_version) <> ''", name="ck_ai_engagement_analyses_subject"),
        CheckConstraint("input_fingerprint ~ '^[0-9a-f]{64}$'", name="ck_ai_engagement_analyses_input_hash"),
        CheckConstraint("context_fingerprint ~ '^[0-9a-f]{64}$'", name="ck_ai_engagement_analyses_context_hash"),
        CheckConstraint("rationale_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_engagement_analyses_output_hash"),
        CheckConstraint("retrieved_chunk_count >= 1 OR (retrieved_chunk_count = 0 AND prompt_key IN ('engagement-risk-v1', 'engagement-risk-v2', 'engagement-risk-v3'))", name="ck_ai_engagement_analyses_chunks"),
        CheckConstraint("prompt_key ~ '[^[:space:]]' AND prompt_version ~ '[^[:space:]]'", name="ck_ai_engagement_analyses_prompt"),
        CheckConstraint("engagement_level IN ('LOW','MEDIUM','HIGH','UNKNOWN')", name="ck_ai_engagement_analyses_level"),
        CheckConstraint("rationale_text ~ '[^[:space:]]' AND char_length(rationale_text) <= 8000", name="ck_ai_engagement_analyses_text"),
        CheckConstraint("assessment_json IS NULL OR (jsonb_typeof(assessment_json) = 'object' AND octet_length(assessment_json::text) <= 16384)", name="ck_ai_engagement_assessment"),
    )
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True, default=uuid4)
    tenant_id: Mapped[UUID] = mapped_column(Uuid)
    subject_type: Mapped[str] = mapped_column(String(64))
    external_subject_id: Mapped[str] = mapped_column(String(128))
    subject_version: Mapped[str] = mapped_column(String(128))
    execution_id: Mapped[UUID] = mapped_column(ForeignKey("ai_executions.id", ondelete="RESTRICT"))
    idempotency_key: Mapped[str | None] = mapped_column(String(128))
    input_fingerprint: Mapped[str] = mapped_column(CHAR(64))
    context_fingerprint: Mapped[str] = mapped_column(CHAR(64))
    retrieved_chunk_count: Mapped[int] = mapped_column(Integer)
    prompt_key: Mapped[str] = mapped_column(String(64))
    prompt_version: Mapped[str] = mapped_column(String(32))
    engagement_level: Mapped[str] = mapped_column(String(16))
    rationale_text: Mapped[str] = mapped_column(Text)
    rationale_sha256: Mapped[str] = mapped_column(CHAR(64))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())
    request_fingerprint: Mapped[str | None] = mapped_column(CHAR(64))
    cache_fingerprint: Mapped[str | None] = mapped_column(CHAR(64))
    cache_expires_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    assessment_json: Mapped[dict | None] = mapped_column(JSONB(none_as_null=True))
