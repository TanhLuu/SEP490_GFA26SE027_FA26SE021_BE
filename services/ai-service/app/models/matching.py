"""Derived COMPANY projections and advisory recommendations, never domain truth."""
from datetime import datetime
from uuid import UUID, uuid4

from sqlalchemy import BigInteger, Boolean, CHAR, CheckConstraint, Computed, DateTime, Float, ForeignKey, Index, Integer, String, Text, UniqueConstraint, Uuid, func, text, true
from sqlalchemy.dialects.postgresql import TSVECTOR
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base, IdentityTimestamps, utc_now
from app.models.context import ContextVectorType


class AiMatchCandidate(IdentityTimestamps, Base):
    __tablename__ = "ai_match_candidates"
    __table_args__ = (
        UniqueConstraint("tenant_id", "candidate_type", "external_candidate_id", "source_version", name="uq_ai_match_candidates_version"),
        Index("uq_ai_match_candidates_current", "tenant_id", "candidate_type", "external_candidate_id", unique=True, postgresql_where=text("is_active")),
        Index("ix_ai_match_candidates_search_vector", "search_vector", postgresql_using="gin"),
        CheckConstraint("candidate_type = 'COMPANY'", name="ck_ai_match_candidates_type"),
        CheckConstraint("btrim(external_candidate_id) <> ''", name="ck_ai_match_candidates_external_id"),
        CheckConstraint("btrim(source_version) <> ''", name="ck_ai_match_candidates_version"),
        CheckConstraint("profile_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_match_candidates_hash"),
        CheckConstraint("profile_text ~ '[^[:space:]]' AND char_length(profile_text) <= 100000", name="ck_ai_match_candidates_profile"),
    )
    tenant_id: Mapped[UUID] = mapped_column(Uuid)  # External ID, never an FK.
    candidate_type: Mapped[str] = mapped_column(String(32))
    external_candidate_id: Mapped[str] = mapped_column(String(128))  # No Company FK.
    source_version: Mapped[str] = mapped_column(String(128))
    display_name: Mapped[str | None] = mapped_column(String(256))
    profile_text: Mapped[str] = mapped_column(Text)
    profile_sha256: Mapped[str] = mapped_column(CHAR(64))
    is_active: Mapped[bool] = mapped_column(Boolean, default=True, server_default=true())
    expires_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    search_vector: Mapped[str] = mapped_column(TSVECTOR, Computed("to_tsvector('simple'::regconfig, profile_text)", persisted=True))


class AiMatchUnit(Base):
    """One short, searchable part of a candidate projection: the company profile, or one of its business posts.
    Matching compares the subject with each unit, so a long profile never truncates a relevant post."""
    __tablename__ = "ai_match_units"
    __table_args__ = (
        UniqueConstraint("candidate_id", "unit_index", name="uq_ai_match_units_position"),
        Index("ix_ai_match_units_search_vector", "search_vector", postgresql_using="gin"),
        CheckConstraint("unit_index >= 0", name="ck_ai_match_units_index"),
        CheckConstraint("kind IN ('PROFILE', 'POST')", name="ck_ai_match_units_kind"),
        CheckConstraint("(kind = 'PROFILE' AND direction IS NULL) OR (kind = 'POST' AND direction IN ('BUY', 'SELL'))", name="ck_ai_match_units_direction"),
        CheckConstraint("content ~ '[^[:space:]]' AND char_length(content) <= 4000", name="ck_ai_match_units_content"),
        CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_match_units_hash"),
    )
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True, default=uuid4)
    candidate_id: Mapped[UUID] = mapped_column(ForeignKey("ai_match_candidates.id", ondelete="CASCADE"), index=True)
    unit_index: Mapped[int] = mapped_column(Integer)
    kind: Mapped[str] = mapped_column(String(16))
    direction: Mapped[str | None] = mapped_column(String(8))
    external_post_id: Mapped[str | None] = mapped_column(String(128))
    post_version: Mapped[int | None] = mapped_column(BigInteger)
    category_code: Mapped[str | None] = mapped_column(String(50))
    parent_category_code: Mapped[str | None] = mapped_column(String(50))
    content: Mapped[str] = mapped_column(Text)
    content_sha256: Mapped[str] = mapped_column(CHAR(64))
    search_vector: Mapped[str] = mapped_column(TSVECTOR, Computed("to_tsvector('simple'::regconfig, content)", persisted=True))


class AiMatchUnitEmbedding(Base):
    """Vector of a match unit for one embedding model; computed once and reused while the unit is unchanged."""
    __tablename__ = "ai_match_unit_embeddings"
    __table_args__ = (CheckConstraint("vector_dims(embedding) > 0", name="ck_ai_match_unit_embeddings_dimension"),)
    unit_id: Mapped[UUID] = mapped_column(ForeignKey("ai_match_units.id", ondelete="CASCADE"), primary_key=True)
    model_id: Mapped[UUID] = mapped_column(ForeignKey("ai_models.id", ondelete="RESTRICT"), primary_key=True, index=True)
    model_identity: Mapped[str] = mapped_column(CHAR(64), primary_key=True)
    embedding: Mapped[list[float]] = mapped_column(ContextVectorType())
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())


class AiRecommendationRun(IdentityTimestamps, Base):
    __tablename__ = "ai_recommendation_runs"
    __table_args__ = (
        Index("uq_ai_recommendation_runs_idempotency", "tenant_id", "subject_type", "external_subject_id", "idempotency_key", unique=True, postgresql_where=text("idempotency_key IS NOT NULL")),
        Index("ix_ai_recommendation_runs_tenant_id", "tenant_id"),
        CheckConstraint("subject_type = 'NEED'", name="ck_ai_recommendation_runs_subject"),
        CheckConstraint("btrim(external_subject_id) <> ''", name="ck_ai_recommendation_runs_external_id"),
        CheckConstraint("btrim(subject_version) <> ''", name="ck_ai_recommendation_runs_version"),
        CheckConstraint("query_sha256 ~ '^[0-9a-f]{64}$'", name="ck_ai_recommendation_runs_query_hash"),
        CheckConstraint("request_fingerprint ~ '^[0-9a-f]{64}$'", name="ck_ai_recommendation_runs_request_hash"),
        CheckConstraint("candidate_set_fingerprint ~ '^[0-9a-f]{64}$'", name="ck_ai_recommendation_runs_set_hash"),
        CheckConstraint("top_k BETWEEN 1 AND 100", name="ck_ai_recommendation_runs_top_k"),
        CheckConstraint("status IN ('RUNNING', 'SUCCEEDED', 'FAILED')", name="ck_ai_recommendation_runs_status"),
        CheckConstraint("candidate_count >= 0 AND candidate_count <= top_k", name="ck_ai_recommendation_runs_count"),
        CheckConstraint("(status = 'RUNNING' AND completed_at IS NULL) OR (status IN ('SUCCEEDED', 'FAILED') AND completed_at IS NOT NULL)", name="ck_ai_recommendation_runs_completion"),
        CheckConstraint("completed_at >= started_at", name="ck_ai_recommendation_runs_time_order"),
    )
    tenant_id: Mapped[UUID] = mapped_column(Uuid)
    subject_type: Mapped[str] = mapped_column(String(32))
    external_subject_id: Mapped[str] = mapped_column(String(128))
    subject_version: Mapped[str] = mapped_column(String(128))
    query_sha256: Mapped[str] = mapped_column(CHAR(64))
    request_fingerprint: Mapped[str] = mapped_column(CHAR(64))
    candidate_set_fingerprint: Mapped[str] = mapped_column(CHAR(64))
    idempotency_key: Mapped[str | None] = mapped_column(String(128))
    top_k: Mapped[int] = mapped_column(Integer)
    status: Mapped[str] = mapped_column(String(16))
    candidate_count: Mapped[int] = mapped_column(Integer)
    error_code: Mapped[str | None] = mapped_column(String(64))
    started_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    completed_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))


class AiRecommendationResult(Base):
    __tablename__ = "ai_recommendation_results"
    __table_args__ = (
        UniqueConstraint("recommendation_run_id", "rank", name="uq_ai_recommendation_results_rank"),
        UniqueConstraint("recommendation_run_id", "candidate_id", name="uq_ai_recommendation_results_candidate"),
        CheckConstraint("rank >= 1", name="ck_ai_recommendation_results_rank"),
        CheckConstraint("score >= 0 AND score < 'Infinity'::double precision", name="ck_ai_recommendation_results_score"),
        CheckConstraint("score_kind IN ('LEXICAL_FTS', 'EMBEDDING_COSINE')", name="ck_ai_recommendation_results_kind"),
        CheckConstraint("reason_code IN ('LEXICAL_MATCH', 'SEMANTIC_MATCH')", name="ck_ai_recommendation_results_reason"),
    )
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True, default=uuid4)
    recommendation_run_id: Mapped[UUID] = mapped_column(ForeignKey("ai_recommendation_runs.id", ondelete="RESTRICT"))
    candidate_id: Mapped[UUID] = mapped_column(ForeignKey("ai_match_candidates.id", ondelete="RESTRICT"), index=True)
    matched_unit_id: Mapped[UUID | None] = mapped_column(ForeignKey("ai_match_units.id", ondelete="SET NULL"), nullable=True, index=True)
    rank: Mapped[int] = mapped_column(Integer)
    score: Mapped[float] = mapped_column(Float)
    score_kind: Mapped[str] = mapped_column(String(32))
    reason_code: Mapped[str] = mapped_column(String(64))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())
