"""The ML estimate is stored with the engagement analysis and replayed unchanged."""
import json
from decimal import Decimal
from uuid import uuid4

from sqlalchemy import select, text
from sqlalchemy.ext.asyncio import create_async_engine

from app.db.session import Database
from app.models import AiEngagementAnalysis
from app.services.engagement_features import FEATURE_NAMES, FEATURE_VERSION
from app.services.engagement_ml import load_artifact
from app.services.engagement_risk import EngagementRiskService, calculate_probability
from conftest import migrate, test_database_url as database_url
from test_engagement_risk_v2 import body


def artifact(tmp_path, *, synthetic=True, version="engagement-ml-storage-test"):
    size = len(FEATURE_NAMES)
    path = tmp_path / f"{version}.json"
    path.write_text(json.dumps(dict(format="bizconnect-engagement-json-v1", feature_version=FEATURE_VERSION,
        feature_names=list(FEATURE_NAMES), model_version=version, label_horizon_days=30, synthetic_only=synthetic,
        model=dict(kind="logistic_regression", intercept=0.25, coefficients=[-0.5] * size, mean=[0.0] * size, scale=[1.0] * size))),
        encoding="utf8")
    return path


def use_model(monkeypatch, path, allow="true"):
    load_artifact.cache_clear()
    monkeypatch.setenv("ENGAGEMENT_MODEL_FILE", str(path))
    monkeypatch.setenv("ENGAGEMENT_ALLOW_SYNTHETIC_MODEL", allow)
    monkeypatch.delenv("AI_ENVIRONMENT", raising=False)


async def forget_analyses(url):
    """engagement-risk-v3 history blocks downgrades by design; this disposable database starts without it."""
    engine = create_async_engine(url)
    try:
        async with engine.begin() as connection:
            if await connection.scalar(text("SELECT to_regclass('public.ai_engagement_analyses') IS NOT NULL")):
                await connection.execute(text("DELETE FROM ai_engagement_analyses"))
    finally:
        await engine.dispose()


def test_probability_statuses(tmp_path, monkeypatch):
    monkeypatch.delenv("ENGAGEMENT_MODEL_FILE", raising=False)
    assert calculate_probability(body()).status == "RULES_ONLY"
    use_model(monkeypatch, artifact(tmp_path))
    demo = calculate_probability(body())
    assert demo.status == "DEMO_PREDICTED" and demo.model_version == "engagement-ml-storage-test" and 0 <= demo.probability <= 1
    # A synthetic model is never served without explicit opt-in.
    use_model(monkeypatch, artifact(tmp_path), allow="false")
    assert calculate_probability(body()).status == "MODEL_UNAVAILABLE"


async def test_estimate_is_stored_once_and_replayed_unchanged(tmp_path, monkeypatch):
    url = database_url("engagement_ml")
    await forget_analyses(url)
    migrate(url, "downgrade", "base")
    migrate(url)
    database = Database(url)
    try:
        service = EngagementRiskService(database)
        request = body()
        use_model(monkeypatch, artifact(tmp_path, version="engagement-ml-first"))
        first = await service.analyze_v2(request, str(uuid4()), "ml-storage-1")
        assert (first.model_status, first.model_version, first.duplicate) == ("DEMO_PREDICTED", "engagement-ml-first", False)
        assert first.risk_probability is not None and Decimal("0") <= first.risk_probability <= Decimal("1")

        # The artifact changes: the same idempotent request still replays the original estimate.
        use_model(monkeypatch, artifact(tmp_path, version="engagement-ml-second"))
        replay = await service.analyze_v2(request, str(uuid4()), "ml-storage-1")
        assert replay.duplicate is True
        assert (replay.risk_probability, replay.model_version, replay.model_status) == (first.risk_probability, "engagement-ml-first", "DEMO_PREDICTED")

        async with database.sessions() as session:
            row = await session.scalar(select(AiEngagementAnalysis).where(AiEngagementAnalysis.id == first.analysis_id))
        assert (row.risk_probability, row.ml_model_version, row.ml_status) == (first.risk_probability, "engagement-ml-first", "DEMO_PREDICTED")

        # Without a model the analysis still succeeds on the rules and records why there is no estimate.
        monkeypatch.delenv("ENGAGEMENT_MODEL_FILE", raising=False)
        rules = await service.analyze_v2(body(), str(uuid4()), "ml-storage-2")
        assert (rules.risk_probability, rules.model_version, rules.model_status) == (None, None, "RULES_ONLY")
    finally:
        await database.close()
    # Down removes only the three columns and their check; Up restores them.
    migrate(url, "downgrade", "a21e7d640b98")
    migrate(url)
