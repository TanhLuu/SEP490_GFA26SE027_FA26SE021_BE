"""Wire contract of member non-renewal classification (Insights → AI). Counts only, no names or text."""
from datetime import datetime
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field

Count = Field(default=None, ge=0, le=1_000_000)


class MemberSignals(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    subject_id: UUID
    events_attended: int | None = Count
    community_participations: int | None = Count
    b2b_posts_published: int | None = Count
    b2b_connections_made: int | None = Count
    previous_total: int = Field(ge=0, le=4_000_000)
    days_to_term_end: int | None = Field(default=None, ge=0, le=3650)


class ClassifyBody(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    members: tuple[MemberSignals, ...] = Field(min_length=1, max_length=500)
    # The association's own alert threshold; None uses the model's.
    threshold: float | None = Field(default=None, ge=0.05, le=0.95)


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
    algorithm: str
    threshold: float
    applied_threshold: float
    synthetic: bool
    trained_at: datetime
    training_rows: int
    test_metrics: dict[str, float]


class ClassifyResult(BaseModel):
    model: ModelInfo
    members: list[ClassifiedMember]
