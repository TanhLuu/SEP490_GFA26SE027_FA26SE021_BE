"""Member non-renewal classification with the shipped trained model. No provider call, no quota, no stored output."""
from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import trained_model
from app.features.engagement.classification_schemas import ClassifiedMember, ClassifyBody, ClassifyResult, ModelInfo, Reason
from app.features.engagement.renewal_features import ACTIVITY_FEATURES, FEATURE_NAMES, MemberObservation, vector
from app.features.engagement.renewal_model import probability

MAX_REASONS = 3


def classify_member(model, signals, threshold: float | None = None) -> ClassifiedMember:
    observation = MemberObservation(signals.events_attended, signals.community_participations, signals.b2b_posts_published,
                                    signals.b2b_connections_made, signals.previous_total, signals.days_to_term_end,
                                    signals.event_opportunities, signals.community_opportunities, signals.older_total)
    artifact = model.model_artifact
    try:
        x = vector(observation)
    except ValueError:
        # Invalid observations affect only this member. Model failures still fail the batch.
        x = None
    if x is None or not observation.can_score:
        return ClassifiedMember(subject_id=signals.subject_id, classification="INSUFFICIENT_DATA", probability=None, reasons=[])
    effects = []
    p = probability(artifact, x, effects=effects)
    attention = p >= (model.threshold if threshold is None else threshold)
    # Use only evidence seen by the model.
    # An activity the member was never offered is not a reason, whatever its (zero) input pushed.
    pushes = [(name, weight) for name, weight in zip(FEATURE_NAMES, effects)
              if (weight > 0) == attention and abs(weight) >= 0.05
              and name not in ("applicable_channels", "posts_available", "connections_available")
              and not (name == "months_to_term_end" and observation.days_to_term_end is None)
              and not (name == "long_change" and observation.older_total is None)
              and not (name == "event_rate" and (not observation.event_opportunities or observation.events_attended is None))
              and not (name == "community_rate" and (not observation.community_opportunities or observation.community_participations is None))
              and not (name in ACTIVITY_FEATURES and observation.activity(name) is None)]
    pushes.sort(key=lambda item: abs(item[1]), reverse=True)
    reasons = [Reason(feature=name, effect="RAISES" if weight > 0 else "LOWERS", weight=round(weight, 4))
               for name, weight in pushes[:MAX_REASONS]]
    return ClassifiedMember(subject_id=signals.subject_id, classification="NEEDS_ATTENTION" if attention else "NORMAL",
                            probability=round(p, 4), reasons=reasons)


def model_info(model, threshold: float | None = None) -> ModelInfo:
    test = model.metrics.get("test", {})
    return ModelInfo(model_version=model.model_version, threshold=model.threshold,
                     applied_threshold=model.threshold if threshold is None else threshold,
                     synthetic=model.synthetic, trained_at=model.trained_at, training_rows=model.training_rows,
                     test_metrics={k: float(v) for k, v in test.items() if k in {"auc", "f1", "precision", "recall"}})


def current_model() -> trained_model.TrainedModel:
    try:
        return trained_model.current()
    except (OSError, ValueError):
        raise ExecutionError(ErrorCode.ENGAGEMENT_MODEL_UNAVAILABLE) from None


def classify(body: ClassifyBody) -> ClassifyResult:
    model = current_model()
    try:
        members = [classify_member(model, signals, body.threshold) for signals in body.members]
    except ValueError:
        raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None
    return ClassifyResult(model=model_info(model, body.threshold), members=members)
