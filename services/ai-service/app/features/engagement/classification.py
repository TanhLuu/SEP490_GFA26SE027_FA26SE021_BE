"""Member non-renewal classification with the active trained model. No provider call, no quota, no stored output."""
from app.core.errors import ErrorCode, ExecutionError
from app.db.session import Database
from app.features.engagement import renewal_registry
from app.features.engagement.classification_schemas import ClassifiedMember, ClassifyBody, ClassifyResult, ModelInfo, Reason
from app.features.engagement.renewal_features import (ACTIVITY_FEATURES, B2B_FEATURES, SHARE_FEATURES, AssociationContext,
                                                       MemberObservation, vector)

# Features that compare the member with its association: without the association's averages they say nothing.
COMPARISON_FEATURES = frozenset(SHARE_FEATURES) | {"b2b_vs_association", "activity_vs_association"}
from app.features.engagement.renewal_model import contributions, feature_names, feature_version, forest_contributions, probability

MAX_REASONS = 3
# The term end is shown as a reason only when it reads as one: ending soon raises the risk, ending far off lowers it.
TERM_END_SOON_DAYS = 60
MIN_DIFFERENCE = 0.005  # averages are shown with two decimals: a smaller difference reads as none
# Smallest push reported as a reason: log-odds for the regression, probability points for the forest.
MIN_WEIGHT = {"logistic_regression": 0.05, "random_forest": 0.005}


def _reasons(selected, kind: str, x, observation: MemberObservation, attention: bool,
             association: AssociationContext | None) -> list[Reason]:
    """The strongest pushes of the deciding model in the direction of its decision.

    A comparison with the association explains the same activity as its count, so both are reported as that activity. An
    activity the member was never offered is not a reason, whatever its (zero) input pushed. Without the association's
    averages the comparisons were neutral inputs and are never given as reasons. A push is a reason only when the
    member's own numbers read that way (see _reads_as_reason): the forest also moves on values that explain nothing.
    """
    weights = forest_contributions(selected, x) if kind == "random_forest" else contributions(selected, x)
    merged: dict[str, float] = {}
    for name, weight in zip(feature_names(selected), weights):
        if association is None and name in COMPARISON_FEATURES:
            continue
        name = SHARE_FEATURES.get(name, name)
        merged[name] = merged.get(name, 0.0) + weight
    pushes = [(name, weight) for name, weight in merged.items()
              if (weight > 0) == attention and abs(weight) >= MIN_WEIGHT[kind]
              and not (name in ACTIVITY_FEATURES and observation.activity(name) is None)
              and _reads_as_reason(name, weight > 0, observation, association)]
    pushes.sort(key=lambda item: abs(item[1]), reverse=True)
    return [Reason(feature=name, effect="RAISES" if weight > 0 else "LOWERS", weight=round(weight, 4))
            for name, weight in pushes[:MAX_REASONS]]


def _reads_as_reason(name: str, raises: bool, observation: MemberObservation, association: AssociationContext | None) -> bool:
    """Whether a reader sees the risk go that way in the numbers quoted with the reason.

    Below the association's average raises the risk and above lowers it; the same as the average explains neither.
    """
    current = sum(observation.activity(a) or 0 for a in ACTIVITY_FEATURES)
    if name == "months_to_term_end":
        days = observation.days_to_term_end
        return days is not None and raises == (days <= TERM_END_SOON_DAYS)
    if name == "activity_change":
        inactive = current == observation.previous_total == 0
        return (current < observation.previous_total or inactive) if raises else (current >= observation.previous_total and not inactive)
    if association is not None:
        difference = _against_average(name, current, observation, association)
        if difference is not None:
            return difference <= -MIN_DIFFERENCE if raises else difference >= MIN_DIFFERENCE
    # No average to compare with: only "it lowers the risk" needs something the member did.
    return raises or (observation.activity(name) or 0) > 0


def _against_average(name: str, current: int, observation: MemberObservation, association: AssociationContext) -> float | None:
    """The member's number minus the average quoted next to it, or None when the reason quotes no average."""
    if name == "activity_vs_association":
        return current - association.total_activity
    if name == "b2b_vs_association":
        return sum(observation.activity(a) or 0 for a in B2B_FEATURES) - association.b2b_activity
    taken, offered, average, average_offered = {
        "events_attended": (observation.events_attended, observation.events_offered,
                            association.events_attended, association.events_offered),
        "community_participations": (observation.community_participations, observation.community_offered,
                                     association.community_participations, association.community_offered),
    }.get(name, (None, None, 0.0, 0.0))
    if taken is None or not offered or average_offered <= 0:
        return None
    return taken / offered - average / average_offered


def classify_member(row, signals, threshold: float | None = None, association: AssociationContext | None = None) -> ClassifiedMember:
    observation = MemberObservation(signals.events_attended, signals.community_participations, signals.b2b_posts_published,
                                    signals.b2b_connections_made, signals.previous_total, signals.days_to_term_end,
                                    signals.events_offered, signals.community_offered)
    kind = row.selected_algorithm
    selected = row.logistic_regression if kind == "logistic_regression" else row.random_forest
    x = vector(observation, feature_version(selected), association)
    if x is None:
        return ClassifiedMember(subject_id=signals.subject_id, classification="INSUFFICIENT_DATA", probability=None, reasons=[])
    p = probability(selected, x)
    attention = p >= (row.threshold if threshold is None else threshold)
    return ClassifiedMember(subject_id=signals.subject_id, classification="NEEDS_ATTENTION" if attention else "NORMAL",
                            probability=round(p, 4), reasons=_reasons(selected, kind, x, observation, attention, association))


def model_info(row, threshold: float | None = None) -> ModelInfo:
    test = row.metrics.get(row.selected_algorithm, {}).get("test", {})
    selected = row.logistic_regression if row.selected_algorithm == "logistic_regression" else row.random_forest
    return ModelInfo(model_version=row.model_version, algorithm=row.selected_algorithm, threshold=row.threshold,
                     applied_threshold=row.threshold if threshold is None else threshold,
                     synthetic=row.synthetic, trained_at=row.trained_at, training_rows=row.training_rows,
                     test_metrics={k: float(v) for k, v in test.items() if k in {"auc", "f1", "precision", "recall", "brier", "ece"}},
                     calibrated=selected.get("calibration") is not None)


class EngagementClassificationService:
    def __init__(self, database: Database):
        self.database = database

    async def classify(self, body: ClassifyBody) -> ClassifyResult:
        try:
            row = await renewal_registry.active(self.database)
        except ValueError:
            row = None
        if row is None:
            raise ExecutionError(ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE)
        try:
            association = None if body.association is None else AssociationContext(**body.association.model_dump())
            members = [classify_member(row, signals, body.threshold, association) for signals in body.members]
        except ValueError:
            raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None
        return ClassifyResult(model=model_info(row, body.threshold), members=members)
