from dataclasses import dataclass, field
from datetime import datetime, timezone
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator


class CandidatePostProjection(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    external_post_id: UUID
    direction: Literal["BUY", "SELL"]
    post_version: int = Field(ge=0, strict=True)
    content: str = Field(min_length=1, max_length=16000, repr=False)
    category_code: str | None = Field(default=None, max_length=50, pattern=r"^[A-Z0-9_]+$")
    parent_category_code: str | None = Field(default=None, max_length=50, pattern=r"^[A-Z0-9_]+$")


class CandidateProjectionRequest(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    candidate_type: Literal["COMPANY"] = "COMPANY"
    external_candidate_id: str = Field(min_length=1, max_length=128)
    source_version: str = Field(min_length=1, max_length=128)
    display_name: str | None = Field(default=None, max_length=256, repr=False)
    profile_text: str = Field(min_length=1, max_length=100000, repr=False)
    expires_at: datetime | None = None
    posts: list[CandidatePostProjection] | None = Field(default=None, max_length=2000, repr=False)

    @field_validator("posts")
    @classmethod
    def distinct_posts(cls, value):
        if value is not None and len({post.external_post_id for post in value}) != len(value):
            raise ValueError("Post identifiers must be unique")
        return value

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
    owner_company_id: UUID
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    subject_type: Literal["NEED"]
    external_subject_id: str = Field(min_length=1, max_length=128)
    subject_version: str = Field(min_length=1, max_length=128)
    query_text: str = Field(min_length=1, max_length=16000, repr=False)
    idempotency_key: str | None = Field(default=None, min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)
    # Optional caller-owned candidate namespace (e.g. "b2b:") and caller-side exclusions
    # (the subject owner, blocked or dismissed partners). Only narrows the tenant candidate set.
    candidate_id_prefix: str | None = Field(default=None, min_length=2, max_length=17, pattern=r"^[a-z0-9]{1,16}:$")
    exclude_external_candidate_ids: list[str] = Field(default_factory=list, max_length=1000)
    # Direction of the subject post: only opposite-direction posts substantiate directed trade matches.
    subject_direction: Literal["BUY", "SELL"] | None = None
    category_code: str | None = Field(default=None, max_length=50, pattern=r"^[A-Z0-9_]+$")
    parent_category_code: str | None = Field(default=None, max_length=50, pattern=r"^[A-Z0-9_]+$")

    @field_validator("exclude_external_candidate_ids")
    @classmethod
    def exclusions(cls, value: list[str]) -> list[str]:
        if any(not item.strip() or len(item) > 128 or any(ord(c) < 32 or ord(c) == 127 for c in item) for item in value):
            raise ValueError("Excluded candidate identifiers must be nonblank symbolic identities")
        return sorted(set(value))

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
    matched_unit_id: UUID | None = None
    matched_post_id: str | None = None
    matched_post_version: int | None = None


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
    matched_unit_id: UUID | None = None
    matched_post_id: str | None = None
    matched_post_version: int | None = None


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
