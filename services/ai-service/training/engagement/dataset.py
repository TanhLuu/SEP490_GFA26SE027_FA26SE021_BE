"""The labelled CSV the member classifier learns from.

One row is one company observed before a membership term ended: thirty-day activity counts (empty = not applicable),
activity of the two previous periods, days left, and whether the company did not renew (non_renewal: 1 = left).
`source` says where the outcomes come from: SYNTHETIC (simulated) or OBSERVED (real ended terms). A file holds one
source only, and the trained model carries that label wherever its results are shown.
"""
import csv
from dataclasses import dataclass
from datetime import date
from pathlib import Path

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, MemberObservation

OPTIONAL_COUNTS = ACTIVITY_FEATURES + ("event_opportunities", "community_opportunities", "older_total", "days_to_term_end")
COLUMNS = ("company_key", "observed_on", *ACTIVITY_FEATURES, "event_opportunities", "community_opportunities",
           "previous_total", "older_total", "days_to_term_end", "non_renewal", "source")
SOURCES = ("SYNTHETIC", "OBSERVED")


@dataclass(frozen=True, slots=True)
class LabeledObservation:
    company_key: str
    observation: MemberObservation
    non_renewal: int
    observed_on: date | None = None


def read(path: Path) -> tuple[list[LabeledObservation], str]:
    """The rows and their single source. Any malformed row stops the training; nothing is skipped silently."""
    rows, sources = [], set()
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if missing := set(COLUMNS) - set(reader.fieldnames or ()):
            raise ValueError(f"Missing columns: {', '.join(sorted(missing))}.")
        for line in reader:
            try:
                if line["non_renewal"] not in {"0", "1"} or not line["company_key"] or line["source"] not in SOURCES:
                    raise ValueError("company_key, a 0/1 non_renewal and a known source are required.")
                observation = MemberObservation(previous_total=int(line["previous_total"]),
                                                **{name: int(line[name]) if line[name] else None for name in OPTIONAL_COUNTS})
                rows.append(LabeledObservation(line["company_key"], observation, int(line["non_renewal"]),
                                               date.fromisoformat(line["observed_on"])))
            except (TypeError, ValueError) as error:
                raise ValueError(f"Line {reader.line_num}: {error}") from None
            sources.add(line["source"])
    if len(sources) != 1:
        raise ValueError("A training file needs rows of exactly one source.")
    return rows, sources.pop()
