from dataclasses import dataclass
from app.features.advisory.schemas import ExplanationRequest
from app.features.integration.schemas import CandidateDeactivationBody
from app.features.matching.schemas import CandidateProjectionRequest, MatchRequest


@dataclass(frozen=True, slots=True)
class IngestCandidateCommand:
    body: CandidateProjectionRequest



@dataclass(frozen=True, slots=True)
class DeactivateCandidateCommand:
    body: CandidateDeactivationBody



@dataclass(frozen=True, slots=True)
class RecommendCommand:
    body: MatchRequest



@dataclass(frozen=True, slots=True)
class ExplainCommand:
    body: ExplanationRequest
