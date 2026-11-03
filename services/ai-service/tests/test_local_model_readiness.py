import asyncio
import json
import logging
from datetime import timedelta
from types import SimpleNamespace as Obj

import httpx
import pytest
from pydantic import ValidationError

from app.api.routes.health import ready
from app.core.config import Settings
from app.db.base import utc_now
from app.providers.local_model_readiness import LocalModel, LocalModelReadiness, primary_local_models


def settings(**changes):
    return Obj(local_model_warmup_enabled=True, local_ollama_url='http://127.0.0.1:11434',
               local_model_warmup_timeout_seconds=2, local_model_check_seconds=1,
               local_model_probe_seconds=300, **changes)


def catalog():
    provider = Obj(code='local', base_url='http://localhost:11434/v1', is_enabled=True)
    return [(provider, Obj(code=code, provider_model_name=name, model_kind=kind, is_enabled=True))
            for code, name, kind in [('chat', 'chat:3b', 'CHAT'), ('backup', 'unused:4b', 'CHAT'),
                                     ('embed', 'embed', 'EMBEDDING')]]


def entitlement(**changes):
    value = dict(is_entitled=True, effective_from=None, effective_until=utc_now()+timedelta(days=1),
                 ai_models=[{'provider_code': 'local', 'model_code': code}
                            for code in ['chat', 'backup', 'embed']])
    return Obj(**(value | changes))


def test_warms_package_primary_models_not_unused_enabled_backup():
    assert primary_local_models(catalog(), [entitlement()], 'http://127.0.0.1:11434') == [
        LocalModel('embed', 'EMBEDDING'), LocalModel('chat:3b', 'CHAT')]


def test_expired_disabled_and_remote_models_are_not_loaded():
    rows = catalog()
    assert primary_local_models(rows, [entitlement(effective_until=utc_now()-timedelta(seconds=1))],
                                'http://127.0.0.1:11434') == []
    assert primary_local_models(rows, [entitlement(is_entitled=False)], 'http://127.0.0.1:11434') == []
    rows[0][0].base_url = 'https://remote.invalid/v1'
    assert primary_local_models(rows, [entitlement()], 'http://127.0.0.1:11434') == []


class Warmup(LocalModelReadiness):
    async def assigned_models(self):
        return [LocalModel('embed', 'EMBEDDING'), LocalModel('chat:3b', 'CHAT')]


def test_warmup_exercises_inference_keeps_models_and_rechecks_after_restart():
    async def scenario():
        loaded, posts = [], []
        def handler(request):
            if request.url.path == '/api/ps':
                return httpx.Response(200, json={'models': loaded.copy()})
            body = json.loads(request.content)
            posts.append((request.url.path, body))
            loaded.append({'name': body['model'] + (':latest' if body['model'] == 'embed' else '')})
            return httpx.Response(200, json={'embeddings': [[0.1]]} if '/embed' in request.url.path
                                  else {'done': True, 'response': '{"ready":true}'})
        warm = Warmup(None, settings(), logging.getLogger('warmup-test'), transport=httpx.MockTransport(handler))
        assert not warm.ready
        await warm.check()
        assert warm.ready and warm.model_count == 2
        assert posts[0] == ('/api/embed', {'model': 'embed', 'input': 'ready', 'keep_alive': -1})
        assert posts[1][0] == '/api/generate' and posts[1][1]['options']['num_predict'] == 16
        assert posts[1][1]['keep_alive'] == -1 and 'format' in posts[1][1]
        await warm.check()
        assert len(posts) == 2  # Status polling never re-executes the model.
        assert await warm.ensure_ready()
        loaded.clear()  # Ollama restarted; the process itself was not restarted.
        assert not await warm.ensure_ready() and not warm.ready
        assert len(posts) == 2  # Admission does not call generation or consume quota.
        await warm.check()
        assert warm.ready and len(posts) == 4
        # A result from before a long idle period must not authorize another analysis on residency alone.
        warm._probed_at = {model: stamp-301 for model, stamp in warm._probed_at.items()}
        assert not await warm.ensure_ready() and len(posts) == 4
        await warm.check()
        assert warm.ready and len(posts) == 6
    asyncio.run(scenario())


def test_existing_models_also_get_keep_alive_renewed():
    async def scenario():
        calls = []
        def handler(request):
            calls.append(request.url.path)
            if request.url.path == '/api/ps':
                return httpx.Response(200, json={'models': [{'name': 'embed:latest'}, {'name': 'chat:3b'}]})
            return httpx.Response(200, json={'embeddings': [[0.1]]} if '/embed' in request.url.path
                                  else {'done': True, 'response': '{"ready":true}'})
        warm = Warmup(None, settings(), logging.getLogger('test'), transport=httpx.MockTransport(handler))
        await warm.check()
        assert warm.ready and calls.count('/api/generate') == 1 and calls.count('/api/embed') == 1
    asyncio.run(scenario())


def test_resident_chat_without_a_valid_inference_answer_is_not_ready():
    async def scenario():
        def handler(request):
            if request.url.path == '/api/ps':
                return httpx.Response(200, json={'models': [{'name': 'embed:latest'}, {'name': 'chat:3b'}]})
            return httpx.Response(200, json={'embeddings': [[0.1]]} if '/embed' in request.url.path
                                  else {'done': True, 'response': '{"ready":false}'})
        warm = Warmup(None, settings(), logging.getLogger('test'), transport=httpx.MockTransport(handler))
        with pytest.raises(ValueError):
            await warm.check()
        assert not warm.ready
    asyncio.run(scenario())


def test_local_hardware_ceiling_waits_without_reducing_remote_capacity():
    from app.providers.capacity import ProviderCapacity
    async def scenario():
        config = Obj(local_model_warmup_enabled=True, local_ollama_url='http://127.0.0.1:11434',
                     local_ollama_max_concurrency=1, model_queue_wait_seconds=1)
        cap = ProviderCapacity(settings=config)
        cap.configure(2)
        local = 'http://localhost:11434/v1'
        remote = 'https://remote.invalid/v1'
        assert cap.maximum_for(local) == 1 and cap.maximum_for(remote) == 2
        started = asyncio.Event()
        async def second():
            async with cap.hold(local):
                started.set()
        async with cap.hold(local):
            waiter = asyncio.create_task(second())
            await asyncio.sleep(0.02)
            assert not started.is_set() and cap.waiting(local) == 1
            async with cap.hold(remote):
                async with cap.hold(remote):
                    assert cap.running(remote) == 2
        await waiter
        assert started.is_set() and cap.running(local) == 0
    asyncio.run(scenario())


@pytest.mark.parametrize('failure', ['offline', 'invalid', 'evicted'])
def test_provider_failure_does_not_report_ready(failure):
    async def scenario():
        def handler(request):
            if failure == 'offline':
                raise httpx.ConnectError('private provider details', request=request)
            if request.url.path == '/api/ps':
                return httpx.Response(200, json={'models': []})
            if failure == 'invalid':
                return httpx.Response(200, json={'error': 'private error'})
            return httpx.Response(200, json={'embeddings': [[0.1]]} if '/embed' in request.url.path
                                  else {'done': True, 'response': '{"ready":true}'})
        warm = Warmup(None, settings(), logging.getLogger('test'), transport=httpx.MockTransport(handler))
        with pytest.raises((httpx.HTTPError, ValueError)):
            await warm.check()
        assert not warm.ready
    asyncio.run(scenario())


def test_health_tracks_warmup_without_claiming_database_is_unavailable():
    class Database:
        schemas = Obj(isolated=False)
        async def is_ready(self):
            return True
    async def scenario():
        models = Obj(status='warming', model_count=2, ready=False)
        async def ensure_ready():
            return models.ready
        models.ensure_ready = ensure_ready
        request = Obj(app=Obj(state=Obj(database=Database(), local_models=models)))
        response = await ready(request)
        assert response.status_code == 503 and json.loads(response.body)['local_models'] == 'warming'
        models.status, models.ready = 'ready', True
        response = await ready(request)
        assert response.status_code == 200 and json.loads(response.body)['status'] == 'ready'
    asyncio.run(scenario())


@pytest.mark.parametrize('origin', ['http://remote.invalid', 'https://127.0.0.1',
                                   'http://user:secret@localhost:11434', 'http://localhost:11434/v1'])
def test_local_warmup_rejects_non_loopback_or_credential_urls(origin):
    with pytest.raises(ValidationError):
        Settings(_env_file=None, AI_ENVIRONMENT='Development', AI_LOCAL_MODEL_WARMUP_ENABLED=True,
                 AI_LOCAL_OLLAMA_URL=origin)


def test_production_does_not_enable_local_warmup():
    with pytest.raises(ValidationError):
        Settings(_env_file=None, AI_ENVIRONMENT='Production', AI_LOCAL_MODEL_WARMUP_ENABLED=True)


def test_warmup_gate_keeps_authentication_and_signed_scope(tmp_path):
    import time
    from uuid import uuid4
    import jwt
    from cryptography.hazmat.primitives import serialization
    from cryptography.hazmat.primitives.asymmetric import rsa
    from fastapi.testclient import TestClient
    from app.main import create_app
    key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    public = tmp_path/'public.pem'
    public.write_bytes(key.public_key().public_bytes(serialization.Encoding.PEM,
                       serialization.PublicFormat.SubjectPublicKeyInfo))
    config = Settings(_env_file=None, AI_ENVIRONMENT='Test', ConnectionStrings__DefaultConnection=None,
                      AI_IAM_ISSUER='https://fixture.invalid', AI_IAM_AUDIENCE='fixture-ai',
                      AI_IAM_EXPECTED_KID='fixture-key', AI_IAM_PUBLIC_KEY_PATH=str(public),
                      AI_INSIGHTS_ENGAGEMENT_KEY_ID='fixture-key', AI_ALLOWED_SERVICE_SUBJECTS='insights-audit-service',
                      AI_REDIS_CACHE_ENABLED=False, AI_GRPC_ENABLED=False, AI_MAINTENANCE_ENABLED=False)
    tenant = str(uuid4())
    def token(**changes):
        now = int(time.time())
        claims = dict(iss='https://fixture.invalid', aud='fixture-ai', sub='insights-audit-service',
                      service='insights-audit-service', iat=now, nbf=now, exp=now+60, jti=str(uuid4()),
                      tenant=tenant, scope='ai.engagement.analyze') | changes
        return jwt.encode(claims, key, algorithm='RS256', headers={'kid': 'fixture-key', 'typ': 'JWT'})
    class Waiting:
        calls = 0
        async def ensure_ready(self):
            self.calls += 1
            return False
    app = create_app(config)
    with TestClient(app) as client:
        waiting = app.state.local_models = Waiting()
        path = '/internal/ai/engagement/analyze'
        assert client.post(path, json={'tenant_id': tenant}).status_code == 401
        headers = {'Authorization': 'Bearer '+token(scope='wrong'), 'X-Correlation-Id': 'test',
                   'Idempotency-Key': 'warmup-test'}
        assert client.post(path, json={'tenant_id': tenant}, headers=headers).status_code == 403
        assert waiting.calls == 0
        headers['Authorization'] = 'Bearer '+token()
        body = {'tenant_id': tenant, 'retrieval_query': 'association company membership',
                'subject_type': 'MEMBERSHIP_ASSESSMENT', 'external_subject_id': str(uuid4()),
                'subject_version': 'v1', 'interaction_summary': '{}'}
        assert client.post(path, json=body | {'tenant_id': str(uuid4())}, headers=headers).status_code == 403
        assert waiting.calls == 0
        result = client.post(path, json=body, headers=headers)
        assert result.status_code == 503 and result.json()['code'] == 'AI_BUSY' and waiting.calls == 1
        assert result.headers['cache-control'] == 'no-store'
