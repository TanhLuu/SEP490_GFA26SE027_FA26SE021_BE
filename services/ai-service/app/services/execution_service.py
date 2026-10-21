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
from app.providers.base import DeltaSink, ProviderCompletion, ProviderTransport
from app.prompts.registry import PromptContract
from app.schemas.execution import ExecutionRequest, ExecutionResult, Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_grounding import ExecutionGrounding
from app.services.model_selector import ModelSelector, PostgresModelRepository, SelectedModel
from app.services.output_validation import OutputValidator
from app.services.token_budget import TokenBudget, lock_tenant
from app.services.entitlement import require_entitlement, require_selected_model
from app.services.package_policy import token_policy

SuccessWriter = Callable[[AsyncSession, UUID, str], Awaitable[None]]


def completed_usage(previous, current):
    """Keep the latest text, but account for every completed generation."""
    if previous is None:
        return current
    if current is None:
        return previous
    values = {name: (getattr(previous, name) + getattr(current, name)
        if getattr(previous, name) is not None and getattr(current, name) is not None else None)
        for name in ('input_tokens', 'output_tokens', 'total_tokens')}
    return replace(current, **values)


def validate_finish(completion, selection):
    if completion.finish_reason == 'length' or (selection.model_kind != 'EMBEDDING'
            and completion.finish_reason is None and completion.output_tokens is not None
            and selection.max_output_tokens is not None and completion.output_tokens >= selection.max_output_tokens):
        raise ExecutionError(ErrorCode.OUTPUT_TRUNCATED, completion=completion, provider_retryable=False, usage_uncertain=False)
    if completion.finish_reason in {'content_filter', 'tool_calls'}:
        raise ExecutionError(ErrorCode.INVALID_RESPONSE, completion=completion, provider_retryable=False, usage_uncertain=False)


def repair_request(request,validator):
    instruction = ('Tạo lại đầu ra một lần cho đúng yêu cầu gốc và đúng cấu trúc JSON được cung cấp. '
        'Dùng tiếng Việt có dấu, không xuất ký hiệu nội bộ. Chỉ dùng dữ kiện đã được cấp cho nhiệm vụ, '
        'giữ đúng số liệu và ngày giờ; nếu thiếu dữ kiện thì nói rõ hoặc hỏi làm rõ. '
        'Không nhắc tới lần sửa, không thêm suy nghĩ nội bộ.')
    instruction += '\n'+getattr(validator,'repair_instruction','')
    messages = list(request.messages)
    if messages and messages[0].role == 'system':
        messages[0] = Message(role='system', content=messages[0].content + '\n' + instruction)
    else:
        messages.insert(0, Message(role='system', content=instruction))
    # Never feed the rejected raw response back as instructions or reference data.
    return request.model_copy(update={'messages': tuple(messages)})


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
    if selection.temperature is not None:
        semantic_input["temperature"] = selection.temperature
    if response_schema is not None:
        semantic_input["response_schema"] = response_schema
    # Hash only; input text and provider secrets never become persistence payloads.
    return hashlib.sha256(json.dumps(semantic_input, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")).hexdigest()


class ExecutionService:
    def __init__(self, database: Database, selector: ModelSelector, transport, secrets, settings: Settings | None = None):
        # ``transport`` is an AdapterRegistry (one adapter per provider protocol) or
        # a single ProviderTransport used for every selection. ``secrets`` resolves
        # the sealed provider key carried by a SelectedModel.
        self.database, self.selector, self.transport, self.secrets = database, selector, transport, secrets
        self.settings = settings or Settings(AI_ENVIRONMENT="Test")
        self.budget = TokenBudget(database, self.settings)

    def _transport_for(self, selection: SelectedModel) -> ProviderTransport:
        registry_get = getattr(self.transport, "get", None)
        return registry_get(selection.adapter_type) if registry_get is not None else self.transport

    async def execute(self, request: ExecutionRequest, *, grounding: ExecutionGrounding | None = None,
                      prompt: PromptContract | None = None, validator: OutputValidator | None = None,
                      success_writer: SuccessWriter | None = None, request_identity: str | None = None,
                      response_schema: dict | None = None, on_delta: DeltaSink | None = None,
                      repair_invalid_output: bool = False) -> ExecutionResult:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        from app.services.usage_policy import effective_settings, function_output_limit
        runtime = await effective_settings(self.database, self.settings)
        request = request.model_copy(update={'requested_max_output_tokens': function_output_limit(
            request.capability, request.requested_max_output_tokens, runtime)})
        try:
            async with self.database.sessions() as session:
                entitlement = await require_entitlement(session, request.tenant_id)
            policy = token_policy(entitlement)
            selection = await self.selector.select(request, ai_models=entitlement.ai_models,
                                                   max_output_tokens=policy.max_output_tokens)
            if request.capability in {"assistant.grounded", "assistant.understanding", "assistant.intent"}:
                # Routing is a classification task. Keep it stable even when
                # SA chooses a more varied style for user-facing prose.
                selection = replace(selection, temperature=0 if request.capability in {
                    'assistant.understanding','assistant.intent'} else runtime.assistant_temperature)
            # Internal conversation orchestration supplies a stable caller-input
            # hash so replay does not depend on history grown by the original turn.
            fingerprint = request_identity if request_identity is not None else request_fingerprint(request, selection, grounding, prompt, response_schema)
            claim = await self._claim(request, selection, fingerprint, grounding, prompt, policy_version=runtime.usage_policy_version)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
        if isinstance(claim, ExecutionResult):
            return claim
        claim, output_cap = claim
        selection = replace(selection, max_output_tokens=output_cap)
        completion = None
        previous_completion = None
        attempt_request = request
        uncertain_tokens = 0
        attempted = set()
        in_flight = False
        emitted = False
        output_repaired = False

        async def relay(piece: str) -> None:
            nonlocal emitted
            emitted = True
            await on_delta(piece)
        # Streaming is opt-in; adapters and test doubles without it keep their original call shape.
        streaming = {"on_delta": relay} if on_delta is not None else {}
        try:
            while True:
                attempted.add((selection.provider_code, selection.model_code))
                credential = self.secrets.resolve(selection)
                try:
                    # Provider I/O never holds an ORM transaction. Each package
                    # candidate is attempted once, under the same idempotency claim.
                    in_flight = True
                    completion = await self._transport_for(selection).complete(selection, request.messages, credential,
                                                                               response_schema=response_schema, **streaming)
                    in_flight = False
                    break
                except ExecutionError as failure:
                    in_flight = False
                    if failure.completion is not None:
                        completion = failure.completion
                    if entitlement.ai_models is not None and failure.usage_uncertain:
                        uncertain_tokens += self.budget.estimate_input(request.messages, selection.provider_model_name) + selection.max_output_tokens
                    # Text already shown to the caller cannot be continued by another model.
                    if entitlement.ai_models is None or not failure.provider_retryable or emitted or len(attempted) > runtime.usage_max_failovers:
                        raise
                    try:
                        next_model = await self.selector.select(request, ai_models=entitlement.ai_models, excluded=attempted,
                                                                max_output_tokens=policy.max_output_tokens)
                    except ExecutionError as exhausted:
                        if exhausted.code == ErrorCode.MODEL_NOT_CONFIGURED:
                            raise failure from None
                        raise
                    cap = await self._advance_attempt(claim, request, next_model,
                        previous_uncertain=failure.usage_uncertain, previous_output=selection.max_output_tokens)
                    selection = replace(next_model, max_output_tokens=cap,
                        temperature=(0 if request.capability in {'assistant.understanding','assistant.intent'} else
                            runtime.assistant_temperature) if request.capability in {
                                'assistant.grounded','assistant.understanding','assistant.intent'} else None)
                finally:
                    credential = None
            validate_finish(completion, selection)
            if validator is not None:
                try:
                    completion = replace(completion, content=validator.validate(completion.content))
                except ExecutionError as invalid:
                    # Explicit opt-in by the conversation orchestrator, whose
                    # deltas are buffered. Never retry quota/auth/IO/truncation.
                    if (not repair_invalid_output or request.capability not in {
                            'assistant.grounded', 'assistant.intent', 'assistant.understanding'}
                            or invalid.code != ErrorCode.ASSISTANT_INVALID_RESPONSE):
                        raise
                    attempt_request = repair_request(request,validator)
                    output_repaired = True
                    cap = await self._advance_attempt(claim, attempt_request, selection,
                        previous_uncertain=True, previous_output=selection.max_output_tokens)
                    selection = replace(selection, max_output_tokens=cap)
                    previous_completion, completion = completion, None
                    credential = self.secrets.resolve(selection)
                    try:
                        in_flight = True
                        completion = await self._transport_for(selection).complete(selection, attempt_request.messages,
                            credential, response_schema=response_schema, **streaming)
                        in_flight = False
                    except ExecutionError as failure:
                        in_flight = False
                        completion = failure.completion
                        if failure.usage_uncertain:
                            uncertain_tokens += self.budget.estimate_input(attempt_request.messages, selection.provider_model_name) + selection.max_output_tokens
                        raise
                    finally:
                        credential = None
                    validate_finish(completion, selection)
                    completion = replace(completion, content=validator.validate(completion.content))
                    completion = completed_usage(previous_completion, completion)
                    previous_completion = None
        except asyncio.CancelledError:
            if in_flight and entitlement.ai_models is not None:
                uncertain_tokens += self.budget.estimate_input(attempt_request.messages, selection.provider_model_name) + selection.max_output_tokens
            completion = completed_usage(previous_completion, completion)
            try:
                await asyncio.shield(self._finish(claim, "CANCELLED", ErrorCode.CANCELLED, completion=completion, uncertain_tokens=uncertain_tokens))
            except Exception:
                pass  # Best effort; bounded stale recovery repairs a surviving claim.
            raise
        except ExecutionError as failure:
            completion = completed_usage(previous_completion, completion)
            code = validator.failure_code if validator is not None and failure.code == ErrorCode.INVALID_RESPONSE else failure.code
            await self._finish(claim, "FAILED", code, completion=completion, uncertain_tokens=uncertain_tokens)
            raise ExecutionError(code, claim) from None
        except Exception:
            if in_flight and entitlement.ai_models is not None:
                uncertain_tokens += self.budget.estimate_input(attempt_request.messages, selection.provider_model_name) + selection.max_output_tokens
            completion = completed_usage(previous_completion, completion)
            await self._finish(claim, "FAILED", ErrorCode.UNAVAILABLE, completion=completion, uncertain_tokens=uncertain_tokens)
            raise ExecutionError(ErrorCode.UNAVAILABLE, claim) from None
        finally:
            credential = None  # Limit the resolved credential reference lifetime.
        try:
            await self._finish(claim, "SUCCEEDED", completion=completion, success_writer=success_writer, uncertain_tokens=uncertain_tokens)
        except asyncio.CancelledError:
            try:
                await asyncio.shield(self._finish(claim, "CANCELLED", ErrorCode.CANCELLED, completion=completion, uncertain_tokens=uncertain_tokens))
            except Exception:
                pass
            raise
        except Exception:
            if success_writer is not None:
                # The success/result transaction rolled back together. Never
                # automatically repeat the already-completed provider operation.
                await self._finish(claim, "FAILED", ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE, completion=completion, uncertain_tokens=uncertain_tokens)
                raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE, claim) from None
            raise
        return ExecutionResult(claim, "SUCCEEDED", selection.provider_id, selection.model_id,
                               output_repaired=output_repaired,
                               content=completion.content, input_tokens=completion.input_tokens,
                               output_tokens=completion.output_tokens, total_tokens=completion.total_tokens,
                               retrieved_chunk_count=grounding.retrieved_chunk_count if grounding else None,
                               embedding_identity=hashlib.sha256(json.dumps({"model": str(selection.model_id),
                                   "provider": str(selection.provider_id), "name": selection.provider_model_name,
                                   "endpoint": selection.base_url, "adapter": selection.adapter_type}, sort_keys=True).encode()).hexdigest()
                               if request.capability == "embedding.generate" else None)

    async def _claim(self, request: ExecutionRequest, selection: SelectedModel, fingerprint: str | None, grounding: ExecutionGrounding | None = None, prompt: PromptContract | None = None, *, policy_version=0) -> tuple[UUID, int] | ExecutionResult:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        identity = uuid4()
        async with self.database.sessions.begin() as session:
            await lock_tenant(session, request.tenant_id)
            entitlement = await require_entitlement(session, request.tenant_id)
            require_selected_model(entitlement, selection)
            statement = insert(AiExecution).values(
                id=identity, tenant_id=request.tenant_id, capability=request.capability,
                provider_id=selection.provider_id, model_id=selection.model_id,
                correlation_id=request.correlation_id, idempotency_key=request.idempotency_key,
                request_fingerprint=fingerprint, status="RUNNING", started_at=utc_now(),
                context_fingerprint=grounding.context_fingerprint if grounding else None,
                retrieved_chunk_count=grounding.retrieved_chunk_count if grounding else None,
                prompt_key=prompt.key if prompt else None, prompt_version=prompt.version if prompt else None,
                resolution_kind='PROVIDER', provider_attempts=1, policy_version=policy_version,
            ).on_conflict_do_nothing(
                index_elements=[AiExecution.tenant_id, AiExecution.capability, AiExecution.idempotency_key],
                index_where=AiExecution.idempotency_key.is_not(None),
            ).returning(AiExecution.id)
            inserted = await session.scalar(statement)
            if inserted is not None:
                cap = await self.budget.reserve(session, inserted, request, selection.max_output_tokens, model_name=selection.provider_model_name)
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

    async def _advance_attempt(self, identity, request, selection, *, previous_uncertain, previous_output):
        async with self.database.sessions.begin() as session:
            await lock_tenant(session, request.tenant_id)
            require_selected_model(await require_entitlement(session, request.tenant_id), selection)
            changed = await session.scalar(update(AiExecution).where(
                AiExecution.id == identity, AiExecution.status == "RUNNING"
            ).values(provider_id=selection.provider_id, model_id=selection.model_id, updated_at=utc_now(), provider_attempts=AiExecution.provider_attempts + 1).returning(AiExecution.id))
            if changed is None:
                raise ExecutionError(ErrorCode.STALE_RECOVERED, identity)
            return await self.budget.reserve_failover(session, identity, request, selection.max_output_tokens,
                previous_uncertain=previous_uncertain, previous_output=previous_output, model_name=selection.provider_model_name)

    async def _finish(self, identity: UUID, status: str, error: ErrorCode | None = None, completion: ProviderCompletion | None = None, success_writer: SuccessWriter | None = None, *, uncertain_tokens: int = 0) -> None:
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
                    amount = None if completion.total_tokens is None else completion.total_tokens + uncertain_tokens
                    await self.budget.reconcile(session, identity, actual_total=amount, estimated=bool(uncertain_tokens))
                elif uncertain_tokens:
                    await self.budget.reconcile(session, identity, actual_total=uncertain_tokens, estimated=True)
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
    from app.providers.capacity import ProviderCapacity
    from app.providers.registry import AdapterRegistry
    from app.services.provider_credentials import ProviderCredentials
    if database.provider_capacity is None:
        database.provider_capacity = ProviderCapacity(settings)
    credentials = ProviderCredentials(settings)
    return ExecutionService(database, ModelSelector(PostgresModelRepository(database), settings.environment),
                            AdapterRegistry(settings, database.provider_capacity), credentials, settings)
