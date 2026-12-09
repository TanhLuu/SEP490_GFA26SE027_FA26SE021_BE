"""Opt-in multi-document quality checks with actual Ollama and isolated PostgreSQL."""
import json
import os

import pytest

from tests.integration.test_assistant_live import live_host as live_host,normalized,MODEL

pytestmark=[pytest.mark.integration,pytest.mark.skipif(not MODEL,reason='Opt-in local Ollama evaluation')]


async def ask(host,tenant,allowed,selected,question):
    response=await host.client.post('/internal/ai/assistant/answer',headers=host.headers(tenant),json={
        'tenant_id':str(tenant),'user_message':question,'retrieval_query':question,
        'source_types':['ASSOCIATION_DOCUMENT'],'association_document_ids':allowed,
        'document_selection_ids':selected,
        'no_evidence_message':'Tài liệu chưa cung cấp thông tin để trả lời câu hỏi này.'})
    assert response.status_code==200,response.text
    body=response.json()
    print(json.dumps({'case':question,'model':os.environ['BIZCONNECT_LIVE_MODEL'],'answer':body['content'],
        'citations':[(row['title'],row['external_document_id']) for row in body['citations']],
        'coverage':body.get('read_coverage')},ensure_ascii=False),flush=True)
    return body


async def test_live_five_complementary_documents_retain_every_required_fact(live_host):
    tenant=await live_host.tenant()
    data=[('Hồ sơ pháp lý','Doanh nghiệp xin gia nhập phải nộp giấy chứng nhận đăng ký doanh nghiệp.'),
        ('Phiếu đăng ký','Doanh nghiệp xin gia nhập phải nộp đơn gia nhập có chữ ký người đại diện.'),
        ('Thông tin liên hệ','Doanh nghiệp xin gia nhập phải cung cấp địa chỉ email liên hệ.'),
        ('Thông tin đại diện','Doanh nghiệp xin gia nhập phải cung cấp họ tên người đại diện pháp luật.'),
        ('Cam kết hội viên','Doanh nghiệp xin gia nhập phải nộp bản cam kết tuân thủ điều lệ hiệp hội.')]
    documents=[await live_host.document(tenant,text,title=title) for title,text in data]
    body=await ask(live_host,tenant,documents,documents,
        'Tổng hợp những giấy tờ và thông tin cần nộp để gia nhập từ tất cả tài liệu đã chọn.')
    text=normalized(body['content'])
    for value in ('đăng ký doanh nghiệp','đơn gia nhập','email','đại diện pháp luật','cam kết'):
        assert value in text,text
    assert {row['external_document_id'] for row in body['citations']}==set(documents)


async def test_live_complementary_rules_fees_and_activation_are_joined_without_invention(live_host):
    tenant=await live_host.tenant()
    data=[('Thủ tục gia nhập','Doanh nghiệp gia nhập phải nộp giấy chứng nhận đăng ký doanh nghiệp và đơn gia nhập.'),
        ('Hội phí gia nhập','Hội phí gia nhập lần đầu là 2.000.000 đồng cho một năm.'),
        ('Hiệu lực hội viên','Tư cách hội viên chỉ có hiệu lực sau khi hồ sơ được duyệt và hội phí đã thanh toán thành công.')]
    documents=[await live_host.document(tenant,text,title=title) for title,text in data]
    body=await ask(live_host,tenant,documents,documents,
        'Từ tất cả tài liệu đã chọn, cần nộp giấy tờ gì, phí bao nhiêu và khi nào tư cách hội viên có hiệu lực?')
    text=normalized(body['content'])
    for value in ('đăng ký doanh nghiệp','đơn gia nhập','2000000','được duyệt','thanh toán'):
        assert value in text,text
    assert {row['external_document_id'] for row in body['citations']}==set(documents)


@pytest.mark.parametrize('second_policy', [
    'Hội phí thường niên năm 2026 là 3.000.000 đồng.',
    'The annual membership fee for 2026 is 3,000,000 VND.',
])
async def test_live_conflicting_amounts_remain_attributed_to_both_policies(live_host, second_policy):
    tenant=await live_host.tenant()
    a=await live_host.document(tenant,'Hội phí thường niên năm 2026 là 2.000.000 đồng.',title='Quy chế hội phí')
    b=await live_host.document(tenant,second_policy,title='Hướng dẫn hội phí')
    body=await ask(live_host,tenant,[a,b],[a,b],
        'So sánh hội phí thường niên năm 2026 trong tất cả tài liệu đã chọn. Nếu khác nhau, nêu rõ theo từng nguồn.')
    text=normalized(body['content'])
    assert '2000000' in text and '3000000' in text,text
    sources={row['external_document_id']:row for row in body['citations']}
    assert set(sources)=={a,b}
    assert any('2000000' in normalized(value) for value in sources[a]['supports'])
    assert any('3000000' in normalized(value) for value in sources[b]['supports'])
    assert all('3000000' not in normalized(value) for value in sources[a]['supports'])
    assert all('2000000' not in normalized(value) for value in sources[b]['supports'])
    assert second_policy in sources[b]['excerpt']
    assert 'The annual membership fee' not in body['content']


async def test_live_duplicate_facts_keep_both_sources_without_adding_other_charges(live_host):
    tenant=await live_host.tenant()
    policy='Hội phí gia nhập lần đầu là 2.000.000 đồng cho một năm.'
    a=await live_host.document(tenant,policy,title='Quy định gia nhập')
    b=await live_host.document(tenant,policy,title='Hướng dẫn gia nhập')
    body=await ask(live_host,tenant,[a,b],[a,b],'Hội phí gia nhập được ghi thế nào trong tất cả tài liệu đã chọn?')
    assert '2000000' in normalized(body['content'])
    assert {row['external_document_id'] for row in body['citations']}=={a,b}


async def test_live_unselected_and_foreign_documents_never_supply_a_missing_answer(live_host):
    tenant=await live_host.tenant();foreign=await live_host.tenant()
    a=await live_host.document(tenant,'Hội phí gia nhập lần đầu là 2.000.000 đồng.',title='Hội phí')
    b=await live_host.document(tenant,'Hồ sơ gia nhập gồm đơn gia nhập và giấy chứng nhận đăng ký doanh nghiệp.',title='Hồ sơ')
    hidden=await live_host.document(tenant,'Trợ cấp điện thoại cho hội viên là 99000000 đồng.',title='Tài liệu chưa chọn')
    await live_host.document(foreign,'Trợ cấp điện thoại cho hội viên là 88000000 đồng.',external_id=a)
    body=await ask(live_host,tenant,[a,b,hidden],[a,b],'Các tài liệu đã chọn quy định trợ cấp điện thoại bao nhiêu?')
    assert body['no_evidence'] and not body['citations']
    assert '99000000' not in body['content'] and '88000000' not in body['content']


async def test_live_effective_year_is_not_overridden_by_another_documents_larger_version(live_host):
    tenant=await live_host.tenant()
    a=await live_host.document(tenant,'Hội phí thường niên áp dụng cho năm 2025 là 4.000.000 đồng.',
        title='Quy chế năm 2025',source_version='99')
    b=await live_host.document(tenant,'Hội phí thường niên áp dụng cho năm 2026 là 2.000.000 đồng.',
        title='Quy chế năm 2026',source_version='1')
    body=await ask(live_host,tenant,[a,b],[a,b],
        'So sánh hội phí năm 2025 và năm 2026 trong tất cả tài liệu đã chọn, nêu rõ năm áp dụng.')
    sources={row['external_document_id']:row for row in body['citations']}
    assert set(sources)=={a,b}
    assert sources[a]['source_version']=='99' and sources[b]['source_version']=='1'
    assert any('2025' in normalized(row) and '4000000' in normalized(row) for row in sources[a]['supports'])
    assert any('2026' in normalized(row) and '2000000' in normalized(row) for row in sources[b]['supports'])
