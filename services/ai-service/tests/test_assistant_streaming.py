"""Streaming answers and the opening-answer cache: fakes only, no database or provider network."""
import json
from contextlib import asynccontextmanager
from uuid import uuid4
import httpx
import httpx2
from pydantic import SecretStr
from app.application.features.integration.handlers import AnswerCommandHandler
from usage_policy_helpers import PolicySettings as Settings
from app.main import create_app
from app.providers.openai_compatible import OpenAiCompatibleTransport
from app.schemas.execution import ContextCitation, ExecutionResult, Message
from app.services.assistant_cache import AssistantAnswerCache, CachedAnswer, normalized_question
from app.services.errors import ErrorCode, ExecutionError
from app.services.model_selector import SelectedModel
from service_tokens import ServiceTokens
SETTINGS = Settings(_env_file=None, AI_ENVIRONMENT='Test')
MESSAGES = (Message(role='system', content='Rules'), Message(role='user', content='Phí hội viên?'))

class Capacity:
    def configure(self, maximum):
        assert maximum > 0

    @asynccontextmanager
    async def hold(self):
        yield

def chat_selection(adapter='OPENAI_COMPATIBLE'):
    return SelectedModel(uuid4(), uuid4(), 'chat-model', 'http://localhost:11434/v1', 64)

def sse_lines(*events):
    return ''.join((f'data: {json.dumps(event)}\n\n' for event in events)) + 'data: [DONE]\n\n'

async def test_openai_compatible_streams_each_delta_without_accounting():
    seen, pieces = ([], [])

    def upstream(request):
        seen.append(json.loads(request.content))
        return httpx.Response(200, headers={'content-type': 'text/event-stream'}, text=sse_lines({'choices': [{'delta': {'role': 'assistant'}}]}, {'choices': [{'delta': {'content': 'Phí '}}]}, {'choices': [{'delta': {'content': '1.200.000 đ'}}]}, {'choices': []}))

    async def sink(piece):
        pieces.append(piece)
    completion = await OpenAiCompatibleTransport(SETTINGS, Capacity(), http_transport=httpx.MockTransport(upstream)).complete(chat_selection(), MESSAGES, on_delta=sink)
    assert pieces == ['Phí ', '1.200.000 đ']
    assert completion.content == 'Phí 1.200.000 đ'
    assert seen[0]['stream'] is True and 'stream_options' not in seen[0] and (seen[0]['max_tokens'] == 64)

async def test_openai_compatible_repeats_without_streaming_when_the_endpoint_refuses_it():
    calls = []

    def upstream(request):
        body = json.loads(request.content)
        calls.append(body.get('stream', False))
        if body.get('stream'):
            return httpx.Response(400, json={'error': 'stream_options unsupported'})
        return httpx.Response(200, json={'choices': [{'message': {'content': 'Trả lời'}}]})

    async def sink(piece):
        raise AssertionError('no text was streamed')
    completion = await OpenAiCompatibleTransport(SETTINGS, Capacity(), http_transport=httpx.MockTransport(upstream)).complete(chat_selection(), MESSAGES, on_delta=sink)
    assert calls == [True, False] and completion.content == 'Trả lời'

async def test_openai_compatible_stream_failure_after_text_is_not_silently_repeated():

    def upstream(request):
        return httpx.Response(200, headers={'content-type': 'text/event-stream'}, text='data: {"choices":[{"delta":{"content":"Một phần"}}]}\n\ndata: {broken\n\n')
    pieces = []

    async def sink(piece):
        pieces.append(piece)
    try:
        await OpenAiCompatibleTransport(SETTINGS, Capacity(), http_transport=httpx.MockTransport(upstream)).complete(chat_selection(), MESSAGES, on_delta=sink)
    except ExecutionError as failure:
        assert failure.code == ErrorCode.INVALID_RESPONSE
    else:
        raise AssertionError('malformed stream must fail')
    assert pieces == ['Một phần']

def test_opening_answer_cache_normalizes_questions_expires_and_evicts(monkeypatch):
    clock = [1000.0]
    monkeypatch.setattr('app.services.assistant_cache.time.monotonic', lambda: clock[0])
    monkeypatch.setattr(AssistantAnswerCache, '_entries', type(AssistantAnswerCache._entries)())
    settings = Settings(_env_file=None, AI_ENVIRONMENT='Test', AI_ASSISTANT_CACHE_SECONDS=60, AI_ASSISTANT_CACHE_MAX_ENTRIES=2)
    cache = AssistantAnswerCache(settings)
    answer = CachedAnswer('Phí 1.200.000 đ', (), 'ctx', 1)
    assert normalized_question('  Phí   hội viên\nBAO NHIÊU? ') == 'phí hội viên bao nhiêu?'
    cache.put('a', answer)
    assert cache.get('a') == answer and cache.get(None) is None
    clock[0] += 61
    assert cache.get('a') is None
    for key in ('x', 'y', 'z'):
        cache.put(key, answer)
    assert cache.get('x') is None and cache.get('z') == answer
    disabled = AssistantAnswerCache(Settings(_env_file=None, AI_ENVIRONMENT='Test', AI_ASSISTANT_CACHE_SECONDS=0))
    disabled.put('q', answer)
    assert not disabled.enabled and disabled.get('q') is None

def assistant_body():
    return {'tenant_id': str(uuid4()), 'user_message': 'Phí hội viên?', 'retrieval_query': 'Phí hội viên?', 'conversation_id': str(uuid4()), 'external_actor_id': 'actor-1'}

async def stream_events(tmp_path, monkeypatch, behaviour):

    async def handle(self, command, on_delta=None):
        return await behaviour(on_delta)
    monkeypatch.setattr(AnswerCommandHandler, '__init__', lambda self, database, settings: None)
    monkeypatch.setattr(AnswerCommandHandler, 'handle', handle)
    keys = ServiceTokens(tmp_path / 'public.pem')
    application = create_app(keys.settings('Development'))
    async with application.router.lifespan_context(application):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=application), base_url='http://test') as client:
            return await client.post('/internal/ai/assistant/answer/stream', json=assistant_body(), headers={'Authorization': 'Bearer ' + keys.token(), 'X-Correlation-Id': 'stream-test', 'Idempotency-Key': 'assistant:test'})

def parse(response):
    events = []
    for block in response.text.strip().split('\n\n'):
        lines = dict((line.split(': ', 1) for line in block.splitlines()))
        events.append((lines['event'], json.loads(lines['data'])))
    return events

async def test_stream_endpoint_sends_deltas_then_the_validated_answer(tmp_path, monkeypatch):
    citation = ContextCitation('ASSOCIATION_DOCUMENT', 'tenant', 'doc', 'Điều lệ', 'Phí...', 0.9, '1')

    async def behaviour(on_delta):
        await on_delta('Phí ')
        await on_delta('1.200.000 đ ')
        return ExecutionResult(uuid4(), 'SUCCEEDED', None, None, content='Phí 1.200.000 đ [1]', retrieved_chunk_count=1, history_message_count_used=0, citations=(citation,))
    response = await stream_events(tmp_path, monkeypatch, behaviour)
    assert response.status_code == 200 and response.headers['content-type'].startswith('text/event-stream')
    events = parse(response)
    assert [name for name, _ in events] == ['delta', 'delta', 'done']
    assert events[0][1] == {'text': 'Phí '}
    done = events[-1][1]
    assert done['content'] == 'Phí 1.200.000 đ [1]' and done['status'] == 'SUCCEEDED'
    assert done['citations'][0]['title'] == 'Điều lệ' and 'provider_id' not in done

async def test_stream_endpoint_reports_errors_before_text_as_http_and_after_text_as_event(tmp_path, monkeypatch):

    async def refused(on_delta):
        raise ExecutionError(ErrorCode.ASSISTANT_INVALID_INPUT)
    before = await stream_events(tmp_path, monkeypatch, refused)
    assert before.status_code == 400 and before.headers['content-type'].startswith('application/json')

    async def broken(on_delta):
        await on_delta('Một phần')
        raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
    after = await stream_events(tmp_path, monkeypatch, broken)
    assert after.status_code == 200
    assert parse(after) == [('delta', {'text': 'Một phần'}), ('error', {'code': ErrorCode.ASSISTANT_INVALID_RESPONSE.value})]

async def test_stream_endpoint_answers_a_cache_hit_with_only_the_final_event(tmp_path, monkeypatch):

    async def cached(on_delta):
        return ExecutionResult(uuid4(), 'SUCCEEDED', None, None, content='Từ cache', retrieved_chunk_count=1, history_message_count_used=0)
    events = parse(await stream_events(tmp_path, monkeypatch, cached))
    assert [name for name, _ in events] == ['done'] and events[0][1]['content'] == 'Từ cache'
