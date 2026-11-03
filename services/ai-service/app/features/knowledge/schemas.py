from dataclasses import dataclass, field
from datetime import datetime, timezone
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator

from app.features.execution.schemas import ExecutionRequest


class ContextIngestionRequest(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    source_type: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")
    external_source_id: str = Field(min_length=1, max_length=128)
    external_document_id: str = Field(min_length=1, max_length=128)
    source_version: str = Field(min_length=1, max_length=128)
    title: str | None = Field(default=None, max_length=256, repr=False)
    content: str = Field(min_length=1, max_length=1000000, repr=False)
    expires_at: datetime | None = None

    @field_validator("external_source_id", "external_document_id", "source_version", "title")
    @classmethod
    def identifiers(cls, value: str | None) -> str | None:
        if value is not None and (not value.strip() or any(ord(char) < 32 or ord(char) == 127 for char in value)):
            raise ValueError("Context metadata must be nonblank and contain no control characters")
        return value

    @field_validator("expires_at")
    @classmethod
    def utc_expiry(cls, value: datetime | None) -> datetime | None:
        if value is not None:
            if value.tzinfo is None or value.utcoffset() is None:
                raise ValueError("Expiry must be timezone-aware")
            return value.astimezone(timezone.utc)
        return value


class RetrievalRequest(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    query: str = Field(min_length=1, max_length=2048, repr=False)
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)
    source_types: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)

    external_source_ids: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)
    association_document_ids: tuple[str, ...] | None = None

    @field_validator("external_source_ids")
    @classmethod
    def source_identities(cls, value):
        if value is not None and any(not x.strip() or len(x) > 128 or any(ord(c) < 32 for c in x) for x in value):
            raise ValueError("Invalid context source identity")
        return tuple(sorted(set(value))) if value is not None else None

    @field_validator("query")
    @classmethod
    def query_text(cls, value: str) -> str:
        value = value.strip()
        if not value or "\x00" in value:
            raise ValueError("Retrieval query must contain usable text")
        return value

    @field_validator("source_types")
    @classmethod
    def source_categories(cls, value: tuple[str, ...] | None) -> tuple[str, ...] | None:
        import re
        if value is not None:
            if any(re.fullmatch(r"[A-Za-z0-9._:-]{1,64}", item) is None for item in value):
                raise ValueError("Source categories must be symbolic names")
            return tuple(sorted(set(value)))
        return value


class GroundedExecutionRequest(ExecutionRequest):
    association_document_ids: tuple[str, ...] | None = None
    external_source_ids: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)
    retrieval_query: str = Field(min_length=1, max_length=2048, repr=False)
    top_k: int | None = Field(default=None, ge=1, le=100, strict=True)
    source_types: tuple[str, ...] | None = Field(default=None, min_length=1, max_length=32)


@dataclass(frozen=True)
class IngestionResult:
    source_id: UUID
    document_id: UUID
    chunk_count: int
    content_sha256: str
    duplicate: bool = False


@dataclass(frozen=True)
class ContextHit:
    chunk_id: UUID
    document_id: UUID
    source_id: UUID
    source_type: str
    external_source_id: str
    external_document_id: str
    source_version: str
    title: str | None
    chunk_index: int
    content: str = field(repr=False)
    content_sha256: str
    score: float
