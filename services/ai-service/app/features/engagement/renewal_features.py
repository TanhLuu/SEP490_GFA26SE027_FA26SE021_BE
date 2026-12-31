"""Member features for the non-renewal classifier. Counts only; no identity, text or future labels in X."""
import math
from dataclasses import dataclass

FEATURE_VERSION = "member-renewal-v5"
ACTIVITY_FEATURES = ("events_attended", "community_participations", "b2b_posts_published", "b2b_connections_made")
FEATURE_NAMES = ACTIVITY_FEATURES + ("months_to_term_end", "event_rate", "community_rate", "applicable_channels",
                                     "long_change", "posts_available", "connections_available")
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
    event_opportunities: int | None = None
    community_opportunities: int | None = None
    older_total: int | None = None

    @property
    def can_score(self) -> bool:
        # Connections may be incoming. Zero on an available channel is still informative.
        return any(value is not None for value in (
            self.events_attended, self.community_participations, self.b2b_posts_published))

    def activity(self, name: str) -> int | None:
        return getattr(self, name)


def _count(value, maximum=MAX_COUNT) -> int:
    if isinstance(value, bool) or not isinstance(value, int) or not 0 <= value <= maximum:
        raise ValueError("Invalid activity count.")
    return value


def vector(observation: MemberObservation) -> tuple[float, ...] | None:
    """Model input, or None when no activity applied to the member (nothing to learn from)."""
    applicable = [name for name in ACTIVITY_FEATURES if observation.activity(name) is not None]
    if not applicable:
        return None
    counts = [_count(observation.activity(name)) if name in applicable else 0 for name in ACTIVITY_FEATURES]
    previous = _count(observation.previous_total, 4 * MAX_COUNT)
    days = observation.days_to_term_end
    if days is not None and (isinstance(days, bool) or not isinstance(days, int) or not 0 <= days <= 3650):
        raise ValueError("Invalid term end.")
    months = NO_TERM_END_MONTHS if days is None else min(days, 365) / 30.0
    older = observation.older_total
    # One direction: this window against the average of the two before it. A company that joined less than ninety days
    # ago was not a member in both: their zeros mean "not here yet", not "less active", so its direction stays neutral.
    long_change = 0.0
    if older is not None:
        long_change = math.log1p(sum(counts)) - math.log1p((previous + _count(older, 4 * MAX_COUNT)) / 2)
    base = tuple(math.log1p(value) for value in counts) + (months,)

    def rate(index, opportunities):
        if opportunities is None:
            # A missing denominator with a known count is different from no opportunity.
            # The training set includes masked examples at this neutral midpoint.
            return -1.0 if ACTIVITY_FEATURES[index] not in applicable else 0.5
        offered = _count(opportunities)
        if offered < counts[index]:
            raise ValueError("Participation exceeds available opportunities.")
        return counts[index] / offered if offered and ACTIVITY_FEATURES[index] in applicable else -1.0

    event_rate = rate(0, observation.event_opportunities)
    community_rate = rate(1, observation.community_opportunities)
    return base + (event_rate, community_rate, float(len(applicable)), long_change,
                   float(observation.b2b_posts_published is not None), float(observation.b2b_connections_made is not None))
