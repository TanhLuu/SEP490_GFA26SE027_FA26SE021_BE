"""Association data scope for ai-service.

Every transaction gets the scope in its PostgreSQL session settings (transaction-local): ``app.tenant_id`` and
``app.tenant_scope`` (read by row-level security) and, with per-association schemas (``AI_TENANT_SCHEMAS_MODE=
Isolated``), ``search_path = t_<tenant>, public``. Association tables then resolve to the association's schema;
platform tables are schema-qualified to public; public stays on the path for the pgvector type and operators.

The scope is a context variable: set by the request dependency from the verified call, or explicitly by background
work with :func:`tenant_scope`. Without one the transaction is service-wide (the behaviour before tenancy)."""
import asyncio
import contextvars
import re
import time
from contextlib import contextmanager
from uuid import UUID

from sqlalchemy import event, text
from sqlalchemy.orm import Session

from app.services.errors import ErrorCode, ExecutionError

_scope: contextvars.ContextVar[UUID | None] = contextvars.ContextVar("ai_tenant_scope", default=None)
_SCHEMA = re.compile(r"^t_[0-9a-f]{32}$")
REGISTRY = "public.ai_tenant_schemas"
# Association tables (in each association schema when isolated); every other AI table is platform-wide.
ASSOCIATION_TABLES = (
    "ai_context_sources", "ai_context_documents", "ai_context_chunks", "ai_context_embeddings", "ai_conversations",
    "ai_conversation_messages", "ai_engagement_analyses", "ai_executions", "ai_match_candidates", "ai_match_units",
    "ai_match_unit_embeddings", "ai_recommendation_runs", "ai_recommendation_results", "ai_recommendation_explanations",
    "ai_shared_answers", "ai_token_budget_reservations", "ai_token_usage_periods")


def schema_for(tenant) -> str:
    value = UUID(str(tenant))
    if value.int == 0:
        raise ValueError("A tenant is required")
    return "t_" + value.hex


def quote(schema: str) -> str:
    if not _SCHEMA.fullmatch(schema):
        raise ValueError("Invalid tenant schema")
    return f'"{schema}"'


def current_tenant() -> UUID | None:
    return _scope.get()


def enter(tenant) -> contextvars.Token:
    """Sets the scope for the rest of the current task (request dependency); returns the token to reset it."""
    return _scope.set(UUID(str(tenant)) if tenant is not None else None)


@contextmanager
def tenant_scope(tenant):
    token = _scope.set(UUID(str(tenant)))
    try:
        yield
    finally:
        _scope.reset(token)


@contextmanager
def system_scope():
    token = _scope.set(None)
    try:
        yield
    finally:
        _scope.reset(token)


class TenantSchemas:
    """Storage mode and the READY association schemas (registry read on the transaction's own connection, cached)."""

    def __init__(self, mode: str):
        if mode not in ("Shared", "Isolated"):
            raise ValueError("AI_TENANT_SCHEMAS_MODE must be Shared or Isolated")
        self.isolated = mode == "Isolated"
        self._cache: dict[UUID, tuple[str | None, float]] = {}

    def ready_schema(self, connection, tenant: UUID) -> str | None:
        cached = self._cache.get(tenant)
        if cached is not None and cached[1] > time.monotonic():
            return cached[0]
        schema = connection.execute(text(f"SELECT schema_name FROM {REGISTRY} WHERE tenant_id = :tenant AND status = 'READY'"),
                                    {"tenant": tenant}).scalar()
        self._cache[tenant] = (schema, time.monotonic() + (30 if schema else 2))
        return schema

    def invalidate(self, tenant) -> None:
        self._cache.pop(UUID(str(tenant)), None)

    async def ready_tenants(self, database) -> list[UUID]:
        if not self.isolated:
            return []
        with system_scope():
            async with database.sessions() as session:
                return list((await session.execute(text(f"SELECT tenant_id FROM {REGISTRY} WHERE status = 'READY' ORDER BY tenant_id"))).scalars())

    async def scopes(self, database) -> list[UUID | None]:
        """Background work: one service-wide pass when shared, one pass per READY association when isolated."""
        return await self.ready_tenants(database) if self.isolated else [None]


class TenantSession(Session):
    """Sync session class behind the async sessions; ``info["tenant_schemas"]`` is the database's TenantSchemas."""


@event.listens_for(TenantSession, "after_begin")
def _scope_transaction(session, transaction, connection):
    schemas = (getattr(session, "info", None) or {}).get("tenant_schemas")
    tenant = _scope.get()
    path = None
    if schemas is not None and schemas.isolated:
        if tenant is None:
            path = "public"
        else:
            schema = schemas.ready_schema(connection, tenant)
            if schema is None:
                raise ExecutionError(ErrorCode.TENANT_STORAGE_UNAVAILABLE)
            path = f"{quote(schema)}, public"
    connection.execute(text("SELECT set_config('app.tenant_id', :tenant, true), set_config('app.tenant_scope', :scope, true)"
                            + (", set_config('search_path', :path, true)" if path else "")),
                       {"tenant": str(tenant) if tenant else "", "scope": "tenant" if tenant else "system", **({"path": path} if path else {})})


async def each_scope(database, work, on_failure=None) -> list:
    """Background work: ``await work()`` once service-wide when shared, once per READY association (in its scope) when
    isolated. With ``on_failure(tenant)`` a failing association is reported and the others still run."""
    results = []
    for tenant in await database.schemas.scopes(database):
        with tenant_scope(tenant) if tenant is not None else system_scope():
            try:
                results.append(await work())
            except asyncio.CancelledError:
                raise
            except Exception:
                if on_failure is None:
                    raise
                on_failure(tenant)
    return results


async def across_associations(session, work, *, include_public: bool) -> list:
    """Platform administration inside one service-wide transaction: ``await work()`` against every association's tables.

    Shared storage (or an association-scoped session) is a single pass. Isolated storage runs it with the path of each
    READY association schema in turn, and first against public when ``include_public`` (rows kept in public from
    before the cutover: right for "is it used anywhere", wrong for totals). Pending ORM changes are flushed before each
    switch so they are written to the schema they were loaded from."""
    schemas = (getattr(session, "info", None) or {}).get("tenant_schemas")
    if schemas is None or not schemas.isolated or _scope.get() is not None:
        return [await work()]
    results = [await work()] if include_public else []
    ready = (await session.execute(text(f"SELECT schema_name FROM {REGISTRY} WHERE status = 'READY' ORDER BY tenant_id"))).scalars().all()
    for schema in ready:
        await session.flush()
        await session.execute(text("SELECT set_config('search_path', :path, true)"), {"path": f"{quote(schema)}, public"})
        try:
            results.append(await work())
            await session.flush()
        finally:
            await session.execute(text("SELECT set_config('search_path', 'public', true)"))
    return results


def leave(token: contextvars.Token) -> None:
    _scope.reset(token)
