"""Simulate engagement snapshots and eventual renewal decisions for the training demo.

Each company keeps its interests and preferences across simulated membership terms. Engagement counts are sampled
from the available opportunities in two observation windows. Renewal decisions are sampled from latent engagement,
perceived value and budget pressure. A company that lapses has a gap in membership coverage before its next term.
"""
import calendar
import math
import random
from dataclasses import dataclass
from datetime import date, timedelta

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, MemberObservation

SYNTHETIC_COHORT_VERSION = 3
FIRST_SIMULATED_YEAR = date(2024, 1, 1)
WINDOW_OPPORTUNITIES = (8, 12, 18, 20)
OFFER_CHANCE = (0.45, 0.45, 0.36, 0.32)
PARTICIPATION_BIAS = (-0.8, -0.5, -1.6, -1.4)


@dataclass(frozen=True, slots=True)
class LabeledObservation:
    company_key: str
    observation: MemberObservation
    non_renewal: int
    observed_on: date | None = None


def _probability(log_odds: float) -> float:
    return 1 / (1 + math.exp(-log_odds))


def _activity_window(rng: random.Random, covered_days: int, engagement: float, primary: int,
                     channel_interest: tuple[float, ...], offers=None) -> dict[str, int | None]:
    counts = {}
    for index, name in enumerate(ACTIVITY_FEATURES):
        # The cohort represents members with at least one opportunity while enrolled.
        guaranteed = int(index == primary and covered_days > 0)
        offered = guaranteed + rng.binomialvariate(
            WINDOW_OPPORTUNITIES[index] - guaranteed, OFFER_CHANCE[index] * covered_days / 30)
        if offers is not None:
            offers.append(offered)
        participation = _probability(engagement + PARTICIPATION_BIAS[index] + channel_interest[index])
        counts[name] = rng.binomialvariate(offered, participation) if offered else None
    return counts


def _end_of_term(start: date, months: int) -> date:
    year, month = divmod(start.year * 12 + start.month - 1 + months, 12)
    month += 1
    return date(year, month, min(start.day, calendar.monthrange(year, month)[1]))


def generate(companies: int = 400, observations_per_company: int = 5, seed: int = 20261108) -> list[LabeledObservation]:
    if not 30 <= companies <= 100_000 or not 1 <= observations_per_company <= 24:
        raise ValueError("Unsupported cohort size.")
    rng = random.Random(seed)
    history_rng = random.Random(f"history-{seed}")
    rows = []
    for company in range(companies):
        perceived_value = rng.gauss(0, 1)
        baseline_engagement = rng.gauss(0.65 * perceived_value, 0.75)
        engagement = baseline_engagement
        primary = rng.randrange(len(ACTIVITY_FEATURES))
        channel_interest = tuple(rng.gauss(0, 0.5) for _ in ACTIVITY_FEATURES)
        months = 12 if rng.random() < 0.65 else 1
        term_start = FIRST_SIMULATED_YEAR + timedelta(days=rng.randrange(365))
        coverage_start = term_start
        for _ in range(observations_per_company):
            term_end = _end_of_term(term_start, months)
            duration = (term_end - term_start).days
            # Most observations are taken near expiry, with other points in the term represented too.
            latest = min(duration - 1, 45) if rng.random() < 0.8 else duration - 1
            days = rng.randint(0, latest)
            observed_on = term_end - timedelta(days=days)
            covered_days = (observed_on - coverage_start).days
            older = _activity_window(history_rng, min(30, max(0, covered_days - 60)), engagement, primary, channel_interest)
            previous = _activity_window(rng, min(30, max(0, covered_days - 30)), engagement, primary, channel_interest)
            trend = rng.gauss(0.25 * (baseline_engagement - engagement), 0.55)
            engagement += trend
            offers = []
            current = _activity_window(rng, min(30, covered_days), engagement, primary, channel_interest, offers)

            budget_pressure = rng.gauss(0, 0.85)
            log_odds = -1.1 - 1.45 * engagement - 0.45 * perceived_value - 0.55 * trend + budget_pressure
            non_renewal = int(rng.random() < _probability(log_odds))
            observation = MemberObservation(previous_total=sum(value or 0 for value in previous.values()),
                                            days_to_term_end=days, event_opportunities=offers[0],
                                            community_opportunities=offers[1],
                                            older_total=sum(v or 0 for v in older.values()) if covered_days >= 90 else None,
                                            **current)
            rows.append(LabeledObservation(f"synthetic-{company:05d}", observation, non_renewal, observed_on))
            term_start = term_end
            if non_renewal:
                term_start += timedelta(days=rng.randint(31, 120))
                coverage_start = term_start
    return rows
