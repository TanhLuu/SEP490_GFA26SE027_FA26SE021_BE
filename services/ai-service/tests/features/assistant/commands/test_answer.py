"""Document scope and safe delivery. N = normal, A = abnormal, B = boundary."""

from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.advisory.schemas import AssistantRequest
from app.features.assistant import service
from app.features.assistant.commands import AnswerCommand
from app.features.assistant.conversations import ConversationService
from app.features.assistant.handlers import AnswerCommandHandler
from app.features.execution.schemas import ContextCitation, ExecutionResult
from tests.common.fakes import database

CALLER = "company-membership-service"
SOURCE = "ASSOCIATION_DOCUMENT"
QUESTION = "Hội phí năm nay của hiệp hội là bao nhiêu?"


def ask(message=QUESTION, **options):
    body = AssistantRequest(
        tenant_id=uuid4(), correlation_id="corr-1", retrieval_query=message,
        user_message=message, source_types=(SOURCE,), **options,
    )
    return AnswerCommand(body, CALLER)


@pytest.fixture
def handler():
    db = database()
    db.provider_capacity = None
    return AnswerCommandHandler(db, Settings(AI_QUESTION_MAX_CHARS=2000, AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE=SOURCE))


@pytest.fixture
def retrieve(monkeypatch):
    turn = AsyncMock()
    monkeypatch.setattr(ConversationService, "semantic_stateless", turn)
    return turn


class TestAnswerCommandHandler:
    """Run the real question and output checks around the conversation engine."""

    async def test_N_only_selected_document_is_used_and_cited(self, handler, retrieve):
        selected = str(uuid4())
        command = ask(association_document_ids=(selected, str(uuid4())), document_selection_ids=(selected,))
        text = "Hội phí năm nay là 2.000.000 đồng."
        citation = ContextCitation(SOURCE, str(command.body.tenant_id), selected, "Hội phí", text, 0.95, "1")
        retrieve.return_value = ExecutionResult(uuid4(), "SUCCEEDED", None, None, content=text, citations=(citation,))
        sink = AsyncMock()

        result = await handler.handle(command, on_delta=sink)

        request, caller, message, _ = retrieve.await_args.args
        assert (request.association_document_ids, caller, message) == ((selected,), CALLER, QUESTION)
        assert result.citations == (citation,)
        sink.assert_awaited_once_with(text)

    async def test_A_unauthorized_selection_stops_before_retrieval(self, handler, retrieve):
        command = ask(association_document_ids=(str(uuid4()),), document_selection_ids=(str(uuid4()),))

        with pytest.raises(ExecutionError) as error:
            await handler.handle(command)

        assert error.value.code == ErrorCode.ASSISTANT_INVALID_INPUT
        retrieve.assert_not_awaited()

    async def test_A_missing_evidence_returns_notice_without_inventing_sources(self, handler, monkeypatch):
        notice = "Không tìm thấy mức phí trong tài liệu."
        command = ask(association_document_ids=(str(uuid4()),), conversation_id=uuid4(),
                      external_actor_id="member", no_evidence_message=notice)
        monkeypatch.setattr(ConversationService, "answer", AsyncMock(side_effect=ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)))
        entitlement = AsyncMock()
        monkeypatch.setattr(service, "require_entitlement", entitlement)

        result = await handler.handle(command)

        assert entitlement.await_args.args[1] == command.body.tenant_id
        assert result.no_evidence and result.content == notice
        assert not result.citations and result.retrieved_chunk_count == 0 and result.execution_id is None

    async def test_A_foreign_answer_is_not_streamed(self, handler, retrieve):
        retrieve.return_value = ExecutionResult(uuid4(), "SUCCEEDED", None, None, content="The fee is payable in full.")
        sink = AsyncMock()

        with pytest.raises(ExecutionError) as error:
            await handler.handle(ask(association_document_ids=(str(uuid4()),)), on_delta=sink)

        assert error.value.code == ErrorCode.ASSISTANT_INVALID_RESPONSE
        sink.assert_not_awaited()

    async def test_B_question_at_limit_reaches_retrieval(self, handler, retrieve):
        message = (QUESTION + " ") * 50
        command = ask(message[:2000], association_document_ids=(str(uuid4()),))
        retrieve.return_value = ExecutionResult(uuid4(), "SUCCEEDED", None, None, content="Hội phí là hai triệu đồng.")

        await handler.handle(command)

        assert len(command.body.user_message) == 2000
        retrieve.assert_awaited_once()

    async def test_B_one_character_over_limit_stops_before_retrieval(self, handler, retrieve):
        command = ask(((QUESTION + " ") * 50)[:2001], association_document_ids=(str(uuid4()),))

        with pytest.raises(ExecutionError) as error:
            await handler.handle(command)

        assert error.value.code == ErrorCode.QUESTION_TOO_LONG
        retrieve.assert_not_awaited()
