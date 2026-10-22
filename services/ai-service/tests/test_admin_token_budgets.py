import asyncio
from datetime import datetime, timedelta, timezone
from uuid import uuid4

import httpx
import pytest
from pydantic import ValidationError
from sqlalchemy import func, select, text
from sqlalchemy.exc import IntegrityError

from app.core.config import Settings
from app.db.base import utc_now
from app.db.session import Database
from app.main import create_app
from app.models import AiExecution, AiProvider, AiTokenBudgetReservation, AiTokenUsagePeriod
from app.schemas.execution import ExecutionRequest, Message
from app.models.entitlement import AiEntitlementProjection
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_service import create_execution_service
from app.services.token_budget import TokenBudget, lock_tenant, period_windows
from app.services.token_estimation import fallback_estimate
from advisory_helpers import configure_provider, pin_retrieval_text, rows_json
from app.prompts.registry import PROMPTS
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider
from service_tokens import ADMIN_PATHS, ServiceTokens


async def limits(database, tenant, daily=None, monthly=None, output=None):
    async with database.sessions.begin() as session:
        await lock_tenant(session, tenant)
        row = await session.get(AiEntitlementProjection, (tenant, "AI_ACCESS"))
        row.ai_token_policy = dict(daily_total_token_budget=daily, monthly_total_token_budget=monthly, max_output_tokens=output)


def command(tenant, key=None, content="x"*40, output=100):
    return ExecutionRequest(tenant_id=tenant, capability="budget.workflow", correlation_id="budget-test", idempotency_key=key,
        messages=(Message(role="system", content="policy"), Message(role="user", content=content)), requested_max_output_tokens=output)


async def reservation(database, execution_id):
    async with database.sessions() as session:
        return await session.scalar(select(AiTokenBudgetReservation).where(AiTokenBudgetReservation.execution_id == execution_id))


async def test_admin_ai_configuration_authorization_and_validation_workflow(tmp_path, monkeypatch, caplog):
    url = database_url("admin"); migrate(url, "downgrade", "base"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem")
    settings = keys.settings(connection=url, AI_ADMIN_SERVICE_SUBJECTS=keys.subject).model_copy(update={"allowed_service_subjects": keys.subject+",normal-service"})
    app = create_app(settings)
    tenant = uuid4()
    token = keys.token()
    headers = {"Authorization": "Bearer "+token, "X-Correlation-Id": "admin-test"}
    with controlled_provider("answer", "synthetic-provider-error") as server:
        async with app.router.lifespan_context(app):
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
                for path, methods in ADMIN_PATHS.items():
                    path = path.replace("{tenant_id}", str(tenant)).replace("{provider_code}", "local").replace("{model_code}", "chat")
                    for method in methods:
                        assert (await client.request(method, path)).status_code == 401
                        assert (await client.request(method, path, headers={**headers, "Authorization":"Bearer bad"})).status_code == 401
                        normal = {**headers, "Authorization":"Bearer "+keys.token(changes={"sub":"normal-service", "service":"normal-service"}), "X-Role":"SUPER_ADMIN", "X-Admin":"true", "X-User":"admin"}
                        # Admin authorization precedes both body and content-type validation.
                        if method == "put": normal["Content-Type"] = "application/json"
                        assert (await client.request(method, path, headers=normal, content=b"{}" if method == "put" else None)).status_code == 403
                        normal.pop("Content-Type", None)
                        assert (await client.request(method, path, headers=normal, content=b"{" if method == "put" else None)).status_code == 403
                async def put(path, body, expected=200):
                    response = await client.put("/internal/ai/admin"+path, json=body, headers=headers)
                    assert response.status_code == expected, response.text
                    assert "synthetic-resolved-value" not in response.text and token not in response.text
                    return response.json()
                provider = dict(display_name="Local", provider_kind="LOCAL", adapter_type="OPENAI_COMPATIBLE", base_url=server.base_url,
                    api_key="synthetic-resolved-value", is_enabled=True)
                p = await put("/providers/local", provider)
                assert p["credential_configured"] is True and "api_key" not in p and "credential_ciphertext" not in p
                kept = await put("/providers/local", {**provider, "api_key": None})
                assert kept["credential_configured"] is True
                # Switching protocol drops the old key; Anthropic requires one before enabling.
                anthropic = {**provider, "adapter_type":"ANTHROPIC", "provider_kind":"REMOTE", "base_url":"https://api.anthropic.invalid", "api_key":None}
                assert (await client.put("/internal/ai/admin/providers/local", json=anthropic, headers=headers)).json()["code"] == "AI_ADMIN_API_KEY_REQUIRED"
                cleared = await put("/providers/local", {**provider, "api_key": None, "clear_api_key": True})
                assert cleared["credential_configured"] is False
                for change, status in (({"api_key":"   "},422), ({"api_key":"x","clear_api_key":True},422), ({"secret_reference":"raw-password"},422),
                    ({"adapter_type":"ANTHROPIC", "provider_kind":"REMOTE", "base_url":"https://api.anthropic.invalid", "api_key":None},400),
                    ({"provider_kind":"REMOTE", "base_url":"http://remote.invalid"},400), ({"base_url":"https://user:secret@host"},400),
                    ({"base_url":"https://host/?token=unsafe"},400), ({"adapter_type":"unknown"},422)):
                    await put("/providers/local", {**provider, **change}, status)
                await put("/providers/local", {**provider, "base_url":"http://ollama:11434", "display_name":"Runtime update"})
                await put("/providers/local", provider)
                model = dict(provider_code="local", display_name="Chat", provider_model_name="model", model_kind="CHAT", context_window=1000, max_output_tokens=100, is_enabled=True)
                m = await put("/models/chat", model)
                await put("/models/chat", {**model, "provider_code":"missing"},404)
                await put("/models/chat", {**model, "max_output_tokens":1001},422)
                await put("/models/chat", {**model, "max_output_tokens":0},422)
                # Per-tenant configuration endpoints no longer exist, even with valid S2S auth.
                await put(f"/tenants/{tenant}/configuration", {"is_enabled":True},404)
                adapters = (await client.get("/internal/ai/admin/adapters", headers=headers)).json()
                assert {a["code"] for a in adapters} >= {"OPENAI_COMPATIBLE", "ANTHROPIC"}
                assert next(a for a in adapters if a["code"] == "ANTHROPIC")["requires_api_key"] is True
                for path in ("/adapters", "/providers", "/models", f"/tenants/{tenant}/token-usage", "/statistics"):
                    response = await client.get("/internal/ai/admin"+path, headers=headers)
                    assert response.status_code == 200 and response.headers["cache-control"] == "no-store"
                    assert "synthetic-resolved-value" not in response.text and token not in response.text
                response = await client.get(f"/internal/ai/admin/tenants/{tenant}/token-usage", headers=headers)
                usage = response.json()
                assert usage["daily"]["unlimited"] and usage["daily"]["remaining_tokens"] is None
                assert p["id"] and m["provider_id"] == p["id"]
                # Operational changes are allowed; historical model identity is stable.
                from advisory_helpers import entitled_projection
                async with app.state.database.sessions.begin() as session:
                    session.add(entitled_projection(tenant, provider_code="local", model_code="chat"))
                await create_execution_service(app.state.database, settings).execute(command(tenant))
                await put("/models/chat", {**model, "provider_model_name":"renamed"},409)
                await put("/providers/local", {**provider, "provider_kind":"REMOTE", "base_url":"https://host.invalid"},409)
                await put("/models/chat", {**model, "display_name":"Updated", "max_output_tokens":90})
                assert "synthetic-resolved-value" not in await rows_json(app.state.database)
    assert token not in caplog.text and "synthetic-resolved-value" not in caplog.text
    for value in ("*", "prefix*", ",", "allowed,", "unknown", ",".join([keys.subject]*101)):
        with pytest.raises(ValidationError):
            keys.settings(AI_ADMIN_SERVICE_SUBJECTS=value)
    empty_app = create_app(keys.settings())
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=empty_app), base_url="http://test") as client:
        assert (await client.get("/internal/ai/admin/providers", headers=headers)).status_code == 403


async def test_token_budget_reservation_reconciliation_and_period_workflow(monkeypatch):
    url = database_url("budgets"); migrate(url, "downgrade", "base"); migrate(url)
    database = Database(url); tenant = uuid4()
    settings = Settings(AI_ENVIRONMENT="Test")
    budget = TokenBudget(database, settings)
    try:
        with controlled_provider("safe answer", "synthetic-provider-error") as server:
            await configure_provider(database, server, tenant)
            service = create_execution_service(database, settings)
            first = await service.execute(command(tenant,"unlimited",output=None))
            row = await reservation(database, first.execution_id)
            assert row.reserved_output_tokens == 4096 and row.estimated_input_tokens == fallback_estimate(command(tenant).messages)
            assert row.status == "FINALIZED" and row.accounting_source == "ACTUAL_PROVIDER_USAGE" and row.final_accounted_tokens == 12
            assert server.calls[-1]["payload"]["max_tokens"] == row.reserved_output_tokens
            state = await budget.usage(tenant)
            assert state["daily"]["used_tokens"] == state["monthly"]["used_tokens"] == 12 and state["daily"]["reserved_tokens"] == 0
            # Daily-only, monthly-only and tighter remaining period. Existing output
            # cap stays part of the minimum. Each successful operation costs 12 (provider usage);
            # the reservation subtracts the conservative input estimate.
            estimated = fallback_estimate(command(tenant).messages)
            for used, (daily, monthly) in zip((12, 24, 36), ((100,None), (None,80), (100,90))):
                await limits(database, tenant,daily,monthly)
                result = await service.execute(command(tenant,uuid4().hex))
                saved = await reservation(database, result.execution_id)
                expected = min([100] + [limit - used - estimated for limit in (daily, monthly) if limit is not None])
                assert saved.reserved_output_tokens == expected > 0
                assert saved.estimated_input_tokens == estimated and saved.final_accounted_tokens == 12
                assert saved.reserved_total_tokens > 12
            await limits(database, tenant,49,1000)
            calls = len(server.calls)
            with pytest.raises(ExecutionError) as exceeded:
                await service.execute(command(tenant,"blocked"))
            assert exceeded.value.code == ErrorCode.TOKEN_BUDGET_EXCEEDED and len(server.calls) == calls
            async with database.sessions() as session:
                assert not await session.scalar(select(AiExecution.id).where(AiExecution.idempotency_key == "blocked"))
            await limits(database,tenant,10000,10000,30)
            server.mode = "no-usage"
            missing = await service.execute(command(tenant,"missing"))
            saved = await reservation(database, missing.execution_id)
            assert missing.input_tokens is missing.output_tokens is missing.total_tokens is None
            assert saved.accounting_source == "ESTIMATED_RESERVATION" and saved.final_accounted_tokens == saved.reserved_total_tokens == estimated + 30
            server.mode = "success"; server.usage = {"prompt_tokens":5,"completion_tokens":7,"total_tokens":1}
            contradictory = await service.execute(command(tenant,"contradictory-usage"))
            assert contradictory.input_tokens is contradictory.output_tokens is contradictory.total_tokens is None
            assert (await reservation(database,contradictory.execution_id)).accounting_source == "ESTIMATED_RESERVATION"
            # Actual overrun remains truthful and closes subsequent capacity.
            server.mode = "success"; server.usage = {"prompt_tokens":20000,"completion_tokens":7,"total_tokens":20007}
            overrun = await service.execute(command(tenant,"overrun"))
            assert overrun.total_tokens == 20007
            assert (await reservation(database,overrun.execution_id)).final_accounted_tokens == 20007
            state = await budget.usage(tenant)
            assert state["daily"]["remaining_tokens"] == 0
            with pytest.raises(ExecutionError): await service.execute(command(tenant,"after-overrun"))
            # UTC calendar rollover creates new counters, never resets old rows.
            import app.services.token_budget as module
            future = datetime(2027,1,1,0,0,tzinfo=timezone.utc)
            monkeypatch.setattr(module,"utc_now",lambda:future)
            before = await rows_json(database, ["ai_token_usage_periods"])
            server.usage = {"prompt_tokens":5,"completion_tokens":7,"total_tokens":12}
            await service.execute(command(tenant,"rollover"))
            state = await budget.usage(tenant)
            assert state["daily"]["used_tokens"] == state["monthly"]["used_tokens"] == 12
            assert state["daily"]["reset_at"] == future+timedelta(days=1)
            assert state["monthly"]["reset_at"] == datetime(2027,2,1,tzinfo=timezone.utc)
            after = await rows_json(database,["ai_token_usage_periods"])
            assert all(line in after for line in before.splitlines())
            assert period_windows(datetime(2026,12,31,23,59,tzinfo=timezone.utc))[1][2] == future
            # Next UTC day uses a fresh day counter, same month counter.
            monkeypatch.setattr(module,"utc_now",lambda:future+timedelta(days=1))
            await service.execute(command(tenant,"next-day"))
            state = await budget.usage(tenant)
            assert state["daily"]["used_tokens"] == 12 and state["monthly"]["used_tokens"] == 24
    finally: await database.close()


async def test_token_budget_idempotency_concurrency_and_recovery_workflow(tmp_path, monkeypatch):
    pin_retrieval_text(monkeypatch, "solar")
    url = database_url("budget_recovery"); migrate(url,"downgrade","base"); migrate(url)
    database = Database(url); tenant,other = uuid4(),uuid4()
    settings = Settings(AI_ENVIRONMENT="Test",AI_PROVIDER_TIMEOUT_SECONDS=5)
    budget = TokenBudget(database,settings)
    try:
        with controlled_provider("Câu trả lời an toàn.","synthetic-error") as server:
            await configure_provider(database,server,tenant,other)
            await limits(database,tenant,112,1000)
            service = create_execution_service(database,settings)
            server.mode="blocked"
            winner = asyncio.create_task(service.execute(command(tenant,"winner")))
            assert await asyncio.to_thread(server.started.wait,2)
            try:
                assert (await budget.usage(tenant))["daily"]["reserved_tokens"] == 112
                results = await asyncio.wait_for(asyncio.gather(*(service.execute(command(tenant,"race-"+str(i))) for i in range(3)),return_exceptions=True),2)
                assert all(isinstance(r,ExecutionError) and r.code == ErrorCode.TOKEN_BUDGET_EXCEEDED for r in results)
                replays = await asyncio.gather(*(service.execute(command(tenant,"winner")) for _ in range(3)))
                assert all(r.duplicate and r.status == "RUNNING" for r in replays) and len(server.calls) == 1
                different = asyncio.create_task(service.execute(command(other,"independent")))
                for _ in range(40):
                    if len(server.calls) == 2:break
                    await asyncio.sleep(.025)
                assert len(server.calls) == 2  # No global or network-duration tenant lock.
                async with database.sessions() as session:
                    assert await session.scalar(text("SELECT count(*) FROM pg_stat_activity WHERE usename=current_user AND pid<>pg_backend_pid() AND state='idle in transaction'")) == 0
            finally: server.release.set()
            done, _ = await asyncio.gather(winner,different)
            duplicate = await service.execute(command(tenant,"winner"))
            assert duplicate.duplicate and duplicate.execution_id == done.execution_id
            async with database.sessions() as session:
                assert await session.scalar(select(func.count()).select_from(AiTokenBudgetReservation).where(AiTokenBudgetReservation.execution_id == done.execution_id)) == 1
            await limits(database,tenant,1,1)
            with pytest.raises(ExecutionError): await service.execute(command(tenant,"lowered"))
            await limits(database,tenant,10000,10000,30)
            server.mode="reject"
            with pytest.raises(ExecutionError) as failed: await service.execute(command(tenant,"rejected"))
            rejected = await reservation(database,failed.value.execution_id)
            assert rejected.status == "RELEASED" and rejected.final_accounted_tokens == 0
            assert (await budget.usage(tenant))["daily"]["used_tokens"] == 12
            server.mode="success"
            await service.execute(command(tenant,"raised"))
            # Simulated interruption after the committed reservation, before
            # finalization. Recovery handles actual, clear failure and unknown.
            identities=[]
            request=command(tenant,output=20)
            async with database.sessions() as session:
                policy = await session.get(AiEntitlementProjection, (tenant, "AI_ACCESS"))
            selection=await service.selector.select(request, ai_models=policy.ai_models,
                max_output_tokens=policy.ai_token_policy.get("max_output_tokens"))
            for key,status,error,total in (("stale-actual","SUCCEEDED",None,9), ("stale-failed","FAILED",ErrorCode.REJECTED.value,None), ("stale-unknown","RUNNING",None,None)):
                identity,_ = await service._claim(request.model_copy(update={"idempotency_key":key}),selection,key)
                identities.append(identity)
                async with database.sessions.begin() as session:
                    execution=await session.get(AiExecution,identity)
                    execution.status,execution.error_code,execution.total_tokens=status,error,total
                    if status != "RUNNING":execution.completed_at=utc_now()
                    row=await session.scalar(select(AiTokenBudgetReservation).where(AiTokenBudgetReservation.execution_id==identity))
                    row.updated_at=utc_now()-timedelta(seconds=601)
            assert await asyncio.wait_for(budget.recover_stale(),3) == 3
            assert await budget.recover_stale() == 0
            rows=[await reservation(database,identity) for identity in identities]
            assert [(r.status,r.accounting_source,r.final_accounted_tokens) for r in rows] == [("FINALIZED","ACTUAL_PROVIDER_USAGE",9),("RELEASED",None,0),("FINALIZED","ESTIMATED_RESERVATION",fallback_estimate(request.messages)+20)]
            assert (await budget.usage(tenant))["daily"]["reserved_tokens"] == 0
            with pytest.raises(IntegrityError):
                async with database.sessions.begin() as session:
                    row=await session.get(AiTokenBudgetReservation, rejected.id)
                    row.final_accounted_tokens=None
                    await session.flush()
            with pytest.raises(ExecutionError):await service._finish(identities[2],"SUCCEEDED")
            # Conversation lock -> budget lock, two turns, stable replay, final
            # history estimate. No duplicate charge and stateless path preserved.
            keys=ServiceTokens(tmp_path/"public.pem")
            app=create_app(keys.settings(connection=url))
            headers={"Authorization":"Bearer "+keys.token(),"X-Correlation-Id":"budget-conversation"}
            async with app.router.lifespan_context(app):
                async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app),base_url="http://test") as client:
                    context = dict(tenant_id=str(tenant), source_type="APPROVED", external_source_id="budget-source",
                        external_document_id="budget-doc", source_version="v1", content="solar evidence for the budget conversation workflow")
                    assert (await client.put("/internal/ai/context/documents",json=context,headers={**headers,"Authorization":"Bearer "+keys.tenant_token(tenant)})).status_code == 200
                    body={"tenant_id":str(tenant),"external_actor_id":"actor"}
                    conversation=(await client.post("/internal/ai/conversations",json=body,headers=headers)).json()
                    turn={**body,"conversation_id":conversation["conversation_id"],"retrieval_query":"solar","user_message":"Remember code BLUE-17."}
                    one=await asyncio.wait_for(client.post("/internal/ai/assistant/answer",json=turn,headers={**headers,"Idempotency-Key":"turn-one"}),4)
                    assert one.status_code == 200,one.text
                    two=await asyncio.wait_for(client.post("/internal/ai/assistant/answer",json={**turn,"user_message":"còn mã đó?"},headers={**headers,"Idempotency-Key":"turn-two"}),4)
                    assert two.status_code == 200 and two.json()["history_message_count_used"] == 2
                    from uuid import UUID
                    r1=await reservation(database,UUID(one.json()["execution_id"]));r2=await reservation(database,UUID(two.json()["execution_id"]))
                    assert r2.estimated_input_tokens > r1.estimated_input_tokens
                    calls=len(server.calls);state=await budget.usage(tenant)
                    assert (await client.post("/internal/ai/assistant/answer",json=turn,headers={**headers,"Idempotency-Key":"turn-one"})).json()["duplicate"]
                    assert len(server.calls)==calls and await budget.usage(tenant)==state
                    stateless={k:v for k,v in turn.items() if k not in {"conversation_id","external_actor_id"}}
                    assert (await client.post("/internal/ai/assistant/answer",json=stateless,headers=headers)).json()["prompt_version"] == PROMPTS["assistant.grounded.v3"].version
            async with database.sessions() as session:
                assert await session.scalar(select(func.count()).select_from(AiTokenUsagePeriod).where((AiTokenUsagePeriod.used_tokens<0)|(AiTokenUsagePeriod.reserved_tokens<0))) == 0
    finally:await database.close()
