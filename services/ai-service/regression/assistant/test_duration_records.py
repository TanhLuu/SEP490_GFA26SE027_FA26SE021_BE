from types import SimpleNamespace

import pytest

from app.features.assistant.lookup_evidence import duration_record


QUESTION = "Tại kho 122, hàng được giữ trong bao lâu và khi cháy thì phải sơ tán trong bao nhiêu phút?"
LINE = "Kho 122 lưu hàng trong 24 giờ. Khi cháy, phải sơ tán trong 10 phút."
NEXT = LINE.replace("122", "123").replace("24 giờ", "48 giờ")


def match(question=QUESTION, lines=(LINE, NEXT)):
    hits = [SimpleNamespace(content=line, document_id=1) for line in lines]
    return duration_record(hits, question)


def test_both_fields_come_from_the_same_numbered_record():
    [(quote, text)] = match()
    assert quote.quote == text == LINE


@pytest.mark.parametrize("question", [
    QUESTION.replace("122", "12"),
    QUESTION.replace("cháy", "lũ"),
    QUESTION.replace("phút", "ngày"),
    QUESTION.replace("bao lâu", "bao nhiêu phút"),
    QUESTION.replace("kho 122", "kho 122 hoặc kho 123"),
])
def test_unverified_fields_must_go_through_normal_review(question):
    assert not match(question)


def test_disagreement_or_exception_prevents_literal_answer():
    assert not match(lines=(LINE, LINE.replace("24 giờ", "48 giờ")))
    assert not match(lines=(LINE, NEXT, "Ngoại lệ cho kho 122 vào cuối tuần."))


def test_a_correct_number_with_the_wrong_unit_cannot_be_published():
    from app.features.assistant.document_evidence import same_record_measurements

    source = "Store 182 keeps goods for 24 hours. Delivery takes 30 minutes."
    translated = "Kho 182 giữ hàng trong 24 giờ. Giao hàng mất 30 phút."
    assert same_record_measurements(source, translated)
    assert not same_record_measurements(source, translated.replace("phút", "giờ"))
    assert not same_record_measurements(source, translated.replace("182", "183"))
    assert not same_record_measurements(source, translated.split(".")[0])


def test_numbered_explanations_retain_conditional_sentences_from_the_original():
    from app.features.assistant.lookup_evidence import numbered_explanation, parallel_record

    question = "Giải thích quy định nhận hàng tại kho 214."
    record = "Warehouse 214 receives stock on Monday. In case of a holiday, come on Tuesday."
    hit = SimpleNamespace(content=record + "\n" + record.replace("214", "215"), document_id=1)
    assert parallel_record([hit], numbered_explanation(question)).quote == record
    assert not numbered_explanation("Giải thích sự khác nhau giữa kho 214 và kho 215.")
    assert not parallel_record([hit], "21")
    assert not parallel_record([hit], numbered_explanation("Giải thích trạm 214."))
    assert not numbered_explanation("Giải thích vì sao phải chờ 214 giờ.")


def test_label_translation_requires_an_explicit_match_in_both_languages():
    from app.features.assistant.attribute_evidence import translate_record_label

    source = "Warehouse 71 holds goods for 48 hours."
    text = "Warehouse 71 giữ hàng trong 48 giờ."
    assert translate_record_label(source, "Giải thích kho 71", text) == "Kho 71 giữ hàng trong 48 giờ."
    for question in ("Giải thích kho 712", "Giải thích trạm 71"):
        assert translate_record_label(source, question, text) == text


def test_english_record_without_articles_is_recognized():
    from app.features.assistant.english_terms import english_prose

    assert english_prose("Goods must be returned within 5 days.")
    assert not english_prose("Kho 121 lưu hàng trong 24 giờ.")

def test_measurements_preserve_signs_percentages_and_physical_units():
    from app.features.assistant.document_evidence import same_record_measurements

    source = "Room 43 stores 20 kg at -5 °C and 40% humidity for 30 seconds."
    text = "Phòng 43 lưu 20 kg ở −5°C và độ ẩm 40 % trong 30 giây."
    assert same_record_measurements(source, text)
    for original, changed in [("−", ""), ("%", ""), ("kg", "g"), ("°C", "°F"), ("giây", "phút")]:
        assert not same_record_measurements(source, text.replace(original, changed))
