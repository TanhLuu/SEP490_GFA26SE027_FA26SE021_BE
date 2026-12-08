from unittest.mock import AsyncMock, patch

import pytest

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.features.admin_configuration import handlers
from app.features.admin_configuration.provider_connection import ProviderConnectionTester
from app.features.admin_configuration.queries import AvailableModelsQuery
from tests.common.fakes import FakeSession, database, provider_row


def read(session):
    return handlers.AvailableModelsQueryHandler(database(session), Settings()).handle(AvailableModelsQuery("ollama"))


class TestAvailableModelsQueryHandler:
    async def test_asks_provider_for_its_model_list(self):
        probe = AsyncMock(return_value={"success": True, "code": "AI_CONNECTION_OK", "models": ["qwen2.5:3b"]})

        with patch.object(ProviderConnectionTester, "test", probe):
            result = await read(FakeSession(provider_row()))

        assert result["models"] == ["qwen2.5:3b"]
        assert probe.await_args.kwargs == {"discovery": True}

    async def test_unknown_provider_is_not_found(self):
        with pytest.raises(BoundaryError) as error:
            await read(FakeSession(None))
        assert error.value.code == "AI_ADMIN_PROVIDER_NOT_FOUND"

    async def test_provider_with_no_models_returns_empty_list(self):
        probe = AsyncMock(return_value={"success": True, "code": "AI_CONNECTION_OK", "models": []})

        with patch.object(ProviderConnectionTester, "test", probe):
            result = await read(FakeSession(provider_row()))

        assert result["models"] == []
