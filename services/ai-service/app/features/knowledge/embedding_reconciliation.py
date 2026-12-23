"""Fill missing vectors for the current embedding model in bounded background batches.

Missing rows are the durable work list: restarts resume without a new job table, and vectors of an older model
stay until Super Admin deletes that model. Tenant and feature checks are the same as ordinary indexing.
"""
import asyncio
from uuid import UUID

from sqlalchemy import exists, or_, select, text

from app.core.errors import ErrorCode, ExecutionError
from app.db.base import utc_now
from app.db.tenancy import tenant_scope
from app.features.entitlement.service import require_entitlement
from app.features.execution.embeddings import create_embedding_service
from app.features.execution.feature_scope import feature_scope
from app.features.execution.schemas import ExecutionRequest, Message
from app.features.knowledge.context_embeddings import DOCUMENT_EMBEDDING_BATCH, ContextEmbeddings, contextual_identity, embedding_text, with_context
from app.features.matching.match_unit_embeddings import MatchUnitEmbeddings
from app.models import AiContextChunk, AiContextDocument, AiContextSource, AiContextEmbedding
from app.models import AiMatchCandidate, AiMatchUnit, AiMatchUnitEmbedding
from app.providers.capacity import admitted
from app.providers.model_selector import ModelSelector, PostgresModelRepository, embedding_identity

BATCH_SIZE = 16
RECONCILE_LOCK = 419520261021


async def allowed_feature(session, tenant, capabilities):
    for capability in capabilities:
        try:
            await require_entitlement(session, tenant, capability=capability)
            return capability
        except ExecutionError as error:
            if error.code != ErrorCode.ENTITLEMENT_DENIED:
                raise
    return None


async def reconcile_tenant(database, settings, tenant, selection):
    identity = embedding_identity(selection)
    written = 0
    for feature, matching, source_type in (('AI_ACCESS', False, settings.association_document_source_type),
            ('ADVANCED_ANALYTICS', False, 'ENGAGEMENT_GUIDANCE'), ('B2B_NETWORKING', True, None)):
        async with database.sessions() as session:
            granted = await allowed_feature(session, tenant, (feature,))
            if granted is None:
                continue
            if matching:
                known = exists(select(AiMatchUnitEmbedding.unit_id).where(AiMatchUnitEmbedding.unit_id == AiMatchUnit.id,
                    AiMatchUnitEmbedding.model_id == selection.model_id, AiMatchUnitEmbedding.model_identity == identity))
                query = select(AiMatchUnit.id, AiMatchUnit.content).join(AiMatchCandidate,
                    AiMatchCandidate.id == AiMatchUnit.candidate_id).where(AiMatchCandidate.tenant_id == tenant,
                    AiMatchCandidate.is_active.is_(True),
                    or_(AiMatchCandidate.expires_at.is_(None), AiMatchCandidate.expires_at > utc_now()), ~known)
            else:
                contextual = source_type == settings.association_document_source_type
                index_identity = contextual_identity(identity) if contextual else identity
                known = exists(select(AiContextEmbedding.chunk_id).where(AiContextEmbedding.chunk_id == AiContextChunk.id,
                    AiContextEmbedding.model_id == selection.model_id, AiContextEmbedding.model_identity == index_identity))
                query = select(AiContextChunk.id, AiContextChunk.content).join(AiContextDocument,
                    AiContextDocument.id == AiContextChunk.document_id).join(AiContextSource,
                    AiContextSource.id == AiContextDocument.source_id).where(AiContextSource.tenant_id == tenant,
                    AiContextSource.is_active.is_(True), AiContextSource.source_type == source_type, AiContextDocument.is_active.is_(True),
                    or_(AiContextDocument.expires_at.is_(None), AiContextDocument.expires_at > utc_now()), ~known)
            if not matching and contextual:
                query = with_context(query)
            limit = DOCUMENT_EMBEDDING_BATCH if not matching and contextual else BATCH_SIZE
            rows = (await session.execute(query.order_by(query.selected_columns[0]).limit(limit))).all()
        if not matching and contextual:
            rows = [(key, embedding_text(text, title, prior)) for key, text, title, prior in rows]
        if not rows:
            continue
        with feature_scope(feature), admitted(tenant, background=True):
            model, actual_identity, vectors = await create_embedding_service(database, settings).embed_with_model(
                tenant, [content for _, content in rows], with_identity=True)
        if (model, actual_identity) != (selection.model_id, identity):
            continue  # Configuration changed; a later pass starts with its new identity.
        store = MatchUnitEmbeddings(database, settings) if matching else ContextEmbeddings(database, settings)
        await store.store(model, identity if matching else index_identity, [item for item, _ in rows], vectors)
        written += len(rows)
    return written


async def reconcile_once(database, settings, logger):
    connection = await database.conversation_locks.connect()
    try:
        locked = await connection.scalar(text('SELECT pg_try_advisory_lock(:key)'), {'key': RECONCILE_LOCK})
        await connection.commit()
        if not locked:
            return 0
        selection = await ModelSelector(PostgresModelRepository(database), settings).select(ExecutionRequest(
            tenant_id=UUID(int=0), capability='embedding.generate', correlation_id='embedding-reconciliation',
            messages=(Message(role='user', content='index metadata'),)))
        # Pin this pass to one vector space even if SA changes the selection between batches.
        runtime = settings.model_copy(update={'runtime_selection_override': {
            'chat': {'provider_code': selection.provider_code, 'model_code': selection.model_code},
            'embedding': {'provider_code': selection.provider_code, 'model_code': selection.model_code}}})
        written = 0
        for tenant in await database.schemas.scopes(database):
            with tenant_scope(tenant):
                try:
                    written += await reconcile_tenant(database, runtime, tenant, selection)
                except asyncio.CancelledError:
                    raise
                except Exception:
                    logger.warning('embedding_reconciliation_tenant_failed')
        return written
    finally:
        await connection.close()  # NullPool releases the session advisory lock.


async def reconciliation_loop(database, settings, logger):
    while True:
        await asyncio.sleep(settings.embedding_reconcile_seconds)
        try:
            count = await reconcile_once(database, settings, logger)
            if count:
                logger.info('embedding_reconciliation_written count=%d', count)
        except asyncio.CancelledError:
            raise
        except Exception:
            logger.warning('embedding_reconciliation_unavailable')
