from datetime import timedelta
from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.features.assistant import handlers
from app.features.assistant.commands import DeactivateConversationCommand
from app.features.integration.schemas import ConversationBody
from tests.common.data import NOW
from tests.common.fakes import FakeSession, database


class Session(FakeSession):
    """Also records which tables rows are deleted from, in order."""
    async def execute(self, statement, *_args, **_kwargs):
        self.deleted.append(statement.table.name)


def deactivate(session, identity):
    body = ConversationBody.model_construct(tenant_id=uuid4(), external_actor_id="account-123")
    return handlers.DeactivateConversationCommandHandler(database(session), Settings()).handle(
        DeactivateConversationCommand(identity, body, "company-membership-service"))


class TestDeactivateConversationCommandHandler:
    @pytest.mark.parametrize("active", [True, False])
    async def test_conversation_is_deleted_with_its_messages(self, active):
        current = SimpleNamespace(id=uuid4(), is_active=active, expires_at=NOW + timedelta(days=1), updated_at=NOW)
        session = Session(current)

        await deactivate(session, current.id)

        assert session.deleted == ["ai_conversation_messages", "ai_conversations"]

    async def test_missing_or_foreign_conversation_is_left_alone_without_an_error(self):
        session = Session(None)

        await deactivate(session, uuid4())

        assert session.deleted == []
