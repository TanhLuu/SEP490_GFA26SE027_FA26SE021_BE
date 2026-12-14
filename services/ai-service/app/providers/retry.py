"""One bounded retry on the same model, only before any response text was delivered."""
import asyncio

from app.core.errors import ErrorCode, ExecutionError


class RetryingTransport:
    def __init__(self, transport):
        self.transport = transport

    async def complete(self, selection, messages, *, response_schema=None, on_delta=None):
        delivered = False

        async def forward(value):
            nonlocal delivered
            delivered = True
            await on_delta(value)

        streaming = {'on_delta': forward} if on_delta is not None else {}
        for attempt in range(2):
            try:
                return await self.transport.complete(selection, messages, response_schema=response_schema, **streaming)
            except ExecutionError as error:
                if (attempt or delivered or error.completion is not None or not error.provider_retryable
                        or error.code not in {ErrorCode.UNAVAILABLE, ErrorCode.TIMEOUT, ErrorCode.REJECTED}):
                    raise
                await asyncio.sleep(0.15)
