"""Integration workflows require explicitly disposable AI test databases."""
import base64
import json
import os
import subprocess
import sys
from pathlib import Path

import pytest
from sqlalchemy.engine import make_url

from app.core.config import Settings

SERVICE_ROOT = Path(__file__).resolve().parents[1]
# Tests describe their configuration explicitly; a developer's local .env must not
# leak into Settings(...) (e.g. turn an intentionally unconfigured Production into a valid one).
Settings.model_config["env_file"] = None
# Synthetic envelope key for test processes only; never a deployment value.
TEST_CREDENTIAL_KEYS = json.dumps({"test-v1": base64.b64encode(bytes(range(32))).decode()})


@pytest.fixture(autouse=True)
def provider_credential_keys(monkeypatch):
    monkeypatch.setenv("AI_CREDENTIAL_CURRENT_KEY_VERSION", "test-v1")
    monkeypatch.setenv("AI_CREDENTIAL_KEYS_JSON", TEST_CREDENTIAL_KEYS)


def test_database_url(workflow: str) -> str:
    if os.environ.get("AI_TEST_ISOLATED_DB") != "true":
        raise RuntimeError("Set AI_TEST_ISOLATED_DB=true only for disposable PostgreSQL")
    raw = os.environ.get("AI_TEST_DB_CONNECTION")
    if not raw:
        raise RuntimeError("AI_TEST_DB_CONNECTION is required for integration tests")
    url = make_url(raw)
    if url.drivername != "postgresql+asyncpg" or url.database != "ai_test":
        raise RuntimeError("Test connection must target the disposable ai_test database family")
    return url.set(database=f"ai_test_{workflow}").render_as_string(hide_password=False)


def migrate(url: str, operation: str = "upgrade", revision: str = "head") -> None:
    env = dict(os.environ, ConnectionStrings__DefaultConnection=url)
    completed = subprocess.run(
        [sys.executable, "-m", "alembic", operation, revision], cwd=SERVICE_ROOT,
        env=env, capture_output=True, text=True, timeout=30,
    )
    # Do not interpolate connection strings or raw migration errors into reports.
    assert completed.returncode == 0, "Alembic operation failed on the isolated test database"



async def reset_schema(url: str) -> None:
    """Empty a disposable ai_test_* database so stale rows from older runs cannot trip migration guards."""
    from sqlalchemy import text
    from sqlalchemy.ext.asyncio import create_async_engine
    if make_url(url).database.split("_", 2)[:2] != ["ai", "test"]:
        raise RuntimeError("Only disposable ai_test_* databases may be reset")
    engine = create_async_engine(url)
    try:
        async with engine.begin() as connection:
            for schema in (await connection.scalars(text("SELECT nspname FROM pg_namespace WHERE nspname ~ '^t_[0-9a-f]{32}$'"))).all():
                await connection.execute(text(f'DROP SCHEMA "{schema}" CASCADE'))
            await connection.execute(text("DROP SCHEMA public CASCADE"))
            await connection.execute(text("CREATE SCHEMA public"))
    finally:
        await engine.dispose()
