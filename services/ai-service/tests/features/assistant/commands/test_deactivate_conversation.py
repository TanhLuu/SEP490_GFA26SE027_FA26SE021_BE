from datetime import timedelta
from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant import handlers
from app.features.assistant.commands import DeactivateConversationCommand
from app.features.integration.schemas import ConversationBody
from tests.common.data import NOW
from tests.common.fakes import FakeSession, database


def conversation(active=True):
    return SimpleNamespace(id=uuid4(), is_active=active, expires_at=NOW + timedelta(days=1), updated_at=NOW)


def deactivate(session, identity):
    body = ConversationBody.model_construct(tenant_id=uuid4(), external_actor_id="account-123")
    return handlers.DeactivateConversationCommandHandler(database(session), Settings()).handle(
        DeactivateConversationCommand(identity, body, "company-membership-service"))


class TestDeactivateConversationCommandHandler:
    async def test_open_conversation_is_closed(self):
        current = conversation()

        await deactivate(FakeSession(current), current.id)

        assert current.is_active is False
        assert current.updated_at > NOW

    async def test_closed_conversation_stays_closed(self):
        current = conversation(active=False)

        await deactivate(FakeSession(current), current.id)

        assert (current.is_active, current.updated_at) == (False, NOW)

    async def test_conversation_of_another_actor_is_not_found(self):
        with pytest.raises(ExecutionError) as error:
            await deactivate(FakeSession(None), uuid4())
        assert error.value.code == ErrorCode.CONVERSATION_NOT_FOUND
