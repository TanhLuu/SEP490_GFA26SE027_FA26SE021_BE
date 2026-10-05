import json

from pydantic import ValidationError

from app.core.config import Settings
from app.db.session import Database
from app.models import AiEngagementAnalysis
from app.prompts.registry import PROMPTS
from app.schemas.advisory import EngagementRequest, EngagementResult
from app.schemas.context import GroundedExecutionRequest
from app.schemas.execution import Message
from app.services.advisory_support import data_block, find_result, normalized_text, scoped_execution_key, sha, validate_request
from app.services.errors import ErrorCode, ExecutionError
from app.services.grounded_execution import GroundedExecutionService, create_grounded_execution_service
from app.services.output_validation import EngagementAnalysisOutputValidator
from app.services.recommendation_service import hash_json


class EngagementAnalysisService:
    """Advisory derived labels, never authoritative interaction/outcome state."""
    def __init__(self, database: Database, grounded: GroundedExecutionService, settings: Settings):
        self.database, self.grounded, self.settings = database, grounded, settings

    async def analyze(self, request: EngagementRequest) -> EngagementResult:
        request = validate_request(request, EngagementRequest, ErrorCode.ENGAGEMENT_INVALID_INPUT)
        summary = normalized_text(request.interaction_summary, self.settings.engagement_max_input_chars, self.settings, ErrorCode.ENGAGEMENT_INVALID_INPUT)
        prompt = PROMPTS["engagement.analysis"]
        try:
            command = GroundedExecutionRequest(**request.model_dump(exclude={"subject_type", "external_subject_id", "subject_version", "interaction_summary", "idempotency_key"}),
                capability=prompt.key, idempotency_key=scoped_execution_key([request.subject_type, request.external_subject_id], request.idempotency_key),
                messages=(Message(role="user", content=data_block("INTERACTION", {
                    "subject_type": request.subject_type, "external_subject_id": request.external_subject_id,
                    "subject_version": request.subject_version, "summary": summary})),))
        except ValidationError:
            raise ExecutionError(ErrorCode.ENGAGEMENT_INVALID_INPUT) from None
        augmented, grounding = await self.grounded.prepare(command, prompt=prompt)
        fingerprint = hash_json({"tenant_id": str(request.tenant_id), "subject_type": request.subject_type,
            "external_subject_id": request.external_subject_id, "subject_version": request.subject_version,
            "summary_sha256": sha(summary), "retrieval_query": grounding.retrieval_query,
            "top_k": grounding.top_k, "source_types": grounding.source_types,
            "context_fingerprint": grounding.context_fingerprint, "prompt_key": prompt.key, "prompt_version": prompt.version})
        model = AiEngagementAnalysis
        filters = [model.tenant_id == request.tenant_id, model.subject_type == request.subject_type,
                   model.external_subject_id == request.external_subject_id, model.idempotency_key == request.idempotency_key]
        if request.idempotency_key is not None:
            existing = await find_result(self.database, model, filters, fingerprint, ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT, tenant_id=request.tenant_id)
            if existing is not None:
                return self.response(existing, True)

        async def persist(session, execution_id, content):
            value = json.loads(content)  # Already strictly validated/normalized.
            session.add(model(tenant_id=request.tenant_id, subject_type=request.subject_type,
                external_subject_id=request.external_subject_id, subject_version=request.subject_version,
                execution_id=execution_id, idempotency_key=request.idempotency_key, input_fingerprint=fingerprint,
                context_fingerprint=grounding.context_fingerprint, retrieved_chunk_count=grounding.retrieved_chunk_count,
                prompt_key=prompt.key, prompt_version=prompt.version, engagement_level=value["engagement_level"],
                rationale_text=value["rationale"], rationale_sha256=sha(value["rationale"])))

        try:
            execution = await self.grounded.execution.execute(augmented, grounding=grounding, prompt=prompt,
                validator=EngagementAnalysisOutputValidator(self.settings.engagement_max_rationale_chars), success_writer=persist)
        except ExecutionError as failure:
            if failure.code == ErrorCode.IDEMPOTENCY_CONFLICT:
                raise ExecutionError(ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT, failure.execution_id) from None
            raise
        row = await find_result(self.database, model, [model.tenant_id == request.tenant_id, model.execution_id == execution.execution_id],
            fingerprint, ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT, tenant_id=request.tenant_id,
            execution_id=execution.execution_id, timeout=self.settings.provider_timeout_seconds + 2)
        return self.response(row, execution.duplicate)

    @staticmethod
    def response(row, duplicate):
        return EngagementResult(row.id, row.execution_id, row.engagement_level, row.rationale_text,
            row.rationale_sha256, row.context_fingerprint, row.retrieved_chunk_count, duplicate)


def create_engagement_analysis_service(database: Database, settings: Settings):
    return EngagementAnalysisService(database, create_grounded_execution_service(database, settings), settings)
