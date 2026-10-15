from datetime import datetime, timedelta, timezone
from uuid import uuid4

import pytest
from alembic.autogenerate import compare_metadata
from alembic.migration import MigrationContext
from sqlalchemy import inspect, select, text
from sqlalchemy.exc import IntegrityError
from sqlalchemy.ext.asyncio import async_sessionmaker, create_async_engine

from app.db.base import Base
from app.models import AiExecution, AiModel, AiProvider, AiTenantConfiguration
from conftest import migrate, test_database_url as database_url


async def test_persistence_migration_workflow():
    url = database_url("migration")
    # This command is gated by the explicit disposable database family in conftest.
    migrate(url, "downgrade", "base")
    engine = create_async_engine(url)
    try:
        async with engine.connect() as connection:
            assert await connection.run_sync(lambda sync: set(inspect(sync).get_table_names())) == {"alembic_version"}
        migrate(url, revision="20261004000001_initial_ai_schema")
        async with engine.connect() as connection:
            assert await connection.scalar(text("SELECT version_num FROM alembic_version")) == "20261004000001_initial_ai_schema"
            assert await connection.run_sync(lambda sync: sum(len(inspect(sync).get_columns(table)) for table in ("ai_providers", "ai_models", "ai_executions", "ai_tenant_configurations"))) == 44
        # Advance from the preserved Phase 1 schema through the genuine delta.
        migrate(url, revision="e07321c79577")
        async with engine.connect() as connection:
            assert await connection.scalar(text("SELECT version_num FROM alembic_version")) == "e07321c79577"
            assert await connection.run_sync(lambda sync: sum(len(inspect(sync).get_columns(table)) for table in ("ai_providers", "ai_models", "ai_executions", "ai_tenant_configurations"))) == 46
            assert await connection.run_sync(lambda sync: sum(len(inspect(sync).get_foreign_keys(table)) for table in ("ai_providers", "ai_models", "ai_executions", "ai_tenant_configurations"))) == 5
            assert await connection.run_sync(lambda sync: sum(len(inspect(sync).get_check_constraints(table)) for table in ("ai_providers", "ai_models", "ai_executions", "ai_tenant_configurations"))) == 11
            assert await connection.run_sync(lambda sync: sum(len(inspect(sync).get_unique_constraints(table)) for table in ("ai_providers", "ai_models", "ai_executions", "ai_tenant_configurations"))) == 4
        migrate(url, revision="24fa3f4a7ca0")
        async with engine.connect() as connection:
            def phase3_inventory(sync):
                inspector = inspect(sync)
                tables = set(inspector.get_table_names()) - {"alembic_version"}
                assert len(tables) == 7
                assert sum(len(inspector.get_columns(table)) for table in tables) == 75
                assert sum(len(inspector.get_foreign_keys(table)) for table in tables) == 7
                assert sum(len(inspector.get_check_constraints(table)) for table in tables) == 23
                assert sum(len(inspector.get_unique_constraints(table)) for table in tables) == 7
            await connection.run_sync(phase3_inventory)
            assert await connection.scalar(text("SELECT version_num FROM alembic_version")) == "24fa3f4a7ca0"
        migrate(url, revision="f65d9bfd11ff")
        async with engine.connect() as connection:
            def phase4_inventory(sync):
                inspector = inspect(sync)
                tables = set(inspector.get_table_names()) - {"alembic_version"}
                assert len(tables) == 10
                assert sum(len(inspector.get_columns(table)) for table in tables) == 113
                assert sum(len(inspector.get_foreign_keys(table)) for table in tables) == 9
                assert sum(len(inspector.get_check_constraints(table)) for table in tables) == 43
                assert sum(len(inspector.get_unique_constraints(table)) for table in tables) == 10
            await connection.run_sync(phase4_inventory)
            assert await connection.scalar(text("SELECT version_num FROM alembic_version")) == "f65d9bfd11ff"
        migrate(url)
        migrate(url)
        async with engine.connect() as connection:
            def inventory(sync):
                inspector = inspect(sync)
                tables = set(inspector.get_table_names()) - {"alembic_version"}
                assert tables == set(Base.metadata.tables)
                assert len(tables) == 17
                assert sum(len(inspector.get_columns(table)) for table in tables) == 201
                foreign_keys = [fk for table in tables for fk in inspector.get_foreign_keys(table)]
                assert len(foreign_keys) == 18
                assert all(fk["referred_table"] in tables and fk["options"]["ondelete"] == "RESTRICT" for fk in foreign_keys)
                assert sum(len(inspector.get_check_constraints(table)) for table in tables) == 80
                # Provider keys are sealed in the row; environment references are retired.
                provider_columns = {c["name"] for c in inspector.get_columns("ai_providers")}
                assert "secret_reference" not in provider_columns and {"credential_ciphertext", "credential_key_version"} <= provider_columns
                assert any(c["name"] == "ck_ai_providers_credential_pair" for c in inspector.get_check_constraints("ai_providers"))
                assert sum(len(inspector.get_unique_constraints(table)) for table in tables) == 16
                for table, columns in (("ai_recommendation_explanations", ["tenant_id", "recommendation_result_id", "idempotency_key"]),
                                       ("ai_engagement_analyses", ["tenant_id", "subject_type", "external_subject_id", "idempotency_key"])):
                    index = next(i for i in inspector.get_indexes(table) if i["name"] == f"uq_{table}_idempotency")
                    assert index["unique"] and index["column_names"] == columns
                    assert "idempotency_key IS NOT NULL" in str(index["dialect_options"]["postgresql_where"])
                assert any(c["name"] == "ck_ai_executions_prompt_pair" for c in inspector.get_check_constraints("ai_executions"))
                candidate_gin = next(index for index in inspector.get_indexes("ai_match_candidates") if index["name"] == "ix_ai_match_candidates_search_vector")
                assert candidate_gin["dialect_options"]["postgresql_using"] == "gin"
                run_partial = next(index for index in inspector.get_indexes("ai_recommendation_runs") if index["name"] == "uq_ai_recommendation_runs_idempotency")
                assert run_partial["unique"] and run_partial["column_names"] == ["tenant_id", "subject_type", "external_subject_id", "idempotency_key"]
                gin = next(index for index in inspector.get_indexes("ai_context_chunks") if index["name"] == "ix_ai_context_chunks_search_vector")
                assert gin["dialect_options"]["postgresql_using"] == "gin" and gin["column_names"] == ["search_vector"]
                vector = next(column for column in inspector.get_columns("ai_context_chunks") if column["name"] == "search_vector")
                assert vector["computed"]["persisted"] and "simple" in vector["computed"]["sqltext"]
                partial = next(index for index in inspector.get_indexes("ai_executions") if index["name"] == "uq_ai_executions_tenant_capability_idempotency")
                assert partial["unique"] and partial["column_names"] == ["tenant_id", "capability", "idempotency_key"]
                assert "idempotency_key IS NOT NULL" in str(partial["dialect_options"]["postgresql_where"])
                assert compare_metadata(MigrationContext.configure(sync, opts={"compare_server_default": True}), Base.metadata) == []
            await connection.run_sync(inventory)
            assert await connection.scalar(text("SELECT version_num FROM alembic_version")) == "b4d2c8e61a37"

        sessions = async_sessionmaker(engine, expire_on_commit=False)
        async with sessions.begin() as session:
            provider = AiProvider(code="test-provider", display_name="Test", provider_kind="LOCAL")
            session.add(provider)
            await session.flush()
            model = AiModel(provider_id=provider.id, code="test-model", display_name="Test", provider_model_name="test", model_kind="CHAT")
            session.add(model)
            await session.flush()
            tenant = uuid4()
            session.add(AiTenantConfiguration(tenant_id=tenant, default_provider_id=provider.id, default_model_id=model.id))
            session.add(AiExecution(tenant_id=tenant, capability="foundation-test", correlation_id="test-correlation", status="PENDING"))
        async with sessions.begin() as session:
            saved = await session.scalar(select(AiExecution))
            assert saved.created_at.utcoffset() == timedelta(0)
            assert saved.provider_id is None and saved.input_tokens is None
            assert not {"prompt", "response", "raw_context", "api_key"} & set(AiExecution.__table__.columns.keys())

        # Grouped database rejection checks: kinds, budgets, token counts,
        # timestamps, tenant uniqueness and internal delete protection.
        invalid_records = [
            AiProvider(code="bad", display_name="Bad", provider_kind="INVALID"),
            AiModel(provider_id=provider.id, code="bad", display_name="Bad", provider_model_name="bad", model_kind="CHAT", context_window=0),
            AiTenantConfiguration(tenant_id=tenant),
            AiTenantConfiguration(tenant_id=uuid4(), max_output_tokens=0),
            AiExecution(tenant_id=tenant, capability="test", correlation_id="test", status="INVALID"),
            AiExecution(tenant_id=tenant, capability="test", correlation_id="test", status="FAILED", input_tokens=-1),
            AiExecution(tenant_id=tenant, capability="test", correlation_id="test", status="FAILED", retrieved_chunk_count=-1),
            AiExecution(tenant_id=tenant, capability="test", correlation_id="test", status="PENDING", prompt_key="assistant.grounded"),
            AiExecution(tenant_id=tenant, capability="test", correlation_id="test", status="PENDING", prompt_key=" ", prompt_version="v1"),
            AiExecution(tenant_id=tenant, capability="test", correlation_id="test", status="PENDING", prompt_key="\t\n", prompt_version="v1"),
            AiExecution(tenant_id=tenant, capability="test", correlation_id="test", status="FAILED", started_at=datetime.now(timezone.utc), completed_at=datetime.now(timezone.utc)-timedelta(minutes=1)),
        ]
        for invalid in invalid_records:
            with pytest.raises(IntegrityError):
                async with sessions.begin() as session:
                    session.add(invalid)
                    await session.flush()
        with pytest.raises(IntegrityError):
            async with sessions.begin() as session:
                await session.execute(text("DELETE FROM ai_providers WHERE id=:id"), {"id": provider.id})
    finally:
        await engine.dispose()
