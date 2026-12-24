from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class GetEngagementModelQuery:
    """The member classifier shipped with the service."""
