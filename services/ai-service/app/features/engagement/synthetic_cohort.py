"""Synthetic (simulated) renewal cohort for demonstration and tests, never presented as observed data.

Each simulated company has a hidden involvement level z ~ N(0, 1). For every observation it is offered each activity
with a fixed probability (otherwise "not applicable"); counts are Poisson draws whose rate grows with z; the previous
thirty days are drawn the same way with a random drift; the term ends 0-365 days later. The non-renewal label is a
Bernoulli draw whose log-odds fall with z and with current activity, rise when activity dropped, and rise for members
close to their term end with little activity. The models must recover this relationship from the observed columns
only (z is hidden), so their scores measure learning from noisy behaviour, not a copy of the generating formula.
"""
import math
import random
from dataclasses import dataclass
from datetime import date

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, MemberObservation

OFFERED = {"events_attended": 0.9, "community_participations": 0.85, "b2b_posts_published": 0.8, "b2b_connections_made": 0.8}
BASE_RATE = {"events_attended": 0.8, "community_participations": 1.0, "b2b_posts_published": 0.5, "b2b_connections_made": 0.4}


@dataclass(frozen=True, slots=True)
class LabeledObservation:
    company_key: str
    observation: MemberObservation
    non_renewal: int
    observed_on: date | None = None


def _poisson(rng: random.Random, rate: float) -> int:
    # Knuth's method; rates here stay small (< 20).
    limit, k, p = math.exp(-rate), 0, 1.0
    while True:
        p *= rng.random()
        if p <= limit:
            return k
        k += 1


def generate(companies: int = 400, observations_per_company: int = 5, seed: int = 20261108) -> list[LabeledObservation]:
    if not 30 <= companies <= 100_000 or not 1 <= observations_per_company <= 24:
        raise ValueError("Unsupported cohort size.")
    rng = random.Random(seed)
    rows = []
    for company in range(companies):
        z = rng.gauss(0, 1)
        for _ in range(observations_per_company):
            drift = rng.gauss(0, 0.6)
            current, previous_total = {}, 0
            for name in ACTIVITY_FEATURES:
                rate = BASE_RATE[name] * math.exp(0.9 * z)
                previous_total += _poisson(rng, rate * math.exp(drift))
                current[name] = _poisson(rng, rate) if rng.random() < OFFERED[name] else None
            days = rng.randint(0, 365)
            total = sum(v for v in current.values() if v)
            dropped = math.log1p(previous_total) - math.log1p(total)
            near_and_quiet = 1.0 if days <= 45 and total <= 1 else 0.0
            log_odds = -1.3 - 1.1 * z - 0.35 * math.log1p(total) + 0.8 * dropped + 1.2 * near_and_quiet
            label = 1 if rng.random() < 1 / (1 + math.exp(-log_odds)) else 0
            rows.append(LabeledObservation(f"synthetic-{company:05d}", MemberObservation(previous_total=previous_total,
                days_to_term_end=days, **current), label))
    return rows
