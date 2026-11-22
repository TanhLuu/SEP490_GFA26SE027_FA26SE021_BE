from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.advisory.schemas import AssistantRequest
from app.features.assistant import handlers
from app.features.assistant.commands import AnswerCommand
from tests.common.fakes import database


def ask(message="Hội phí năm nay của hiệp hội là bao nhiêu?"):
    return AssistantRequest(tenant_id=uuid4(), correlation_id="corr-1", retrieval_query=message, user_message=message,
                            source_types=("ASSOCIATION_DOCUMENT",), association_document_ids=("allowed",))


class TestAnswerCommandHandler:
    async def test_question_is_answered_for_the_calling_service(self, stub_service):
        answer = SimpleNamespace(content="Hội phí năm 2026 là 2.000.000 đồng.")
        assistant = stub_service(handlers, "create_grounded_assistant_service", "answer", result=answer)
        request = ask()

        result = await handlers.AnswerCommandHandler(database(), Settings()).handle(AnswerCommand(request, "company-membership-service"))

        assert result is answer
        assistant.answer.assert_awaited_once_with(request, service_subject="company-membership-service")

    async def test_streaming_sink_is_passed_only_when_given(self, stub_service):
        assistant = stub_service(handlers, "create_grounded_assistant_service", "answer", result=SimpleNamespace(content="ok"))
        async def sink(_text):
            pass

        await handlers.AnswerCommandHandler(database(), Settings()).handle(AnswerCommand(ask(), "company-membership-service"), on_delta=sink)

        assert assistant.answer.await_args.kwargs == {"service_subject": "company-membership-service", "on_delta": sink}

    async def test_missing_document_context_reaches_the_caller(self, stub_service):
        stub_service(handlers, "create_grounded_assistant_service", "answer", error=ExecutionError(ErrorCode.CONTEXT_NOT_FOUND))

        with pytest.raises(ExecutionError) as error:
            await handlers.AnswerCommandHandler(database(), Settings()).handle(AnswerCommand(ask(), "company-membership-service"))
        assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND
