"""Association schemas of ai-service: provisioning, cutover and the operator command.

``ensure(tenant)`` makes the association's schema ``t_<id>`` READY: under one advisory lock it records PROVISIONING,
then in a single transaction creates the schema, applies the association chain (app/migrations_association) and,
for a new schema, copies the association's rows kept in the public tables. Only then is it READY (in the same
transaction). A failure rolls all of that back and records FAILED; retrying is safe. A READY schema behind the chain
head is upgraded in place.

Operator command (service stopped for ``cutover``)::

    uv run python -m app.db.tenant_storage status | cutover [--dry-run] | upgrade

It prints association ids, states and row counts only; never connection strings or credentials."""
import asyncio
import hashlib
import sys
from dataclasses import dataclass, field
from functools import lru_cache
from pathlib import Path
from uuid import UUID

from alembic import command
from alembic.config import Config
from alembic.script import ScriptDirectory
from sqlalchemy import text
from sqlalchemy.ext.asyncio import create_async_engine
from sqlalchemy.pool import NullPool

from app.db.tenancy import ASSOCIATION_TABLES, REGISTRY, TenantSchemas, quote, schema_for, system_scope

CHAIN = Path(__file__).resolve().parents[1] / "migrations_association"
_LOCK = int.from_bytes(hashlib.sha256(b"ai-tenant-schema").digest()[:8], "big", signed=True)

# Rows of an association, by table, in foreign-key order. Child tables without a tenant column follow their parent.
_OWN = "tenant_id = :tenant"
COPY_PLAN = (
    ("ai_context_sources", _OWN),
    ("ai_context_documents", "source_id IN (SELECT id FROM public.ai_context_sources WHERE tenant_id = :tenant)"),
    ("ai_context_chunks", "document_id IN (SELECT d.id FROM public.ai_context_documents d JOIN public.ai_context_sources s"
                          " ON s.id = d.source_id WHERE s.tenant_id = :tenant)"),
    ("ai_context_embeddings", "chunk_id IN (SELECT c.id FROM public.ai_context_chunks c JOIN public.ai_context_documents d"
                              " ON d.id = c.document_id JOIN public.ai_context_sources s ON s.id = d.source_id WHERE s.tenant_id = :tenant)"),
    ("ai_executions", _OWN),
    ("ai_conversations", _OWN),
    ("ai_conversation_messages", "conversation_id IN (SELECT id FROM public.ai_conversations WHERE tenant_id = :tenant)"),
    ("ai_engagement_analyses", _OWN),
    ("ai_match_candidates", _OWN),
    ("ai_match_units", "candidate_id IN (SELECT id FROM public.ai_match_candidates WHERE tenant_id = :tenant)"),
    ("ai_match_unit_embeddings", "unit_id IN (SELECT u.id FROM public.ai_match_units u JOIN public.ai_match_candidates c"
                                 " ON c.id = u.candidate_id WHERE c.tenant_id = :tenant)"),
    ("ai_recommendation_runs", _OWN),
    ("ai_recommendation_results", "recommendation_run_id IN (SELECT id FROM public.ai_recommendation_runs WHERE tenant_id = :tenant)"),
    ("ai_recommendation_explanations", _OWN),
    ("ai_shared_answers", _OWN),
    ("ai_token_usage_periods", _OWN),
    ("ai_token_budget_reservations", _OWN),
)
assert sorted(table for table, _ in COPY_PLAN) == sorted(ASSOCIATION_TABLES)


class TenantStorageError(Exception):
    def __init__(self, code: str):
        self.code = code
        super().__init__(code)


@dataclass
class StorageState:
    tenant_id: UUID
    status: str
    revision: str | None = None
    copied: dict[str, int] = field(default_factory=dict)


@lru_cache(maxsize=1)
def head_revision() -> str:
    return ScriptDirectory.from_config(_config()).get_current_head()


async def storage_status(database) -> str:
    try:
        with system_scope():
            async with database.sessions() as session:
                behind = await session.scalar(text(f"SELECT count(*) FROM {REGISTRY} WHERE status = 'FAILED'"
                                                   " OR (status = 'READY' AND applied_revision IS DISTINCT FROM :head)"), {"head": head_revision()})
        return "current" if behind == 0 else "degraded"
    except Exception:
        return "degraded"


def _config(connection=None, schema=None) -> Config:
    config = Config()
    config.set_main_option("script_location", str(CHAIN))
    config.attributes.update(connection=connection, schema=schema)
    return config


def _upgrade(connection, schema):
    # The connection is already in this provisioning transaction; the chain runs inside it (env.py).
    command.upgrade(_config(connection, schema), "head")


class TenantSchemaProvisioner:
    def __init__(self, connection_string: str, schemas: TenantSchemas):
        self.connection_string, self.schemas = connection_string, schemas

    async def ensure(self, tenant, *, dry_run=False) -> StorageState:
        tenant = UUID(str(tenant))
        schema = schema_for(tenant)
        head = head_revision()
        engine = create_async_engine(self.connection_string, poolclass=NullPool, hide_parameters=True)
        try:
            async with engine.connect() as connection:
                # Session lock on this dedicated connection; closing the connection releases it in every case.
                await connection.execute(text("SELECT pg_advisory_lock(:key)"), {"key": _LOCK})
                current = (await connection.execute(text(f"SELECT status, applied_revision FROM {REGISTRY} WHERE tenant_id = :tenant"),
                                                    {"tenant": tenant})).first()
                await connection.commit()
                if current is not None and current.status == "READY" and current.applied_revision == head:
                    return StorageState(tenant, "READY", head)
                if not dry_run:
                    await self._record(connection, tenant, schema, "PROVISIONING", current.applied_revision if current else None)
                    await connection.commit()
                try:
                    fresh = not await connection.scalar(text("SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = :schema)"),
                                                        {"schema": schema})
                    await connection.execute(text(f"CREATE SCHEMA IF NOT EXISTS {quote(schema)}"))
                    await connection.run_sync(_upgrade, schema)
                    copied = await self._copy(connection, tenant, schema) if fresh else {}
                    if dry_run:
                        await connection.rollback()
                        return StorageState(tenant, "DRY_RUN", head, copied)
                    await self._record(connection, tenant, schema, "READY", head)
                    await connection.commit()
                    return StorageState(tenant, "READY", head, copied)
                except Exception as error:
                    await connection.rollback()
                    if not dry_run:
                        code = error.code if isinstance(error, TenantStorageError) else "AI_TENANT_SCHEMA_MIGRATION_FAILED"
                        await self._record(connection, tenant, schema, "FAILED", current.applied_revision if current else None, code)
                        await connection.commit()
                    raise
        finally:
            self.schemas.invalidate(tenant)
            await engine.dispose()

    @staticmethod
    async def _record(connection, tenant, schema, status, revision, failure=None):
        await connection.execute(text(
            f"INSERT INTO {REGISTRY} (tenant_id, schema_name, status, applied_revision, failure_code, created_at, updated_at)"
            " VALUES (:tenant, :schema, :status, :revision, :failure, now(), now())"
            " ON CONFLICT (tenant_id) DO UPDATE SET status = excluded.status, applied_revision = excluded.applied_revision,"
            " failure_code = excluded.failure_code, updated_at = now()"),
            {"tenant": tenant, "schema": schema, "status": status, "revision": revision, "failure": failure})

    @staticmethod
    async def _copy(connection, tenant, schema) -> dict[str, int]:
        """The association's rows of the public tables into its new schema, column sets compared, counts verified."""
        target = quote(schema)
        await connection.execute(text("LOCK TABLE " + ", ".join(f"public.{table}" for table, _ in COPY_PLAN) + " IN SHARE MODE"))
        copied = {}
        for table, predicate in COPY_PLAN:
            source = await _columns(connection, "public", table)
            columns = await _columns(connection, schema, table)
            if set(source) != set(columns):
                raise TenantStorageError("AI_TENANT_SCHEMA_COLUMNS_DIFFER")
            names = ", ".join(f'"{column}"' for column in columns)
            expected = await connection.scalar(text(f"SELECT count(*) FROM public.{table} WHERE {predicate}"), {"tenant": tenant})
            inserted = (await connection.execute(text(f"INSERT INTO {target}.{table} ({names}) SELECT {names} FROM public.{table} WHERE {predicate}"),
                                                 {"tenant": tenant})).rowcount
            if inserted != expected or await connection.scalar(text(f"SELECT count(*) FROM {target}.{table}")) != expected:
                raise TenantStorageError("AI_TENANT_SCHEMA_COPY_MISMATCH")
            copied[table] = expected
        return copied


async def _columns(connection, schema, table) -> list[str]:
    # Generated columns (search vectors) are computed again by the target table, never copied.
    return list((await connection.execute(text(
        "SELECT column_name FROM information_schema.columns WHERE table_schema = :schema AND table_name = :table"
        " AND is_generated = 'NEVER' ORDER BY ordinal_position"),
        {"schema": schema, "table": table})).scalars())


async def known_tenants(connection) -> list[UUID]:
    """Associations with any AI data or registry entry: every public table with a tenant column, plus the registry."""
    tables = (await connection.execute(text(
        "SELECT c.table_name FROM information_schema.columns c JOIN information_schema.tables t ON t.table_schema = c.table_schema"
        " AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE' WHERE c.table_schema = 'public' AND c.column_name = 'tenant_id'"
        " AND c.data_type = 'uuid' ORDER BY 1"))).scalars().all()
    union = " UNION ".join(f"SELECT tenant_id FROM public.{table}" for table in tables)
    return sorted(UUID(str(row)) for row in (await connection.execute(text(
        f"SELECT tenant_id FROM ({union}) found WHERE tenant_id IS NOT NULL AND tenant_id <> '00000000-0000-0000-0000-000000000000'"))).scalars())


async def run_command(args, settings, output=print) -> int:
    if settings.connection_string is None:
        output("Thiếu ConnectionStrings__DefaultConnection.")
        return 2
    url = settings.connection_string.get_secret_value()
    schemas = TenantSchemas(settings.tenant_schemas_mode)
    provisioner = TenantSchemaProvisioner(url, schemas)
    engine = create_async_engine(url, poolclass=NullPool, hide_parameters=True)
    try:
        if args == ["status"]:
            head = head_revision()
            output(f"Chế độ lưu trữ: {settings.tenant_schemas_mode}. Revision của schema hiệp hội: {head}.")
            async with engine.connect() as connection:
                for row in await connection.execute(text(f"SELECT tenant_id, status, applied_revision, failure_code FROM {REGISTRY} ORDER BY tenant_id")):
                    output(f"{row.tenant_id} {row.status} {row.applied_revision or '-'}{'' if row.applied_revision == head else ' (cần upgrade)'} {row.failure_code or ''}".rstrip())
            return 0
        if args and args[0] == "cutover" and all(option == "--dry-run" for option in args[1:]):
            if settings.tenant_schemas_mode != "Shared":
                output("Chỉ chạy cutover khi AI_TENANT_SCHEMAS_MODE = Shared và service đã dừng.")
                return 2
            dry_run = len(args) > 1
            async with engine.connect() as connection:
                tenants = await known_tenants(connection)
            output("Chạy thử: không ghi dữ liệu." if dry_run else "Chép dữ liệu sang schema của từng hiệp hội.")
            for tenant in tenants:
                try:
                    state = await provisioner.ensure(tenant, dry_run=dry_run)
                except Exception as error:
                    output(f"{tenant} FAILED {getattr(error, 'code', 'AI_TENANT_SCHEMA_MIGRATION_FAILED')}")
                    return 1
                output(f"{tenant} {state.status}" + ("" if state.copied else " (đã có schema, không chép lại)"))
                for table, rows in state.copied.items():
                    if rows:
                        output(f"    {table}: {rows}")
            return 0
        if args == ["upgrade"]:
            async with engine.connect() as connection:
                ready = (await connection.execute(text(f"SELECT tenant_id FROM {REGISTRY} WHERE status = 'READY' ORDER BY tenant_id"))).scalars().all()
            for tenant in ready:
                state = await provisioner.ensure(tenant)
                output(f"{tenant} {state.status} {state.revision}")
            return 0
        output("Cách dùng: python -m app.db.tenant_storage status | cutover [--dry-run] | upgrade")
        return 2
    finally:
        await engine.dispose()


if __name__ == "__main__":
    from app.core.config import Settings
    sys.stdout.reconfigure(encoding="utf-8")  # Vietnamese operator messages on any console code page.
    sys.exit(asyncio.run(run_command(sys.argv[1:], Settings())))
