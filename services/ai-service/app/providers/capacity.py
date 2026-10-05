"""One gate per application process; no distributed/tenant quota claim."""
import asyncio
from contextlib import asynccontextmanager

from app.core.config import Settings
from app.services.errors import ErrorCode, ExecutionError


class ProviderCapacity:
    def __init__(self, settings: Settings):
        self._slots = asyncio.BoundedSemaphore(settings.provider_max_concurrency)
        self._queue_timeout = settings.provider_queue_timeout_seconds

    @asynccontextmanager
    async def hold(self):
        try:
            async with asyncio.timeout(self._queue_timeout):
                await self._slots.acquire()
        except TimeoutError:
            raise ExecutionError(ErrorCode.CAPACITY_EXCEEDED) from None
        try:
            yield
        finally:
            self._slots.release()
