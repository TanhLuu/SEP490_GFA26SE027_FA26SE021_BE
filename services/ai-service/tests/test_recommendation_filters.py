from uuid import uuid4

import pytest
from pydantic import ValidationError
from sqlalchemy import text

from app.core.config import Settings
from app.db.session import Database
from app.schemas.integration import RecommendationBody
from app.schemas.matching import CandidateProjectionRequest, MatchRequest
from app.services.candidate_projection import CandidateProjectionService
from app.services.recommendation_service import RecommendationService
from conftest import migrate, test_database_url as database_url


def test_recommendation_filters_are_validated_symbolic_identities():
    tenant = uuid4()
    body = RecommendationBody(tenant_id=tenant, subject_type="NEED", external_subject_id="n", subject_version="v",
                              query_text="solar", candidate_id_prefix="b2b:",
                              exclude_external_candidate_ids=["b2b:2", "b2b:1", "b2b:2"])
    assert body.exclude_external_candidate_ids == ["b2b:1", "b2b:2"]
    for invalid in ({"candidate_id_prefix": "B2B:"}, {"candidate_id_prefix": "b2b"}, {"candidate_id_prefix": "b2b:%"},
                    {"exclude_external_candidate_ids": [" "]}, {"exclude_external_candidate_ids": ["a\nb"]},
                    {"exclude_external_candidate_ids": ["x" * 129]},
                    {"exclude_external_candidate_ids": [str(i) for i in range(1001)]}):
        with pytest.raises(ValidationError):
            RecommendationBody(tenant_id=tenant, subject_type="NEED", external_subject_id="n", subject_version="v",
                               query_text="solar", **invalid)


async def test_recommendation_keeps_only_prefixed_and_not_excluded_candidates():
    url = database_url("recommendations")  # shared disposable workflow DB; reset on entry
    migrate(url, "downgrade", "base")
    migrate(url)
    database = Database(url)
    settings = Settings(AI_ENVIRONMENT="Test", AI_MATCH_DEFAULT_TOP_K=10, AI_MATCH_MAX_TOP_K=20)
    projection, service = CandidateProjectionService(database, settings), RecommendationService(database, settings)
    tenant, marker = uuid4(), "filtermarker" + uuid4().hex
    try:
        # The same company projected twice under different namespaces must not take two slots.
        for external, count in (("company:alpha", 5), ("b2b:alpha", 4), ("b2b:owner", 6), ("b2b:beta", 2), ("b2b:blocked", 3)):
            await projection.ingest(CandidateProjectionRequest(tenant_id=tenant, external_candidate_id=external,
                source_version="v1", profile_text=(marker + " solar ") * count))
        # "cm:" identities are reserved for the Company membership sync; emulate one directly.
        async with database.sessions.begin() as session:
            await session.execute(text("UPDATE ai_match_candidates SET external_candidate_id='cm:alpha' "
                                       "WHERE tenant_id=:tenant AND external_candidate_id='company:alpha'"), {"tenant": tenant})
        base = MatchRequest(tenant_id=tenant, subject_type="NEED", external_subject_id="need-1", subject_version="v1",
                            query_text="solar " + marker, top_k=10)
        unfiltered = await service.recommend(base)
        assert {x.external_candidate_id for x in unfiltered.recommendations} == {
            "cm:alpha", "b2b:alpha", "b2b:owner", "b2b:beta", "b2b:blocked"}

        filtered = await service.recommend(base.model_copy(update={
            "candidate_id_prefix": "b2b:", "exclude_external_candidate_ids": ["b2b:owner", "b2b:blocked"]}))
        assert [x.external_candidate_id for x in filtered.recommendations] == ["b2b:alpha", "b2b:beta"]
        assert [x.rank for x in filtered.recommendations] == [1, 2]
        assert filtered.candidate_count == 2

        # A prefix is matched literally (LIKE wildcards are escaped).
        await projection.ingest(CandidateProjectionRequest(tenant_id=tenant, external_candidate_id="b2bx:other",
            source_version="v1", profile_text=marker))
        literal = await service.recommend(base.model_copy(update={"candidate_id_prefix": "b2b:"}))
        assert all(x.external_candidate_id.startswith("b2b:") for x in literal.recommendations)
    finally:
        await database.close()
        migrate(url, "downgrade", "base")
