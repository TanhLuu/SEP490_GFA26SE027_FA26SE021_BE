"""Initialize the owned database before serving requests or starting background work."""
from pathlib import Path

from alembic import command
from alembic.config import Config
from asyncpg import InvalidCatalogNameError
from sqlalchemy import text
from sqlalchemy.engine import make_url
from sqlalchemy.exc import DBAPIError
from sqlalchemy.ext.asyncio import create_async_engine
from sqlalchemy.pool import NullPool

from app.db.tenancy import REGISTRY, TenantSchemas
from app.db.tenant_storage import TenantSchemaProvisioner


def _engine(url):
    return create_async_engine(url, poolclass=NullPool, hide_parameters=True,
                               connect_args={"timeout": 10, "command_timeout": 300})


def _quote(value):
    return '"' + value.replace('"', '""') + '"'


def _upgrade(connection):
    config = Config()
    config.set_main_option("script_location", str(Path(__file__).resolve().parents[1] / "migrations"))
    config.attributes["connection"] = connection
    command.upgrade(config, "head")


async def initialize_database(settings):
    if not settings.database_auto_migrate or settings.connection_string is None:
        return
    target = make_url(settings.connection_string.get_secret_value())
    admin = make_url(settings.database_admin_connection.get_secret_value()) if settings.database_admin_connection else None
    if admin and (admin.host, admin.port or 5432) != (target.host, target.port or 5432):
        raise RuntimeError("DatabaseAdmin must use the owned database's PostgreSQL server")
    engine = _engine(target)
    try:
        try:
            connection = await engine.connect()
        except (DBAPIError, InvalidCatalogNameError) as error:
            if not isinstance(error, InvalidCatalogNameError) and getattr(error.orig, "sqlstate", None) != "3D000":
                raise
            maintenance = _engine((admin or target).set(database="postgres"))
            try:
                async with maintenance.connect() as server:
                    server = await server.execution_options(isolation_level="AUTOCOMMIT")
                    await server.execute(text("SELECT pg_advisory_lock(hashtextextended(:key,0))"),
                                         {"key": "bizconnect:create:" + target.database})
                    if not await server.scalar(text("SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname=:name)"),
                                               {"name": target.database}):
                        if not target.username:
                            raise RuntimeError("A database owner must be configured")
                        await server.execute(text(f"CREATE DATABASE {_quote(target.database)} OWNER {_quote(target.username)}"))
            finally:
                await maintenance.dispose()
            connection = await engine.connect()
        try:
            await connection.execute(text("SELECT pg_advisory_lock(hashtextextended('bizconnect:migrate',0))"))
            vector = await connection.scalar(text("SELECT EXISTS(SELECT 1 FROM pg_extension WHERE extname='vector')"))
            await connection.commit()
            if not vector and admin:
                extension_engine = _engine(admin.set(database=target.database))
                try:
                    async with extension_engine.begin() as extension:
                        await extension.execute(text("CREATE EXTENSION IF NOT EXISTS vector"))
                finally:
                    await extension_engine.dispose()
            async with connection.begin():
                await connection.execute(text("SET LOCAL search_path TO public"))
                await connection.execute(text("SELECT set_config('app.tenant_scope','system',true), set_config('app.tenant_id','',true)"))
                await connection.run_sync(_upgrade)
            # Association schemas are brought to this build's association chain as well.
            tenants = (await connection.execute(text(f"SELECT tenant_id FROM {REGISTRY} WHERE status IN ('READY','FAILED','PROVISIONING') ORDER BY tenant_id"))).scalars().all()
            await connection.commit()
            provisioner = TenantSchemaProvisioner(settings.connection_string.get_secret_value(), TenantSchemas())
            for tenant in tenants:
                await provisioner.ensure(tenant)
        finally:
            await connection.close()
    finally:
        await engine.dispose()
