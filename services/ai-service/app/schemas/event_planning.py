"""Bounded transient snapshots and advisory proposals; never Event state."""
from typing import Annotated, Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, StringConstraints, model_validator

from app.schemas.execution import ExecutionStatus

Text = Annotated[str, StringConstraints(strip_whitespace=True, min_length=1, max_length=1000)]
Label = Annotated[str, StringConstraints(strip_whitespace=True, min_length=1, max_length=200)]
EventFormat = Literal["OFFLINE", "ONLINE", "HYBRID", "UNSPECIFIED"]
Count = Annotated[int, Field(ge=0, le=2147483647, strict=True)]


class BoundedModel(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)


class MemberSegment(BoundedModel):
    label: Label
    count: Count | None = None
    description: Text | None = Field(default=None, repr=False)


class HistoricalEvent(BoundedModel):
    title: Label
    event_format: EventFormat | None = None
    registrations: Count | None = None
    attendance: Count | None = None
    summary: Text | None = Field(default=None, repr=False)


class BusinessSignal(BoundedModel):
    source_type: Literal["NEED", "OPPORTUNITY"]
    summary: Text = Field(repr=False)


class EventPlanningContext(BoundedModel):
    member_segments: list[MemberSegment] = Field(default_factory=list, max_length=20)
    historical_events: list[HistoricalEvent] = Field(default_factory=list, max_length=10)
    business_signals: list[BusinessSignal] = Field(default_factory=list, max_length=20)


class EventPlanningBody(BoundedModel):
    tenant_id: UUID
    objective: str = Field(min_length=1, max_length=4000, repr=False)
    event_format: EventFormat = "UNSPECIFIED"
    preferred_period: Label | None = None
    expected_attendees: int | None = Field(default=None, ge=1, le=2147483647, strict=True)
    constraints: list[Text] = Field(default_factory=list, max_length=10, repr=False)
    audience_hints: list[Text] = Field(default_factory=list, max_length=10, repr=False)
    context: EventPlanningContext | None = Field(default=None, repr=False)

    @model_validator(mode="after")
    def bounded_snapshot(self):
        if not self.objective.strip() or len(self.model_dump_json().encode("utf-8")) > 24000:
            raise ValueError("Invalid or oversized planning snapshot")
        return self


class AgendaItem(BoundedModel):
    title: Label
    description: Text | None = None
    duration_minutes: int | None = Field(default=None, ge=1, le=1440, strict=True)


class TargetAudience(BoundedModel):
    segment: Label
    reason: Text


class EventPlanProposal(BoundedModel):
    title: Label
    summary: Text
    recommended_topics: list[Label] = Field(min_length=1, max_length=12)
    agenda: list[AgendaItem] = Field(min_length=1, max_length=20)
    target_audience: list[TargetAudience] = Field(min_length=1, max_length=20)
    planning_checklist: list[Text] = Field(min_length=1, max_length=30)
    risks: list[Text] = Field(min_length=1, max_length=20)
    rationale: Text


class EventPlanningResponse(BoundedModel):
    execution_id: UUID
    status: ExecutionStatus
    duplicate: bool
    prompt_key: Literal["event.planning"] = "event.planning"
    prompt_version: Literal["v1"] = "v1"
    advisory: Literal[True] = True
    human_review_required: Literal[True] = True
    # Same transient-output replay contract as stateless assistant: metadata
    # only, even if the original provider call succeeded. No durable plan body.
    proposal: EventPlanProposal | None
    error_code: str | None = None
