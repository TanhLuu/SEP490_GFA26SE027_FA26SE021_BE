from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.features.admin_configuration import handlers
from app.features.admin_configuration.commands import DeleteModelCommand
from tests.common.fakes import FakeSession, database, provider_row


def delete(session):
    return handlers.DeleteModelCommandHandler(database(session), Settings()).handle(DeleteModelCommand("ollama", "qwen"))


class TestDeleteModelCommandHandler:
    async def test_unused_model_is_deleted(self):
        model = SimpleNamespace(id=uuid4())
        session = FakeSession(provider_row(), model, False)

        with patch("app.features.admin_configuration.service.used_anywhere", AsyncMock(return_value=False)):
            assert await delete(session) == {"deleted": True}

        assert session.deleted == [model]

    async def test_model_selected_in_runtime_is_kept(self, runtime_state):
        runtime_state.return_value = True
        session = FakeSession(provider_row(), SimpleNamespace(id=uuid4()), True)

        with patch("app.features.admin_configuration.service.used_anywhere", AsyncMock(return_value=False)):
            with pytest.raises(BoundaryError) as error:
                await delete(session)

        assert error.value.code == "AI_RUNTIME_RESOURCE_IN_USE"
        assert session.deleted == []

    async def test_unknown_model_is_not_found(self):
        with pytest.raises(BoundaryError) as error:
            await delete(FakeSession(provider_row(), None))
        assert (error.value.code, error.value.status) == ("AI_ADMIN_MODEL_NOT_FOUND", 404)
