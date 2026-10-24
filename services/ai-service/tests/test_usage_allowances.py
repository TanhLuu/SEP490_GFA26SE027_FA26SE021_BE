"""Current usage contract: no provider billing metadata and no deployment policy fallbacks."""
from contextlib import asynccontextmanager
from datetime import datetime, timezone
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest
from pydantic import ValidationError
from sqlalchemy.dialects import postgresql

from app.core.config import Settings
from app.providers.base import ProviderCompletion
from app.providers.capacity import ProviderCapacity
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.schemas.entitlement import PackageUsageLimits
from app.schemas.usage_policy import UsageConfiguration
from app.services.errors import ErrorCode, ExecutionError
from app.services.matching_rate import admit
from app.services.package_policy import usage_limits
from app.services.usage_meter import month_window, require_analysis_capacity
from app.services.usage_policy import configuration, effective_settings, validate_models
from usage_policy_helpers import policy


def test_policy_requires_all_db_fields_and_has_no_deployment_fallback():
    with pytest.raises(ValidationError):
        UsageConfiguration()
    with pytest.raises(ExecutionError) as error:
        configuration(None)
    assert error.value.code == ErrorCode.POLICY_NOT_CONFIGURED
    assert not hasattr(Settings(_env_file=None), 'assistant_max_input_chars')


def test_analysis_allowance_is_required_zero_disables_and_negative_is_invalid():
    assert PackageUsageLimits(analyses_per_month=0).analyses_per_month == 0
    for value in ({}, {'analyses_per_month': None}, {'analyses_per_month': -1}, {'analyses_per_month': True}):
        with pytest.raises(ValidationError):
            PackageUsageLimits.model_validate(value)
    with pytest.raises(ExecutionError):
        usage_limits(SimpleNamespace(ai_usage_limits=None))


@pytest.mark.parametrize('instant,start,end', [
    ('2026-10-31T16:59:59+00:00','2026-09-30T17:00:00+00:00','2026-10-31T17:00:00+00:00'),
    ('2026-10-31T17:00:00+00:00','2026-10-31T17:00:00+00:00','2026-11-30T17:00:00+00:00'),
    ('2026-12-31T17:00:00+00:00','2026-12-31T17:00:00+00:00','2027-01-31T17:00:00+00:00'),
])
def test_month_boundary_is_vietnam_calendar(instant,start,end):
    assert month_window(datetime.fromisoformat(instant)) == (datetime.fromisoformat(start),datetime.fromisoformat(end))


@pytest.mark.parametrize('used,running,limit,code', [(0,0,0,ErrorCode.ANALYSIS_LIMIT_REACHED),
    (1,0,2,None),(1,1,2,ErrorCode.BUSY),(2,0,2,ErrorCode.ANALYSIS_LIMIT_REACHED)])
async def test_atomic_admission_only_charges_success_and_reports_busy_for_pending(used,running,limit,code):
    statements=[];counts=iter((used,running))
    async def scalar(statement):
        statements.append(str(statement.compile(dialect=postgresql.dialect(),compile_kwargs={'literal_binds':True})))
        return next(counts)
    session=SimpleNamespace(scalar=scalar)
    projection=SimpleNamespace(ai_usage_limits={'analyses_per_month':limit})
    if code is None:
        await require_analysis_capacity(session,uuid4(),projection)
    else:
        with pytest.raises(ExecutionError) as error:
            await require_analysis_capacity(session,uuid4(),projection)
        assert error.value.code == code
    assert all(value in statements[0] for value in ('SUCCEEDED','PROVIDER','tenant_id'))
    assert "'FAILED'" not in ''.join(statements) and "'CACHE'" not in ''.join(statements)
    if len(statements)>1:assert 'RUNNING' in statements[1] and 'PENDING' in statements[1]


async def test_model_gate_rejects_overload_and_releases_on_cancellation():
    gate=ProviderCapacity()
    gate.configure(1)
    async with gate.hold():
        with pytest.raises(ExecutionError) as error:
            async with gate.hold():
                pytest.fail('Overload must not reach provider')
        assert error.value.code == ErrorCode.BUSY
    with pytest.raises(RuntimeError):
        async with gate.hold():
            raise RuntimeError('simulated cancellation cleanup')
    async with gate.hold():
        assert gate._active == 1


async def test_matching_rate_binds_company_and_tenant_before_recording(monkeypatch):
    monkeypatch.setattr('app.services.matching_rate.lock_tenant',AsyncMock())
    monkeypatch.setattr('app.services.matching_rate.require_entitlement',AsyncMock())
    rows=[]
    session=SimpleNamespace(scalar=AsyncMock(return_value=1),add=rows.append)
    @asynccontextmanager
    async def begin(): yield session
    database=SimpleNamespace(sessions=SimpleNamespace(begin=begin))
    tenant,company=uuid4(),uuid4()
    with pytest.raises(ExecutionError) as error:
        await admit(database,tenant,company,1)
    assert error.value.code == ErrorCode.RATE_LIMITED and not rows
    sql=str(session.scalar.call_args.args[0].compile(dialect=postgresql.dialect(),compile_kwargs={'literal_binds':True}))
    assert str(tenant) in sql and str(company) in sql
    session.scalar=AsyncMock(return_value=0)
    await admit(database,tenant,company,1)
    assert rows[0].tenant_id == tenant and rows[0].request_fingerprint == str(company)


def test_provider_result_has_no_accounting_fields_and_ignores_upstream_usage():
    result=OpenAiCompatibleTransport.parse_response(b'{"choices":[{"message":{"content":"Xin chao"},"finish_reason":"stop"}],"usage":"invalid"}')
    assert result.content == 'Xin chao'
    assert set(ProviderCompletion.__dataclass_fields__) == {'content','finish_reason'}


async def test_policy_is_validated_against_enabled_model_capabilities():
    model=SimpleNamespace(max_output_tokens=2000,context_window=16000)
    session=SimpleNamespace(scalars=AsyncMock(return_value=SimpleNamespace(all=lambda:[model])))
    await validate_models(session,policy())
    model.max_output_tokens=100
    from app.api.dependencies.service_auth import BoundaryError
    with pytest.raises(BoundaryError) as error:
        await validate_models(session,policy())
    assert error.value.code == 'AI_USAGE_POLICY_OUTPUT_EXCEEDS_MODEL'


async def test_question_too_long_is_rejected_before_any_orchestration():
    from app.services.grounded_assistant import GroundedAssistantService
    from app.schemas.advisory import AssistantRequest
    service=GroundedAssistantService(None,SimpleNamespace(assistant_max_input_chars=3))
    request=AssistantRequest(tenant_id=uuid4(),correlation_id='length-test',user_message='abcd',retrieval_query='abcd')
    with pytest.raises(ExecutionError) as error:
        await service._answer(request)
    assert error.value.code == ErrorCode.QUESTION_TOO_LONG and error.value.max_question_chars == 3

def test_context_window_trims_old_pairs_then_low_ranked_passages_and_never_the_question():
    from app.schemas.execution import Message
    from app.services.prompt_window import fit_messages
    selection=SimpleNamespace(model_kind='CHAT',context_window=240,max_output_tokens=40)
    question='Giá của chương trình này?'
    passages='Tài liệu tham khảo:\n'+ '\n'.join(['{"content":"'+'A'*70+'"}','{"content":"'+'B'*70+'"}'])
    rows=(Message(role='system',content='Chỉ dùng dữ liệu thật.'),
        Message(role='user',content='Lịch sử cũ '*10),Message(role='assistant',content='Trả lời cũ '*10),
        Message(role='user',content=passages),Message(role='user',content=question))
    fitted=fit_messages(rows,selection)
    text=''.join(r.content for r in fitted)
    assert fitted[-1].content==question and fitted[0]==rows[0]
    assert 'Lịch sử cũ' not in text and 'B'*70 not in text and 'A'*70 in text


def test_package_prices_and_benefits_are_rendered_from_typed_tool_data():
    from app.schemas.assistant_account import AssistantAccountContext,AssistantPackageOffer,AssistantPackageBenefit
    from app.services.assistant_account import account_response
    context=AssistantAccountContext(tenant_id=uuid4(),external_actor_id='actor',company_id=uuid4(),
        observed_at=datetime.now(timezone.utc),membership_status='ACTIVE',package_name='Gói hiện tại',
        packages=(AssistantPackageOffer(name='Gói A',price='123456.50',billing_cycle='MONTHLY',
            benefits=(AssistantPackageBenefit(code='AI_ASSISTANT_QUESTION',name='Hỏi AI',unit='lượt/tháng',included=True,limit=8),)),))
    text,missing=account_response(context,'COMPARE_PACKAGES')
    assert not missing and '123.456,5 đồng/tháng' in text and '8 lượt/tháng' in text and 'Gói hiện tại' in text


async def test_global_model_capacity_is_shared_between_independent_workers():
    held=set()
    class Connection:
        def __init__(self):self.owned=set()
        async def scalar(self,query,values):
            assert 'pg_try_advisory_lock' in str(query)
            slot=values['slot']
            if slot in held:return False
            held.add(slot);self.owned.add(slot);return True
        async def commit(self):pass
        async def close(self):held.difference_update(self.owned)
    class Engine:
        async def connect(self):return Connection()
    database=SimpleNamespace(conversation_locks=Engine())
    a,b=ProviderCapacity(database=database),ProviderCapacity(database=database)
    a.configure(1);b.configure(1)
    async with a.hold():
        with pytest.raises(ExecutionError) as failure:
            async with b.hold():pytest.fail('Second worker must not call model')
        assert failure.value.code==ErrorCode.BUSY
    async with b.hold():assert held=={0}
    assert not held


async def test_two_concurrent_explanations_for_unchanged_data_share_one_generation(monkeypatch):
    import asyncio
    from app.services.engagement_analysis import EngagementAnalysisService
    from app.schemas.advisory import EngagementRequest
    from usage_policy_helpers import PolicySettings
    settings=PolicySettings(_env_file=None)
    monkeypatch.setattr('app.services.usage_policy.effective_settings',AsyncMock(return_value=settings))
    locks={};generated=[];cached=[]
    @asynccontextmanager
    async def serialized(self,key,**kwargs):
        async with locks.setdefault(key,asyncio.Lock()):yield
    monkeypatch.setattr('app.services.conversations.ConversationService.serialized',serialized)
    async def analyze(self,request):
        if not cached:
            generated.append(request.tenant_id)
            await asyncio.sleep(0)
            cached.append('Đã phân tích dữ liệu không đổi')
        return cached[0]
    monkeypatch.setattr(EngagementAnalysisService,'_analyze',analyze)
    body=EngagementRequest(tenant_id=uuid4(),correlation_id='parallel',subject_type='MEMBERSHIP',
        external_subject_id='company',subject_version='same',interaction_summary='same data',retrieval_query='data')
    service=EngagementAnalysisService(SimpleNamespace(),SimpleNamespace(execution=SimpleNamespace()),settings)
    results=await asyncio.gather(service.analyze(body),service.analyze(body.model_copy(update={'idempotency_key':'different'})))
    assert results[0]==results[1] and generated==[body.tenant_id]


def test_main_migration_chain_has_one_head_after_registry_cleanup():
    from pathlib import Path
    from alembic.config import Config
    from alembic.script import ScriptDirectory
    config=Config()
    config.set_main_option('script_location',str(Path(__file__).parents[1]/'app/migrations'))
    assert ScriptDirectory.from_config(config).get_heads() == ['e8a4c2b6d110']
