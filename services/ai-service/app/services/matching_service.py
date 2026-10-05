from sqlalchemy import func, literal_column, or_, select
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

    def statement(self, prepared: PreparedMatch):
        query = func.plainto_tsquery(literal_column("'simple'::regconfig"), prepared.query_text)
        score = func.ts_rank_cd(AiMatchCandidate.search_vector, query).label("score")
        return select(AiMatchCandidate.id.label("candidate_id"), AiMatchCandidate.external_candidate_id,
            AiMatchCandidate.candidate_type, AiMatchCandidate.source_version,
            AiMatchCandidate.display_name, AiMatchCandidate.profile_sha256, score,
        ).where(
            AiMatchCandidate.tenant_id == prepared.request.tenant_id,
            AiMatchCandidate.candidate_type == "COMPANY", AiMatchCandidate.is_active.is_(True),
            or_(AiMatchCandidate.expires_at.is_(None), AiMatchCandidate.expires_at > func.now()),
            AiMatchCandidate.search_vector.op("@@")(query), score > 0,
        ).order_by(score.desc(), AiMatchCandidate.external_candidate_id,
                   AiMatchCandidate.source_version, AiMatchCandidate.id).limit(prepared.top_k)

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
