from datetime import timedelta
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.db.base import utc_now
from app.features.entitlement import handlers
from app.features.entitlement.commands import SyncEntitlementCommand
from app.features.entitlement.schemas import EntitlementSnapshot
from tests.common.fakes import database, no_database


def snapshot(evaluated_at=None, **changes):
    values = dict(tenant_id=uuid4(), capability_code="AI_ACCESS", is_entitled=False, source_revision=3,
                  source_evaluated_at=evaluated_at or utc_now())
    return EntitlementSnapshot(**(values | changes))


class TestSyncEntitlementCommandHandler:
    async def test_package_snapshot_is_projected(self, stub_service):
        body = snapshot()
        projection = stub_service(handlers, "EntitlementProjection", "ingest", result={"applied": True})

        result = await handlers.SyncEntitlementCommandHandler(database(), Settings()).handle(SyncEntitlementCommand(body))

        assert result == {"applied": True}
        projection.ingest.assert_awaited_once_with(body)

    async def test_snapshot_from_the_future_is_rejected(self):
        with pytest.raises(ExecutionError) as error:
            await handlers.SyncEntitlementCommandHandler(database(), Settings()).handle(
                SyncEntitlementCommand(snapshot(utc_now() + timedelta(minutes=1))))
        assert error.value.code == ErrorCode.ENTITLEMENT_INVALID_INPUT

    async def test_unconfigured_persistence_is_unavailable(self):
        with pytest.raises(ExecutionError) as error:
            await handlers.SyncEntitlementCommandHandler(no_database(), Settings()).handle(SyncEntitlementCommand(snapshot()))
        assert error.value.code == ErrorCode.PERSISTENCE_UNAVAILABLE

    def test_entitled_snapshot_needs_its_subscription_window(self):
        with pytest.raises(ValueError):
            snapshot(is_entitled=True)
