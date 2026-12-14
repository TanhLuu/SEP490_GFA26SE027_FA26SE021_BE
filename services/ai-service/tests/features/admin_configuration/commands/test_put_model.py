from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.features.admin_configuration import handlers
from app.features.admin_configuration.commands import PutModelCommand
from app.features.admin_configuration.provider_connection import ProviderConnectionTester
from tests.common.fakes import FakeSession, database, model_body, provider_row


def put(session, body=None):
    return handlers.PutModelCommandHandler(database(session), Settings()).handle(PutModelCommand("qwen", body or model_body()))


def kinds(value):
    return patch.object(ProviderConnectionTester, "model_kinds", AsyncMock(return_value=value))


class TestPutModelCommandHandler:
    async def test_new_chat_model_is_saved(self):
        provider = provider_row()
        session = FakeSession(provider, provider, None, False)

        with kinds(("CHAT",)):
            result = await put(session)

        assert (result["code"], result["provider_id"], result["model_kind"]) == ("qwen", provider.id, "CHAT")
        assert len(session.added) == 1

    async def test_unknown_provider_is_not_found(self):
        with pytest.raises(BoundaryError) as error:
            await put(FakeSession(None), model_body(provider_code="missing"))
        assert (error.value.code, error.value.status) == ("AI_ADMIN_PROVIDER_NOT_FOUND", 404)

    async def test_context_window_above_the_server_context_is_refused(self):
        settings = Settings()
        body = model_body(context_window=settings.model_context_window_max + 1, max_output_tokens=1024)

        with pytest.raises(BoundaryError) as error:
            await put(FakeSession(provider_row()), body)

        assert (error.value.code, error.value.status) == ("AI_ADMIN_CONTEXT_WINDOW_EXCEEDS_SERVER", 400)

    async def test_an_empty_context_window_is_the_server_context(self):
        session = FakeSession(provider := provider_row(), provider, None, False)

        with kinds(("CHAT",)):
            result = await put(session, model_body(context_window=None))

        assert result["context_window"] == Settings().model_context_window_max

    async def test_a_model_selected_in_runtime_cannot_be_disabled(self, runtime_state):
        runtime_state.return_value = True
        provider = provider_row()
        existing = SimpleNamespace(id=uuid4(), provider_id=provider.id, code="qwen", provider_model_name="qwen2.5:3b",
                                   model_kind="CHAT", is_enabled=True)
        session = FakeSession(provider, provider, existing, False, True)

        with kinds(("CHAT",)), pytest.raises(BoundaryError) as error:
            await put(session, model_body(is_enabled=False))

        assert (error.value.code, error.value.status) == ("AI_RUNTIME_RESOURCE_IN_USE", 409)
        assert existing.is_enabled is True

    def test_context_window_must_be_positive(self):
        with pytest.raises(ValidationError):
            model_body(context_window=0)
