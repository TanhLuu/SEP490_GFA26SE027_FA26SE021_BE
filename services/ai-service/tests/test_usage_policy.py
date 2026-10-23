from usage_policy_helpers import policy
from contextlib import asynccontextmanager
from dataclasses import replace
from types import SimpleNamespace
from uuid import uuid4
import json
import pytest
import httpx
from pydantic import ValidationError
from usage_policy_helpers import PolicySettings as Settings
from app.providers.base import ProviderCompletion
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.schemas.execution import ExecutionRequest, Message
from app.schemas.usage_policy import UsageConfiguration, UsagePolicyChange
from app.services.usage_policy import apply_configuration, effective_settings, function_output_limit
from app.services.assistant_evidence import independent_question, output_token_limit, followup_query
from app.services.execution_service import ExecutionService
from app.services.model_selector import SelectedModel
from app.services.errors import ExecutionError, ErrorCode

def test_policy_rejects_unsafe_values():
    changes_to_reject = [{'max_failovers': -1}, {'cache_seconds': 0},  {'chat_output_tokens': True}, {'answer_style': 'OTHER'}, {'chat_output_tokens': 1024, 'summary_output_tokens': 512}, {'unknown': 1}]
    for changes in changes_to_reject:
        with pytest.raises(ValidationError):
            policy(**changes)

def test_changes_require_identity_and_exactly_one_action():
    for change in [dict(configuration=None, restore_version=None), dict(configuration=policy(), restore_version=1), dict(request_id=uuid4().__class__(int=0), configuration=policy())]:
        with pytest.raises(ValidationError):
            UsagePolicyChange(**dict(request_id=uuid4(), actor_account_id=uuid4(), expected_version=0) | change)

@pytest.mark.parametrize('question,safe', [('Hội phí năm 2026 là bao nhiêu?', True), ('Phí sự kiện thường niên?', True), ('Còn gia hạn?', False), ('Gói kia thì sao?', False), ('Hạn nộp?', False), ('Tôi đã thanh toán chưa?', False), ('Công ty tôi còn bao nhiêu token?', False), ('Hồ sơ của 0123456789?', False), ('Email user@example.com đã đăng ký chưa?', False)])
def test_shared_answers_never_include_personal_or_followup_queries(question, safe):
    assert independent_question(question) is safe

def test_style_and_function_caps_are_bounded_without_extra_generation():
    settings = apply_configuration(Settings(_env_file=None), policy(answer_style='CONCISE'), 7)
    assert output_token_limit('Hội phí năm 2026?', settings) == 576
    assert output_token_limit('Phân tích chi tiết quy chế', settings) == 960
    assert function_output_limit('recommendation.explanation', 1000, settings) == 512
    assert function_output_limit('embedding.generate', None, settings) is None
    assert settings.usage_policy_version == 7

async def test_snapshot_is_pinned_for_a_logical_request():
    settings = apply_configuration(Settings(_env_file=None), policy(), 4)
    assert await effective_settings(SimpleNamespace(sessions=None), settings) is settings

def test_switching_topic_omits_prior_question_but_followups_keep_it():
    history = [SimpleNamespace(role='USER', content='Hội phí năm 2026 là bao nhiêu?')]
    assert followup_query('Phí sự kiện thường niên?', history) == 'Phí sự kiện thường niên?'
    assert 'Hội phí năm 2026' in followup_query('Còn gia hạn?', history)

@pytest.mark.parametrize('stream', [False, True])
async def test_openai_length_signal_marks_truncation_even_for_streaming(stream):
    body = {'choices': [{'message': {'content': 'Đang viết dở'}, 'finish_reason': 'length'}]}
    if not stream:
        result = OpenAiCompatibleTransport.parse_response(json.dumps(body).encode())
    else:

        class Capacity:
            def configure(self, maximum):
                assert maximum > 0

            @asynccontextmanager
            async def hold(self):
                yield

        def upstream(request):
            text = '\n\n'.join(('data: ' + json.dumps(item) for item in [{'choices': [{'delta': {'content': 'Đang viết dở'}}]}, {'choices': [{'delta': {}, 'finish_reason': 'length'}]}])) + '\n\ndata: [DONE]\n\n'
            return httpx.Response(200, text=text)

        async def delta(piece):
            pass
        selected = SelectedModel(uuid4(), uuid4(), 'test', 'http://localhost', 20)
        result = await OpenAiCompatibleTransport(Settings(_env_file=None), Capacity(), http_transport=httpx.MockTransport(upstream)).complete(selected, (Message(role='user', content='Xin chào'),), on_delta=delta)
    assert result.content == 'Đang viết dở' and result.finish_reason == 'length'

@pytest.mark.parametrize('status', [401, 403])
async def test_provider_authorization_rejection_does_not_trigger_failover(status):

    def upstream(request):
        return httpx.Response(status, json={'error': 'untrusted'})
    transport = OpenAiCompatibleTransport(Settings(_env_file=None), http_transport=httpx.MockTransport(upstream))
    selected = SelectedModel(uuid4(), uuid4(), 'test', 'http://localhost', 128)
    with pytest.raises(ExecutionError) as error:
        await transport.complete(selected, (Message(role='user', content='test'),))
    assert not error.value.provider_retryable

@pytest.mark.parametrize('failovers', [0, 1, 2])
async def test_failover_limit_does_not_retry_truncated_output(monkeypatch, failovers):
    settings = apply_configuration(Settings(_env_file=None), policy(max_failovers=failovers), 2)
    identity = uuid4()
    calls = []
    finished = []

    @asynccontextmanager
    async def sessions():
        yield object()

    async def entitled(*args):
        return SimpleNamespace(ai_models=[{}], ai_usage_limits={'analyses_per_month':100})
    monkeypatch.setattr('app.services.execution_service.require_entitlement', entitled)

    class Selector:

        async def select(self, request, **kwargs):
            index = len(kwargs.get('excluded') or ())
            return SelectedModel(uuid4(), uuid4(), str(index), 'http://localhost', 50, 'local', str(index))

    class Transport:

        async def complete(self, selection, *args, **kwargs):
            assert selection.temperature == 0
            calls.append(selection.model_code)
            raise ExecutionError(ErrorCode.TIMEOUT)

    class Service(ExecutionService):

        async def _claim(self, *args, **kwargs):
            return identity

        async def _advance_attempt(self, *args, **kwargs):
            return 50

        async def _finish(self, *args, **kwargs):
            finished.append((args, kwargs))
    service = Service(SimpleNamespace(sessions=sessions), Selector(), Transport(), settings)
    request = ExecutionRequest(tenant_id=uuid4(), capability='assistant.grounded', correlation_id='policy', messages=(Message(role='user', content='Hội phí'),))
    with pytest.raises(ExecutionError):
        await service.execute(request)
    assert len(calls) == 1 + failovers and len(finished) == 1

    class Truncated:

        async def complete(self, *args, **kwargs):
            return ProviderCompletion('Đang dở', finish_reason='length')
    service.transport = Truncated()
    finished.clear()
    with pytest.raises(ExecutionError) as error:
        await service.execute(request)
    assert error.value.code == ErrorCode.OUTPUT_TRUNCATED
