from uuid import uuid4

from sqlalchemy import text

from app.models import AiModel, AiProvider, AiTenantConfiguration
from app.db.base import Base


async def configure_provider(database, server, *tenants, secret_reference=None):
    async with database.sessions.begin() as session:
        provider = AiProvider(code="advisory-"+uuid4().hex, display_name="Controlled", provider_kind="LOCAL",
            base_url=server.base_url, is_enabled=True, secret_reference=secret_reference)
        session.add(provider)
        await session.flush()
        model = AiModel(provider_id=provider.id, code="controlled", display_name="Controlled",
            provider_model_name="controlled-model", model_kind="CHAT", is_enabled=True)
        session.add(model)
        await session.flush()
        session.add_all(AiTenantConfiguration(tenant_id=tenant, default_model_id=model.id, default_provider_id=provider.id) for tenant in tenants)


async def rows_json(database, tables=None):
    async with database.sessions() as session:
        # Table names are code-owned metadata, never request input.
        rows = []
        for table in (tables if tables is not None else Base.metadata.tables):
            rows.extend((await session.scalars(text(f'SELECT row_to_json(t)::text FROM "{table}" t'))).all())
        return "\n".join(rows)
