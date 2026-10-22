"""Alembic environment for one association schema t_<tenant>: association tables only, own version table.

Run by the provisioner with ``config.attributes["connection"]`` and ``["schema"]``; from the command line use
``alembic -c alembic_association.ini -x schema=t_<32 hex> upgrade head``. Platform tables stay in public and are
never created here; the session path is the association schema, then public (pgvector type and operators)."""
import asyncio
import re

from alembic import context
from sqlalchemy import pool, text
from sqlalchemy.ext.asyncio import create_async_engine

from app.core.config import Settings

schema = context.config.attributes.get("schema") or context.get_x_argument(as_dictionary=True).get("schema", "")
if not re.fullmatch(r"t_[0-9a-f]{32}", schema):
    raise RuntimeError("An association schema t_<32 hex> is required")


def run_migrations(connection):
    context.configure(connection=connection, target_metadata=None, version_table_schema=schema, version_table="alembic_version")
    with context.begin_transaction():
        context.execute(text(f'SET LOCAL search_path TO "{schema}", public'))
        context.run_migrations()


async def run_online():
    configured = Settings().connection_string
    if configured is None:
        raise RuntimeError("ConnectionStrings__DefaultConnection is required for migrations")
    engine = create_async_engine(configured.get_secret_value(), poolclass=pool.NullPool, hide_parameters=True)
    try:
        async with engine.connect() as connection:
            await connection.execute(text(f'CREATE SCHEMA IF NOT EXISTS "{schema}"'))
            await connection.run_sync(run_migrations)
            await connection.commit()
    finally:
        await engine.dispose()


if context.is_offline_mode():
    raise RuntimeError("Association schemas are migrated online by the provisioner")
elif (connection := context.config.attributes.get("connection")) is not None:
    run_migrations(connection)
else:
    asyncio.run(run_online())
