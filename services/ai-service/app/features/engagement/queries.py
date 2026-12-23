from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class ListEngagementModelsQuery:
    """Latest 50 trained classifiers and the active one, newest first."""
