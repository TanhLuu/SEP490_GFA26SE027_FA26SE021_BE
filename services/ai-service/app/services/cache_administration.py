"""SA cache operations. Token accounting, conversation history and original documents are untouched."""
import logging
from sqlalchemy import delete, text

from app.api.dependencies.service_auth import BoundaryError
from app.models.usage_policy import AiSharedAnswer
from app.models.cache_reset import AiCacheReset
from app.db.base import utc_now
from app.db.tenancy import across_associations
from app.services.usage_policy import persistence_boundary
from app.services.assistant_cache import AssistantAnswerCache
from app.services.hybrid_context_retriever import QueryEmbeddingCache
from app.services.redis_cache import cache_for

log = logging.getLogger(__name__)


class CacheAdministration:
    def __init__(self, database):
        self.database = database

    async def status(self, tenant=None):
        cache = cache_for(self.database)
        return await cache.status(tenant) if cache else dict(enabled=False, available=False,
            hits=0, misses=0, writes=0, errors=0, process_errors=0,
            statistics_scope='all' if tenant is None else 'tenant')

    @persistence_boundary
    async def reset(self, body):
        cache = cache_for(self.database)
        async with self.database.sessions.begin() as session:
            # Bounded control I/O only, never a provider request while holding this lock.
            lock = int.from_bytes(body.request_id.bytes[:8], 'big', signed=True)
            await session.execute(text('SELECT pg_advisory_xact_lock(:key)'), {'key': lock})
            old = await session.get(AiCacheReset, body.request_id)
            if old is not None:
                if old.tenant_id != body.tenant_id or old.actor_account_id != body.actor_account_id:
                    raise BoundaryError('AI_CACHE_RESET_CONFLICT', 409)
                return dict(cleared=True, tenant_id=old.tenant_id, request_id=old.id, duplicate=True)
            if cache is not None and cache.enabled and not await cache.invalidate(body.tenant_id):
                raise BoundaryError('AI_CACHE_UNAVAILABLE', 503)
            statement = delete(AiSharedAnswer)
            if body.tenant_id is not None:
                statement = statement.where(AiSharedAnswer.tenant_id == body.tenant_id)
            await across_associations(session, lambda: session.execute(statement), include_public=True)
            session.add(AiCacheReset(id=body.request_id, tenant_id=body.tenant_id,
                                    actor_account_id=body.actor_account_id, created_at=utc_now()))
        AssistantAnswerCache.clear()
        QueryEmbeddingCache._entries.clear()
        log.info('ai_cache_reset actor=%s tenant=%s request=%s', body.actor_account_id,
                 body.tenant_id or 'all', body.request_id)
        return dict(cleared=True, tenant_id=body.tenant_id, request_id=body.request_id, duplicate=False)
