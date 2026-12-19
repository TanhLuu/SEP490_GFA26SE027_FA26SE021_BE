"""Simulate engagement snapshots and eventual renewal decisions for the training demo.

Each company keeps its interests and preferences across simulated membership terms. Engagement counts are sampled
from the available opportunities in two observation windows. Renewal decisions are sampled from latent engagement,
perceived value and budget pressure. A company that lapses has a gap in membership coverage before its next term.

Version 3: each company belongs to an association with its own activity level and participation culture. Most associations offer a handful of
events, surveys and trade opportunities a month (as the associations using BizConnect do); a few are much busier. The
cohort of version 2 gave every member 8 to 20 opportunities a month, so a real member of a quiet association looked
inactive to the model whatever it did. Each observation also records how many events and surveys/votes were offered.
Observations are spread over the whole term (version 2 took 80% within 45 days of expiry), as members are evaluated
every day: a model trained near expiry only mistook "far from the term end" for a reason to leave.
An association's culture moves how much all its members take part, not whether they renew: members of a quiet
association renew for the value they see in it. Each row carries its association's average member, so a model learns
to judge a member against its peers.
"""
import calendar
import math
import random
from dataclasses import dataclass
from datetime import date, timedelta

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, AssociationContext, MemberObservation, association_context

SYNTHETIC_COHORT_VERSION = 3
FIRST_SIMULATED_YEAR = date(2024, 1, 1)
# Opportunities of the busiest association in thirty days; an association offers a share of them (its activity level).
WINDOW_OPPORTUNITIES = (8, 12, 18, 20)
OFFER_CHANCE = (0.45, 0.45, 0.36, 0.32)
PARTICIPATION_BIAS = (-0.8, -0.5, -1.6, -1.4)
# Share of associations that are busy (level 0.5-1); the others offer 5% to 35% of the busiest one's opportunities.
BUSY_ASSOCIATIONS = 0.2
NEAR_EXPIRY_SHARE = 0.5
# Members per simulated association on average, and the spread (log-odds) of participation cultures between associations.
MEMBERS_PER_ASSOCIATION = 15
CULTURE_SPREAD = 0.8


@dataclass(frozen=True, slots=True)
class LabeledObservation:
    company_key: str
    observation: MemberObservation
    non_renewal: int
    observed_on: date | None = None
    association: AssociationContext | None = None


def _probability(log_odds: float) -> float:
    return 1 / (1 + math.exp(-log_odds))


def association_level(rng: random.Random) -> float:
    return rng.uniform(0.5, 1.0) if rng.random() < BUSY_ASSOCIATIONS else rng.uniform(0.05, 0.35)


def _activity_window(rng: random.Random, covered_days: int, engagement: float, primary: int,
                     channel_interest: tuple[float, ...], level: float = 1.0) -> tuple[dict[str, int | None], dict[str, int]]:
    """Counts per activity (None = nothing offered) and how many opportunities were offered."""
    counts, offers = {}, {}
    for index, name in enumerate(ACTIVITY_FEATURES):
        # The cohort represents members with at least one opportunity while enrolled.
        guaranteed = int(index == primary and covered_days > 0)
        available = max(0, round(WINDOW_OPPORTUNITIES[index] * level) - guaranteed)
        offered = guaranteed + rng.binomialvariate(available, OFFER_CHANCE[index] * covered_days / 30)
        participation = _probability(engagement + PARTICIPATION_BIAS[index] + channel_interest[index])
        counts[name] = rng.binomialvariate(offered, participation) if offered else None
        offers[name] = offered
    return counts, offers


def _end_of_term(start: date, months: int) -> date:
    year, month = divmod(start.year * 12 + start.month - 1 + months, 12)
    month += 1
    return date(year, month, min(start.day, calendar.monthrange(year, month)[1]))


def generate(companies: int = 400, observations_per_company: int = 5, seed: int = 20261108) -> list[LabeledObservation]:
    if not 30 <= companies <= 100_000 or not 1 <= observations_per_company <= 24:
        raise ValueError("Unsupported cohort size.")
    rng = random.Random(seed)
    # (activity level, participation culture, relative size) of each association; sizes vary like real associations.
    associations = [(association_level(rng), rng.gauss(0, CULTURE_SPREAD), rng.lognormvariate(0, 0.8))
                    for _ in range(max(3, companies // MEMBERS_PER_ASSOCIATION))]
    rows, membership = [], []
    for company in range(companies):
        perceived_value = rng.gauss(0, 1)
        baseline_engagement = rng.gauss(0.65 * perceived_value, 0.75)
        engagement = baseline_engagement
        primary = rng.randrange(len(ACTIVITY_FEATURES))
        channel_interest = tuple(rng.gauss(0, 0.5) for _ in ACTIVITY_FEATURES)
        association = rng.choices(range(len(associations)), weights=[a[2] for a in associations])[0]
        level, culture, _ = associations[association]
        months = 12 if rng.random() < 0.65 else 1
        term_start = FIRST_SIMULATED_YEAR + timedelta(days=rng.randrange(365))
        coverage_start = term_start
        for _ in range(observations_per_company):
            term_end = _end_of_term(term_start, months)
            duration = (term_end - term_start).days
            # Members are evaluated every day of their term: half the observations fall in the last 45 days before expiry
            # (when renewal care matters most), half anywhere in the term.
            latest = min(duration - 1, 45) if rng.random() < NEAR_EXPIRY_SHARE else duration - 1
            days = rng.randint(0, latest)
            observed_on = term_end - timedelta(days=days)
            covered_days = (observed_on - coverage_start).days
            previous, _ = _activity_window(rng, min(30, max(0, covered_days - 30)), engagement + culture, primary,
                                           channel_interest, level)
            trend = rng.gauss(0.25 * (baseline_engagement - engagement), 0.55)
            engagement += trend
            current, offered = _activity_window(rng, min(30, covered_days), engagement + culture, primary, channel_interest, level)

            budget_pressure = rng.gauss(0, 0.85)
            log_odds = -1.1 - 1.45 * engagement - 0.45 * perceived_value - 0.55 * trend + budget_pressure
            non_renewal = int(rng.random() < _probability(log_odds))
            observation = MemberObservation(previous_total=sum(value or 0 for value in previous.values()),
                                            days_to_term_end=days, events_offered=offered["events_attended"],
                                            community_offered=offered["community_participations"], **current)
            rows.append(LabeledObservation(f"synthetic-{company:05d}", observation, non_renewal, observed_on))
            membership.append(association)
            term_start = term_end
            if non_renewal:
                term_start += timedelta(days=rng.randint(31, 120))
                coverage_start = term_start
    averages = {key: association_context([row.observation for row, a in zip(rows, membership) if a == key])
                for key in set(membership)}
    return [LabeledObservation(row.company_key, row.observation, row.non_renewal, row.observed_on, averages[a])
            for row, a in zip(rows, membership)]
