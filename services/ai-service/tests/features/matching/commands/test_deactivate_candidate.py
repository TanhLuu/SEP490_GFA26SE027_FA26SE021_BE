from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.integration.schemas import CandidateDeactivationBody
from app.features.matching import handlers
from app.features.matching.commands import DeactivateCandidateCommand
from tests.common.fakes import database, no_database


def deactivate(db, external_id="company-1", tenant=None):
    body = CandidateDeactivationBody(tenant_id=tenant or uuid4(), external_candidate_id=external_id)
    return handlers.DeactivateCandidateCommandHandler(db, Settings()).handle(DeactivateCandidateCommand(body))


class TestDeactivateCandidateCommandHandler:
    async def test_candidate_of_the_association_is_deactivated(self, stub_service):
        tenant = uuid4()
        projection = stub_service(handlers, "CandidateProjectionService", "deactivate_candidate", result=True)

        assert await deactivate(database(), tenant=tenant) is True
        projection.deactivate_candidate.assert_awaited_once_with(tenant, "company-1")

    async def test_reserved_membership_identity_is_rejected(self):
        with pytest.raises(ExecutionError) as error:
            await deactivate(database(), "cm:company-1")
        assert error.value.code == ErrorCode.MATCH_INVALID_INPUT

    async def test_unconfigured_persistence_is_unavailable(self):
        with pytest.raises(ExecutionError) as error:
            await deactivate(no_database())
        assert error.value.code == ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE
