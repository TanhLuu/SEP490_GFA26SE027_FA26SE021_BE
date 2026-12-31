"""Train and validate logistic regression with company-disjoint holdouts."""
from dataclasses import asdict, dataclass, field, replace

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, FEATURE_NAMES, FEATURE_VERSION, vector
from app.features.engagement.renewal_model import FORMAT, probability, validate_artifact
from training.engagement.dataset import LabeledObservation

MIN_ROWS, MIN_COMPANIES, MIN_PER_CLASS = 100, 30, 10
THRESHOLD_GRID = tuple(round(0.05 + 0.01 * i, 2) for i in range(91))
# Company-disjoint split shares: train / validation (model + threshold choice) / test (reported once).
TRAIN_SHARE, VALIDATION_SHARE = 0.7, 0.15


@dataclass(frozen=True)
class TrainingParameters:
    """The defaults are the values of the shipped model."""
    seed: int = 20261108
    lr_c: float = 1.0
    target_precision: float = 0.65
    minimum_recall: float = 0.5
    maximum_flagged_share: float = 0.4

    def __post_init__(self):
        if not (1 <= self.seed <= 2**31 - 1 and 0.01 <= self.lr_c <= 100
                and all(0.05 <= value <= 0.95 for value in (self.target_precision, self.minimum_recall, self.maximum_flagged_share))):
            raise ValueError("Training parameter out of range.")


@dataclass(frozen=True)
class TrainingResult:
    threshold: float
    model_artifact: dict
    metrics: dict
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
            "average_precision": round(float(average_precision_score(y, p)), 4)}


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
        return max(eligible, key=lambda p: (p["f1"], p["precision"], p["recall"], -p["flagged_share"], p["threshold"])), True
    # Report the best point anyway; the quality gate refuses a model whose thresholds all miss the care targets.
    return max(curve, key=lambda p: (p["f1"], p["precision"], -p["flagged_share"], p["threshold"])), False


def _export(model):
    scaler, estimator = model.named_steps["scale"], model.named_steps["model"]
    coefficients, mean, scale = estimator.coef_[0].tolist(), scaler.mean_.tolist(), scaler.scale_.tolist()
    intercept = float(estimator.intercept_[0])
    # The same probabilities, but the direction is measured from "unchanged" instead of from the average member.
    # Otherwise a slightly falling activity could be shown as a reason that lowers the risk.
    direction = FEATURE_NAMES.index("long_change")
    intercept -= coefficients[direction] * mean[direction] / scale[direction]
    mean[direction] = 0.0
    body = {"coefficients": coefficients, "intercept": intercept, "mean": mean, "scale": scale}
    return validate_artifact({"format": FORMAT, "feature_version": FEATURE_VERSION,
                              "feature_names": list(FEATURE_NAMES), "model": body})


# Bits follow ACTIVITY_FEATURES. Neither an empty set nor connections alone can be scored.
CHANNEL_MASKS = tuple(mask for mask in range(1, 15) if mask != 8)


def _mask_channels(o, mask):
    changes = {code: None for i, code in enumerate(ACTIVITY_FEATURES) if not mask & (1 << i)}
    if changes:
        # The earlier totals still count the hidden channels. Comparing them with the rest would look like a decline.
        changes["older_total"] = None
    if not mask & 1:
        changes["event_opportunities"] = None
    if not mask & 2:
        changes["community_opportunities"] = None
    return replace(o, **changes)


def _scenario(observation, mode):
    if mode == "legacy":
        return replace(observation, event_opportunities=None, community_opportunities=None, older_total=None)
    if mode == "community":
        return _mask_channels(observation, 0b0011)
    if mode == "no_posts":
        return _mask_channels(observation, 0b1011)
    if mode == "b2b":
        return _mask_channels(observation, 0b1100)
    raise ValueError("Unknown activity scenario.")


SCENARIOS = ("legacy", "community", "no_posts", "b2b")


def _stress_validation(model, observations, labels):
    """Only validation companies. Missing channels are masked, never invented."""
    import numpy as np

    scenarios = {}
    for mode in SCENARIOS:
        pairs = []
        for observation, label in zip(observations, labels):
            sample = _scenario(observation, mode)
            if not sample.can_score:
                continue
            pairs.append((vector(sample), label))
        if pairs:
            x, y = zip(*pairs)
            scenarios[mode] = (np.asarray(y), model.predict_proba(x)[:, 1])

    # Compare like for like, holding everything else fixed. In every pair the second member is the better one.
    pairs = [pair for o in observations for pair in _better_members(o)]
    faults = 0
    if pairs:
        x = [vector(member) for pair in pairs for member in pair]
        p = model.predict_proba(np.asarray(x))[:, 1].reshape(-1, 2)
        faults = int((p[:, 1] > p[:, 0] + 1e-9).sum())
    return scenarios, faults


LIMITS = {"events_attended": "event_opportunities", "community_participations": "community_opportunities"}


def _better_members(o):
    """The same member taking part once more in one channel, or having done less before (rising instead of falling)."""
    for name in ACTIVITY_FEATURES:
        count, offered = o.activity(name), getattr(o, LIMITS[name]) if name in LIMITS else None
        if count is None or (offered is not None and count >= offered):
            if not count:
                continue
            count -= 1
        yield replace(o, **{name: count}), replace(o, **{name: count + 1})
    if o.older_total is not None:
        yield replace(o, previous_total=o.previous_total + 1), o
        yield replace(o, older_total=o.older_total + 1), o


def _stress_metrics(scenarios, threshold):
    metrics = {}
    for mode, (y, p) in scenarios.items():
        if min(sum(y == 1), sum(y == 0)) >= 10:
            metrics[mode + "_recall"] = float((p[y == 1] >= threshold).mean())
            metrics[mode + "_fpr"] = float((p[y == 0] >= threshold).mean())
    return metrics


def train(rows: list[LabeledObservation], *, synthetic: bool, seed: int | None = None,
          parameters: TrainingParameters | None = None, temporal: bool = False) -> TrainingResult:
    import numpy as np
    from sklearn.linear_model import LogisticRegression
    from sklearn.metrics import roc_auc_score
    from sklearn.pipeline import Pipeline
    from sklearn.preprocessing import StandardScaler

    parameters = parameters or TrainingParameters(**({"seed": seed} if seed is not None else {}))
    samples = [(row.company_key, vector(row.observation), row.non_renewal, row.observed_on, row.observation) for row in rows]
    samples = [s for s in samples if s[4].can_score]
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
    # Simulate legacy snapshots and missing permissions only in the training partition. Do not alter
    # observed records, validation/test inputs or company boundaries.
    if synthetic:
        rng = np.random.default_rng(parameters.seed)
        for idx in train_i:
            observation = samples[idx][4]
            chance = rng.random()
            if chance < 0.1:
                X[idx] = vector(_scenario(observation, "legacy"))
            elif chance < 0.55:
                # Cover every informative subset, without treating absent channels as inactivity.
                mask = int(rng.choice(CHANNEL_MASKS))
                masked = _mask_channels(observation, mask)
                if masked.can_score:
                    X[idx] = vector(masked)

    model = Pipeline([("scale", StandardScaler()), ("model", LogisticRegression(
        C=parameters.lr_c, max_iter=2000, random_state=parameters.seed))])
    # Only training companies participate in cross-validation. The chronological
    # validation and test sets remain untouched, including for observed data.
    from sklearn.model_selection import GroupKFold
    groups = [samples[i][0] for i in train_i]
    folds = list(GroupKFold(n_splits=min(5, len(set(groups)))).split(X[train_i], y[train_i], groups))
    scores = []
    for fit, check in folds:
        left, right = np.asarray(train_i)[fit], np.asarray(train_i)[check]
        if len(set(y[left])) < 2 or len(set(y[right])) < 2:
            continue
        model.fit(X[left], y[left])
        scores.append(roc_auc_score(y[right], model.predict_proba(X[right])[:, 1]))
    model.fit(X[train_i], y[train_i])
    validation_p = model.predict_proba(X[validation_i])[:, 1]
    curve = _curve(y[validation_i], validation_p)
    scenarios, faults = _stress_validation(model, [samples[i][4] for i in validation_i], y[validation_i])
    # Avoid near-total misses and excessive false alarms in supported subgroups.
    robust = []
    # Stress-test the false alarm cost at 10% non-renewal. This is a
    # reference population, never a claim about any particular association.
    positive = validation_p[y[validation_i] == 1]
    negative = validation_p[y[validation_i] == 0]
    for candidate in curve:
        cut = candidate["threshold"]
        checks = _stress_metrics(scenarios, cut)
        recall = (positive >= cut).mean()
        fpr = (negative >= cut).mean()
        if (checks and all(value >= parameters.minimum_recall / 2 if key.endswith("_recall") else value <= 0.4
                           for key, value in checks.items())
                and recall > 0 and fpr <= 0.25 and recall / (recall + 9 * fpr) >= 0.20):
            robust.append(candidate)
    point, targets_met = choose_threshold(robust or curve, parameters)
    if not targets_met:
        # Keep a useful preview even when no threshold passes all gates.
        point, targets_met = choose_threshold(curve, parameters)
    threshold = point["threshold"]
    artifact = _export(model)
    expected = model.predict_proba(X[test_i])[:, 1]
    actual = np.asarray([probability(artifact, tuple(row)) for row in X[test_i]])
    if float(np.max(np.abs(expected - actual))) > 1e-9:
        raise ValueError("JSON inference differs from the fitted model.")
    metrics = {
        "cross_validation": {"folds": len(scores), "auc": round(float(np.mean(scores)), 4) if scores else 0.0,
                             "auc_std": round(float(np.std(scores)), 4) if scores else 0.0},
        "validation": _metrics(y[validation_i], validation_p, threshold),
        "test": _metrics(y[test_i], expected, threshold),
    }
    from sklearn.dummy import DummyClassifier
    baseline = DummyClassifier(strategy="prior").fit(X[train_i], y[train_i])
    metrics["baseline"] = {name: _metrics(y[index], baseline.predict_proba(X[index])[:, 1], threshold)
                           for name, index in (("validation", validation_i), ("test", test_i))}
    # Recompute at the selected threshold, not the last candidate in the grid.
    recall = float((positive >= threshold).mean())
    fpr = float((negative >= threshold).mean())
    # With one non-renewal per nine renewals, expected TP:FP is recall:9*fpr.
    expected_flags = recall + 9 * fpr
    metrics["quality"] = {"validation": {
        "false_positive_rate": fpr,
        **({"precision_at_10pct": recall / expected_flags} if expected_flags else {}),
        "protocol": 3, "temporal_split": int(temporal), "targets_met": int(targets_met),
        "stress_passed": int(point in robust and faults == 0), "direction_faults": faults,
        **_stress_metrics(scenarios, threshold),
    }}
    metrics["data"] = {name: {"rows": len(index), "companies": len({samples[i][0] for i in index}),
        "non_renewals": int(y[index].sum())} for name, index in (("train", train_i), ("validation", validation_i), ("test", test_i))}
    return TrainingResult(threshold, artifact, metrics, len(used), int(y[used].sum()), synthetic,
                          curve, {**asdict(parameters), "input_rows": len(rows),
                                  "unscorable_rows": len(rows) - len(samples)})
