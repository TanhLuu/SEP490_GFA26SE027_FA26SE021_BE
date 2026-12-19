"""Opt-in concurrent RAG measurement; isolated DB, real local Ollama, no production accounts."""
import asyncio
import json
import os
import time
from pathlib import Path

import pytest
from sqlalchemy import update

from app.models import AiProvider
from tests.integration.test_assistant_live import MODEL, POLICY, live_host  # noqa: F401

pytestmark = [pytest.mark.integration, pytest.mark.skipif(
    not MODEL or os.environ.get('BIZCONNECT_LIVE_LOAD') != '1', reason='Opt-in concurrent Ollama measurement')]

QUESTIONS = (
    ('Muốn vào hội cần chuẩn bị gì?', ('đăng ký doanh nghiệp', 'đơn gia nhập')),
    ('Hội phí gia nhập lần đầu là bao nhiêu?', ('2.000.000',)),
    ('Ai phụ trách chương trình Cầu nối xanh?', ('Nguyễn Thị Lan',)),
    ('Ai là trưởng ban tài chính?', ('Trần Văn Minh',)),
    ('Hiệp hội của chúng ta làm về gì?', ('kết nối doanh nghiệp',)),
    ('Tóm tắt nội dung chính của tài liệu giúp tôi.', ('gia nhập', 'gia hạn')),
)


@pytest.mark.parametrize('users', [10, 25, 50])
async def test_concurrent_document_questions(live_host, users):  # noqa: F811 - imported pytest fixture
    forward = live_host.models.handle
    provider_calls = 0

    async def counted(request):
        nonlocal provider_calls
        provider_calls += 1
        return await forward(request)

    live_host.models.handle = counted
    tenant = await live_host.tenant()
    document = await live_host.document(tenant, POLICY, title='Quy định hội viên Hòa Bình')
    # Match the real local Ollama instance, not a fictitious server with more GPU slots.
    slots = int(os.environ.get('BIZCONNECT_LIVE_SLOTS', '1'))
    assert 1 <= slots <= 16
    async with live_host.database.sessions.begin() as session:
        await session.execute(update(AiProvider).values(max_concurrency=slots))
    conversations = []
    for index in range(users):
        actor = f'load-business-{index}'
        created = await live_host.client.post('/internal/ai/conversations', headers=live_host.headers(tenant),
            json={'tenant_id': str(tenant), 'external_actor_id': actor})
        assert created.status_code == 200, created.text
        conversations.append((actor, created.json()['conversation_id']))
    live_host.models.calls.clear()
    provider_calls = 0
    gate = asyncio.Event()

    async def one(index):
        actor, identity = conversations[index]
        question, required = QUESTIONS[index % len(QUESTIONS)]
        await gate.wait()
        started = time.monotonic()
        response = await live_host.client.post('/internal/ai/assistant/answer', headers=live_host.headers(tenant), json={
            'tenant_id': str(tenant), 'external_actor_id': actor, 'conversation_id': identity,
            'user_message': question, 'retrieval_query': question,
            'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [document],
            'no_evidence_message': 'Tài liệu chưa cung cấp thông tin để trả lời câu hỏi này.'})
        payload = response.json()
        answer = payload.get('content', '').casefold()
        correct = response.status_code == 200 and bool(payload.get('citations')) and all(
            term.casefold().replace('.', '') in answer.replace('.', '') for term in required)
        return dict(user=index, seconds=round(time.monotonic()-started, 3), status=response.status_code,
            code=payload.get('code'), correct=correct, duplicate=bool(payload.get('duplicate')))

    tasks = [asyncio.create_task(one(index)) for index in range(users)]
    started = time.monotonic()
    gate.set()
    rows = await asyncio.gather(*tasks)
    timings = sorted(row['seconds'] for row in rows)
    result = dict(users=users, profile='cold cache, six overlapping questions, distinct conversation/actor per request',
        model=MODEL, server_slots=slots, elapsed_seconds=round(time.monotonic()-started, 3),
        p50_seconds=timings[(users-1)//2], p95_seconds=timings[min(users-1, (users*95+99)//100-1)],
        correct=sum(row['correct'] for row in rows), succeeded=sum(row['status']==200 for row in rows),
        provider_calls=provider_calls, results=rows)
    target = os.environ.get('BIZCONNECT_LOAD_OUTPUT')
    if target:
        directory = Path(target)
        directory.mkdir(parents=True, exist_ok=True)
        (directory/f'concurrent-{users}.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps({key:value for key,value in result.items() if key!='results'}, ensure_ascii=False), flush=True)
    assert len(rows) == users
    assert result['succeeded'] == users, result
    assert result['correct'] == users, result
