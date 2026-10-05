"""Integration workflows require explicitly disposable AI test databases."""
import os
import subprocess
import sys
from pathlib import Path

from sqlalchemy.engine import make_url

SERVICE_ROOT = Path(__file__).resolve().parents[1]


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
