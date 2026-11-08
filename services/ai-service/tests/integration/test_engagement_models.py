"""IT-AI-004: trained classifiers are stored as JSON, one active at a time, and classify a synthetic association."""
import asyncio
from dataclasses import asdict
from uuid import uuid4

from sqlalchemy import func, select

from app.db.session import Database
from app.features.engagement.classification import EngagementClassificationService
from app.features.engagement.classification_schemas import ClassifyBody, MemberSignals
from app.features.engagement.renewal_registry import active, save
from app.features.engagement.renewal_training import train
from app.features.engagement.synthetic_cohort import generate
from app.models import AiEngagementModel


def test_it_ai_004_registry_keeps_one_active_model_and_classifies(database_url):
    async def run():
        db = Database(database_url)
        try:
            first = await save(db, train(generate(200, seed=1), synthetic=True, seed=1), activate=True)
            second = await save(db, train(generate(200, seed=2), synthetic=True, seed=2), activate=True)
            async with db.sessions() as session:
                assert await session.scalar(select(func.count()).where(AiEngagementModel.is_active)) == 1
            current = await active(db)
            assert current.model_version == second.model_version != first.model_version
            members = tuple(MemberSignals(subject_id=uuid4(), **asdict(row.observation))
                            for row in generate(50, observations_per_company=1, seed=99))
            result = await EngagementClassificationService(db).classify(ClassifyBody(tenant_id=uuid4(), members=members))
            assert result.model.model_version == second.model_version and result.model.synthetic
            assert len(result.members) == 50
            assert {m.classification for m in result.members} <= {"NEEDS_ATTENTION", "NORMAL", "INSUFFICIENT_DATA"}
            assert any(m.classification == "NEEDS_ATTENTION" for m in result.members)
        finally:
            await db.close()
    asyncio.run(run())


def test_it_ai_005_super_admin_switches_model_and_moves_threshold(database_url):
    """IT-AI-005: activating an older model leaves exactly one active; a manual threshold is stored and resettable."""
    from app.features.engagement.model_administration import EngagementModelAdministration, ThresholdBody, TrainBody

    async def run():
        db = Database(database_url)
        try:
            admin = EngagementModelAdministration(db)
            actor = uuid4()
            older = await admin.train(TrainBody(source="SYNTHETIC", actor_account_id=actor, activate=True, parameters={"companies": 150, "seed": 3}))
            newer = await admin.train(TrainBody(source="SYNTHETIC", actor_account_id=actor, activate=True, parameters={"companies": 150, "seed": 4}))
            await admin.activate(older.id)
            listed = {m.id: m for m in await admin.list()}
            assert (listed[older.id].is_active, listed[newer.id].is_active) == (True, False)
            assert listed[older.id].created_by_account_id == actor and len(listed[older.id].threshold_curve) == 31
            moved = await admin.set_threshold(older.id, ThresholdBody(threshold=0.3))
            assert (moved.threshold, moved.threshold_source) == (0.3, "MANUAL")
            assert (await active(db)).threshold == 0.3
            reset = await admin.set_threshold(older.id, ThresholdBody())
            assert (reset.threshold, reset.threshold_source) == (reset.trained_threshold, "TRAINED")
        finally:
            await db.close()
    asyncio.run(run())
