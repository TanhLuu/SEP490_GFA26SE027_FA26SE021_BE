"""Train and compare Logistic Regression and Random Forest on company-disjoint splits (scikit-learn).

Selection uses the validation companies only; the test companies are scored once, after selection. The selected
model is served for the probability and explains it (forest path contributions or regression weights).
Both models are trained with balanced class weights, which ranks members well but overstates how many leave; each is
calibrated (Platt scaling) on out-of-fold predictions of the training companies, so validation and test stay unseen.
The precision/recall of every candidate threshold on the validation companies is kept so an administrator can move
the alert threshold knowing what it costs. Calibration quality is reported as Brier score and expected calibration
error (ECE: the average gap between the predicted and the observed share of non-renewals).
"""
from dataclasses import asdict, dataclass, field
from datetime import datetime, timezone
import uuid

from app.features.engagement.renewal_features import FEATURE_NAMES, FEATURE_VERSION, vector
from app.features.engagement.renewal_model import FORMAT, calibrate, logit, probability, validate_artifact
from app.features.engagement.synthetic_cohort import LabeledObservation

MIN_ROWS, MIN_COMPANIES, MIN_PER_CLASS = 100, 30, 10
# Folds of the training companies whose out-of-fold predictions fit the calibration.
CALIBRATION_FOLDS = 5
CALIBRATION_BINS = 10
THRESHOLD_GRID = tuple(round(0.05 + 0.01 * i, 2) for i in range(91))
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
    target_precision: float = 0.6
    minimum_recall: float = 0.5
    maximum_flagged_share: float = 0.4

    def __post_init__(self):
        if not (1 <= self.seed <= 2**31 - 1 and 0.01 <= self.lr_c <= 100 and 10 <= self.rf_trees <= 500
                and 2 <= self.rf_max_depth <= 12 and 1 <= self.rf_min_samples_leaf <= 50
                and all(0.05 <= value <= 0.95 for value in (self.target_precision, self.minimum_recall, self.maximum_flagged_share))):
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


def _split(groups, seed, dates=None, *, synthetic_labels=None):
    import numpy as np
    unique = np.array(sorted(set(groups)))
    rng = np.random.default_rng(seed)
    a, b = int(len(unique) * TRAIN_SHARE), int(len(unique) * (TRAIN_SHARE + VALIDATION_SHARE))
    # A small simulated cohort can leave a holdout with only one outcome. Redraw the
    # company partition using label coverage before fitting or measuring any model.
    attempts = 16 if synthetic_labels is not None else 1
    for _ in range(attempts):
        rng.shuffle(unique)
        parts = [set(unique[:a]), set(unique[a:b]), set(unique[b:])]
        indices = [[i for i, key in enumerate(groups) if key in part] for part in parts]
        if synthetic_labels is None or all({synthetic_labels[i] for i in part} == {0, 1} for part in indices):
            break
    if dates is not None:
        if any(day is None for day in dates):
            raise ValueError("Observed rows need observation dates.")
        unique_dates = sorted(set(dates))
        if len(unique_dates) < 3:
            raise ValueError("Observed evaluation requires at least three observation dates.")
        first = min(len(unique_dates) - 3, max(0, int(len(unique_dates) * TRAIN_SHARE) - 1))
        second = min(len(unique_dates) - 2, max(first + 1, int(len(unique_dates) * (TRAIN_SHARE + VALIDATION_SHARE)) - 1))
        old, recent = unique_dates[first], unique_dates[second]
        indices = [[i for i in indices[0] if dates[i] <= old],
                   [i for i in indices[1] if old < dates[i] <= recent],
                   [i for i in indices[2] if dates[i] > recent]]
    return indices


def _metrics(y, p, threshold):
    import numpy as np
    from sklearn.metrics import average_precision_score, brier_score_loss, f1_score, precision_score, recall_score, roc_auc_score
    labels = np.asarray(p) >= threshold
    return {"auc": round(float(roc_auc_score(y, p)), 4), "f1": round(float(f1_score(y, labels, zero_division=0)), 4),
            "precision": round(float(precision_score(y, labels, zero_division=0)), 4),
            "recall": round(float(recall_score(y, labels, zero_division=0)), 4),
            "brier": round(float(brier_score_loss(y, p)), 4),
            "average_precision": round(float(average_precision_score(y, p)), 4),
            "ece": round(expected_calibration_error(y, p), 4)}


def expected_calibration_error(y, p, bins: int = CALIBRATION_BINS) -> float:
    """Average |predicted - observed| non-renewal share over equal-width probability bins, weighted by bin size."""
    import numpy as np
    y, p = np.asarray(y, dtype=float), np.asarray(p, dtype=float)
    index = np.minimum((p * bins).astype(int), bins - 1)
    return float(sum(abs(y[index == b].mean() - p[index == b].mean()) * (index == b).mean()
                     for b in range(bins) if (index == b).any()))


def _calibration(model, X, y, groups):
    """Platt scaling fitted on out-of-fold predictions of the training companies, or None when it cannot be fitted."""
    import numpy as np
    from sklearn.base import clone
    from sklearn.linear_model import LogisticRegression
    from sklearn.model_selection import GroupKFold
    folds = min(CALIBRATION_FOLDS, len(set(groups)))
    if folds < 2:
        return None
    oof = np.zeros(len(y))
    for fit_i, held_i in GroupKFold(n_splits=folds).split(X, y, groups):
        if len(set(y[fit_i])) < 2:
            return None
        fold = clone(model).fit(X[fit_i], y[fit_i])
        oof[held_i] = fold.predict_proba(X[held_i])[:, list(fold.classes_).index(1)]
    if len(set(y)) < 2:
        return None
    scaler = LogisticRegression(C=1e6, max_iter=1000).fit(np.asarray([[logit(p)] for p in oof]), y)
    a, b = float(scaler.coef_[0][0]), float(scaler.intercept_[0])
    # A non-increasing map would reverse the ranking; serve the uncalibrated model instead.
    return {"method": "sigmoid", "a": a, "b": b} if a > 0 else None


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


def choose_threshold(curve, parameters):
    eligible = [point for point in curve if point["precision"] >= parameters.target_precision
                and point["recall"] >= parameters.minimum_recall
                and 0 < point["flagged_share"] <= parameters.maximum_flagged_share]
    if eligible:
        return max(eligible, key=lambda p: (p["recall"], p["precision"], -p["flagged_share"], p["threshold"])), True
    # Keep a preview, but explicitly fail activation when no threshold meets the care targets. The care capacity (the
    # largest share of members staff can follow up) still bounds the preview: the best F1 among thresholds within it.
    within = [point for point in curve if 0 < point["flagged_share"] <= parameters.maximum_flagged_share] or curve
    return max(within, key=lambda p: (p["f1"], p["precision"], -p["flagged_share"], p["threshold"])), False


def _export(name, model, calibration=None):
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
    artifact = {"format": FORMAT, "feature_version": FEATURE_VERSION, "feature_names": list(FEATURE_NAMES),
                "kind": name, "model": body}
    if calibration is not None:
        artifact["calibration"] = calibration
    return validate_artifact(artifact)


def train(rows: list[LabeledObservation], *, synthetic: bool, seed: int | None = None,
          parameters: TrainingParameters | None = None, temporal: bool = False) -> TrainingResult:
    import numpy as np
    from sklearn.ensemble import RandomForestClassifier
    from sklearn.linear_model import LogisticRegression
    from sklearn.metrics import roc_auc_score
    from sklearn.pipeline import Pipeline
    from sklearn.preprocessing import StandardScaler

    parameters = parameters or TrainingParameters(**({"seed": seed} if seed is not None else {}))
    samples = [(row.company_key, vector(row.observation, association=row.association), row.non_renewal, row.observed_on)
               for row in rows]
    samples = [s for s in samples if s[1] is not None]
    labels = [s[2] for s in samples]
    if (len(samples) < MIN_ROWS or len({s[0] for s in samples}) < MIN_COMPANIES
            or min(labels.count(0), labels.count(1)) < MIN_PER_CLASS):
        raise ValueError("Not enough labelled companies of both outcomes to train and evaluate.")
    X = np.asarray([s[1] for s in samples], dtype=float)
    y = np.asarray(labels, dtype=int)
    train_i, validation_i, test_i = _split([s[0] for s in samples], parameters.seed,
        [s[3] for s in samples] if temporal else None, synthetic_labels=labels if synthetic and not temporal else None)
    used = train_i + validation_i + test_i
    positive_used = int(y[used].sum())
    if (len(used) < MIN_ROWS or len({samples[i][0] for i in used}) < MIN_COMPANIES
            or min(positive_used, len(used) - positive_used) < MIN_PER_CLASS):
        raise ValueError("Not enough independent rows remain after the temporal split.")
    for part in (train_i, validation_i, test_i):
        if set(y[part]) != {0, 1}:
            raise ValueError("Each held-out group needs both outcomes.")
    candidates = {
        "logistic_regression": Pipeline([("scale", StandardScaler()), ("model", LogisticRegression(
            C=parameters.lr_c, max_iter=2000, class_weight="balanced", random_state=parameters.seed))]),
        "random_forest": RandomForestClassifier(n_estimators=parameters.rf_trees, max_depth=parameters.rf_max_depth,
            min_samples_leaf=parameters.rf_min_samples_leaf, class_weight="balanced", n_jobs=1, random_state=parameters.seed),
    }
    validation_p, calibrations = {}, {}
    train_groups = [samples[i][0] for i in train_i]
    for name, model in candidates.items():
        calibrations[name] = _calibration(model, X[train_i], y[train_i], train_groups)
        model.fit(X[train_i], y[train_i])
        scaled = {"calibration": calibrations[name]} if calibrations[name] else {}
        validation_p[name] = np.asarray([calibrate(scaled, p) for p in
                                         model.predict_proba(X[validation_i])[:, list(model.classes_).index(1)]])
    selected = max(candidates, key=lambda name: roc_auc_score(y[validation_i], validation_p[name]))
    curve = _curve(y[validation_i], validation_p[selected])
    point, targets_met = choose_threshold(curve, parameters)
    threshold = point["threshold"]
    artifacts, metrics = {}, {}
    for name, model in candidates.items():
        artifact = _export(name, model, calibrations[name])
        expected = np.asarray([calibrate(artifact, p) for p in model.predict_proba(X[test_i])[:, list(model.classes_).index(1)]])
        actual = np.asarray([probability(artifact, tuple(row)) for row in X[test_i]])
        if float(np.max(np.abs(expected - actual))) > 1e-9:
            raise ValueError("JSON inference differs from the fitted model.")
        artifacts[name] = artifact
        metrics[name] = {"validation": _metrics(y[validation_i], validation_p[name], threshold),
                         "test": _metrics(y[test_i], expected, threshold)}
    from sklearn.dummy import DummyClassifier
    baseline = DummyClassifier(strategy="prior").fit(X[train_i], y[train_i])
    metrics["baseline"] = {name: _metrics(y[index], baseline.predict_proba(X[index])[:, 1], threshold)
                           for name, index in (("validation", validation_i), ("test", test_i))}
    metrics["quality"] = {"validation": {"protocol": 3, "temporal_split": int(temporal), "targets_met": int(targets_met),
                                         "calibrated": int(calibrations[selected] is not None)}}
    metrics["data"] = {name: {"rows": len(index), "companies": len({samples[i][0] for i in index}),
        "non_renewals": int(y[index].sum())} for name, index in (("train", train_i), ("validation", validation_i), ("test", test_i))}
    version = "renewal-" + datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ") + "-" + uuid.uuid4().hex[:6]
    return TrainingResult(version, selected, threshold, artifacts, metrics, len(used), int(y[used].sum()), synthetic,
                          curve, {**asdict(parameters), "input_rows": len(samples)})
