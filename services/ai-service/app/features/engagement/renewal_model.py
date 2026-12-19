"""Versioned JSON inference for the scikit-learn models. Artifacts are data, never unpickled code.

An artifact may carry a calibration (Platt scaling fitted on out-of-fold training predictions): the class-balanced
models rank members well but overstate the share who leave, so the served probability is mapped back to observed
frequencies. Calibration is monotone: it never changes the order of members.
"""
import math
import struct

from app.features.engagement.renewal_features import FEATURE_VERSION_V1, FEATURES

FORMAT = "bizconnect-renewal-model-v1"
KINDS = ("logistic_regression", "random_forest")
# Logits are clipped so a leaf probability of exactly 0 or 1 still maps to a finite calibrated value.
_EPSILON = 1e-6


def _finite(values) -> bool:
    return all(isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x) for x in values)


def feature_version(artifact: dict) -> str:
    """Artifacts written before feature versions were mixed in (and hand-built ones in tests) are v1."""
    return artifact.get("feature_version", FEATURE_VERSION_V1)


def feature_names(artifact: dict) -> tuple[str, ...]:
    return FEATURES[feature_version(artifact)]


def validate_artifact(value) -> dict:
    if (not isinstance(value, dict) or value.get("format") != FORMAT or value.get("feature_version") not in FEATURES
            or value.get("feature_names") != list(FEATURES[value["feature_version"]]) or value.get("kind") not in KINDS):
        raise ValueError("Unsupported model artifact.")
    size = len(FEATURES[value["feature_version"]])
    calibration = value.get("calibration")
    if calibration is not None and (not isinstance(calibration, dict) or calibration.get("method") != "sigmoid"
            or set(calibration) != {"method", "a", "b"} or not _finite([calibration["a"], calibration["b"]])
            or calibration["a"] <= 0):
        raise ValueError("Invalid calibration.")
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


def logit(p: float) -> float:
    p = min(max(p, _EPSILON), 1 - _EPSILON)
    return math.log(p / (1 - p))


def contributions(artifact: dict, x: tuple[float, ...]) -> list[float]:
    """Per-feature log-odds pushes of a logistic regression (positive = towards non-renewal)."""
    model = artifact["model"]
    return [c * (v - m) / s for c, v, m, s in zip(model["coefficients"], x, model["mean"], model["scale"])]


def _paths(artifact: dict, x: tuple[float, ...]):
    """Each tree's decision path for x as (node, next node) steps, ending at the leaf."""
    x = tuple(_float32(v) for v in x)
    for tree in artifact["model"]["trees"]:
        node, steps = 0, []
        for _ in range(128):
            if tree["left"][node] == -1:
                yield tree, steps, node
                break
            following = tree["left"][node] if x[tree["feature"][node]] <= tree["threshold"][node] else tree["right"][node]
            steps.append((node, following))
            node = following
        else:
            raise ValueError("Cyclic or excessively deep tree.")


def forest_contributions(artifact: dict, x: tuple[float, ...]) -> list[float]:
    """How much each feature moved the forest's (uncalibrated) probability away from its average, in probability points.

    Along every decision path, the change from a node's probability to its child's is credited to the feature the node
    split on; the credits of all trees are averaged (Saabas). They add up to the forest's probability minus the mean
    of the root probabilities, so they explain the model that decided, not a separate one.
    """
    result = [0.0] * len(feature_names(artifact))
    trees = artifact["model"]["trees"]
    for tree, steps, _ in _paths(artifact, x):
        for node, child in steps:
            result[tree["feature"][node]] += tree["probability"][child] - tree["probability"][node]
    return [value / len(trees) for value in result]


def raw_probability(artifact: dict, x: tuple[float, ...]) -> float:
    if len(x) != len(feature_names(artifact)) or not _finite(x):
        raise ValueError("Invalid feature vector.")
    model = artifact["model"]
    if artifact["kind"] == "logistic_regression":
        result = _sigmoid(model["intercept"] + sum(contributions(artifact, x)))
    else:
        leaves = [tree["probability"][leaf] for tree, _, leaf in _paths(artifact, x)]
        result = sum(leaves) / len(leaves)
    if not math.isfinite(result) or not 0 <= result <= 1:
        raise ValueError("Invalid prediction.")
    return result


def calibrate(artifact: dict, p: float) -> float:
    calibration = artifact.get("calibration")
    return p if calibration is None else _sigmoid(calibration["a"] * logit(p) + calibration["b"])


def probability(artifact: dict, x: tuple[float, ...]) -> float:
    """The served probability: calibrated when the artifact carries a calibration."""
    return calibrate(artifact, raw_probability(artifact, x))
