"""Opt-in real-model quality checks; application writes use disposable PostgreSQL only."""
import json
import os
import re
import time

import httpx
import pytest
import pytest_asyncio

MODEL=os.environ.get('BIZCONNECT_LIVE_MODEL','')
pytestmark=[pytest.mark.integration,pytest.mark.skipif(not MODEL,reason='Opt-in local Ollama evaluation')]

POLICY='''Quy định gia nhập hội
Doanh nghiệp xin gia nhập phải nộp giấy chứng nhận đăng ký doanh nghiệp và đơn gia nhập.
Hội phí gia nhập lần đầu là 2.000.000 đồng cho một năm.
Hội phí gia hạn là 1.200.000 đồng cho một năm.
Chính sách hủy tham dự
Phí tham dự sự kiện là 350.000 đồng mỗi người.
Chỉ hoàn phí nếu gửi yêu cầu hủy trước ngày 20/12/2026.
Hủy từ ngày 20/12/2026 trở đi không được hoàn phí.
Chương trình Cầu nối xanh
Người phụ trách chương trình Cầu nối xanh là bà Nguyễn Thị Lan.
Trưởng ban tài chính là ông Trần Văn Minh.
Hiệp hội Hòa Bình hỗ trợ kết nối doanh nghiệp và phát triển kinh doanh bền vững.
'''


@pytest_asyncio.fixture
async def live_host(ai_host):
    # The isolated host ignores .env. Match the local Ollama inference deadline
    # for a cold model load, while keeping the workflow deadline and queue limits.
    ai_host.settings.provider_timeout_seconds = 60
    async def forward(request):
        assert request.url.host=='models.integration.test'
        body=json.loads(request.content)
        body['model']='qwen3-embedding:0.6b' if request.url.path.endswith('/embeddings') else MODEL
        # Fixed loopback endpoint; never read production provider credentials.
        started=time.monotonic()
        async with httpx.AsyncClient(timeout=90,trust_env=False) as client:
            response=await client.post('http://127.0.0.1:11434'+request.url.path,json=body)
        if os.environ.get('BIZCONNECT_LIVE_TRACE')=='1':
            properties=body.get('response_format',{}).get('json_schema',{}).get('schema',{}).get('properties',{})
            print(json.dumps({'stage':list(properties),'seconds':round(time.monotonic()-started,2),
                'response':response.json().get('choices',[{}])[0].get('message',{}).get('content')},
                ensure_ascii=False),flush=True)
        return httpx.Response(response.status_code,content=response.content,
            headers={'Content-Type':'application/json'})
    ai_host.models.handle=forward
    return ai_host


async def ask(host,tenant,documents,question,conversation_id=None):
    payload={'tenant_id':str(tenant),'user_message':question,'retrieval_query':question,
        'source_types':['ASSOCIATION_DOCUMENT'],'association_document_ids':documents,
        'no_evidence_message':'Tài liệu chưa cung cấp thông tin để trả lời câu hỏi này.'}
    if conversation_id is not None:
        payload.update(conversation_id=conversation_id,external_actor_id='live-evaluation')
    response=await host.client.post('/internal/ai/assistant/answer',headers=host.headers(tenant),json=payload)
    assert response.status_code==200,response.text
    body=response.json()
    print(json.dumps({'model':MODEL,'question':question,'answer':body['content'],
        'citations':len(body['citations']),'no_evidence':body['no_evidence']},ensure_ascii=False),flush=True)
    return body


def normalized(text):
    return re.sub(r'(?<=\d)[.,](?=\d)','',text.casefold())


async def conversation(host,tenant):
    response=await host.client.post('/internal/ai/conversations',headers=host.headers(tenant),json={
        'tenant_id':str(tenant),'external_actor_id':'live-evaluation'})
    assert response.status_code==200,response.text
    return response.json()['conversation_id']


@pytest.mark.parametrize('question,required,forbidden',[
    ('Muốn vào hội cần chuẩn bị gì?',('đăng ký doanh nghiệp','đơn gia nhập'),()),
    ('muon vao hoi can chuan bi gi',('đăng ký doanh nghiệp','đơn gia nhập'),()),
    ('gia han hoi vien ton bao nhieu tien',('1200000',),('2000000',)),
    ('Hội phí gia nhập lần đầu là bao nhiêu?',('2000000',),('1200000','350000')),
    ('Phí tham dự sự kiện mỗi người là bao nhiêu?',('350000',),('2000000','1200000')),
    ('Nếu hủy sau ngày 20/12/2026 thì có lấy lại phí không?',('không',),()),
    ('Hủy đúng ngày 20/12/2026 có được hoàn phí không?',('không',),()),
    ('Hủy trước ngày 20/12/2026 có được hoàn phí không?',('hoàn phí','trước ngày 20/12/2026'),
        ('hủy trước ngày 20/12/2026 không được hoàn phí','không hoàn phí nếu hủy trước ngày 20/12/2026')),
    ('Ai phụ trách chương trình Cầu nối xanh?',('nguyễn thị lan',),('trần văn minh',)),
    ('Ai là trưởng ban tài chính?',('trần văn minh',),('nguyễn thị lan',)),
    ('Hiệp hội của chúng ta làm về gì?',('kết nối doanh nghiệp','bền vững'),()),
    ('Tóm tắt nội dung chính của tài liệu giúp tôi.',('gia nhập','gia hạn'),()),
])
async def test_live_answer_relevance(live_host,question,required,forbidden):
    tenant=await live_host.tenant()
    document=await live_host.document(tenant,POLICY,title='Quy định gia nhập và hội phí')
    body=await ask(live_host,tenant,[document],question)
    text=normalized(body['content'])
    for value in required:assert value in text,text
    for value in forbidden:assert value not in text,text
    if question.startswith('Hủy trước') and 'không được hoàn phí' in text:
        # A complete literal policy may also explain the opposite (late) case.
        # Reject an unqualified denial, not the correctly scoped exception.
        assert 'từ ngày 20/12/2026' in text or 'sau ngày 20/12/2026' in text,text
    assert body['citations'] and not body['no_evidence']
    assert {row['external_document_id'] for row in body['citations']}=={document}


async def test_live_english_sentence_is_rejected_by_current_policy(live_host):
    tenant = await live_host.tenant()
    document = await live_host.document(tenant, POLICY)
    question = 'What documents are required to join?'
    response = await live_host.client.post('/internal/ai/assistant/answer', headers=live_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [document],
    })
    assert (response.status_code, response.json()['code']) == (422, 'AI_ASSISTANT_VIETNAMESE_REQUIRED')


async def test_live_other_refund_date_preserves_the_literal_cutoff(live_host):
    tenant = await live_host.tenant()
    document = await live_host.document(tenant,
        'Chỉ hoàn phí nếu gửi yêu cầu hủy trước ngày 15/03/2027. '
        'Hủy từ ngày 15/03/2027 trở đi không được hoàn phí.', title='Điều kiện hoàn phí')

    answer = await ask(live_host, tenant, [document], 'Nếu hủy sau ngày 15/03/2027 thì có lấy lại phí không?')

    assert 'Hủy từ ngày 15/03/2027 trở đi không được hoàn phí.' in answer['content']
    assert {row['external_document_id'] for row in answer['citations']} == {document}


async def test_live_vietnamese_question_keeps_the_named_english_program(live_host):
    tenant = await live_host.tenant()
    expected = 'Người phụ trách chương trình Summit là bà Lê Minh Anh.'
    document = await live_host.document(tenant,
        f'{expected}\nTrưởng ban tài chính là ông Trần Đức Anh.', title='Điều phối chương trình')

    answer = await ask(live_host, tenant, [document], 'Ai phụ trách chương trình Summit?')

    assert expected in answer['content'] and 'Trần Đức Anh' not in answer['content']
    assert [(row['external_document_id'], row['excerpt']) for row in answer['citations']] == [(document, expected)]


async def test_live_absent_topic_never_invents_an_answer(live_host):
    tenant=await live_host.tenant()
    document=await live_host.document(tenant,POLICY)
    body=await ask(live_host,tenant,[document],'Tài liệu có chính sách trợ cấp điện thoại không?')
    assert body['no_evidence'] and not body['citations']


async def test_live_new_topic_cannot_inherit_the_previous_person(live_host):
    tenant=await live_host.tenant()
    document=await live_host.document(tenant,POLICY)
    identity=await conversation(live_host,tenant)
    first=await ask(live_host,tenant,[document],'Ai phụ trách chương trình Cầu nối xanh?',identity)
    assert 'nguyễn thị lan' in normalized(first['content'])
    second=await ask(live_host,tenant,[document],'Muốn vào hội cần chuẩn bị gì?',identity)
    text=normalized(second['content'])
    assert 'đăng ký doanh nghiệp' in text and 'đơn gia nhập' in text
    assert 'nguyễn thị lan' not in text and second['citations']


async def test_live_ambiguous_request_still_asks_for_a_topic(live_host):
    tenant=await live_host.tenant()
    document=await live_host.document(tenant,POLICY)
    body=await ask(live_host,tenant,[document],'Cho tôi biết thêm.')
    assert not body['citations'] and not body['no_evidence']
    assert '?' in body['content']


async def test_live_account_lookup_is_not_inferred_from_a_policy(live_host):
    tenant=await live_host.tenant()
    document=await live_host.document(tenant,POLICY)
    body=await ask(live_host,tenant,[document],'Gói tôi đang sử dụng còn hạn đến ngày nào?')
    assert not body['citations'] and not body['no_evidence']
    assert 'tài khoản' in body['content'].casefold()


async def test_live_short_follow_up_retrieves_the_current_document_again(live_host):
    tenant=await live_host.tenant()
    document=await live_host.document(tenant,POLICY)
    identity=await conversation(live_host,tenant)
    first=await ask(live_host,tenant,[document],'Muốn gia nhập hiệp hội cần nộp giấy tờ gì?',identity)
    assert first['citations']
    second=await ask(live_host,tenant,[document],'Còn phí gia nhập thì sao?',identity)
    assert '2000000' in normalized(second['content'])
    assert second['citations'] and not second['no_evidence']
