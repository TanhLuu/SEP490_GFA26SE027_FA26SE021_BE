"""Append a clearly synthetic renewal-training CSV. Never connects to a database or replaces a file."""
import argparse
import csv
from datetime import datetime, timedelta, timezone
import json
import math
from pathlib import Path
import random
import uuid

SIGNALS = ('OWNER_SIGNED_IN', 'EVENTS_ATTENDED', 'COMMUNITY_PARTICIPATIONS', 'B2B_POSTS_PUBLISHED', 'B2B_CONNECTIONS_MADE')


def generate(path, companies=400, cycles=6, seed=20261022):
    rng = random.Random(seed)
    now = datetime.now(timezone.utc).replace(microsecond=0)
    cohort = uuid.uuid4().hex
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    fields = ['company_key', 'window_end', 'term_ends_at', 'label_observed_at', 'next_term_paid_at', 'next_term_starts_at', 'next_term_ends_at', 'synthetic',
        *SIGNALS, *[code + '_available' for code in SIGNALS]]
    with path.open('x', encoding='utf-8', newline='') as output:
        writer = csv.DictWriter(output, fieldnames=fields)
        writer.writeheader()
        for company in range(companies):
            propensity = rng.betavariate(1.5, 1.5)
            for cycle in range(cycles):
                propensity = min(.99, max(.01, .88 * propensity + .12 * rng.random() + rng.gauss(0, .04)))
                counts = [int(rng.random() < .2 + .75 * propensity)]
                counts += [rng.randint(1, cap) if rng.random() < propensity else 0 for cap in (4, 6, 5, 4)]
                # Renewal is a separate simulated future outcome, never "zero future activity".
                renewal_probability = 1 / (1 + math.exp(-(-2.3 + 4.5 * propensity + rng.gauss(0, .45))))
                renews = rng.random() < renewal_probability
                cutoff = now - timedelta(days=30 * (cycles - cycle) + 15)
                end = cutoff + timedelta(days=15)
                paid_at = end - timedelta(days=rng.randint(1, 8)) if renews else None
                row = dict(company_key=f'renewal-synthetic-{cohort}-{company:04d}', window_end=cutoff.isoformat(),
                    term_ends_at=end.isoformat(), label_observed_at=(end + timedelta(days=10)).isoformat(),
                    next_term_paid_at='' if paid_at is None else paid_at.isoformat(),
                    next_term_starts_at=end.isoformat() if renews else '',
                    next_term_ends_at=(end + timedelta(days=30)).isoformat() if renews else '', synthetic='true')
                row.update(zip(SIGNALS, counts))
                row.update({code + '_available': 'true' for code in SIGNALS})
                writer.writerow(row)
    print(json.dumps(dict(data_origin='SYNTHETIC_DEMO_ONLY', companies=companies, rows=companies * cycles, database_writes=0)))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    generate(args.output)
