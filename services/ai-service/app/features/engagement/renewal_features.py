"""Member features for the non-renewal classifier. Counts only; no identity, text or future labels in X."""
import math
from dataclasses import dataclass

FEATURE_VERSION = "member-renewal-v1"
ACTIVITY_FEATURES = ("events_attended", "community_participations", "b2b_posts_published", "b2b_connections_made")
FEATURE_NAMES = ACTIVITY_FEATURES + ("activity_change", "months_to_term_end")
# A membership without a known end date is treated as a full year away from renewal.
NO_TERM_END_MONTHS = 12.0
MAX_COUNT = 1_000_000


@dataclass(frozen=True, slots=True)
class MemberObservation:
    """Thirty-day counts (None = the member had no opportunity), the previous thirty days' total and days to term end."""
    events_attended: int | None
    community_participations: int | None
    b2b_posts_published: int | None
    b2b_connections_made: int | None
    previous_total: int
    days_to_term_end: int | None

    def activity(self, name: str) -> int | None:
        return getattr(self, name)


def _count(value) -> int:
    if isinstance(value, bool) or not isinstance(value, int) or not 0 <= value <= MAX_COUNT:
        raise ValueError("Invalid activity count.")
    return value


def vector(observation: MemberObservation) -> tuple[float, ...] | None:
    """Model input, or None when no activity applied to the member (nothing to learn from)."""
    applicable = [name for name in ACTIVITY_FEATURES if observation.activity(name) is not None]
    if not applicable:
        return None
    counts = [_count(observation.activity(name)) if name in applicable else 0 for name in ACTIVITY_FEATURES]
    previous = _count(observation.previous_total)
    days = observation.days_to_term_end
    if days is not None and (isinstance(days, bool) or not isinstance(days, int) or not 0 <= days <= 3650):
        raise ValueError("Invalid term end.")
    months = NO_TERM_END_MONTHS if days is None else min(days, 365) / 30.0
    change = math.log1p(sum(counts)) - math.log1p(previous)
    return tuple(math.log1p(value) for value in counts) + (change, months)
