from contextlib import asynccontextmanager
from dataclasses import replace
from types import SimpleNamespace
from uuid import uuid4
import json
import pytest
import httpx
from pydantic import ValidationError

from app.core.config import Settings
from app.providers.base import ProviderCompletion
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.schemas.execution import ExecutionRequest, Message
from app.schemas.usage_policy import UsageConfiguration, UsagePolicyChange
from app.services.usage_policy import apply_configuration, effective_settings, function_output_limit
from app.services.assistant_evidence import independent_question, output_token_limit, followup_query
from app.services.execution_service import ExecutionService
from app.services.model_selector import SelectedModel
from app.services.errors import ExecutionError, ErrorCode
from app.services.token_budget import TokenBudget
from app.services.token_estimation import estimate, fallback_estimate


def test_policy_rejects_unsafe_values():
    changes_to_reject = [
        {'max_failovers': 3}, {'cache_seconds': 0}, {'cache_seconds': 2592001},
        {'chat_output_tokens': True}, {'answer_style': 'OTHER'},
        {'chat_output_tokens': 1024, 'summary_output_tokens': 512}, {'unknown': 1},
    ]
    for changes in changes_to_reject:
        with pytest.raises(ValidationError):
            UsageConfiguration(**changes)


def test_changes_require_identity_and_exactly_one_action():
    for change in [dict(configuration=None,restore_version=None), dict(configuration=UsageConfiguration(),restore_version=1),
        dict(request_id=uuid4().__class__(int=0),configuration=UsageConfiguration())]:
        with pytest.raises(ValidationError):
            UsagePolicyChange(**(dict(request_id=uuid4(),actor_account_id=uuid4(),expected_version=0) | change))


@pytest.mark.parametrize('question,safe', [('Hội phí năm 2026 là bao nhiêu?',True), ('Phí sự kiện thường niên?',True),
    ('Còn gia hạn?',False), ('Gói kia thì sao?',False), ('Hạn nộp?',False), ('Tôi đã thanh toán chưa?',False),
    ('Công ty tôi còn bao nhiêu token?',False), ('Hồ sơ của 0123456789?',False), ('Email user@example.com đã đăng ký chưa?',False)])
def test_shared_answers_never_include_personal_or_followup_queries(question,safe):
    assert independent_question(question) is safe


def test_style_and_function_caps_are_bounded_without_extra_generation():
    settings = apply_configuration(Settings(_env_file=None), UsageConfiguration(answer_style='CONCISE'), 7)
    assert output_token_limit('Hội phí năm 2026?', settings) == 576
    assert output_token_limit('Phân tích chi tiết quy chế', settings) == 960
    assert function_output_limit('recommendation.explanation', 1000, settings) == 512
    assert function_output_limit('embedding.generate', None, settings) is None
    assert settings.usage_policy_version == 7


async def test_snapshot_is_pinned_for_a_logical_request():
    settings = apply_configuration(Settings(_env_file=None), UsageConfiguration(), 4)
    assert await effective_settings(SimpleNamespace(sessions=None), settings) is settings


def test_deployment_tokenizer_is_model_specific_and_missing_files_fall_back(tmp_path):
    from tokenizers import Tokenizer, models, pre_tokenizers
    tokenizer = Tokenizer(models.WordLevel({'[UNK]':0,'Phí':1,'hội':2,'viên':3},unk_token='[UNK]'))
    tokenizer.pre_tokenizer = pre_tokenizers.Whitespace()
    path = tmp_path/'tokenizer.json';tokenizer.save(str(path))
    settings = Settings(_env_file=None,AI_TOKENIZER_FILES_JSON=json.dumps({'synthetic':str(path),'broken':str(tmp_path/'missing.json')}))
    messages=(Message(role='user',content='Phí hội viên'),)
    amount,method=estimate(messages,settings,'synthetic')
    assert amount==14 and method=='MODEL_TOKENIZER_WITH_FRAMING_ESTIMATE'
    assert estimate(messages,settings,'other')==(fallback_estimate(messages),'UTF8_ESTIMATE')
    assert estimate(messages,settings,'broken')==(fallback_estimate(messages),'UTF8_ESTIMATE')


def test_switching_topic_omits_prior_question_but_followups_keep_it():
    history=[SimpleNamespace(role='USER',content='Hội phí năm 2026 là bao nhiêu?')]
    assert followup_query('Phí sự kiện thường niên?',history)=='Phí sự kiện thường niên?'
    assert 'Hội phí năm 2026' in followup_query('Còn gia hạn?',history)


@pytest.mark.parametrize('available',[10,9])
async def test_embedding_reserves_no_output_but_still_requires_input_budget(monkeypatch,available):
    async def lock(*args): pass
    async def policy(*args):
        return SimpleNamespace(max_output_tokens=4096,daily_total_token_budget=available,monthly_total_token_budget=available)
    monkeypatch.setattr('app.services.token_budget.lock_tenant',lock)
    monkeypatch.setattr('app.services.token_budget.current_policy',policy)
    periods=[SimpleNamespace(used_tokens=0,reserved_tokens=0,id=uuid4()) for _ in range(2)]
    added=[]
    class Session:
        async def scalar(self,query): return periods.pop(0)
        def add(self,row): added.append(row)
        async def flush(self): pass
    request=ExecutionRequest(tenant_id=uuid4(),capability='embedding.generate',correlation_id='test',messages=(Message(role='user',content='123456789'),))
    budget=TokenBudget(None,Settings(_env_file=None))
    if available==10:
        assert await budget.reserve(Session(),uuid4(),request,4096)==0
        assert added[0].reserved_output_tokens==0 and added[0].reserved_total_tokens==10
    else:
        with pytest.raises(ExecutionError) as error: await budget.reserve(Session(),uuid4(),request,4096)
        assert error.value.code==ErrorCode.TOKEN_BUDGET_EXCEEDED and not added


@pytest.mark.parametrize('stream', [False,True])
async def test_openai_length_signal_preserves_actual_usage_even_for_streaming(stream):
    body = {'choices':[{'message':{'content':'Đang viết dở'},'finish_reason':'length'}],
        'usage':{'prompt_tokens':10,'completion_tokens':20,'total_tokens':30}}
    if not stream:
        result = OpenAiCompatibleTransport.parse_response(json.dumps(body).encode())
    else:
        class Capacity:
            @asynccontextmanager
            async def hold(self): yield
        def upstream(request):
            text = '\n\n'.join('data: '+json.dumps(item) for item in [
                {'choices':[{'delta':{'content':'Đang viết dở'}}]},
                {'choices':[{'delta':{},'finish_reason':'length'}]}, {'choices':[],'usage':body['usage']}])+'\n\ndata: [DONE]\n\n'
            return httpx.Response(200,text=text)
        async def delta(piece): pass
        selected = SelectedModel(uuid4(),uuid4(),'test','http://localhost',None,20)
        result = await OpenAiCompatibleTransport(Settings(_env_file=None),Capacity(),http_transport=httpx.MockTransport(upstream)).complete(
            selected,(Message(role='user',content='Xin chào'),),None,on_delta=delta)
    assert result.finish_reason == 'length' and result.total_tokens == 30


@pytest.mark.parametrize('status',[401,403])
async def test_provider_authorization_rejection_does_not_trigger_failover(status):
    def upstream(request): return httpx.Response(status,json={'error':'untrusted'})
    transport=OpenAiCompatibleTransport(Settings(_env_file=None),http_transport=httpx.MockTransport(upstream))
    selected=SelectedModel(uuid4(),uuid4(),'test','http://localhost',None,128)
    with pytest.raises(ExecutionError) as error:
        await transport.complete(selected,(Message(role='user',content='test'),),None)
    assert not error.value.provider_retryable and not error.value.usage_uncertain


@pytest.mark.parametrize('failovers', [0,1,2])
async def test_failover_limit_and_truncated_output_are_accounted_without_retry(monkeypatch,failovers):
    settings = apply_configuration(Settings(_env_file=None),UsageConfiguration(max_failovers=failovers),2)
    identity=uuid4(); calls=[]; finished=[]
    @asynccontextmanager
    async def sessions(): yield object()
    async def entitled(*args): return SimpleNamespace(ai_models=[{}],ai_token_policy={})
    monkeypatch.setattr('app.services.execution_service.require_entitlement',entitled)
    class Selector:
        async def select(self,request,**kwargs):
            index=len(kwargs.get('excluded') or ())
            return SelectedModel(uuid4(),uuid4(),str(index),'http://localhost',None,50,'local',str(index))
    class Transport:
        async def complete(self,selection,*args,**kwargs):
            assert selection.temperature == 0  # including every failover attempt
            calls.append(selection.model_code)
            raise ExecutionError(ErrorCode.TIMEOUT)
    class Service(ExecutionService):
        async def _claim(self,*args,**kwargs): return identity,50
        async def _advance_attempt(self,*args,**kwargs): return 50
        async def _finish(self,*args,**kwargs): finished.append((args,kwargs))
    service=Service(SimpleNamespace(sessions=sessions),Selector(),Transport(),SimpleNamespace(resolve=lambda _:None),settings)
    request=ExecutionRequest(tenant_id=uuid4(),capability='assistant.grounded',correlation_id='policy',messages=(Message(role='user',content='Hội phí'),))
    with pytest.raises(ExecutionError): await service.execute(request)
    assert len(calls)==1+failovers and len(finished)==1
    class Truncated:
        async def complete(self,*args,**kwargs):
            return ProviderCompletion('Đang dở',10,20,30,finish_reason='length')
    service.transport=Truncated(); finished.clear()
    with pytest.raises(ExecutionError) as error: await service.execute(request)
    assert error.value.code==ErrorCode.OUTPUT_TRUNCATED
    assert finished[0][0][1]=='FAILED' and finished[0][1]['completion'].total_tokens==30
