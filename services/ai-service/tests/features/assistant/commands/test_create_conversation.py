from datetime import timedelta
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant import handlers
from app.features.assistant.commands import CreateConversationCommand
from app.features.integration.schemas import ConversationCreateBody
from tests.common.data import NOW
from tests.common.fakes import database, no_database


def create(db, actor="account-123", expires_at=None, tenant=None):
    body = ConversationCreateBody.model_construct(tenant_id=tenant or uuid4(), external_actor_id=actor, expires_at=expires_at)
    return handlers.CreateConversationCommandHandler(db, Settings()).handle(CreateConversationCommand(body, "company-membership-service"))


class TestCreateConversationCommandHandler:
    async def test_conversation_is_opened_for_the_actor(self, stub_service):
        tenant = uuid4()
        conversations = stub_service(handlers, "ConversationService", "create", result={"conversation_id": uuid4(), "is_active": True})

        result = await create(database(), tenant=tenant, expires_at=NOW + timedelta(days=1))

        assert result["is_active"] is True
        conversations.create.assert_awaited_once_with(tenant, "company-membership-service", "account-123", NOW + timedelta(days=1))

    async def test_actor_id_with_space_is_rejected(self):
        with pytest.raises(ExecutionError) as error:
            await create(database(), actor="account 123")
        assert error.value.code == ErrorCode.CONVERSATION_INVALID_INPUT

    async def test_expiry_without_time_zone_is_rejected(self):
        with pytest.raises(ExecutionError) as error:
            await create(database(), expires_at=NOW.replace(tzinfo=None) + timedelta(days=1))
        assert error.value.code == ErrorCode.CONVERSATION_INVALID_INPUT

    async def test_unconfigured_persistence_is_unavailable(self):
        with pytest.raises(ExecutionError) as error:
            await create(no_database())
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE
