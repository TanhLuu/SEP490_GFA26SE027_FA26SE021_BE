"""Request-local progress contains counts only; never model output or document text."""
from contextlib import contextmanager
from contextvars import ContextVar
import asyncio

_sink = ContextVar('assistant_progress', default=None)
_deadline = ContextVar('assistant_deadline', default=None)  # Loop time at which the turn is cancelled.


def turn_ends(when):
    _deadline.set(when)


def seconds_left(default):
    """What is left of the turn. Waiting for its place in the queue has already used some of it."""
    when = _deadline.get()
    return default if when is None else max(0, when - asyncio.get_running_loop().time())


@contextmanager
def progress_sink(sink):
    token = _sink.set(sink)
    try:
        yield
    finally:
        _sink.reset(token)


async def report_progress(stage, completed=0, total=0):
    sink = _sink.get()
    if sink is not None:
        await sink({'stage': stage, 'completed': completed, 'total': total})
