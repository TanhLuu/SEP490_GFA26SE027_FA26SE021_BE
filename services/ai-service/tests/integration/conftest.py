"""Real FastAPI lifecycle, migrations and isolated PostgreSQL; fake model HTTP only."""
import asyncio
import json
import os
import re
import time
from uuid import uuid4

import asyncpg
import httpx
import jwt
import pytest
import pytest_asyncio
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa
from testcontainers.core.container import DockerContainer
from testcontainers.core.config import testcontainers_config

from app.core.config import Settings
from app.db.base import utc_now
from app.db.tenancy import tenant_scope
from app.db.tenant_storage import TenantSchemaProvisioner
from app.features.entitlement.schemas import EntitlementSnapshot
from app.features.entitlement.service import EntitlementProjection
from app.features.knowledge.schemas import ContextIngestionRequest
from app.features.knowledge.service import ContextIngestionService
from app.main import create_app
from app.models import AiModel, AiProvider
from app.providers import openai_compatible

QUESTION = "Hội phí hằng năm là bao nhiêu?"
ANSWER = "Hội phí hằng năm là 2000000 VND."


def pytest_configure(config):
    config.addinivalue_line("markers", "integration: real PostgreSQL Testcontainers and FastAPI lifecycle")
    config.addinivalue_line("markers", "mf05: main flow 5, members look up association knowledge")
    config.addinivalue_line("markers", "mf06: main flow 6, analyse activity and support member care")


@pytest.fixture(scope="session")
def postgres():
    testcontainers_config.ryuk_image = "testcontainers/ryuk:0.14.0@sha256:7c1a8a9a47c780ed0f983770a662f80deb115d95cce3e2daa3d12115b8cd28f0"
    # Docker owns this new container; no service name or fixed host port is used.
    with DockerContainer("pgvector/pgvector:pg18").with_env("POSTGRES_USER", "postgres").with_env(
        "POSTGRES_PASSWORD", "integration-admin").with_env("POSTGRES_DB", "postgres").with_exposed_ports(5432) as container:
        host, port = container.get_container_host_ip(), int(container.get_exposed_port(5432))

        async def prepare():
            deadline = time.monotonic() + 90
            while time.monotonic() < deadline:
                try:
                    connection = await asyncpg.connect(host=host, port=port, database="postgres", user="postgres", password="integration-admin", timeout=2)
                    break
                except (OSError, asyncpg.PostgresError, asyncio.TimeoutError):
                    await asyncio.sleep(.25)
            else:
                raise RuntimeError("Isolated PostgreSQL did not become ready")
            try:
                await connection.execute("CREATE ROLE integration_app LOGIN PASSWORD 'integration-only' NOSUPERUSER NOBYPASSRLS")
            finally:
                await connection.close()

        asyncio.run(prepare())
        yield host, port


def summary_output(schema, content):
    """What a careful model writes for a summary: the first sentence of the lines it is shown, no name, no caution."""
    if "notes" in schema:
        lines = re.findall(r"^\[(\d+)\] (.+)$", content, re.M)
        return {"notes": [{"source": int(number), "text": re.split(r"(?<=[.!?])\s", line)[0]}
                          for number, line in lines[:schema["notes"]["minItems"]]]}
    if "about" in schema:
        title = content.split("\n", 1)[0].removeprefix("TÀI LIỆU: ")
        return {"about": f"Đây là tài liệu {title} dành cho người đọc. Tài liệu cho biết các nội dung chính trong từng phần."}
    return {name: [] if "s" == name[-1] else "" for name in schema}


class ModelHttp:
    def __init__(self):
        self.calls = []
        self.query_outputs = []
        self.translation_outputs = []
        self.support_outputs = []
        self.answer_outputs = []
        self.review_outputs = []
        self.operation_outputs = []
        self.read_outputs = []
        self.reader_outputs = []
        self.care_outputs = []

    async def handle(self, request):
        assert request.url.host == "models.integration.test", "Unexpected external model destination"
        body = json.loads(request.content)
        self.calls.append(body)
        if request.url.path.endswith("/embeddings"):
            return httpx.Response(200, json={"data": [{"index": i, "embedding": [1.0, .5, .25]} for i, _ in enumerate(body["input"])]})
        properties = body.get("response_format", {}).get("json_schema", {}).get("schema", {}).get("properties", {})
        if set(properties) in ({"source", "answer"}, {"quote", "enough", "answer"}):
            # The general reader and its second look. By default its output is unusable, so each test reaches the reader it covers.
            content = self.reader_outputs.pop(0) if self.reader_outputs else {"source": 0}
        elif set(properties) in ({"rule", "reason", "verdict"}, {"rule", "expression", "unit", "label"}, {"text"}, {"asked", "row", "same"}):
            # The separate look at yes/no questions and calculations decides nothing here, so the reader answers.
            content = {name: "" for name in properties} | ({"verdict": "KHONG_RO"} if "verdict" in properties else {})
        elif set(properties) in ({"notes"}, {"label"}, {"labels"}, {"about"}, {"items"}):
            content = summary_output(properties, body["messages"][-1]["content"])
        elif set(properties) == {"observations", "suggested_actions"}:
            # By default the model repeats the points it was given.
            content = self.care_outputs.pop(0) if self.care_outputs else json.loads(
                body["messages"][-1]["content"].split("\n")[1].replace("\\u005b", "[").replace("\\u005d", "]"))
        elif "operation" in properties:
            content = self.operation_outputs.pop(0) if self.operation_outputs else {"operation": "ANSWER"}
        elif set(properties) == {"query"}:
            original = json.loads(body["messages"][-1]["content"])["search_question"]
            content = self.translation_outputs.pop(0) if self.translation_outputs else {"query": original}
        elif "query" in properties:
            content = self.query_outputs.pop(0) if self.query_outputs else {"query": QUESTION, "subject": "hội phí", "document_indices": []}
        elif "sections" in properties:
            content = self.answer_outputs.pop(0) if self.answer_outputs else {"sections": [{"text": ANSWER, "sources": [1]}]}
            if callable(content):
                content = content(json.loads(body["messages"][-1]["content"])["sources"])
        elif "support" in properties:
            content = self.support_outputs.pop(0) if self.support_outputs else {"meaning": "fixture", "support": "YES", "unsupported_detail": "NONE"}
        elif "verdict" in properties:
            sources=json.loads(body['messages'][-1]['content'])['sources']
            content = self.review_outputs.pop(0) if self.review_outputs else {
                "verdict":"SUPPORTED","passages":[{"source":1,
                    "quote":ANSWER if ANSWER in sources[0]['quote'] else sources[0]['quote'][:700]}]}
            if callable(content):
                content = content(sources)
        elif "passages" in properties:
            sources=json.loads(body['messages'][-1]['content'])['sources']
            with_quote = "quote" in properties["passages"]["items"]["properties"]
            rows = []
            for i, source in enumerate(sources[:2], 1):
                row = {"source": i}
                if with_quote:
                    row["quote"] = source.get("content", source.get("quote"))[:1200]
                rows.append(row)
            content = self.read_outputs.pop(0) if self.read_outputs else {"passages": rows}
        else:
            raise AssertionError(f"Unexpected model contract: {sorted(properties)}")
        return httpx.Response(200, json={"choices": [{"message": {"role": "assistant", "content": content if isinstance(content,str) else json.dumps(content)}, "finish_reason": "stop"}]})


class AiTestHost:
    def __init__(self, app, client, settings, key, models):
        self.app, self.client, self.settings, self.key, self.models = app, client, settings, key, models
        self.database = app.state.database

    def headers(self, tenant_id=None, subject="company-membership-service", **claims):
        now = int(time.time())
        payload = dict(iss="integration-iam", aud="ai-integration", sub=subject, service=subject,
            iat=now, nbf=now, exp=now+240, jti=str(uuid4()), **claims)
        if tenant_id is not None:
            payload["tenant_id"] = str(tenant_id)
        token = jwt.encode(payload, self.key, algorithm="RS256", headers={"kid": "integration-key", "typ": "JWT"})
        return {"Authorization": f"Bearer {token}", "X-Correlation-Id": str(uuid4()), "Idempotency-Key": str(uuid4())}

    async def tenant(self, *, capability="AI_ACCESS", analyses=10):
        tenant = uuid4()
        await TenantSchemaProvisioner(self.settings.connection_string.get_secret_value(), self.database.schemas).ensure(tenant)
        await self.entitle(tenant, capability=capability, analyses=analyses)
        return tenant

    async def entitle(self, tenant, *, capability="AI_ACCESS", analyses=10):
        from datetime import timedelta
        now = utc_now()
        await EntitlementProjection(self.database).ingest(EntitlementSnapshot(tenant_id=tenant, capability_code=capability,
            is_entitled=True, effective_from=now-timedelta(minutes=1), effective_until=now+timedelta(minutes=30),
            source_subscription_id=uuid4(), source_plan_version_id=uuid4(), source_revision=1, source_evaluated_at=now,
            ai_usage_limits={"analyses_per_month": analyses}))

    async def document(self, tenant, text=ANSWER, *, external_id=None, title="Membership fee policy", index=True, source_type="ASSOCIATION_DOCUMENT", source_version="1"):
        identity = str(external_id or uuid4())
        request = ContextIngestionRequest(tenant_id=tenant, source_type=source_type, external_source_id=str(tenant),
            external_document_id=identity, source_version=source_version, title=title, content=text)
        with tenant_scope(tenant):
            service = ContextIngestionService(self.database, self.settings)
            if index:
                await service.ingest(request)
            else:
                async with self.database.sessions.begin() as session:
                    await service.ingest_in_session(session, request)
        return identity

    async def ask(self, tenant, allowed, selected=None, *, headers=None, question=None):
        question = question or QUESTION
        body = {"tenant_id": str(tenant), "retrieval_query": question, "user_message": question,
            "source_types": ["ASSOCIATION_DOCUMENT"], "association_document_ids": allowed}
        if selected is not None:
            body["document_selection_ids"] = selected
        return await self.client.post("/internal/ai/assistant/answer", json=body, headers=headers or self.headers(tenant))


@pytest_asyncio.fixture
async def ai_host(postgres, tmp_path, monkeypatch):
    host, port = postgres
    db_name = "ai_integration_" + uuid4().hex
    admin = await asyncpg.connect(host=host, port=port, database="postgres", user="postgres", password="integration-admin")
    await admin.execute(f'CREATE DATABASE "{db_name}" OWNER integration_app')
    await admin.close()
    key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    public_path = tmp_path / "integration-public.pem"
    public_path.write_bytes(key.public_key().public_bytes(serialization.Encoding.PEM, serialization.PublicFormat.SubjectPublicKeyInfo))
    # Disable dotenv and inherited AI/service connection settings; no developer credentials are read.
    for name in list(os.environ):
        if name.startswith(("AI_", "ConnectionStrings__", "Database__")):
            monkeypatch.delenv(name)
    engine = os.environ.get('BIZCONNECT_TEST_ENGINE', 'native')
    settings = Settings(_env_file=None, AI_ENVIRONMENT="Test", AI_CHAT_ENGINE=engine, AI_CONTEXT_SPLITTER=engine,
        ConnectionStrings__DefaultConnection=f"postgresql+asyncpg://integration_app:integration-only@{host}:{port}/{db_name}",
        ConnectionStrings__DatabaseAdmin=f"postgresql+asyncpg://postgres:integration-admin@{host}:{port}/{db_name}",
        AI_IAM_ISSUER="integration-iam", AI_IAM_AUDIENCE="ai-integration", AI_IAM_EXPECTED_KID="integration-key",
        AI_IAM_PUBLIC_KEY_PATH=str(public_path), AI_ALLOWED_SERVICE_SUBJECTS="company-membership-service,platform-tenant-service,insights-audit-service",
        AI_ADMIN_SERVICE_SUBJECTS="platform-tenant-service", AI_PLATFORM_ENTITLEMENT_KEY_ID="integration-key",
        AI_COMPANY_CONTEXT_KEY_ID="integration-key", AI_INSIGHTS_ENGAGEMENT_KEY_ID="integration-key",
        AI_CONTEXT_WRITER_SERVICE_SUBJECTS="company-membership-service", AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE="ASSOCIATION_DOCUMENT",
        AI_EMBEDDING_RECONCILE_ENABLED=False, AI_REDIS_CACHE_ENABLED=False, AI_LOCAL_MODEL_WARMUP_ENABLED=False, AI_MAINTENANCE_ENABLED=False, AI_GRPC_ENABLED=False)
    models = ModelHttp()
    original = openai_compatible.OpenAiCompatibleTransport.__init__

    def transport_init(self, settings, capacity=None, *, http_transport=None):
        original(self, settings, capacity, http_transport=httpx.MockTransport(models.handle))

    monkeypatch.setattr(openai_compatible.OpenAiCompatibleTransport, "__init__", transport_init)
    if engine == 'langchain':
        import langchain_openai
        chat = langchain_openai.ChatOpenAI
        # Bind the test provider at call time so live fixtures can replace its handler.
        async def forward_chat(request):
            return await models.handle(request)
        chat_client = httpx.AsyncClient(transport=httpx.MockTransport(forward_chat))
        monkeypatch.setattr(langchain_openai, 'ChatOpenAI',
                            lambda **kwargs: chat(http_async_client=chat_client, **kwargs))
    app = create_app(settings)
    try:
        async with app.router.lifespan_context(app):
            async with app.state.database.sessions.begin() as session:
                provider = AiProvider(code="integration", display_name="Integration", base_url="https://models.integration.test/v1", is_enabled=True,
                                      max_concurrency=2)
                session.add(provider); await session.flush()
                for code, kind in [("chat", "CHAT"), ("embedding", "EMBEDDING")]:
                    session.add(AiModel(provider_id=provider.id, code=code, display_name=code, provider_model_name=code,
                        model_kind=kind, context_window=32000, max_output_tokens=4096, is_enabled=True))
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="https://ai.integration.test") as client:
                yield AiTestHost(app, client, settings, key, models)
    finally:
        if engine == 'langchain':
            await chat_client.aclose()
        admin = await asyncpg.connect(host=host, port=port, database="postgres", user="postgres", password="integration-admin")
        try:
            await admin.execute(f'DROP DATABASE "{db_name}" WITH (FORCE)')
        finally:
            await admin.close()
