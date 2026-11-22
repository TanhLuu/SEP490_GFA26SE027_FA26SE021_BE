from app.core.config import Settings
from app.db.session import Database
from app.features.assistant.conversations import ConversationService
from app.features.assistant.service import create_grounded_assistant_service
from .commands import AnswerCommand, CreateConversationCommand, DeactivateConversationCommand


class AnswerCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = create_grounded_assistant_service(database, settings)

    async def handle(self, command: AnswerCommand, on_delta=None):
        return await self.service.answer(command.body, service_subject=command.service_subject,
                                         **({"on_delta": on_delta} if on_delta is not None else {}))



class CreateConversationCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = ConversationService(database, settings)

    async def handle(self, command: CreateConversationCommand):
        return await self.service.create(command.body.tenant_id, command.service_subject, command.body.external_actor_id, command.body.expires_at)



class DeactivateConversationCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = ConversationService(database, settings)

    async def handle(self, command: DeactivateConversationCommand):
        return await self.service.deactivate(command.conversation_id, command.body.tenant_id, command.service_subject, command.body.external_actor_id)
