"""Persistence of trained classifiers: store a training result and switch the active revision atomically."""
from sqlalchemy import select, update
from sqlalchemy.orm import defer

from app.db.session import Database
from app.features.engagement.renewal_model import validate_artifact
from app.features.engagement.renewal_training import TrainingResult
from app.models import AiEngagementModel
from app.core.errors import ErrorCode, ExecutionError


async def save(database: Database, result: TrainingResult, *, activate: bool, source: str, actor=None) -> AiEngagementModel:
    row = AiEngagementModel(model_version=result.model_version, feature_version=result.artifacts["logistic_regression"]["feature_version"],
        selected_algorithm=result.selected_algorithm, threshold=result.threshold, trained_threshold=result.threshold,
        threshold_source="TRAINED", threshold_curve=result.threshold_curve, source=source,
        parameters=result.parameters, created_by_account_id=actor,
        logistic_regression=result.artifacts["logistic_regression"], random_forest=result.artifacts["random_forest"],
        metrics=result.metrics, training_rows=result.training_rows, positive_rows=result.positive_rows,
        synthetic=result.synthetic, is_active=activate)
    async with database.sessions() as session, session.begin():
        if activate:
            await session.execute(update(AiEngagementModel).where(AiEngagementModel.is_active).values(is_active=False))
            await session.flush()
        session.add(row)
    return row


# The active model, validated, with the identity it was loaded under. Classifying asks only for that identity (a few
# columns) and reloads the trees (hundreds of KB of JSON, validated node by node) only when another model was activated
# or its threshold changed. A model's artifacts never change once saved.
_active_cache: tuple[tuple, AiEngagementModel] | None = None


def _identity(row) -> tuple:
    return (row.id, row.model_version, row.selected_algorithm, row.threshold)


async def active(database: Database) -> AiEngagementModel | None:
    global _active_cache
    async with database.sessions() as session:
        current = (await session.execute(select(AiEngagementModel.id, AiEngagementModel.model_version,
            AiEngagementModel.selected_algorithm, AiEngagementModel.threshold).where(AiEngagementModel.is_active))).one_or_none()
        if current is None:
            return None
        cached = _active_cache
        if cached is not None and cached[0] == _identity(current):
            return cached[1]
        row = (await session.execute(select(AiEngagementModel).where(AiEngagementModel.id == current.id))).scalar_one_or_none()
    if row is None:
        return None
    validate_artifact(row.logistic_regression)
    validate_artifact(row.random_forest)
    _active_cache = (_identity(row), row)
    return row


async def listed(database: Database) -> list[AiEngagementModel]:
    async with database.sessions() as session:
        # History needs metadata, not the full trained trees/coefficients used for inference.
        query = select(AiEngagementModel).options(
            defer(AiEngagementModel.logistic_regression, raiseload=True),
            defer(AiEngagementModel.random_forest, raiseload=True),
        ).order_by(AiEngagementModel.trained_at.desc()).limit(50)
        return list((await session.execute(query)).scalars())


async def activate(database: Database, model_id) -> AiEngagementModel | None:
    async with database.sessions() as session, session.begin():
        row = await session.get(AiEngagementModel, model_id, with_for_update=True)
        if row is None:
            return None
        try:
            validate_artifact(row.logistic_regression)
            validate_artifact(row.random_forest)
        except ValueError:
            raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None
        await session.execute(update(AiEngagementModel).where(AiEngagementModel.is_active, AiEngagementModel.id != model_id).values(is_active=False))
        await session.flush()
        row.is_active = True
    return row


async def set_threshold(database: Database, model_id, threshold: float | None) -> AiEngagementModel | None:
    """None restores the threshold suggested by training."""
    async with database.sessions() as session, session.begin():
        row = await session.get(AiEngagementModel, model_id, with_for_update=True)
        if row is None:
            return None
        row.threshold = row.trained_threshold if threshold is None else threshold
        row.threshold_source = "TRAINED" if threshold is None else "MANUAL"
    return row


async def delete(database: Database, model_id) -> bool:
    """Remove an unused artifact; historical classification results retain their version labels."""
    async with database.sessions() as session, session.begin():
        row = await session.get(AiEngagementModel, model_id, with_for_update=True)
        if row is None:
            return False
        if row.is_active:
            raise ExecutionError(ErrorCode.ENGAGEMENT_MODEL_IN_USE)
        await session.delete(row)
    return True
