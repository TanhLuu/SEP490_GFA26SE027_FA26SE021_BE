import asyncio
import re

from app.core.config import Settings
from app.db.session import Database
from app.features.advisory.schemas import AssistantRequest
from app.features.execution.advisory_support import normalized_text, validate_request
from app.features.execution.schemas import ExecutionResult
from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import is_vietnamese_prose, mostly_vietnamese
from app.features.assistant.document_evidence import own_words
from app.features.assistant.intent_router import explicit_sensitive_lookup
from app.features.assistant.question_focus import expand_question
from app.features.execution.grounded_execution import GroundedExecutionService, create_grounded_execution_service
from app.features.entitlement.service import require_entitlement
from app.providers.base import DeltaSink


def _repair_question_prefix(text):
    """Fix a single transposition in a question prefix, leaving names and codes intact."""
    for phrase in ('ai phụ trách', 'thời gian', 'điều kiện', 'quy trình', 'công thức', 'định nghĩa'):
        candidate = text[:len(phrase)].casefold()
        if len(candidate) != len(phrase) or text[len(phrase):len(phrase)+1] != ' ':
            continue
        changes = [i for i, (a, b) in enumerate(zip(candidate, phrase)) if a != b]
        if len(changes) == 2 and changes[1] == changes[0] + 1:
            i = changes[0]
            if candidate[i:i+2] == phrase[i:i+2][::-1] and ' ' not in candidate[i:i+2]:
                return text[:i] + text[i:i+2][::-1] + text[i+2:]
    return text


class GroundedAssistantService:
    def __init__(self, grounded: GroundedExecutionService, settings: Settings):
        self.grounded, self.settings = grounded, settings

    async def answer(self, request: AssistantRequest, *, service_subject: str | None = None,
                     on_delta: DeltaSink | None = None) -> ExecutionResult:
        from copy import copy
        from app.features.execution.runtime_settings import pin_settings
        from app.features.assistant.admission import admit_turn
        from app.features.assistant.assistant_progress import turn_ends
        runtime = pin_settings(self.settings)
        grounded = copy(self.grounded)
        grounded.settings = runtime
        grounded.execution = copy(self.grounded.execution)
        grounded.execution.settings = runtime
        service = GroundedAssistantService(grounded, runtime)
        try:
            async with asyncio.timeout(runtime.document_workflow_timeout_seconds) as limit:
                turn_ends(limit.when())
                async with admit_turn(grounded.execution.database, runtime, getattr(request, 'tenant_id', None),
                                      getattr(request, 'user_message', None)):
                    result = await service._answer(request, service_subject=service_subject)
        except TimeoutError:
            raise ExecutionError(ErrorCode.TIMEOUT) from None
        # Apply the current language policy to replays too; old saved answers
        # must not bypass it just because no new model execution was needed.
        if result.status == "SUCCEEDED" and result.content and not mostly_vietnamese(own_words(result.content, result.citations)):
            raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
        # Publish only the validated, persisted answer.
        if on_delta is not None and result.status == "SUCCEEDED" and result.content and not result.duplicate:
            await on_delta(result.content)
        return result

    async def _answer(self, request: AssistantRequest, *, service_subject: str | None = None) -> ExecutionResult:
        request = validate_request(request, AssistantRequest, ErrorCode.ASSISTANT_INVALID_INPUT)
        if len(request.user_message) > self.settings.assistant_max_input_chars:
            raise ExecutionError(ErrorCode.QUESTION_TOO_LONG, max_question_chars=self.settings.assistant_max_input_chars)
        message = normalized_text(request.user_message, self.settings.assistant_max_input_chars, self.settings, ErrorCode.ASSISTANT_INVALID_INPUT)
        message = _repair_question_prefix(message)
        if explicit_sensitive_lookup(request.user_message) or (
                message != request.user_message and explicit_sensitive_lookup(message)):
            raise ExecutionError(ErrorCode.ASSISTANT_SENSITIVE_REQUEST)
        # A quoted role or field label in a Vietnamese question is not English prose.
        prose = re.sub(r'\b([Aa]i là|[Vv]ai trò|[Cc]hức danh|[Cc]ột)\s+[A-Z][a-z]{1,24}\b', r'\1', message)
        if not mostly_vietnamese(expand_question(prose)):
            raise ExecutionError(ErrorCode.ASSISTANT_VIETNAMESE_REQUIRED)
        document_type = self.settings.association_document_source_type
        if (not document_type or set(request.source_types or ()) != {document_type}
                or request.association_document_ids is None):
            raise ExecutionError(ErrorCode.ASSISTANT_INVALID_INPUT)
        if request.document_selection_ids is not None:
            if not set(request.document_selection_ids) <= set(request.association_document_ids):
                raise ExecutionError(ErrorCode.ASSISTANT_INVALID_INPUT)
            request=request.model_copy(update={'association_document_ids':request.document_selection_ids})
        if request.conversation_id is not None:
            from app.features.assistant.conversations import ConversationService
            try:
                return await ConversationService(self.grounded.execution.database, self.settings).answer(
                    request, service_subject, message, self.grounded)
            except ExecutionError as error:
                if error.code != ErrorCode.CONTEXT_NOT_FOUND or request.no_evidence_message is None:
                    raise
                return await self.no_evidence(request)
        from app.features.assistant.conversations import ConversationService
        return await ConversationService(self.grounded.execution.database, self.settings).semantic_stateless(
            request, service_subject, message, self.grounded)

    async def no_evidence(self, request):
        database = self.grounded.execution.database
        if database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        async with database.sessions() as session:
            await require_entitlement(session, request.tenant_id)
        # Owning Company supplies this approved DB policy; no fabricated execution or token charge.
        notice = request.no_evidence_message if is_vietnamese_prose(request.no_evidence_message or '') else 'Chưa tìm thấy thông tin phù hợp trong tài liệu được phép đọc.'
        return ExecutionResult(None, "SUCCEEDED", content=notice,
            retrieved_chunk_count=0, no_evidence=True)


def create_grounded_assistant_service(database: Database, settings: Settings):
    return GroundedAssistantService(create_grounded_execution_service(database, settings), settings)
