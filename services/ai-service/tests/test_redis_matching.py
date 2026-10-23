from contextlib import asynccontextmanager
from types import SimpleNamespace
from uuid import uuid4
import pytest
from app.schemas.matching import MatchRequest, RankedCandidate
from app.services.matching_service import MatchingService
from app.services.matching_validation import prepare_match
from app.services.redis_cache import RedisCache
from test_redis_cache import FakeRedis, settings

@pytest.mark.asyncio
async def test_ranking_cache_respects_pool_units_exclusions_and_model_manifest(monkeypatch):
    from app.services import cache_manifest, entitlement
    candidate, unit = (uuid4(), uuid4())
    state = dict(version='v1', unit_version=1, model='model-a', calls=0)

    class Session:

        async def execute(self, statement):
            return SimpleNamespace(all=lambda: [(unit, 'content-hash', 'post-a', state['unit_version'])])

    @asynccontextmanager
    async def sessions():
        yield Session()

    async def permitted(*args):
        return SimpleNamespace()

    async def manifest(*args, **kwargs):
        return {'model': state['model']}
    monkeypatch.setattr(entitlement, 'require_entitlement', permitted)
    monkeypatch.setattr(cache_manifest, 'model_manifest', manifest)

    class Matching(MatchingService):

        async def pool(self, session, prepared):
            return ((candidate, state['version'], 'profile-hash'),)

        async def _semantic_snapshot(self, prepared):
            state['calls'] += 1
            row = RankedCandidate(candidate, 'b2b:company-a', 'COMPANY', state['version'], 'A', 1, 0.8, 'profile-hash', unit, 'post-a', state['unit_version'])
            return (await self.pool(None, prepared), (row,))
    db = SimpleNamespace(sessions=sessions, redis_cache=RedisCache(settings(), cache=FakeRedis(), control=FakeRedis()))
    service = Matching(db, settings())
    request = MatchRequest(tenant_id=uuid4(), subject_type='NEED', external_subject_id='post', subject_version='1', query_text='Cần mua bao bì', subject_direction='BUY', owner_company_id=uuid4())
    prepared = prepare_match(request, settings())
    await service.semantic_snapshot(prepared)
    result = await service.semantic_snapshot(prepared)
    assert state['calls'] == 1 and result[1][0].candidate_id == candidate
    state['version'] = 'v2'
    await service.semantic_snapshot(prepared)
    assert state['calls'] == 2
    state['unit_version'] = 2
    await service.semantic_snapshot(prepared)
    assert state['calls'] == 3
    state['model'] = 'model-b'
    await service.semantic_snapshot(prepared)
    assert state['calls'] == 4
    excluded = prepare_match(request.model_copy(update={'exclude_external_candidate_ids': ['b2b:company-a']}), settings())
    await service.semantic_snapshot(excluded)
    assert state['calls'] == 5
