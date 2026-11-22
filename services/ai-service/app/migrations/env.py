import asyncio

from alembic import context
from sqlalchemy import pool
from sqlalchemy.ext.asyncio import create_async_engine

from app.core.config import Settings
from app.db.base import Base
from app.db.tenancy import ASSOCIATION_TABLES
from app import models  # noqa: F401 - registers every AI-owned table before comparison.

target_metadata = Base.metadata


def connection_url() -> str:
    configured = Settings().connection_string
    if configured is None:
        raise RuntimeError("ConnectionStrings__DefaultConnection is required for migrations")
    return configured.get_secret_value()


def include_object(item, name, kind, reflected, compare_to):
    # The association-schema registry is written as SQL by its migration, not mapped by the ORM. Association tables
    # belong to the association chain (app/migrations_association), never to public.
    return not (kind == "table" and (name == "ai_tenant_schemas" or name in ASSOCIATION_TABLES))


def run_migrations(connection):
    context.configure(connection=connection, target_metadata=target_metadata, compare_type=True, compare_server_default=True,
                      include_object=include_object)
    with context.begin_transaction():
        context.run_migrations()


async def run_online():
    engine = create_async_engine(connection_url(), poolclass=pool.NullPool, hide_parameters=True)
    try:
        async with engine.connect() as connection:
            await connection.run_sync(run_migrations)
    finally:
        await engine.dispose()


if context.is_offline_mode():
    context.configure(url=connection_url(), target_metadata=target_metadata, literal_binds=True, dialect_opts={"paramstyle": "named"})
    with context.begin_transaction():
        context.run_migrations()
elif (connection := context.config.attributes.get("connection")) is not None:
    run_migrations(connection)
else:
    asyncio.run(run_online())
