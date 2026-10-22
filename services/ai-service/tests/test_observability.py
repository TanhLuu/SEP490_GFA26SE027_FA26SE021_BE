from types import SimpleNamespace

import pytest

from app.observability import MetricsMiddleware, configure


@pytest.mark.asyncio
async def test_stream_is_measured_once_with_bounded_status_only():
    rows = []
    histogram = SimpleNamespace(record=lambda value, attributes: rows.append((value, attributes)))

    async def stream(scope, receive, send):
        await send({"type": "http.response.start", "status": 503})
        await send({"type": "http.response.body", "body": b"private content", "more_body": True})
        await send({"type": "http.response.body", "body": b"done"})

    async def send(message):
        pass

    await MetricsMiddleware(stream, histogram)({"type": "http", "path": "/tenants/private-id", "query_string": b"token=secret"}, None, send)
    assert len(rows) == 1
    assert rows[0][0] >= 0
    assert rows[0][1] == {"status_class": "5xx"}
    await MetricsMiddleware(stream, histogram)({"type": "http", "path": "/health/ready"}, None, send)
    assert len(rows) == 1


def test_opt_in_and_production_endpoint_guard(monkeypatch):
    app = SimpleNamespace(state=SimpleNamespace(settings=SimpleNamespace(environment="Production")))
    monkeypatch.delenv("BIZCONNECT_OBSERVABILITY_ENABLED", raising=False)
    configure(app)
    assert not hasattr(app.state, "metrics_provider")
    monkeypatch.setenv("BIZCONNECT_OBSERVABILITY_ENABLED", "true")
    monkeypatch.setenv("BIZCONNECT_METRICS_ENDPOINT", "http://localhost:9090/api/v1/otlp/v1/metrics")
    with pytest.raises(ValueError, match="HTTPS"):
        configure(app)
