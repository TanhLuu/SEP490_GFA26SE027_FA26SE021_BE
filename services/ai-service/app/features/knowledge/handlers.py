from app.core.config import Settings
from app.db.session import Database
from app.documents.upload import ingest_uploaded_document
from app.features.knowledge.service import ContextIngestionService
from .commands import IngestContextCommand, IngestFileCommand, DeactivateContextCommand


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



class SyncAssociationProfileCommandHandler:
    def __init__(self, database, settings):
        from app.features.knowledge.association_knowledge import AssociationKnowledge
        self.service = AssociationKnowledge(database, settings)

    async def handle(self, command):
        return await self.service.ingest(command.snapshot)
