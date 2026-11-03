from app.core.config import Settings
from app.db.session import Database
from app.features.engagement.service import create_engagement_analysis_service
from .commands import AnalyzeCommand


class AnalyzeCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = create_engagement_analysis_service(database, settings)

    async def handle(self, command: AnalyzeCommand):
        return await self.service.analyze(command.body)
