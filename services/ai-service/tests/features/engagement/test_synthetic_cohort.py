from datetime import timedelta
from itertools import groupby
from random import Random

from app.features.engagement import synthetic_cohort
from app.features.engagement.renewal_features import ACTIVITY_FEATURES, vector
from app.features.engagement.renewal_training import _split


def test_cohort_is_reproducible_for_the_same_seed():
    rows = synthetic_cohort.generate(50, 2, seed=26)

    assert rows == synthetic_cohort.generate(50, 2, seed=26)
    assert rows != synthetic_cohort.generate(50, 2, seed=27)
    assert len(rows) == 100
    assert len({row.company_key for row in rows}) == 50


def test_current_and_previous_windows_respect_membership_coverage():
    rows = synthetic_cohort.generate(80, 5, seed=26)
    by_channel = {name: set() for name in ACTIVITY_FEATURES}
    for row in rows:
        assert vector(row.observation) is not None
        for name in ACTIVITY_FEATURES:
            by_channel[name].add(row.observation.activity(name))
    assert all(None in counts and 0 in counts and any((value or 0) > 0 for value in counts)
               for counts in by_channel.values())
    for _, records in groupby(rows, key=lambda row: row.company_key):
        member = list(records)
        for previous, current in zip(member, member[1:]):
            end = previous.observed_on + timedelta(days=previous.observation.days_to_term_end)
            assert current.observed_on > end
            if previous.non_renewal:
                assert current.observed_on > end + timedelta(days=30)


def test_window_without_membership_has_no_activity_opportunities():
    counts, offered = synthetic_cohort._activity_window(Random(26), 0, 5.0, 0, (0.0,) * len(ACTIVITY_FEATURES))

    assert counts == dict.fromkeys(ACTIVITY_FEATURES)
    assert offered == dict.fromkeys(ACTIVITY_FEATURES, 0)


def test_renewal_outcome_is_independent_of_how_sampled_counts_are_reported(monkeypatch):
    rows = synthetic_cohort.generate(50, 2, seed=26)
    original = synthetic_cohort._activity_window

    def without_recorded_participation(*args):
        counts, offered = original(*args)
        return {name: None if count is None else 0 for name, count in counts.items()}, offered

    monkeypatch.setattr(synthetic_cohort, "_activity_window", without_recorded_participation)
    revised = synthetic_cohort.generate(50, 2, seed=26)

    assert any(a.observation != b.observation for a, b in zip(rows, revised))
    assert [(row.non_renewal, row.observed_on) for row in rows] == [
        (row.non_renewal, row.observed_on) for row in revised
    ]


def test_small_cohort_keeps_both_labels_in_company_disjoint_splits():
    rows = synthetic_cohort.generate(50, 2, seed=246)
    groups = [row.company_key for row in rows]
    labels = [row.non_renewal for row in rows]
    parts = _split(groups, 246, synthetic_labels=labels)

    assert parts == _split(groups, 246, synthetic_labels=labels)
    assert sorted(index for part in parts for index in part) == list(range(len(rows)))
    assert all({labels[index] for index in part} == {0, 1} for part in parts)
    companies = [{groups[index] for index in part} for part in parts]
    assert sum(len(part) for part in companies) == len(set(groups))


def test_most_associations_offer_a_few_activities_a_month_and_offers_are_recorded():
    rows = synthetic_cohort.generate(400, 3, seed=26)
    events = sorted(row.observation.events_offered for row in rows)
    surveys = sorted(row.observation.community_offered for row in rows)

    # Like the associations on BizConnect: a typical member is offered a few events and surveys a month, a few many more.
    assert events[len(events) // 2] <= 3 and surveys[len(surveys) // 2] <= 4
    assert events[-1] >= 6 and surveys[-1] >= 8
    for row in rows:
        o = row.observation
        assert (o.events_attended is None) == (o.events_offered == 0)
        assert o.events_attended is None or o.events_attended <= o.events_offered
        assert o.community_participations is None or o.community_participations <= o.community_offered
