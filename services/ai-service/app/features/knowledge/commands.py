from dataclasses import dataclass
from fastapi import Request
from app.features.knowledge.association_knowledge_schemas import AssociationProfile


@dataclass(frozen=True, slots=True)
class IngestFileCommand:
    request: Request



@dataclass(frozen=True, slots=True)
class SyncAssociationProfileCommand:
    snapshot: AssociationProfile
