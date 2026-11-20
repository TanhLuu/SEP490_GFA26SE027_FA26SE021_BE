from unittest.mock import AsyncMock, patch

import pytest

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.features.admin_configuration import commands, handlers
from app.features.admin_configuration.provider_connection import ProviderConnectionTester
from tests.common.fakes import FakeSession, database, provider_row


def run(session, model_code=None):
    return handlers.TestConnectionCommandHandler(database(session), Settings()).handle(
        commands.TestConnectionCommand("ollama", model_code))


class TestTestConnectionCommandHandler:
    async def test_saved_provider_is_probed_after_the_session_closes(self):
        probe = AsyncMock(return_value={"success": True, "code": "AI_CONNECTION_OK"})

        with patch.object(ProviderConnectionTester, "test", probe):
            result = await run(FakeSession(provider_row()))

        assert result["code"] == "AI_CONNECTION_OK"
        provider, model = probe.await_args.args
        assert (provider["code"], model, probe.await_args.kwargs) == ("ollama", None, {"discovery": False})

    async def test_unknown_provider_sends_no_probe(self):
        probe = AsyncMock()

        with patch.object(ProviderConnectionTester, "test", probe), pytest.raises(BoundaryError) as error:
            await run(FakeSession(None))

        assert error.value.status == 404
        probe.assert_not_awaited()

    async def test_unknown_model_is_not_found(self):
        with pytest.raises(BoundaryError) as error:
            await run(FakeSession(provider_row(), None), model_code="missing")
        assert error.value.code == "AI_ADMIN_MODEL_NOT_FOUND"
