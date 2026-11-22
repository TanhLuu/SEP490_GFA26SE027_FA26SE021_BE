"""Bounded OpenTelemetry metrics; never export URLs, content, tenant or account identifiers."""
import os
import time
import uuid
from urllib.parse import urlsplit

from opentelemetry.exporter.otlp.proto.http.metric_exporter import OTLPMetricExporter
from opentelemetry.sdk.metrics import MeterProvider
from opentelemetry.sdk.metrics.export import PeriodicExportingMetricReader
from opentelemetry.sdk.metrics.view import ExplicitBucketHistogramAggregation, View
from opentelemetry.sdk.resources import Resource


class MetricsMiddleware:
    def __init__(self, app, histogram):
        self.app, self.histogram = app, histogram

    async def __call__(self, scope, receive, send):
        if scope["type"] != "http" or scope.get("path", "").startswith("/health"):
            return await self.app(scope, receive, send)
        started, status, streaming = time.monotonic(), 500, False

        async def measured(message):
            nonlocal status, streaming
            if message["type"] == "http.response.start":
                status = message["status"]
                streaming = any(name.lower() == b"content-type" and value.lower().startswith(b"text/event-stream")
                                for name, value in message.get("headers", []))
            await send(message)

        try:
            await self.app(scope, receive, measured)
        finally:
            # Only regular API requests: an SSE stream lasts as long as the answer, which is not response latency.
            if not streaming:
                group = "5xx" if status >= 500 else "4xx" if status >= 400 else "3xx" if status >= 300 else "2xx"
                self.histogram.record(time.monotonic() - started, {"status_class": group})


def configure(application):
    if os.environ.get("BIZCONNECT_OBSERVABILITY_ENABLED", "false").lower() != "true":
        return
    endpoint = os.environ.get("BIZCONNECT_METRICS_ENDPOINT", "")
    target = urlsplit(endpoint)
    local = target.hostname in {"localhost", "127.0.0.1", "::1"}
    docker = (target.hostname == "prometheus"
              and os.environ.get("BIZCONNECT_METRICS_ALLOW_DEVELOPMENT_HTTP", "false").lower() == "true")
    development = application.state.settings.environment == "Development"
    if target.username or target.password or not target.hostname or not (
        target.scheme == "https" or target.scheme == "http" and (local or docker) and development
    ):
        raise ValueError("Observability requires HTTPS or an explicitly allowed Development metrics endpoint.")
    provider = MeterProvider(
        resource=Resource({"service.name": "ai-service", "service.instance.id": uuid.uuid4().hex}),
        metric_readers=[PeriodicExportingMetricReader(OTLPMetricExporter(endpoint=endpoint, timeout=3),
                                                     export_interval_millis=5000, export_timeout_millis=3000)],
        views=[View(instrument_name="bizconnect_request_duration", aggregation=ExplicitBucketHistogramAggregation(
            [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30, 60, 120]))],
    )
    meter = provider.get_meter("BizConnect.Service")
    from opentelemetry.metrics import Observation
    started = time.monotonic()
    meter.create_observable_gauge("bizconnect_uptime", [lambda _: [Observation(time.monotonic() - started)]], unit="s")
    meter.create_observable_gauge("bizconnect_heartbeat", [lambda _: [Observation(time.time())]], unit="s")
    application.add_middleware(MetricsMiddleware, histogram=meter.create_histogram("bizconnect_request_duration", unit="s"))
    # Model admission: how long requests waited for a model slot and why some were answered AI_BUSY.
    from app.providers.capacity import Metrics
    Metrics.wait = meter.create_histogram("bizconnect_model_queue_wait", unit="s")
    Metrics.rejected = meter.create_counter("bizconnect_model_queue_rejected")
    application.state.metrics_provider = provider


def shutdown(application):
    provider = getattr(application.state, "metrics_provider", None)
    if provider:
        provider.shutdown(timeout_millis=3000)
