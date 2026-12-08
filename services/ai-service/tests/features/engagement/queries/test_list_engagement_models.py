from unittest.mock import AsyncMock

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers
from app.features.engagement.queries import ListEngagementModelsQuery
from tests.common.engagement import FakeRegistry, model_row


def read():
    return handlers.ListEngagementModelsQueryHandler(None).handle(ListEngagementModelsQuery())


class TestListEngagementModelsQueryHandler:
    async def test_newest_version_comes_first(self, monkeypatch):
        registry = FakeRegistry(monkeypatch)
        older, newer = model_row(model_version="v1"), model_row(model_version="v2", is_active=True)
        registry.rows += [older, newer]

        views = await read()

        assert [(v.model_version, v.is_active) for v in views] == [("v2", True), ("v1", False)]

    async def test_no_training_yet_is_an_empty_list(self, monkeypatch):
        FakeRegistry(monkeypatch)

        assert await read() == []

    async def test_registry_failure_reaches_the_caller(self, monkeypatch):
        monkeypatch.setattr(handlers.EngagementModelAdministration, "list", AsyncMock(side_effect=ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)))

        with pytest.raises(ExecutionError) as error:
            await read()
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE
