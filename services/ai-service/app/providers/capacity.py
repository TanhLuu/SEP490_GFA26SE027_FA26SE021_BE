"""Shared model admission, using PostgreSQL advisory slots across AI workers."""
import asyncio
from contextlib import asynccontextmanager
from sqlalchemy import text
from app.services.errors import ErrorCode, ExecutionError


class ProviderCapacity:
    def __init__(self, settings=None, database=None):
        self.database = database
        self._maximum = None
        self._active = 0

    def configure(self, maximum):
        if type(maximum) is not int or maximum <= 0:
            raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED)
        self._maximum = maximum

    @asynccontextmanager
    async def hold(self):
        if self._maximum is None:
            raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED)
        if self._active >= self._maximum:
            raise ExecutionError(ErrorCode.BUSY)
        self._active += 1
        connection = None
        try:
            if self.database is not None:
                connection = await self.database.conversation_locks.connect()
                acquired = False
                for slot in range(self._maximum):
                    acquired = await connection.scalar(text('SELECT pg_try_advisory_lock(10232601, :slot)'), {'slot': slot})
                    await connection.commit()
                    if acquired:
                        break
                if not acquired:
                    raise ExecutionError(ErrorCode.BUSY)
            yield
        finally:
            self._active -= 1
            if connection is not None:
                await asyncio.shield(connection.close()) # NullPool releases every session lock.
