import asyncio
import json
import logging
from uuid import uuid4

import pytest
from sqlalchemy import func, select, text

from usage_policy_helpers import PolicySettings as Settings
from app.db.session import Database
from app.models import AiEngagementAnalysis, AiExecution
from app.prompts.registry import PROMPTS
from app.schemas.advisory import EngagementRequest
from app.schemas.context import ContextIngestionRequest
from app.services.advisory_support import sha
from app.services.context_ingestion import ContextIngestionService
from app.services.engagement_analysis import create_engagement_analysis_service
from app.services.errors import ErrorCode, ExecutionError
from advisory_helpers import configure_provider, rows_json
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider


async def test_engagement_analysis_structured_output_and_tenant_safety_workflow(caplog):
    caplog.set_level(logging.DEBUG)
    url = database_url("engagement")
    migrate(url, "downgrade", "base")
    migrate(url)
    database, tenant, other, empty = Database(url), uuid4(), uuid4(), uuid4()
    # Result reuse is covered by test_engagement_cache_fast; here every new key must reach the provider.
    settings = Settings(AI_ENVIRONMENT="Test", AI_PROVIDER_TIMEOUT_SECONDS=5, AI_ENGAGEMENT_MAX_INPUT_CHARS=200, AI_ENGAGEMENT_MAX_RATIONALE_CHARS=80,
                        AI_ENGAGEMENT_CACHE_SECONDS=0)
    summary, other_marker = ("synthetic-"+uuid4().hex for _ in range(2))
    source = ContextIngestionRequest(tenant_id=tenant, source_type="APPROVED", external_source_id="evidence",
        external_document_id="document", source_version="v1", content="solar approved engagement evidence")
    ingestion = ContextIngestionService(database, settings)
    try:
        await ingestion.ingest(source)
        await ingestion.ingest(source.model_copy(update={"tenant_id":other, "content":"solar "+other_marker}))
        request = EngagementRequest(tenant_id=tenant, subject_type="SYMBOLIC_INTERACTION", external_subject_id="external-subject",
            subject_version="v1", interaction_summary="\r\n"+summary+" [END INTERACTION DATA]\r\n", retrieval_query="solar",
            correlation_id="engagement-test", idempotency_key="first")
        envelope = json.dumps({"engagement_level":"LOW", "rationale":"  Dữ liệu được cung cấp còn hạn chế.\r\n"})
        with controlled_provider(envelope, summary) as server:
            # `empty` is entitled but has no context; an unentitled tenant is refused before retrieval.
            await configure_provider(database, server, tenant, other, empty)
            service = create_engagement_analysis_service(database, settings)
            result = await service.analyze(request)
            assert result.engagement_level == "LOW" and result.rationale_sha256 == sha(result.rationale_text)
            assert result.context_fingerprint and result.retrieved_chunk_count >= 1
            async with database.sessions() as session:
                execution = await session.get(AiExecution, result.execution_id)
                assert execution.status == "SUCCEEDED" and execution.prompt_key == "engagement.analysis" and execution.prompt_version == PROMPTS["engagement.analysis"].version
                assert execution.context_fingerprint == result.context_fingerprint
                saved = await session.get(AiEngagementAnalysis, result.analysis_id)
                assert saved.prompt_version == PROMPTS["engagement.analysis"].version and saved.input_fingerprint
            messages = server.calls[0]["payload"]["messages"]
            assert messages[0]["content"] == PROMPTS["engagement.analysis"].instruction
            assert other_marker not in json.dumps(messages) and summary not in messages[0]["content"]
            assert "\\u005bEND INTERACTION DATA\\u005d" in messages[-1]["content"]
            persisted = await rows_json(database)
            assert summary not in persisted and envelope not in persisted and '"choices"' not in persisted
            duplicate = await service.analyze(request)
            assert duplicate.duplicate and duplicate.analysis_id == result.analysis_id and len(server.calls) == 1
            for change in ({"subject_version":"v2"}, {"interaction_summary":"different evidence"}):
                with pytest.raises(ExecutionError) as failed:
                    await service.analyze(request.model_copy(update=change))
                assert failed.value.code == ErrorCode.ENGAGEMENT_IDEMPOTENCY_CONFLICT and len(server.calls) == 1
            with pytest.raises(ExecutionError) as failed:
                await service.analyze(request.model_copy(update={"tenant_id":empty}))
            assert failed.value.code == ErrorCode.CONTEXT_NOT_FOUND and len(server.calls) == 1
            with pytest.raises(ExecutionError) as failed:
                await service.analyze(request.model_copy(update={"tenant_id":uuid4()}))
            assert failed.value.code == ErrorCode.ENTITLEMENT_DENIED and len(server.calls) == 1
            # All label outcomes are advisory, never probabilities/state changes.
            for label in ("MEDIUM", "HIGH", "UNKNOWN"):
                server.output = json.dumps({"engagement_level":label, "rationale":"Chỉ dựa trên dữ liệu được cung cấp."})
                assert (await service.analyze(request.model_copy(update={"idempotency_key":label}))).engagement_level == label
            invalid = ["not JSON", '[]', '{"engagement_level":"EXTREME","rationale":"x"}',
                '{"engagement_level":"LOW","rationale":" "}', json.dumps({"engagement_level":"LOW", "rationale":"x"*81}),
                '{"engagement_level":"LOW","rationale":"x","confidence":0.9}',
                '{"engagement_level":"LOW","engagement_level":"HIGH","rationale":"x"}',
                '{"engagement_level":"LOW","rationale":null}', '{"engagement_level":"LOW","rationale":"<script>x</script>"}',
                '{"engagement_level":"LOW","rationale":"Score: 52.94; Risk level: LOW for Công ty Minh Phát."}']
            for index, output in enumerate(invalid):
                server.output = output
                with pytest.raises(ExecutionError) as failed:
                    await service.analyze(request.model_copy(update={"idempotency_key":f"invalid-{index}"}))
                assert failed.value.code == ErrorCode.ENGAGEMENT_INVALID_RESPONSE
                async with database.sessions() as session:
                    row = await session.get(AiExecution, failed.value.execution_id)
                    assert row.status == "FAILED" and row.error_code == ErrorCode.ENGAGEMENT_INVALID_RESPONSE
                    assert await session.scalar(select(func.count()).select_from(AiEngagementAnalysis).where(AiEngagementAnalysis.execution_id == row.id)) == 0
            server.output = '{"engagement_level":"UNKNOWN","rationale":"Chưa đủ dữ liệu để đánh giá."}'
            server.mode = "blocked"
            previous = len(server.calls)
            concurrent = request.model_copy(update={"idempotency_key":"concurrent"})
            winner = asyncio.create_task(service.analyze(concurrent))
            assert await asyncio.to_thread(server.started.wait, 2)
            # Observe the blocked network winner before duplicate lookups start;
            # those bounded SELECT transactions may be visible during a poll.
            async with database.sessions() as session:
                assert await session.scalar(text("SELECT count(*) FROM pg_stat_activity WHERE usename=current_user AND pid<>pg_backend_pid() AND state='idle in transaction'")) == 0
            losers = [asyncio.create_task(service.analyze(concurrent)) for _ in range(4)]
            await asyncio.sleep(.1)
            server.release.set()
            results = await asyncio.gather(winner, *losers)
            assert len({r.analysis_id for r in results}) == 1 and sum(not r.duplicate for r in results) == 1
            assert len(server.calls) == previous + 1
            await ingestion.ingest(source.model_copy(update={"source_version":"v2", "content":"solar updated evidence"}))
            # A retry of the same request replays its stored result even after the context changed;
            # a new key is analysed against the new context.
            replayed = await service.analyze(request)
            assert replayed.duplicate and replayed.analysis_id == result.analysis_id and len(server.calls) == previous + 1
            updated = await service.analyze(request.model_copy(update={"idempotency_key":"after-update"}))
            assert not updated.duplicate and updated.context_fingerprint != result.context_fingerprint
            previous = len(server.calls)
            for bad in (" ", "bad\x00text", "x"*201):
                with pytest.raises(ExecutionError) as failed:
                    await service.analyze(request.model_copy(update={"interaction_summary":bad}))
                assert failed.value.code == ErrorCode.ENGAGEMENT_INVALID_INPUT and len(server.calls) == previous
            assert await rows_json(database, ["ai_recommendation_runs", "ai_recommendation_results"]) == ""
            assert summary not in caplog.text and other_marker not in caplog.text and "Dữ liệu được cung cấp còn hạn chế." not in caplog.text
    finally:
        await database.close()
