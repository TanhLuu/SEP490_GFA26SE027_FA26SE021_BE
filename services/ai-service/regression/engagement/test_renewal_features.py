from dataclasses import replace

import pytest

from app.features.engagement.renewal_features import FEATURE_NAMES, MemberObservation, vector
from training.engagement.train import eligible


def test_participation_rate_distinguishes_equal_counts():
    member = MemberObservation(2, 0, 0, 0, 1, 10, 2, 4, 5)
    other = replace(member, event_opportunities=20)
    assert vector(member)[5:8] == (1, 0, 4)
    assert vector(other)[5] == 0.1
    assert vector(member)[8] < 0
    assert vector(member)[:5] == vector(other)[:5]
    assert len(vector(member)) == len(FEATURE_NAMES)


def test_unknown_exposure_differs_from_no_participation():
    member = MemberObservation(None, 0, None, None, 0, None, 0, 2)
    assert vector(member)[5:] == (-1, 0, 1, 0, 0, 0)
    with pytest.raises(ValueError):
        vector(replace(member, community_participations=3))


def metrics(auc, folds=5, passed=1):
    return {
        "validation": {"auc": auc}, "cross_validation": {"auc": 0.75, "folds": folds},
        "data": {key: {"rows": 30, "companies": 20, "non_renewals": 10} for key in ("validation", "test")},
        "quality": {"validation": {"targets_met": passed, "stress_passed": 1}},
    }


@pytest.mark.parametrize("candidate", [{}, metrics(0.5), metrics(0.9, folds=2), metrics(0.8, passed=0)])
def test_weak_models_are_not_shipped(candidate):
    assert eligible(metrics(0.8)) and not eligible(candidate)


@pytest.mark.parametrize("part", ["validation", "test"])
@pytest.mark.parametrize("small", [{"rows": 29}, {"companies": 19}, {"non_renewals": 9}, {"non_renewals": 21}])
def test_small_holdout_is_not_shipped(part, small):
    candidate = metrics(0.9)
    candidate["data"][part].update(small)
    assert not eligible(candidate)


def test_unknown_denominator_is_neutral_only_for_an_applicable_activity():
    member = MemberObservation(0, 0, None, None, 0, 20)
    assert vector(member)[5] == 0.5
    assert vector(replace(member, event_opportunities=2))[5] == 0
    assert vector(replace(member, events_attended=None, event_opportunities=0))[5] == -1


@pytest.mark.parametrize("value", [0, None])
def test_nothing_is_shipped_without_stress_validation(value):
    candidate = metrics(0.9)
    candidate["quality"]["validation"]["stress_passed"] = value
    assert not eligible(candidate)


def test_features_distinguish_posting_rights():
    member = MemberObservation(0, 1, None, 0, 0, 2)
    assert vector(member)[9:] == (0, 1)
    assert vector(replace(member, b2b_posts_published=0))[9:] == (1, 1)


def test_scenario_validation_counts_members_judged_the_wrong_way_round():
    import numpy as np
    from training.engagement.renewal_training import _stress_validation, _stress_metrics

    class Reversed:
        def predict_proba(self, x):
            p = np.asarray(x)[:, 0] / 2
            return np.column_stack([1 - p, p])

    observations = [MemberObservation(1, 0, 0, 0, 0, 10, 3, 1)] * 20
    scenarios, faults = _stress_validation(Reversed(), observations, np.array([0, 1] * 10))
    assert faults == 20
    assert _stress_metrics(scenarios, 0.5)["community_recall"] == 0


@pytest.mark.parametrize("mask", range(16))
def test_all_channel_combinations_distinguish_zero_from_absence(mask):
    counts = [0 if mask & (1 << i) else None for i in range(4)]
    member = MemberObservation(*counts, previous_total=5, days_to_term_end=30)
    assert member.can_score == bool(mask & 7)
    from training.engagement.renewal_training import _mask_channels
    masked = _mask_channels(MemberObservation(0, 0, 0, 0, 5, 30, 2, 3), mask)
    assert masked == replace(member, event_opportunities=2 if mask & 1 else None,
                             community_opportunities=3 if mask & 2 else None)


def test_training_excludes_unscorable_rows_from_all_partitions():
    from training.engagement.renewal_training import train, TrainingParameters
    from training.engagement.dataset import read
    from training.engagement.train import CSV_FILE
    rows, _ = read(CSV_FILE)
    rows = rows[:500]
    extra = replace(rows[0], observation=MemberObservation(None, None, None, 8, 0, 7))
    result = train(rows + [extra] * 100, synthetic=True, parameters=TrainingParameters())
    checks = result.metrics["quality"]["validation"]
    recall = result.metrics["validation"]["recall"]
    assert 0 <= checks["false_positive_rate"] <= 1
    assert abs(checks["precision_at_10pct"] - recall / (recall + 9 * checks["false_positive_rate"])) < 0.001
    assert result.training_rows == sum(row.observation.can_score for row in rows)
    assert sum(part["rows"] for part in result.metrics["data"].values()) == result.training_rows


def test_direction_compares_with_both_earlier_windows_and_stays_neutral_for_new_companies():
    direction = FEATURE_NAMES.index("long_change")
    member = MemberObservation(1, 1, 1, 0, 3, 100, 3, 3, 3)
    assert vector(member)[direction] == 0
    assert vector(replace(member, previous_total=8))[direction] < 0 < vector(replace(member, older_total=0))[direction]
    # Joined less than ninety days ago: nothing is known about a direction.
    assert vector(replace(member, previous_total=8, older_total=None))[direction] == 0


def test_shipped_model_judges_activity_the_right_way_round():
    """More activity, or a rise instead of a fall, never raises the risk; the reasons say the same."""
    from app.features.engagement import trained_model
    from app.features.engagement.renewal_model import contributions
    model = trained_model.current()
    weights = dict(zip(FEATURE_NAMES, model.model_artifact["model"]["coefficients"]))
    assert all(weights[name] < 0 for name in (*FEATURE_NAMES[:4], "event_rate", "community_rate", "long_change"))
    assert model.metrics["quality"]["validation"]["direction_faults"] == 0
    steady = MemberObservation(1, 1, 1, 0, 3, 100, 3, 3, 3)
    direction = FEATURE_NAMES.index("long_change")
    push = lambda **changes: contributions(model.model_artifact, vector(replace(steady, **changes)))[direction]
    assert push(previous_total=9, older_total=9) > 0 == push() > push(previous_total=0, older_total=0)
