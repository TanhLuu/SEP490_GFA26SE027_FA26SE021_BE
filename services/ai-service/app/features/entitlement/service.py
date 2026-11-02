from datetime import timedelta

from sqlalchemy import select
from sqlalchemy.exc import SQLAlchemyError

from app.db.base import utc_now
from app.models.entitlement import AiEntitlementProjection
from app.features.entitlement.schemas import EntitlementSnapshot
from app.core.errors import ErrorCode, ExecutionError
from app.db.tenant_lock import lock_tenant

from app.features.execution.feature_scope import current_feature


async def require_entitlement(session, tenant, now=None, *, capability=None):
    now = now or utc_now()
    row = await session.get(AiEntitlementProjection, (tenant, capability or current_feature()))
    if (row is None or not row.is_entitled or row.source_evaluated_at > now + timedelta(seconds=15)
            or (row.effective_from is not None and now < row.effective_from)
            or row.effective_until is None or now >= row.effective_until):
        raise ExecutionError(ErrorCode.ENTITLEMENT_DENIED)
    return row


def require_selected_model(row, selection):
    # Recheck under admission lock: a newer signed snapshot cannot be bypassed.
    if row.ai_models is None or not any(
            m["provider_code"] == selection.provider_code and m["model_code"] == selection.model_code for m in row.ai_models):
        raise ExecutionError(ErrorCode.MODEL_NOT_CONFIGURED)


class EntitlementProjection:
    def __init__(self, database):
        self.database = database

    async def ingest(self, snapshot: EntitlementSnapshot):
        # Validation is shared by HTTP and trusted local use; time is checked on
        # ingestion and execution. An expired late snapshot never authorizes use.
        snapshot = EntitlementSnapshot.model_validate(snapshot.model_dump())
        if snapshot.source_evaluated_at > utc_now() + timedelta(seconds=15):
            raise ExecutionError(ErrorCode.ENTITLEMENT_INVALID_INPUT)
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        values = snapshot.model_dump()
        if snapshot.ai_usage_limits is not None:
            # Unset limits are omitted, not stored as null: a snapshot of an older package stays byte-identical.
            values["ai_usage_limits"] = snapshot.ai_usage_limits.model_dump(exclude_none=True)
        try:
            async with self.database.sessions.begin() as session:
                # Same lock as reservation admission, including first insertion.
                await lock_tenant(session, snapshot.tenant_id)
                row = await session.scalar(select(AiEntitlementProjection).where(
                    AiEntitlementProjection.tenant_id == snapshot.tenant_id,
                    AiEntitlementProjection.capability_code == snapshot.capability_code))
                if row is not None:
                    if snapshot.source_revision < row.source_revision:
                        return {"status": "STALE", "source_revision": row.source_revision}
                    if snapshot.source_revision == row.source_revision:
                        if any(getattr(row, key) != value for key, value in values.items()):
                            raise ExecutionError(ErrorCode.ENTITLEMENT_SOURCE_CONFLICT)
                        return {"status": "REPLAY", "source_revision": row.source_revision}
                    if (row.ai_models is not None and row.source_plan_version_id == snapshot.source_plan_version_id
                            and row.ai_models != values["ai_models"]):
                        # Purchased policy is immutable. A legacy sender must not erase it at a newer revision.
                        raise ExecutionError(ErrorCode.ENTITLEMENT_SOURCE_CONFLICT)
                    if (row.ai_usage_limits is not None and row.source_plan_version_id == snapshot.source_plan_version_id
                            and row.ai_usage_limits != values["ai_usage_limits"]):
                        raise ExecutionError(ErrorCode.ENTITLEMENT_SOURCE_CONFLICT)
                    for key, value in values.items():
                        setattr(row, key, value)
                else:
                    session.add(AiEntitlementProjection(**values))
                await session.flush()
                return {"status": "APPLIED", "source_revision": snapshot.source_revision}
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE) from None
