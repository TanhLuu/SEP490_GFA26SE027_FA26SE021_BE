from types import SimpleNamespace
from unittest.mock import AsyncMock, patch
from uuid import uuid4

from app.core.config import Settings
from app.features.admin_configuration import handlers
from app.features.admin_configuration.queries import GetTenantsUsageQuery
from tests.common.fakes import FakeSession, database


def entitlement(tenant, analyses=None, entitled=True):
    limits = None if analyses is None else {"analyses_per_month": analyses}
    return SimpleNamespace(tenant_id=tenant, is_entitled=entitled, ai_usage_limits=limits)


async def read(tenants, scopes, entitlements=()):
    with patch("app.features.entitlement.usage_meter.across_associations", AsyncMock(return_value=scopes)):
        result = await handlers.GetTenantsUsageQueryHandler(database(FakeSession(models=list(entitlements))), Settings()).handle(
            GetTenantsUsageQuery(tuple(tenants)))
    return {row["tenant_id"]: row for row in result["tenants"]}


class TestGetTenantsUsageQueryHandler:
    async def test_counts_add_up_across_association_schemas(self):
        tenant = uuid4()

        rows = await read([tenant], [[(tenant, 4, 1, 2)], [(tenant, 3, 0, 1)]], [entitlement(tenant, analyses=10)])

        assert (rows[tenant]["succeeded"], rows[tenant]["failed"], rows[tenant]["analyses_used"], rows[tenant]["analyses_limit"]) == (7, 1, 3, 10)

    async def test_association_without_activity_reports_zero(self):
        quiet = uuid4()

        rows = await read([quiet], [[]], [entitlement(quiet, analyses=5)])

        assert (rows[quiet]["succeeded"], rows[quiet]["failed"], rows[quiet]["analyses_used"]) == (0, 0, 0)

    async def test_limit_is_unknown_while_plan_limits_are_not_configured(self):
        unconfigured, not_entitled = uuid4(), uuid4()

        rows = await read([unconfigured, not_entitled], [[]], [entitlement(not_entitled, entitled=False)])

        assert rows[unconfigured]["analyses_limit"] is None
        assert rows[not_entitled]["analyses_limit"] == 0

    async def test_rows_of_other_associations_are_ignored(self):
        asked, other = uuid4(), uuid4()

        rows = await read([asked], [[(other, 9, 9, 9)]])

        assert list(rows) == [asked] and rows[asked]["succeeded"] == 0
