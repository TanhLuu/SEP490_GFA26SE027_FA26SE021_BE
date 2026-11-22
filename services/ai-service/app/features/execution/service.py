import asyncio
from app.features.execution.feature_scope import scoped_execution
import hashlib
import json
import re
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
from app.providers.base import DeltaSink, ProviderCompletion
from app.providers.capacity import admitted, share_from
from app.prompts.registry import PromptContract
from app.features.execution.schemas import ExecutionRequest, ExecutionResult, Message
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.execution_grounding import ExecutionGrounding
from app.providers.model_selector import ModelSelector, PostgresModelRepository, SelectedModel, embedding_identity
from app.features.execution.output_validation import OutputValidator
from app.db.tenant_lock import lock_tenant
from app.features.entitlement.service import require_entitlement, require_selected_model
from app.features.entitlement.usage_meter import require_analysis_capacity

SuccessWriter = Callable[[AsyncSession, UUID, str], Awaitable[None]]



def last_complete_sentence(text, minimum=40):
    """Prose cut at its last finished sentence (or list line); None when too little would remain."""
    value = (text or '').rstrip()
    # A list marker at the token boundary (including an inline "... . 2.")
    # is not a completed sentence. Keep the preceding prose instead.
    value = re.sub(r'(?:^|\n|(?<=[.!?…])[ \t]+)\d+[.)][ \t]*$', '', value).rstrip()
    # A full stop inside a number ("7.500.000", "12.03") is not a sentence end: require whitespace or the end after it.
    ends = [m.end() for m in re.finditer(r'[.!?…](?=\s|$)', value)]
    cut = value[:ends[-1]].strip() if ends else ''
    return cut if len(cut) >= minimum else None


def finish_or_trim(completion, trim_prose=False):
    """A plain-prose answer that hit its token budget keeps its finished sentences instead of failing."""
    if trim_prose and completion is not None and completion.finish_reason == 'length':
        cut = last_complete_sentence(completion.content)
        if cut is not None:
            return replace(completion, content=cut, finish_reason='stop')
    validate_finish(completion)
    return completion


def validate_finish(completion):
    if completion.finish_reason == 'length':
        raise ExecutionError(ErrorCode.OUTPUT_TRUNCATED, completion=completion, provider_retryable=False)
    if completion.finish_reason in {'content_filter', 'tool_calls'}:
        raise ExecutionError(ErrorCode.INVALID_RESPONSE, completion=completion, provider_retryable=False)


# Capabilities whose invalid output may be regenerated once with the validator's repair hint.
REPAIRABLE = frozenset({
    ('assistant.grounded', ErrorCode.ASSISTANT_INVALID_RESPONSE),
    ('assistant.intent', ErrorCode.ASSISTANT_INVALID_RESPONSE),
    ('assistant.understanding', ErrorCode.ASSISTANT_INVALID_RESPONSE),
    ('recommendation.explanation', ErrorCode.EXPLANATION_INVALID_RESPONSE),
})


def repair_request(request,validator):
    instruction = ('Tạo lại đầu ra một lần cho đúng yêu cầu gốc và đúng cấu trúc JSON được cung cấp. '
        'Giữ ngôn ngữ trả lời theo chỉ dẫn nhiệm vụ, không xuất ký hiệu nội bộ. Chỉ dùng dữ kiện đã được cấp cho nhiệm vụ, '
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
    # Hash only; input text never becomes a persistence payload.
    return hashlib.sha256(json.dumps(semantic_input, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")).hexdigest()


class ExecutionService:
    def __init__(self, database: Database, selector: ModelSelector, transport, settings: Settings | None = None):
        # ``transport`` calls the self-hosted model server (OpenAiCompatibleTransport or its LangChain variant).
        self.database, self.selector, self.transport = database, selector, transport
        self.settings = settings or Settings(AI_ENVIRONMENT="Test")

    @scoped_execution
    async def execute(self, request: ExecutionRequest, *, grounding: ExecutionGrounding | None = None,
                      prompt: PromptContract | None = None, validator: OutputValidator | None = None,
                      success_writer: SuccessWriter | None = None, request_identity: str | None = None,
                      response_schema: dict | None = None, on_delta: DeltaSink | None = None,
                      repair_invalid_output: bool = False, trim_truncated_prose: bool = False) -> ExecutionResult:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        from app.features.entitlement.usage_policy import effective_settings, function_output_limit
        runtime = await effective_settings(self.database, self.settings)
        request = request.model_copy(update={'requested_max_output_tokens': function_output_limit(
            request.capability, request.requested_max_output_tokens, runtime)})
        try:
            async with self.database.sessions() as session:
                entitlement = await require_entitlement(session, request.tenant_id)
            selection = await self.selector.select(request, ai_models=entitlement.ai_models)
            if prompt is not None and prompt.key == 'engagement.analysis' and (prompt.version.startswith('assessment-') or prompt.version.startswith('support-')):
                selection = replace(selection, temperature=0)
            if request.capability=='recommendation.product-fit':
                selection=replace(selection,temperature=0)
            if request.capability in {"assistant.grounded", "assistant.understanding", "assistant.intent"}:
                # Routing is a classification task. Keep it stable even when
                # SA chooses a more varied style for user-facing prose.
                selection = replace(selection, temperature=0 if request.capability in {
                    'assistant.understanding','assistant.intent'} else runtime.assistant_temperature)
            from app.features.execution.prompt_window import fit_messages
            request = request.model_copy(update={'messages': fit_messages(request.messages, selection)})
            # Internal conversation orchestration supplies a stable caller-input
            # hash so replay does not depend on history grown by the original turn.
            fingerprint = request_identity if request_identity is not None else request_fingerprint(request, selection, grounding, prompt, response_schema)
            claim = await self._claim(request, selection, fingerprint, grounding, prompt)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
        if isinstance(claim, ExecutionResult):
            return claim
        capacity = getattr(self.transport, 'capacity', None)
        if capacity is not None:
            capacity.configure(runtime.model_max_concurrency)
            if hasattr(capacity, 'refresh_reservations'):
                await capacity.refresh_reservations(self.database)
        # The association's purchased share of the model server (package quotas), used by admission.
        share = share_from(entitlement, getattr(self.settings, 'model_association_default_concurrency', 2))
        completion = None
        attempted = set()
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
                try:
                    # Provider I/O never holds an ORM transaction. Each package
                    # candidate is attempted once, under the same idempotency claim.
                    with admitted(request.tenant_id, background=request.capability in BACKGROUND_CAPABILITIES, share=share):
                        completion = await self.transport.complete(selection, request.messages,
                                                                   response_schema=response_schema, **streaming)
                    break
                except ExecutionError as failure:
                    if failure.completion is not None:
                        completion = failure.completion
                    # Text already shown to the caller cannot be continued by another model.
                    if entitlement.ai_models is None or not failure.provider_retryable or emitted or len(attempted) > runtime.usage_max_failovers:
                        raise
                    try:
                        next_model = await self.selector.select(request, ai_models=entitlement.ai_models, excluded=attempted)
                    except ExecutionError as exhausted:
                        if exhausted.code == ErrorCode.MODEL_NOT_CONFIGURED:
                            raise failure from None
                        raise
                    await self._advance_attempt(claim, request, next_model)
                    selection = replace(next_model,
                        temperature=(0 if request.capability in {'assistant.understanding','assistant.intent'} else
                            runtime.assistant_temperature) if request.capability in {
                                'assistant.grounded','assistant.understanding','assistant.intent'} else None)
                    if prompt is not None and prompt.key == 'engagement.analysis' and (prompt.version.startswith('assessment-') or prompt.version.startswith('support-')):
                        selection = replace(selection, temperature=0)
                    if request.capability=='recommendation.product-fit':
                        selection=replace(selection,temperature=0)
                    request = request.model_copy(update={'messages': fit_messages(request.messages, selection)})
            completion = finish_or_trim(completion, trim_truncated_prose)
            if validator is not None:
                try:
                    completion = replace(completion, content=validator.validate(completion.content))
                except ExecutionError as invalid:
                    # Explicit opt-in by the conversation orchestrator (deltas buffered) and the
                    # recommendation explanation. Never retry quota/auth/IO/truncation.
                    if not repair_invalid_output or (request.capability, invalid.code) not in REPAIRABLE:
                        raise
                    attempt_request = repair_request(request,validator)
                    attempt_request = attempt_request.model_copy(update={'messages': fit_messages(attempt_request.messages, selection)})
                    output_repaired = True
                    await self._advance_attempt(claim, attempt_request, selection)
                    completion = None
                    try:
                        with admitted(request.tenant_id, background=request.capability in BACKGROUND_CAPABILITIES, share=share):
                            completion = await self.transport.complete(selection, attempt_request.messages,
                                response_schema=response_schema, **streaming)
                    except ExecutionError as failure:
                        completion = failure.completion
                        raise
                    completion = finish_or_trim(completion, trim_truncated_prose)
                    completion = replace(completion, content=validator.validate(completion.content))
        except asyncio.CancelledError:
            try:
                await asyncio.shield(self._finish(claim, "CANCELLED", ErrorCode.CANCELLED, completion=completion))
            except Exception:
                pass  # Best effort; generic execution recovery expires an abandoned claim.
            raise
        except ExecutionError as failure:
            code = validator.failure_code if validator is not None and failure.code == ErrorCode.INVALID_RESPONSE else failure.code
            await self._finish(claim, "FAILED", code, completion=completion)
            raise ExecutionError(code, claim) from None
        except Exception:
            await self._finish(claim, "FAILED", ErrorCode.UNAVAILABLE, completion=completion)
            raise ExecutionError(ErrorCode.UNAVAILABLE, claim) from None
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
                               output_repaired=output_repaired,
                               content=completion.content,
                               retrieved_chunk_count=grounding.retrieved_chunk_count if grounding else None,
                               embedding_identity=embedding_identity(selection)
                               if request.capability == "embedding.generate" else None)

    async def _claim(self, request: ExecutionRequest, selection: SelectedModel, fingerprint: str | None, grounding: ExecutionGrounding | None = None, prompt: PromptContract | None = None) -> UUID | ExecutionResult:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        identity = uuid4()
        async with self.database.sessions.begin() as session:
            await lock_tenant(session, request.tenant_id)
            entitlement = await require_entitlement(session, request.tenant_id)
            require_selected_model(entitlement, selection)
            if request.capability == 'engagement.analysis':
                # A duplicate key is admitted below without consuming another slot.
                duplicate = await session.scalar(select(AiExecution.id).where(
                    AiExecution.tenant_id == request.tenant_id, AiExecution.capability == request.capability,
                    AiExecution.idempotency_key == request.idempotency_key)) if request.idempotency_key else None
                if duplicate is None:
                    await require_analysis_capacity(session, request.tenant_id, entitlement)
            statement = insert(AiExecution).values(
                id=identity, tenant_id=request.tenant_id, capability=request.capability,
                provider_id=selection.provider_id, model_id=selection.model_id,
                correlation_id=request.correlation_id, idempotency_key=request.idempotency_key,
                request_fingerprint=fingerprint, status="RUNNING", started_at=utc_now(),
                context_fingerprint=grounding.context_fingerprint if grounding else None,
                retrieved_chunk_count=grounding.retrieved_chunk_count if grounding else None,
                prompt_key=prompt.key if prompt else None, prompt_version=prompt.version if prompt else None,
                resolution_kind='PROVIDER',
            ).on_conflict_do_nothing(
                index_elements=[AiExecution.tenant_id, AiExecution.capability, AiExecution.idempotency_key],
                index_where=AiExecution.idempotency_key.is_not(None),
            ).returning(AiExecution.id)
            inserted = await session.scalar(statement)
            if inserted is not None:
                return inserted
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
                                   duplicate=True,
                                   error_code=existing.error_code, retrieved_chunk_count=existing.retrieved_chunk_count)

    async def _advance_attempt(self, identity, request, selection):
        async with self.database.sessions.begin() as session:
            await lock_tenant(session, request.tenant_id)
            require_selected_model(await require_entitlement(session, request.tenant_id), selection)
            changed = await session.scalar(update(AiExecution).where(
                AiExecution.id == identity, AiExecution.status == "RUNNING"
            ).values(provider_id=selection.provider_id, model_id=selection.model_id, updated_at=utc_now()).returning(AiExecution.id))
            if changed is None:
                raise ExecutionError(ErrorCode.STALE_RECOVERED, identity)

    async def _finish(self, identity: UUID, status: str, error: ErrorCode | None = None, completion: ProviderCompletion | None = None, success_writer: SuccessWriter | None = None) -> None:
        try:
            async with self.database.sessions.begin() as session:
                tenant = await session.scalar(select(AiExecution.tenant_id).where(AiExecution.id == identity))
                await lock_tenant(session, tenant)
                values = {"status": status, "completed_at": utc_now(), "updated_at": utc_now(), "error_code": error.value if error else None}
                finished = await session.scalar(update(AiExecution).where(
                    AiExecution.id == identity, AiExecution.status == "RUNNING"
                ).values(**values).returning(AiExecution.id))
                if finished is None:
                    # A recovery winner cannot be overwritten by a late provider
                    # completion, nor gain a fabricated advisory success row.
                    raise ExecutionError(ErrorCode.STALE_RECOVERED, identity)
                if success_writer is not None and completion is not None:
                    await success_writer(session, identity, completion.content)
                    await session.flush()
        except SQLAlchemyError:
            # A provider may have completed while finalization could not commit.
            # Retain the claim; never automatically replay the external operation.
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE, identity) from None


# Work nobody is waiting on in a chat: it yields model slots to chat requests.
BACKGROUND_CAPABILITIES = frozenset({"engagement.analysis", "recommendation.product-fit"})


def create_execution_service(database: Database, settings: Settings) -> ExecutionService:
    from app.providers.capacity import ProviderCapacity
    from app.providers.openai_compatible import OpenAiCompatibleTransport
    if database.provider_capacity is None:
        database.provider_capacity = ProviderCapacity(database, settings)
    if settings.chat_engine == "langchain":
        # Chat goes through LangChain; embeddings and structured output stay on the native transport.
        from app.features.execution.langchain_adapters import LangChainOpenAiTransport
        transport = LangChainOpenAiTransport(settings, database.provider_capacity)
    else:
        transport = OpenAiCompatibleTransport(settings, database.provider_capacity)
    return ExecutionService(database, ModelSelector(PostgresModelRepository(database)), transport, settings)
