from app.core.config import Settings
from app.db.session import Database
from app.prompts.registry import PROMPTS
from app.features.advisory.schemas import AssistantRequest
from app.features.knowledge.schemas import GroundedExecutionRequest
from app.features.execution.schemas import ExecutionResult, Message
from app.features.execution.advisory_support import data_block, normalized_text, validate_request
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.grounded_execution import GroundedExecutionService, create_grounded_execution_service
from app.features.execution.output_validation import AssistantOutputValidator
from pydantic import ValidationError
from app.features.entitlement.service import require_entitlement
from app.providers.base import DeltaSink
from app.features.assistant.assistant_evidence import output_token_limit
from app.features.assistant.assistant_dialogue import dialogue_command, dialogue_route


class GroundedAssistantService:
    def __init__(self, grounded: GroundedExecutionService, settings: Settings):
        self.grounded, self.settings = grounded, settings

    async def answer(self, request: AssistantRequest, *, service_subject: str | None = None,
                     on_delta: DeltaSink | None = None) -> ExecutionResult:
        from copy import copy
        from app.features.entitlement.usage_policy import effective_settings
        runtime = await effective_settings(self.grounded.execution.database, self.settings)
        grounded = copy(self.grounded)
        grounded.settings = runtime
        grounded.execution = copy(self.grounded.execution)
        grounded.execution.settings = runtime
        service = GroundedAssistantService(grounded, runtime)
        # Keep provider streaming internally, but publish text only after validation and persistence.
        # This prevents even transient prompt markers or wrong-language deltas reaching any client.
        async def hold_delta(_text):
            pass

        result = await service._answer(request, service_subject=service_subject,
                                    on_delta=hold_delta if on_delta is not None else None)
        if on_delta is not None and result.status == "SUCCEEDED" and result.content and not result.duplicate:
            await on_delta(result.content)
        return result

    async def _answer(self, request: AssistantRequest, *, service_subject: str | None = None,
                      on_delta: DeltaSink | None = None) -> ExecutionResult:
        request = validate_request(request, AssistantRequest, ErrorCode.ASSISTANT_INVALID_INPUT)
        if len(request.user_message) > self.settings.assistant_max_input_chars:
            raise ExecutionError(ErrorCode.QUESTION_TOO_LONG, max_question_chars=self.settings.assistant_max_input_chars)
        message = normalized_text(request.user_message, self.settings.assistant_max_input_chars, self.settings, ErrorCode.ASSISTANT_INVALID_INPUT)
        if request.owner_tool is not None:
            if (service_subject != 'company-membership-service' or request.conversation_id is None
                    or request.external_actor_id is None):
                raise ExecutionError(ErrorCode.ASSISTANT_INVALID_INPUT)
        if request.conversation_id is not None:
            from app.features.assistant.conversations import ConversationService
            try:
                return await ConversationService(self.grounded.execution.database, self.settings).answer(
                    request, service_subject, message, self.grounded, on_delta)
            except ExecutionError as error:
                if error.code != ErrorCode.CONTEXT_NOT_FOUND or request.no_evidence_message is None:
                    raise
                return await self.no_evidence(request)
        if (self.settings.association_document_source_type and set(request.source_types or ()) == {
                self.settings.association_document_source_type} and request.association_document_ids is not None):
            from app.features.assistant.conversations import ConversationService
            return await ConversationService(self.grounded.execution.database, self.settings).semantic_stateless(
                request, service_subject, message, self.grounded, on_delta)
        if dialogue_route(message) != 'QUESTION':
            command, prompt = dialogue_command(request, message, self.settings)
            return await self.grounded.execution.execute(command, prompt=prompt,
                validator=AssistantOutputValidator(min(768, self.settings.assistant_max_output_chars)),
                **({'on_delta': on_delta} if on_delta is not None else {}))
        prompt = PROMPTS["assistant.grounded." + self.settings.assistant_prompt_version]
        try:
            command = GroundedExecutionRequest(**request.model_dump(exclude={"user_message", "conversation_id", "external_actor_id", "no_evidence_message", "owner_tool"}), capability=prompt.key, requested_max_output_tokens=output_token_limit(message, self.settings),
                messages=(Message(role="user", content=data_block("USER", message)),))
        except ValidationError:
            raise ExecutionError(ErrorCode.ASSISTANT_INVALID_INPUT) from None
        # No chat history; duplicate execution returns metadata, never invents
        # an answer that was intentionally retained only in memory.
        try:
            return await self.grounded.execute(command, prompt=prompt,
                validator=AssistantOutputValidator(self.settings.assistant_max_output_chars),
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
