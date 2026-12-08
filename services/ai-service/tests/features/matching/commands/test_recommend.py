from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.matching import handlers
from app.features.matching.commands import RecommendCommand
from app.features.matching.schemas import MatchRequest
from tests.common.fakes import database


def need():
    return MatchRequest(owner_company_id=uuid4(), tenant_id=uuid4(), subject_type="NEED", external_subject_id="post",
                        subject_version="1", query_text="Cần mua thùng carton", subject_direction="BUY")


class TestRecommendCommandHandler:
    async def test_partners_are_ranked_for_the_post(self, stub_service):
        body = need()
        ranked = SimpleNamespace(items=[SimpleNamespace(external_candidate_id="company-2", score=0.82)])
        service = stub_service(handlers, "RecommendationService", "recommend", result=ranked)

        result = await handlers.RecommendCommandHandler(database(), Settings()).handle(RecommendCommand(body))

        assert result.items[0].external_candidate_id == "company-2"
        service.recommend.assert_awaited_once_with(body)

    async def test_busy_provider_is_reported_not_an_empty_list(self, stub_service):
        stub_service(handlers, "RecommendationService", "recommend", error=ExecutionError(ErrorCode.BUSY))

        with pytest.raises(ExecutionError) as error:
            await handlers.RecommendCommandHandler(database(), Settings()).handle(RecommendCommand(need()))
        assert error.value.code == ErrorCode.BUSY

    async def test_no_matching_partners_returns_empty_items(self, stub_service):
        stub_service(handlers, "RecommendationService", "recommend", result=SimpleNamespace(items=[]))

        result = await handlers.RecommendCommandHandler(database(), Settings()).handle(RecommendCommand(need()))

        assert result.items == []
