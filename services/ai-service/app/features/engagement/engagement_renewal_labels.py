"""Observed renewal labels, separate from activity drop-off. Never infer payment from an order's creation time."""
from datetime import datetime, timedelta, timezone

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

