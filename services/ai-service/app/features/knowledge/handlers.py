from app.documents.upload import ingest_uploaded_document
from .commands import IngestFileCommand


class IngestFileCommandHandler:
    async def handle(self, command: IngestFileCommand):
        return await ingest_uploaded_document(command.request)



class SyncAssociationProfileCommandHandler:
    def __init__(self, database, settings):
        from app.features.knowledge.association_knowledge import AssociationKnowledge
        self.service = AssociationKnowledge(database, settings)

    async def handle(self, command):
        return await self.service.ingest(command.snapshot)
