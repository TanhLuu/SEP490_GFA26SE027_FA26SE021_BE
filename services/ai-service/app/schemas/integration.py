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
    subject_type: Literal["NEED"]
    external_subject_id: str = Field(min_length=1, max_length=128)
    subject_version: str = Field(min_length=1, max_length=128)
    query_text: str = Field(min_length=1, max_length=16000, repr=False)
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)
    # Optional caller-owned candidate namespace (e.g. "b2b:") and caller-side exclusions
    # (the subject owner, blocked or dismissed partners). Only narrows the tenant candidate set.
    candidate_id_prefix: str | None = Field(default=None, min_length=2, max_length=17, pattern=r"^[a-z0-9]{1,16}:$")
    exclude_external_candidate_ids: list[str] = Field(default_factory=list, max_length=1000)

    @field_validator("exclude_external_candidate_ids")
    @classmethod
    def exclusions(cls, value: list[str]) -> list[str]:
        if any(not item.strip() or len(item) > 128 or any(ord(c) < 32 or ord(c) == 127 for c in item) for item in value):
            raise ValueError("Excluded candidate identifiers must be nonblank symbolic identities")
        return sorted(set(value))


class ExplanationBody(TenantBody):
    recommendation_run_id: UUID
    recommendation_result_id: UUID
    subject_text: str = Field(min_length=1, max_length=24000, repr=False)
    matched_post_text: str | None = Field(default=None, min_length=1, max_length=8000, repr=False)


class RetrievalBody(TenantBody):
    retrieval_query: str = Field(min_length=1, max_length=2048, repr=False)
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)
    source_types: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)


class AssistantBody(RetrievalBody):
    association_document_ids: tuple[str, ...] | None = None
    no_evidence_message: str | None = Field(default=None, min_length=1, max_length=4000, repr=False)
    user_message: str = Field(min_length=1, max_length=16000, repr=False)
    conversation_id: UUID | None = None
    external_actor_id: str | None = Field(default=None, min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")


class ContextDocumentActivationBody(ContextDeactivationBody):
    external_document_id: str = Field(min_length=1, max_length=128)
    source_version: str = Field(min_length=1, max_length=128)
    is_active: bool


class ConversationBody(TenantBody):
    external_actor_id: str = Field(min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")


class ConversationCreateBody(ConversationBody):
    expires_at: datetime | None = None


class EngagementBody(RetrievalBody):
    external_source_ids: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)
    subject_type: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")
    external_subject_id: str = Field(min_length=1, max_length=128)
    subject_version: str = Field(min_length=1, max_length=128)
    interaction_summary: str = Field(min_length=1, max_length=24000, repr=False)
