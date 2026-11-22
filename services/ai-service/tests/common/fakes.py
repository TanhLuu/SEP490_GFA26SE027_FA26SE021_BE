"""In-memory stand-ins for the database; no PostgreSQL, network or model server is used."""
from contextlib import asynccontextmanager
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

from app.features.admin_configuration.schemas import ModelBody
from app.models import AiProvider
from tests.common.data import NOW


class FakeSession:
    """Answers scalar() calls in order; records added/deleted rows."""
    def __init__(self, *scalars, get=None, execute=None, models=()):
        self.answers, self.get_value, self.execute_value = list(scalars), get, execute
        self.added, self.deleted, self.models = [], [], list(models)

    async def scalar(self, *_):
        return self.answers.pop(0) if self.answers else None

    async def scalars(self, *_):
        return SimpleNamespace(all=lambda: self.models)

    async def get(self, *_):
        return self.get_value

    async def execute(self, *_args, **_kwargs):
        return self.execute_value

    def add(self, row):
        self.added.append(row)

    async def delete(self, row):
        self.deleted.append(row)

    async def flush(self):
        for row in self.added:
            if getattr(row, "id", None) is None:
                row.id = uuid4()


class FakeSessions:
    def __init__(self, session):
        self.session = session

    @asynccontextmanager
    async def _open(self):
        yield self.session

    def __call__(self):
        return self._open()

    def begin(self):
        return self._open()


class FakeLockConnection:
    async def scalar(self, *_args, **_kwargs):
        return True

    async def commit(self):
        pass

    async def close(self):
        pass


def database(session=None):
    return SimpleNamespace(sessions=FakeSessions(session or FakeSession()),
                           conversation_locks=SimpleNamespace(connect=AsyncMock(return_value=FakeLockConnection())))


def no_database():
    """Database whose persistence is not configured."""
    return SimpleNamespace(sessions=None)


def provider_row(**overrides):
    values = dict(id=uuid4(), code="ollama", display_name="Ollama", base_url="http://ollama:11434/v1", is_enabled=True,
                  created_at=NOW, updated_at=NOW)
    values.update(overrides)
    return AiProvider(**values)


def model_body(**overrides):
    values = dict(provider_code="ollama", display_name="Qwen 2.5 3B", provider_model_name="qwen2.5:3b", model_kind="CHAT",
                  context_window=8192, max_output_tokens=1024, is_enabled=True)
    values.update(overrides)
    return ModelBody(**values)


def usage(**overrides):
    values = dict(answer_style="STANDARD", question_max_chars=1000, cache_enabled=True, cache_seconds=300, max_failovers=2,
                  matching_requests_per_company_minute=30, model_max_concurrency=1)
    values.update(overrides)
    return values


def service_returning(module, name, method, result=None, error=None):
    """Replaces the service class or factory `name` imported by a handler module; returns the stub to inspect calls."""
    stub = SimpleNamespace(**{method: AsyncMock(return_value=result, side_effect=error)})
    return stub, (module, name, lambda *_args, **_kwargs: stub)
