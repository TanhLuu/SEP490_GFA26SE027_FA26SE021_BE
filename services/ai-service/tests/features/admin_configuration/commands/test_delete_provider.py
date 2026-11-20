from unittest.mock import AsyncMock, patch

import pytest

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.features.admin_configuration import handlers
from app.features.admin_configuration.commands import DeleteProviderCommand
from tests.common.fakes import FakeSession, database, provider_row


def delete(session):
    return handlers.DeleteProviderCommandHandler(database(session), Settings()).handle(DeleteProviderCommand("ollama"))


class TestDeleteProviderCommandHandler:
    async def test_unused_provider_is_deleted(self):
        row = provider_row()
        session = FakeSession(row, False, False)

        with patch("app.features.admin_configuration.service.used_anywhere", AsyncMock(return_value=False)):
            result = await delete(session)

        assert result == {"deleted": True}
        assert session.deleted == [row]

    async def test_provider_with_models_is_kept(self):
        session = FakeSession(provider_row(), True)

        with pytest.raises(BoundaryError) as error:
            await delete(session)

        assert (error.value.code, error.value.status) == ("AI_ADMIN_PROVIDER_HAS_MODELS", 409)
        assert session.deleted == []

    async def test_provider_used_in_history_is_kept(self):
        session = FakeSession(provider_row(), False)

        with patch("app.features.admin_configuration.service.used_anywhere", AsyncMock(return_value=True)):
            with pytest.raises(BoundaryError) as error:
                await delete(session)

        assert error.value.code == "AI_ADMIN_RESOURCE_IN_USE"
        assert session.deleted == []

    async def test_unknown_provider_is_not_found(self):
        with pytest.raises(BoundaryError) as error:
            await delete(FakeSession(None))
        assert (error.value.code, error.value.status) == ("AI_ADMIN_PROVIDER_NOT_FOUND", 404)
