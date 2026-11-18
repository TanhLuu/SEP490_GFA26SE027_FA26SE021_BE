"""Observed renewal labels, separate from activity drop-off. Never infer payment from an order's creation time."""
import csv
from datetime import datetime, timedelta, timezone
from pathlib import Path
from types import SimpleNamespace

from app.features.engagement.engagement_features import SIGNALS, features

RENEWAL_TARGET = 'NON_RENEWAL_BY_TERM_END'
RENEWAL_MODEL_PREFIX = 'engagement-ml-renewal-'


def utc_time(value):
    result = datetime.fromisoformat(value)
    if result.utcoffset() != timedelta(0):
        raise ValueError('UTC timestamps required.')
    return result


def eligible_for_renewal_prediction(window_end, membership_ends_at, already_renewed):
    return (isinstance(window_end, datetime) and isinstance(membership_ends_at, datetime)
            and isinstance(already_renewed, bool) and not already_renewed
            and window_end.utcoffset() == timedelta(0) and membership_ends_at.utcoffset() == timedelta(0)
            and window_end < membership_ends_at <= window_end + timedelta(days=30))


def renewal_label(row, *, now=None):
    """1 = no fully paid, contiguous next term by the current term's end.

    Rows with already-paid renewal at the observation cutoff need no prediction
    and are excluded. Payment timestamps must come from verified Billing facts.
    A late renewal is a missed deadline, not evidence that the member left forever.
    """
    now = now or datetime.now(timezone.utc)
    cutoff = utc_time(row['window_end'])
    ends = utc_time(row['term_ends_at'])
    observed = utc_time(row['label_observed_at'])
    if not eligible_for_renewal_prediction(cutoff, ends, False) or not ends <= observed <= now:
        raise ValueError('Renewal outcome is outside the fully observed eligibility window.')
    payment = [row.get(field, '') for field in ('next_term_paid_at', 'next_term_starts_at', 'next_term_ends_at')]
    if not any(payment):
        return 1
    if not all(payment):
        raise ValueError('Incomplete paid renewal evidence.')
    paid_at, starts_at, next_ends = map(utc_time, payment)
    if paid_at > observed or next_ends <= starts_at:
        raise ValueError('Unobserved or invalid payment evidence.')
    renewed = starts_at == ends and next_ends > ends and paid_at <= ends
    if renewed and paid_at <= cutoff:
        return None
    return int(not renewed)


def load_renewal_rows(path):
    vectors, labels, groups, synthetic = [], [], [], []
    seen = set()
    with Path(path).open(encoding='utf-8-sig', newline='') as source:
        for row in csv.DictReader(source):
            label = renewal_label(row)
            if label is None:
                continue
            if not row['company_key'] or row['synthetic'] not in {'true', 'false'}:
                raise ValueError('Missing cohort provenance.')
            identity = (row['company_key'], utc_time(row['window_end']))
            if identity in seen:
                raise ValueError('Duplicate company observation window.')
            seen.add(identity)
            if any(row[code + '_available'] not in {'true', 'false'} for code in SIGNALS):
                raise ValueError('Invalid opportunity availability.')
            signals = [SimpleNamespace(code=code, value=int(row[code]), available=row[code + '_available'] == 'true') for code in SIGNALS]
            vector = features(signals)
            if vector is None:
                continue
            vectors.append(vector)
            labels.append(label)
            groups.append(row['company_key'])
            synthetic.append(row['synthetic'] == 'true')
    from app.features.engagement.renewal_training import MIN_COMPANIES, MIN_PER_CLASS, MIN_ROWS
    if len(vectors) < MIN_ROWS or len(set(groups)) < MIN_COMPANIES or min(labels.count(0), labels.count(1)) < MIN_PER_CLASS:
        raise ValueError('Insufficient observed renewal cohorts.')
    if any(synthetic) and not all(synthetic):
        raise ValueError('Synthetic and observed cohorts must be evaluated separately.')
    return vectors, labels, groups, all(synthetic)
