"""Bounded repair must not bypass token admission, publication, or accounting."""
import asyncio
from contextlib import asynccontextmanager
from types import SimpleNamespace as Row
from uuid import uuid4
import pytest
from app.core.config import Settings
from app.schemas.execution import ExecutionRequest, Message
from app.providers.base import ProviderCompletion
from app.services.assistant_turn import JsonTextValidator
from app.services.output_validation import AssistantOutputValidator
from app.services.execution_service import ExecutionService, completed_usage
from app.services.model_selector import SelectedModel
from app.services.errors import ErrorCode, ExecutionError
from usage_policy_helpers import deployment_policy


def setup(monkeypatch, outputs, *, deny_second=False):
    monkeypatch.setattr('app.services.usage_policy.effective_settings', deployment_policy)
    async def entitled(session, tenant):
        return Row(ai_models=[{'provider_code': 'local', 'model_code': 'chat'}], ai_token_policy={'max_output_tokens': 256})
    monkeypatch.setattr('app.services.execution_service.require_entitlement', entitled)
    @asynccontextmanager
    async def sessions(): yield object()
    selected = SelectedModel(uuid4(), uuid4(), 'model', 'http://localhost', None, 128, 'local', 'chat')
    class Selector:
        async def select(self, *args, **kwargs): return selected
    class Transport:
        def __init__(self): self.calls = []
        async def complete(self, selection, messages, secret, **kwargs):
            self.calls.append(messages)
            value = outputs.pop(0)
            if isinstance(value, BaseException): raise value
            return value
    class Service(ExecutionService):
        def __init__(self):
            self.identity, self.finished, self.advances = uuid4(), [], []
            super().__init__(Row(sessions=sessions), Selector(), Transport(), Row(resolve=lambda s: None), Settings(_env_file=None))
        async def _claim(self, *args, **kwargs): return self.identity, 128
        async def _advance_attempt(self, identity, request, selection, **kwargs):
            self.advances.append(request)
            if deny_second: raise ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED)
            return 128
        async def _finish(self, identity, status, error=None, completion=None, success_writer=None, **kwargs):
            self.finished.append(Row(status=status, error=error, completion=completion, **kwargs))
            if success_writer: await success_writer(None, identity, completion.content)
    return Service()


def request():
    return ExecutionRequest(tenant_id=uuid4(), capability='assistant.grounded', correlation_id='repair',
        idempotency_key='one-final', messages=(Message(role='system', content='Trusted task'), Message(role='user', content='Chào bạn')))


def completion(text, *, finish='stop', total=12):
    return ProviderCompletion(text, input_tokens=5, output_tokens=7, total_tokens=total, finish_reason=finish)


def validator(): return JsonTextValidator(AssistantOutputValidator(1000))


@pytest.mark.parametrize('capability,expected',[
    ('assistant.understanding',0),('assistant.intent',0),('assistant.grounded',.6)])
async def test_routing_temperature_stays_stable_without_overriding_sa_prose_style(monkeypatch,capability,expected):
    service=setup(monkeypatch,[])
    service.settings=service.settings.model_copy(update={'assistant_temperature':.6})
    async def complete(selected,*args,**kwargs):
        assert selected.temperature==expected
        return completion('Nội dung được kiểm thử.')
    service.transport.complete=complete
    result=await service.execute(request().model_copy(update={'capability':capability}))
    assert result.total_tokens==12


async def test_one_repair_accounts_both_generations_and_persists_only_valid_final(monkeypatch):
    raw = 'private-invalid-output 你好'
    service = setup(monkeypatch, [completion(raw), completion('{"text":"Chào bạn! Bạn cần hỗ trợ gì?"}')])
    saved = []
    async def persist(session, identity, content): saved.append(content)
    result = await service.execute(request(), validator=validator(), success_writer=persist, repair_invalid_output=True)
    assert result.total_tokens == 24 and result.input_tokens == 10 and result.output_tokens == 14
    assert saved == [result.content] and len(service.advances) == 1 and len(service.transport.calls) == 2
    assert raw not in '\n'.join(m.content for m in service.transport.calls[1])
    assert len(service.finished) == 1 and service.finished[0].status == 'SUCCEEDED'


async def test_bad_second_output_stops_without_fabricated_answer(monkeypatch):
    service = setup(monkeypatch, [completion('invalid'), completion('{"text":"你好"}')])
    with pytest.raises(ExecutionError) as error:
        await service.execute(request(), validator=validator(), repair_invalid_output=True)
    assert error.value.code == ErrorCode.ASSISTANT_INVALID_RESPONSE
    assert len(service.transport.calls) == 2 and service.finished[0].status == 'FAILED'
    assert service.finished[0].completion.total_tokens == 24


async def test_repair_requires_a_new_budget_reservation_before_second_call(monkeypatch):
    service = setup(monkeypatch, [completion('invalid')], deny_second=True)
    with pytest.raises(ExecutionError) as error:
        await service.execute(request(), validator=validator(), repair_invalid_output=True)
    assert error.value.code == ErrorCode.TOKEN_BUDGET_EXCEEDED
    assert len(service.transport.calls) == 1 and service.finished[0].completion.total_tokens == 12


@pytest.mark.parametrize('outcome', [completion('{"text":"Chào bạn!"}', finish='length'),
    ExecutionError(ErrorCode.REJECTED, usage_uncertain=False),
    ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED, usage_uncertain=False)])
async def test_truncation_rejection_and_quota_are_never_repaired(monkeypatch, outcome):
    service = setup(monkeypatch, [outcome])
    with pytest.raises(ExecutionError):
        await service.execute(request(), validator=validator(), repair_invalid_output=True)
    assert len(service.transport.calls) == 1 and not service.advances


async def test_repair_timeout_accounts_completed_first_attempt_and_reserves_unknown_second(monkeypatch):
    service = setup(monkeypatch, [completion('invalid'), ExecutionError(ErrorCode.TIMEOUT)])
    with pytest.raises(ExecutionError):
        await service.execute(request(), validator=validator(), repair_invalid_output=True)
    finished = service.finished[0]
    assert finished.completion.total_tokens == 12 and finished.uncertain_tokens > 0
    assert len(service.transport.calls) == 2


async def test_repair_cancel_does_not_lose_first_usage_or_persist_final(monkeypatch):
    service = setup(monkeypatch, [completion('invalid'), asyncio.CancelledError()])
    with pytest.raises(asyncio.CancelledError):
        await service.execute(request(), validator=validator(), repair_invalid_output=True)
    assert service.finished[0].status == 'CANCELLED' and service.finished[0].completion.total_tokens == 12
    assert service.finished[0].uncertain_tokens > 0


async def test_default_callers_are_not_silently_retried(monkeypatch):
    service = setup(monkeypatch, [completion('invalid')])
    with pytest.raises(ExecutionError): await service.execute(request(), validator=validator())
    assert len(service.transport.calls) == 1 and not service.advances


def test_missing_usage_is_conservative_not_zero():
    assert completed_usage(completion('a'), ProviderCompletion('b')).total_tokens is None
