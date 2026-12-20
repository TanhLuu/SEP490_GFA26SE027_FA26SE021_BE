"""Opt-in actual Ollama on long synthetic text; application DB is disposable."""
import json

import pytest
from sqlalchemy import select,func

from app.db.tenancy import tenant_scope
from app.models import AiContextChunk,AiContextDocument
from tests.integration.test_assistant_live import live_host as live_host,normalized,MODEL
from tests.integration.test_assistant_multi_live import ask

pytestmark=[pytest.mark.integration,pytest.mark.skipif(not MODEL,reason='Opt-in local Ollama evaluation')]


def long_text(facts,sections=80):
    noise=('Bộ phận văn thư tổ chức lưu trữ biên bản và kiểm tra danh mục hồ sơ định kỳ. '
        'Nhân sự cập nhật sổ theo dõi và chuyển thông tin đến đơn vị phụ trách. '
        'Công tác tổ chức bảo đảm sự phối hợp giữa các đơn vị theo quy trình đã ban hành.')
    return '\n\n'.join(f'Điều {i}. Quy trình vận hành\n'+facts.get(i,noise)
        for i in range(1,sections+1))


async def assert_long_index(host,tenant,documents,min_chunks=60):
    with tenant_scope(tenant):
        async with host.database.sessions() as session:
            count=await session.scalar(select(func.count()).select_from(AiContextChunk).join(
                AiContextDocument,AiContextDocument.id==AiContextChunk.document_id).where(
                    AiContextDocument.external_document_id.in_(documents)))
    assert count>=min_chunks
    print(json.dumps({'indexed_chunks':count,'documents':len(documents)}),flush=True)


async def test_live_finds_and_compares_late_policies_in_two_long_documents(live_host):
    tenant=await live_host.tenant()
    a=await live_host.document(tenant,long_text({77:'Hội phí thường niên áp dụng cho năm 2025 là 4.000.000 đồng.'}),
        title='Quy chế hội phí năm 2025',source_version='99')
    b=await live_host.document(tenant,long_text({79:'Hội phí thường niên áp dụng cho năm 2026 là 2.000.000 đồng.'}),
        title='Quy chế hội phí năm 2026')
    await assert_long_index(live_host,tenant,[a,b],150)
    body=await ask(live_host,tenant,[a,b],[a,b],
        'So sánh hội phí thường niên năm 2025 và năm 2026 trong tất cả tài liệu đã chọn, nêu rõ năm áp dụng.')
    sources={row['external_document_id']:row for row in body['citations']}
    assert 'Bộ phận văn thư' not in body['content']
    assert set(sources)=={a,b},body['content']
    assert any('2025' in normalized(text) and '4000000' in normalized(text) for text in sources[a]['supports'])
    assert any('2026' in normalized(text) and '2000000' in normalized(text) for text in sources[b]['supports'])
    assert body['read_coverage']['chunks_read'] == body['read_coverage']['chunks_available'] == 160


async def test_live_joins_distant_facts_from_three_long_documents(live_host):
    tenant=await live_host.tenant()
    data=[('Thủ tục gia nhập',41,'Hồ sơ gia nhập phải có giấy chứng nhận đăng ký doanh nghiệp và đơn gia nhập.'),
        ('Hội phí gia nhập',77,'Hội phí gia nhập lần đầu là 2.000.000 đồng cho một năm.'),
        ('Hiệu lực hội viên',73,'Tư cách hội viên chỉ có hiệu lực sau khi hồ sơ được duyệt và hội phí đã thanh toán thành công.')]
    documents=[await live_host.document(tenant,long_text({position:text}),title=title) for title,position,text in data]
    await assert_long_index(live_host,tenant,documents,220)
    body=await ask(live_host,tenant,documents,documents,
        'Từ tất cả tài liệu đã chọn, hồ sơ gia nhập cần giấy tờ gì, hội phí gia nhập bao nhiêu và khi nào tư cách hội viên có hiệu lực?')
    text=normalized(body['content'])
    for value in ('đăng ký doanh nghiệp','đơn gia nhập','2000000','được duyệt','thanh toán'):
        assert value in text,text
    assert {row['external_document_id'] for row in body['citations']}==set(documents)


async def test_live_overview_reaches_the_end_of_a_long_document(live_host):
    tenant=await live_host.tenant()
    document=await live_host.document(tenant,long_text({
        1:'Hiệp hội tổ chức kết nối doanh nghiệp và hỗ trợ phát triển kinh doanh bền vững.',
        80:'Hội phí thường niên năm 2026 là 2.000.000 đồng. Hủy sau ngày 20/12/2026 không được hoàn phí.'}),
        title='Quy chế hoạt động và hội phí')
    await assert_long_index(live_host,tenant,[document],75)
    body=await ask(live_host,tenant,[document],[document],'Tóm tắt nội dung chính của tất cả tài liệu đã chọn.')
    text=normalized(body['content'])
    assert '2000000' in text and 'không được hoàn phí' in text,text
    assert body['read_coverage']['chunks_read'] == body['read_coverage']['chunks_available'] == 80
    assert {row['external_document_id'] for row in body['citations']}=={document}


async def test_live_long_documents_do_not_invent_an_absent_subsidy(live_host):
    tenant=await live_host.tenant()
    documents=[await live_host.document(tenant,long_text({78:'Hội phí thường niên là 2.000.000 đồng.'}),
        title=f'Quy chế hoạt động {i}') for i in range(2)]
    await assert_long_index(live_host,tenant,documents,150)
    body=await ask(live_host,tenant,documents,documents,'Các tài liệu đã chọn quy định trợ cấp điện thoại cho hội viên bao nhiêu?')
    assert body['no_evidence'] and not body['citations'],body['content']
