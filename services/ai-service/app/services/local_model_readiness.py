"""Development Ollama warmup, independent of inference deadlines, tenant execution and quota."""
import asyncio
import json
import time
from dataclasses import dataclass
from urllib.parse import urlsplit

import httpx
from sqlalchemy import select

from app.db.base import utc_now
from app.models import AiModel, AiProvider
from app.models.entitlement import AiEntitlementProjection
from app.services.model_selector import validate_base_url
from app.services.errors import ExecutionError


@dataclass(frozen=True)
class LocalModel:
    name: str
    kind: str


def origin_key(url):
    value = urlsplit(url)
    if value.username or value.password or value.query or value.fragment:
        return None
    host = '127.0.0.1' if value.hostname in {'localhost', '127.0.0.1', '::1'} else value.hostname
    return value.scheme, host, value.port or (443 if value.scheme == 'https' else 80)


def primary_local_models(catalog, entitlements, origin):
    """Follow package order, not every enabled model in the administration catalog."""
    available = {(provider.code, model.code): (provider, model)
                 for provider, model in catalog if provider.is_enabled and model.is_enabled}
    selected = set()
    now = utc_now()
    for entitlement in entitlements:
        if (not entitlement.is_entitled or not entitlement.effective_until or entitlement.effective_until <= now
                or entitlement.effective_from and entitlement.effective_from > now):
            continue
        kinds = set()
        for entry in entitlement.ai_models or []:
            pair = available.get((entry.get('provider_code'), entry.get('model_code')))
            if pair is None:
                continue
            provider, model = pair
            try:
                validate_base_url(provider.base_url)
            except ExecutionError:
                continue
            if model.model_kind not in {'CHAT', 'EMBEDDING'} or model.model_kind in kinds:
                continue
            kinds.add(model.model_kind)
            if (provider.base_url and origin_key(provider.base_url) == origin_key(origin)
                    and urlsplit(provider.base_url).path.rstrip('/') in {'', '/v1'}):
                selected.add(LocalModel(model.provider_model_name, model.model_kind))
    # Embedding first, chat last; verify both remain resident after loading.
    return sorted(selected, key=lambda model: (model.kind != 'EMBEDDING', model.name))


def resident(name, models):
    return any(name == row.get('name') or name == row.get('model')
               or (':' not in name and name + ':latest' in {row.get('name'), row.get('model')})
               for row in models)


class LocalModelReadiness:
    def __init__(self, database, settings, logger, *, transport=None):
        self.database, self.settings, self.logger = database, settings, logger
        self.transport = transport
        self.status = 'warming' if settings.local_model_warmup_enabled else 'disabled'
        self.model_count = 0
        self.models = []
        self._warmed = set()
        self._probed_at = {}
        self._wakeup = asyncio.Event()

    @property
    def ready(self):
        return self.status in {'disabled', 'ready', 'not_required'}

    async def assigned_models(self):
        if not self.database.sessions:
            raise ValueError('Database unavailable')
        async with self.database.sessions() as session:
            catalog = (await session.execute(select(AiProvider, AiModel)
                       .join(AiModel, AiModel.provider_id == AiProvider.id))).all()
            entitlements = (await session.scalars(select(AiEntitlementProjection))).all()
        return primary_local_models(catalog, entitlements, self.settings.local_ollama_url)

    async def _running(self, client):
        response = await client.get('/api/ps', timeout=5)
        response.raise_for_status()
        value = response.json()
        if not isinstance(value, dict) or not isinstance(value.get('models'), list):
            raise ValueError('Invalid model status')
        return value['models']

    async def check(self):
        models = await self.assigned_models()
        self.models = models
        self.model_count = len(models)
        if not models:
            self.status = 'not_required'
            return
        async with httpx.AsyncClient(base_url=self.settings.local_ollama_url.rstrip('/'),
                transport=self.transport, trust_env=False, follow_redirects=False,
                timeout=httpx.Timeout(self.settings.local_model_warmup_timeout_seconds, connect=5)) as client:
            running = await self._running(client)
            self._warmed.intersection_update(model for model in models if resident(model.name, running))
            for model in models:
                # First pass exercises inference too: resident weights alone do not prove CUDA kernels are warm.
                if model in self._warmed and resident(model.name, running) and self._probe_current(model):
                    continue
                self.status = 'warming'
                async with asyncio.timeout(self.settings.local_model_warmup_timeout_seconds):
                    if model.kind == 'EMBEDDING':
                        response = await client.post('/api/embed', json={
                            'model': model.name, 'input': 'ready', 'keep_alive': -1})
                    else:
                        response = await client.post('/api/generate', json={
                            'model': model.name, 'prompt': 'Return only this JSON: {"ready":true}',
                            'format': {'type': 'object', 'properties': {'ready': {'type': 'boolean'}},
                                       'required': ['ready'], 'additionalProperties': False},
                            'options': {'temperature': 0, 'num_predict': 16},
                            'stream': False, 'keep_alive': -1})
                    response.raise_for_status()
                    result = response.json()
                    if (not isinstance(result, dict) or 'error' in result
                            or model.kind == 'CHAT' and (result.get('done') is not True
                                or json.loads(result.get('response', 'null')) != {'ready': True})
                            or model.kind == 'EMBEDDING' and not (isinstance(result.get('embeddings'), list)
                                and len(result['embeddings']) == 1 and result['embeddings'][0])):
                        raise ValueError('Model warmup failed')
                self._warmed.add(model)
                self._probed_at[model] = time.monotonic()
            running = await self._running(client)
            if not all(resident(model.name, running) for model in models):
                raise ValueError('Models could not stay resident together')
            self.status = 'ready'

    def _probe_current(self, model):
        return time.monotonic() - self._probed_at.get(model, float('-inf')) < self.settings.local_model_probe_seconds

    async def ensure_ready(self):
        if self.status in {'disabled', 'not_required'}:
            return True
        if not self.ready:
            return False
        if not all(self._probe_current(model) for model in self.models):
            self.status = 'warming'
            self._wakeup.set()
            return False
        try:
            async with httpx.AsyncClient(base_url=self.settings.local_ollama_url.rstrip('/'),
                    transport=self.transport, trust_env=False, follow_redirects=False) as client:
                running = await self._running(client)
            if all(resident(model.name, running) for model in self.models):
                return True
            self.status = 'warming'
        except Exception:
            self.status = 'unavailable'
        # A new analysis notices an Ollama restart without waiting for the periodic check.
        self._wakeup.set()
        return False

    async def run(self):
        previous = None
        while True:
            try:
                await self.check()
            except asyncio.CancelledError:
                raise
            except Exception:
                # Never log URLs, provider bodies, package data or credentials.
                self.status = 'unavailable'
            if self.status != previous:
                self.logger.info('local_models_status status=%s count=%d', self.status, self.model_count)
                previous = self.status
            try:
                await asyncio.wait_for(self._wakeup.wait(), self.settings.local_model_check_seconds)
            except TimeoutError:
                pass
            self._wakeup.clear()
