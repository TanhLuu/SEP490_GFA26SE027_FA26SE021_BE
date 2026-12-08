from unittest.mock import AsyncMock, patch
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.admin_configuration import handlers
from app.features.admin_configuration.queries import GetStatisticsQuery
from tests.common.fakes import database, no_database


def row(model, requests, succeeded, failed):
    return dict(model_id=model, provider_code="ollama", model_code="qwen", display_name="Qwen",
                requests=requests, succeeded=succeeded, failed=failed)


class TestGetStatisticsQueryHandler:
    async def test_model_totals_add_up_across_associations(self):
        model = uuid4()

        with patch("app.features.entitlement.usage_meter.across_associations",
                   AsyncMock(return_value=[[row(model, 3, 3, 0)], [row(model, 2, 1, 1)]])):
            stats = await handlers.GetStatisticsQueryHandler(database(), Settings()).handle(GetStatisticsQuery())

        assert [(m["requests"], m["succeeded"], m["failed"]) for m in stats["models"]] == [(5, 4, 1)]

    def test_unconfigured_persistence_is_unavailable(self):
        with pytest.raises(ExecutionError) as error:
            handlers.GetStatisticsQueryHandler(no_database(), Settings())
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE

    async def test_no_usage_across_associations_returns_empty_models(self):
        with patch("app.features.entitlement.usage_meter.across_associations", AsyncMock(return_value=[])):
            stats = await handlers.GetStatisticsQueryHandler(database(), Settings()).handle(GetStatisticsQuery())

        assert stats["models"] == []
