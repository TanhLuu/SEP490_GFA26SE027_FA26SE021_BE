"""Request-local progress contains counts only; never model output or document text."""
from contextlib import contextmanager
from contextvars import ContextVar

_sink = ContextVar('assistant_progress', default=None)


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
