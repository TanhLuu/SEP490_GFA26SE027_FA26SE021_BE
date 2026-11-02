import hashlib
import json
from uuid import uuid4

from sqlalchemy import select, update
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.exc import SQLAlchemyError

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.models import AiMatchUnit, AiMatchCandidate, AiRecommendationResult, AiRecommendationRun
from app.features.matching.schemas import MatchRequest, PreparedMatch, RankedCandidate, Recommendation, RecommendationResponse
from app.core.errors import ErrorCode, ExecutionError
from app.features.matching.matching_service import MatchingService
from app.features.matching.matching_validation import prepare_match
from app.features.execution.feature_scope import MATCHING, scoped_feature


def hash_json(value) -> str:
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")).hexdigest()


def request_fingerprint(prepared: PreparedMatch) -> str:
    request = prepared.request
    identity = {"tenant_id": str(request.tenant_id), "subject_type": request.subject_type,
        "external_subject_id": request.external_subject_id, "subject_version": request.subject_version,
        "query_text": prepared.query_text, "top_k": prepared.top_k, "candidate_type": "COMPANY"}
    # Filters join the identity only when used, so existing idempotent runs keep their fingerprint.
    if request.candidate_id_prefix:
        identity["candidate_id_prefix"] = request.candidate_id_prefix
    if request.exclude_external_candidate_ids:
        identity["exclude_external_candidate_ids"] = sorted(request.exclude_external_candidate_ids)
    if request.subject_direction:
        identity["subject_direction"] = request.subject_direction
    return hash_json(identity)


def candidate_set_fingerprint(candidates: tuple[RankedCandidate, ...]) -> str:
    return hash_json([{"candidate_id": str(item.candidate_id), "external_candidate_id": item.external_candidate_id,
        "source_version": item.source_version, "profile_sha256": item.profile_sha256,
        "rank": item.rank, "score": item.score.hex(), "matched_unit_id": str(item.matched_unit_id) if item.matched_unit_id else None} for item in candidates])


class RecommendationService:
    """Atomic snapshots with bounded embedding reranking outside the persistence transaction."""
    def __init__(self, database: Database, settings: Settings):
        self.database, self.settings = database, settings
        self.matching = MatchingService(database, settings)

    @scoped_feature(MATCHING)
    async def recommend(self, request: MatchRequest) -> RecommendationResponse:
        from app.features.entitlement.usage_policy import effective_settings
        from app.features.matching.matching_rate import admit
        runtime = await effective_settings(self.database, self.settings)
        if request.owner_company_id.int == 0:
            raise ExecutionError(ErrorCode.MATCH_INVALID_INPUT)
        await admit(self.database, request.tenant_id, request.owner_company_id, runtime.matching_requests_per_company_minute)
        self.settings = runtime
        self.matching = MatchingService(self.database, runtime)
        prepared = prepare_match(request, self.settings)
        request = prepared.request
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
        try:
            semantic = await self.matching.semantic_snapshot(prepared)
            kind = "EMBEDDING_COSINE" if semantic is not None else "LEXICAL_FTS"
            reason = "SEMANTIC_MATCH" if semantic is not None else "LEXICAL_MATCH"
            async with self.database.sessions.begin() as session:
                # A bounded local transaction: PostgreSQL ranks one eligible
                # snapshot; claim/results/completion commit or roll back together.
                if semantic is None:
                    candidates = await self.matching.rank(session, prepared)
                else:
                    before, candidates = semantic
                    current = await self.matching.pool(session, prepared)
                    if before != current:
                        raise ExecutionError(ErrorCode.RECOMMENDATION_IDEMPOTENCY_CONFLICT)
                request_hash = request_fingerprint(prepared)
                set_hash = candidate_set_fingerprint(candidates)
                if semantic is not None:
                    set_hash = hash_json({"kind": kind, "candidates": set_hash})
                identity = uuid4()
                inserted = await session.scalar(insert(AiRecommendationRun).values(
                    id=identity, tenant_id=request.tenant_id, subject_type=request.subject_type,
                    external_subject_id=request.external_subject_id, subject_version=request.subject_version,
                    query_sha256=hashlib.sha256(prepared.query_text.encode("utf-8")).hexdigest(),
                    request_fingerprint=request_hash, candidate_set_fingerprint=set_hash,
                    idempotency_key=request.idempotency_key, top_k=prepared.top_k,
                    status="RUNNING", candidate_count=len(candidates), started_at=utc_now(),
                ).on_conflict_do_nothing(
                    index_elements=[AiRecommendationRun.tenant_id, AiRecommendationRun.subject_type,
                                    AiRecommendationRun.external_subject_id, AiRecommendationRun.idempotency_key],
                    index_where=AiRecommendationRun.idempotency_key.is_not(None),
                ).returning(AiRecommendationRun.id))
                duplicate = inserted is None
                if duplicate:
                    # ON CONFLICT waits for the winner's atomic commit; this next
                    # READ COMMITTED statement sees its complete results.
                    existing = await session.scalar(select(AiRecommendationRun).where(
                        AiRecommendationRun.tenant_id == request.tenant_id,
                        AiRecommendationRun.subject_type == request.subject_type,
                        AiRecommendationRun.external_subject_id == request.external_subject_id,
                        AiRecommendationRun.idempotency_key == request.idempotency_key,
                    ))
                    if existing is None or existing.status != "SUCCEEDED":
                        raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
                    if existing.request_fingerprint != request_hash or existing.candidate_set_fingerprint != set_hash:
                        raise ExecutionError(ErrorCode.RECOMMENDATION_IDEMPOTENCY_CONFLICT)
                    identity = existing.id
                else:
                    session.add_all([AiRecommendationResult(recommendation_run_id=identity,
                        candidate_id=item.candidate_id, rank=item.rank, score=item.score,
                        score_kind=kind, reason_code=reason, matched_unit_id=item.matched_unit_id) for item in candidates])
                    await session.flush()
                    await session.execute(update(AiRecommendationRun).where(
                        AiRecommendationRun.id == identity, AiRecommendationRun.tenant_id == request.tenant_id,
                    ).values(status="SUCCEEDED", completed_at=utc_now(), updated_at=utc_now()))
                # Even replay lookup scopes both run and candidate tenant; no
                # public/unscoped history fetch and no projection body response.
                rows = (await session.execute(select(
                    AiMatchCandidate.id.label("candidate_id"), AiMatchCandidate.external_candidate_id,
                    AiMatchCandidate.candidate_type, AiMatchCandidate.source_version,
                    AiMatchCandidate.display_name, AiRecommendationResult.rank,
                    AiRecommendationResult.id.label("recommendation_result_id"),
                    AiRecommendationResult.score, AiRecommendationResult.score_kind,
                    AiRecommendationResult.reason_code, AiRecommendationResult.matched_unit_id,
                    AiMatchUnit.external_post_id.label("matched_post_id"),
                    AiMatchUnit.post_version.label("matched_post_version"),
                ).select_from(AiRecommendationResult).join(AiRecommendationRun).join(
                    AiMatchCandidate, AiRecommendationResult.candidate_id == AiMatchCandidate.id,
                ).outerjoin(AiMatchUnit, AiMatchUnit.id == AiRecommendationResult.matched_unit_id).where(AiRecommendationRun.id == identity,
                        AiRecommendationRun.tenant_id == request.tenant_id,
                        AiMatchCandidate.tenant_id == request.tenant_id,
                        AiMatchCandidate.candidate_type == "COMPANY",
                ).order_by(AiRecommendationResult.rank))).mappings().all()
                if len(rows) != len(candidates):
                    raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
                return RecommendationResponse(identity, request.tenant_id, request.subject_type,
                    request.external_subject_id, request.subject_version, duplicate, len(rows),
                    tuple(Recommendation(**row) for row in rows))
        except SQLAlchemyError:
            # Expected DB failures roll back the entire run/results. No partial
            # success, durable raw query, raw SQL error or provider retry payload.
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE) from None
