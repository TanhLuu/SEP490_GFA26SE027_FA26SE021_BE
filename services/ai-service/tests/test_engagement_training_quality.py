from datetime import date, timedelta

import pytest

from app.features.engagement.renewal_dataset import read_csv_text
from app.features.engagement.renewal_training import TrainingParameters, _split, choose_threshold, train
from app.features.engagement.renewal_features import MemberObservation
from app.features.engagement.synthetic_cohort import LabeledObservation


def test_threshold_targets_prevent_flagging_everyone_and_ties_do_not_default_to_twenty_percent():
    curve = [
        dict(threshold=0.2, precision=0.4, recall=0.98, flagged_share=0.99, f1=0.57),
        dict(threshold=0.5, precision=0.8, recall=0.6, flagged_share=0.25, f1=0.69),
        dict(threshold=0.6, precision=0.8, recall=0.6, flagged_share=0.25, f1=0.69),
    ]
    point, met = choose_threshold(curve, TrainingParameters())
    assert met and point["threshold"] == 0.6
    _, met = choose_threshold(curve[:1], TrainingParameters())
    assert not met


def test_temporal_groups_share_neither_company_nor_observation_time():
    days = [date(2025, 1, 1) + timedelta(days=30 * i) for i in range(6)]
    groups = [str(company) for company in range(100) for _ in days]
    dates = days * 100
    train, validation, test = _split(groups, 7, dates)
    assert set(groups[i] for i in train).isdisjoint(groups[i] for i in validation + test)
    assert set(groups[i] for i in validation).isdisjoint(groups[i] for i in test)
    assert max(dates[i] for i in train) < min(dates[i] for i in validation)
    assert max(dates[i] for i in validation) < min(dates[i] for i in test)


def test_observed_source_requires_owner_outcomes():
    header = "company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,previous_total,days_to_term_end,non_renewal"
    with pytest.raises(ValueError, match="provenance"):
        read_csv_text(header + "\nc,1,0,0,0,3,30,1")
    text = header + ",observed_on,outcome_source\nc,1,0,0,0,3,30,1,2026-01-01,DEMO"
    with pytest.raises(ValueError, match="Unverified"):
        read_csv_text(text)
    [row] = read_csv_text(text.replace(",DEMO", ",PAID_MEMBERSHIP_TERMS_V1"))
    assert row.observed_on == date(2026, 1, 1)


def test_minimum_outcomes_are_checked_again_after_the_time_filter():
    keys = [str(company) for company in range(100) for _ in range(3)]
    dates = [date(2025, 1, 1) + timedelta(days=30 * period) for _ in range(100) for period in range(3)]
    parts = _split(keys, 7, dates)
    used = set(sum(parts, []))
    positive = {part[0] for part in parts} | set([i for i in range(len(keys)) if i not in used][:9])
    rows = [LabeledObservation(key, MemberObservation(1, 1, 1, 1, 4, 30), int(i in positive), dates[i])
            for i, key in enumerate(keys)]
    # The input has 12 positive outcomes, but only 3 survive the independent time windows.
    with pytest.raises(ValueError, match="Not enough independent rows"):
        train(rows, synthetic=False, temporal=True, parameters=TrainingParameters(seed=7))


