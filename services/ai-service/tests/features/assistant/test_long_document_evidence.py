import json
from dataclasses import replace

import pytest

from app.core.errors import ExecutionError,ErrorCode
from app.features.assistant.document_reading import overview_request
from app.features.assistant.long_document_evidence import focused_quote,focused_quotes
from app.features.assistant.document_evidence import DocumentAnswerValidator
from app.features.assistant.multi_document_evidence import finish_multi_answer
from tests.features.assistant.test_multi_document_evidence import quote


@pytest.mark.parametrize('question',[
    'Tóm tắt nội dung chính của tất cả tài liệu đã chọn.',
    'Give me an overview of the selected documents.',
])
def test_general_overviews_use_structural_coverage(question):
    assert overview_request(question)


@pytest.mark.parametrize('question',[
    'Tổng hợp hội phí và điều kiện gia nhập trong tất cả tài liệu.',
    'Summarize the refund deadlines in all selected documents.',
    'Từ tất cả tài liệu, cần nộp giấy tờ gì và phí gia nhập bao nhiêu?',
])
def test_topic_summaries_search_for_the_requested_facts(question):
    assert not overview_request(question)


def test_focused_quote_is_original_text_and_retains_the_following_exception():
    content=('Hướng dẫn vận hành định kỳ.\n'*15+
        'Hội phí thường niên năm 2026 là 2.000.000 đồng. '
        'Mức này không bao gồm phí tham dự sự kiện. '+
        'Bộ phận quản trị cập nhật thông tin vận hành.\n'*15)
    hit=quote(content).hit
    selected=focused_quote(hit,'Hội phí thường niên năm 2026 bao nhiêu?')
    assert selected is not None and selected.quote in content
    assert '2.000.000' in selected.quote and 'không bao gồm' in selected.quote
    assert len(selected.quote)<=700 and selected.hit is hit


def test_an_unrelated_event_price_is_not_a_membership_fee_proof():
    hit=quote('Phí tham dự sự kiện cho hội viên năm 2026 là 350.000 đồng.').hit
    assert focused_quote(hit,'Hội phí thường niên năm 2026 bao nhiêu?') is None


def test_a_sentence_too_long_for_safe_extraction_is_left_to_the_reader():
    hit=quote('Hội phí thường niên được xác định '+('theo quy định áp dụng '*50)+'là 2.000.000 đồng.').hit
    assert focused_quote(hit,'Hội phí thường niên bao nhiêu?') is None


def test_spaced_numeric_tokens_are_not_cut_into_separate_sentence_fragments():
    hit=quote('Hội phí thường niên năm 2026 là 2. \n000.000 đồng. Chỉ áp dụng cho gói tiêu chuẩn.').hit
    assert focused_quote(hit,'Hội phí thường niên năm 2026 bao nhiêu?') is None


def test_no_answer_is_not_replaced_with_unrelated_raw_source_prose():
    q=quote('The annual membership fee is 2000000 VND.')
    validator=DocumentAnswerValidator((q,),4000,'What is the phone subsidy?','en',4)
    with pytest.raises(ExecutionError) as error:
        finish_multi_answer('{"sections":[]}',(q,),validator)
    assert error.value.code==ErrorCode.CONTEXT_NOT_FOUND


def test_omitting_an_exception_from_the_same_document_triggers_source_recovery():
    a=quote('The annual membership fee is 2000000 VND.')
    b=replace(a,hit=replace(a.hit,chunk_id=quote('Unused separate original chunk.').hit.chunk_id),
        quote='This amount does not include event attendance fees.')
    validator=DocumentAnswerValidator((a,b),4000,'What fees apply?','en',4)
    draft=json.dumps({'sections':[{'text':a.quote,'sources':[1]}]})
    content,extracted,partial=finish_multi_answer(draft,(a,b),validator)
    assert extracted and not partial
    assert 'does not include' in content


def test_focused_evidence_is_bounded_per_document_without_fabricating_hits():
    a=quote('Hội phí thường niên năm 2025 là 4.000.000 đồng.')
    b=quote('Hội phí thường niên năm 2026 là 2.000.000 đồng.')
    found=focused_quotes((a.hit,b.hit),'So sánh hội phí thường niên năm 2025 và 2026.')
    assert len(found)==2 and {q.hit.document_id for q in found}=={a.hit.document_id,b.hit.document_id}
