"""Partner selection. N = normal, A = abnormal, B = boundary."""

from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.matching import matching_rate
from app.features.matching.commands import RecommendCommand
from app.features.matching.handlers import RecommendCommandHandler
from app.features.matching.matching_service import MatchingService
from app.features.matching.product_relevance import compatible_rows
from app.features.matching.schemas import MatchRequest
from tests.common.fakes import FakeSession, database

ITEM = "Chuột máy tính Bluetooth"


def offer(company, score, title=ITEM):
    return dict(candidate_id=company, external_candidate_id=str(company), candidate_type="COMPANY",
                source_version="1", display_name="Nhà cung cấp", profile_sha256="a" * 64,
                unit_id=uuid4(), product_content=title, score=score)


@pytest.fixture
def store(monkeypatch):
    # Feed retrieval scores into the real product checks and ranking, without a model or database.
    session = FakeSession(uuid4())
    session.add_all = session.added.extend
    session.offers = []

    async def retrieve(service, prepared):
        rows = await compatible_rows(service.database, service.settings, prepared, session.offers, semantic=True)
        return ("pool",), service.best(rows, prepared)

    def read_results():
        return [dict(candidate_id=row.candidate_id, external_candidate_id=str(row.candidate_id),
                     candidate_type="COMPANY", source_version="1", display_name="Nhà cung cấp",
                     rank=row.rank, score=row.score, matched_unit_id=row.matched_unit_id,
                     score_kind=row.score_kind, reason_code=row.reason_code) for row in session.added]

    session.execute_value = SimpleNamespace(mappings=lambda: SimpleNamespace(all=read_results))
    monkeypatch.setattr(matching_rate, "admit", AsyncMock())
    monkeypatch.setattr(MatchingService, "semantic_snapshot", retrieve)
    monkeypatch.setattr(MatchingService, "pool", AsyncMock(return_value=("pool",)))
    return session


async def recommend(store, top_k=2):
    body = MatchRequest(owner_company_id=uuid4(), tenant_id=uuid4(), subject_type="NEED",
                        external_subject_id="post", subject_version="1", subject_direction="BUY",
                        query_text=ITEM, top_k=top_k)
    handler = RecommendCommandHandler(database(store), Settings(AI_MATCH_MAX_TOP_K=20))
    return await handler.handle(RecommendCommand(body))


class TestRecommendCommandHandler:
    """Rank eligible offers once per partner, without saving stale or partial results."""

    async def test_N_best_offer_per_partner_excludes_accessories(self, store):
        first, second = uuid4(), uuid4()
        best = offer(first, 0.91)
        store.offers = [offer(first, 0.62), offer(second, 0.85), best, offer(uuid4(), 0.99, "Pin cho " + ITEM)]

        result = await recommend(store)

        assert [(r.rank, r.candidate_id) for r in result.recommendations] == [(1, first), (2, second)]
        assert store.added[0].matched_unit_id == best["unit_id"]
        assert all(row.score_kind == "EMBEDDING_COSINE" for row in store.added)

    async def test_A_pool_changed_before_save(self, store):
        store.offers = [offer(uuid4(), 0.9)]
        MatchingService.pool.return_value = ("changed",)

        with pytest.raises(ExecutionError) as error:
            await recommend(store)

        assert error.value.code == ErrorCode.RECOMMENDATION_IDEMPOTENCY_CONFLICT
        assert not store.added

    async def test_A_rate_limit_is_not_an_empty_success(self, store):
        matching_rate.admit.side_effect = ExecutionError(ErrorCode.RATE_LIMITED)
        with pytest.raises(ExecutionError) as error:
            await recommend(store)
        assert error.value.code == ErrorCode.RATE_LIMITED
        assert not store.added

    async def test_B_top_one_keeps_only_the_highest_rank(self, store):
        winner = uuid4()
        store.offers = [offer(uuid4(), 0.8), offer(winner, 0.9)]
        result = await recommend(store, top_k=1)
        assert result.candidate_count == len(store.added) == 1
        assert result.recommendations[0].candidate_id == winner

    async def test_N_missing_embedding_uses_keyword_ranking(self, store, monkeypatch):
        # A missing vector snapshot permits fallback. Keep the original scoring method on the result.
        company = uuid4()

        async def keyword_snapshot(service, prepared):
            return ("pool",), service.best([offer(company, 0.72)], prepared)

        monkeypatch.setattr(MatchingService, "semantic_snapshot", AsyncMock(return_value=None))
        monkeypatch.setattr(MatchingService, "lexical_snapshot", keyword_snapshot)

        result = await recommend(store)

        partner, = result.recommendations
        assert (partner.candidate_id, partner.score_kind, partner.reason_code) == (company, "LEXICAL_FTS", "LEXICAL_MATCH")

    async def test_B_no_eligible_offer_returns_empty_results(self, store, monkeypatch):
        # A completed search with zero matches must not bring rejected offers back.
        fallback = AsyncMock()
        monkeypatch.setattr(MatchingService, "lexical_snapshot", fallback)
        store.offers = [offer(uuid4(), 0.99, "Pin cho " + ITEM)]
        result = await recommend(store)
        fallback.assert_not_awaited()
        assert result.candidate_count == 0 and result.recommendations == ()
        assert not store.added
