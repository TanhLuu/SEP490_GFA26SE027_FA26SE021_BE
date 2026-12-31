from datetime import timedelta
from itertools import groupby

import pytest

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, vector
from training.engagement import dataset, simulate
from training.engagement.renewal_training import _split
from training.engagement.train import CSV_FILE


@pytest.fixture(scope="module")
def rows():
    records, source = dataset.read(CSV_FILE)
    assert source == "SYNTHETIC"
    return records


def test_bundled_csv_is_exactly_what_the_simulation_writes(tmp_path):
    path = tmp_path / "rows.csv"
    simulate.write(path, simulate.simulate())
    assert path.read_text(encoding="utf-8") == CSV_FILE.read_text(encoding="utf-8")


def test_bundled_csv_only_has_terms_that_already_ended(rows):
    terms = {}
    for row in rows:
        terms.setdefault(row.company_key, []).append(row)
        assert simulate.FIRST_DAY < row.observed_on
        assert row.observed_on + timedelta(days=row.observation.days_to_term_end) <= simulate.LAST_DAY
    assert len(rows) == simulate.ROWS == 20_000
    assert all(len({row.observed_on for row in records}) == len(records) <= simulate.MAX_TERMS for records in terms.values())
    # Most companies that leave never come back.
    left = [records[i + 1:] for records in terms.values() for i, row in enumerate(records) if row.non_renewal]
    assert sum(not later for later in left) / len(left) > 0.7


def test_bundled_csv_covers_every_kind_of_member(rows):
    def share(chosen):
        return sum(chosen(row.observation) for row in rows) / len(rows)

    def total(o):
        return sum(o.activity(name) or 0 for name in ACTIVITY_FEATURES)

    assert 0.3 < sum(row.non_renewal for row in rows) / len(rows) < 0.4
    assert share(lambda o: o.days_to_term_end > 90) > 0.25
    assert share(lambda o: o.previous_total >= 4 and total(o) <= o.previous_total / 2) > 0.12
    assert share(lambda o: total(o) >= 4 and total(o) >= 2 * o.previous_total) > 0.12
    assert share(lambda o: sum(o.activity(name) is not None for name in ACTIVITY_FEATURES) <= 2) > 0.08
    assert share(lambda o: total(o) == 0) > 0.08
    assert share(lambda o: o.older_total is None) > 0.2


@pytest.mark.parametrize("change", [("0,SYNTHETIC", "2,SYNTHETIC"), ("0,SYNTHETIC", "0,CSV"), ("0,SYNTHETIC", "0,OBSERVED"),
                                    ("synthetic-00000,20", "synthetic-00000,x"), (",previous_total", ",older")])
def test_malformed_or_mixed_files_stop_the_training(tmp_path, change):
    path = tmp_path / "rows.csv"
    text = "\n".join(CSV_FILE.read_text(encoding="utf-8").splitlines()[:6])
    assert change[0] in text
    path.write_text(text.replace(*change, 1), encoding="utf-8")

    with pytest.raises(ValueError):
        dataset.read(path)


def test_current_and_previous_windows_respect_membership_coverage(rows):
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


def test_csv_keeps_both_labels_in_company_disjoint_splits(rows):
    groups = [row.company_key for row in rows]
    labels = [row.non_renewal for row in rows]
    parts = _split(groups, 246, synthetic_labels=labels)

    assert parts == _split(groups, 246, synthetic_labels=labels)
    assert sorted(index for part in parts for index in part) == list(range(len(rows)))
    assert all({labels[index] for index in part} == {0, 1} for part in parts)
    companies = [{groups[index] for index in part} for part in parts]
    assert sum(len(part) for part in companies) == len(set(groups))
