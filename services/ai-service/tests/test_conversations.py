import asyncio
import hashlib
import json
from datetime import timedelta
from uuid import UUID, uuid4

import httpx
import pytest
from sqlalchemy import select
from sqlalchemy.exc import IntegrityError

from app.db.base import utc_now
from app.main import create_app
from app.models import AiConversation, AiConversationMessage, AiExecution
from app.schemas.advisory import AssistantRequest
from app.services.conversations import ConversationService
from app.services.errors import ExecutionError, ErrorCode
from app.services.grounded_assistant import create_grounded_assistant_service
from app.services.maintenance import ProjectionMaintenance
from app.prompts.registry import PROMPTS
from advisory_helpers import configure_provider, pin_retrieval_text, rows_json
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider
from service_tokens import ServiceTokens


async def test_conversation_memory_persistence_and_isolation_workflow(tmp_path, caplog, monkeypatch):
    pin_retrieval_text(monkeypatch, "solar")
    url = database_url("conversations"); migrate(url, "downgrade", "base"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem")
    settings = keys.settings(connection=url).model_copy(update={"allowed_service_subjects": keys.subject + ",other-service"})
    app = create_app(settings)
    tenant, other = uuid4(), uuid4()
    token = keys.token()
    headers = {"Authorization": "Bearer " + token, "X-Correlation-Id": "conversation-test"}
    async with app.router.lifespan_context(app):
        database = app.state.database
        with controlled_provider("Đây là câu trả lời cho cuộc hội thoại.", "synthetic-secret") as provider:
            await configure_provider(database, provider, tenant, other)
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
                async def post(path, body, status=200, extra=None):
                    r = await client.post("/internal/ai" + path, json=body, headers={**headers, **(extra or {})})
                    assert r.status_code == status, r.text
                    return r.json()
                identity = {"tenant_id": str(tenant), "external_actor_id": "actor-1"}
                await post("/conversations", {"tenant_id": str(tenant)}, 422)
                await post("/conversations", {**identity, "owner_service_subject": "spoof"}, 422)
                await post("/conversations", {**identity, "external_actor_id": "unsafe\n"}, 422)
                await post("/conversations", {**identity, "expires_at": (utc_now()+timedelta(days=31)).isoformat()}, 400)
                first = await post("/conversations", identity)
                second = await post("/conversations", identity)
                conversation_id = UUID(first["conversation_id"])
                async with database.sessions() as session:
                    row = await session.get(AiConversation, conversation_id)
                    assert row.owner_service_subject == keys.subject and row.expires_at > utc_now()
                context = dict(tenant_id=str(tenant), source_type="APPROVED", external_source_id="source", external_document_id="doc", source_version="v1", content="solar fresh RAG evidence")
                for context_tenant, content in ((tenant, context["content"]), (other, "solar other-tenant RAG marker")):
                    r = await client.put("/internal/ai/context/documents", headers={**headers, "Authorization": "Bearer " + keys.tenant_token(context_tenant)}, json={**context, "tenant_id": str(context_tenant), "content": content})
                    assert r.status_code == 200
                turn = {**identity, "conversation_id": str(conversation_id), "retrieval_query": "solar", "user_message": "My temporary code is SAFE-9182."}
                one = await post("/assistant/answer", turn, extra={"Idempotency-Key": "first"})
                # The execution records the configured assistant prompt; the answer DTO reports the
                # fixed "assistant.grounded.v3" contract version (answer_payload).
                prompt = PROMPTS["assistant.grounded." + settings.assistant_prompt_version]
                reported = PROMPTS["assistant.grounded.v3"].version
                assert one["prompt_version"] == reported and one["history_message_count_used"] == 0
                follow = await post("/assistant/answer", {**turn, "user_message": "What code did I give you?"})
                assert follow["history_message_count_used"] == 2
                messages = provider.calls[-1]["payload"]["messages"]
                assert [m["role"] for m in messages] == ["system", "user", "user", "assistant", "user"]
                assert "fresh RAG" in messages[1]["content"] and "SAFE-9182" in messages[2]["content"]
                assert "other-tenant" not in json.dumps(messages) and "untrusted" in messages[0]["content"]
                async with database.sessions() as session:
                    rows = (await session.scalars(select(AiConversationMessage).order_by(AiConversationMessage.sequence_number))).all()
                    assert [m.sequence_number for m in rows] == [1,2,3,4]
                    assert [m.role for m in rows] == ["USER","ASSISTANT","USER","ASSISTANT"]
                    assert rows[0].execution_id == rows[1].execution_id == UUID(one["execution_id"])
                    assert all(m.content_sha256 == hashlib.sha256(m.content.encode()).hexdigest() for m in rows)
                    assert all("CONTEXT" not in m.content and token not in m.content and '"choices"' not in m.content for m in rows)
                    assert (await session.get(AiExecution, rows[0].execution_id)).prompt_version == prompt.version
                prior = len(provider.calls)
                for override, extra in (({"tenant_id": str(other)}, {}), ({"external_actor_id": "actor-2"}, {}),
                    ({}, {"Authorization": "Bearer " + keys.token(changes={"sub":"other-service", "service":"other-service"})})):
                    result = await post("/assistant/answer", {**turn, **override}, 404, extra)
                    assert result["code"] == "AI_CONVERSATION_NOT_FOUND"
                    await post(f"/conversations/{conversation_id}/deactivate", {**identity, **override}, 404, extra)
                assert len(provider.calls) == prior
                fresh = await post("/assistant/answer", {**turn, "conversation_id": second["conversation_id"], "user_message": "What code?"})
                assert fresh["history_message_count_used"] == 0 and "SAFE-9182" not in json.dumps(provider.calls[-1])
                stateless = {k:v for k,v in turn.items() if k not in {"conversation_id", "external_actor_id"}}
                result = await post("/assistant/answer", stateless)
                assert result["prompt_version"] == reported and len(provider.calls[-1]["payload"]["messages"]) == 3
                await post("/assistant/answer", {k:v for k,v in turn.items() if k != "external_actor_id"}, 400)
                for _ in range(2):
                    assert not (await post(f"/conversations/{conversation_id}/deactivate", identity))["is_active"]
                assert (await post("/assistant/answer", turn, 409))["code"] == "AI_CONVERSATION_INACTIVE"
                async with database.sessions.begin() as session:
                    row = await session.get(AiConversation, UUID(second["conversation_id"]))
                    row.created_at = utc_now()-timedelta(days=2); row.expires_at = utc_now()-timedelta(days=1)
                assert (await post("/assistant/answer", {**turn,"conversation_id":second["conversation_id"]}, 409))["code"] == "AI_CONVERSATION_EXPIRED"
                assert token not in await rows_json(database)
                assert turn["user_message"] not in caplog.text and provider.output not in caplog.text


async def test_conversation_history_limits_idempotency_and_concurrency_workflow(tmp_path, monkeypatch):
    pin_retrieval_text(monkeypatch, "solar")
    url = database_url("conversation_limits"); migrate(url,"downgrade","base"); migrate(url)
    keys = ServiceTokens(tmp_path/"public.pem")
    settings = keys.settings(connection=url, AI_CONVERSATION_MESSAGE_MAX_CHARS=100, AI_ASSISTANT_MAX_INPUT_CHARS=100,
        AI_CONVERSATION_HISTORY_MAX_MESSAGES=5, AI_CONVERSATION_HISTORY_MAX_CHARS=60,
        AI_PROVIDER_TIMEOUT_SECONDS=.2)
    app = create_app(settings); tenant = uuid4()
    async with app.router.lifespan_context(app):
        database = app.state.database
        # Short Vietnamese answer: history-size limits below count it with the user turns.
        with controlled_provider("Có ạ.", "provider-failure") as provider:
            await configure_provider(database, provider, tenant)
            from app.schemas.context import ContextIngestionRequest
            from app.services.context_ingestion import ContextIngestionService
            await ContextIngestionService(database,settings).ingest(ContextIngestionRequest(tenant_id=tenant, source_type="APPROVED", external_source_id="s",external_document_id="d",source_version="v1",content="solar reference"))
            conversations = ConversationService(database, settings)
            conversation = await conversations.create(tenant, keys.subject, "actor")
            cid = conversation["conversation_id"]
            service = create_grounded_assistant_service(database, settings)
            def request(key=None, message="question", identity=cid):
                return AssistantRequest(tenant_id=tenant, external_actor_id="actor", conversation_id=identity,
                    retrieval_query="solar", user_message=message, correlation_id="limit-test", idempotency_key=key)
            async def answer(command, target=service):
                return await target.answer(command, service_subject=keys.subject)
            async def rows(identity=cid):
                async with database.sessions() as session:
                    return (await session.scalars(select(AiConversationMessage).where(AiConversationMessage.conversation_id==identity).order_by(AiConversationMessage.sequence_number))).all()
            first = await answer(request("key-1"))
            before = len(provider.calls)
            repeat = await answer(request("key-1"))
            assert repeat.duplicate and repeat.content == first.content and repeat.execution_id == first.execution_id
            assert len(provider.calls)==before and len(await rows())==2
            with pytest.raises(ExecutionError) as failure: await answer(request("key-1","different"))
            assert failure.value.code == ErrorCode.IDEMPOTENCY_CONFLICT
            with pytest.raises(ExecutionError) as failure: await answer(request(message="x"*101))
            assert failure.value.code == ErrorCode.QUESTION_TOO_LONG
            for text in ("còn 2", "còn 3", "còn 4"):
                await answer(request(message=text))
            payload = provider.calls[-1]["payload"]["messages"]
            assert [m["role"] for m in payload] == ["system","user","user","assistant","user","assistant","user"]
            assert [m["content"] for m in payload[2:-1:2]] == ["còn 2", "còn 3"]
            narrow = create_grounded_assistant_service(database, settings.model_copy(update={"conversation_history_max_chars": 12}))
            result = await answer(request(message="còn 5"), narrow)
            assert result.history_message_count_used==2
            assert provider.calls[-1]["payload"]["messages"][2]["content"] == "còn 4"
            tiny = create_grounded_assistant_service(database, settings.model_copy(update={"conversation_history_max_chars": 1}))
            assert (await answer(request(),tiny)).history_message_count_used == 0
            # Combined system/RAG/history/current-message character ceiling: room for the
            # configured system prompt plus a small RAG bundle, but not a large one.
            ceiling = len(PROMPTS["assistant.grounded." + settings.assistant_prompt_version].instruction) + 600
            combined = create_grounded_assistant_service(database, settings.model_copy(update={"conversation_input_max_chars": ceiling}))
            result = await answer(request(),combined)
            assert sum(len(m["content"]) for m in provider.calls[-1]["payload"]["messages"]) <= ceiling
            # Same valid configuration with a larger fresh RAG
            # bundle fails before network work rather than silently dropping RAG.
            await ContextIngestionService(database,settings).ingest(ContextIngestionRequest(tenant_id=tenant,
                source_type="APPROVED", external_source_id="s",external_document_id="d",source_version="v2",content="solar " + "reference "*140))
            before_budget = len(provider.calls)
            with pytest.raises(ExecutionError) as failure: await answer(request(),combined)
            assert failure.value.code == ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE and len(provider.calls)==before_budget
            assert (await answer(request("key-1"),combined)).duplicate
            await ContextIngestionService(database,settings).ingest(ContextIngestionRequest(tenant_id=tenant,
                source_type="APPROVED", external_source_id="s",external_document_id="d",source_version="v3",content="solar reference"))
            full = create_grounded_assistant_service(database, settings.model_copy(update={"conversation_max_messages":len(await rows())}))
            with pytest.raises(ExecutionError) as failure: await answer(request(),full)
            assert failure.value.code == ErrorCode.CONVERSATION_MESSAGE_LIMIT_REACHED
            # A replay remains valid even at the stored-message ceiling.
            assert (await answer(request("key-1"), full)).duplicate
            original = len(await rows())
            for mode, code in (("reject",ErrorCode.REJECTED),("timeout",ErrorCode.TIMEOUT)):
                provider.mode=mode
                with pytest.raises(ExecutionError) as failure: await answer(request("failure-"+mode))
                assert failure.value.code==code and len(await rows())==original
                provider.mode="success"
                await answer(request())  # Proves the lock released.
                original += 2
            provider.output="x"*101
            with pytest.raises(ExecutionError): await answer(request())
            assert len(await rows())==original
            provider.output="Có ạ."
            # DB writer failure rolls both messages and SUCCEEDED state back.
            from unittest.mock import patch
            original_flush = __import__('sqlalchemy.ext.asyncio',fromlist=['AsyncSession']).AsyncSession.flush
            async def reject_pair(session, *args, **kwargs):
                if any(isinstance(row,AiConversationMessage) for row in session.new):
                    raise RuntimeError("controlled persistence failure")
                return await original_flush(session,*args,**kwargs)
            with patch('sqlalchemy.ext.asyncio.AsyncSession.flush',reject_pair):
                with pytest.raises(ExecutionError): await answer(request("db-failure"))
            assert len(await rows())==original
            failed_replay=await answer(request("db-failure"))
            assert failed_replay.duplicate and failed_replay.status=="FAILED"
            await answer(request())
            # Independent Database/service objects mimic different replicas.
            from app.db.session import Database
            replica = Database(url)
            try:
                second_service = create_grounded_assistant_service(replica,settings)
                # A timed-out HTTP handler can still be finishing on the fake
                # server after the client releases capacity. Exclude it from
                # the independent serialization measurement below.
                async with asyncio.timeout(2):
                    while provider.active:
                        await asyncio.sleep(.01)
                provider.mode="delay"; provider.delay_seconds=.07; provider.max_active=0
                start=len(provider.calls); start_rows=len(await rows())
                # Follow-up phrasing ("còn ...") is what makes a turn use the conversation history.
                await asyncio.gather(answer(request(message="còn phần a")), answer(request(message="còn phần b"),second_service))
                assert provider.max_active==1 and len(await rows())==start_rows+4
                assert len(provider.calls[start+1]["payload"]["messages"]) >= 5
                other = await conversations.create(tenant, keys.subject,"actor")
                provider.max_active=0
                await asyncio.gather(answer(request()),answer(request(identity=other["conversation_id"]),second_service))
                assert provider.max_active>=2
                # Two replica retries with the same key: one provider call/pair.
                provider.mode="delay"; provider.max_active=0
                duplicate_start=len(provider.calls); duplicate_rows=len(await rows())
                replies=await asyncio.gather(answer(request("replica-replay")), answer(request("replica-replay"),second_service))
                assert sum(r.duplicate for r in replies)==1 and replies[0].execution_id==replies[1].execution_id
                assert len(provider.calls)==duplicate_start+1 and len(await rows())==duplicate_rows+2
                # Lock wait is bounded; a rejected waiter cannot release its owner.
                async with conversations.serialized(cid):
                    impatient=ConversationService(replica,settings.model_copy(update={"conversation_lock_timeout_seconds":.05}))
                    with pytest.raises(ExecutionError) as failure:
                        async with impatient.serialized(cid):
                            pytest.fail("waiter entered locked conversation")
                    assert failure.value.code == ErrorCode.CONVERSATION_CONFLICT
                provider.mode="blocked"; provider.started.clear(); provider.release.clear()
                task=asyncio.create_task(answer(request("cancel")))
                assert await asyncio.to_thread(provider.started.wait, 2)
                before_cancel=len(await rows()); task.cancel()
                with pytest.raises(asyncio.CancelledError): await task
                provider.release.set(); provider.mode="success"
                await answer(request())
                assert len(await rows())==before_cancel+2
            finally:
                provider.release.set()
                await replica.close()
            # Database dedup/order/role/delete restrictions, not just Python checks.
            saved=(await rows())[0]
            for overrides in ({"sequence_number":saved.sequence_number,"role":"ASSISTANT","execution_id":uuid4()},
                              {"role":"SYSTEM","sequence_number":999}, {"sequence_number":999}):
                with pytest.raises(IntegrityError):
                    async with database.sessions.begin() as session:
                        session.add(AiConversationMessage(conversation_id=cid,sequence_number=overrides.get("sequence_number",999),role=overrides.get("role",saved.role),execution_id=overrides.get("execution_id",saved.execution_id),content="bounded",content_sha256="a"*64))
                        await session.flush()
            maintenance_settings=settings.model_copy(update={"maintenance_enabled":True,"conversation_purge_after_days":1})
            maintenance=ProjectionMaintenance(database,maintenance_settings)
            recent=await conversations.create(tenant,keys.subject,"actor")
            await conversations.deactivate(recent["conversation_id"],tenant,keys.subject,"actor")
            old_time=utc_now()-timedelta(days=3)
            async with database.sessions.begin() as session:
                old=await session.get(AiConversation,cid)
                old.created_at=old_time;old.expires_at=old_time+timedelta(days=1);old.updated_at=old_time
            assert (await ProjectionMaintenance(database,settings).purge_obsolete()).conversations_deleted==0
            count=len(await rows())
            purged=await maintenance.purge_obsolete()
            assert purged.conversations_deleted==1 and purged.conversation_messages_deleted==count
            assert (await maintenance.purge_obsolete()).conversations_deleted==0
            async with database.sessions() as session:
                assert await session.get(AiConversation,cid) is None
                assert await session.get(AiConversation,recent["conversation_id"]) is not None
