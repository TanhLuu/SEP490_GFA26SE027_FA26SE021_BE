"""Persistence of trained classifiers: store a training result and switch the active revision atomically."""
from sqlalchemy import or_, select, update
from sqlalchemy.orm import defer

from app.db.session import Database
from app.features.engagement.renewal_model import validate_artifact
from app.features.engagement.renewal_training import TrainingResult
from app.models import AiEngagementModel
from app.core.errors import ErrorCode, ExecutionError


MAX_VALIDATION_AUC_DROP = 0.05
MIN_VALID_FOLDS = 3


def _sufficient_holdout(part):
    # Require independent companies and examples of both outcomes, never test scores.
    rows = part.get("rows", 0)
    positives = part.get("non_renewals", 0)
    return rows >= 30 and part.get("companies", 0) >= 20 and min(positives, rows - positives) >= 10


def eligible(candidate, current):
    """Never select by test scores. Compare only validation scores from the same data source."""
    data = candidate.metrics.get("data", {})
    if not all(_sufficient_holdout(data.get(part, {})) for part in ("validation", "test")):
        return False
    cv = candidate.metrics.get("cross_validation", {})
    quality = candidate.metrics.get("quality", {}).get("validation", {})
    if (quality.get("stress_passed") != 1 or quality.get("targets_met") != 1 or cv.get("folds", 0) < MIN_VALID_FOLDS
            or cv.get("auc", 0) <= 0.5 or candidate.metrics.get("validation", {}).get("auc", 0) <= 0.5):
        return False
    if current is None:
        return True
    if candidate.synthetic != current.synthetic:
        return not candidate.synthetic
    incumbent = current.metrics.get("validation", {}).get("auc", 0)
    return candidate.metrics["validation"]["auc"] >= incumbent - MAX_VALIDATION_AUC_DROP


async def _eligible(session, candidate):
    current = (await session.execute(select(AiEngagementModel).where(
        AiEngagementModel.is_active).with_for_update())).scalar_one_or_none()
    return eligible(candidate, current)


async def save(database: Database, result: TrainingResult, *, activate: bool, source: str) -> AiEngagementModel:
    if result.synthetic != (source == "SYNTHETIC"):
        raise ValueError("Inconsistent training source.")
    row = AiEngagementModel(model_version=result.model_version, trained_threshold=result.threshold,
        threshold_curve=result.threshold_curve, source=source, parameters=result.parameters,
        model_artifact=validate_artifact(result.model_artifact), metrics=result.metrics, training_rows=result.training_rows,
        positive_rows=result.positive_rows, is_active=activate)
    async with database.sessions() as session, session.begin():
        row.is_active = activate and await _eligible(session, row)
        if row.is_active:
            await session.execute(update(AiEngagementModel).where(AiEngagementModel.is_active).values(is_active=False))
            await session.flush()
        session.add(row)
    return row


# The active model, validated, with the identity it was loaded under. Classifying asks only for that identity (a few
# columns) and reloads the coefficients only when another model was activated
# or its threshold changed. The coefficients never change once saved.
_active_cache: tuple[tuple, AiEngagementModel] | None = None


def _identity(row) -> tuple:
    return (row.id, row.model_version, row.trained_threshold, row.manual_threshold)


async def active(database: Database) -> AiEngagementModel | None:
    global _active_cache
    async with database.sessions() as session:
        current = (await session.execute(select(AiEngagementModel.id, AiEngagementModel.model_version,
            AiEngagementModel.trained_threshold, AiEngagementModel.manual_threshold).where(AiEngagementModel.is_active))).one_or_none()
        if current is None:
            return None
        cached = _active_cache
        if cached is not None and cached[0] == _identity(current):
            return cached[1]
        row = (await session.execute(select(AiEngagementModel).where(AiEngagementModel.id == current.id))).scalar_one_or_none()
    if row is None:
        return None
    validate_artifact(row.model_artifact)
    _active_cache = (_identity(row), row)
    return row


HISTORY_LIMIT = 50


async def listed(database: Database) -> list[AiEngagementModel]:
    """The latest revisions, and the active one however old it is."""
    async with database.sessions() as session:
        latest = select(AiEngagementModel.id).order_by(AiEngagementModel.trained_at.desc()).limit(HISTORY_LIMIT)
        # History needs metadata, not the coefficients used for inference.
        query = select(AiEngagementModel).options(
            defer(AiEngagementModel.model_artifact, raiseload=True),
        ).where(or_(AiEngagementModel.is_active, AiEngagementModel.id.in_(latest))).order_by(AiEngagementModel.trained_at.desc())
        return list((await session.execute(query)).scalars())


async def activate(database: Database, model_id) -> AiEngagementModel | None:
    async with database.sessions() as session, session.begin():
        row = await session.get(AiEngagementModel, model_id, with_for_update=True)
        if row is None:
            return None
        if row.is_active:
            return row
        if not await _eligible(session, row):
            raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT)
        try:
            validate_artifact(row.model_artifact)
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
        row.manual_threshold = threshold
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
