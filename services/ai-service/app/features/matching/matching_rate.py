"""Per-company sliding-minute admission, recorded in the existing execution journal."""
from datetime import timedelta
from uuid import uuid4
from sqlalchemy import func, select
from app.db.base import utc_now
from app.models import AiExecution
from app.features.entitlement.service import require_entitlement
from app.core.errors import ErrorCode, ExecutionError
from app.db.tenant_lock import lock_tenant
from app.features.execution.feature_scope import MATCHING, scoped_feature


@scoped_feature(MATCHING)
async def admit(database, tenant, company, maximum):
    async with database.sessions.begin() as session:
        await lock_tenant(session, tenant)
        await require_entitlement(session, tenant)
        now = utc_now()
        # Company is a trusted owner identifier supplied by B2B, never the need ID.
        key = str(company)
        count = await session.scalar(select(func.count()).select_from(AiExecution).where(
            AiExecution.tenant_id == tenant, AiExecution.capability == 'matching.request',
            AiExecution.request_fingerprint == key, AiExecution.started_at > now-timedelta(minutes=1)))
        if (count or 0) >= maximum:
            raise ExecutionError(ErrorCode.RATE_LIMITED)
        session.add(AiExecution(id=uuid4(), tenant_id=tenant, capability='matching.request',
            correlation_id=str(uuid4()), request_fingerprint=key, status='SUCCEEDED',
            started_at=now, completed_at=now, resolution_kind='EVIDENCE'))
