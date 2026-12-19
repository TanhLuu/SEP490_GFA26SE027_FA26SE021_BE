"""Bounded embeddings with deployment selection, entitlement checks and shared admission."""
import json
import math
from uuid import uuid4

from app.features.execution.schemas import ExecutionRequest, Message
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.service import create_execution_service
from app.providers.model_selector import embedding_identity


def cosine(left, right):
    if not left or len(left) != len(right):
        raise ExecutionError(ErrorCode.INVALID_RESPONSE)
    # Scale first, avoiding overflow from malicious but finite provider numbers.
    a, b = max(abs(x) for x in left), max(abs(x) for x in right)
    if not a or not b:
        raise ExecutionError(ErrorCode.INVALID_RESPONSE)
    left, right = [x / a for x in left], [x / b for x in right]
    value = sum(x*y for x, y in zip(left, right)) / math.sqrt(sum(x*x for x in left)*sum(x*x for x in right))
    return max(0.0, min(1.0, value))


class EmbeddingService:
    def __init__(self, execution):
        self.execution = execution

    async def embed_with_model(self, tenant, texts, *, with_identity=False, document_query=False):
        if not 1 <= len(texts) <= 32 or any(not value.strip() or len(value) > 8000 for value in texts):
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
        # A batch stays within the execution byte bound even for multibyte profiles.
        byte_budget = 200000 // len(texts)
        texts = [value.encode("utf-8")[:byte_budget].decode("utf-8", errors="ignore") for value in texts]
        # Instructions help short topics but dilute full questions and literal codes.
        topic = (document_query and len(texts) == 1 and len(texts[0].split()) <= 4
                 and len(texts[0]) <= 120 and not any(c.isdigit() for c in texts[0]))
        request = ExecutionRequest(tenant_id=tenant, capability="embedding.generate", correlation_id=str(uuid4()),
            requested_max_output_tokens=1, messages=tuple(Message(role="user", content=value) for value in texts))
        from app.core.cache.redis_cache import cache_for
        database = getattr(self.execution, 'database', None)
        settings = getattr(self.execution, 'settings', None)
        cache = cache_for(database)
        ticket, selected = None, None
        expected_identity = None
        if cache is not None and cache.usable and settings.query_embedding_cache_seconds > 0:
            from app.features.entitlement.service import require_entitlement
            async with database.sessions() as session:
                entitlement = await require_entitlement(session, tenant)
            selected = await self.execution.selector.select(request)
            expected_identity = embedding_identity(selected)
            from app.features.execution.feature_scope import current_feature
            ticket = await cache.ticket(tenant, 'embedding', dict(feature=current_feature(),
                query_style='topic-v1' if topic else None, identity=expected_identity, texts=texts,
                subscription=entitlement.source_subscription_id,
                plan=entitlement.source_plan_version_id))
            cached = await cache.get(ticket)
            if isinstance(cached, list) and len(cached) == len(texts):
                try:
                    if any(not isinstance(vector, list) or not 1 <= len(vector) <= 8192 or
                           any(type(x) not in (int, float) or not math.isfinite(x) for x in vector) for vector in cached):
                        raise ValueError
                    for vector in cached:
                        cosine(cached[0], vector)
                    return (selected.model_id, expected_identity, cached) if with_identity else (selected.model_id, cached)
                except (ValueError, TypeError, ExecutionError):
                    pass
        # Derived caches must retain the selected model identity.
        # A batch is encoded by one selected model so vectors have the same space/dimension.
        result = (await self.execution.execute(request, document_topic=True) if topic
                  else await self.execution.execute(request))
        if result.status != "SUCCEEDED" or not result.content:
            raise ExecutionError(ErrorCode.INVALID_RESPONSE)
        try:
            vectors = json.loads(result.content)
            if not isinstance(vectors, list) or len(vectors) != len(texts):
                raise ValueError
            for vector in vectors:
                if not isinstance(vector, list) or not 1 <= len(vector) <= 8192 or any(
                        type(x) not in (float, int) or not math.isfinite(x) for x in vector):
                    raise ValueError
                cosine(vectors[0], vector)
            if result.model_id is None:
                raise ValueError
            if cache is not None and selected is not None and result.model_id == selected.model_id and result.embedding_identity == expected_identity:
                await cache.put(ticket, vectors, settings.query_embedding_cache_seconds)
            if with_identity:
                if not result.embedding_identity or len(result.embedding_identity) != 64:
                    raise ValueError
                return result.model_id, result.embedding_identity, vectors
            return result.model_id, vectors
        except (ValueError, TypeError, OverflowError):
            raise ExecutionError(ErrorCode.INVALID_RESPONSE) from None


def create_embedding_service(database, settings):
    return EmbeddingService(create_execution_service(database, settings))
