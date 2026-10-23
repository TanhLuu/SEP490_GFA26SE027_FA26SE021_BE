import asyncio
from types import SimpleNamespace
from uuid import uuid4
from unittest.mock import AsyncMock

import pytest
from app.services.entitlement import require_entitlement
from app.services.errors import ExecutionError
from app.services.feature_scope import ANALYSIS, CHAT, MATCHING, current_feature, feature_scope, scoped_execution
from app.services.hybrid_context_retriever import QueryEmbeddingCache
from app.schemas.entitlement import EntitlementSnapshot
from app.db.base import utc_now
from datetime import timedelta


async def test_matching_and_analysis_use_their_own_rights_without_chat_access():
    tenant=uuid4();now=utc_now()
    enabled=SimpleNamespace(is_entitled=True,source_evaluated_at=now,effective_from=now-timedelta(seconds=1),effective_until=now+timedelta(minutes=1))
    rows={(tenant,MATCHING):enabled,(tenant,ANALYSIS):enabled}
    session=SimpleNamespace(get=AsyncMock(side_effect=lambda model,key:rows.get(key)))
    for feature in (MATCHING,ANALYSIS):
        with feature_scope(feature):
            assert await require_entitlement(session,tenant) is enabled
    with pytest.raises(ExecutionError):await require_entitlement(session,tenant)
    assert current_feature()==CHAT


async def test_concurrent_execution_and_nested_embeddings_cannot_leak_feature_scope():
    observed=[]
    class Service:
        @scoped_execution
        async def execute(self,request):
            await asyncio.sleep(0)
            observed.append((request.capability,current_feature()))
            if request.capability!='embedding.generate':
                await self.execute(SimpleNamespace(capability='embedding.generate'))
    service=Service()
    await asyncio.gather(*(service.execute(SimpleNamespace(capability=capability)) for capability in
        ('recommendation.explanation','engagement.analysis','assistant.grounded')))
    assert ('recommendation.explanation',MATCHING) in observed
    assert ('engagement.analysis',ANALYSIS) in observed
    assert ('assistant.grounded',CHAT) in observed
    assert {feature for capability,feature in observed if capability=='embedding.generate'}=={CHAT,MATCHING,ANALYSIS}
    assert current_feature()==CHAT


def test_query_vectors_are_not_shared_across_feature_model_policies():
    cache=QueryEmbeddingCache(SimpleNamespace(query_embedding_cache_seconds=60,query_embedding_cache_max_entries=5))
    tenant=uuid4()
    with feature_scope(MATCHING):cache.put(tenant,'same question',uuid4(),'x'*64,[1,0])
    with feature_scope(ANALYSIS):assert cache.get(tenant,'same question') is None
    with feature_scope(MATCHING):assert cache.get(tenant,'same question') is not None


@pytest.mark.parametrize('feature',[CHAT,MATCHING,ANALYSIS])
def test_platform_projection_accepts_each_explicit_feature(feature):
    now=utc_now()
    snapshot=EntitlementSnapshot(tenant_id=uuid4(),capability_code=feature,is_entitled=True,
        effective_until=now+timedelta(minutes=1),source_subscription_id=uuid4(),source_plan_version_id=uuid4(),
        source_revision=1,source_evaluated_at=now)
    assert snapshot.capability_code==feature
