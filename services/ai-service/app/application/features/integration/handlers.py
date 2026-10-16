from app.core.config import Settings
from app.db.session import Database
from app.documents.upload import ingest_uploaded_document
from app.services.candidate_projection import CandidateProjectionService
from app.services.company_membership import CompanyMembershipProjection
from app.services.context_ingestion import ContextIngestionService
from app.services.conversations import ConversationService
from app.services.engagement_analysis import create_engagement_analysis_service
from app.services.entitlement import EntitlementProjection
from app.services.event_planning import EventPlanningService
from app.services.grounded_assistant import create_grounded_assistant_service
from app.services.recommendation_explanation import create_recommendation_explanation_service
from app.services.recommendation_service import RecommendationService

from .commands import (
    SyncEntitlementCommand,
    SyncCompanyMembershipCommand,
    PlanEventCommand,
    IngestContextCommand,
    IngestFileCommand,
    DeactivateContextCommand,
    IngestCandidateCommand,
    DeactivateCandidateCommand,
    RecommendCommand,
    ExplainCommand,
    AnswerCommand,
    CreateConversationCommand,
    DeactivateConversationCommand,
    AnalyzeCommand,
    AnalyzeRiskCommand,
)


class SyncEntitlementCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = EntitlementProjection(database)

    async def handle(self, command: SyncEntitlementCommand):
        return await self.service.ingest(command.body)


class SyncCompanyMembershipCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = CompanyMembershipProjection(database, settings)

    async def handle(self, command: SyncCompanyMembershipCommand):
        return await self.service.ingest(command.body)


class PlanEventCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = EventPlanningService(database, settings)

    async def handle(self, command: PlanEventCommand):
        return await self.service.plan(command.body, correlation_id=command.correlation_id, idempotency_key=command.idempotency_key)


class IngestContextCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = ContextIngestionService(database, settings)

    async def handle(self, command: IngestContextCommand):
        return await self.service.ingest(command.body)


class IngestFileCommandHandler:
    async def handle(self, command: IngestFileCommand):
        return await ingest_uploaded_document(command.request)


class DeactivateContextCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = ContextIngestionService(database, settings)

    async def handle(self, command: DeactivateContextCommand):
        return await self.service.deactivate_source(command.body.tenant_id, command.body.source_type, command.body.external_source_id)


class IngestCandidateCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = CandidateProjectionService(database, settings)

    async def handle(self, command: IngestCandidateCommand):
        return await self.service.ingest(command.body)


class DeactivateCandidateCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = CandidateProjectionService(database, settings)

    async def handle(self, command: DeactivateCandidateCommand):
        return await self.service.deactivate_candidate(command.body.tenant_id, command.body.external_candidate_id)


class RecommendCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = RecommendationService(database, settings)

    async def handle(self, command: RecommendCommand):
        return await self.service.recommend(command.body)


class ExplainCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = create_recommendation_explanation_service(database, settings)

    async def handle(self, command: ExplainCommand):
        return await self.service.explain(command.body)


class AnswerCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = create_grounded_assistant_service(database, settings)

    async def handle(self, command: AnswerCommand, on_delta=None):
        return await self.service.answer(command.body, service_subject=command.service_subject,
                                         **({"on_delta": on_delta} if on_delta is not None else {}))


class CreateConversationCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = ConversationService(database, settings)

    async def handle(self, command: CreateConversationCommand):
        return await self.service.create(command.body.tenant_id, command.service_subject, command.body.external_actor_id, command.body.expires_at)


class DeactivateConversationCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = ConversationService(database, settings)

    async def handle(self, command: DeactivateConversationCommand):
        return await self.service.deactivate(command.conversation_id, command.body.tenant_id, command.service_subject, command.body.external_actor_id)


class AnalyzeCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = create_engagement_analysis_service(database, settings)

    async def handle(self, command: AnalyzeCommand):
        return await self.service.analyze(command.body)


class AnalyzeRiskCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        from app.services.engagement_risk import EngagementRiskService
        self.service = EngagementRiskService(database)

    async def handle(self, command: AnalyzeRiskCommand):
        analyze = self.service.analyze_v2
        return await analyze(command.body, command.correlation_id, command.idempotency_key)


class SyncAssociationProfileCommandHandler:
    def __init__(self, database, settings):
        from app.services.association_knowledge import AssociationKnowledge
        self.service = AssociationKnowledge(database, settings)

    async def handle(self, command):
        return await self.service.ingest(command.snapshot)
