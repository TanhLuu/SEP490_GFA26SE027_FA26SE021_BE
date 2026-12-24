"""The member classifier shipped with the service: one JSON file written by training/engagement/train.py."""
from datetime import datetime
from functools import lru_cache
from pathlib import Path
from typing import Literal

from pydantic import BaseModel, ConfigDict, Field, field_validator

from app.features.engagement.renewal_model import validate_artifact

MODEL_FILE = Path(__file__).with_name("renewal_model.json")


class TrainedModel(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, protected_namespaces=())
    model_version: str = Field(min_length=1, max_length=64)
    source: Literal["SYNTHETIC", "OBSERVED"]
    trained_at: datetime
    # The threshold training suggests; the Super Admin's shared threshold (kept by Insights) replaces it per request.
    threshold: float = Field(ge=0.05, le=0.95)
    threshold_curve: list[dict[str, float]]
    metrics: dict
    parameters: dict
    training_rows: int = Field(gt=0)
    positive_rows: int = Field(gt=0)
    model_artifact: dict

    _artifact = field_validator("model_artifact")(validate_artifact)

    @property
    def synthetic(self) -> bool:
        return self.source == "SYNTHETIC"


@lru_cache(maxsize=1)
def current() -> TrainedModel:
    """Read and validated once per process. Raises ValueError or OSError when the file is missing or damaged."""
    return TrainedModel.model_validate_json(MODEL_FILE.read_bytes())
