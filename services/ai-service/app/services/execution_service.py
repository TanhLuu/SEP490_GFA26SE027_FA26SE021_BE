import asyncio
import hashlib
import json
from dataclasses import replace
from typing import Awaitable, Callable
from uuid import UUID, uuid4

from sqlalchemy import select, update
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.exc import SQLAlchemyError
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models import AiExecution
from app.providers.base import ProviderCompletion, ProviderTransport
from app.prompts.registry import PromptContract
from app.schemas.execution import ExecutionRequest, ExecutionResult
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_grounding import ExecutionGrounding
from app.services.model_selector import ModelSelector, PostgresModelRepository, SelectedModel
from app.services.secret_resolver import EnvironmentSecretResolver, SecretResolver
from app.services.output_validation import OutputValidator
from app.services.token_budget import TokenBudget, lock_tenant
from app.services.entitlement import require_entitlement

SuccessWriter = Callable[[AsyncSession, UUID, str], Awaitable[None]]


def request_fingerprint(request: ExecutionRequest, selection: SelectedModel, grounding: ExecutionGrounding | None = None, prompt: PromptContract | None = None, response_schema: dict | None = None) -> str | None:
    if request.idempotency_key is None:
        return None
    semantic_input = {
        "tenant_id": str(request.tenant_id), "capability": request.capability,
        "provider_id": str(selection.provider_id), "model_id": str(selection.model_id),
        "provider_model_name": selection.provider_model_name, "base_url": selection.base_url,
        "messages": [message.model_dump() for message in request.messages],
        "max_output_tokens": selection.max_output_tokens,
    }
    if grounding is not None:
        semantic_input["grounding"] = {
            "context_fingerprint": grounding.context_fingerprint,
            "retrieval_query": grounding.retrieval_query,
            "top_k": grounding.top_k, "source_types": grounding.source_types,
        }
    if prompt is not None:
        semantic_input["prompt_contract"] = {"key": prompt.key, "version": prompt.version}
    if response_schema is not None:
        semantic_input["response_schema"] = response_schema
    # Hash only; input text and provider secrets never become persistence payloads.
    return hashlib.sha256(json.dumps(semantic_input, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")).hexdigest()


class ExecutionService:
    def __init__(self, database: Database, selector: ModelSelector, transport: ProviderTransport, secrets: SecretResolver, settings: Settings | None = None):
        self.database, self.selector, self.transport, self.secrets = database, selector, transport, secrets
        self.budget = TokenBudget(database, settings or Settings(AI_ENVIRONMENT="Test"))

    async def execute(self, request: ExecutionRequest, *, grounding: ExecutionGrounding | None = None,
                      prompt: PromptContract | None = None, validator: OutputValidator | None = None,
                      success_writer: SuccessWriter | None = None, request_identity: str | None = None,
                      response_schema: dict | None = None) -> ExecutionResult:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions() as session:
                await require_entitlement(session, request.tenant_id)
            selection = await self.selector.select(request)
            # Internal conversation orchestration supplies a stable caller-input
            # hash so replay does not depend on history grown by the original turn.
            fingerprint = request_identity if request_identity is not None else request_fingerprint(request, selection, grounding, prompt, response_schema)
            claim = await self._claim(request, selection, fingerprint, grounding, prompt)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
        if isinstance(claim, ExecutionResult):
            return claim
        claim, output_cap = claim
        selection = replace(selection, max_output_tokens=output_cap)
        completion = None
        try:
            credential = self.secrets.resolve(selection.secret_reference)
            # Transaction A is committed and no ORM connection/transaction is
            # held during provider I/O. Conversation orchestration may separately
            # hold a dedicated session advisory-lock connection (no transaction).
            completion = await self.transport.complete(selection, request.messages, credential, response_schema=response_schema)
            if validator is not None:
                completion = replace(completion, content=validator.validate(completion.content))
        except asyncio.CancelledError:
            try:
                await asyncio.shield(self._finish(claim, "CANCELLED", ErrorCode.CANCELLED, completion=completion))
            except Exception:
                pass  # Best effort; bounded stale recovery repairs a surviving claim.
            raise
        except ExecutionError as failure:
            code = validator.failure_code if validator is not None and failure.code == ErrorCode.INVALID_RESPONSE else failure.code
            await self._finish(claim, "FAILED", code, completion=completion)
            raise ExecutionError(code, claim) from None
        except Exception:
            await self._finish(claim, "FAILED", ErrorCode.UNAVAILABLE, completion=completion)
            raise ExecutionError(ErrorCode.UNAVAILABLE, claim) from None
        finally:
            credential = None  # Limit the resolved credential reference lifetime.
        try:
            await self._finish(claim, "SUCCEEDED", completion=completion, success_writer=success_writer)
        except asyncio.CancelledError:
            try:
                await asyncio.shield(self._finish(claim, "CANCELLED", ErrorCode.CANCELLED, completion=completion))
            except Exception:
                pass
            raise
        except Exception:
            if success_writer is not None:
                # The success/result transaction rolled back together. Never
                # automatically repeat the already-completed provider operation.
                await self._finish(claim, "FAILED", ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE, completion=completion)
                raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE, claim) from None
            raise
        return ExecutionResult(claim, "SUCCEEDED", selection.provider_id, selection.model_id,
                               content=completion.content, input_tokens=completion.input_tokens,
                               output_tokens=completion.output_tokens, total_tokens=completion.total_tokens,
                               retrieved_chunk_count=grounding.retrieved_chunk_count if grounding else None)

    async def _claim(self, request: ExecutionRequest, selection: SelectedModel, fingerprint: str | None, grounding: ExecutionGrounding | None = None, prompt: PromptContract | None = None) -> tuple[UUID, int] | ExecutionResult:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        identity = uuid4()
        async with self.database.sessions.begin() as session:
            await lock_tenant(session, request.tenant_id)
            await require_entitlement(session, request.tenant_id)
            statement = insert(AiExecution).values(
                id=identity, tenant_id=request.tenant_id, capability=request.capability,
                provider_id=selection.provider_id, model_id=selection.model_id,
                correlation_id=request.correlation_id, idempotency_key=request.idempotency_key,
                request_fingerprint=fingerprint, status="RUNNING", started_at=utc_now(),
                context_fingerprint=grounding.context_fingerprint if grounding else None,
                retrieved_chunk_count=grounding.retrieved_chunk_count if grounding else None,
                prompt_key=prompt.key if prompt else None, prompt_version=prompt.version if prompt else None,
            ).on_conflict_do_nothing(
                index_elements=[AiExecution.tenant_id, AiExecution.capability, AiExecution.idempotency_key],
                index_where=AiExecution.idempotency_key.is_not(None),
            ).returning(AiExecution.id)
            inserted = await session.scalar(statement)
            if inserted is not None:
                cap = await self.budget.reserve(session, inserted, request, selection.max_output_tokens)
                return inserted, cap
            # PostgreSQL's partial unique index arbitrates concurrent claimers.
            existing = await session.scalar(select(AiExecution).where(
                AiExecution.tenant_id == request.tenant_id, AiExecution.capability == request.capability,
                AiExecution.idempotency_key == request.idempotency_key,
            ))
            if existing is None:
                raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
            if existing.request_fingerprint != fingerprint:
                raise ExecutionError(ErrorCode.IDEMPOTENCY_CONFLICT, existing.id)
            # Output is not durably retained; duplicate results never fabricate it.
            return ExecutionResult(existing.id, existing.status, existing.provider_id, existing.model_id,
                                   duplicate=True, input_tokens=existing.input_tokens,
                                   output_tokens=existing.output_tokens, total_tokens=existing.total_tokens,
                                   error_code=existing.error_code, retrieved_chunk_count=existing.retrieved_chunk_count)

    async def _finish(self, identity: UUID, status: str, error: ErrorCode | None = None, completion: ProviderCompletion | None = None, success_writer: SuccessWriter | None = None) -> None:
        try:
            async with self.database.sessions.begin() as session:
                tenant = await session.scalar(select(AiExecution.tenant_id).where(AiExecution.id == identity))
                await lock_tenant(session, tenant)
                values = {"status": status, "completed_at": utc_now(), "updated_at": utc_now(), "error_code": error.value if error else None}
                if completion is not None:
                    values.update(input_tokens=completion.input_tokens, output_tokens=completion.output_tokens, total_tokens=completion.total_tokens)
                finished = await session.scalar(update(AiExecution).where(
                    AiExecution.id == identity, AiExecution.status == "RUNNING"
                ).values(**values).returning(AiExecution.id))
                if finished is None:
                    # A recovery winner cannot be overwritten by a late provider
                    # completion, nor gain a fabricated advisory success row.
                    raise ExecutionError(ErrorCode.STALE_RECOVERED, identity)
                if completion is not None:
                    await self.budget.reconcile(session, identity, actual_total=completion.total_tokens)
                elif error is not None and error.value in TokenBudget.CLEAR_FAILURES:
                    await self.budget.reconcile(session, identity, clear_failure=True)
                # Timeout/cancel/unknown failure leaves RESERVED for bounded
                # conservative stale recovery, never frees possibly spent quota.
                if success_writer is not None and completion is not None:
                    await success_writer(session, identity, completion.content)
                    await session.flush()
        except SQLAlchemyError:
            # A provider may have completed while finalization could not commit.
            # Retain the claim; never automatically replay the external operation.
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE, identity) from None


def create_execution_service(database: Database, settings: Settings) -> ExecutionService:
    from app.providers.openai_compatible import OpenAiCompatibleTransport
    from app.providers.capacity import ProviderCapacity
    if database.provider_capacity is None:
        database.provider_capacity = ProviderCapacity(settings)
    return ExecutionService(database, ModelSelector(PostgresModelRepository(database), settings.environment),
                            OpenAiCompatibleTransport(settings, database.provider_capacity), EnvironmentSecretResolver(), settings)
