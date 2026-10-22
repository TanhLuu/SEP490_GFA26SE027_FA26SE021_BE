"""Stable, opportunity-aware engagement features. No identity or future labels in X."""
import math

FEATURE_VERSION='engagement-counts-30d-v1'
SIGNALS=('OWNER_SIGNED_IN','EVENTS_ATTENDED','COMMUNITY_PARTICIPATIONS','B2B_POSTS_PUBLISHED','B2B_CONNECTIONS_MADE')
FEATURE_NAMES=tuple(name for code in SIGNALS for name in (code+'_LOG_COUNT',code+'_AVAILABLE'))


def features(signals):
    by_code={s.code:s for s in signals}
    if len(by_code)!=len(signals) or set(by_code)-set(SIGNALS):raise ValueError('Unexpected engagement signal.')
    values=[];meaningful=False
    for code in SIGNALS:
        signal=by_code.get(code)
        available=signal is not None and signal.available
        value=float(signal.value) if available else 0.
        if not math.isfinite(value) or not 0<=value<=1_000_000:raise ValueError('Invalid activity count.')
        meaningful|=available and code!='OWNER_SIGNED_IN'
        values.extend((math.log1p(value),float(available)))
    return tuple(values) if meaningful else None
