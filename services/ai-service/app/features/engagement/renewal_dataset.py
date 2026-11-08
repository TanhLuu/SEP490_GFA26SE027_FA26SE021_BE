"""Observed renewal outcomes as CSV text (uploaded by an administrator or read by the training script).

Columns: company_key, events_attended, community_participations, b2b_posts_published, b2b_connections_made
(empty = not applicable), previous_total, days_to_term_end (empty = unknown) and non_renewal (1 = did not renew by
the end of the term, 0 = renewed). Each row is a company observed before its term ended.
"""
import csv
import io

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, MemberObservation
from app.features.engagement.synthetic_cohort import LabeledObservation

COLUMNS = ("company_key",) + ACTIVITY_FEATURES + ("previous_total", "days_to_term_end", "non_renewal")
MAX_ROWS = 50_000


def read_csv_text(text: str) -> list[LabeledObservation]:
    def count(value: str) -> int | None:
        value = value.strip()
        return None if value == "" else int(value)

    reader = csv.DictReader(io.StringIO(text.lstrip("﻿")))
    if reader.fieldnames is None or set(COLUMNS) - {name.strip() for name in reader.fieldnames}:
        raise ValueError("Missing CSV columns.")
    rows = []
    for row in reader:
        row = {key.strip(): (value or "") for key, value in row.items() if key}
        if row["non_renewal"].strip() not in {"0", "1"} or not row["company_key"].strip() or len(row["company_key"]) > 128:
            raise ValueError("Each row needs a company key and a 0/1 non_renewal outcome.")
        previous = count(row["previous_total"])
        if previous is None:
            raise ValueError("previous_total is required.")
        rows.append(LabeledObservation(row["company_key"].strip(), MemberObservation(
            previous_total=previous, days_to_term_end=count(row["days_to_term_end"]),
            **{name: count(row[name]) for name in ACTIVITY_FEATURES}), int(row["non_renewal"])))
        if len(rows) > MAX_ROWS:
            raise ValueError("Too many rows.")
    return rows
