from dataclasses import dataclass, field
from datetime import datetime, timezone
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator


class CandidateProjectionRequest(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    candidate_type: Literal["COMPANY"] = "COMPANY"
    external_candidate_id: str = Field(min_length=1, max_length=128)
    source_version: str = Field(min_length=1, max_length=128)
    display_name: str | None = Field(default=None, max_length=256, repr=False)
    profile_text: str = Field(min_length=1, max_length=100000, repr=False)
    expires_at: datetime | None = None

    @field_validator("external_candidate_id", "source_version", "display_name")
    @classmethod
    def metadata(cls, value: str | None) -> str | None:
        if value is not None and (not value.strip() or any(ord(c) < 32 or ord(c) == 127 for c in value)):
            raise ValueError("Candidate metadata must be nonblank and contain no control characters")
        return value

    @field_validator("expires_at")
    @classmethod
    def expiry(cls, value: datetime | None) -> datetime | None:
        if value is not None:
            if value.tzinfo is None or value.utcoffset() is None:
                raise ValueError("Expiry must be timezone-aware")
            return value.astimezone(timezone.utc)
        return value


class MatchRequest(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    subject_type: Literal["NEED", "OPPORTUNITY"]
    external_subject_id: str = Field(min_length=1, max_length=128)
    subject_version: str = Field(min_length=1, max_length=128)
    query_text: str = Field(min_length=1, max_length=16000, repr=False)
    idempotency_key: str | None = Field(default=None, min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)

    @field_validator("external_subject_id", "subject_version")
    @classmethod
    def metadata(cls, value: str) -> str:
        if not value.strip() or any(ord(c) < 32 or ord(c) == 127 for c in value):
            raise ValueError("Subject identifiers must be nonblank and contain no control characters")
        return value


@dataclass(frozen=True)
class CandidateProjectionResult:
    candidate_id: UUID
    profile_sha256: str
    duplicate: bool = False
    is_active: bool = True


@dataclass(frozen=True)
class PreparedMatch:
    request: MatchRequest = field(repr=False)
    query_text: str = field(repr=False)
    top_k: int


@dataclass(frozen=True)
class RankedCandidate:
    candidate_id: UUID
    external_candidate_id: str
    candidate_type: str
    source_version: str
    display_name: str | None
    rank: int
    score: float
    profile_sha256: str


@dataclass(frozen=True)
class Recommendation:
    candidate_id: UUID
    external_candidate_id: str
    candidate_type: str
    source_version: str
    display_name: str | None
    rank: int
    score: float
    score_kind: str = "LEXICAL_FTS"
    reason_code: str = "LEXICAL_MATCH"
    # Per-run identity is response metadata, not part of ranking-value equality.
    recommendation_result_id: UUID | None = field(default=None, compare=False)


@dataclass(frozen=True)
class RecommendationResponse:
    recommendation_run_id: UUID
    tenant_id: UUID
    subject_type: str
    external_subject_id: str
    subject_version: str
    duplicate: bool
    candidate_count: int
    recommendations: tuple[Recommendation, ...]
    status: str = "SUCCEEDED"
