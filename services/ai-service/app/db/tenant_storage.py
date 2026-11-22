"""Association schemas of ai-service: provisioning and the operator command.

``ensure(tenant)`` makes the association's schema ``t_<id>`` READY: under one advisory lock it records PROVISIONING,
then in a single transaction creates the schema and applies the association chain (app/migrations_association). Only
then is it READY (in the same transaction). A failure rolls all of that back and records FAILED; retrying is safe. A
READY schema behind the chain head is upgraded in place.

Operator command::

    uv run python -m app.db.tenant_storage status | upgrade

It prints association ids, states and row counts only; never connection strings or credentials."""
import asyncio
import hashlib
import sys
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path
from uuid import UUID

from alembic import command
from alembic.config import Config
from alembic.script import ScriptDirectory
from sqlalchemy import text
from sqlalchemy.ext.asyncio import create_async_engine
from sqlalchemy.pool import NullPool

from app.db.tenancy import REGISTRY, TenantSchemas, quote, schema_for, system_scope

CHAIN = Path(__file__).resolve().parents[1] / "migrations_association"
_LOCK = int.from_bytes(hashlib.sha256(b"ai-tenant-schema").digest()[:8], "big", signed=True)


@dataclass
class StorageState:
    tenant_id: UUID
    status: str
    revision: str | None = None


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

    async def ensure(self, tenant) -> StorageState:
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
                await self._record(connection, tenant, schema, "PROVISIONING", current.applied_revision if current else None)
                await connection.commit()
                try:
                    await connection.execute(text(f"CREATE SCHEMA IF NOT EXISTS {quote(schema)}"))
                    await connection.run_sync(_upgrade, schema)
                    await self._record(connection, tenant, schema, "READY", head)
                    await connection.commit()
                    return StorageState(tenant, "READY", head)
                except Exception:
                    await connection.rollback()
                    await self._record(connection, tenant, schema, "FAILED", current.applied_revision if current else None,
                                       "AI_TENANT_SCHEMA_MIGRATION_FAILED")
                    await connection.commit()
                    raise
        finally:
            self.schemas.invalidate(tenant)
            await engine.dispose()

    @staticmethod
    async def _record(connection, tenant, schema, status, revision, failure=None):
        await connection.execute(text(
            f"INSERT INTO {REGISTRY} (tenant_id, schema_name, status, applied_revision, failure_code)"
            " VALUES (:tenant, :schema, :status, :revision, :failure)"
            " ON CONFLICT (tenant_id) DO UPDATE SET status = excluded.status, applied_revision = excluded.applied_revision,"
            " failure_code = excluded.failure_code"),
            {"tenant": tenant, "schema": schema, "status": status, "revision": revision, "failure": failure})


async def run_command(args, settings, output=print) -> int:
    if settings.connection_string is None:
        output("Thiếu ConnectionStrings__DefaultConnection.")
        return 2
    url = settings.connection_string.get_secret_value()
    provisioner = TenantSchemaProvisioner(url, TenantSchemas())
    engine = create_async_engine(url, poolclass=NullPool, hide_parameters=True)
    try:
        if args == ["status"]:
            head = head_revision()
            output(f"Revision của schema hiệp hội: {head}.")
            async with engine.connect() as connection:
                for row in await connection.execute(text(f"SELECT tenant_id, status, applied_revision, failure_code FROM {REGISTRY} ORDER BY tenant_id")):
                    output(f"{row.tenant_id} {row.status} {row.applied_revision or '-'}{'' if row.applied_revision == head else ' (cần upgrade)'} {row.failure_code or ''}".rstrip())
            return 0
        if args == ["upgrade"]:
            async with engine.connect() as connection:
                ready = (await connection.execute(text(f"SELECT tenant_id FROM {REGISTRY} WHERE status = 'READY' ORDER BY tenant_id"))).scalars().all()
            for tenant in ready:
                state = await provisioner.ensure(tenant)
                output(f"{tenant} {state.status} {state.revision}")
            return 0
        output("Cách dùng: python -m app.db.tenant_storage status | upgrade")
        return 2
    finally:
        await engine.dispose()


if __name__ == "__main__":
    from app.core.config import Settings
    sys.stdout.reconfigure(encoding="utf-8")  # Vietnamese operator messages on any console code page.
    sys.exit(asyncio.run(run_command(sys.argv[1:], Settings())))
