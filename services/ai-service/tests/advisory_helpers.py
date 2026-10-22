from uuid import uuid4

from sqlalchemy import text

from app.models import AiModel, AiProvider
from app.db.base import Base
from datetime import timedelta
from app.db.base import utc_now
from app.models.entitlement import AiEntitlementProjection


def entitled_projection(tenant, revision=1, provider_code="local", model_code="controlled", output=None):
    """Explicit trusted Platform fixture; operational config is never authority."""
    at = utc_now()
    return AiEntitlementProjection(tenant_id=tenant, capability_code="AI_ACCESS", is_entitled=True,
        effective_from=at, effective_until=at+timedelta(minutes=30), source_subscription_id=uuid4(),
        source_plan_version_id=uuid4(), source_revision=revision, source_evaluated_at=at, synced_at=at,
        ai_models=[dict(provider_code=provider_code, model_code=model_code)],
        ai_token_policy=dict(max_output_tokens=output, daily_total_token_budget=None, monthly_total_token_budget=None))


def seal_api_key(provider, api_key):
    """Store an administrator-style sealed key on a flushed provider row."""
    from app.core.config import Settings
    from app.services.provider_credentials import ProviderCredentials
    if api_key is None:
        provider.credential_ciphertext = provider.credential_key_version = None
        return
    provider.credential_ciphertext, provider.credential_key_version = ProviderCredentials(
        Settings(AI_ENVIRONMENT="Test")).protect(provider.id, api_key)
    provider.credential_updated_at = utc_now()


async def configure_provider(database, server, *tenants, api_key=None):
    async with database.sessions.begin() as session:
        provider = AiProvider(code="advisory-"+uuid4().hex, display_name="Controlled", provider_kind="LOCAL",
            base_url=server.base_url, is_enabled=True)
        session.add(provider)
        await session.flush()
        seal_api_key(provider, api_key)
        model = AiModel(provider_id=provider.id, code="controlled", display_name="Controlled",
            provider_model_name="controlled-model", model_kind="CHAT", is_enabled=True)
        session.add(model)
        await session.flush()
        session.add_all(entitled_projection(tenant, provider_code=provider.code, model_code=model.code) for tenant in tenants)


async def rows_json(database, tables=None):
    async with database.sessions() as session:
        # Table names are code-owned metadata, never request input.
        rows = []
        for table in (tables if tables is not None else Base.metadata.tables):
            rows.extend((await session.scalars(text(f'SELECT row_to_json(t)::text FROM "{table}" t'))).all())
        return "\n".join(rows)


def pin_retrieval_text(monkeypatch, text):
    """Conversation turns search with the user's own question (`followup_query`, covered by
    test_assistant_memory/grounding). Integration tests that verify persistence, isolation or
    budgets pin the search text so keyword-only retrieval (no embedding model) is deterministic."""
    monkeypatch.setattr("app.services.conversations.followup_query", lambda message, history: text)
