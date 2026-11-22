from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.knowledge import association_knowledge, handlers
from app.features.knowledge.association_knowledge_schemas import AssociationProfile
from app.features.knowledge.commands import SyncAssociationProfileCommand
from tests.common.fakes import database, no_database


def profile(**changes):
    values = dict(tenant_id=uuid4(), tenant_version=1, profile_version=4, eligible=True, display_name="Hiệp hội Doanh nghiệp Hòa Bình",
                  description="Kết nối doanh nghiệp trong tỉnh")
    return AssociationProfile(**(values | changes))


class TestSyncAssociationProfileCommandHandler:
    async def test_association_profile_is_ingested(self, stub_service):
        body = profile()
        knowledge = stub_service(association_knowledge, "AssociationKnowledge", "ingest", result={"version": "at:1:4"})

        result = await handlers.SyncAssociationProfileCommandHandler(database(), Settings()).handle(SyncAssociationProfileCommand(body))

        assert result == {"version": "at:1:4"}
        knowledge.ingest.assert_awaited_once_with(body)

    async def test_unconfigured_persistence_is_unavailable(self):
        with pytest.raises(ExecutionError) as error:
            await handlers.SyncAssociationProfileCommandHandler(no_database(), Settings()).handle(SyncAssociationProfileCommand(profile()))
        assert error.value.code == ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE

    def test_profile_needs_a_display_name(self):
        with pytest.raises(ValidationError):
            profile(display_name="")
