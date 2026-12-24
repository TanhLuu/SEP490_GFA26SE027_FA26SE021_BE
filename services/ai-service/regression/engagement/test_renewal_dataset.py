from datetime import timedelta
from itertools import groupby

import pytest

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, vector
from training.engagement import dataset
from training.engagement.renewal_training import _split
from training.engagement.train import CSV_FILE


@pytest.fixture(scope="module")
def rows():
    records, source = dataset.read(CSV_FILE)
    assert source == "SYNTHETIC"
    return records


def test_bundled_csv_has_five_distinct_terms_per_company(rows):
    terms = {}
    for row in rows:
        terms.setdefault(row.company_key, set()).add(row.observed_on)
    assert len(rows) == 10_000
    assert len(terms) == 2_000
    assert all(len(dates) == 5 for dates in terms.values())


@pytest.mark.parametrize("change", [("0,SYNTHETIC", "2,SYNTHETIC"), ("0,SYNTHETIC", "0,CSV"), ("0,SYNTHETIC", "0,OBSERVED"),
                                    ("2024-", "x-"), (",previous_total", ",older")])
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
