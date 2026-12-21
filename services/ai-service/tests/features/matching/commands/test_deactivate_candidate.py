"""Remove partner availability. N = normal, A = abnormal, B = boundary."""

from types import SimpleNamespace
from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.integration.schemas import CandidateDeactivationBody
from app.features.matching.commands import DeactivateCandidateCommand
from app.features.matching.handlers import DeactivateCandidateCommandHandler
from tests.common.fakes import FakeSession, database, no_database


async def deactivate(db, external_id="b2b:1"):
    body = CandidateDeactivationBody(tenant_id=uuid4(), external_candidate_id=external_id)
    return await DeactivateCandidateCommandHandler(db, Settings()).handle(DeactivateCandidateCommand(body))


class TestDeactivateCandidateCommandHandler:
    """Only a change to an active projection counts as a removal."""

    async def test_N_active_partner_removed(self):
        session = FakeSession(execute=SimpleNamespace(rowcount=1))
        assert await deactivate(database(session)) is True

    async def test_A_reserved_identity_is_rejected(self):
        with pytest.raises(ExecutionError) as error:
            await deactivate(database(), "cm:company-1")
        assert error.value.code == ErrorCode.MATCH_INVALID_INPUT

    async def test_A_storage_failure_is_not_reported_as_a_removal(self):
        with pytest.raises(ExecutionError) as error:
            await deactivate(no_database())
        assert error.value.code == ErrorCode.MATCH_PERSISTENCE_UNAVAILABLE

    async def test_B_no_active_partner_is_a_no_op(self):
        session = FakeSession(execute=SimpleNamespace(rowcount=0))
        assert await deactivate(database(session)) is False
