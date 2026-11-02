from dataclasses import dataclass
from uuid import UUID
from app.features.advisory.schemas import AssistantRequest
from app.features.integration.schemas import ConversationBody, ConversationCreateBody


@dataclass(frozen=True, slots=True)
class AnswerCommand:
    body: AssistantRequest
    service_subject: str



@dataclass(frozen=True, slots=True)
class CreateConversationCommand:
    body: ConversationCreateBody
    service_subject: str



@dataclass(frozen=True, slots=True)
class DeactivateConversationCommand:
    conversation_id: UUID
    body: ConversationBody
    service_subject: str
