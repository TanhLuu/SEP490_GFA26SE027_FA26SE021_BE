"""Train the member non-renewal classifiers and (optionally) store and activate them.

    python scripts/train_engagement_model.py --synthetic [--companies 400] [--seed 20261108] [--save] [--activate]
    (Super Admin can do the same from "Mô hình phân loại hội viên" in AI administration.)
    python scripts/train_engagement_model.py --csv observed.csv [--save] [--activate]

--save writes to the database in ConnectionStrings__DefaultConnection.
A synthetic model is marked synthetic in the registry and on every classification it produces.

Observed CSV columns: company_key, events_attended, community_participations, b2b_posts_published,
b2b_connections_made (empty = not applicable), previous_total, days_to_term_end (empty = unknown) and
non_renewal (1 = the member did not renew by the end of the term, 0 = renewed). Each row is a company observed
before its term ended; rows of the same company stay in the same split.
"""
from __future__ import annotations

import argparse
import asyncio
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from app.features.engagement.renewal_dataset import read_csv_text  # noqa: E402
from app.features.engagement.renewal_training import train  # noqa: E402
from app.features.engagement.synthetic_cohort import LabeledObservation, generate  # noqa: E402


def read_csv(path: str) -> list[LabeledObservation]:
    return read_csv_text(Path(path).read_text(encoding="utf-8-sig"))


async def store(result, activate: bool):
    from app.core.config import Settings
    from app.db.session import Database
    from app.features.engagement.renewal_registry import save
    settings = Settings()
    if settings.connection_string is None:
        raise SystemExit("Set ConnectionStrings__DefaultConnection to store the model.")
    database = Database(settings.connection_string.get_secret_value(), settings.tenant_schemas_mode)
    try:
        return await save(database, result, activate=activate)
    finally:
        await database.close()


def main():
    parser = argparse.ArgumentParser()
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--synthetic", action="store_true")
    source.add_argument("--csv")
    parser.add_argument("--companies", type=int, default=400)
    parser.add_argument("--seed", type=int, default=20261108)
    parser.add_argument("--save", action="store_true")
    parser.add_argument("--activate", action="store_true")
    args = parser.parse_args()
    rows = generate(args.companies, seed=args.seed) if args.synthetic else read_csv(args.csv)
    result = train(rows, synthetic=args.synthetic, seed=args.seed)
    print(json.dumps({"model_version": result.model_version, "selected": result.selected_algorithm,
                      "threshold": result.threshold, "rows": result.training_rows, "non_renewals": result.positive_rows,
                      "synthetic": result.synthetic, "metrics": result.metrics}, ensure_ascii=False, indent=2))
    if args.save:
        asyncio.run(store(result, args.activate))
        print("saved" + (" and activated" if args.activate else ""))


if __name__ == "__main__":
    main()
