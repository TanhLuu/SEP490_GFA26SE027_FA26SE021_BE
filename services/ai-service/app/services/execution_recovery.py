"""Repair metadata only: never reissue an uncertain provider operation."""
from datetime import timedelta

from sqlalchemy import select, update

from app.db.base import utc_now
from app.models import AiExecution
from app.services.errors import ErrorCode, ExecutionError


class ExecutionRecovery:
    BATCH_SIZE = 1000

    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def recover_stale(self) -> int:
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        now = utc_now()
        cutoff = now - timedelta(seconds=self.settings.execution_stale_after_seconds)
        async with self.database.sessions.begin() as session:
            eligible = (AiExecution.status == "RUNNING", AiExecution.started_at.is_not(None), AiExecution.started_at < cutoff)
            ids = (await session.scalars(select(AiExecution.id).where(*eligible)
                .order_by(AiExecution.started_at, AiExecution.id).limit(self.BATCH_SIZE)
                .with_for_update(skip_locked=True))).all()
            if not ids:
                return 0
            result = await session.execute(update(AiExecution).where(AiExecution.id.in_(ids), *eligible)
                .values(status="FAILED", completed_at=now, updated_at=now, error_code=ErrorCode.STALE_RECOVERED.value))
            return result.rowcount
