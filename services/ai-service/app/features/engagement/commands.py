from dataclasses import dataclass
from app.features.advisory.schemas import EngagementRequest

from app.features.engagement.classification_schemas import ClassifyBody


@dataclass(frozen=True, slots=True)
class AnalyzeCommand:
    body: EngagementRequest


@dataclass(frozen=True, slots=True)
class ClassifyCommand:
    body: ClassifyBody
