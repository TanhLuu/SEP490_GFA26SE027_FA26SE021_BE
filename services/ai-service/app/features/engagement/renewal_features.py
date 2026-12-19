"""Member features for the non-renewal classifier. Counts only; no identity, text or future labels in X.

v1: the four thirty-day counts, the change against the previous thirty days and the months to the term end.
v2 compares the member with its own association instead of a fixed standard. Associations differ in how much their
members take part: a member is a concern when it takes part much less than its peers, not because its association is a
quiet one. The features are how far the member is from the association's average member (share of the events and of
the surveys/votes open to it, B2B posts and connections, total activity), the change against its own previous thirty
days and the months to the term end. Raw counts are left out: with them, a whole quiet association was flagged.
Without the association's averages the comparison is neutral (an average member).
A model keeps the feature version it was trained with.
"""
import math
from dataclasses import dataclass

FEATURE_VERSION_V1 = "member-renewal-v1"
FEATURE_VERSION = "member-renewal-v2"
ACTIVITY_FEATURES = ("events_attended", "community_participations", "b2b_posts_published", "b2b_connections_made")
# Activities whose opportunities the owner service counts (events open to members, surveys/votes the member may answer).
# v2 features explained as an activity of the member (the reason names the activity, with the association's average).
SHARE_FEATURES = {"events_vs_association": "events_attended", "community_vs_association": "community_participations"}
B2B_FEATURES = ("b2b_posts_published", "b2b_connections_made")
FEATURE_NAMES_V1 = ACTIVITY_FEATURES + ("activity_change", "months_to_term_end")
FEATURE_NAMES = ("events_vs_association", "community_vs_association", "b2b_vs_association", "activity_vs_association",
                 "activity_change", "months_to_term_end")
FEATURES = {FEATURE_VERSION_V1: FEATURE_NAMES_V1, FEATURE_VERSION: FEATURE_NAMES}
# A membership without a known end date is treated as a full year away from renewal.
NO_TERM_END_MONTHS = 12.0
MAX_COUNT = 1_000_000


@dataclass(frozen=True, slots=True)
class MemberObservation:
    """Thirty-day counts (None = the member had no opportunity), the previous thirty days' total and days to term end.

    events_offered / community_offered: how many events and surveys/votes were open to the member in the window
    (None = not reported, as in rows recorded before v2).
    """
    events_attended: int | None
    community_participations: int | None
    b2b_posts_published: int | None
    b2b_connections_made: int | None
    previous_total: int
    days_to_term_end: int | None
    events_offered: int | None = None
    community_offered: int | None = None

    def activity(self, name: str) -> int | None:
        return getattr(self, name)


@dataclass(frozen=True, slots=True)
class AssociationContext:
    """The association's average member over the same window: mean counts of the members with an applicable activity."""
    members: int
    events_attended: float
    events_offered: float
    community_participations: float
    community_offered: float
    b2b_activity: float
    total_activity: float

    def __post_init__(self):
        values = (self.events_attended, self.events_offered, self.community_participations, self.community_offered,
                  self.b2b_activity, self.total_activity)
        if (isinstance(self.members, bool) or not isinstance(self.members, int) or self.members < 1
                or not all(isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)
                           and 0 <= v <= MAX_COUNT for v in values)):
            raise ValueError("Invalid association context.")


def association_context(observations) -> AssociationContext | None:
    """Means over the members that had at least one applicable activity (the members the model scores)."""
    rows = [o for o in observations if any(o.activity(name) is not None for name in ACTIVITY_FEATURES)]
    if not rows:
        return None
    def mean(values):
        return sum(values) / len(rows)
    return AssociationContext(len(rows), mean(o.events_attended or 0 for o in rows), mean(o.events_offered or 0 for o in rows),
                              mean(o.community_participations or 0 for o in rows), mean(o.community_offered or 0 for o in rows),
                              mean(sum(o.activity(name) or 0 for name in B2B_FEATURES) for o in rows),
                              mean(sum(o.activity(name) or 0 for name in ACTIVITY_FEATURES) for o in rows))


def _count(value) -> int:
    if isinstance(value, bool) or not isinstance(value, int) or not 0 <= value <= MAX_COUNT:
        raise ValueError("Invalid activity count.")
    return value


def share(taken: int | None, offered: int | None) -> float:
    """Smoothed share (taken + 1) / (offered + 2): 0.5 when nothing was offered or the offer is unknown."""
    if offered is None or taken is None:
        return 0.5
    offered = _count(offered)
    return (min(_count(taken), offered) + 1) / (offered + 2)


def _relative(taken, offered, average_taken: float, average_offered: float) -> float:
    """Member's share minus the average member's share; 0 when either offer is unknown or nothing was offered."""
    if offered is None or taken is None or offered == 0 or average_offered <= 0:
        return 0.0
    average = (min(average_taken, average_offered) + 1) / (average_offered + 2)
    return share(taken, offered) - average


def vector(observation: MemberObservation, version: str = FEATURE_VERSION,
           association: AssociationContext | None = None) -> tuple[float, ...] | None:
    """Model input, or None when no activity applied to the member (nothing to learn from)."""
    if version not in FEATURES:
        raise ValueError("Unsupported feature version.")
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
    if version == FEATURE_VERSION_V1:
        return tuple(math.log1p(value) for value in counts) + (change, months)
    if association is None:
        return (0.0, 0.0, 0.0, 0.0, change, months)
    b2b = sum(count for name, count in zip(ACTIVITY_FEATURES, counts) if name in B2B_FEATURES)
    return (_relative(observation.events_attended, observation.events_offered, association.events_attended, association.events_offered),
            _relative(observation.community_participations, observation.community_offered,
                      association.community_participations, association.community_offered),
            math.log1p(b2b) - math.log1p(association.b2b_activity),
            math.log1p(sum(counts)) - math.log1p(association.total_activity),
            change, months)
