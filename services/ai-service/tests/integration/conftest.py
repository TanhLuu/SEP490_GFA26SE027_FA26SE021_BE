"""Real Alembic migrations in a generated database; application databases are never accepted."""
import asyncio
import os
from pathlib import Path
from uuid import uuid4

import asyncpg
import pytest
from alembic import command
from alembic.config import Config
from sqlalchemy.engine import URL
import app

# A reused venv may have an editable install of another checkout. Test this checkout only.
assert Path(app.__file__).resolve().is_relative_to(Path(__file__).resolve().parents[2])


@pytest.fixture(scope="module")
def database_url():
    raw = os.environ.get("BIZCONNECT_IT_ADMIN", "")
    parts = dict(item.split("=", 1) for item in raw.split(";") if "=" in item)
    if (parts.get("Host") != "127.0.0.1" or parts.get("Database") != "postgres"
            or parts.get("Application Name") != "report5-isolated"):
        raise RuntimeError("Use tests/report5-integration/run.ps1: an isolated test cluster is required")
    name = "report5_it_" + uuid4().hex
    admin = dict(host=parts["Host"], port=int(parts["Port"]), database="postgres",
                 user=parts["Username"], password=parts["Password"])

    async def sql(statement):
        connection = await asyncpg.connect(**admin)
        try:
            await connection.execute(statement)
        finally:
            await connection.close()

    asyncio.run(sql(f'CREATE DATABASE "{name}"'))
    url = URL.create("postgresql+asyncpg", username=admin["user"], password=admin["password"],
                     host=admin["host"], port=admin["port"], database=name).render_as_string(hide_password=False)
    previous = os.environ.get("ConnectionStrings__DefaultConnection")
    previous_environment = os.environ.get("AI_ENVIRONMENT")
    try:
        os.environ["ConnectionStrings__DefaultConnection"] = url
        os.environ["AI_ENVIRONMENT"] = "Test"
        command.upgrade(Config(str(Path(__file__).resolve().parents[2] / "alembic.ini")), "head")
        yield url
    finally:
        if previous is None:
            os.environ.pop("ConnectionStrings__DefaultConnection", None)
        else:
            os.environ["ConnectionStrings__DefaultConnection"] = previous
        if previous_environment is None:
            os.environ.pop("AI_ENVIRONMENT", None)
        else:
            os.environ["AI_ENVIRONMENT"] = previous_environment
        # name is generated locally, never derived from a caller-supplied database name.
        assert name.startswith("report5_it_") and len(name) == 43
        asyncio.run(sql(f'DROP DATABASE IF EXISTS "{name}" WITH (FORCE)'))
