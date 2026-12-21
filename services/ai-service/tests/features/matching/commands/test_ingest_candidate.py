"""Publish partner data once per version. N = normal, A = abnormal, B = boundary."""

from uuid import uuid4

import pytest

from app.core.config import Settings
from app.core.errors import ErrorCode, ExecutionError
from app.features.matching.commands import IngestCandidateCommand
from app.features.matching.handlers import IngestCandidateCommandHandler
from app.features.matching.schemas import CandidatePostProjection, CandidateProjectionRequest
from tests.common.fakes import FakeSession, database


def candidate(external_id="b2b:1", **options):
    return CandidateProjectionRequest(
        tenant_id=uuid4(), external_candidate_id=external_id, source_version="3",
        display_name="Minh Phát", profile_text="Công ty bao bì", **options,
    )


async def ingest(session, body):
    session.add_all = session.added.extend
    handler = IngestCandidateCommandHandler(database(session), Settings())
    return await handler.handle(IngestCandidateCommand(body))


class TestIngestCandidateCommandHandler:
    """Keep the profile separate from the post used as matching evidence."""

    async def test_N_offer_keeps_direction_and_version(self):
        post = CandidatePostProjection(external_post_id=uuid4(), direction="SELL", post_version=2,
                                       content="Bán thùng carton", category_code="BOX")
        session = FakeSession()
        body = candidate(posts=[post])

        result = await ingest(session, body)

        company, profile, offer = session.added
        assert company.tenant_id == body.tenant_id
        assert result.candidate_id == company.id == profile.candidate_id == offer.candidate_id
        assert (profile.kind, profile.content) == ("PROFILE", body.profile_text)
        assert (offer.kind, offer.external_post_id, offer.direction, offer.post_version,
                offer.content, offer.category_code) == ("POST", str(post.external_post_id), "SELL", 2, post.content, "BOX")

    async def test_A_reserved_identity_is_rejected(self):
        with pytest.raises(ExecutionError) as error:
            await ingest(FakeSession(), candidate("cm:company-1"))
        assert error.value.code == ErrorCode.MATCH_INVALID_INPUT

    async def test_A_changed_content_cannot_overwrite_same_version(self):
        body, first = candidate(), FakeSession()
        await ingest(first, body)
        retry = FakeSession(first.added[0])

        with pytest.raises(ExecutionError) as error:
            await ingest(retry, body.model_copy(update={"profile_text": "Thực phẩm"}))

        assert error.value.code == ErrorCode.MATCH_CANDIDATE_VERSION_CONFLICT
        assert not retry.added

    async def test_B_identical_retry_does_not_reactivate_a_removed_company(self):
        body, first = candidate(), FakeSession()
        original = await ingest(first, body)
        first.added[0].is_active = False
        retry = FakeSession(first.added[0])

        result = await ingest(retry, body)

        assert result.duplicate and not result.is_active
        assert result.candidate_id == original.candidate_id
        assert not retry.added
