"""Monthly analysis allowance from durable successful results; no separate counters."""
from datetime import timedelta, timezone
from sqlalchemy import func, select
from app.db.base import utc_now
from app.db.tenancy import across_associations
from app.models import AiExecution, AiModel, AiProvider
from app.core.errors import ErrorCode, ExecutionError
from app.features.entitlement.package_policy import usage_limits

VIETNAM = timezone(timedelta(hours=7))


def month_window(now=None):
    start = (now or utc_now()).astimezone(VIETNAM).replace(day=1, hour=0, minute=0, second=0, microsecond=0)
    end = start.replace(year=start.year+1, month=1) if start.month == 12 else start.replace(month=start.month+1)
    return start.astimezone(timezone.utc), end.astimezone(timezone.utc)


def analysis_filters(tenant, now=None):
    start, end = month_window(now)
    return (AiExecution.tenant_id == tenant, AiExecution.capability == 'engagement.analysis',
        AiExecution.started_at >= start, AiExecution.started_at < end,
        AiExecution.resolution_kind == 'PROVIDER')


async def require_analysis_capacity(session, tenant, entitlement):
    # Caller holds the tenant transaction lock, shared with claim finalization.
    maximum = usage_limits(entitlement).analyses_per_month or 0
    used = await session.scalar(select(func.count()).select_from(AiExecution).where(
        *analysis_filters(tenant), AiExecution.status == 'SUCCEEDED')) or 0
    if used >= maximum:
        raise ExecutionError(ErrorCode.ANALYSIS_LIMIT_REACHED)
    running = await session.scalar(select(func.count()).select_from(AiExecution).where(
        *analysis_filters(tenant), AiExecution.status.in_(('RUNNING','PENDING')))) or 0
    if used + running >= maximum:
        # In-flight work can fail and does not consume an allowance. Do not claim the month is exhausted yet.
        raise ExecutionError(ErrorCode.BUSY)


def analysis_limit(entitlement):
    """Monthly analyses of the association's plan; None while the plan's AI limits are not configured."""
    if entitlement is not None and not entitlement.is_entitled and entitlement.ai_usage_limits is None:
        return 0
    try:
        return usage_limits(entitlement).analyses_per_month or 0
    except ExecutionError:
        return None



class UsageMeter:
    def __init__(self, database, settings=None):
        self.database = database

    async def usage(self, tenant):
        from app.models.entitlement import AiEntitlementProjection
        async with self.database.sessions() as session:
            maximum = analysis_limit(await session.get(AiEntitlementProjection, (tenant, "ADVANCED_ANALYTICS")))
            if maximum is None:
                raise ExecutionError(ErrorCode.USAGE_LIMIT_NOT_CONFIGURED)
            used = await session.scalar(select(func.count()).select_from(AiExecution).where(
                *analysis_filters(tenant), AiExecution.status == 'SUCCEEDED')) or 0
            start, end = month_window()
            counts = (await session.execute(select(
                func.count().filter(AiExecution.status == 'SUCCEEDED'),
                func.count().filter(AiExecution.status.in_(('FAILED', 'CANCELLED'))))
                .where(AiExecution.tenant_id == tenant, AiExecution.started_at >= start, AiExecution.started_at < end))).one()
        return dict(tenant_id=tenant, period_start=start, period_end=end, analyses_used=used,
            analyses_limit=maximum, analyses_remaining=max(0, maximum-used), succeeded=counts[0], failed=counts[1])

    async def tenants_usage(self, tenants):
        """This month's analyses, limit and request outcomes of several associations (Super Admin statistics table)."""
        from app.models.entitlement import AiEntitlementProjection
        ids = list(dict.fromkeys(tenants))
        start, end = month_window()

        async def read(session):
            return (await session.execute(select(AiExecution.tenant_id,
                func.count().filter(AiExecution.status == 'SUCCEEDED'),
                func.count().filter(AiExecution.status.in_(('FAILED', 'CANCELLED'))),
                func.count().filter(AiExecution.status == 'SUCCEEDED', AiExecution.capability == 'engagement.analysis',
                                    AiExecution.resolution_kind == 'PROVIDER'))
                .where(AiExecution.tenant_id.in_(ids), AiExecution.started_at >= start, AiExecution.started_at < end)
                .group_by(AiExecution.tenant_id))).all()
        async with self.database.sessions() as session:
            scopes = await across_associations(session, lambda: read(session), include_public=False)
            entitlements = {row.tenant_id: row for row in (await session.scalars(select(AiEntitlementProjection).where(
                AiEntitlementProjection.tenant_id.in_(ids), AiEntitlementProjection.capability_code == "ADVANCED_ANALYTICS"))).all()}
        totals = {tenant: [0, 0, 0] for tenant in ids}
        for rows in scopes:
            for tenant, succeeded, failed, analyses in rows:
                if tenant in totals:
                    counts = totals[tenant]
                    counts[0] += succeeded; counts[1] += failed; counts[2] += analyses
        return dict(period_start=start, period_end=end, tenants=[
            dict(tenant_id=tenant, analyses_used=analyses, analyses_limit=analysis_limit(entitlements.get(tenant)),
                 succeeded=succeeded, failed=failed) for tenant, (succeeded, failed, analyses) in totals.items()])

    async def statistics(self):
        async def read(session):
            rows = (await session.execute(select(AiModel.id.label('model_id'), AiProvider.code.label('provider_code'),
                AiModel.code.label('model_code'), AiModel.display_name.label('display_name'), func.count(AiExecution.id).label('requests'),
                func.count().filter(AiExecution.status == 'SUCCEEDED').label('succeeded'),
                func.count().filter(AiExecution.status.in_(('FAILED','CANCELLED'))).label('failed'))
                .select_from(AiModel).join(AiProvider).outerjoin(AiExecution, AiExecution.model_id == AiModel.id)
                .group_by(AiModel.id, AiProvider.code))).mappings().all()
            return [dict(row) for row in rows]
        async with self.database.sessions() as session:
            scopes = await across_associations(session, lambda: read(session), include_public=False)
        models = {}
        for rows in scopes:
            for row in rows:
                key = row['model_id']
                if key not in models:
                    models[key] = row
                else:
                    for name in ('requests', 'succeeded', 'failed'):
                        models[key][name] += row[name]
        return dict(models=list(models.values()))
