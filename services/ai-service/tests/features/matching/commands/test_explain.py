"""Evidence for partner recommendations. N = normal, A = abnormal, B = boundary."""

import json
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.advisory.schemas import ExplanationRequest
from app.features.entitlement import service as entitlement
from app.features.matching import recommendation_explanation as explanation
from app.features.matching.commands import ExplainCommand
from app.features.matching.handlers import ExplainCommandHandler
from tests.common.data import NOW
from tests.common.fakes import FakeSession, database


@pytest.fixture
def evidence(monkeypatch):
    body = ExplanationRequest(tenant_id=uuid4(), correlation_id="request-1", recommendation_run_id=uuid4(),
                              recommendation_result_id=uuid4(), subject_text="Cần mua thùng carton\nBUY\nQuy cách sản phẩm: 5 lớp, in logo")
    run = SimpleNamespace(id=body.recommendation_run_id, query_sha256=explanation.sha(body.subject_text))
    result = SimpleNamespace(id=body.recommendation_result_id, rank=1, score=0.81,
                             score_kind="EMBEDDING_COSINE", reason_code="SEMANTIC_MATCH")
    company = SimpleNamespace(id=uuid4(), display_name="Minh Phát", is_active=True, expires_at=None,
                              profile_text="Cung cấp thùng carton", profile_sha256="a" * 64, source_version="1")
    session = FakeSession(execute=SimpleNamespace(one_or_none=lambda: (run, result, company)))
    state = SimpleNamespace(company=company, session=session, body=body,
                            answer=json.dumps({"common": [{"mine": "thùng carton", "theirs": "thùng carton"}],
                                               "mine_only": ["in logo"], "theirs_only": []}))

    # Simulate model output but run the actual evidence validator and persistence callback.
    async def generate(command, *, validator, success_writer, **options):
        execution_id = uuid4()
        await success_writer(session, execution_id, validator.validate(state.answer))
        await session.flush()
        return SimpleNamespace(execution_id=execution_id, duplicate=False)

    state.execute = AsyncMock(side_effect=generate)
    monkeypatch.setattr(entitlement, "require_entitlement", AsyncMock())
    monkeypatch.setattr(explanation, "create_execution_service", lambda *_: state)
    monkeypatch.setattr(explanation, "find_result", AsyncMock(side_effect=lambda *a, **kw: session.added[0]))
    monkeypatch.setattr("app.db.base.utc_now", lambda: NOW)
    state.handler = ExplainCommandHandler(database(session), Settings())
    return state


class TestExplainCommandHandler:
    """Only explain current results with claims supported by the source."""

    async def test_N_explanation_is_saved_for_the_right_result(self, evidence):
        result = await evidence.handler.handle(ExplainCommand(evidence.body))

        saved, = evidence.session.added
        assert saved.recommendation_result_id == evidence.body.recommendation_result_id
        assert saved.tenant_id == evidence.body.tenant_id
        assert result.explanation_text == saved.explanation_text == (
            "Doanh nghiệp bạn đang cần: “Cần mua thùng carton”.\n\n"
            "Điểm chung hai bên đều ghi: “thùng carton”.\n\nNên trao đổi thêm về: “in logo”.")

    async def test_A_detail_the_partner_did_not_write_is_not_shared(self, evidence):
        evidence.answer = json.dumps({"common": [{"mine": "5 lớp", "theirs": "5 lớp"}], "mine_only": [],
                                      "theirs_only": ["500 thùng mỗi ngày"]})
        result = await evidence.handler.handle(ExplainCommand(evidence.body))
        assert "Điểm chung" not in result.explanation_text
        assert "500" not in result.explanation_text

    async def test_A_answer_outside_the_contract_is_not_saved(self, evidence):
        evidence.answer = "Minh Phát cung cấp được 500 thùng carton cho doanh nghiệp bạn."
        with pytest.raises(ExecutionError) as error:
            await evidence.handler.handle(ExplainCommand(evidence.body))
        assert error.value.code == ErrorCode.EXPLANATION_INVALID_RESPONSE
        assert not evidence.session.added

    async def test_B_candidate_expires_at_the_current_instant(self, evidence):
        evidence.company.expires_at = NOW
        with pytest.raises(ExecutionError) as error:
            await evidence.handler.handle(ExplainCommand(evidence.body))
        assert error.value.code == ErrorCode.EXPLANATION_INVALID_INPUT
        evidence.execute.assert_not_awaited()
