import asyncio
import logging
import socket
import threading
from uuid import uuid4

import pytest
from sqlalchemy import select, text

from app.core.config import Settings
from app.db.session import Database
from app.models import AiExecution, AiModel, AiProvider
from app.schemas.execution import ExecutionRequest, Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_service import create_execution_service
from conftest import migrate, reset_schema, test_database_url as database_url
from controlled_provider import controlled_provider
from advisory_helpers import seal_api_key


async def test_provider_execution_idempotency_and_failure_workflow(monkeypatch, caplog):
    caplog.set_level(logging.DEBUG)
    url = database_url("execution")
    # Disposable DB: start empty so rows left by an older run cannot trip migration guards.
    await reset_schema(url); migrate(url)
    database = Database(url)
    input_marker, output_marker, secret_marker = ("synthetic-transient-"+uuid4().hex for _ in range(3))
    monkeypatch.setenv("AI_CONTROLLED_TEST_SECRET", secret_marker)
    tenant = uuid4()
    try:
        with controlled_provider(output_marker, input_marker+secret_marker) as provider_server:
            async with database.sessions.begin() as session:
                provider = AiProvider(code="controlled-"+uuid4().hex, display_name="Controlled HTTP", provider_kind="LOCAL", adapter_type="OPENAI_COMPATIBLE", base_url=provider_server.base_url, is_enabled=True)
                session.add(provider)
                await session.flush()
                seal_api_key(provider, secret_marker)
                model = AiModel(provider_id=provider.id, code="controlled", display_name="Controlled model", provider_model_name="controlled-model", model_kind="CHAT", max_output_tokens=60, is_enabled=True)
                session.add(model)
                await session.flush()
                from advisory_helpers import entitled_projection
                session.add(entitled_projection(tenant, provider_code=provider.code, model_code=model.code, output=40))
            service = create_execution_service(database, Settings(AI_ENVIRONMENT="Test", AI_PROVIDER_TIMEOUT_SECONDS=.4))
            request = ExecutionRequest(tenant_id=tenant, capability="test.execution", messages=[Message(role="user", content=input_marker)], correlation_id="controlled-test", idempotency_key="successful", requested_max_output_tokens=100)
            result = await service.execute(request)
            assert result.status == "SUCCEEDED" and result.content == output_marker and not result.duplicate
            assert result.provider_id == provider.id and result.model_id == model.id
            assert (result.input_tokens, result.output_tokens, result.total_tokens) == (5, 7, 12)
            assert len(provider_server.calls) == 1
            call = provider_server.calls[0]
            assert call["path"] == "/v1/chat/completions" and call["payload"] == {"model":"controlled-model", "messages":[{"role":"user","content":input_marker}], "max_tokens":40}
            assert call["authorization"] == "Bearer " + secret_marker
            async with database.sessions() as session:
                row = await session.get(AiExecution, result.execution_id)
                assert row.status == "SUCCEEDED" and row.completed_at >= row.started_at and row.error_code is None
                assert (row.input_tokens, row.output_tokens, row.total_tokens) == (5, 7, 12)
            duplicate = await service.execute(request)
            assert duplicate.duplicate and duplicate.execution_id == result.execution_id and duplicate.status == "SUCCEEDED" and duplicate.content is None
            with pytest.raises(ExecutionError) as conflict:
                await service.execute(request.model_copy(update={"messages":(Message(role="user",content="changed"),)}))
            assert conflict.value.code == ErrorCode.IDEMPOTENCY_CONFLICT and len(provider_server.calls) == 1

            # A slow actual HTTP operation lets PostgreSQL arbitrate simultaneous
            # duplicates while proving no idle DB transaction spans the call.
            provider_server.mode = "blocked"
            concurrent_request = request.model_copy(update={"idempotency_key":"concurrent"})
            slower_service = create_execution_service(database, Settings(AI_ENVIRONMENT="Test", AI_PROVIDER_TIMEOUT_SECONDS=5))
            winner = asyncio.create_task(slower_service.execute(concurrent_request))
            assert await asyncio.to_thread(provider_server.started.wait, 2)
            try:
                duplicates = await asyncio.gather(*(slower_service.execute(concurrent_request) for _ in range(5)))
                assert all(item.duplicate and item.status == "RUNNING" and item.execution_id == duplicates[0].execution_id for item in duplicates)
                assert len(provider_server.calls) == 2
                async with database.sessions() as session:
                    assert await session.scalar(text("SELECT count(*) FROM pg_stat_activity WHERE usename=current_user AND pid<>pg_backend_pid() AND state='idle in transaction'")) == 0
            finally:
                provider_server.release.set()
            completed = await winner
            assert completed.status == "SUCCEEDED" and completed.execution_id == duplicates[0].execution_id
            provider_server.mode = "success"
            other_capability = await service.execute(request.model_copy(update={"capability":"test.other"}))
            assert not other_capability.duplicate and len(provider_server.calls) == 3

            # No credential configured: local HTTP must omit Authorization.
            async with database.sessions.begin() as session:
                saved = await session.get(AiProvider, provider.id)
                seal_api_key(saved, None)
            provider_server.mode = "no-usage"
            no_usage = await service.execute(request.model_copy(update={"idempotency_key":"no-usage"}))
            assert no_usage.content == output_marker and no_usage.input_tokens is no_usage.output_tokens is no_usage.total_tokens is None
            assert provider_server.calls[-1]["authorization"] is None

            for mode, expected in (("reject",ErrorCode.REJECTED), ("redirect",ErrorCode.REJECTED), ("malformed",ErrorCode.INVALID_RESPONSE), ("missing",ErrorCode.INVALID_RESPONSE), ("usage-invalid",ErrorCode.INVALID_RESPONSE), ("timeout",ErrorCode.TIMEOUT)):
                provider_server.mode = mode
                previous_calls = len(provider_server.calls)
                with pytest.raises(ExecutionError) as failure:
                    await service.execute(request.model_copy(update={"idempotency_key":mode}))
                assert failure.value.code == expected and failure.value.execution_id is not None
                assert len(provider_server.calls) == previous_calls + 1
                assert input_marker not in str(failure.value) and secret_marker not in str(failure.value)
                async with database.sessions() as session:
                    failed = await session.get(AiExecution, failure.value.execution_id)
                    assert failed.status == "FAILED" and failed.error_code == expected.value and failed.completed_at is not None
                failed_duplicate = await service.execute(request.model_copy(update={"idempotency_key":mode}))
                assert failed_duplicate.duplicate and failed_duplicate.status == "FAILED" and len(provider_server.calls) == previous_calls + 1
            assert all(call["path"] == "/v1/chat/completions" for call in provider_server.calls)

            # A listener that drops every connection fails fast on every OS (a closed port is
            # retried for seconds on Windows and would surface as a timeout instead).
            dropper = socket.socket(); dropper.bind(("127.0.0.1", 0)); dropper.listen()
            def drop_connections():
                while True:
                    try:
                        connection, _ = dropper.accept()
                    except OSError:
                        return
                    connection.close()
            threading.Thread(target=drop_connections, daemon=True).start()
            try:
                async with database.sessions.begin() as session:
                    saved = await session.get(AiProvider, provider.id)
                    saved.base_url = f"http://127.0.0.1:{dropper.getsockname()[1]}"
                with pytest.raises(ExecutionError) as unavailable:
                    await service.execute(request.model_copy(update={"idempotency_key":"unavailable"}))
            finally:
                dropper.close()
            assert unavailable.value.code == ErrorCode.UNAVAILABLE
            async with database.sessions.begin() as session:
                saved = await session.get(AiProvider, provider.id)
                saved.base_url = provider_server.base_url
                # A stored key that no longer authenticates (rotated envelope key, tampering).
                saved.credential_ciphertext, saved.credential_key_version = bytes([1]) + bytes(40), "test-v1"
            previous_calls = len(provider_server.calls)
            with pytest.raises(ExecutionError) as secret_failure:
                await service.execute(request.model_copy(update={"idempotency_key":"secret-failure"}))
            assert secret_failure.value.code == ErrorCode.SECRET_UNAVAILABLE and len(provider_server.calls) == previous_calls

            async with database.sessions.begin() as session:
                saved = await session.get(AiProvider, provider.id)
                seal_api_key(saved, None)
            provider_server.mode = "blocked"
            provider_server.started.clear(); provider_server.release.clear()
            cancellation_request = request.model_copy(update={"idempotency_key":"cancelled"})
            cancelled_task = asyncio.create_task(slower_service.execute(cancellation_request))
            assert await asyncio.to_thread(provider_server.started.wait, 2)
            cancelled_task.cancel()
            with pytest.raises(asyncio.CancelledError): await cancelled_task
            provider_server.release.set()
            async with database.sessions() as session:
                cancelled = await session.scalar(select(AiExecution).where(AiExecution.tenant_id==tenant, AiExecution.idempotency_key=="cancelled"))
                assert cancelled.status == "CANCELLED" and cancelled.error_code == ErrorCode.CANCELLED.value

            # Scan complete textual/JSON representations of every owned business
            # table, not just the execution row's selected fields.
            async with database.sessions() as session:
                for table in ("ai_providers", "ai_models", "ai_executions"):
                    rows = (await session.execute(text(f"SELECT row_to_json(t)::text FROM {table} t"))).scalars().all()
                    assert all(marker not in serialized for serialized in rows for marker in (input_marker,output_marker,secret_marker))
            assert all(marker not in caplog.text for marker in (input_marker,output_marker,secret_marker))
    finally:
        await database.close()


async def test_calls_share_one_keep_alive_client_per_event_loop():
    from app.providers import openai_compatible
    first = openai_compatible._shared_client(30)
    assert openai_compatible._shared_client(30) is first and not first.is_closed
    await first.aclose()
    assert openai_compatible._shared_client(30) is not first
