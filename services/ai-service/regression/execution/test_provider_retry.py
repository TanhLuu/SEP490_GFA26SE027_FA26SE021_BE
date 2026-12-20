from types import SimpleNamespace
from unittest.mock import AsyncMock

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.providers.retry import RetryingTransport


async def test_transient_connection_failure_retries_once_on_the_same_model():
    selection, answer = object(), object()
    transport = SimpleNamespace(complete=AsyncMock(side_effect=[ExecutionError(ErrorCode.UNAVAILABLE), answer]))
    assert await RetryingTransport(transport).complete(selection, ()) is answer
    assert transport.complete.await_count == 2
    assert all(call.args[0] is selection for call in transport.complete.await_args_list)


@pytest.mark.parametrize('code', [ErrorCode.INVALID_RESPONSE, ErrorCode.ENTITLEMENT_DENIED,
    ErrorCode.BUSY, ErrorCode.CONFIGURATION_INVALID, ErrorCode.REJECTED])
async def test_validation_permission_capacity_and_non_retryable_errors_are_not_retried(code):
    failure = ExecutionError(code)
    transport = SimpleNamespace(complete=AsyncMock(side_effect=failure))
    with pytest.raises(ExecutionError) as error:
        await RetryingTransport(transport).complete(object(), ())
    assert error.value is failure
    transport.complete.assert_awaited_once()


async def test_retry_is_bounded_and_keeps_the_last_error():
    failure = ExecutionError(ErrorCode.UNAVAILABLE)
    transport = SimpleNamespace(complete=AsyncMock(side_effect=failure))
    with pytest.raises(ExecutionError) as error:
        await RetryingTransport(transport).complete(object(), ())
    assert error.value is failure and transport.complete.await_count == 2


async def test_partial_stream_is_not_replayed():
    async def complete(_selection, _messages, *, response_schema, on_delta):
        await on_delta('Đã gửi một phần')
        raise ExecutionError(ErrorCode.UNAVAILABLE)
    transport = SimpleNamespace(complete=AsyncMock(side_effect=complete))
    sink = AsyncMock()
    with pytest.raises(ExecutionError):
        await RetryingTransport(transport).complete(object(), (), on_delta=sink)
    transport.complete.assert_awaited_once()
    sink.assert_awaited_once_with('Đã gửi một phần')


async def test_ambiguous_read_timeout_is_not_retried():
    transport = SimpleNamespace(complete=AsyncMock(side_effect=ExecutionError(ErrorCode.TIMEOUT, provider_retryable=False)))
    with pytest.raises(ExecutionError):
        await RetryingTransport(transport).complete(object(), ())
    transport.complete.assert_awaited_once()
