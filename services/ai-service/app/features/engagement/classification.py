"""Member non-renewal classification with the active trained model. No provider call, no quota, no stored output."""
from app.core.errors import ErrorCode, ExecutionError
from app.db.session import Database
from app.features.engagement import renewal_registry
from app.features.engagement.classification_schemas import ClassifiedMember, ClassifyBody, ClassifyResult, ModelInfo, Reason
from app.features.engagement.renewal_features import ACTIVITY_FEATURES, FEATURE_NAMES, MemberObservation, vector
from app.features.engagement.renewal_model import contributions, probability

MAX_REASONS = 3


def classify_member(row, signals, threshold: float | None = None) -> ClassifiedMember:
    observation = MemberObservation(signals.events_attended, signals.community_participations, signals.b2b_posts_published,
                                    signals.b2b_connections_made, signals.previous_total, signals.days_to_term_end)
    x = vector(observation)
    if x is None:
        return ClassifiedMember(subject_id=signals.subject_id, classification="INSUFFICIENT_DATA", probability=None, reasons=[])
    selected = row.logistic_regression if row.selected_algorithm == "logistic_regression" else row.random_forest
    p = probability(selected, x)
    attention = p >= (row.threshold if threshold is None else threshold)
    # Reasons come from the interpretable regression: the strongest pushes in the direction of the decision.
    # An activity the member was never offered is not a reason, whatever its (zero) input pushed.
    pushes = [(name, weight) for name, weight in zip(FEATURE_NAMES, contributions(row.logistic_regression, x))
              if (weight > 0) == attention and abs(weight) >= 0.05
              and not (name in ACTIVITY_FEATURES and observation.activity(name) is None)]
    pushes.sort(key=lambda item: abs(item[1]), reverse=True)
    reasons = [Reason(feature=name, effect="RAISES" if weight > 0 else "LOWERS", weight=round(weight, 4))
               for name, weight in pushes[:MAX_REASONS]]
    return ClassifiedMember(subject_id=signals.subject_id, classification="NEEDS_ATTENTION" if attention else "NORMAL",
                            probability=round(p, 4), reasons=reasons)


def model_info(row, threshold: float | None = None) -> ModelInfo:
    test = row.metrics.get(row.selected_algorithm, {}).get("test", {})
    return ModelInfo(model_version=row.model_version, algorithm=row.selected_algorithm, threshold=row.threshold,
                     applied_threshold=row.threshold if threshold is None else threshold,
                     synthetic=row.synthetic, trained_at=row.trained_at, training_rows=row.training_rows,
                     test_metrics={k: float(v) for k, v in test.items() if k in {"auc", "f1", "precision", "recall"}})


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
            members = [classify_member(row, signals, body.threshold) for signals in body.members]
        except ValueError:
            raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None
        return ClassifyResult(model=model_info(row, body.threshold), members=members)
