"""JSON inference for the logistic regression. Artifacts are data, never unpickled code."""
import math

from app.features.engagement.renewal_features import FEATURE_NAMES, FEATURE_VERSION

FORMAT = "bizconnect-renewal-model-v1"


def _finite(values) -> bool:
    return all(isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x) for x in values)


def validate_artifact(value) -> dict:
    if not isinstance(value, dict):
        raise ValueError("Invalid artifact.")
    if value.get("feature_version") != FEATURE_VERSION:
        raise ValueError("Unsupported feature version.")
    size = len(FEATURE_NAMES)
    if value.get("format") != FORMAT or value.get("feature_names") != list(FEATURE_NAMES) or "kind" in value:
        raise ValueError("Unsupported model artifact.")
    model = value.get("model")
    if not isinstance(model, dict):
        raise ValueError("Invalid model object.")
    for field in ("coefficients", "mean", "scale"):
        if len(model.get(field, [])) != size or not _finite(model[field]):
            raise ValueError("Invalid regression array.")
    if not _finite([model.get("intercept")]) or any(x <= 0 for x in model["scale"]):
        raise ValueError("Invalid regression scale.")
    return value


def _sigmoid(score: float) -> float:
    return 1 / (1 + math.exp(-score)) if score >= 0 else math.exp(score) / (1 + math.exp(score))


def contributions(artifact: dict, x: tuple[float, ...]) -> list[float]:
    """Per-feature log-odds pushes of a logistic regression (positive = towards non-renewal)."""
    model = artifact["model"]
    return [c * (v - m) / s for c, v, m, s in zip(model["coefficients"], x, model["mean"], model["scale"])]


def probability(artifact: dict, x: tuple[float, ...], *, effects: list[float] | None = None) -> float:
    if len(x) != len(FEATURE_NAMES) or not _finite(x):
        raise ValueError("Invalid feature vector.")
    model = artifact["model"]
    weights = contributions(artifact, x)
    if effects is not None:
        effects[:] = weights
    result = _sigmoid(model["intercept"] + sum(weights))
    if not math.isfinite(result) or not 0 <= result <= 1:
        raise ValueError("Invalid prediction.")
    return result
