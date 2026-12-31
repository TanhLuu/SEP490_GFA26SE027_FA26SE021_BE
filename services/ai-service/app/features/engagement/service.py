import json
from datetime import timedelta

from pydantic import ValidationError

from app.core.config import Settings
from app.db.session import Database
from app.db.base import utc_now
from app.models import AiEngagementAnalysis
from app.prompts.registry import PROMPTS
from app.features.advisory.schemas import EngagementRequest, EngagementResult
from app.features.knowledge.schemas import GroundedExecutionRequest, RetrievalRequest
from app.features.execution.schemas import ExecutionRequest, Message
from app.features.execution.advisory_support import data_block, find_result, normalized_text, scoped_execution_key, sha, validate_request
from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement.engagement_cache import EngagementResultCache, request_identity
from app.features.execution.grounded_execution import GroundedExecutionService, create_grounded_execution_service
from app.features.execution.output_validation import EngagementAnalysisOutputValidator
from app.features.matching.service import hash_json
from app.features.execution.feature_scope import ANALYSIS, scoped_feature


class EngagementAnalysisService:
    """Advisory derived labels, never authoritative interaction/outcome state."""
    def __init__(self, database: Database, grounded: GroundedExecutionService, settings: Settings):
        self.database, self.grounded, self.settings = database, grounded, settings
        self.cache = EngagementResultCache(database, settings)

    @scoped_feature(ANALYSIS)
    async def analyze(self, request: EngagementRequest) -> EngagementResult:
        from copy import copy
        from app.features.execution.runtime_settings import pin_settings
        runtime = pin_settings(self.settings)
        service = copy(self)
        service.settings = runtime
        service.cache = EngagementResultCache(self.database, runtime)
        service.grounded = copy(self.grounded)
        service.grounded.settings = runtime
        service.grounded.execution = copy(self.grounded.execution)
        service.grounded.execution.settings = runtime
        from uuid import UUID
        import hashlib
        from app.features.assistant.conversations import ConversationService
        identity = UUID(bytes=hashlib.sha256(("engagement:" + str(request.tenant_id) + ":" +
            request.subject_type + ":" + request.external_subject_id).encode()).digest()[:16])
        # Recheck the cache after the winning request persists. No open transaction spans model IO.
        async with ConversationService(self.database, runtime).serialized(identity,
                timeout=self.settings.provider_timeout_seconds + self.settings.conversation_lock_timeout_seconds):
            return await service._analyze(request)

    async def _analyze(self, request: EngagementRequest) -> EngagementResult:
        request = validate_request(request, EngagementRequest, ErrorCode.ENGAGEMENT_INVALID_INPUT)
        summary = normalized_text(request.interaction_summary, self.settings.engagement_max_input_chars, self.settings, ErrorCode.ENGAGEMENT_INVALID_INPUT)
        assessment_mode = request.subject_type == "MEMBERSHIP_ASSESSMENT"
        from app.features.engagement.member_assessment import assessment_facts, care_points, MemberAssessmentOutputValidator, response_schema
        facts = assessment_facts(summary) if assessment_mode else None
        prompt = PROMPTS["member.assessment"] if assessment_mode else PROMPTS["engagement.analysis"]
        # A member's support summary is written from its own figures only, so it looks up no profile or document:
        # one that was missing or just expired must not stop the analysis.
        retrieval = None if assessment_mode else self.retrieval(request)
        request = request.model_copy(update=dict(retrieval_query=retrieval.query, source_types=retrieval.source_types,
            external_source_ids=retrieval.external_source_ids) if retrieval else
            dict(retrieval_query=None, top_k=None, source_types=None, external_source_ids=None))
        execution_fields = dict(tenant_id=request.tenant_id, correlation_id=request.correlation_id, capability=prompt.key,
            idempotency_key=scoped_execution_key([request.subject_type, request.external_subject_id], request.idempotency_key),
            requested_max_output_tokens=self.settings.engagement_max_output_tokens)
        try:
            question = Message(role="user", content=data_block("INTERACTION", care_points(facts) if assessment_mode else {
                "subject_type": request.subject_type, "external_subject_id": request.external_subject_id,
                "subject_version": request.subject_version, "summary": summary}))
            command = (ExecutionRequest(**execution_fields, messages=(Message(role="system", content=prompt.instruction), question))
                if assessment_mode else GroundedExecutionRequest(**execution_fields, messages=(question,),
                    retrieval_query=request.retrieval_query, top_k=request.top_k, source_types=request.source_types,
                    external_source_ids=request.external_source_ids))
        except ValidationError:
            raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None
        request_hash = hash_json(request_identity(request, summary, prompt, self.settings))
        replay = await self.cache.replay(request, request_hash)
        if replay is not None:
            return self.response(replay, True)
        cache_hash = await self.cache.fingerprint(request, summary, prompt) if self.settings.engagement_cache_seconds else None
        cached = await self.cache.find(request, cache_hash)
        if cached is not None:
            bound = await self.cache.bind(request, cached, request_hash, prompt)
            if bound is not None:
                return self.response(bound, True)
        # Reject exhausted allowances before retrieval can call the embedding model.
        # Execution admission repeats this check under the same lock before creating a running analysis.
        from app.db.tenant_lock import lock_tenant
        from app.features.entitlement.service import require_entitlement
        from app.features.entitlement.usage_meter import require_analysis_capacity
        async with self.database.sessions.begin() as session:
            await lock_tenant(session, request.tenant_id)
            entitlement = await require_entitlement(session, request.tenant_id)
            await require_analysis_capacity(session, request.tenant_id, entitlement)
        augmented, grounding = (command, None) if assessment_mode else await self.grounded.prepare(command, prompt=prompt)
        # The evidence of a support summary is the member's figures themselves.
        context_fingerprint = grounding.context_fingerprint if grounding else hash_json(facts)
        if cache_hash is not None and cache_hash != await self.cache.fingerprint(request, summary, prompt):
            cache_hash = None  # Context/policy changed during retrieval; do not publish a reusable cache entry.
        fingerprint = hash_json({"tenant_id": str(request.tenant_id), "subject_type": request.subject_type,
            "external_subject_id": request.external_subject_id, "subject_version": request.subject_version,
            "summary_sha256": sha(summary), "retrieval_query": request.retrieval_query,
            "top_k": grounding.top_k if grounding else None, "source_types": request.source_types,
            "context_fingerprint": context_fingerprint, "prompt_key": prompt.key, "prompt_version": prompt.version})
        model = AiEngagementAnalysis
        filters = [model.tenant_id == request.tenant_id, model.subject_type == request.subject_type,
                   model.external_subject_id == request.external_subject_id, model.idempotency_key == request.idempotency_key]
        if request.idempotency_key is not None:
            existing = await find_result(self.database, model, filters, fingerprint, ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT,
                tenant_id=request.tenant_id, caller_fingerprint=request_hash)
            if existing is not None:
                return self.response(existing, True)

        async def persist(session, execution_id, content):
            value = json.loads(content)  # Already strictly validated/normalized.
            rationale = "\n".join(value["suggested_actions"]) if assessment_mode else value["rationale"]
            session.add(model(tenant_id=request.tenant_id, subject_type=request.subject_type,
                external_subject_id=request.external_subject_id, subject_version=request.subject_version,
                execution_id=execution_id, idempotency_key=request.idempotency_key, input_fingerprint=fingerprint,
                request_fingerprint=request_hash, cache_fingerprint=cache_hash,
                cache_expires_at=utc_now() + timedelta(seconds=self.settings.engagement_cache_seconds) if cache_hash else None,
                context_fingerprint=context_fingerprint, retrieved_chunk_count=grounding.retrieved_chunk_count if grounding else 0,
                prompt_key=prompt.key, prompt_version=prompt.version, engagement_level="UNKNOWN" if assessment_mode else value["engagement_level"],
                rationale_text=rationale, rationale_sha256=sha(rationale),
                assessment_json=value if assessment_mode else None))

        try:
            execution = await self.grounded.execution.execute(augmented, grounding=grounding, prompt=prompt,
                validator=(MemberAssessmentOutputValidator(facts, self.settings.engagement_max_rationale_chars) if assessment_mode else
                    EngagementAnalysisOutputValidator(self.settings.engagement_max_rationale_chars, vietnamese=True)), success_writer=persist,
                **({'response_schema': response_schema(facts)} if assessment_mode else {}),
                request_identity=request_hash)
        except ExecutionError as failure:
            if failure.code == ErrorCode.IDEMPOTENCY_CONFLICT:
                raise ExecutionError(ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT, failure.execution_id) from None
            raise
        row = await find_result(self.database, model, [model.tenant_id == request.tenant_id, model.execution_id == execution.execution_id],
            fingerprint, ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT, tenant_id=request.tenant_id,
            execution_id=execution.execution_id, timeout=self.settings.provider_timeout_seconds + 2,
            caller_fingerprint=request_hash)
        return self.response(row, execution.duplicate)

    def retrieval(self, request: EngagementRequest) -> RetrievalRequest:
        try:
            # Checked even when an earlier result can be reused.
            retrieval = RetrievalRequest(tenant_id=request.tenant_id, query=request.retrieval_query,
                top_k=request.top_k, source_types=request.source_types, external_source_ids=request.external_source_ids)
        except ValidationError:
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT) from None
        if (retrieval.top_k or self.settings.rag_default_top_k) > self.settings.rag_max_top_k:
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
        return retrieval

    @staticmethod
    def response(row, duplicate):
        return EngagementResult(row.id, row.execution_id, row.engagement_level, row.rationale_text,
            row.rationale_sha256, row.context_fingerprint, row.retrieved_chunk_count, duplicate, getattr(row, 'assessment_json', None))


def create_engagement_analysis_service(database: Database, settings: Settings):
    return EngagementAnalysisService(database, create_grounded_execution_service(database, settings), settings)
