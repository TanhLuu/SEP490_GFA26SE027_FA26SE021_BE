import logging
from types import SimpleNamespace
from unittest.mock import AsyncMock

import httpx
import pytest

from app.providers.local_model_readiness import LocalModelReadiness, LocalModel


@pytest.mark.asyncio
async def test_one_gpu_can_swap_models_without_repeating_warmup_and_recovers_after_restart():
    installed = {"vectors", "chat"}
    running = []
    probes = []
    offline = False

    def respond(request):
        if offline:
            raise httpx.ConnectError("unavailable")
        path = request.url.path
        if path in ("/api/ps", "/api/tags"):
            names = running if path == "/api/ps" else installed
            return httpx.Response(200, json={"models": [{"name": name} for name in names]})
        probes.append(path)
        if path == "/api/embed":
            running[:] = ["vectors"]
            return httpx.Response(200, json={"embeddings": [[1.0]]})
        assert path == "/api/generate"
        running[:] = ["chat"]
        return httpx.Response(200, json={"done": True, "response": '{"ready":true}'})

    settings = SimpleNamespace(local_model_warmup_enabled=True, local_ollama_url="http://localhost",
                               local_model_warmup_timeout_seconds=5, local_model_probe_seconds=300)
    monitor = LocalModelReadiness(None, settings, logging.getLogger(), transport=httpx.MockTransport(respond))
    monitor.assigned_models = AsyncMock(return_value=[LocalModel("vectors", "EMBEDDING"), LocalModel("chat", "CHAT")])
    await monitor.check()
    assert monitor.status == "on_demand" and await monitor.ensure_ready()
    running[:] = ["vectors"]
    await monitor.check()
    assert probes == ["/api/embed", "/api/generate"]
    offline = True
    assert not await monitor.ensure_ready()
    offline = False
    running.clear()
    await monitor.check()
    assert await monitor.ensure_ready() and len(probes) == 4
    running[:] = ["vectors", "chat"]
    await monitor.check()
    assert monitor.status == "ready"
    running[:] = ["chat"]
    installed.remove("vectors")
    with pytest.raises(ValueError, match="missing"):
        await monitor.check()
    assert not await monitor.ensure_ready()
