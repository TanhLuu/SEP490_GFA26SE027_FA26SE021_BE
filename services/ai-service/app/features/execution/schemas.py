from dataclasses import dataclass, field
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator

ExecutionStatus = Literal["PENDING", "RUNNING", "SUCCEEDED", "FAILED", "CANCELLED"]


class Message(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    role: Literal["system", "user", "assistant"]
    content: str = Field(min_length=1, max_length=32768, repr=False)

    @field_validator("content")
    @classmethod
    def usable_text(cls, value: str) -> str:
        if not value.strip():
            raise ValueError("Message content must contain text")
        return value


class ExecutionRequest(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    tenant_id: UUID
    capability: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9._:-]+$")
    messages: tuple[Message, ...] = Field(min_length=1, max_length=64, repr=False)
    correlation_id: str = Field(min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")
    idempotency_key: str | None = Field(default=None, min_length=1, max_length=128, pattern=r"^[A-Za-z0-9._:-]+$")
    requested_max_output_tokens: int | None = Field(default=None, ge=1, le=2147483647, strict=True)

    @field_validator("messages")
    @classmethod
    def bounded_messages(cls, value: tuple[Message, ...]) -> tuple[Message, ...]:
        if sum(len(message.content.encode("utf-8")) for message in value) > 262144:
            raise ValueError("Total message size exceeds the execution contract")
        return value


@dataclass(frozen=True)
class ContextCitation:
    source_type: str
    external_source_id: str
    external_document_id: str
    title: str | None
    excerpt: str = field(repr=False)
    score: float
    source_version: str
    supports: tuple[str, ...] = field(default=(), repr=False)


@dataclass(frozen=True)
class DocumentReadCoverage:
    documents_selected: int
    documents_read: int
    chunks_read: int
    chunks_available: int | None
    read_calls: int
    partial: bool


@dataclass(frozen=True)
class ExecutionResult:
    execution_id: UUID | None
    status: ExecutionStatus
    # The model that produced this result now; never stored with the execution.
    model_id: UUID | None = None
    duplicate: bool = False
    content: str | None = field(default=None, repr=False)
    error_code: str | None = None
    retrieved_chunk_count: int | None = None
    history_message_count_used: int | None = None
    citations: tuple[ContextCitation, ...] = field(default=(), repr=False)
    no_evidence: bool = False
    embedding_identity: str | None = field(default=None, repr=False)
    output_repaired: bool = False
    read_coverage: DocumentReadCoverage | None = None
