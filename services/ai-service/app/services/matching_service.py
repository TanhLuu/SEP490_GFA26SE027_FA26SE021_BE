from sqlalchemy import Text, cast, func, literal_column, or_, select
from sqlalchemy.exc import SQLAlchemyError
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import Settings
from app.db.session import Database
from app.models import AiMatchCandidate
from app.schemas.matching import MatchRequest, PreparedMatch, RankedCandidate
from app.services.errors import ErrorCode, ExecutionError
from app.services.matching_validation import prepare_match


class MatchingService:
    """Deterministic PostgreSQL lexical ranking; no run persistence or LLM."""
    def __init__(self, database: Database, settings: Settings):
        self.database, self.settings = database, settings

    def statement(self, prepared: PreparedMatch, *, semantic_pool=False):
        request = prepared.request
        simple = literal_column("'simple'::regconfig")
        # plainto_tsquery ANDs every word, so a natural-language need would only match a
        # profile containing all of them. OR the same lexemes instead: a candidate matching
        # some terms is eligible and ts_rank_cd still ranks fuller matches higher.
        words = cast(func.plainto_tsquery(simple, prepared.query_text), Text)
        query = func.to_tsquery(simple, func.replace(words, " & ", " | "))
        score = func.ts_rank_cd(AiMatchCandidate.search_vector, query).label("score")
        return select(AiMatchCandidate.id.label("candidate_id"), AiMatchCandidate.external_candidate_id,
            AiMatchCandidate.candidate_type, AiMatchCandidate.source_version,
            AiMatchCandidate.display_name, AiMatchCandidate.profile_sha256, score,
            *([AiMatchCandidate.profile_text] if semantic_pool else []),
        ).where(
            AiMatchCandidate.tenant_id == prepared.request.tenant_id,
            AiMatchCandidate.candidate_type == "COMPANY", AiMatchCandidate.is_active.is_(True),
            or_(AiMatchCandidate.expires_at.is_(None), AiMatchCandidate.expires_at > func.now()),
            *([] if semantic_pool else [AiMatchCandidate.search_vector.op("@@")(query), score > 0]),
            *([AiMatchCandidate.external_candidate_id.startswith(request.candidate_id_prefix, autoescape=True)]
              if request.candidate_id_prefix else []),
            *([AiMatchCandidate.external_candidate_id.not_in(request.exclude_external_candidate_ids)]
              if request.exclude_external_candidate_ids else []),
        ).order_by(score.desc(), AiMatchCandidate.external_candidate_id,
                   AiMatchCandidate.source_version, AiMatchCandidate.id).limit(31 if semantic_pool else prepared.top_k)

    async def rank(self, session: AsyncSession, prepared: PreparedMatch) -> tuple[RankedCandidate, ...]:
        rows = (await session.execute(self.statement(prepared))).mappings().all()
        return tuple(RankedCandidate(**row, rank=index) for index, row in enumerate(rows, 1))

    async def match(self, request: MatchRequest) -> tuple[RankedCandidate, ...]:
        prepared = prepare_match(request, self.settings)  # Validate before any DB work.
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE)
        try:
            async with self.database.sessions() as session:
                return await self.rank(session, prepared)
        except SQLAlchemyError:
            raise ExecutionError(ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE) from None

    async def semantic_snapshot(self, prepared):
        """Provider work occurs after the short candidate read, never inside a DB transaction."""
        from app.services.embeddings import create_embedding_service, cosine
        from app.services.entitlement import require_entitlement
        async with self.database.sessions() as session:
            try:
                await require_entitlement(session, prepared.request.tenant_id)
            except ExecutionError as error:
                if error.code != ErrorCode.ENTITLEMENT_DENIED:
                    raise
                return None
            rows = tuple(dict(row) for row in (await session.execute(
                self.statement(prepared, semantic_pool=True))).mappings().all())
        if not rows:
            return None
        try:
            vectors = await create_embedding_service(self.database, self.settings).embed(prepared.request.tenant_id,
                [prepared.query_text[:8000], *(row["profile_text"][:8000] for row in rows)])
        except ExecutionError as error:
            if error.code == ErrorCode.MODEL_NOT_CONFIGURED:
                return None
            raise
        scored = sorted(((row, cosine(vectors[0], vector)) for row, vector in zip(rows, vectors[1:])),
            key=lambda item: (-item[1], item[0]["external_candidate_id"], item[0]["source_version"], str(item[0]["candidate_id"])))
        ranked = tuple(RankedCandidate(**{key: value for key, value in row.items() if key not in {"score", "profile_text"}},
            rank=index, score=score) for index, (row, score) in enumerate(scored[:prepared.top_k], 1))
        # Recheck the whole pool, not just selected results, before persisting.
        return rows, ranked
