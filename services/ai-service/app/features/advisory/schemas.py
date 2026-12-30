from dataclasses import dataclass, field
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator


class AdvisoryRequest(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    correlation_id: str = Field(min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")
    idempotency_key: str | None = Field(default=None, min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")


class ExplanationRequest(AdvisoryRequest):
    recommendation_run_id: UUID
    recommendation_result_id: UUID
    subject_text: str = Field(min_length=1, max_length=24000, repr=False)
    matched_post_text: str | None = Field(default=None, min_length=1, max_length=8000, repr=False)
    matched_post_id: UUID | None = None
    matched_post_version: int | None = Field(default=None, ge=0, strict=True)


class GroundedAdvisoryRequest(AdvisoryRequest):
    retrieval_query: str = Field(min_length=1, max_length=2048, repr=False)
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)
    source_types: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)


class AssistantRequest(GroundedAdvisoryRequest):
    document_selection_ids: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=5)

    @field_validator('document_selection_ids')
    @classmethod
    def selected_documents(cls, value):
        if value is None: return None
        canonical=tuple(sorted(str(UUID(identity)) for identity in value))
        if len(set(canonical)) != len(canonical): raise ValueError('Duplicate document selection')
        return canonical

    association_document_ids: tuple[str, ...] | None = None
    no_evidence_message: str | None = Field(default=None, min_length=1, max_length=4000, repr=False)
    user_message: str = Field(min_length=1, repr=False)
    conversation_id: UUID | None = None
    external_actor_id: str | None = Field(default=None, min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")


class EngagementRequest(GroundedAdvisoryRequest):
    # Unused by MEMBERSHIP_ASSESSMENT, which is written from the member's own figures.
    retrieval_query: str | None = Field(default=None, min_length=1, max_length=2048, repr=False)
    external_source_ids: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)
    subject_type: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")
    external_subject_id: str = Field(min_length=1, max_length=128)
    subject_version: str = Field(min_length=1, max_length=128)
    interaction_summary: str = Field(min_length=1, max_length=24000, repr=False)

    @field_validator("external_subject_id", "subject_version")
    @classmethod
    def symbolic_identity(cls, value: str) -> str:
        if not value.strip() or any(ord(char) < 32 or ord(char) == 127 for char in value):
            raise ValueError("Subject identity must be nonblank without control characters")
        return value


@dataclass(frozen=True)
class ExplanationResult:
    explanation_id: UUID
    execution_id: UUID
    explanation_text: str = field(repr=False)
    explanation_sha256: str
    duplicate: bool


@dataclass(frozen=True)
class EngagementResult:
    analysis_id: UUID
    execution_id: UUID
    engagement_level: str
    rationale_text: str = field(repr=False)
    rationale_sha256: str
    context_fingerprint: str
    retrieved_chunk_count: int
    duplicate: bool
    assessment: dict | None = field(default=None, repr=False)
