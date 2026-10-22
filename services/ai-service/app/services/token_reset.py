import hashlib
from sqlalchemy import func, select
from sqlalchemy.exc import SQLAlchemyError
from app.db.base import utc_now
from app.db.tenancy import across_associations
from app.models.token_reset import AiTokenBudgetReset
from app.models.token_budget import AiTokenUsagePeriod
from app.services.token_budget import lock_tenant, period_windows
from app.services.errors import ErrorCode, ExecutionError


class TokenResetService:
    def __init__(self, database):
        self.database = database

    async def reset(self, body):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions.begin() as session:
                key = int.from_bytes(hashlib.sha256(b'ai-token-reset:' + body.request_id.bytes).digest()[:8], 'big', signed=True)
                await session.execute(select(func.pg_advisory_xact_lock(key)))
                previous = await session.get(AiTokenBudgetReset, body.request_id)
                if previous is not None:
                    if (previous.actor_account_id, previous.tenant_id, previous.period_kind) != (body.actor_account_id, body.tenant_id, body.period_kind):
                        raise ExecutionError(ErrorCode.TOKEN_RESET_CONFLICT)
                    return self.result(previous, duplicate=True)
                at = utc_now()
                windows = [(kind, start) for kind, start, _ in period_windows(at) if body.period_kind in (kind, 'BOTH')]
                # Enumerate current periods only. Associations without usage already have zero counters.
                async def current():
                    found = set()
                    for kind, start in windows:
                        found.update((await session.scalars(select(AiTokenUsagePeriod.tenant_id).where(
                            AiTokenUsagePeriod.period_kind == kind, AiTokenUsagePeriod.period_start_utc == start,
                            *([AiTokenUsagePeriod.tenant_id == body.tenant_id] if body.tenant_id else [])))).all())
                    return found
                candidates = set().union(*await across_associations(session, current, include_public=False))
                # Same lock as reserve/reconcile/recovery. Sorting also prevents concurrent bulk/single deadlocks.
                for tenant in sorted(candidates):
                    await lock_tenant(session, tenant)
                async def clear():
                    cleared = []
                    for kind, start in windows:
                        for row in (await session.scalars(select(AiTokenUsagePeriod).where(
                            AiTokenUsagePeriod.period_kind == kind, AiTokenUsagePeriod.period_start_utc == start,
                            *([AiTokenUsagePeriod.tenant_id == body.tenant_id] if body.tenant_id else []),
                            AiTokenUsagePeriod.tenant_id.in_(candidates)).with_for_update())).all():
                            cleared.append(dict(tenant_id=str(row.tenant_id), period_kind=kind, period_start_utc=start.isoformat(),
                                used_tokens_before=row.used_tokens, reserved_tokens_preserved=row.reserved_tokens))
                            # In-flight requests retain their reservations and are charged when they finish.
                            row.used_tokens = 0
                            row.updated_at = at
                    return cleared
                details = [item for part in await across_associations(session, clear, include_public=False) for item in part]
                audit = AiTokenBudgetReset(id=body.request_id, actor_account_id=body.actor_account_id,
                    tenant_id=body.tenant_id, period_kind=body.period_kind, affected_tenants=len(candidates),
                    cleared_tokens=sum(item['used_tokens_before'] for item in details), details=details, created_at=at)
                session.add(audit)
                await session.flush()
                return self.result(audit)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None

    @staticmethod
    def result(row, duplicate=False):
        return dict(request_id=row.id, tenant_id=row.tenant_id, period_kind=row.period_kind,
            affected_tenants=row.affected_tenants, cleared_tokens=row.cleared_tokens, reset_at=row.created_at, duplicate=duplicate)
