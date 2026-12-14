import pytest

pytestmark = pytest.mark.integration


async def test_runtime_shows_shared_models_without_inference_or_tenant_entitlement(ai_host):
    ai_host.models.calls.clear()
    response = await ai_host.client.get('/internal/ai/admin/runtime',
        headers=ai_host.headers(subject='platform-tenant-service'))

    assert response.status_code == 200, response.text
    body = response.json()
    assert body['configured'] is True and body['configuration_source'] == 'DEPLOYMENT'
    assert body['chat']['model_code'] == 'chat'
    assert body['embedding']['model_code'] == 'embedding'
    assert 'base_url' not in body['chat'] and 'password' not in response.text
    assert not ai_host.models.calls


@pytest.mark.parametrize('authorized', [False, True])
async def test_runtime_rejects_missing_or_non_admin_service_identity(ai_host, authorized):
    headers = ai_host.headers(subject='company-membership-service') if authorized else {}
    response = await ai_host.client.get('/internal/ai/admin/runtime', headers=headers)

    assert response.status_code in {401, 403}, response.text
    assert not ai_host.models.calls


async def test_missing_deployment_model_reports_unconfigured_instead_of_selecting_another(ai_host):
    ai_host.settings.runtime_chat_model = 'not-registered'
    response = await ai_host.client.get('/internal/ai/admin/runtime',
        headers=ai_host.headers(subject='platform-tenant-service'))

    assert response.status_code == 200, response.text
    body = response.json()
    assert body['configured'] is False and body['code'] == 'AI_MODEL_NOT_CONFIGURED'
    assert body['chat'] is None and body['embedding']['model_code'] == 'embedding'
    assert not ai_host.models.calls


from unittest.mock import AsyncMock
from sqlalchemy import func, select
from app.models import AiModel, AiProvider, AiContextEmbedding
from app.models.runtime import AiRuntimeModels
from app.db.tenancy import tenant_scope
from app.features.admin_configuration.provider_connection import ProviderConnectionTester
from app.features.knowledge.embedding_reconciliation import reconcile_once
import logging


def admin_headers(host):
    return host.headers(subject='platform-tenant-service')


async def current(host):
    response = await host.client.get('/internal/ai/admin/runtime', headers=admin_headers(host))
    assert response.status_code == 200, response.text
    return response.json()


def selection_body(runtime, *, chat='chat', embedding='embedding', confirmed=False):
    return dict(chat=dict(provider_code='integration', model_code=chat),
        embedding=dict(provider_code='integration', model_code=embedding), expected_version=runtime['version'],
        embedding_reindex_confirmed=confirmed)


async def add_model(host, code, kind):
    async with host.database.sessions.begin() as session:
        provider = await session.scalar(select(AiProvider).where(AiProvider.code == 'integration'))
        row = AiModel(provider_id=provider.id, code=code, display_name=code, provider_model_name=code,
            model_kind=kind, context_window=8192, max_output_tokens=1024 if kind == 'CHAT' else None, is_enabled=True)
        session.add(row)
        await session.flush()
        return row.id


@pytest.fixture
def connection_ok(monkeypatch):
    check = AsyncMock(return_value=dict(success=True, model_available=True, model_kind_supported=True))
    monkeypatch.setattr(ProviderConnectionTester, 'test', check)
    return check


async def test_adding_an_enabled_model_preserves_the_previously_running_pair(ai_host, monkeypatch):
    monkeypatch.setattr(ProviderConnectionTester, 'model_kinds', AsyncMock(return_value=('CHAT',)))
    response = await ai_host.client.put('/internal/ai/admin/models/another', headers=admin_headers(ai_host), json=dict(
        provider_code='integration', display_name='Another model', provider_model_name='another', model_kind='CHAT',
        context_window=8192, max_output_tokens=1024, is_enabled=True))
    assert response.status_code == 200, response.text
    state = await current(ai_host)
    assert state['configured'] is True and state['chat']['model_code'] == 'chat'
    assert state['embedding']['model_code'] == 'embedding'
    assert state['configuration_source'] == 'ADMIN_CONFIGURATION'


async def test_sa_switches_chat_and_a_stale_tab_cannot_switch_it_back(ai_host, connection_ok):
    await add_model(ai_host, 'chat-v2', 'CHAT')
    # Explicit bootstrap codes keep the previous selection unambiguous until SA saves.
    ai_host.settings.runtime_chat_model = 'chat'
    state = await current(ai_host)
    response = await ai_host.client.put('/internal/ai/admin/runtime', headers=admin_headers(ai_host),
        json=selection_body(state, chat='chat-v2'))
    assert response.status_code == 200, response.text
    assert response.json()['chat']['model_code'] == 'chat-v2'
    assert connection_ok.await_count == 2
    stale = await ai_host.client.put('/internal/ai/admin/runtime', headers=admin_headers(ai_host),
        json=selection_body(state))
    assert stale.status_code == 409 and stale.json()['code'] == 'AI_ADMIN_CONFIGURATION_CONFLICT'
    assert (await current(ai_host))['chat']['model_code'] == 'chat-v2'


async def test_runtime_rejects_wrong_kind_and_unreachable_models_without_changing_selection(ai_host, connection_ok):
    state = await current(ai_host)
    invalid = await ai_host.client.put('/internal/ai/admin/runtime', headers=admin_headers(ai_host),
        json=selection_body(state, chat='embedding'))
    assert invalid.status_code == 422 and invalid.json()['code'] == 'AI_RUNTIME_MODEL_INVALID'
    connection_ok.assert_not_awaited()
    connection_ok.return_value = dict(success=False)
    rejected = await ai_host.client.put('/internal/ai/admin/runtime', headers=admin_headers(ai_host), json=selection_body(state))
    assert rejected.status_code == 422 and rejected.json()['code'] == 'AI_RUNTIME_CONNECTION_FAILED'
    assert (await current(ai_host))['version'] == state['version']


async def test_current_model_and_provider_cannot_be_disabled_or_deleted(ai_host, monkeypatch):
    monkeypatch.setattr(ProviderConnectionTester, 'model_kinds', AsyncMock(return_value=('CHAT',)))
    provider = await ai_host.client.put('/internal/ai/admin/providers/integration', headers=admin_headers(ai_host),
        json=dict(display_name='Integration', base_url='https://models.integration.test/v1', max_concurrency=1, is_enabled=False))
    assert provider.status_code == 409 and provider.json()['code'] == 'AI_RUNTIME_RESOURCE_IN_USE'
    model = await ai_host.client.request('DELETE', '/internal/ai/admin/models/chat?provider_code=integration', headers=admin_headers(ai_host), json={})
    assert model.status_code == 409 and model.json()['code'] == 'AI_RUNTIME_RESOURCE_IN_USE'
    assert (await current(ai_host))['configured'] is True


async def test_usage_policy_is_removed_without_losing_selected_models(ai_host, connection_ok):
    state = await current(ai_host)
    chosen = await ai_host.client.put('/internal/ai/admin/runtime', headers=admin_headers(ai_host), json=selection_body(state))
    assert chosen.status_code == 200, chosen.text
    for method in ('GET', 'PUT'):
        response = await ai_host.client.request(method, '/internal/ai/admin/usage-policy', headers=admin_headers(ai_host), json={} if method == 'PUT' else None)
        assert response.status_code == 404, response.text
    async with ai_host.database.sessions() as session:
        row = await session.get(AiRuntimeModels, 1)
        assert row.chat_model_id is not None and row.embedding_model_id is not None
    assert (await current(ai_host))['version'] == chosen.json()['version']


async def test_embedding_switch_requires_confirmation_and_rebuilds_only_authorized_vectors(ai_host, connection_ok):
    tenant = await ai_host.tenant()
    await ai_host.document(tenant)
    other = await ai_host.tenant(capability='B2B_NETWORKING')
    await ai_host.document(other, index=False)
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            old_count = await session.scalar(select(func.count()).select_from(AiContextEmbedding))
    assert old_count > 0
    # A chat entitlement must not grant background indexing of MF06 guidance.
    await ai_host.document(tenant, source_type='ENGAGEMENT_GUIDANCE', index=False)
    new_id = await add_model(ai_host, 'embedding-v2', 'EMBEDDING')
    ai_host.settings.runtime_embedding_model = 'embedding'
    state = await current(ai_host)
    response = await ai_host.client.put('/internal/ai/admin/runtime', headers=admin_headers(ai_host),
        json=selection_body(state, embedding='embedding-v2'))
    assert response.status_code == 409 and response.json()['code'] == 'AI_EMBEDDING_REINDEX_CONFIRMATION_REQUIRED'
    response = await ai_host.client.put('/internal/ai/admin/runtime', headers=admin_headers(ai_host),
        json=selection_body(state, embedding='embedding-v2', confirmed=True))
    assert response.status_code == 200, response.text
    assert await reconcile_once(ai_host.database, ai_host.settings, logging.getLogger('test')) == old_count
    calls = len(ai_host.models.calls)
    assert await reconcile_once(ai_host.database, ai_host.settings, logging.getLogger('test')) == 0
    assert len(ai_host.models.calls) == calls
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiContextEmbedding)) == 2 * old_count
            assert await session.scalar(select(func.count()).select_from(AiContextEmbedding).where(AiContextEmbedding.model_id == new_id)) == old_count
    with tenant_scope(other):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiContextEmbedding)) == 0


async def test_reconciliation_indexes_b2b_with_its_own_entitlement_without_chat(ai_host):
    import hashlib
    from uuid import uuid4
    from app.models import AiMatchCandidate, AiMatchUnit, AiMatchUnitEmbedding
    tenant = await ai_host.tenant(capability='B2B_NETWORKING')
    content = 'Doanh nghiệp cung cấp giải pháp quản lý kho và bán hàng.'
    digest = hashlib.sha256(content.encode()).hexdigest()
    with tenant_scope(tenant):
        async with ai_host.database.sessions.begin() as session:
            candidate = AiMatchCandidate(tenant_id=tenant, candidate_type='COMPANY', external_candidate_id=str(uuid4()),
                source_version='1', display_name='Demo company', profile_text=content, profile_sha256=digest, is_active=True)
            session.add(candidate)
            await session.flush()
            session.add(AiMatchUnit(candidate_id=candidate.id, unit_index=0, kind='PROFILE', content=content, content_sha256=digest))
    assert await reconcile_once(ai_host.database, ai_host.settings, logging.getLogger('test')) == 1
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiMatchUnitEmbedding)) == 1
            assert await session.scalar(select(func.count()).select_from(AiContextEmbedding)) == 0
