import json
from types import SimpleNamespace

import pytest

from app.core.errors import ExecutionError
from app.features.assistant.answer_verification import AnswerReviewValidator, review_messages
from app.features.assistant.document_evidence import EvidenceQuote
from app.features.assistant.policy_evidence import exact_policy_passages, group_discount_answer


RULE = ('Doanh nghiệp đăng ký từ 8 người trở lên được giảm 12% phí tham dự. '
        'Ưu đãi này chỉ dành cho hội viên chính thức.')


@pytest.mark.parametrize(('question', 'expected'), [
    ('Hội viên đăng ký đúng 8 người có được giảm không?', 'Có,'),
    ('Hội viên đăng ký 7 người có được giảm không?', 'Không được giảm'),
    ('Khách ngoài hội đăng ký 10 người có được giảm 12% không?', 'Không được giảm'),
])
def test_group_conclusion_uses_the_actual_threshold_and_audience(question, expected):
    (proof, answer), = group_discount_answer(question, [SimpleNamespace(content=RULE)])
    assert answer.startswith(expected)
    assert proof.quote == RULE and RULE in answer


def test_extra_conditions_prevent_automatic_conclusion():
    question = 'Hội viên đăng ký đúng 8 người có được giảm không?'
    hit = SimpleNamespace(content=RULE + ' Không áp dụng nếu đóng tiền muộn.')
    assert not group_discount_answer(question, [hit])
    assert not group_discount_answer(question, [hit, hit])


def test_same_day_refund_and_contact_use_the_supplied_policy():
    cutoff = 'Hủy từ ngày 21/08/2028 trở đi không được hoàn phí.'
    contact = 'Phụ trách hoàn phí là bà Trần Anh Thư.'
    hits = [SimpleNamespace(content=cutoff + ' ' + contact)]
    assert exact_policy_passages(hits, 'Tôi hủy đúng ngày 21/08/2028 thì được hoàn bao nhiêu?')[0][1] == cutoff
    assert not exact_policy_passages(hits, 'Tôi hủy đúng ngày 21/09/2028 thì được hoàn bao nhiêu?')
    assert exact_policy_passages(hits, 'Tôi liên hệ ai để được hoàn phí?')[0][1] == contact


def test_review_cannot_invent_a_title_or_change_the_original_fact():
    fact = 'Phụ trách hoàn phí là bà Trần Anh Thư.'
    evidence = EvidenceQuote(None, '[Quy định]\nMột điều khoản khác. ' + fact)
    validator = AnswerReviewValidator((evidence,))
    assert '[Quy định]' not in review_messages('Ai phụ trách?', [evidence])[-1].content

    def validate(text):
        return json.loads(validator.validate(json.dumps({
            'verdict': 'SUPPORTED', 'passages': [{'source': 1, 'quote': text}]})))

    assert validate('[Quy định]\n' + fact)['passages'][0]['quote'] == fact
    with pytest.raises(ExecutionError):
        validate('[Văn bản khác]\n' + fact)
    with pytest.raises(ExecutionError):
        validate('[Quy định]\n' + fact.replace('Thư', 'Linh'))


def test_headerless_fee_lookup_requires_the_matching_year_and_company():
    row = 'Cột A: Công ty Mộc Lan | Cột B: 980.000 đồng'
    hit = SimpleNamespace(content='Quy định hội phí năm 2028.\n' + row +
                          '\nCột A: Công ty Hồng Hà | Cột B: 560.000 đồng')
    question = 'Công ty Mộc Lan đóng hội phí năm 2028 bao nhiêu?'
    assert exact_policy_passages([hit], question)[0][1] == row
    assert not exact_policy_passages([hit], question.replace('2028', '2029'))
    assert not exact_policy_passages([hit], question.replace('Mộc Lan', 'Mộc'))
