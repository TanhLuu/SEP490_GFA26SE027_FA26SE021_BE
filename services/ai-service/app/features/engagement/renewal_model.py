"""Versioned JSON inference for the scikit-learn models. Artifacts are data, never unpickled code."""
import math
import struct

from app.features.engagement.renewal_features import FEATURE_NAMES, FEATURE_VERSION

FORMAT = "bizconnect-renewal-model-v1"
KINDS = ("logistic_regression", "random_forest")


def _finite(values) -> bool:
    return all(isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x) for x in values)


def validate_artifact(value) -> dict:
    size = len(FEATURE_NAMES)
    if (not isinstance(value, dict) or value.get("format") != FORMAT or value.get("feature_version") != FEATURE_VERSION
            or value.get("feature_names") != list(FEATURE_NAMES) or value.get("kind") not in KINDS):
        raise ValueError("Unsupported model artifact.")
    model = value.get("model")
    if not isinstance(model, dict):
        raise ValueError("Invalid model object.")
    if value["kind"] == "logistic_regression":
        for field in ("coefficients", "mean", "scale"):
            if len(model.get(field, [])) != size or not _finite(model[field]):
                raise ValueError("Invalid regression array.")
        if not _finite([model.get("intercept")]) or any(x <= 0 for x in model["scale"]):
            raise ValueError("Invalid regression scale.")
        return value
    trees = model.get("trees")
    if not isinstance(trees, list) or not 1 <= len(trees) <= 512:
        raise ValueError("Invalid forest.")
    for tree in trees:
        n = len(tree.get("left", [])) if isinstance(tree, dict) else 0
        if not 1 <= n <= 8192 or any(len(tree.get(f, [])) != n for f in ("right", "feature", "threshold", "probability")):
            raise ValueError("Invalid tree dimensions.")
        if not _finite(tree["threshold"]) or not _finite(tree["probability"]) or any(not 0 <= p <= 1 for p in tree["probability"]):
            raise ValueError("Invalid tree values.")
        for left, right, feature in zip(tree["left"], tree["right"], tree["feature"]):
            if not all(isinstance(x, int) and not isinstance(x, bool) for x in (left, right, feature)):
                raise ValueError("Invalid tree index type.")
            if left == -1 and right == -1:
                continue
            if not (0 <= left < n and 0 <= right < n and 0 <= feature < size):
                raise ValueError("Invalid tree index.")
    return value


def _float32(value: float) -> float:
    # scikit-learn trees compare float32 inputs with their float64 thresholds; round the same way.
    return struct.unpack("f", struct.pack("f", value))[0]


def _sigmoid(score: float) -> float:
    return 1 / (1 + math.exp(-score)) if score >= 0 else math.exp(score) / (1 + math.exp(score))


def contributions(artifact: dict, x: tuple[float, ...]) -> list[float]:
    """Per-feature log-odds pushes of a logistic regression (positive = towards non-renewal)."""
    model = artifact["model"]
    return [c * (v - m) / s for c, v, m, s in zip(model["coefficients"], x, model["mean"], model["scale"])]


def probability(artifact: dict, x: tuple[float, ...]) -> float:
    if len(x) != len(FEATURE_NAMES) or not _finite(x):
        raise ValueError("Invalid feature vector.")
    model = artifact["model"]
    if artifact["kind"] == "logistic_regression":
        result = _sigmoid(model["intercept"] + sum(contributions(artifact, x)))
    else:
        estimates, x = [], tuple(_float32(v) for v in x)
        for tree in model["trees"]:
            node = 0
            for _ in range(128):
                if tree["left"][node] == -1:
                    estimates.append(tree["probability"][node])
                    break
                node = tree["left"][node] if x[tree["feature"][node]] <= tree["threshold"][node] else tree["right"][node]
            else:
                raise ValueError("Cyclic or excessively deep tree.")
        result = sum(estimates) / len(estimates)
    if not math.isfinite(result) or not 0 <= result <= 1:
        raise ValueError("Invalid prediction.")
    return result
