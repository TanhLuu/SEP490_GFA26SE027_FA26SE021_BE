from types import SimpleNamespace

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.matching import handlers
from app.features.matching.commands import ExplainCommand
from tests.common.fakes import database


class TestExplainCommandHandler:
    async def test_reason_for_a_recommended_partner_is_generated(self, stub_service):
        body = SimpleNamespace(external_subject_id="post", external_candidate_id="company-2")
        service = stub_service(handlers, "create_recommendation_explanation_service", "explain",
                               result=SimpleNamespace(content="Doanh nghiệp này bán thùng carton 5 lớp."))

        result = await handlers.ExplainCommandHandler(database(), Settings()).handle(ExplainCommand(body))

        assert "carton" in result.content
        service.explain.assert_awaited_once_with(body)

    async def test_invented_figures_are_refused(self, stub_service):
        stub_service(handlers, "create_recommendation_explanation_service", "explain",
                     error=ExecutionError(ErrorCode.EXPLANATION_INVALID_RESPONSE))

        with pytest.raises(ExecutionError) as error:
            await handlers.ExplainCommandHandler(database(), Settings()).handle(ExplainCommand(SimpleNamespace()))
        assert error.value.code == ErrorCode.EXPLANATION_INVALID_RESPONSE

    async def test_empty_explanation_content_is_returned(self, stub_service):
        stub_service(handlers, "create_recommendation_explanation_service", "explain",
                     result=SimpleNamespace(content=""))

        result = await handlers.ExplainCommandHandler(database(), Settings()).handle(ExplainCommand(SimpleNamespace()))

        assert result.content == ""
