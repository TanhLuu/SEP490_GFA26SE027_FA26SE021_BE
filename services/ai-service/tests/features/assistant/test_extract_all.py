"""EXTRACT_ALL: complete-list requests keep every matching passage and get their own answer budget."""
import json
from types import SimpleNamespace
from uuid import uuid4

import pytest
from pydantic import ValidationError

from app.core.config import Settings
from app.core.errors import ExecutionError
from app.features.assistant.assistant_evidence import output_token_limit
from app.features.assistant.assistant_planner import parse_plan
from app.features.assistant.document_evidence import (
    DocumentAnswerValidator, EvidenceQuote, QuoteSelectionValidator, quote_selection_schema)
from app.features.assistant.document_operations import (
    OPERATION_PROMPT, OPERATION_VALIDATOR, extraction_request, operation_messages)
from app.features.assistant.document_reading import ReadPassage
from app.features.assistant.document_synthesis import synthesis_contract
from app.features.assistant.multi_document_evidence import finish_multi_answer
from app.features.execution.runtime_settings import function_output_limit


@pytest.mark.parametrize('message', [
    'Liệt kê tất cả thành viên trong báo cáo.',
    'Danh sách các công ty tham dự',
    'hay dua ra tat ca thanh vien trong report',
    'Tất cả thành viên ban điều hành là ai?',
    'Kể tên các diễn giả của sự kiện',
    'List all attendees in the report',
])
def test_complete_list_wording_is_an_extraction(message):
    assert extraction_request(message)


@pytest.mark.parametrize('message', [
    'Hội phí hạng Vàng bao nhiêu?',
    'Tất cả hội viên phải đóng phí bao nhiêu?',
    'Tác giả của văn bản là ai?',
    'Tóm tắt danh sách tài liệu đã chọn',
    'Tổng hợp toàn bộ nội dung báo cáo',
])
def test_fact_and_summary_questions_are_not_extractions(message):
    assert not extraction_request(message)


def test_classifier_accepts_and_is_shown_extract_all():
    assert json.loads(OPERATION_VALIDATOR.validate('{"operation":"EXTRACT_ALL"}')) == {'operation': 'EXTRACT_ALL'}
    assert 'EXTRACT_ALL' in OPERATION_PROMPT.instruction
    state = json.dumps({'state': {}, 'current_message': 'Liệt kê thành viên'}, ensure_ascii=False)
    messages = operation_messages(state)
    shown = [(messages[i].content, json.loads(messages[i + 1].content)['operation'])
             for i in range(1, len(messages) - 1, 2)]
    assert ('Liệt kê tất cả thành viên trong báo cáo.', 'EXTRACT_ALL') in shown
    assert ('Danh sách các công ty tham dự', 'EXTRACT_ALL') in shown


def test_planner_keeps_extract_all():
    plan = parse_plan(json.dumps({'mode': 'SEARCH_ASSOCIATION_DOCUMENTS', 'query': 'Liệt kê thành viên trong báo cáo',
                                  'subject': 'thành viên', 'operation': 'EXTRACT_ALL'}, ensure_ascii=False))
    assert plan.operation == 'EXTRACT_ALL'


def test_extraction_has_its_own_larger_output_budget():
    settings = Settings(AI_ENVIRONMENT='Test', AI_EXTRACT_OUTPUT_TOKENS=2048)
    limit = output_token_limit('Liệt kê tất cả thành viên', settings, operation='EXTRACT_ALL')
    assert limit == 2048 > settings.assistant_summary_max_output_tokens
    assert output_token_limit('Tóm tắt tài liệu', settings, operation='SUMMARIZE_DOCUMENT') == \
        settings.assistant_summary_max_output_tokens
    # The execution layer must not shrink it back to the summary budget.
    assert function_output_limit('assistant.understanding', limit, settings) == 2048
    assert function_output_limit('assistant.understanding', 99999, settings) == 2048
    assert function_output_limit('assistant.understanding', None, settings) == settings.assistant_summary_max_output_tokens
    assert function_output_limit('assistant.intent', limit, settings) == settings.assistant_summary_max_output_tokens


def test_extraction_budget_cannot_be_below_the_summary_budget():
    with pytest.raises(ValidationError):
        Settings(AI_ENVIRONMENT='Test', AI_SUMMARY_OUTPUT_TOKENS=1024, AI_EXTRACT_OUTPUT_TOKENS=512)


def test_extraction_reader_may_select_every_passage_of_a_batch():
    hit = SimpleNamespace(document_id=uuid4(), chunk_id=uuid4())
    batch = tuple(ReadPassage(hit, f'Thành viên số {i}: Nguyễn Văn {i} — ủy viên ban chấp hành.') for i in range(1, 6))
    schema = quote_selection_schema(len(batch), source_only=True, limit=len(batch))
    assert schema['properties']['passages']['maxItems'] == 5
    rows = json.dumps({'passages': [{'source': i} for i in (1, 2, 3, 4, 5, 5)]})
    selected = json.loads(QuoteSelectionValidator(batch, source_only=True, limit=6).validate(rows))['passages']
    assert [row['source'] for row in selected] == [1, 2, 3, 4, 5]
    with pytest.raises(ExecutionError):
        QuoteSelectionValidator(batch, source_only=True).validate(rows)


def test_extraction_contract_allows_a_long_list():
    settings = Settings(AI_ENVIRONMENT='Test')
    prompt, schema, maximum = synthesis_contract(settings, extraction=True)
    assert maximum == schema['properties']['sections']['maxItems'] == 12
    assert 'EVERY' in prompt.instruction and prompt.version == 'document-extraction-v1'
    # A summary request is never turned into a list.
    assert synthesis_contract(settings, summary=True, extraction=True)[0].version.startswith('document-summary')


def _members(count):
    document = uuid4()
    return tuple(EvidenceQuote(SimpleNamespace(document_id=document, chunk_id=uuid4(), title='Báo cáo thường niên'),
                               f'Thành viên ban điều hành: Nguyễn Văn Thành{i} giữ vai trò ủy viên.')
                 for i in range(1, count + 1))


async def _unused_synthesis(*args, **kwargs):
    raise AssertionError('Vietnamese extracts need no paraphrase')


async def test_complete_draft_that_cites_every_passage_is_kept():
    quotes = _members(3)
    validator = DocumentAnswerValidator(quotes, 4000, 'Liệt kê tất cả thành viên', 'vi', max_sections=12)
    draft = json.dumps({'sections': [{'text': '\n'.join(f'- {q.quote}' for q in quotes), 'sources': [1, 2, 3]}]},
                       ensure_ascii=False)
    content, extracted, incomplete = await finish_multi_answer(
        draft, quotes, validator, synthesize=_unused_synthesis, reviewed=True, complete=True)
    text = '\n'.join(section['text'] for section in json.loads(content)['sections'])
    assert all(f'Thành{i}' in text for i in (1, 2, 3)) and not incomplete


async def test_draft_that_drops_a_member_falls_back_to_every_passage():
    quotes = _members(9)
    validator = DocumentAnswerValidator(quotes, 4000, 'Liệt kê tất cả thành viên', 'vi', max_sections=12)
    draft = json.dumps({'sections': [{'text': f'- {quotes[0].quote}', 'sources': [1]}]}, ensure_ascii=False)
    content, extracted, incomplete = await finish_multi_answer(
        draft, quotes, validator, synthesize=_unused_synthesis, reviewed=True, complete=True)
    sections = json.loads(content)['sections']
    text = '\n'.join(section['text'] for section in sections)
    # More than four passages of one document are no longer cut to the first four.
    assert all(f'Thành{i} ' in text for i in range(1, 10))
    assert extracted and not incomplete
    assert sorted(index for section in sections for index in section['sources']) == list(range(1, 10))
