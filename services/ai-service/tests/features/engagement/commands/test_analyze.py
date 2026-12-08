from types import SimpleNamespace

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import handlers
from app.features.engagement.commands import AnalyzeCommand
from tests.common.fakes import database


class TestAnalyzeCommandHandler:
    async def test_member_summary_is_requested_for_the_body(self, stub_service):
        body = SimpleNamespace(external_subject_id="company-1", interaction_summary="Tham gia 3 sự kiện trong quý")
        analysis = stub_service(handlers, "create_engagement_analysis_service", "analyze", result=SimpleNamespace(content="Hội viên tích cực."))

        result = await handlers.AnalyzeCommandHandler(database(), Settings()).handle(AnalyzeCommand(body))

        assert result.content == "Hội viên tích cực."
        analysis.analyze.assert_awaited_once_with(body)

    async def test_used_up_allowance_reaches_the_caller(self, stub_service):
        stub_service(handlers, "create_engagement_analysis_service", "analyze", error=ExecutionError(ErrorCode.ANALYSIS_LIMIT_REACHED))

        with pytest.raises(ExecutionError) as error:
            await handlers.AnalyzeCommandHandler(database(), Settings()).handle(AnalyzeCommand(SimpleNamespace()))
        assert error.value.code == ErrorCode.ANALYSIS_LIMIT_REACHED

    async def test_empty_analysis_content_is_returned(self, stub_service):
        stub_service(handlers, "create_engagement_analysis_service", "analyze", result=SimpleNamespace(content=""))

        result = await handlers.AnalyzeCommandHandler(database(), Settings()).handle(AnalyzeCommand(SimpleNamespace()))

        assert result.content == ""
