from pydantic import ValidationError
from sqlalchemy import select, or_
from sqlalchemy.exc import SQLAlchemyError

from app.core.config import Settings
from app.db.session import Database
from app.models import AiExecution, AiMatchCandidate, AiMatchUnit, AiRecommendationExplanation, AiRecommendationResult, AiRecommendationRun
from app.prompts.registry import PROMPTS
from app.features.advisory.schemas import ExplanationRequest, ExplanationResult
from app.features.execution.schemas import ExecutionRequest, Message
from app.features.execution.advisory_support import data_block, find_result, scoped_execution_key, sha, validate_request
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.service import ExecutionService, create_execution_service
from app.features.matching.matching_validation import normalize_match_text
from app.features.execution.output_validation import RecommendationExplanationOutputValidator
from app.features.matching.service import hash_json
from app.features.execution.feature_scope import MATCHING, scoped_feature


async def explanation_execution_key(database, request, fingerprint, capability):
    """Reuse a live attempt; a later explicit request may retry a terminal failure.

    Successes stay under the stable explanation key. Failed attempts are not a permanent
    negative cache; concurrent retries derive the same successor key and spend once.
    """
    base = scoped_execution_key(str(request.recommendation_result_id), request.idempotency_key)
    if base is None:
        return None
    try:
        async with database.sessions() as session:
            latest = await session.scalar(select(AiExecution).where(
                AiExecution.tenant_id == request.tenant_id, AiExecution.capability == capability,
                or_(AiExecution.idempotency_key == base, AiExecution.idempotency_key.like(base + ":retry:%")))
                .order_by(AiExecution.created_at.desc(), AiExecution.id.desc()).limit(1))
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None
    if latest is None:
        return base
    if latest.request_fingerprint != fingerprint:
        raise ExecutionError(ErrorCode.EXPLANATION_IDEMPOTENCY_CONFLICT)
    if latest.status in {"FAILED", "CANCELLED"}:
        return base + ":retry:" + latest.id.hex
    return latest.idempotency_key


class RecommendationExplanationService:
    def __init__(self, database: Database, execution: ExecutionService, settings: Settings):
        self.database, self.execution, self.settings = database, execution, settings

    @scoped_feature(MATCHING)
    async def explain(self, request: ExplanationRequest) -> ExplanationResult:
        request = validate_request(request, ExplanationRequest, ErrorCode.EXPLANATION_INVALID_INPUT)
        prompt = PROMPTS["recommendation.explanation"]
        if request.idempotency_key is not None:
            # A caller's key is stable per evidence snapshot; it holds per prompt contract, so a new
            # prompt version writes a new explanation instead of conflicting with the old one.
            key = f"{request.idempotency_key}:{prompt.version}"
            request = request.model_copy(update={"idempotency_key": key if len(key) <= 128 else sha(key)})
        try:
            subject = normalize_match_text(request.subject_text, self.settings)
        except ExecutionError:
            raise ExecutionError(ErrorCode.EXPLANATION_INVALID_INPUT) from None
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions() as session:
                from app.features.entitlement.service import require_entitlement
                await require_entitlement(session, request.tenant_id)
                snapshot = (await session.execute(select(AiRecommendationRun, AiRecommendationResult, AiMatchCandidate)
                    .join(AiRecommendationResult, AiRecommendationResult.recommendation_run_id == AiRecommendationRun.id)
                    .join(AiMatchCandidate, AiMatchCandidate.id == AiRecommendationResult.candidate_id).where(
                        AiRecommendationRun.id == request.recommendation_run_id,
                        AiRecommendationRun.tenant_id == request.tenant_id,
                        AiRecommendationRun.status == "SUCCEEDED",
                        AiRecommendationResult.id == request.recommendation_result_id,
                        AiMatchCandidate.tenant_id == request.tenant_id))).one_or_none()
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.ADVISORY_PERSISTENCE_UNAVAILABLE) from None
        if snapshot is None:
            raise ExecutionError(ErrorCode.EXPLANATION_INVALID_INPUT)
        run, result, candidate = snapshot
        if getattr(result, "matched_unit_id", None) is not None:
            async with self.database.sessions() as session:
                unit = await session.scalar(select(AiMatchUnit).where(AiMatchUnit.id == result.matched_unit_id,
                    AiMatchUnit.candidate_id == candidate.id))
            if (unit is None or request.matched_post_id is None
                    or str(request.matched_post_id) != unit.external_post_id
                    or request.matched_post_version != unit.post_version):
                raise ExecutionError(ErrorCode.EXPLANATION_INVALID_INPUT)
        from app.db.base import utc_now
        if not candidate.is_active or (candidate.expires_at is not None and candidate.expires_at <= utc_now()):
            raise ExecutionError(ErrorCode.EXPLANATION_INVALID_INPUT)
        if sha(subject) != run.query_sha256:
            raise ExecutionError(ErrorCode.EXPLANATION_SUBJECT_MISMATCH)
        evidence_profile = request.matched_post_text or candidate.profile_text
        if len(subject) + len(evidence_profile) + len(candidate.display_name or "") > self.settings.explanation_max_input_chars:
            raise ExecutionError(ErrorCode.EXPLANATION_INVALID_INPUT)
        fingerprint = hash_json({"tenant_id": str(request.tenant_id), "run_id": str(run.id), "result_id": str(result.id),
            "query_sha256": run.query_sha256, "candidate_id": str(candidate.id), "source_version": candidate.source_version,
            "profile_sha256": candidate.profile_sha256, "display_name": candidate.display_name,
            "rank": result.rank, "score": result.score.hex(), "score_kind": result.score_kind, "reason_code": result.reason_code,
            "prompt_key": prompt.key, "prompt_version": prompt.version, "matched_post_sha256": sha(request.matched_post_text) if request.matched_post_text else None})
        model = AiRecommendationExplanation
        filters = [model.tenant_id == request.tenant_id, model.recommendation_result_id == result.id,
                   model.idempotency_key == request.idempotency_key]
        if request.idempotency_key is not None:
            existing = await find_result(self.database, model, filters, fingerprint, ErrorCode.EXPLANATION_IDEMPOTENCY_CONFLICT, tenant_id=request.tenant_id)
            if existing is not None:
                return self.response(existing, True)
        execution_key = await explanation_execution_key(self.database, request, fingerprint, prompt.key)
        try:
            command = ExecutionRequest(tenant_id=request.tenant_id, capability=prompt.key, correlation_id=request.correlation_id,
                idempotency_key=execution_key,
                messages=(Message(role="system", content=prompt.instruction),
                    Message(role="user", content=data_block("SUBJECT", subject)),
                    Message(role="user", content=data_block("CANDIDATE", {"rank": result.rank, "score": result.score,
                        "score_kind": result.score_kind, "reason_code": result.reason_code,
                        "display_name": candidate.display_name, "profile_text": evidence_profile, "source_version": candidate.source_version}))))
        except ValidationError:
            raise ExecutionError(ErrorCode.EXPLANATION_INVALID_INPUT) from None

        async def persist(session, execution_id, content):
            # Only normalized approved output, never source text or envelope.
            session.add(model(tenant_id=request.tenant_id, recommendation_run_id=run.id, recommendation_result_id=result.id,
                execution_id=execution_id, idempotency_key=request.idempotency_key, input_fingerprint=fingerprint,
                prompt_key=prompt.key, prompt_version=prompt.version, explanation_text=content, explanation_sha256=sha(content)))

        try:
            execution = await self.execution.execute(command, prompt=prompt,
                validator=RecommendationExplanationOutputValidator(self.settings.explanation_max_output_chars, ErrorCode.EXPLANATION_INVALID_RESPONSE,
                    evidence="\n".join((subject, evidence_profile, candidate.display_name or "", repr(result.score)))),
                success_writer=persist, request_identity=fingerprint, repair_invalid_output=True)
        except ExecutionError as failure:
            if failure.code == ErrorCode.IDEMPOTENCY_CONFLICT:
                raise ExecutionError(ErrorCode.EXPLANATION_IDEMPOTENCY_CONFLICT, failure.execution_id) from None
            raise
        row = await find_result(self.database, model, [model.tenant_id == request.tenant_id, model.execution_id == execution.execution_id],
            fingerprint, ErrorCode.EXPLANATION_IDEMPOTENCY_CONFLICT, tenant_id=request.tenant_id,
            execution_id=execution.execution_id, timeout=self.settings.provider_timeout_seconds + 2)
        return self.response(row, execution.duplicate)

    @staticmethod
    def response(row, duplicate):
        return ExplanationResult(row.id, row.execution_id, row.explanation_text, row.explanation_sha256, duplicate)


def create_recommendation_explanation_service(database: Database, settings: Settings):
    return RecommendationExplanationService(database, create_execution_service(database, settings), settings)
