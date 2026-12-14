import pytest
from pydantic import ValidationError

from app.api.dependencies.service_auth import BoundaryError
from app.core.config import Settings
from app.features.admin_configuration import handlers
from app.features.admin_configuration.commands import PutProviderCommand
from app.features.admin_configuration.schemas import ProviderBody
from tests.common.fakes import FakeSession, database, provider_row


def put(session, base_url="http://ollama:11434/v1/", display_name="Ollama", is_enabled=True, max_concurrency=2):
    return handlers.PutProviderCommandHandler(database(session), Settings()).handle(PutProviderCommand("ollama", ProviderBody(
        display_name=display_name, base_url=base_url, is_enabled=is_enabled, max_concurrency=max_concurrency)))


class TestPutProviderCommandHandler:
    async def test_new_provider_is_saved_with_metadata_only(self):
        session = FakeSession(None)

        result = await put(session)

        assert len(session.added) == 1
        assert result["base_url"] == "http://ollama:11434/v1"
        assert set(result) == {"id", "code", "display_name", "base_url", "is_enabled", "max_concurrency", "created_at", "updated_at"}

    async def test_existing_provider_is_updated_in_place(self):
        row = provider_row(display_name="Old name")
        session = FakeSession(row)

        result = await put(session, display_name="Ollama local")

        assert session.added == []
        assert result["display_name"] == row.display_name == "Ollama local"

    async def test_server_slots_are_saved_on_the_provider(self):
        row = provider_row()

        result = await put(FakeSession(row), max_concurrency=4)

        assert result["max_concurrency"] == row.max_concurrency == 4

    @pytest.mark.parametrize("slots", [0, 17])
    def test_server_slots_stay_within_what_admission_supports(self, slots):
        with pytest.raises(ValidationError):
            ProviderBody(display_name="Ollama", base_url="http://ollama:11434/v1", is_enabled=True, max_concurrency=slots)

    @pytest.mark.parametrize(("entitled", "refused"), [(True, True), (False, False)])
    async def test_a_provider_selected_in_runtime_cannot_be_disabled(self, entitled, refused, runtime_state):
        runtime_state.return_value = entitled
        row = provider_row()
        session = FakeSession(row)

        if refused:
            with pytest.raises(BoundaryError) as error:
                await put(session, is_enabled=False)
            assert (error.value.code, error.value.status) == ("AI_RUNTIME_RESOURCE_IN_USE", 409)
            assert row.is_enabled is True
        else:
            assert (await put(session, is_enabled=False))["is_enabled"] is False

    @pytest.mark.parametrize("base_url", ["http://ollama:65536", "ftp://ollama"])
    async def test_invalid_address_is_rejected(self, base_url):
        session = FakeSession(None)

        with pytest.raises(BoundaryError) as error:
            await put(session, base_url=base_url)

        assert (error.value.code, error.value.status) == ("AI_ADMIN_PROVIDER_CONFIGURATION_INVALID", 400)
        assert session.added == []

