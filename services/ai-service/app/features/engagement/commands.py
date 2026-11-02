from dataclasses import dataclass
from app.features.advisory.schemas import EngagementRequest


@dataclass(frozen=True, slots=True)
class AnalyzeCommand:
    body: EngagementRequest
