"""Train the member non-renewal classifiers and (optionally) store and activate them.

    python scripts/train_engagement_model.py [--companies 400] [--seed 20261108] [--save] [--activate]

Trains on a simulated cohort. Super Admin trains the same way, or on outcomes observed in the associations that share
their data, from "Phân loại hội viên" in AI administration.

--save writes to the database in ConnectionStrings__DefaultConnection.
A synthetic model is marked synthetic in the registry and on every classification it produces.
"""
from __future__ import annotations

import argparse
import asyncio
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from app.features.engagement.renewal_training import train  # noqa: E402
from app.features.engagement.synthetic_cohort import generate  # noqa: E402


async def store(result, activate: bool):
    from app.core.config import Settings
    from app.db.session import Database
    from app.features.engagement.renewal_registry import save
    settings = Settings()
    if settings.connection_string is None:
        raise SystemExit("Set ConnectionStrings__DefaultConnection to store the model.")
    database = Database(settings.connection_string.get_secret_value(), settings.tenant_schemas_mode)
    try:
        return await save(database, result, activate=activate, source="SYNTHETIC")
    finally:
        await database.close()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--companies", type=int, default=400)
    parser.add_argument("--seed", type=int, default=20261108)
    parser.add_argument("--save", action="store_true")
    parser.add_argument("--activate", action="store_true")
    args = parser.parse_args()
    result = train(generate(args.companies, seed=args.seed), synthetic=True, seed=args.seed)
    print(json.dumps({"model_version": result.model_version, "selected": result.selected_algorithm,
                      "threshold": result.threshold, "rows": result.training_rows, "non_renewals": result.positive_rows,
                      "synthetic": result.synthetic, "metrics": result.metrics}, ensure_ascii=False, indent=2))
    if args.save:
        asyncio.run(store(result, args.activate))
        print("saved" + (" and activated" if args.activate else ""))


if __name__ == "__main__":
    main()
