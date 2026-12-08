import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.admin_configuration import handlers
from app.features.admin_configuration.queries import ListProvidersQuery
from tests.common.fakes import FakeSession, database, no_database, provider_row


class TestListProvidersQueryHandler:
    async def test_lists_providers_without_credentials(self):
        session = FakeSession(models=[provider_row(code="ollama"), provider_row(code="openai")])

        rows = await handlers.ListProvidersQueryHandler(database(session), Settings()).handle(ListProvidersQuery())

        assert [row["code"] for row in rows] == ["ollama", "openai"]
        assert all("api_key" not in row for row in rows)

    def test_unconfigured_persistence_is_unavailable(self):
        with pytest.raises(ExecutionError) as error:
            handlers.ListProvidersQueryHandler(no_database(), Settings())
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE

    async def test_empty_providers_table_returns_empty_list(self):
        rows = await handlers.ListProvidersQueryHandler(database(FakeSession(models=[])), Settings()).handle(ListProvidersQuery())

        assert rows == []
