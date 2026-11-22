from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.entitlement import handlers
from app.features.entitlement.commands import SyncCompanyMembershipCommand
from app.features.entitlement.company_membership_schemas import CompanyMembershipSnapshot
from tests.common.fakes import database


def snapshot(**changes):
    values = dict(tenant_id=uuid4(), company_id=uuid4(), membership_id=uuid4(), company_version=2, membership_version=5,
                  eligible=True, display_name="Bao Bì Minh Phát", description="Sản xuất thùng carton 5 lớp")
    return CompanyMembershipSnapshot(**(values | changes))


class TestSyncCompanyMembershipCommandHandler:
    async def test_member_company_is_projected(self, stub_service):
        body = snapshot()
        projection = stub_service(handlers, "CompanyMembershipProjection", "ingest", result={"applied": True})

        assert await handlers.SyncCompanyMembershipCommandHandler(database(), Settings()).handle(SyncCompanyMembershipCommand(body)) == {"applied": True}
        projection.ingest.assert_awaited_once_with(body)

    async def test_stale_version_conflict_reaches_the_caller(self, stub_service):
        stub_service(handlers, "CompanyMembershipProjection", "ingest", error=ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE))

        with pytest.raises(ExecutionError) as error:
            await handlers.SyncCompanyMembershipCommandHandler(database(), Settings()).handle(SyncCompanyMembershipCommand(snapshot()))
        assert error.value.code == ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE

    def test_ineligible_snapshot_carries_no_profile(self):
        with pytest.raises(ValidationError):
            snapshot(eligible=False)
