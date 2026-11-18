from dataclasses import dataclass
from app.features.advisory.schemas import EngagementRequest
from uuid import UUID

from app.features.engagement.classification_schemas import ClassifyBody
from app.features.engagement.model_administration import ThresholdBody, TrainBody


@dataclass(frozen=True, slots=True)
class AnalyzeCommand:
    body: EngagementRequest


@dataclass(frozen=True, slots=True)
class ClassifyCommand:
    body: ClassifyBody


@dataclass(frozen=True, slots=True)
class TrainEngagementModelCommand:
    body: TrainBody


@dataclass(frozen=True, slots=True)
class ActivateEngagementModelCommand:
    model_id: UUID


@dataclass(frozen=True, slots=True)
class DeleteEngagementModelCommand:
    model_id: UUID


@dataclass(frozen=True, slots=True)
class SetEngagementThresholdCommand:
    model_id: UUID
    body: ThresholdBody
