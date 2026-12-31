"""Simulate the labelled CSV the member classifier learns from. There is no real renewal history yet.

    cd services/ai-service
    python -m training.engagement.simulate               # writes member_engagement.csv again, byte for byte
    python -m training.engagement.simulate --csv new.csv # writes another file

One company has a hidden engagement and a hidden perceived value of its membership. Its activity is drawn from what the
association offered in three 30-day windows, and its decision at the end of the term from engagement, perceived value,
the direction its engagement moves in and a budget pressure nobody can observe. These rules are assumptions, not findings:
scores measured on this file say how well the model learned them, never how well it knows real members.
"""
import argparse
import calendar
import csv
from datetime import date, timedelta
import math
from pathlib import Path
import random

from app.features.engagement.renewal_features import ACTIVITY_FEATURES, MemberObservation
from training.engagement.dataset import COLUMNS, LabeledObservation

CSV_FILE = Path(__file__).with_name("member_engagement.csv")
ROWS, SEED, MAX_TERMS = 20_000, 20261231, 5
# Only terms that ended in this period: the outcome of a later term is not known yet.
FIRST_DAY, LAST_DAY = date(2022, 1, 1), date(2026, 11, 30)
MINIMUM_MEMBERSHIP_DAYS = 7  # Younger members are never scored by the system.

# Per channel, in the order of ACTIVITY_FEATURES: most opportunities in 30 days, chance of each, ease of taking part.
OPPORTUNITIES = (8, 12, 18, 20)
OFFER_CHANCE = (0.45, 0.45, 0.36, 0.32)
PARTICIPATION_BIAS = (-0.8, -0.5, -1.6, -1.4)
FEW_CHANNELS_SHARE = 0.09   # members of an association that runs only one or two channels

YEARLY_SHARE = 0.82         # the other companies buy month by month
NEAR_END_SHARE = 0.42       # observed in the last 45 days of the term; the others on any day of it
RETURN_SHARE = 0.3          # companies that come back after leaving

# Direction of the engagement over the three windows: share of the terms, mean and spread of the change.
DIRECTIONS = ((0.30, -1.5, 0.5), (0.14, 1.2, 0.5), (0.56, 0.0, 0.3))
EARLY_PART = 0.5            # at most this part of the change already shows in the middle window

BASE, ENGAGEMENT, VALUE, DIRECTION, BUDGET_SPREAD = -1.95, -0.9, -0.45, -2.4, 0.85


def _chance(log_odds: float) -> float:
    return 1 / (1 + math.exp(-log_odds))


def _end_of_term(start: date, months: int) -> date:
    year, month = divmod(start.year * 12 + start.month - 1 + months, 12)
    return date(year, month + 1, min(start.day, calendar.monthrange(year, month + 1)[1]))


def _channels(rng: random.Random) -> tuple[int, ...]:
    """The channels the company's association runs. One of the first three is always there: connections alone say too little."""
    if rng.random() >= FEW_CHANNELS_SHARE:
        return tuple(range(len(ACTIVITY_FEATURES)))
    main = rng.randrange(3)
    other = rng.choice([None, *(i for i in range(len(ACTIVITY_FEATURES)) if i != main)])
    return tuple(sorted({main} if other is None else {main, other}))


def _window(rng, covered_days, engagement, channels, main, interest):
    """Opportunities and participation of thirty days, of which the company was a member on covered_days."""
    offered, counts = [], []
    for index in range(len(ACTIVITY_FEATURES)):
        guaranteed = int(index == main and covered_days > 0)
        most = OPPORTUNITIES[index] - guaranteed if index in channels else 0
        offers = guaranteed + rng.binomialvariate(most, OFFER_CHANCE[index] * covered_days / 30)
        taking_part = _chance(engagement + PARTICIPATION_BIAS[index] + interest[index])
        offered.append(offers)
        counts.append(rng.binomialvariate(offers, taking_part) if offers else None)
    return offered, counts


def _direction(rng: random.Random) -> float:
    _, mean, spread = rng.choices(DIRECTIONS, weights=[share for share, *_ in DIRECTIONS])[0]
    return rng.gauss(mean, spread)


def _company(rng: random.Random, key: str) -> list[LabeledObservation]:
    value = rng.gauss(0, 1)
    usual = rng.gauss(0.65 * value, 0.75)
    channels = _channels(rng)
    main = rng.choice([index for index in channels if index < 3])
    interest = tuple(rng.gauss(0, 0.5) for _ in ACTIVITY_FEATURES)
    months = 12 if rng.random() < YEARLY_SHARE else 1
    start = joined = FIRST_DAY + timedelta(days=rng.randrange((LAST_DAY - FIRST_DAY).days))
    rows = []
    while len(rows) < MAX_TERMS and (end := _end_of_term(start, months)) <= LAST_DAY:
        length = (end - start).days
        latest = min(length, 45) if rng.random() < NEAR_END_SHARE else length
        days_left = rng.randint(1, latest - MINIMUM_MEMBERSHIP_DAYS)
        observed_on = end - timedelta(days=days_left)
        covered = (observed_on - joined).days
        before = rng.gauss(usual, 0.3)
        change = _direction(rng)
        now = before + change
        _, older = _window(rng, min(30, max(0, covered - 60)), before, channels, main, interest)
        _, previous = _window(rng, min(30, max(0, covered - 30)), before + change * rng.uniform(0, EARLY_PART), channels, main, interest)
        offered, current = _window(rng, min(30, covered), now, channels, main, interest)
        left = rng.random() < _chance(BASE + ENGAGEMENT * now + VALUE * value + DIRECTION * change + rng.gauss(0, BUDGET_SPREAD))
        rows.append(LabeledObservation(key, MemberObservation(
            *current, previous_total=sum(count or 0 for count in previous), days_to_term_end=days_left,
            event_opportunities=offered[0], community_opportunities=offered[1],
            older_total=sum(count or 0 for count in older) if covered >= 90 else None), int(left), observed_on))
        start = end
        if left:
            if rng.random() >= RETURN_SHARE:
                break
            start = joined = end + timedelta(days=rng.randint(31, 120))
    return rows


def simulate(rows: int = ROWS, seed: int = SEED) -> list[LabeledObservation]:
    rng = random.Random(seed)
    records, company = [], 0
    while len(records) < rows:
        # A company whose first term has not ended yet has no outcome to learn from.
        if terms := _company(rng, f"synthetic-{company:05d}"):
            records += terms
            company += 1
    return records[:rows]


def write(path: Path, records: list[LabeledObservation]) -> None:
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(COLUMNS)
        for row in records:
            values = {**vars_of(row.observation), "company_key": row.company_key, "observed_on": row.observed_on.isoformat(),
                      "non_renewal": row.non_renewal, "source": "SYNTHETIC"}
            writer.writerow("" if values[name] is None else values[name] for name in COLUMNS)


def vars_of(observation: MemberObservation) -> dict:
    return {name: getattr(observation, name) for name in COLUMNS if hasattr(observation, name)}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--csv", type=Path, default=CSV_FILE)
    parser.add_argument("--rows", type=int, default=ROWS)
    parser.add_argument("--seed", type=int, default=SEED)
    args = parser.parse_args()
    records = simulate(args.rows, args.seed)
    write(args.csv, records)
    print(f"Wrote {len(records)} rows of {len({row.company_key for row in records})} companies to {args.csv}")


if __name__ == "__main__":
    main()
