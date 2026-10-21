"""Versioned cache lookup before semantic retrieval. Stores hashes, never prompts or credentials."""
from datetime import timedelta
from uuid import uuid4

from sqlalchemy import select
from sqlalchemy.exc import SQLAlchemyError

from app.db.base import utc_now
from app.models import AiEngagementAnalysis, AiExecution
from app.services.cache_manifest import context_manifest, model_manifest
from app.services.advisory_support import scoped_execution_key
from app.services.entitlement import require_entitlement
from app.services.errors import ErrorCode, ExecutionError
from app.services.recommendation_service import hash_json
from app.services.token_budget import lock_tenant


def request_identity(request, summary, prompt, settings):
    return dict(tenant=str(request.tenant_id), subject_type=request.subject_type,
        subject_id=request.external_subject_id, subject_version=request.subject_version,
        summary=hash_json(summary), retrieval_query=request.retrieval_query.strip(),
        top_k=request.top_k or settings.rag_default_top_k,
        source_types=sorted(set(request.source_types or ())),
        external_source_ids=sorted(set(request.external_source_ids or ())),
        prompt=dict(key=prompt.key, version=prompt.version, instruction=hash_json(prompt.instruction)),
        retrieval=dict(context_chars=settings.rag_max_context_chars, pool=settings.rag_candidate_pool_size,
            semantic_min_score=settings.rag_semantic_min_score,
            association_document_source_type=settings.association_document_source_type),
        output_max_chars=settings.engagement_max_rationale_chars, output_max_tokens=settings.engagement_max_output_tokens,
        policy_version=getattr(settings, 'usage_policy_version', 0))


class EngagementResultCache:
    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    @staticmethod
    def identity_filters(request):
        return (AiEngagementAnalysis.tenant_id == request.tenant_id,
            AiEngagementAnalysis.subject_type == request.subject_type,
            AiEngagementAnalysis.external_subject_id == request.external_subject_id,
            AiEngagementAnalysis.idempotency_key == request.idempotency_key)

    @staticmethod
    def check_replay(row, request_hash):
        if row is not None and row.request_fingerprint is not None:
            if row.request_fingerprint != request_hash:
                raise ExecutionError(ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT)
            return row
        return None  # Historical rows retain the previous context-aware replay path.

    async def replay(self, request, request_hash):
        if request.idempotency_key is None:
            return None
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions() as session:
                await require_entitlement(session, request.tenant_id)
                row = await session.scalar(select(AiEngagementAnalysis).where(*self.identity_filters(request)))
                return self.check_replay(row, request_hash)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None

    async def fingerprint(self, request, summary, prompt):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions() as session:
                entitlement = await require_entitlement(session, request.tenant_id)
                models = await model_manifest(session, entitlement)
                if models is None:
                    return None
                # Engagement has no approved uploaded-document allowlist, just like its real retriever.
                context = await context_manifest(session, request.tenant_id, request.source_types,
                    request.external_source_ids, excluded_source_type=self.settings.association_document_source_type)
                if context is None:
                    return None
                return hash_json(dict(request=request_identity(request, summary, prompt, self.settings),
                    context=context, models=models['models'], ttl=self.settings.engagement_cache_seconds,
                    policy=models['policy']))
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None

    async def find(self, request, fingerprint):
        if fingerprint is None or self.settings.engagement_cache_seconds == 0:
            return None
        try:
            async with self.database.sessions() as session:
                # Authorization can expire between manifest construction and result lookup.
                await require_entitlement(session, request.tenant_id)
                return await session.scalar(select(AiEngagementAnalysis).where(
                    AiEngagementAnalysis.tenant_id == request.tenant_id,
                    AiEngagementAnalysis.subject_type == request.subject_type,
                    AiEngagementAnalysis.external_subject_id == request.external_subject_id,
                    AiEngagementAnalysis.cache_fingerprint == fingerprint,
                    AiEngagementAnalysis.cache_expires_at > utc_now(),
                    AiEngagementAnalysis.created_at >= utc_now() - timedelta(seconds=self.settings.engagement_cache_seconds))
                    .order_by(AiEngagementAnalysis.created_at.desc()).limit(1))
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None

    async def bind(self, request, cached, request_hash, prompt):
        """Bind each caller key without another provider call or token reservation."""
        if request.idempotency_key is None:
            return cached
        try:
            async with self.database.sessions.begin() as session:
                # Serialize with normal execution admission, not with provider IO.
                await lock_tenant(session, request.tenant_id)
                await require_entitlement(session, request.tenant_id)
                existing = await session.scalar(select(AiEngagementAnalysis).where(*self.identity_filters(request)))
                replay = self.check_replay(existing, request_hash)
                if replay is not None:
                    return replay
                if existing is not None:
                    return None
                key = scoped_execution_key([request.subject_type, request.external_subject_id], request.idempotency_key)
                execution = await session.scalar(select(AiExecution).where(AiExecution.tenant_id == request.tenant_id,
                    AiExecution.capability == prompt.key, AiExecution.idempotency_key == key))
                if execution is not None:
                    if execution.request_fingerprint != request_hash:
                        raise ExecutionError(ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT)
                    # A provider may still own this key. Never steal or repeat its claim.
                    if execution.status in {"RUNNING", "PENDING"}:
                        raise ExecutionError(ErrorCode.ADVISORY_IN_PROGRESS, execution.id)
                    if execution.status in {"FAILED", "CANCELLED"} and execution.error_code:
                        raise ExecutionError(ErrorCode(execution.error_code), execution.id)
                    raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE, execution.id)
                now, identity = utc_now(), uuid4()
                if cached.cache_expires_at is None or cached.cache_expires_at <= now:
                    return None
                session.add(AiExecution(id=identity, tenant_id=request.tenant_id, capability=prompt.key,
                    provider_id=None, model_id=None, correlation_id=request.correlation_id, idempotency_key=key,
                    request_fingerprint=request_hash, context_fingerprint=cached.context_fingerprint,
                    retrieved_chunk_count=cached.retrieved_chunk_count, prompt_key=prompt.key, prompt_version=prompt.version,
                    status="SUCCEEDED", started_at=now, completed_at=now, input_tokens=0, output_tokens=0, total_tokens=0,
                    resolution_kind='CACHE',provider_attempts=0,policy_version=getattr(self.settings,'usage_policy_version',0)))
                await session.flush()
                row = AiEngagementAnalysis(id=uuid4(), tenant_id=request.tenant_id,
                    subject_type=request.subject_type, external_subject_id=request.external_subject_id,
                    subject_version=request.subject_version, execution_id=identity, idempotency_key=request.idempotency_key,
                    input_fingerprint=cached.input_fingerprint, request_fingerprint=request_hash,
                    cache_fingerprint=cached.cache_fingerprint, cache_expires_at=cached.cache_expires_at,
                    context_fingerprint=cached.context_fingerprint, retrieved_chunk_count=cached.retrieved_chunk_count,
                    prompt_key=prompt.key, prompt_version=prompt.version, engagement_level=cached.engagement_level,
                    rationale_text=cached.rationale_text, rationale_sha256=cached.rationale_sha256, created_at=now)
                session.add(row)
                await session.flush()
                return row
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None
