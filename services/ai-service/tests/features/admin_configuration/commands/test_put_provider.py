import pytest

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.admin_configuration import handlers
from app.features.admin_configuration.commands import PutProviderCommand
from app.features.admin_configuration.schemas import ProviderBody
from tests.common.fakes import FakeSession, database, no_database, provider_row


def put(session, base_url="http://ollama:11434/v1/", display_name="Ollama"):
    return handlers.PutProviderCommandHandler(database(session), Settings()).handle(
        PutProviderCommand("ollama", ProviderBody(display_name=display_name, base_url=base_url, is_enabled=True)))


class TestPutProviderCommandHandler:
    async def test_new_provider_is_saved_with_metadata_only(self):
        session = FakeSession(None)

        result = await put(session)

        assert len(session.added) == 1
        assert result["base_url"] == "http://ollama:11434/v1"
        assert set(result) == {"id", "code", "display_name", "base_url", "is_enabled", "created_at", "updated_at"}

    async def test_existing_provider_is_updated_in_place(self):
        row = provider_row(display_name="Old name")
        session = FakeSession(row)

        result = await put(session, display_name="Ollama local")

        assert session.added == []
        assert result["display_name"] == row.display_name == "Ollama local"

    @pytest.mark.parametrize("base_url", ["http://ollama:65536", "ftp://ollama"])
    async def test_invalid_address_is_rejected(self, base_url):
        session = FakeSession(None)

        with pytest.raises(BoundaryError) as error:
            await put(session, base_url=base_url)

        assert (error.value.code, error.value.status) == ("AI_ADMIN_PROVIDER_CONFIGURATION_INVALID", 400)
        assert session.added == []

    def test_unconfigured_persistence_is_unavailable(self):
        with pytest.raises(ExecutionError) as error:
            handlers.PutProviderCommandHandler(no_database(), Settings())
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE
