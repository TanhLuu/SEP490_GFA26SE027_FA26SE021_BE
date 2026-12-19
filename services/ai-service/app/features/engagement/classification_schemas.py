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
    # Events / surveys and votes open to the member in the window (None = not reported); used by v2 models.
    events_offered: int | None = Count
    community_offered: int | None = Count


Mean = Field(ge=0, le=1_000_000, allow_inf_nan=False)


class AssociationAverages(BaseModel):
    """The association's average member over the same window: mean counts of the members it scores (v2 models)."""
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    members: int = Field(ge=1, le=1_000_000)
    events_attended: float = Mean
    events_offered: float = Mean
    community_participations: float = Mean
    community_offered: float = Mean
    b2b_activity: float = Mean
    total_activity: float = Mean


class ClassifyBody(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    members: tuple[MemberSignals, ...] = Field(min_length=1, max_length=500)
    # The association's own alert threshold; None uses the model's.
    threshold: float | None = Field(default=None, ge=0.05, le=0.95)
    # None: every member is compared with an average member (neutral).
    association: AssociationAverages | None = None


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
    # True when the served probability is calibrated to observed frequencies (of the training data).
    calibrated: bool = False


class ClassifyResult(BaseModel):
    model: ModelInfo
    members: list[ClassifiedMember]
