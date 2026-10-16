from app.core.config import Settings
from app.db.session import Database
from app.prompts.registry import PROMPTS
from app.schemas.advisory import AssistantRequest
from app.schemas.context import GroundedExecutionRequest
from app.schemas.execution import ExecutionResult, Message
from app.services.advisory_support import data_block, normalized_text, validate_request
from app.services.errors import ErrorCode, ExecutionError
from app.services.grounded_execution import GroundedExecutionService, create_grounded_execution_service
from app.services.output_validation import PlainTextOutputValidator
from pydantic import ValidationError
from app.services.entitlement import require_entitlement
from app.providers.base import DeltaSink


class GroundedAssistantService:
    def __init__(self, grounded: GroundedExecutionService, settings: Settings):
        self.grounded, self.settings = grounded, settings

    async def answer(self, request: AssistantRequest, *, service_subject: str | None = None,
                     on_delta: DeltaSink | None = None) -> ExecutionResult:
        request = validate_request(request, AssistantRequest, ErrorCode.ASSISTANT_INVALID_INPUT)
        message = normalized_text(request.user_message, self.settings.assistant_max_input_chars, self.settings, ErrorCode.ASSISTANT_INVALID_INPUT)
        if request.conversation_id is not None:
            from app.services.conversations import ConversationService
            try:
                return await ConversationService(self.grounded.execution.database, self.settings).answer(
                    request, service_subject, message, self.grounded, on_delta)
            except ExecutionError as error:
                if error.code != ErrorCode.CONTEXT_NOT_FOUND or request.no_evidence_message is None:
                    raise
                return await self.no_evidence(request)
        prompt = PROMPTS["assistant.grounded.v3"]
        try:
            command = GroundedExecutionRequest(**request.model_dump(exclude={"user_message", "conversation_id", "external_actor_id", "no_evidence_message"}), capability=prompt.key,
                messages=(Message(role="user", content=data_block("USER", message)),))
        except ValidationError:
            raise ExecutionError(ErrorCode.ASSISTANT_INVALID_INPUT) from None
        # No chat history; duplicate execution returns metadata, never invents
        # an answer that was intentionally retained only in memory.
        try:
            return await self.grounded.execute(command, prompt=prompt,
                validator=PlainTextOutputValidator(self.settings.assistant_max_output_chars, ErrorCode.ASSISTANT_INVALID_RESPONSE),
                **({"on_delta": on_delta} if on_delta is not None else {}))
        except ExecutionError as error:
            if error.code != ErrorCode.CONTEXT_NOT_FOUND or request.no_evidence_message is None:
                raise
            return await self.no_evidence(request)

    async def no_evidence(self, request):
        database = self.grounded.execution.database
        if database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        async with database.sessions() as session:
            await require_entitlement(session, request.tenant_id)
        # Owning Company supplies this approved DB policy; no fabricated execution or token charge.
        return ExecutionResult(None, "SUCCEEDED", None, None, content=request.no_evidence_message,
            retrieved_chunk_count=0, no_evidence=True)


def create_grounded_assistant_service(database: Database, settings: Settings):
    return GroundedAssistantService(create_grounded_execution_service(database, settings), settings)
