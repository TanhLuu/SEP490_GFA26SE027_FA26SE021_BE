"""Train the member non-renewal classifier offline and write the model file the service ships with.

    cd services/ai-service
    python -m training.engagement.simulate           # write the simulated CSV again (simulate.py holds its rules)
    python -m training.engagement.train              # train on the CSV as it is
    python -m training.engagement.train --csv my.csv # train on another file with the same columns

The model file is replaced only when the new model passes the quality gate. See docs/MEMBER-RENEWAL-TRAINING.md.
"""
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import sys

from app.features.engagement.trained_model import MODEL_FILE
from training.engagement import dataset
from training.engagement.renewal_training import TrainingResult, train

CSV_FILE = Path(__file__).with_name("member_engagement.csv")
MIN_VALID_FOLDS = 3


def _sufficient_holdout(part) -> bool:
    # Independent companies and examples of both outcomes, whatever the scores.
    rows, positives = part.get("rows", 0), part.get("non_renewals", 0)
    return rows >= 30 and part.get("companies", 0) >= 20 and min(positives, rows - positives) >= 10


def eligible(metrics: dict) -> bool:
    """Quality gate. The test scores are only reported, never used to choose."""
    data, cv = metrics.get("data", {}), metrics.get("cross_validation", {})
    quality = metrics.get("quality", {}).get("validation", {})
    return (all(_sufficient_holdout(data.get(part, {})) for part in ("validation", "test"))
            and quality.get("stress_passed") == 1 and quality.get("targets_met") == 1
            and cv.get("folds", 0) >= MIN_VALID_FOLDS and cv.get("auc", 0) > 0.5
            and metrics.get("validation", {}).get("auc", 0) > 0.5)


def model_file(result: TrainingResult, source: str, trained_at: datetime) -> dict:
    # The version follows the coefficients: training twice on the same file gives the same version of that day.
    digest = hashlib.sha256(json.dumps([result.model_artifact, result.threshold]).encode()).hexdigest()[:8]
    return {"model_version": f"renewal-{trained_at:%Y%m%d}-{digest}", "source": source,
            "trained_at": trained_at.isoformat(timespec="seconds"), "threshold": result.threshold,
            "training_rows": result.training_rows, "positive_rows": result.positive_rows, "metrics": result.metrics,
            "parameters": result.parameters, "threshold_curve": result.threshold_curve, "model_artifact": result.model_artifact}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--csv", type=Path, default=CSV_FILE)
    args = parser.parse_args()
    rows, source = dataset.read(args.csv)
    result = train(rows, synthetic=source == "SYNTHETIC", temporal=source == "OBSERVED")
    body = model_file(result, source, datetime.now(timezone.utc))
    print(json.dumps({key: body[key] for key in ("model_version", "source", "threshold", "training_rows", "positive_rows", "metrics")}, indent=2))
    if not eligible(result.metrics):
        sys.exit("The model did not pass the quality gate: the current model file was kept.")
    MODEL_FILE.write_text(json.dumps(body, indent=1) + "\n", encoding="utf-8", newline="\n")
    print(f"Wrote {MODEL_FILE}")


if __name__ == "__main__":
    main()
