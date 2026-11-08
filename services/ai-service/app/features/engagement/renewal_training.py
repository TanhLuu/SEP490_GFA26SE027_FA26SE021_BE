"""Train and compare Logistic Regression and Random Forest on company-disjoint splits (scikit-learn).

Selection uses the validation companies only; the test companies are scored once, after selection. The selected
model is served for the probability; the logistic regression is always kept to explain which features pushed it.
The precision/recall of every candidate threshold on the validation companies is kept so an administrator can move
the alert threshold knowing what it costs.
"""
from dataclasses import asdict, dataclass, field
from datetime import datetime, timezone
import uuid

from app.features.engagement.renewal_features import FEATURE_NAMES, FEATURE_VERSION, vector
from app.features.engagement.renewal_model import FORMAT, probability, validate_artifact
from app.features.engagement.synthetic_cohort import LabeledObservation

MIN_ROWS, MIN_COMPANIES, MIN_PER_CLASS = 100, 30, 10
THRESHOLD_GRID = tuple(round(0.2 + 0.02 * i, 2) for i in range(31))
# Company-disjoint split shares: train / validation (model + threshold choice) / test (reported once).
TRAIN_SHARE, VALIDATION_SHARE = 0.7, 0.15


@dataclass(frozen=True)
class TrainingParameters:
    """Hyper-parameters an administrator may choose; the defaults are the values used so far."""
    seed: int = 20261108
    lr_c: float = 1.0
    rf_trees: int = 150
    rf_max_depth: int = 6
    rf_min_samples_leaf: int = 5

    def __post_init__(self):
        if not (1 <= self.seed <= 2**31 - 1 and 0.01 <= self.lr_c <= 100 and 10 <= self.rf_trees <= 500
                and 2 <= self.rf_max_depth <= 12 and 1 <= self.rf_min_samples_leaf <= 50):
            raise ValueError("Training parameter out of range.")


@dataclass(frozen=True)
class TrainingResult:
    model_version: str
    selected_algorithm: str
    threshold: float
    artifacts: dict[str, dict]
    metrics: dict[str, dict]
    training_rows: int
    positive_rows: int
    synthetic: bool
    threshold_curve: list[dict] = field(default_factory=list)
    parameters: dict = field(default_factory=dict)


def _split(groups, seed):
    import numpy as np
    unique = np.array(sorted(set(groups)))
    np.random.default_rng(seed).shuffle(unique)
    a, b = int(len(unique) * TRAIN_SHARE), int(len(unique) * (TRAIN_SHARE + VALIDATION_SHARE))
    parts = [set(unique[:a]), set(unique[a:b]), set(unique[b:])]
    return [[i for i, key in enumerate(groups) if key in part] for part in parts]


def _metrics(y, p, threshold):
    import numpy as np
    from sklearn.metrics import brier_score_loss, f1_score, precision_score, recall_score, roc_auc_score
    labels = np.asarray(p) >= threshold
    return {"auc": round(float(roc_auc_score(y, p)), 4), "f1": round(float(f1_score(y, labels, zero_division=0)), 4),
            "precision": round(float(precision_score(y, labels, zero_division=0)), 4),
            "recall": round(float(recall_score(y, labels, zero_division=0)), 4),
            "brier": round(float(brier_score_loss(y, p)), 4)}


def _curve(y, p) -> list[dict]:
    import numpy as np
    from sklearn.metrics import f1_score, precision_score, recall_score
    rows = []
    for threshold in THRESHOLD_GRID:
        labels = np.asarray(p) >= threshold
        rows.append({"threshold": threshold, "precision": round(float(precision_score(y, labels, zero_division=0)), 4),
                     "recall": round(float(recall_score(y, labels, zero_division=0)), 4),
                     "f1": round(float(f1_score(y, labels, zero_division=0)), 4),
                     "flagged_share": round(float(labels.mean()), 4)})
    return rows


def _export(name, model):
    if name == "logistic_regression":
        scaler, estimator = model.named_steps["scale"], model.named_steps["model"]
        body = {"coefficients": estimator.coef_[0].tolist(), "intercept": float(estimator.intercept_[0]),
                "mean": scaler.mean_.tolist(), "scale": scaler.scale_.tolist()}
    else:
        positive, trees = list(model.classes_).index(1), []
        for estimator in model.estimators_:
            tree = estimator.tree_
            values = tree.value[:, 0, :]
            trees.append({"left": tree.children_left.tolist(), "right": tree.children_right.tolist(),
                          "feature": tree.feature.tolist(), "threshold": tree.threshold.tolist(),
                          "probability": (values[:, positive] / values.sum(axis=1)).tolist()})
        body = {"trees": trees}
    return validate_artifact({"format": FORMAT, "feature_version": FEATURE_VERSION, "feature_names": list(FEATURE_NAMES),
                              "kind": name, "model": body})


def train(rows: list[LabeledObservation], *, synthetic: bool, seed: int | None = None,
          parameters: TrainingParameters | None = None) -> TrainingResult:
    import numpy as np
    from sklearn.ensemble import RandomForestClassifier
    from sklearn.linear_model import LogisticRegression
    from sklearn.metrics import roc_auc_score
    from sklearn.pipeline import Pipeline
    from sklearn.preprocessing import StandardScaler

    parameters = parameters or TrainingParameters(**({"seed": seed} if seed is not None else {}))
    samples = [(row.company_key, vector(row.observation), row.non_renewal) for row in rows]
    samples = [s for s in samples if s[1] is not None]
    labels = [s[2] for s in samples]
    if (len(samples) < MIN_ROWS or len({s[0] for s in samples}) < MIN_COMPANIES
            or min(labels.count(0), labels.count(1)) < MIN_PER_CLASS):
        raise ValueError("Not enough labelled companies of both outcomes to train and evaluate.")
    X = np.asarray([s[1] for s in samples], dtype=float)
    y = np.asarray(labels, dtype=int)
    train_i, validation_i, test_i = _split([s[0] for s in samples], parameters.seed)
    for part in (train_i, validation_i, test_i):
        if set(y[part]) != {0, 1}:
            raise ValueError("Each held-out group needs both outcomes.")
    candidates = {
        "logistic_regression": Pipeline([("scale", StandardScaler()), ("model", LogisticRegression(
            C=parameters.lr_c, max_iter=2000, class_weight="balanced", random_state=parameters.seed))]),
        "random_forest": RandomForestClassifier(n_estimators=parameters.rf_trees, max_depth=parameters.rf_max_depth,
            min_samples_leaf=parameters.rf_min_samples_leaf, class_weight="balanced", n_jobs=1, random_state=parameters.seed),
    }
    validation_p = {}
    for name, model in candidates.items():
        model.fit(X[train_i], y[train_i])
        validation_p[name] = model.predict_proba(X[validation_i])[:, list(model.classes_).index(1)]
    selected = max(candidates, key=lambda name: roc_auc_score(y[validation_i], validation_p[name]))
    curve = _curve(y[validation_i], validation_p[selected])
    # The suggested alert threshold maximises F1 on validation companies for the selected model.
    threshold = max(curve, key=lambda point: point["f1"])["threshold"]
    artifacts, metrics = {}, {}
    for name, model in candidates.items():
        artifact = _export(name, model)
        expected = model.predict_proba(X[test_i])[:, list(model.classes_).index(1)]
        actual = np.asarray([probability(artifact, tuple(row)) for row in X[test_i]])
        if float(np.max(np.abs(expected - actual))) > 1e-9:
            raise ValueError("JSON inference differs from the fitted model.")
        artifacts[name] = artifact
        metrics[name] = {"validation": _metrics(y[validation_i], validation_p[name], threshold),
                         "test": _metrics(y[test_i], expected, threshold)}
    version = "renewal-" + datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ") + "-" + uuid.uuid4().hex[:6]
    return TrainingResult(version, selected, threshold, artifacts, metrics, len(samples), int(y.sum()), synthetic,
                          curve, asdict(parameters))
