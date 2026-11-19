"""IT-AI-006: maintenance purges superseded ranking runs and keeps each post's latest successful run."""
import asyncio
from datetime import timedelta
from uuid import uuid4

from sqlalchemy import func, select

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.features.execution.maintenance import ProjectionMaintenance
from app.models import AiMatchCandidate, AiRecommendationResult, AiRecommendationRun

HASH = "0" * 64


def test_it_ai_006_superseded_recommendation_runs_are_purged(database_url):
    """IT-AI-006: old superseded/failed runs and their results go; the latest successful run and recent runs stay."""
    async def run():
        db = Database(database_url)
        try:
            now, tenant = utc_now(), uuid4()
            candidate = AiMatchCandidate(tenant_id=tenant, candidate_type="COMPANY", external_candidate_id="b2b:" + str(uuid4()),
                source_version="1", profile_text="Bao bì carton", profile_sha256=HASH)

            def ranking(subject, days_ago, status="SUCCEEDED"):
                started = now - timedelta(days=days_ago)
                return AiRecommendationRun(tenant_id=tenant, subject_type="NEED", external_subject_id=subject, subject_version="1",
                    query_sha256=HASH, request_fingerprint=HASH, candidate_set_fingerprint=HASH, top_k=10, status=status,
                    candidate_count=1 if status == "SUCCEEDED" else 0, error_code=None if status == "SUCCEEDED" else "AI_BUSY",
                    started_at=started, completed_at=started + timedelta(seconds=1))

            old, latest, failed, recent = ranking("need-a", 20), ranking("need-a", 10), ranking("need-a", 9, "FAILED"), ranking("need-b", 1)
            superseded_recent = ranking("need-b", 2)
            async with db.sessions.begin() as session:
                session.add(candidate)
                session.add_all([old, latest, failed, recent, superseded_recent])
                await session.flush()
                for item in (old, latest, recent, superseded_recent):
                    session.add(AiRecommendationResult(recommendation_run_id=item.id, candidate_id=candidate.id, rank=1, score=0.5,
                        score_kind="LEXICAL_FTS", reason_code="LEXICAL_MATCH"))

            settings = Settings(_env_file=None, AI_ENVIRONMENT="Test", AI_RECOMMENDATION_PURGE_AFTER_DAYS=7)
            runs, results = await ProjectionMaintenance(db, settings).purge_recommendation_runs()

            async with db.sessions() as session:
                kept = set(await session.scalars(select(AiRecommendationRun.id).where(AiRecommendationRun.tenant_id == tenant)))
                kept_results = await session.scalar(select(func.count()).select_from(AiRecommendationResult)
                    .where(AiRecommendationResult.candidate_id == candidate.id))
            assert (runs, results) == (2, 1)  # the old superseded run (with its result) and the old failed run
            assert kept == {latest.id, recent.id, superseded_recent.id}
            assert kept_results == 3

            disabled = Settings(_env_file=None, AI_ENVIRONMENT="Test", AI_RECOMMENDATION_PURGE_AFTER_DAYS=0)
            assert await ProjectionMaintenance(db, disabled).purge_recommendation_runs() == (0, 0)
        finally:
            await db.close()

    asyncio.run(run())
