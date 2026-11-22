from unittest.mock import AsyncMock, patch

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

    def test_context_window_must_be_positive(self):
        with pytest.raises(ValidationError):
            model_body(context_window=0)
