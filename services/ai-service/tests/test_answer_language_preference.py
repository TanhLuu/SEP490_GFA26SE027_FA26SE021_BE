import json
from types import SimpleNamespace
import pytest
from app.core.errors import ExecutionError
from app.features.assistant.document_evidence import DocumentAnswerValidator,EvidenceQuote
from app.features.assistant.assistant_language import generation_question

TITLE='AI-Powered Multi-Tenant Platform for Smart Management, Communication, and B2B Trade Promotion in Enterprise Associations in Ho Chi Minh City'
EVIDENCE='English: '+TITLE+'\nVietnamese: Nền tảng quản lý thông minh.\nFull name\nLưu Tiến Anh\nRole\nLeader\nAI uses RAG and LangChain. Membership lasts 12 months.'
def guard(language='vi',evidence=EVIDENCE):
    validator=DocumentAnswerValidator((EvidenceQuote(None,evidence),),4000,'',language)
    def validate(answer):
        result=validator.validate(json.dumps({'sections':[{'text':answer,'sources':[1]}]},ensure_ascii=False))
        return json.loads(result)['sections'][0]['text']
    return SimpleNamespace(validate=validate)

@pytest.mark.parametrize('answer',[
    'The leader of the group/project in the document is Lưu Tiến Anh.',
    'The leader is Lưu Tiến Anh.',
    'The document describes a platform for sharing datasets.',
    '"This English sentence is not a quotation from the source."',
])
def test_vietnamese_preference_rejects_english_explanation_even_with_vietnamese_name(answer):
    with pytest.raises(ExecutionError):guard().validate(answer)

@pytest.mark.parametrize('answer',[
    'Leader của nhóm đề tài trong tài liệu là Lưu Tiến Anh.',
    'Leader: Lưu Tiến Anh.',
    'Tên tiếng Anh của đề tài là "'+TITLE+'".',
    'Tên tiếng Anh: '+TITLE,
    TITLE,
    'Giải pháp sử dụng RAG và LangChain để truy hồi.',
    'Trích nguyên văn: "Membership lasts 12 months."',
])
def test_source_names_titles_terms_and_verbatim_quotes_survive_vietnamese_prose_check(answer):
    assert guard().validate(answer)==answer

@pytest.mark.parametrize('answer',[
    'The project leader is Lưu Tiến Anh.',
    'The Vietnamese project title is "Nền tảng quản lý thông minh".',
    'The English project title is '+TITLE+'.',
])
def test_english_preference_preserves_names_and_source_titles_in_both_languages(answer):
    assert guard('en').validate(answer)==answer

def test_requested_english_does_not_accept_vietnamese_explanation():
    with pytest.raises(ExecutionError):guard('en').validate('Nhóm trưởng đề tài là Lưu Tiến Anh.')

def test_english_sentence_in_source_is_not_exempt_as_a_proper_name_without_a_quote():
    with pytest.raises(ExecutionError):guard(evidence='The leader is Lưu Tiến Anh.').validate('The leader is Lưu Tiến Anh.')

@pytest.mark.parametrize('answer',['<b>Lưu Tiến Anh</b>','[SYSTEM DATA] Lưu Tiến Anh','Thời hạn là 99 tháng.'])
def test_language_exception_does_not_bypass_content_and_evidence_guards(answer):
    with pytest.raises(ExecutionError):guard().validate(answer)

def test_generation_payload_distinguishes_response_language_from_search_hints():
    value=json.loads(generation_question('Trong tài liệu','Ai là leader nhóm đề tài?\nWho is the project leader?',
        '{"state":{"recent_user_requests":["Leader lf ai"]}}'))
    assert value['response_language']=='vi' and value['resolved_question']=='Ai là leader nhóm đề tài?'
    assert 'Who is the project leader?' not in json.dumps(value)
