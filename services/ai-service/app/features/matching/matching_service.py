import math
from app.features.execution.feature_scope import MATCHING, scoped_feature
from dataclasses import asdict
from uuid import UUID

from sqlalchemy import Float, and_, case, cast, func, literal, literal_column, or_, select
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import Settings
from app.db.session import Database
from app.models import AiMatchCandidate, AiMatchUnit, AiMatchUnitEmbedding
from app.models.context import ContextVectorType
from app.features.matching.schemas import PreparedMatch, RankedCandidate
from app.core.errors import ErrorCode, ExecutionError
from app.features.matching.match_unit_embeddings import MatchUnitEmbeddings
from app.features.matching.match_units import complement
from app.features.matching.match_units import fragments
from app.features.knowledge.postgres_context_retriever import lexical_expression
from app.providers.capacity import admitted
from app.features.matching.product_relevance import (
    PRODUCT_FIT_PROMPT, compatible_rows, confirmed_score, product_label, product_query, specific_spelling,
)

# Units considered per ranking: the best keyword matches plus the nearest vectors over every eligible unit.
LEXICAL_POOL = 60
SEMANTIC_POOL = 60
# Units still missing a vector that one ranking embeds (three batches); the rest follow on later rankings.
MAX_FILL = 93
# Weight of keyword relevance (normalized to 0..1) added to cosine similarity. Measured on the buy/sell
# evaluation set (ai-evaluation-20261020/matching): cosine alone MRR 0.653, cosine + 0.2 x keywords MRR 0.900;
# multilingual-weak embeddings rank generic profiles too close, word-pair matches correct that.
KEYWORD_WEIGHT = 0.2
# A leaf is a strong caller-validated product hint; its parent is a weaker hint.
# Bonuses rank eligible categories; directed requests additionally filter known conflicting categories.
CATEGORY_LEAF_WEIGHT = 0.15
CATEGORY_PARENT_WEIGHT = 0.05
# The public score divides the combined score plus the category bonus by its largest value instead of capping it at 1,
# so two strong matches keep their order (capping left half of the benchmark's candidates tied at 1.0).
SCORE_SCALE = 1 + CATEGORY_LEAF_WEIGHT


def combined_score(similarity: float, keyword: float, top_keyword: float) -> float:
    """An absent keyword hit is not negative evidence for a translated title."""
    semantic = min(1.0, max(0.0, similarity))
    overlap = min(1.0, max(0.0, keyword / (top_keyword or 1.0)))
    return semantic + (1.0 - semantic) * KEYWORD_WEIGHT * overlap


def trade_score(similarity, keyword, top_keyword, query, candidate):
    # A verbatim item remains lexical evidence even if PostgreSQL tokenized
    # accentless words differently. Product verification still runs afterwards.
    if specific_spelling(query, candidate):
        return combined_score(similarity, 1.0, 1.0)
    return combined_score(similarity, keyword, top_keyword)


def category_bonus(request, category_code, parent_category_code):
    if request.category_code and category_code == request.category_code:
        return CATEGORY_LEAF_WEIGHT
    if request.parent_category_code and parent_category_code == request.parent_category_code:
        return CATEGORY_PARENT_WEIGHT
    return 0.0


def category_score(score, request, category_code, parent_category_code):
    """Public relevance in 0..1: the combined score plus the category bonus (a bonus only lifts matching categories),
    divided by SCORE_SCALE. Compare it with a configured minimum through `meets_minimum`."""
    return min(1.0, max(0.0, (score + category_bonus(request, category_code, parent_category_code)) / SCORE_SCALE))


def meets_minimum(score, min_score):
    """AI_MATCH_SEMANTIC_MIN_SCORE keeps its meaning: the minimum of the combined score plus the bonus."""
    return min_score is None or score >= min_score / SCORE_SCALE


def _candidate_columns():
    return (AiMatchCandidate.id.label("candidate_id"), AiMatchCandidate.external_candidate_id,
            AiMatchCandidate.candidate_type, AiMatchCandidate.source_version,
            AiMatchCandidate.display_name, AiMatchCandidate.profile_sha256)


def query_vector(vectors):
    """Use all query fragments in one model space, including finite extreme provider values."""
    normalized = []
    for vector in vectors:
        scale = max(abs(v) for v in vector)
        if not scale:
            raise ExecutionError(ErrorCode.INVALID_RESPONSE)
        scaled = [v / scale for v in vector]
        norm = math.sqrt(sum(v * v for v in scaled))
        normalized.append([v / norm for v in scaled])
    average = [sum(values) / len(normalized) for values in zip(*normalized, strict=True)]
    if not any(average):
        raise ExecutionError(ErrorCode.INVALID_RESPONSE)
    return average


class MatchingService:
    """Ranks candidates through their match units (company profile and business posts): PostgreSQL keyword
    relevance over word pairs, and, with an embedding model, cosine similarity over stored unit vectors plus a
    keyword bonus. Directed trade pairs pass product verification before choosing a company's best unit."""
    def __init__(self, database: Database, settings: Settings):
        self.database, self.settings = database, settings

    @staticmethod
    def candidate_filters(prepared: PreparedMatch):
        request = prepared.request
        return [AiMatchCandidate.tenant_id == request.tenant_id, AiMatchCandidate.candidate_type == "COMPANY",
                AiMatchCandidate.is_active.is_(True),
                or_(AiMatchCandidate.expires_at.is_(None), AiMatchCandidate.expires_at > func.now()),
                *([AiMatchCandidate.external_candidate_id.startswith(request.candidate_id_prefix, autoescape=True)]
                  if request.candidate_id_prefix else []),
                *([AiMatchCandidate.external_candidate_id.not_in(request.exclude_external_candidate_ids)]
                  if request.exclude_external_candidate_ids else [])]

    def unit_filters(self, prepared: PreparedMatch):
        # Directed requests compare only opposite posts. A profile is not evidence of a trade offer.
        opposite = complement(prepared.request.subject_direction)
        categories=[]
        if opposite:
            # Same rule as product_relevance.category_compatible: the same category, another category of the same
            # parent group (titles are checked after), or a missing category under a compatible parent.
            request=prepared.request
            parent=(or_(AiMatchUnit.parent_category_code==request.parent_category_code,
                        AiMatchUnit.parent_category_code.is_(None)) if request.parent_category_code else literal(True))
            if request.category_code:
                same_group=(AiMatchUnit.parent_category_code==request.parent_category_code
                            if request.parent_category_code else literal(False))
                categories=[or_(AiMatchUnit.category_code==request.category_code,
                    and_(AiMatchUnit.category_code.is_(None),parent), same_group)]
            elif request.parent_category_code:
                categories=[parent]
        return [AiMatchUnit.candidate_id == AiMatchCandidate.id, *self.candidate_filters(prepared), *categories,
                *([AiMatchUnit.kind == "POST", AiMatchUnit.direction == opposite,
                   AiMatchUnit.external_post_id.is_not(None)] if opposite else [])]

    def units(self, prepared: PreparedMatch, *columns):
        request = prepared.request
        bonus = case(
            (AiMatchUnit.category_code == request.category_code, CATEGORY_LEAF_WEIGHT),
            (AiMatchUnit.parent_category_code == request.parent_category_code, CATEGORY_PARENT_WEIGHT),
            else_=0.0) if request.category_code and request.parent_category_code else (
                case((AiMatchUnit.category_code == request.category_code, CATEGORY_LEAF_WEIGHT), else_=0.0)
                if request.category_code else case((AiMatchUnit.parent_category_code == request.parent_category_code, CATEGORY_PARENT_WEIGHT), else_=0.0)
                if request.parent_category_code else literal(0.0))
        return select(AiMatchUnit.id.label("unit_id"), AiMatchUnit.external_post_id.label("matched_post_id"),
            AiMatchUnit.content.label('product_content'),
            AiMatchUnit.post_version.label("matched_post_version"), AiMatchUnit.category_code, AiMatchUnit.parent_category_code,
            bonus.label("category_bonus"), *_candidate_columns(), *columns).select_from(AiMatchUnit).join(
            AiMatchCandidate, AiMatchUnit.candidate_id == AiMatchCandidate.id).where(*self.unit_filters(prepared))

    def lexical(self, prepared: PreparedMatch, limit: int):
        expression = lexical_expression(product_label(prepared.query_text) if prepared.request.subject_direction else prepared.query_text)
        if not expression:
            return None
        query = func.to_tsquery(literal_column("'simple'::regconfig"), expression)
        score = func.ts_rank_cd(AiMatchUnit.search_vector, query)
        return self.diverse(self.units(prepared, score.label("score")).where(
            AiMatchUnit.search_vector.op("@@")(query), score > 0), limit)

    @staticmethod
    def diverse(statement, limit):
        """Keep alternatives until product verification, bounded to three units per company."""
        units = statement.order_by(None).subquery()
        ordering = units.c.score + units.c.category_bonus if 'category_bonus' in units.c else units.c.score
        ranked = select(*units.c, func.row_number().over(partition_by=units.c.candidate_id,
            order_by=(ordering.desc(), units.c.unit_id)).label("_position")).subquery()
        ordering = ranked.c.score + ranked.c.category_bonus if 'category_bonus' in ranked.c else ranked.c.score
        return select(*(column for column in ranked.c if column.key != "_position")).where(ranked.c._position <= 3) \
            .order_by(ordering.desc(), ranked.c.external_candidate_id).limit(limit)

    async def pool(self, session: AsyncSession, prepared: PreparedMatch) -> tuple:
        """Identity of the eligible candidate set; a ranking is persisted only if it did not change meanwhile."""
        rows = (await session.execute(select(AiMatchCandidate.id, AiMatchCandidate.source_version,
            AiMatchCandidate.profile_sha256).where(*self.candidate_filters(prepared))
            .order_by(AiMatchCandidate.external_candidate_id, AiMatchCandidate.id))).all()
        return tuple(tuple(row) for row in rows)

    def best(self, rows, prepared: PreparedMatch, min_score: float | None = None) -> tuple[RankedCandidate, ...]:
        best: dict = {}
        for row in rows:
            row = {**row, 'score': category_score(float(row['score']), prepared.request,
                row.get('category_code'), row.get('parent_category_code'))}
            if not meets_minimum(row['score'], min_score):
                continue
            current = best.get(row["candidate_id"])
            if current is None or (-row["score"], str(row.get("unit_id", ""))) < (-current["score"], str(current.get("unit_id", ""))):
                best[row["candidate_id"]] = row
        ordered = sorted(best.values(), key=lambda row: (-row["score"], row["external_candidate_id"],
                                                         row["source_version"], str(row["candidate_id"])))
        return tuple(RankedCandidate(**{key: row[key] for key in ("candidate_id", "external_candidate_id", "candidate_type",
            "source_version", "display_name", "profile_sha256")}, rank=index, score=row["score"],
            matched_unit_id=row.get("unit_id"), matched_post_id=row.get("matched_post_id"),
            matched_post_version=row.get("matched_post_version"))
            for index, row in enumerate(ordered[:prepared.top_k], 1))

    async def lexical_snapshot(self, prepared):
        statement=self.lexical(prepared,limit=LEXICAL_POOL)
        async with self.database.sessions() as session:
            pool=await self.pool(session,prepared)
            rows=list((await session.execute(statement)).mappings().all()) if statement is not None else []
        # Provider work must never run inside the database snapshot transaction.
        rows=await compatible_rows(self.database,self.settings,prepared,rows)
        return pool,self.best(rows,prepared)

    @scoped_feature(MATCHING)
    async def semantic_snapshot(self, prepared):
        from app.core.cache.redis_cache import cache_for
        from app.features.entitlement.service import require_entitlement
        from app.core.cache.cache_manifest import model_manifest
        cache = cache_for(self.database)
        ticket = None
        if cache is not None and cache.usable and self.settings.redis_matching_seconds > 0:
            async with self.database.sessions() as session:
                try:
                    entitlement = await require_entitlement(session, prepared.request.tenant_id)
                    embeddings = await model_manifest(session, entitlement, required_kind='EMBEDDING', settings=self.settings)
                    chat = await model_manifest(session, entitlement, settings=self.settings) if prepared.request.subject_direction else None
                    manifest = dict(embeddings=embeddings,product_verifier=chat) if embeddings is not None else None
                except ExecutionError as error:
                    if error.code not in {ErrorCode.ENTITLEMENT_DENIED, ErrorCode.MODEL_NOT_CONFIGURED}:
                        raise
                    manifest = None
                pool = await self.pool(session, prepared)
                units = (await session.execute(select(AiMatchUnit.id, AiMatchUnit.content_sha256,
                    AiMatchUnit.external_post_id, AiMatchUnit.post_version).select_from(AiMatchUnit).join(
                    AiMatchCandidate, AiMatchUnit.candidate_id == AiMatchCandidate.id).where(
                    *self.unit_filters(prepared)).order_by(AiMatchUnit.id))).all()
            if manifest is not None:
                ticket = await cache.ticket(prepared.request.tenant_id, 'matching', dict(
                    request=prepared.request.model_dump(mode='json', exclude={'idempotency_key'}),
                    query=prepared.query_text, top_k=prepared.top_k, pool=pool, units=[tuple(row) for row in units],
                    models=manifest, algorithm=PRODUCT_FIT_PROMPT.version, weight=KEYWORD_WEIGHT,
                    category_weights=[CATEGORY_LEAF_WEIGHT, CATEGORY_PARENT_WEIGHT],
                    lexical_pool=LEXICAL_POOL, semantic_pool=SEMANTIC_POOL))
                value = await cache.get(ticket)
                if isinstance(value, list):
                    try:
                        candidates = tuple(RankedCandidate(**{**row, 'candidate_id': UUID(row['candidate_id']),
                            'matched_unit_id': UUID(row['matched_unit_id']) if row.get('matched_unit_id') else None}) for row in value)
                        allowed = {str(row[0]) for row in pool}
                        if len(candidates) <= prepared.top_k and all(str(row.candidate_id) in allowed
                                and math.isfinite(row.score) and 0 <= row.score <= 1 for row in candidates):
                            return pool, candidates
                    except (ValueError, TypeError, KeyError):
                        pass
        result = await self._semantic_snapshot(prepared)
        if result is not None and ticket is not None:
            # The existing PostgreSQL publication guard still verifies this pool.
            if result[0] == pool:
                await cache.put(ticket, [asdict(row) for row in result[1]], self.settings.redis_matching_seconds)
        return result

    async def _semantic_snapshot(self, prepared):
        """Provider work occurs outside DB transactions. Returns (pool identity, ranking), or None without an
        entitlement, an embedding model or eligible candidates (the caller then ranks by keywords)."""
        from app.features.execution.embeddings import create_embedding_service
        from app.features.entitlement.service import require_entitlement
        tenant = prepared.request.tenant_id
        async with self.database.sessions() as session:
            try:
                await require_entitlement(session, tenant)
            except ExecutionError as error:
                if error.code != ErrorCode.ENTITLEMENT_DENIED:
                    raise
                return None
            pool = await self.pool(session, prepared)
            if not pool:
                return None
            lexical = self.lexical(prepared, LEXICAL_POOL)
            keyword = {row["unit_id"]: float(row["score"]) for row in (await session.execute(lexical)).mappings().all()}                 if lexical is not None else {}
        try:
            query_text = product_query(prepared.query_text) if prepared.request.subject_direction else prepared.query_text
            with admitted(tenant, background=True):
                model, identity, query_vectors = await create_embedding_service(self.database, self.settings).embed_with_model(
                    tenant, list(fragments(query_text)), with_identity=True)
            # One vector space for the complete question, without silently cutting its final requirements.
            query = [query_vector(query_vectors)]
        except ExecutionError as error:
            if error.code == ErrorCode.MODEL_NOT_CONFIGURED:
                return None
            raise
        stored = select(AiMatchUnitEmbedding.unit_id).where(AiMatchUnitEmbedding.unit_id == AiMatchUnit.id,
            AiMatchUnitEmbedding.model_id == model, AiMatchUnitEmbedding.model_identity == identity).exists()
        async with self.database.sessions() as session:
            missing = (await session.execute(select(AiMatchUnit.id, AiMatchUnit.content).select_from(AiMatchUnit).join(
                AiMatchCandidate, AiMatchUnit.candidate_id == AiMatchCandidate.id).where(*self.unit_filters(prepared), ~stored)
                .order_by(AiMatchUnit.id).limit(MAX_FILL))).all()
        if missing:
            with admitted(tenant, background=True):
                await MatchUnitEmbeddings(self.database, self.settings).embed(tenant, [tuple(row) for row in missing],
                    required_identity=(model, identity))
        # B2B's durable refresh worker retries bounded fills; do not publish an incomplete search as READY/empty.
        async with self.database.sessions() as session:
            incomplete = await session.scalar(select(AiMatchUnit.id).select_from(AiMatchUnit).join(
                AiMatchCandidate, AiMatchUnit.candidate_id == AiMatchCandidate.id)
                .where(*self.unit_filters(prepared), ~stored).limit(1))
        if incomplete is not None:
            raise ExecutionError(ErrorCode.MATCH_INDEXING_IN_PROGRESS)
        # pgvector cosine distance is a scalar; declare its type so the threshold bind is not vector-encoded.
        distance = AiMatchUnitEmbedding.embedding.op("<=>", return_type=Float())(cast(query[0], ContextVectorType()))
        scored = self.units(prepared, (1 - distance).label("score")).join(AiMatchUnitEmbedding,
            AiMatchUnitEmbedding.unit_id == AiMatchUnit.id).where(AiMatchUnitEmbedding.model_id == model,
            AiMatchUnitEmbedding.model_identity == identity, func.vector_dims(AiMatchUnitEmbedding.embedding) == len(query[0]))
        async with self.database.sessions() as session:
            rows = list((await session.execute(self.diverse(scored, SEMANTIC_POOL))).mappings().all())
            # Keyword matches outside the nearest vectors are scored too, so wording and meaning both reach the list.
            extra = set(keyword) - {row["unit_id"] for row in rows}
            if extra:
                rows += (await session.execute(scored.where(AiMatchUnit.id.in_(extra)))).mappings().all()
        # Similarity plus a bounded keyword bonus, rescaled to 0..1 so the score keeps its cosine-like range.
        top = max(keyword.values(), default=0.0) or 1.0
        def score(row):
            args = float(row['score']), keyword.get(row['unit_id'], 0.0), top
            if prepared.request.subject_direction:
                return trade_score(*args, prepared.query_text, row['product_content'])
            return combined_score(*args)

        rows = [{**row, 'score': score(row)} for row in rows]

        def can_qualify(row):
            best_score = confirmed_score(row['score']) if prepared.request.subject_direction else row['score']
            return meets_minimum(category_score(best_score, prepared.request,
                row.get('category_code'), row.get('parent_category_code')), self.settings.match_semantic_min_score)

        rows = [row for row in rows if can_qualify(row)]
        rows = await compatible_rows(self.database, self.settings, prepared, rows, semantic=True)
        return pool, self.best(rows, prepared, self.settings.match_semantic_min_score)
