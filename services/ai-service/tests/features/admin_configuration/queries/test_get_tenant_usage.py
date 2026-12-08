from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.admin_configuration import handlers
from app.features.admin_configuration.queries import GetTenantUsageQuery
from tests.common.fakes import database


class TestGetTenantUsageQueryHandler:
    async def test_reads_usage_of_the_requested_association(self, stub_service):
        tenant = uuid4()
        meter = stub_service(handlers, "UsageMeter", "usage", result={"tenant_id": tenant, "analyses_used": 3, "analyses_limit": 10})

        usage = await handlers.GetTenantUsageQueryHandler(database(), Settings()).handle(GetTenantUsageQuery(tenant))

        assert (usage["analyses_used"], usage["analyses_limit"]) == (3, 10)
        meter.usage.assert_awaited_once_with(tenant)

    async def test_meter_failure_reaches_the_caller(self, stub_service):
        stub_service(handlers, "UsageMeter", "usage", error=ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE))

        with pytest.raises(ExecutionError) as error:
            await handlers.GetTenantUsageQueryHandler(database(), Settings()).handle(GetTenantUsageQuery(uuid4()))
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE

    async def test_zero_usage_returns_zero_counts(self, stub_service):
        tenant = uuid4()
        stub_service(handlers, "UsageMeter", "usage", result={"tenant_id": tenant, "analyses_used": 0, "analyses_limit": 0})

        usage = await handlers.GetTenantUsageQueryHandler(database(), Settings()).handle(GetTenantUsageQuery(tenant))

        assert (usage["analyses_used"], usage["analyses_limit"]) == (0, 0)
