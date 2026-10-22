"""Association scope, per-association schemas and the Platform storage endpoint."""
import json
from time import time
from types import SimpleNamespace
from uuid import uuid4

import httpx
import jwt
import pytest
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa
from sqlalchemy import func, select, text
from sqlalchemy.ext.asyncio import create_async_engine
from starlette.requests import Request

from app.api.tenant_scope import request_tenant
from app.core.config import Settings
from app.db.session import Database
from app.db.tenancy import across_associations, each_scope, schema_for, system_scope, tenant_scope
from app.db.tenant_storage import COPY_PLAN, TenantSchemaProvisioner
from app.db.tenancy import ASSOCIATION_TABLES, TenantSchemas
from app.main import create_app
from app.models import AiContextDocument, AiContextSource
from app.services.errors import ErrorCode, ExecutionError
from app.services.token_budget import merge_statistics
from conftest import migrate, test_database_url as database_url


def request(path, *, query="", body=None, method="POST"):
    payload = json.dumps(body).encode() if body is not None else b""
    async def receive():
        return {"type": "http.request", "body": payload, "more_body": False}
    headers = [(b"content-type", b"application/json")] if body is not None else []
    return Request({"type": "http", "method": method, "path": path, "query_string": query.encode(), "headers": headers}, receive)


async def test_request_tenant_prefers_signed_then_route_query_and_body():
    signed, routed, queried, bodied = uuid4(), uuid4(), uuid4(), uuid4()
    call = SimpleNamespace(tenant_id=str(signed))
    unsigned = SimpleNamespace(tenant_id=None)
    assert await request_tenant(request("/internal/ai/context/documents", body={"tenant_id": str(bodied)}), call) == signed
    assert await request_tenant(request(f"/internal/ai/admin/tenants/{routed}/token-usage", method="GET"), unsigned) == routed
    assert await request_tenant(request("/internal/ai/admin/cache", query=f"tenant_id={queried}", method="GET"), unsigned) == queried
    assert await request_tenant(request("/internal/ai/admin/cache/reset", body={"tenant_id": str(bodied)}), unsigned) == bodied
    # No association named: service-wide. Malformed or empty identifiers are never a scope.
    assert await request_tenant(request("/internal/ai/admin/cache/reset", body={"tenant_id": None}), unsigned) is None
    assert await request_tenant(request("/internal/ai/admin/statistics", method="GET"), unsigned) is None
    assert await request_tenant(request("/internal/ai/admin/cache/reset", body={"tenant_id": "00000000-0000-0000-0000-000000000000"}), unsigned) is None


def test_copy_plan_covers_every_association_table_in_dependency_order():
    order = [table for table, _ in COPY_PLAN]
    assert sorted(order) == sorted(ASSOCIATION_TABLES)
    for child, parent in (("ai_context_documents", "ai_context_sources"), ("ai_context_chunks", "ai_context_documents"),
                          ("ai_context_embeddings", "ai_context_chunks"), ("ai_conversation_messages", "ai_executions"),
                          ("ai_match_unit_embeddings", "ai_match_units"), ("ai_recommendation_results", "ai_match_units"),
                          ("ai_recommendation_explanations", "ai_recommendation_results"), ("ai_token_budget_reservations", "ai_token_usage_periods")):
        assert order.index(parent) < order.index(child)


def test_schema_names_are_fixed_and_validated():
    tenant = uuid4()
    assert schema_for(tenant) == "t_" + tenant.hex
    with pytest.raises(ValueError):
        schema_for("00000000-0000-0000-0000-000000000000")
    with pytest.raises(ValueError):
        TenantSchemas("Separate")


def test_statistics_of_associations_add_up():
    model = dict(provider_code="p", model_code="m", display_name="M", requests=2, succeeded=1, failed=1, input_tokens=10, output_tokens=5, total_tokens=15)
    capability = dict(capability="ASSISTANT", requests=2, cache_hits=1, evidence_answers=0, truncated=0, failed=1, input_tokens=10,
                      output_tokens=5, average_latency_ms=100, provider_attempts=2)
    part = {"models": [model], "accounted_tokens_all_time": 15, "capabilities": [capability]}
    other = {"models": [{**model, "requests": 1, "total_tokens": 3}], "accounted_tokens_all_time": 3,
             "capabilities": [{**capability, "requests": 1, "average_latency_ms": 400}]}
    merged = merge_statistics([part, other])
    assert merged["accounted_tokens_all_time"] == 18
    assert (merged["models"][0]["requests"], merged["models"][0]["total_tokens"]) == (3, 18)
    assert (merged["capabilities"][0]["requests"], merged["capabilities"][0]["average_latency_ms"]) == (3, 200)
    assert merge_statistics([]) == {"models": [], "accounted_tokens_all_time": 0, "capabilities": []}


class PlatformKeys:
    def __init__(self, tmp_path):
        self.key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
        self.path = tmp_path / "platform.pem"
        self.path.write_bytes(self.key.public_key().public_bytes(serialization.Encoding.PEM, serialization.PublicFormat.SubjectPublicKeyInfo))

    def settings(self, **values):
        return Settings(AI_ENVIRONMENT="Test", AI_PLATFORM_STORAGE_ISSUER="https://platform.test", AI_PLATFORM_STORAGE_KEY_ID="platform-1",
                        AI_PLATFORM_STORAGE_PUBLIC_KEY_PATH=str(self.path), **values)

    def token(self, tenant, *, scope="ai.tenant-storage.manage", audience="ai-service", subject="platform-tenant-service", kid="platform-1"):
        now = int(time())
        claims = dict(iss="https://platform.test", aud=audience, sub=subject, service=subject, scope=scope, tenant_id=str(tenant),
                      jti=str(uuid4()), iat=now, nbf=now, exp=now + 120)
        return jwt.encode(claims, self.key, algorithm="RS256", headers={"kid": kid, "typ": "JWT"})


async def test_storage_endpoint_accepts_only_platform_tokens_for_the_same_association(tmp_path):
    keys = PlatformKeys(tmp_path)
    app = create_app(keys.settings())
    tenant = uuid4()
    async with app.router.lifespan_context(app):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
            async def post(token=None, path_tenant=tenant):
                headers = {"Authorization": "Bearer " + token} if token else {}
                return await client.post(f"/api/internal/tenant-storage/{path_tenant}", headers=headers)
            ok = await post(keys.token(tenant))
            assert ok.status_code == 200 and ok.json() == {"tenant_id": str(tenant), "status": "SHARED"}
            assert (await post()).status_code == 401
            assert (await post(keys.token(tenant, scope="community.tenant-storage.manage"))).status_code == 401
            assert (await post(keys.token(tenant, audience="community-event-service"))).status_code == 401
            assert (await post(keys.token(tenant, subject="company-membership-service"))).status_code == 401
            assert (await post(keys.token(tenant, kid="other"))).status_code == 401
            # A valid token for one association never provisions another.
            assert (await post(keys.token(tenant), path_tenant=uuid4())).status_code == 403


async def drop_association_schemas(url):
    engine = create_async_engine(url)
    try:
        async with engine.begin() as connection:
            for schema in (await connection.execute(text("SELECT nspname FROM pg_namespace WHERE nspname ~ '^t_[0-9a-f]{32}$'"))).scalars().all():
                await connection.execute(text(f'DROP SCHEMA "{schema}" CASCADE'))
    finally:
        await engine.dispose()


async def count(session, model, *where):
    return await session.scalar(select(func.count()).select_from(model).where(*where))


async def test_association_schema_provisioning_copy_and_scoped_access():
    url = database_url("tenant_schemas")
    # Association schemas reference public platform tables; they go first so the chain can be downgraded.
    await drop_association_schemas(url)
    migrate(url, "downgrade", "base")
    migrate(url)
    tenant, other = uuid4(), uuid4()
    shared = Database(url)
    try:
        async with shared.sessions.begin() as session:
            for owner in (tenant, other):
                source = AiContextSource(tenant_id=owner, source_type="APPROVED", external_source_id="source")
                session.add(source)
                await session.flush()
                session.add(AiContextDocument(source_id=source.id, external_document_id="doc", source_version="v1", content_sha256="0" * 64))
    finally:
        await shared.close()

    provisioner = TenantSchemaProvisioner(url, TenantSchemas("Isolated"))
    trial = await provisioner.ensure(tenant, dry_run=True)
    assert trial.status == "DRY_RUN" and trial.copied["ai_context_sources"] == 1 and trial.copied["ai_context_documents"] == 1
    isolated = Database(url, "Isolated")
    try:
        async with isolated.sessions() as session:
            # A dry run leaves no schema and no registry entry.
            assert await session.scalar(text("SELECT count(*) FROM pg_namespace WHERE nspname = :s"), {"s": schema_for(tenant)}) == 0
            assert await session.scalar(text("SELECT count(*) FROM public.ai_tenant_schemas")) == 0

        state = await provisioner.ensure(tenant)
        assert state.status == "READY" and state.copied["ai_context_sources"] == 1 and state.copied["ai_context_documents"] == 1
        assert sum(state.copied.values()) == 2  # Only this association's rows.
        again = await provisioner.ensure(tenant)
        assert again.status == "READY" and again.copied == {}

        with tenant_scope(tenant):
            async with isolated.sessions.begin() as session:
                assert await session.scalar(text("SELECT current_setting('app.tenant_scope')")) == "tenant"
                assert await session.scalar(text("SELECT current_schema()")) == schema_for(tenant)
                assert await count(session, AiContextSource) == 1 and await count(session, AiContextDocument) == 1
                session.add(AiContextSource(tenant_id=tenant, source_type="APPROVED", external_source_id="added"))
        with system_scope():
            async with isolated.sessions() as session:
                # The association now writes only to its schema; public keeps the rows from before the cutover.
                assert await count(session, AiContextSource, AiContextSource.tenant_id == tenant) == 1
                assert await session.scalar(text(f'SELECT count(*) FROM "{schema_for(tenant)}".ai_context_sources')) == 2
                assert await across_associations(session, lambda: count(session, AiContextSource), include_public=False) == [2]
                assert await across_associations(session, lambda: count(session, AiContextSource), include_public=True) == [2, 2]
                assert await session.scalar(text("SELECT current_schema()")) == "public"
        assert await each_scope(isolated, lambda: _scoped_sources(isolated)) == [(tenant, 2)]

        # An association without a READY schema is unavailable, never served from public.
        with tenant_scope(other):
            with pytest.raises(ExecutionError) as unavailable:
                async with isolated.sessions() as session:
                    await count(session, AiContextSource)
        assert unavailable.value.code == ErrorCode.TENANT_STORAGE_UNAVAILABLE
    finally:
        await isolated.close()
        await drop_association_schemas(url)


async def test_internal_api_writes_to_the_association_schema_when_isolated(tmp_path):
    from service_tokens import ServiceTokens
    from app.models import AiConversation
    url = database_url("tenant_schemas_http")
    await drop_association_schemas(url)
    migrate(url, "downgrade", "base")
    migrate(url)
    ready, missing = uuid4(), uuid4()
    await TenantSchemaProvisioner(url, TenantSchemas("Isolated")).ensure(ready)
    from advisory_helpers import entitled_projection
    shared = Database(url)
    try:
        # Entitlements are platform-wide (public) for every association, provisioned or not.
        async with shared.sessions.begin() as session:
            session.add_all([entitled_projection(ready), entitled_projection(missing)])
    finally:
        await shared.close()
    keys = ServiceTokens(tmp_path / "public.pem")
    app = create_app(keys.settings(connection=url, AI_TENANT_SCHEMAS_MODE="Isolated"))
    try:
        async with app.router.lifespan_context(app):
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
                headers = {"Authorization": "Bearer " + keys.token(), "X-Correlation-Id": "tenant-schema-test"}
                created = await client.post("/internal/ai/conversations", headers=headers, json={"tenant_id": str(ready), "external_actor_id": "actor-1"})
                assert created.status_code == 200, created.text
                unavailable = await client.post("/internal/ai/conversations", headers=headers, json={"tenant_id": str(missing), "external_actor_id": "actor-1"})
                assert (unavailable.status_code, unavailable.json()["code"]) == (503, "AI_TENANT_STORAGE_UNAVAILABLE")
                ready_check = await client.get("/health/ready")
                assert ready_check.json()["tenant_storage"] == "current"
            database = app.state.database
            with system_scope():
                async with database.sessions() as session:
                    # Written to the association schema only; public (service-wide path) has no such row.
                    assert await session.scalar(text(f'SELECT count(*) FROM "{schema_for(ready)}".ai_conversations')) == 1
                    assert await count(session, AiConversation) == 0
    finally:
        await drop_association_schemas(url)


async def _scoped_sources(database):
    from app.db.tenancy import current_tenant
    async with database.sessions() as session:
        return current_tenant(), await count(session, AiContextSource)
