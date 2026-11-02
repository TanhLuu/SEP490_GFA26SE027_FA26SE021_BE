from dataclasses import dataclass
from fastapi import Request
from app.features.knowledge.association_knowledge_schemas import AssociationProfile
from app.features.knowledge.schemas import ContextIngestionRequest
from app.features.integration.schemas import ContextDeactivationBody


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
class SyncAssociationProfileCommand:
    snapshot: AssociationProfile
