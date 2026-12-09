"""Super Admin management of the member classifiers: history, training (simulated or observed outcomes), activation and
the alert threshold. Training runs in a worker thread (about two seconds); serving reads the stored JSON artifacts."""
import asyncio
from datetime import datetime
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, model_validator

from app.core.errors import ErrorCode, ExecutionError
from app.db.session import Database
from app.features.engagement import renewal_registry
from app.features.engagement.renewal_dataset import read_csv_text
from app.features.engagement.renewal_training import TrainingParameters, train
from app.features.engagement.synthetic_cohort import SYNTHETIC_COHORT_VERSION, generate


class ParametersBody(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True)
    companies: int = Field(default=400, ge=50, le=2000)
    observations_per_company: int = Field(default=5, ge=1, le=10)
    seed: int = Field(default=20261108, ge=1, le=2**31 - 1)
    lr_c: float = Field(default=1.0, ge=0.01, le=100)
    rf_trees: int = Field(default=150, ge=10, le=500)
    rf_max_depth: int = Field(default=6, ge=2, le=12)
    rf_min_samples_leaf: int = Field(default=5, ge=1, le=50)
    target_precision: float = Field(default=0.6, ge=0.05, le=0.95)
    minimum_recall: float = Field(default=0.5, ge=0.05, le=0.95)
    maximum_flagged_share: float = Field(default=0.4, ge=0.05, le=0.95)


class TrainBody(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True, hide_input_in_errors=True)
    # OBSERVED: outcomes pooled by Insights from consenting associations, passed on by Platform as CSV text.
    source: Literal["SYNTHETIC", "OBSERVED"]
    actor_account_id: UUID
    activate: bool = False
    parameters: ParametersBody = ParametersBody()
    csv: str | None = Field(default=None, max_length=2_000_000, repr=False)

    @model_validator(mode="after")
    def source_matches_data(self):
        if (self.source != "SYNTHETIC") != (self.csv is not None):
            raise ValueError("Outcome data is required exactly for the observed source.")
        return self


class ThresholdBody(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True)
    threshold: float | None = Field(default=None, ge=0.05, le=0.95)


class ModelView(BaseModel):
    id: UUID
    model_version: str
    source: str
    synthetic: bool
    is_active: bool
    selected_algorithm: str
    threshold: float
    trained_threshold: float
    threshold_source: str
    threshold_curve: list[dict]
    metrics: dict
    parameters: dict
    training_rows: int
    positive_rows: int
    created_by_account_id: UUID | None
    trained_at: datetime


def view(row) -> ModelView:
    return ModelView(id=row.id, model_version=row.model_version, source=row.source, synthetic=row.synthetic, is_active=row.is_active,
        selected_algorithm=row.selected_algorithm, threshold=row.threshold, trained_threshold=row.trained_threshold,
        threshold_source=row.threshold_source, threshold_curve=row.threshold_curve, metrics=row.metrics, parameters=row.parameters,
        training_rows=row.training_rows, positive_rows=row.positive_rows, created_by_account_id=row.created_by_account_id,
        trained_at=row.trained_at)


def _train(body: TrainBody):
    p = body.parameters
    parameters = TrainingParameters(seed=p.seed, lr_c=p.lr_c, rf_trees=p.rf_trees, rf_max_depth=p.rf_max_depth,
                                    rf_min_samples_leaf=p.rf_min_samples_leaf, target_precision=p.target_precision,
                                    minimum_recall=p.minimum_recall, maximum_flagged_share=p.maximum_flagged_share)
    rows = generate(p.companies, p.observations_per_company, seed=p.seed) if body.source == "SYNTHETIC" else read_csv_text(body.csv)
    result = train(rows, synthetic=body.source == "SYNTHETIC", parameters=parameters, temporal=body.source == "OBSERVED")
    if body.source == "SYNTHETIC":
        result.parameters.update(companies=p.companies, observations_per_company=p.observations_per_company,
                                 synthetic_cohort_version=SYNTHETIC_COHORT_VERSION)
    return result


class EngagementModelAdministration:
    def __init__(self, database: Database):
        self.database = database

    async def list(self) -> list[ModelView]:
        return [view(row) for row in await renewal_registry.listed(self.database)]

    async def train(self, body: TrainBody) -> ModelView:
        try:
            result = await asyncio.to_thread(_train, body)
        except ValueError:
            # Too few companies/outcomes, malformed CSV or parameters: nothing is stored.
            raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None
        return view(await renewal_registry.save(self.database, result, activate=body.activate, actor=body.actor_account_id,
                                                source=body.source))

    async def activate(self, model_id: UUID) -> ModelView:
        return self._found(await renewal_registry.activate(self.database, model_id))

    async def set_threshold(self, model_id: UUID, body: ThresholdBody) -> ModelView:
        return self._found(await renewal_registry.set_threshold(self.database, model_id, body.threshold))

    async def delete(self, model_id: UUID) -> dict[str, bool]:
        if not await renewal_registry.delete(self.database, model_id):
            raise ExecutionError(ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND)
        return {"deleted": True}

    @staticmethod
    def _found(row) -> ModelView:
        if row is None:
            raise ExecutionError(ErrorCode.ENGAGEMENT_MODEL_NOT_FOUND)
        return view(row)
