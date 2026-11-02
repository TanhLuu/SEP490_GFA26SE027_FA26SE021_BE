from app.core.config import Settings
from app.db.session import Database
from app.features.matching.candidate_projection import CandidateProjectionService
from app.features.matching.recommendation_explanation import create_recommendation_explanation_service
from app.features.matching.service import RecommendationService
from .commands import IngestCandidateCommand, DeactivateCandidateCommand, RecommendCommand, ExplainCommand


class IngestCandidateCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = CandidateProjectionService(database, settings)

    async def handle(self, command: IngestCandidateCommand):
        # Durable B2B refresh requests fill bounded vector batches for eligible posts. Projection is a short write.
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
