from dataclasses import dataclass
from uuid import UUID

from fastapi import Request

from app.schemas.association_knowledge import AssociationProfile
from app.schemas.advisory import AssistantRequest, EngagementRequest, ExplanationRequest
from app.schemas.company_membership import CompanyMembershipSnapshot
from app.schemas.context import ContextIngestionRequest
from app.schemas.entitlement import EntitlementSnapshot
from app.schemas.engagement_risk import EngagementRiskV2Body
from app.schemas.event_planning import EventPlanningBody
from app.schemas.integration import CandidateDeactivationBody, ContextDeactivationBody, ConversationBody, ConversationCreateBody
from app.schemas.matching import CandidateProjectionRequest, MatchRequest


@dataclass(frozen=True, slots=True)
class SyncEntitlementCommand:
    body: EntitlementSnapshot


@dataclass(frozen=True, slots=True)
class SyncCompanyMembershipCommand:
    body: CompanyMembershipSnapshot


@dataclass(frozen=True, slots=True)
class PlanEventCommand:
    body: EventPlanningBody
    correlation_id: str
    idempotency_key: str | None


@dataclass(frozen=True, slots=True)
class IngestContextCommand:
    body: ContextIngestionRequest


@dataclass(frozen=True, slots=True)
class IngestFileCommand:
    request: Request


@dataclass(frozen=True, slots=True)
class DeactivateContextCommand:
    body: ContextDeactivationBody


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


@dataclass(frozen=True, slots=True)
class AnswerCommand:
    body: AssistantRequest
    service_subject: str


@dataclass(frozen=True, slots=True)
class CreateConversationCommand:
    body: ConversationCreateBody
    service_subject: str


@dataclass(frozen=True, slots=True)
class DeactivateConversationCommand:
    conversation_id: UUID
    body: ConversationBody
    service_subject: str


@dataclass(frozen=True, slots=True)
class AnalyzeCommand:
    body: EngagementRequest


@dataclass(frozen=True, slots=True)
class AnalyzeRiskCommand:
    body: EngagementRiskV2Body
    correlation_id: str
    idempotency_key: str


@dataclass(frozen=True, slots=True)
class SyncAssociationProfileCommand:
    snapshot: AssociationProfile
