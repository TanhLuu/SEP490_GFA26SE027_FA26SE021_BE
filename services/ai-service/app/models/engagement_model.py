"""Platform-wide registry of trained member non-renewal classifiers; one revision is active at a time."""
from datetime import datetime
from uuid import UUID, uuid4

from sqlalchemy import Boolean, CheckConstraint, DateTime, Float, Index, Integer, String, Uuid, func, text
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.orm import Mapped, mapped_column

from app.db.base import Base, utc_now


class AiEngagementModel(Base):
    __tablename__ = "ai_engagement_models"
    __table_args__ = (
        Index("uq_ai_engagement_models_active", "is_active", unique=True, postgresql_where=text("is_active")),
        CheckConstraint("selected_algorithm IN ('logistic_regression','random_forest')", name="ck_ai_engagement_models_algorithm"),
        CheckConstraint("threshold > 0 AND threshold < 1", name="ck_ai_engagement_models_threshold"),
        CheckConstraint("training_rows > 0 AND positive_rows > 0 AND positive_rows < training_rows", name="ck_ai_engagement_models_rows"),
        CheckConstraint("source IN ('SYNTHETIC','CSV','OBSERVED')", name="ck_ai_engagement_models_source"),
        CheckConstraint("threshold_source IN ('TRAINED','MANUAL')", name="ck_ai_engagement_models_threshold_source"),
        CheckConstraint("trained_threshold > 0 AND trained_threshold < 1", name="ck_ai_engagement_models_trained_threshold"),
        CheckConstraint("jsonb_typeof(parameters) = 'object' AND jsonb_typeof(threshold_curve) = 'array'", name="ck_ai_engagement_models_settings_json"),
    )
    id: Mapped[UUID] = mapped_column(Uuid, primary_key=True, default=uuid4)
    model_version: Mapped[str] = mapped_column(String(64), unique=True)
    feature_version: Mapped[str] = mapped_column(String(32))
    selected_algorithm: Mapped[str] = mapped_column(String(32))
    threshold: Mapped[float] = mapped_column(Float)
    # Suggested by training (max F1 on validation); threshold differs only after an administrator moved it.
    trained_threshold: Mapped[float] = mapped_column(Float)
    threshold_source: Mapped[str] = mapped_column(String(8), default="TRAINED")
    threshold_curve: Mapped[list] = mapped_column(JSONB, default=list)
    source: Mapped[str] = mapped_column(String(16))
    parameters: Mapped[dict] = mapped_column(JSONB, default=dict)
    created_by_account_id: Mapped[UUID | None] = mapped_column(Uuid, nullable=True)
    logistic_regression: Mapped[dict] = mapped_column(JSONB)
    random_forest: Mapped[dict] = mapped_column(JSONB)
    metrics: Mapped[dict] = mapped_column(JSONB)
    training_rows: Mapped[int] = mapped_column(Integer)
    positive_rows: Mapped[int] = mapped_column(Integer)
    synthetic: Mapped[bool] = mapped_column(Boolean)
    is_active: Mapped[bool] = mapped_column(Boolean, default=False)
    trained_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utc_now, server_default=func.now())
