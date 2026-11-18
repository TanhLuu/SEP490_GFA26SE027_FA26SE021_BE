from app.core.config import Settings
from app.db.session import Database
from app.features.engagement.service import create_engagement_analysis_service
from app.features.engagement.classification import EngagementClassificationService
from app.features.engagement.model_administration import EngagementModelAdministration
from .commands import ActivateEngagementModelCommand, AnalyzeCommand, ClassifyCommand, DeleteEngagementModelCommand, SetEngagementThresholdCommand, TrainEngagementModelCommand
from .queries import ListEngagementModelsQuery


class AnalyzeCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = create_engagement_analysis_service(database, settings)

    async def handle(self, command: AnalyzeCommand):
        return await self.service.analyze(command.body)


class ClassifyCommandHandler:
    def __init__(self, database: Database):
        self.service = EngagementClassificationService(database)

    async def handle(self, command: ClassifyCommand):
        return await self.service.classify(command.body)


class ListEngagementModelsQueryHandler:
    def __init__(self, database: Database):
        self.models = EngagementModelAdministration(database)

    async def handle(self, query: ListEngagementModelsQuery):
        return await self.models.list()


class TrainEngagementModelCommandHandler:
    def __init__(self, database: Database):
        self.models = EngagementModelAdministration(database)

    async def handle(self, command: TrainEngagementModelCommand):
        return await self.models.train(command.body)


class ActivateEngagementModelCommandHandler:
    def __init__(self, database: Database):
        self.models = EngagementModelAdministration(database)

    async def handle(self, command: ActivateEngagementModelCommand):
        return await self.models.activate(command.model_id)


class SetEngagementThresholdCommandHandler:
    def __init__(self, database: Database):
        self.models = EngagementModelAdministration(database)

    async def handle(self, command: SetEngagementThresholdCommand):
        return await self.models.set_threshold(command.model_id, command.body)


class DeleteEngagementModelCommandHandler:
    def __init__(self, database: Database):
        self.models = EngagementModelAdministration(database)

    async def handle(self, command: DeleteEngagementModelCommand):
        return await self.models.delete(command.model_id)
