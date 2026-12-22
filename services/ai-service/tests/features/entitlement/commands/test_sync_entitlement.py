from datetime import timedelta
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.db.base import utc_now
from app.features.entitlement import handlers
from app.features.entitlement.commands import SyncEntitlementCommand
from app.features.entitlement.schemas import EntitlementSnapshot
from app.models.entitlement import AiEntitlementProjection
from tests.common.fakes import FakeSession, database, no_database


def snapshot(evaluated_at=None, **changes):
    values = dict(tenant_id=uuid4(), capability_code="AI_ACCESS", is_entitled=False, source_revision=3,
                  source_evaluated_at=evaluated_at or utc_now())
    return EntitlementSnapshot(**(values | changes))


class TestSyncEntitlementCommandHandler:
    @pytest.mark.parametrize("limit", [60, 61])
    async def test_retire_old_server_settings_preserves_purchased_analysis_limit(self, limit):
        body = snapshot(capability_code="ADVANCED_ANALYTICS", source_plan_version_id=uuid4(),
                        ai_usage_limits={"analyses_per_month": limit})
        row = AiEntitlementProjection(**body.model_dump())
        row.source_revision -= 1
        row.ai_usage_limits = {"analyses_per_month": 60, "max_concurrent_requests": 3,
                               "reserved_slots": 1, "priority_weight": 2}
        handler = handlers.SyncEntitlementCommandHandler(database(FakeSession(row)), Settings())
        if limit == 60:
            await handler.handle(SyncEntitlementCommand(body))
            assert row.ai_usage_limits == {"analyses_per_month": 60}
        else:
            with pytest.raises(ExecutionError) as error:
                await handler.handle(SyncEntitlementCommand(body))
            assert error.value.code == ErrorCode.ENTITLEMENT_SOURCE_CONFLICT
            assert row.source_revision == 2

    @pytest.mark.parametrize("capability", ["AI_ACCESS", "B2B_NETWORKING"])
    async def test_new_lease_retires_unused_limits_without_granting_access(self, capability):
        body = snapshot(capability_code=capability, source_plan_version_id=uuid4())
        row = AiEntitlementProjection(**body.model_dump())
        row.ai_usage_limits = {"analyses_per_month": 10}
        row.is_entitled = True
        row.source_revision -= 1
        handler = handlers.SyncEntitlementCommandHandler(database(FakeSession(row)), Settings())
        result = await handler.handle(SyncEntitlementCommand(body))
        assert result["status"] == "APPLIED"
        assert row.ai_usage_limits is None and not row.is_entitled

    @pytest.mark.parametrize("capability,revision", [("AI_ACCESS", 3), ("ADVANCED_ANALYTICS", 2)])
    async def test_conflicting_replay_or_changed_analysis_limit_is_rejected(self, capability, revision):
        body = snapshot(capability_code=capability, source_plan_version_id=uuid4())
        row = AiEntitlementProjection(**body.model_dump())
        row.ai_usage_limits = {"analyses_per_month": 10}
        row.source_revision = revision
        handler = handlers.SyncEntitlementCommandHandler(database(FakeSession(row)), Settings())
        with pytest.raises(ExecutionError) as error:
            await handler.handle(SyncEntitlementCommand(body))
        assert error.value.code == ErrorCode.ENTITLEMENT_SOURCE_CONFLICT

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

