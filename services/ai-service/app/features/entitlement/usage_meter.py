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



class UsageMeter:
    def __init__(self, database, settings=None):
        self.database = database

    async def usage(self, tenant):
        from app.models.entitlement import AiEntitlementProjection
        async with self.database.sessions() as session:
            entitlement = await session.get(AiEntitlementProjection, (tenant, "ADVANCED_ANALYTICS"))
            maximum = (0 if entitlement is not None and not entitlement.is_entitled and entitlement.ai_usage_limits is None
                       else usage_limits(entitlement).analyses_per_month or 0)
            used = await session.scalar(select(func.count()).select_from(AiExecution).where(
                *analysis_filters(tenant), AiExecution.status == 'SUCCEEDED')) or 0
            start, end = month_window()
            counts = (await session.execute(select(
                func.count().filter(AiExecution.status == 'SUCCEEDED'),
                func.count().filter(AiExecution.status.in_(('FAILED', 'CANCELLED'))))
                .where(AiExecution.tenant_id == tenant, AiExecution.started_at >= start, AiExecution.started_at < end))).one()
        return dict(tenant_id=tenant, period_start=start, period_end=end, analyses_used=used,
            analyses_limit=maximum, analyses_remaining=max(0, maximum-used), succeeded=counts[0], failed=counts[1])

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
