import csv
from datetime import datetime, timedelta, timezone
import json
from types import SimpleNamespace

import pytest

from app.services.engagement_features import FEATURE_NAMES, FEATURE_VERSION, SIGNALS
from app.services.engagement_ml import predict, validate_artifact
from app.services.engagement_renewal_labels import RENEWAL_TARGET, load_renewal_rows, renewal_label

NOW = datetime(2025, 10, 1, tzinfo=timezone.utc)


def row():
    ends = NOW - timedelta(days=10)
    return dict(company_key='company-test', window_end=(ends - timedelta(days=15)).isoformat(), term_ends_at=ends.isoformat(),
        label_observed_at=NOW.isoformat(), next_term_paid_at='', next_term_starts_at='', next_term_ends_at='', synthetic='true',
        **{code: '1' for code in SIGNALS}, **{code + '_available': 'true' for code in SIGNALS})


def test_label_is_verified_on_time_renewal_not_future_activity_or_order_creation():
    example = row()
    assert renewal_label(example, now=NOW) == 1
    ends = datetime.fromisoformat(example['term_ends_at'])
    example.update(next_term_paid_at=(ends - timedelta(days=1)).isoformat(), next_term_starts_at=ends.isoformat(), next_term_ends_at=(ends + timedelta(days=30)).isoformat())
    assert renewal_label(example, now=NOW) == 0
    example['next_term_paid_at'] = (ends + timedelta(days=1)).isoformat()
    assert renewal_label(example, now=NOW) == 1
    example['next_term_paid_at'] = (ends - timedelta(days=20)).isoformat()
    assert renewal_label(example, now=NOW) is None  # Already paid at cutoff: no prediction is needed.


def test_unobserved_and_incomplete_labels_are_rejected():
    example = row()
    example['term_ends_at'] = (NOW + timedelta(days=1)).isoformat()
    with pytest.raises(ValueError):
        renewal_label(example, now=NOW)
    example = row()
    example['next_term_paid_at'] = (NOW - timedelta(days=11)).isoformat()
    with pytest.raises(ValueError):
        renewal_label(example, now=NOW)


def test_renewal_prediction_requires_a_due_unpaid_term_and_explicit_target(tmp_path):
    artifact = dict(format='bizconnect-engagement-json-v1', feature_version=FEATURE_VERSION, feature_names=list(FEATURE_NAMES),
        model_version='engagement-ml-renewal-test', label_horizon_days=30, synthetic_only=False, prediction_target=RENEWAL_TARGET,
        model=dict(kind='logistic_regression', coefficients=[0.] * 10, intercept=0., mean=[0.] * 10, scale=[1.] * 10))
    path = tmp_path / 'model.json'
    path.write_text(json.dumps(artifact), encoding='utf-8')
    signals = [SimpleNamespace(code=SIGNALS[1], value=1, available=True)]
    eligible = dict(window_end=NOW, membership_ends_at=NOW + timedelta(days=10))
    assert predict(signals, path=path, **eligible).probability == .5
    for extra in ({}, {**eligible, 'membership_already_renewed': True}, {**eligible, 'membership_ends_at': NOW + timedelta(days=31)}, {**eligible, 'membership_ends_at': NOW - timedelta(seconds=1)}):
        result = predict(signals, path=path, **extra)
        assert (result.probability, result.status) == (None, 'RULES_ONLY')
    with pytest.raises(ValueError):
        validate_artifact({**artifact, 'prediction_target': None})
    with pytest.raises(ValueError):
        validate_artifact({**artifact, 'model_version': 'engagement-ml-legacy'})


def test_loader_refuses_duplicate_company_windows_instead_of_weighting_them_twice(tmp_path):
    path = tmp_path / 'renewals.csv'
    example = row()
    with path.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(example))
        writer.writeheader()
        writer.writerows([example, example])
    with pytest.raises(ValueError, match='Duplicate'):
        load_renewal_rows(path)
