from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.matching import handlers
from app.features.matching.commands import IngestCandidateCommand
from app.features.matching.schemas import CandidateProjectionRequest
from tests.common.fakes import database


def candidate(external_id="company-1"):
    return CandidateProjectionRequest(tenant_id=uuid4(), external_candidate_id=external_id, source_version="3",
                                      display_name="Bao Bì Minh Phát", profile_text="Sản xuất thùng carton 5 lớp")


class TestIngestCandidateCommandHandler:
    async def test_candidate_company_is_projected(self, stub_service):
        body = candidate()
        projection = stub_service(handlers, "CandidateProjectionService", "ingest", result={"accepted": True})

        assert await handlers.IngestCandidateCommandHandler(database(), Settings()).handle(IngestCandidateCommand(body)) == {"accepted": True}
        projection.ingest.assert_awaited_once_with(body)

    async def test_reserved_membership_identity_is_rejected(self):
        with pytest.raises(ExecutionError) as error:
            await handlers.IngestCandidateCommandHandler(database(), Settings()).handle(IngestCandidateCommand(candidate("cm:company-1")))
        assert error.value.code == ErrorCode.MATCH_INVALID_INPUT

    async def test_minimal_one_char_profile_text_candidate_is_forwarded(self, stub_service):
        body = CandidateProjectionRequest(tenant_id=uuid4(), external_candidate_id="company-min", source_version="1",
                                          display_name="Công ty A", profile_text="A")
        projection = stub_service(handlers, "CandidateProjectionService", "ingest", result={"accepted": True})

        assert await handlers.IngestCandidateCommandHandler(database(), Settings()).handle(IngestCandidateCommand(body)) == {"accepted": True}
        projection.ingest.assert_awaited_once_with(body)
