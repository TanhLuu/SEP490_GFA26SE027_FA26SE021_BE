"""IT-AI-004: trained classifiers are stored as JSON, one active at a time, and classify a synthetic association."""
import asyncio
import pytest
from dataclasses import asdict
from datetime import date, timedelta
from uuid import uuid4

from sqlalchemy import func, inspect, select

from app.db.session import Database
from app.features.engagement.classification import EngagementClassificationService
from app.features.engagement.classification_schemas import ClassifyBody, MemberSignals
from app.features.engagement.renewal_registry import active, save
from app.features.engagement.renewal_training import train, TrainingParameters
from app.features.engagement.synthetic_cohort import generate, LabeledObservation
from app.features.engagement.renewal_features import MemberObservation
from app.models import AiEngagementModel


def test_model_history_reads_metadata_without_loading_classifier_artifacts(database_url):
    from app.features.engagement.model_administration import EngagementModelAdministration, view
    from app.features.engagement.renewal_registry import listed

    async def run():
        db = Database(database_url)
        try:
            stored = await save(db, observed_fixture(10), activate=True, source="OBSERVED")
            history = await listed(db)
            item = next(row for row in history if row.id == stored.id)
            assert {"logistic_regression", "random_forest"} <= inspect(item).unloaded
            assert view(item).model_dump() == view(stored).model_dump()
            assert stored.id in {model.id for model in await EngagementModelAdministration(db).list()}
            # Classification still receives and validates the complete active model.
            serving = await active(db)
            assert serving.id == stored.id
            assert not {"logistic_regression", "random_forest"} & inspect(serving).unloaded
        finally:
            await db.close()
    asyncio.run(run())


def test_delete_unused_model_preserves_serving_model_and_guards_active(database_url):
    from app.core.errors import ErrorCode, ExecutionError
    from app.api.errors import domain_status
    from app.features.engagement.model_administration import EngagementModelAdministration

    async def run():
        db = Database(database_url)
        try:
            admin = EngagementModelAdministration(db)
            older = await save(db, observed_fixture(7), activate=False, source="OBSERVED")
            serving = await save(db, observed_fixture(8), activate=True, source="OBSERVED")
            assert await admin.delete(older.id) == {"deleted": True}
            assert older.id not in {model.id for model in await admin.list()}
            assert (await active(db)).id == serving.id
            with pytest.raises(ExecutionError) as missing:
                await admin.delete(older.id)
            assert missing.value.code == ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND
            assert domain_status(missing.value.code) == 404
            with pytest.raises(ExecutionError) as used:
                await admin.delete(serving.id)
            assert used.value.code == ErrorCode.ENGAGEMENT_MODEL_IN_USE
            assert domain_status(used.value.code) == 409
            assert (await active(db)).id == serving.id
        finally:
            await db.close()
    asyncio.run(run())


def test_legacy_and_synthetic_models_can_be_selected_and_classify(database_url):
    from app.features.engagement.model_administration import EngagementModelAdministration, ThresholdBody

    async def run():
        db = Database(database_url)
        try:
            admin = EngagementModelAdministration(db)
            legacy = await save(db, observed_fixture(9), activate=False, source="OBSERVED")
            async with db.sessions() as session, session.begin():
                row = await session.get(AiEngagementModel, legacy.id)
                row.metrics = {}
            assert (await admin.activate(legacy.id)).is_active
            assert (await active(db)).id == legacy.id
            preview = await save(db, train(generate(100, 3, seed=8), synthetic=True), activate=True, source="SYNTHETIC")
            assert (await active(db)).id == preview.id
            members = tuple(MemberSignals(subject_id=uuid4(), **asdict(row.observation))
                            for row in generate(50, observations_per_company=1, seed=99))
            result = await EngagementClassificationService(db).classify(ClassifyBody(tenant_id=uuid4(), members=members))
            assert result.model.synthetic and len(result.members) == 50
            assert (await admin.set_threshold(preview.id, ThresholdBody(threshold=0.2))).threshold == 0.2
            assert await admin.delete(legacy.id) == {"deleted": True}
        finally:
            await db.close()
    asyncio.run(run())


def observed_fixture(seed):
    # Simulated test fixtures exercise the production protocol without touching application data.
    rows = [LabeledObservation(f"fixture-{company}", MemberObservation(0 if company % 2 else 10, 1, 1, 1, 10, 30),
                company % 2, date(2025, 1, 1) + timedelta(days=30 * period))
            for company in range(200) for period in range(6)]
    return train(rows, synthetic=False, temporal=True, parameters=TrainingParameters(seed=seed,
        target_precision=0.8, minimum_recall=0.8, maximum_flagged_share=0.8))


def test_it_ai_004_registry_keeps_one_active_model_and_classifies(database_url):
    async def run():
        db = Database(database_url)
        try:
            first = await save(db, observed_fixture(1), activate=True, source="OBSERVED")
            second = await save(db, observed_fixture(2), activate=True, source="OBSERVED")
            async with db.sessions() as session:
                assert await session.scalar(select(func.count()).where(AiEngagementModel.is_active)) == 1
            current = await active(db)
            assert current.model_version == second.model_version != first.model_version
            members = tuple(MemberSignals(subject_id=uuid4(), **asdict(row.observation))
                            for row in generate(50, observations_per_company=1, seed=99))
            result = await EngagementClassificationService(db).classify(ClassifyBody(tenant_id=uuid4(), members=members))
            assert result.model.model_version == second.model_version and not result.model.synthetic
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
            older = await save(db, observed_fixture(3), activate=True, source="OBSERVED", actor=actor)
            newer = await save(db, observed_fixture(4), activate=True, source="OBSERVED", actor=actor)
            await admin.activate(older.id)
            listed = {m.id: m for m in await admin.list()}
            assert (listed[older.id].is_active, listed[newer.id].is_active) == (True, False)
            assert listed[older.id].created_by_account_id == actor and len(listed[older.id].threshold_curve) == 91
            # Reapplying the valid trained threshold exercises manual storage without violating the care targets.
            moved = await admin.set_threshold(older.id, ThresholdBody(threshold=older.threshold))
            assert (moved.threshold, moved.threshold_source) == (older.threshold, "MANUAL")
            assert (await active(db)).threshold == older.threshold
            reset = await admin.set_threshold(older.id, ThresholdBody())
            assert (reset.threshold, reset.threshold_source) == (reset.trained_threshold, "TRAINED")
        finally:
            await db.close()
    asyncio.run(run())
