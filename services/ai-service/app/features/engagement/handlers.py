from app.core.config import Settings
from app.db.session import Database
from app.features.engagement.service import create_engagement_analysis_service
from app.features.engagement.classification import classify, current_model
from app.features.engagement.classification_schemas import ModelView
from .commands import AnalyzeCommand, ClassifyCommand
from .queries import GetEngagementModelQuery


class AnalyzeCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = create_engagement_analysis_service(database, settings)

    async def handle(self, command: AnalyzeCommand):
        return await self.service.analyze(command.body)


class ClassifyCommandHandler:
    async def handle(self, command: ClassifyCommand):
        return classify(command.body)


class GetEngagementModelQueryHandler:
    async def handle(self, query: GetEngagementModelQuery):
        return ModelView.model_validate(current_model())
