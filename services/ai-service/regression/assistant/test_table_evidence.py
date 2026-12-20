from types import SimpleNamespace

import pytest

from app.core.errors import ExecutionError
from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote
from app.features.assistant.document_sections import Heading, match_sections, section_request
from app.features.assistant.table_evidence import table_passages
from app.features.knowledge.context_chunker import structured_sections


def chunk(text, index=0):
    return SimpleNamespace(content=text, document_id=1, chunk_index=index)


@pytest.mark.parametrize(('question', 'names'), [
    ('Các thành viên trong tài liệu', ['Lan', 'Bình']),
    ('Liệt kê các thành viên trong tài liệu.', ['Lan', 'Bình']),
    ('cac thanh vien trong bao cao', ['Lan', 'Bình']),
    ('Tên các thành viên của nhóm dự án', ['Lan', 'Bình']),
    ('Ai là trưởng nhóm?', ['Lan']),
    ('Giảng viên hướng dẫn là những ai?', ['An', 'Minh']),
    ('Ai là cố vấn?', ['Hà']),
])
def test_short_roster_questions_keep_the_requested_roles_only(question, names):
    hit = chunk('\n'.join(f'Full Name: {name} | Role: {role} | Email: private@example.org'
                          for name, role in [('An', 'Supervisor'), ('Minh', 'Supervisor'),
                                             ('Lan', 'Leader'), ('Bình', 'Member'), ('Hà', 'Advisor')]))
    rows = table_passages([hit], question)
    assert [text.partition(' – ')[0] for _, text in rows] == names
    assert all(proof.quote in hit.content and 'Email' not in proof.quote for proof, _ in rows)


def test_short_roster_does_not_mix_tables_or_expand_a_filter():
    row = 'Chức vụ: Thành viên | Họ và tên: Mai'
    a, b = (chunk(f'[Báo cáo › Nhóm {name}]\n{row}') for name in ('A', 'B'))
    assert table_passages([a], 'Các thành viên trong tài liệu')[0][1] == 'Mai – Thành viên.'
    assert not table_passages([a, b], 'Các thành viên trong tài liệu')
    assert not table_passages([a], 'Các thành viên nhóm B trong tài liệu')
    assert not table_passages([a], 'Liệt kê các thành viên ở Hà Nội')


def test_arbitrary_labels_and_reordered_columns_are_bound_to_each_original_row():
    rows = ['Vật liệu: Tre | Chiều dài: 20 cm', 'Vật liệu: Gỗ | Chiều dài: 45 cm']
    hits = [chunk(rows[1], 1), chunk(rows[0])]
    passages = table_passages(hits, 'Liệt kê chiều dài và vật liệu trong bảng.')
    assert [quote.quote for quote, _ in passages] == rows
    assert 'Tre' in passages[0][1] and '20 cm' in passages[0][1]


def test_markdown_rows_carry_headers_and_preserve_empty_values():
    raw = '| Tên | Kích thước |\n| --- | ---: |\n| Hộp | 5 cm |\n| Khay | |'
    assert structured_sections(raw, None) == [
        ('', ['Tên: Hộp | Kích thước: 5 cm', 'Tên: Khay | Kích thước: [trống]'])]


def test_malformed_table_is_preserved():
    raw = 'Tên | Giá\n--- | ---\nHộp | 40 | sai'
    assert structured_sections(raw, None) == [('', raw.splitlines())]


def test_team_roster_keeps_leader_and_does_not_cite_private_columns():
    hit = chunk('Role: Advisor | Full Name: Nguyễn An | Email: a@example.org\n'
                'Role: Leader | Full Name: Lê Bình | Email: b@example.org\n'
                'Role: Member | Full Name: Mai Thu | Email: c@example.org')
    rows = table_passages([hit], 'Nhóm gồm những ai?')
    assert [text for _, text in rows] == ['Lê Bình – trưởng nhóm.', 'Mai Thu – thành viên.']
    assert all('@' not in quote.quote and quote.quote in hit.content for quote, _ in rows)


@pytest.mark.parametrize('question', ['Liệt kê vật liệu và chiều dài trên 30 cm.', 'Giá bao nhiêu?',
                                      'Liệt kê vật liệu và chi phí.'])
def test_unknown_fields_or_filters_require_semantic_reading(question):
    assert not table_passages([chunk('Vật liệu: Gỗ | Chiều dài: 45 cm')], question)


def test_never_merge_unrelated_tables():
    hits = [chunk(f'[Kho › {name}]\nTên: Bút | Số lượng: 8', i) for i, name in enumerate(('A', 'B'))]
    assert not table_passages(hits, 'Liệt kê tên và số lượng.')


def test_section_prefix_resolves_dotted_numbers_exactly():
    headings = tuple(Heading(1, n, n + ' vat lieu') for n in ('2.1', '2.10'))
    request = section_request('Theo mục 2.1, liệt kê tên và số lượng.')
    assert match_sections(request, headings) == headings[:1]


def test_question_echo_with_changed_punctuation_is_not_an_answer():
    quote = EvidenceQuote(chunk(''), 'Nhóm thực hiện gồm ba người.')
    validator = DocumentAnswerValidator((quote,), 1000, 'Nhóm gồm những ai?')
    with pytest.raises(ExecutionError):
        validator.validate('{"sections":[{"text":"Nhóm gồm những ai.","sources":[1]}]}')


@pytest.mark.parametrize('question', ['Những ai là Leader?', 'Những ai là thành viên?',
                                      'Nhóm A gồm những ai?', 'Liệt kê họ tên trưởng nhóm.'])
def test_filtered_questions_never_return_the_entire_roster(question):
    hit = chunk('Role: Leader | Full Name: Ngọc An\nRole: Member | Full Name: Gia Bình')
    assert not table_passages([hit], question)


def test_scoped_list_checks_row_count_and_projects_only_requested_columns():
    hits = [chunk('[Mục 1. Ban vận hành]\nHọ tên: Lan | Chức vụ: Thư ký | Email: lan@example.org\n'
                  'Họ tên: Huy | Chức vụ: Điều phối | Email: huy@example.org'),
            chunk('[Mục 2. Ban khác]\nHọ tên: Mai | Chức vụ: Thư ký')]
    question = 'Liệt kê họ tên và chức vụ của hai người trong Ban vận hành.'
    rows = table_passages(hits, question)
    assert [text for _, text in rows] == ['Họ tên: Lan, Chức vụ: Thư ký.', 'Họ tên: Huy, Chức vụ: Điều phối.']
    assert all('@' not in quote.quote for quote, _ in rows)
    assert not table_passages(hits, question.replace('hai', 'ba'))


def test_follow_up_resolves_the_same_section_and_preserves_the_full_name():
    hits = [chunk('[Mục 1. Ban kỹ thuật]\nHọ tên: Lê Hải | Chức vụ: Thư ký\nHọ tên: Võ Hà | Chức vụ: Trưởng ban'),
            chunk('[Mục 2. Ban khác]\nHọ tên: Nguyễn Hà | Chức vụ: Trưởng ban')]
    first = 'Ai làm thư ký ở Ban kỹ thuật?'
    follow = 'Thế trưởng ban đó là ai?'
    assert table_passages(hits, first)[0][1] == 'Lê Hải – Thư ký.'
    assert table_passages(hits, follow, first)[0][1] == 'Võ Hà – Trưởng ban.'
    assert not table_passages(hits, follow)
    assert not table_passages(hits, follow, 'Ai làm thư ký ở Tổ kỹ thuật?')
    assert not table_passages(hits + [chunk('[Mục 3. Ban kỹ thuật]\nHọ tên: Tú | Chức vụ: Trưởng ban')], follow, first)


def test_specialty_requires_a_matching_section_and_column():
    hit = chunk('[Tổ tư vấn]\nHọ tên: Đỗ Lan | Vai trò: Cố vấn | Chuyên môn: Kinh tế')
    question = 'Tổ tư vấn có ai phụ trách chuyên môn kinh tế?'
    assert 'Đỗ Lan' in table_passages([hit], question)[0][1]
    assert not table_passages([hit], question.replace('kinh tế', 'xây dựng'))


def test_monthly_totals_do_not_mix_periods_or_similar_regions():
    hits = [chunk(f'[Sổ kho › Mục 2. Sản phẩm tháng {month}]\nKho: Đông | Mới: {n} | Cũ: 2 | Tổng số: {n+2}')
            for month, n in [('01/2025', 6), ('11/2025', 9), ('01/2026', 15)]]
    question = 'Tháng 1 năm 2025 Đông có bao nhiêu sản phẩm mới và cũ?'
    rows = table_passages(hits, question)
    assert len(rows) == 1 and rows[0][0].hit is hits[0] and 'Mới: 6' in rows[0][1]
    assert not table_passages(hits, question.replace('Đông', 'Đông Bắc'))
    assert not table_passages(hits, question.replace('2025', '2024'))
    assert not table_passages(hits + hits[:1], question)


def test_an_unfinished_list_is_not_a_valid_answer():
    quote = EvidenceQuote(chunk(''), 'Ban có hai người là An và Bình.')
    validator = DocumentAnswerValidator((quote,), 1000, 'Ban gồm những ai?')
    with pytest.raises(ExecutionError):
        validator.validate('{"sections":[{"text":"Ban có hai người như sau:","sources":[1]}]}')
