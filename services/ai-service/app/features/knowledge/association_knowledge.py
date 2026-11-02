"""Platform-owned, monotonic public association profile projection into RAG."""
from datetime import timedelta
from hashlib import sha256
import json

from app.features.knowledge.association_knowledge_schemas import AssociationProfile
from sqlalchemy import BigInteger, cast, func, select, update
from sqlalchemy.exc import SQLAlchemyError

from app.db.base import utc_now
from app.models import AiContextDocument, AiContextSource
from app.features.knowledge.schemas import ContextIngestionRequest
from app.features.knowledge.service import ContextIngestionService
from app.features.matching.candidate_projection import candidate_lock_key
from app.core.errors import ErrorCode, ExecutionError

class AssociationKnowledge:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def ingest(self, body: AssociationProfile):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE)
        identity, source_type = str(body.tenant_id), "ASSOCIATION_PROFILE"
        content = json.dumps(body.model_dump(mode="json", exclude={"tenant_version", "profile_version"}),
                             ensure_ascii=False, sort_keys=True)
        # The content digest keeps a payload-shape change at the same Platform versions from
        # conflicting forever (and letting the profile expire); ordering still uses the two numbers.
        version = f"at:{body.tenant_version}:{body.profile_version}:{sha256(content.encode('utf-8')).hexdigest()[:16]}"
        try:
            async with self.database.sessions.begin() as session:
                await session.execute(select(func.pg_advisory_xact_lock(candidate_lock_key(body.tenant_id, source_type, identity))))
                source = await session.scalar(select(AiContextSource).where(AiContextSource.tenant_id == body.tenant_id,
                    AiContextSource.source_type == source_type, AiContextSource.external_source_id == identity))
                if source:
                    previous = await session.scalar(select(AiContextDocument.source_version).where(AiContextDocument.source_id == source.id)
                        .order_by(cast(func.split_part(AiContextDocument.source_version, ":", 2), BigInteger).desc(),
                                  cast(func.split_part(AiContextDocument.source_version, ":", 3), BigInteger).desc()).limit(1))
                    if previous and any(n < o for n, o in zip((body.tenant_version, body.profile_version), map(int, previous.split(":")[1:3]))):
                        return {"status": "STALE_IGNORED"}
                expires = utc_now() + timedelta(minutes=5)
                result = await ContextIngestionService(self.database, self.settings).ingest_in_session(session,
                    ContextIngestionRequest(tenant_id=body.tenant_id, source_type=source_type,
                        external_source_id=identity, external_document_id="profile", source_version=version,
                        title=body.display_name, content=content, expires_at=expires))
                await session.execute(update(AiContextDocument).where(AiContextDocument.id == result.document_id).values(expires_at=expires))
                if not result.duplicate:
                    await session.execute(update(AiContextSource).where(AiContextSource.id == result.source_id).values(is_active=body.eligible))
                return {"status": "DUPLICATE" if result.duplicate else "APPLIED"}
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
