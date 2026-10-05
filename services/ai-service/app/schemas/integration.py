"""Narrow HTTP DTOs: headers carry correlation/idempotency, never body overrides."""
from datetime import datetime
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator
from typing import Literal


class TenantBody(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID

    @field_validator("*", mode="after")
    @classmethod
    def safe_identifiers(cls, value, info):
        if isinstance(value, str) and info.field_name in {"source_type", "external_source_id", "external_candidate_id", "external_subject_id", "source_version", "subject_version"}:
            if not value.strip() or any(ord(c) < 32 or ord(c) == 127 for c in value):
                raise ValueError("Invalid symbolic identity")
        return value


class ContextDeactivationBody(TenantBody):
    source_type: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")
    external_source_id: str = Field(min_length=1, max_length=128)


class CandidateDeactivationBody(TenantBody):
    external_candidate_id: str = Field(min_length=1, max_length=128)


class CandidateBody(CandidateDeactivationBody):
    source_version: str = Field(min_length=1, max_length=128)
    display_name: str | None = Field(default=None, max_length=256, repr=False)
    profile_text: str = Field(min_length=1, max_length=100000, repr=False)
    expires_at: datetime | None = None


class RecommendationBody(TenantBody):
    subject_type: Literal["NEED", "OPPORTUNITY"]
    external_subject_id: str = Field(min_length=1, max_length=128)
    subject_version: str = Field(min_length=1, max_length=128)
    query_text: str = Field(min_length=1, max_length=16000, repr=False)
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)


class ExplanationBody(TenantBody):
    recommendation_run_id: UUID
    recommendation_result_id: UUID
    subject_text: str = Field(min_length=1, max_length=24000, repr=False)


class RetrievalBody(TenantBody):
    retrieval_query: str = Field(min_length=1, max_length=2048, repr=False)
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)
    source_types: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)


class AssistantBody(RetrievalBody):
    user_message: str = Field(min_length=1, max_length=16000, repr=False)
    conversation_id: UUID | None = None
    external_actor_id: str | None = Field(default=None, min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")


class ConversationBody(TenantBody):
    external_actor_id: str = Field(min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")


class ConversationCreateBody(ConversationBody):
    expires_at: datetime | None = None


class EngagementBody(RetrievalBody):
    subject_type: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")
    external_subject_id: str = Field(min_length=1, max_length=128)
    subject_version: str = Field(min_length=1, max_length=128)
    interaction_summary: str = Field(min_length=1, max_length=24000, repr=False)
