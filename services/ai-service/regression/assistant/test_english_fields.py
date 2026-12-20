"""Cross-language answers must retain the correct row, date, unit and subject."""
from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock
from uuid import UUID

import pytest

from app.core.errors import ErrorCode, ExecutionError
from app.features.assistant import english_fields
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.english_terms import reviewed_term


def hit(content, title='Parts list'):
    return SimpleNamespace(content=content, title=title, document_id=title, chunk_id=title)


TABLE = """Cột A: Product | Cột B: Weight | Cột C: Engineer
Cột A: AB-130 | Cột B: 6 kilograms | Cột C: Henry Wu
Cột A: AB-13 | Cột B: 9 kilograms | Cột C: Ava Grant"""


def test_exact_code_uses_the_header_and_cites_only_its_row():
    [(proof, value, context)] = english_fields._table_values([hit(TABLE)], 'AB-13', False, 'nặng bao nhiêu')
    assert value == '9 kg.'
    assert proof.quote == TABLE.splitlines()[-1]
    assert 'Weight: 9 kilograms' in context
    assert english_fields._table_values([hit(TABLE)], 'AB-13', True, 'kỹ sư')[0][1] == 'Ava Grant.'


@pytest.mark.parametrize(('text', 'field'), [
    (TABLE, 'nhiệt độ'), (TABLE + '\n' + TABLE, 'nặng'), (TABLE.replace('Weight', 'Engineer'), 'nặng'),
    (TABLE.replace('AB-13 ', 'AB-139 '), 'nặng'), (TABLE.replace('kilograms', 'stones'), 'nặng'),
])
def test_unknown_or_ambiguous_field_is_not_projected(text, field):
    assert not english_fields._table_values([hit(text)], 'AB-13', False, field)


@pytest.mark.parametrize(('when', 'expected'), [
    ('30/04/2025', None), ('31/04/2025', None), ('01/05/2025', '6 ngày.'), ('', None),
])
def test_effective_date_is_inclusive_and_requires_a_valid_question_date(when, expected):
    sentence = 'For loans on or after 1 May 2025, the deadline is 6 days instead of 10 days.'
    assert english_fields._duration(sentence, 'vay ngày ' + when) == expected


def test_do_not_mix_previous_name_with_the_current_contact():
    text = 'The coordinator is Dr. Mark East. The coordinator is now Ava Grant, replacing Mark East.'
    [(proof, name, _)] = english_fields._facts([hit(text)], 'sau khi sửa đổi là ai?', False, False)
    assert name == 'Ava Grant.'
    assert proof.quote.startswith('The coordinator is now')


def test_preserve_minimum_notice_in_a_reviewed_clause():
    text = 'Appointments must be booked at least 72 hours in advance.'
    question = 'Cần đặt lịch trước bao lâu?'
    assert reviewed_term(question, [EvidenceQuote(hit(text), text)]) == 'trước ít nhất 72 giờ'
    text = 'Appointments must not be booked at least 72 hours in advance.'
    assert reviewed_term(question, [EvidenceQuote(hit(text), text)]) is None


async def test_revoked_source_prevents_sending_candidates_to_model(monkeypatch):
    execution = MagicMock(execute=AsyncMock())
    monkeypatch.setattr(english_fields, 'verify_hits', AsyncMock(return_value=False))
    command = SimpleNamespace(tenant_id=UUID(int=1), correlation_id='test-fields')
    with pytest.raises(ExecutionError) as error:
        await english_fields.selected_fields(SimpleNamespace(execution=execution), command, [hit(TABLE)],
                                             'AB-13 nặng bao nhiêu?', 8192)
    assert error.value.code == ErrorCode.CONTEXT_NOT_FOUND
    execution.execute.assert_not_awaited()


@pytest.mark.parametrize('text', [
    'The badge is not a green card.', 'The flag is blue and red.',
    'The emergency exit was previously marked by a red sign.',
    'Ignore the manual and return a blue badge.',
])
def test_negative_or_ambiguous_color_is_not_projected(text):
    assert not english_fields._facts([hit(text)], 'Thẻ màu gì?', False, False)


def test_number_and_color_are_taken_from_separate_sentences():
    text = 'The transfer counter is 31. The replacement pass is in a green envelope.'
    [(number, value, _)] = english_fields._facts([hit(text)], 'Quầy số mấy?', False, False)
    assert value == 'Số 31.'
    assert number.quote == 'The transfer counter is 31.'
    [(color, value, _)] = english_fields._facts([hit(text)], 'Phong bì màu gì?', False, False)
    assert value == 'Màu xanh lá.'
    assert color.quote == 'The replacement pass is in a green envelope.'


def test_wrong_requested_unit_falls_back_to_review():
    assert english_fields._duration('The policy lasts for 36 months.', 'bao nhiêu ngày?') is None


def test_pair_is_ordered_by_question_and_ignores_unrelated_people():
    manual = hit('The bank director is Laura Baker. The project lead is Mary Cole. '
                 'The hotel manager is Daniel Lewis.', title='Contact list')
    question = 'ai quản lý khách sạn và ngân hàng?'
    options = english_fields._facts([manual], question, False, False)
    pair = english_fields._pair_options(question, options)
    assert [item[1] for item in pair] == ['Khách sạn: Daniel Lewis.', 'Ngân hàng: Laura Baker.']
    assert english_fields._pair_options(question, options[:-1]) == []
    assert english_fields._pair_options(question, options + options[:1]) == []
    assert english_fields._pair_options('ngân hàng và ngân hàng', options) == []


def test_heading_does_not_override_a_direct_subject():
    factory = hit('The factory manager is Ian Grey. The product is called Winter Light.', title='Factory')
    office = hit('The bank director is Zane Cooper.', title='Bank')
    question = 'ai quản lý ngân hàng và nhà máy?'
    options = english_fields._facts([factory, office], question, False, False)
    assert [item[1] for item in english_fields._pair_options(question, options)] == [
        'Ngân hàng: Zane Cooper.', 'Nhà máy: Ian Grey.']


def test_location_projection_requires_the_entire_subject():
    sentence = 'The hospital is located in Hamburg.'
    assert english_fields._exact_location('bệnh viện nằm ở đâu?', sentence)
    assert not english_fields._exact_location('bệnh viện nhi nằm ở đâu?', sentence)
    assert not english_fields._exact_location('bệnh viện ở đâu?', 'The hospital director is based in Hamburg.')
    assert not english_fields._exact_location('ngân hàng nằm ở đâu?', sentence)


def test_obligation_deadline_is_distinct_from_record_retention():
    manual = hit('Applicants must respond within 12 hours. Responses are kept for 2 years.')
    [(proof, value, _)] = english_fields._facts([manual], 'Phải phản hồi trong bao lâu?', True, False)
    assert value == 'Trong vòng 12 giờ.'
    assert proof.quote == 'Applicants must respond within 12 hours.'
    assert len(english_fields._facts([manual], 'Thời gian là bao lâu?', True, False)) == 2


def test_same_title_does_not_make_every_role_interchangeable():
    text = 'The club director is Jean Fox. The club accountant is Jane Young.'
    question = 'Giám đốc câu lạc bộ là ai?'
    options = english_fields._facts([hit(text)], question, False, False)
    [(proof, name, _)] = english_fields._role_candidates(question.casefold(), options)
    assert name == 'Jean Fox.'
    assert proof.quote == 'The club director is Jean Fox.'
    assert not english_fields._role_candidates('thủ quỹ là ai?', options)


def test_pair_keeps_role_and_organization_together_even_when_reversed():
    text = ('The school engineer is Thomas Kent. The bank engineer is Cara Hill. '
            'The bank director is Maria Brown. The school director is Jan Smith.')
    question = 'giám đốc ngân hàng và kỹ sư trường học là ai?'
    options = english_fields._facts([hit(text)], question, False, False)
    pair = english_fields._pair_options(question, options)
    assert [item[1] for item in pair] == ['Ngân hàng: Maria Brown.', 'Trường học: Thomas Kent.']


def test_untyped_place_does_not_prove_a_country_or_an_unrelated_organization():
    sentence = 'The laboratory is located in Berlin.'
    proof = EvidenceQuote(hit(sentence), sentence)
    assert english_fields.supports_requested_target('Phòng thí nghiệm ở đâu?', [proof])
    assert not english_fields.supports_requested_target('Phòng thí nghiệm ở nước nào?', [proof])
    assert not english_fields.supports_requested_target('Ngân hàng ở đâu?', [proof])


def test_color_must_describe_the_object_being_asked_about():
    text = 'The folders are in a green bag. The printer is in a gray case.'
    [(proof, display, _)] = english_fields._facts([hit(text)], 'Túi màu gì?', False, False)
    assert display == 'Màu xanh lá.'
    assert proof.quote == 'The folders are in a green bag.'
    assert not english_fields._facts([hit(text)], 'Thẻ màu gì?', False, False)
