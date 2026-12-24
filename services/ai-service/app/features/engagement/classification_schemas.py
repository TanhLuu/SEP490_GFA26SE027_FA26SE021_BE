"""Wire contract of member non-renewal classification (Insights → AI). Counts only, no names or text."""
from datetime import datetime
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator

Count = Field(strict=True, default=None, ge=0, le=1_000_000)


class MemberSignals(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    subject_id: UUID
    events_attended: int | None = Count
    community_participations: int | None = Count
    b2b_posts_published: int | None = Count
    b2b_connections_made: int | None = Count
    event_opportunities: int | None = Count
    community_opportunities: int | None = Count
    older_total: int | None = Field(strict=True, default=None, ge=0, le=4_000_000)
    previous_total: int = Field(strict=True, ge=0, le=4_000_000)
    days_to_term_end: int | None = Field(strict=True, default=None, ge=0, le=3650)


class ClassifyBody(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    members: tuple[MemberSignals, ...] = Field(min_length=1, max_length=500)
    # The Super Admin's shared alert threshold; None uses the one suggested by training.
    threshold: float | None = Field(default=None, ge=0.05, le=0.95)

    @field_validator("members")
    @classmethod
    def unique_members(cls, members):
        if len({m.subject_id for m in members}) != len(members):
            raise ValueError("Repeated subject in classification batch.")
        return members


class Reason(BaseModel):
    feature: str
    effect: Literal["RAISES", "LOWERS"]
    weight: float


class ClassifiedMember(BaseModel):
    subject_id: UUID
    classification: Literal["NEEDS_ATTENTION", "NORMAL", "INSUFFICIENT_DATA"]
    probability: float | None
    reasons: list[Reason]


class ModelInfo(BaseModel):
    model_version: str
    threshold: float
    applied_threshold: float
    synthetic: bool
    trained_at: datetime
    training_rows: int
    test_metrics: dict[str, float]


class ModelView(BaseModel):
    """The model as the Super Admin sees it; the coefficients stay in the service."""
    model_config = ConfigDict(from_attributes=True)
    model_version: str
    source: str
    synthetic: bool
    trained_at: datetime
    threshold: float
    threshold_curve: list[dict[str, float]]
    metrics: dict
    parameters: dict
    training_rows: int
    positive_rows: int


class ClassifyResult(BaseModel):
    model: ModelInfo
    members: list[ClassifiedMember]
