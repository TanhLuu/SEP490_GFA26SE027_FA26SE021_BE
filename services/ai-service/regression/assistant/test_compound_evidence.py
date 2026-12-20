from types import SimpleNamespace

import pytest

from app.core.errors import ExecutionError
from app.features.assistant.compound_evidence import (
    PassageIds, compound_passages, multipart, paragraphs, select_passages,
)


def chunk(text, doc=1):
    return SimpleNamespace(document_id=doc, content=text)


def test_year_columns_are_bound_to_their_own_header():
    header = "Cột A: Hạng mục | Cột B: 2022 | Cột C: 2019"
    line = "Cột A: Học phí | Cột B: 500 đồng | Cột C: 200 đồng"
    assert list(paragraphs(chunk(header + "\n" + line))) == [
        (header + "\n" + line, "Học phí — 2022: 500 đồng; 2019: 200 đồng")]
    assert not list(paragraphs(chunk(line)))
    assert not list(paragraphs(chunk(header + "\n" + line.replace("Cột C", "Cột D"))))


def test_distinct_documents_with_similar_terms_keep_separate_proof():
    places = ["Cơ sở phía bắc lưu hồ sơ trong 16 ngày.", "Cơ sở phía nam lưu hồ sơ trong 38 ngày."]
    hits = [chunk(text, i) for i, text in enumerate(places)]
    rows = select_passages(hits, "Thời hạn lưu hồ sơ của cơ sở phía bắc và cơ sở phía nam", 5)
    assert {q.hit.document_id: q.quote for q, _ in rows} == dict(enumerate(places))


def test_does_not_claim_coverage_of_unrelated_source():
    q = "Cơ sở phía bắc lưu hồ sơ bao nhiêu ngày, còn cơ sở phía nam áp dụng quy định nào?"
    hits = [chunk("Cơ sở phía bắc lưu hồ sơ trong 16 ngày."), chunk("Cơ sở phía nam lưu hồ sơ trong 38 ngày."),
            chunk("Tài liệu bổ sung về lễ hội.", 2), chunk("Thời điểm mùa mưa.", 2)]
    assert multipart(q)
    assert not compound_passages(hits, q, 4)


@pytest.mark.parametrize("raw", ['{"ids":[0]}','{"ids":[3]}','{"ids":[true]}','{"ids":["2"]}','{"ids":[1],"text":"x"}'])
def test_ranker_cannot_create_sources_or_write_answer(raw):
    with pytest.raises(ExecutionError):
        PassageIds(2).validate(raw)


def test_english_dates_are_normalized_only_for_valid_calendar_dates():
    from app.features.assistant.compound_evidence import numeric_dates
    assert numeric_dates("Arrive 9 May 2028.") == "Arrive 09/05/2028."
    assert numeric_dates("31 June 2025") == "31 June 2025"


def test_monetary_questions_are_not_answered_with_equipment_details():
    from app.features.assistant.requested_fact import missing_fact
    question = "Giá mua một máy quét và ngân sách thay thế đã duyệt là bao nhiêu?"
    hits = [chunk("Máy quét được lắp đặt tại cơ sở phía đông theo phiếu 1234.")]
    assert missing_fact(question, hits)
    assert not missing_fact(question, hits + [chunk("Chi phí mua dự kiến là 8 triệu đồng.")])


def test_translation_values_cannot_be_assigned_to_the_wrong_record():
    from app.features.assistant.compound_evidence import TranslateRows
    from app.features.assistant.document_evidence import DocumentAnswerValidator, EvidenceQuote
    quotes = tuple(EvidenceQuote(chunk(s), s) for s in (
        'The goods are stored for 48 days.', 'Repairs take 14 hours.'))
    validator = TranslateRows(DocumentAnswerValidator(quotes, 1000, "Thời hạn là gì?", translating=True))
    with pytest.raises(ExecutionError):
        validator.validate('{"1":"Hàng được lưu trong 14 ngày.", "2":"Việc sửa chữa mất 48 giờ."}')
    with pytest.raises(ExecutionError):
        validator.validate('{"1":"Hàng được lưu trong 48 ngày."}')


def test_storage_size_question_requires_capacity_evidence():
    from app.features.assistant.requested_fact import missing_fact
    question = "Máy chủ dự phòng có bao nhiêu terabyte?"
    hits = [chunk("Cụm máy chủ dự phòng đặt tại Hà Nội.")]
    assert missing_fact(question, hits)
    assert not missing_fact(question, hits + [chunk("Storage capacity: 15 TB.")])


def test_never_take_a_column_from_another_year():
    header = "Cột A: Năm | Cột B: 2024 | Cột C: 2024"
    line = "Cột A: Chi phí | Cột B: 200 | Cột C: 300"
    assert not list(paragraphs(chunk(header + "\n" + line)))


async def test_empty_model_selection_must_not_drop_two_matching_schedule_entries():
    from app.features.assistant.compound_evidence import rerank
    from app.features.assistant.document_evidence import EvidenceQuote

    async def empty(*args, **kwargs):
        return SimpleNamespace(content='{"ids":[]}')

    from uuid import uuid4
    rows = ["Lịch bảo trì bắt đầu lúc 08:30.", "Thời gian kiểm định là 45 phút.",
            "Bộ phận nhân sự quản lý hồ sơ."]
    passages = [(EvidenceQuote(chunk(text), text), text) for text in rows]
    result = await rerank(SimpleNamespace(execute=empty),
                          SimpleNamespace(tenant_id=uuid4(), correlation_id=str(uuid4())),
                          "Lịch bảo trì bắt đầu lúc nào và thời gian kiểm định là bao lâu?",
                          passages, 8192)
    assert [text for _,text in result] == rows[:2]


def test_keep_names_in_their_original_translated_row():
    from app.features.assistant.compound_evidence import protect_names, TranslateRows
    from json import loads
    text, names = protect_names("A visit to Cedar Island with Alan Smith.")
    assert text == "A visit to ZX1Z with ZX2Z."
    validator = TranslateRows(SimpleNamespace(quotes=[1], validate=loads), {"1": names})
    result = validator.validate('{"1":"Đi tới ZX1Z cùng ZX2Z."}')
    assert result['sections'][0]['text'] == "Đi tới Cedar Island cùng Alan Smith."
    with pytest.raises(ExecutionError):
        validator.validate('{"1":"Đi tới ZX1Z."}')


def test_separate_parts_of_search_hint_are_retained():
    from app.features.assistant.compound_evidence import relevant_english
    records = [(None, s) for s in ["Registration deadline is tomorrow.",
                                  "Visit the ticket office.", "Camera calibration takes 20 minutes."]]
    assert relevant_english(records, "Registration deadline and camera calibration") == {0, 2}


@pytest.mark.asyncio
async def test_contrasting_identifiers_keeps_both_kinds_per_source():
    from app.features.assistant.compound_evidence import rerank
    from app.features.assistant.document_evidence import EvidenceQuote
    rows = [(EvidenceQuote(chunk(t, i), t), t) for i in range(3)
            for t in (f"Mã tra cứu là AB{i}.", f"Mã thiết bị là CD{i}.", "Hạn kiểm định là 4 năm.")]
    selected = await rerank(None, None, "Phân biệt mã tra cứu và mã thiết bị.", rows, 1024)
    assert len(selected) == 6
    assert all(t.startswith("Mã") for _, t in selected)


@pytest.mark.asyncio
async def test_boundary_date_keeps_both_policies():
    from app.features.assistant.compound_evidence import rerank
    from app.features.assistant.document_evidence import EvidenceQuote
    rows = [(EvidenceQuote(chunk(t), t), t) for t in (
        "Xin đổi vé trước ngày 10/06/2028 được miễn phí.",
        "Xin đổi vé từ ngày 10/06/2028 phải nộp phí.")]
    result = await rerank(None, None, "Xin đổi vé ngày 09/06/2028 và ngày 10/06/2028 khác nhau ra sao?", rows, 1024)
    assert result == rows


def test_keep_both_identifiers_per_file_before_global_limit():
    query = "Phân biệt mã lưu trữ và mã tài sản của ba khu vực trong hồ sơ kiểm định mới."
    hits = [chunk(t,i) for i in range(3) for t in (
        f"Mã lưu trữ trong hồ sơ kiểm định là ST{i}.",
        f"Mã tài sản niêm yết là AC{i}.",
        f"Hồ sơ kiểm định mới của khu vực được lập năm 202{i}.")]
    selected = select_passages(hits, query, 6)
    assert len(selected) == 6
    for i in range(3):
        assert {t.split()[-1] for q,t in selected if q.hit.document_id==i} == {f"ST{i}.",f"AC{i}."}


def test_distinct_fields_retain_separate_roles_and_locations():
    from app.features.assistant.compound_evidence import distinct_fields
    rows = [(None, "The lab is led by Ben Smith."), (None, "The lab is located in Austin."),
            (None, "Contact the supervisor if a label is missing.")]
    assert distinct_fields(rows, "Ai phụ trách và phòng thí nghiệm nằm ở đâu?", False) == rows[:2]
    assert not distinct_fields(rows + [(None,"The office is located in London.")],
                               "Ai phụ trách và phòng thí nghiệm nằm ở đâu?", False)
    assert not distinct_fields(rows, "Email người phụ trách là gì?", True)


def test_deadline_translation_preserves_reference_and_valid_date():
    from app.features.assistant.compound_evidence import translation_input
    text, _ = translation_input("Send the inspection report by 15 March 2029 using reference RV65.")
    assert "chậm nhất ngày 15/03/2029" in text
    assert "RV65" in text


def test_place_name_alone_cannot_answer_latitude_and_longitude():
    from app.features.assistant.requested_fact import missing_fact, relevant_fact
    query = "Cho biết tọa độ theo kinh độ và vĩ độ của khu triển lãm."
    assert missing_fact(query,[chunk("The exhibition is at Silver Park.")])
    assert not relevant_fact(query, ["Silver Park, London"])
    for value in ["51.5072, -0.1276", "Latitude 51°30′", "Không công bố tọa độ."]:
        assert not missing_fact(query,[chunk(value)])
        assert relevant_fact(query,[value])


def test_deadline_is_inclusive_but_earlier_cutoff_stays_exclusive():
    from app.features.assistant.compound_evidence import preserve_qualifiers
    result = "Phải nộp trước ngày 21/10/2029."
    assert preserve_qualifiers("Apply by 21/10/2029.", result) == "Phải nộp chậm nhất ngày 21/10/2029."
    assert preserve_qualifiers("Apply before 21/10/2029.", result) == result


def test_exact_duration_keeps_subject_and_conditions_but_never_erases_exceptions():
    from app.features.assistant.compound_evidence import preserve_qualifiers
    source = "Materials remain stable for 36 hours at room temperature."
    assert preserve_qualifiers(source, "Sai chủ thể.") == "Vật liệu ổn định trong 36 giờ ở nhiệt độ phòng."
    assert preserve_qualifiers(source[:-1]+", except in sunlight.", "Có ngoại lệ.") == "Có ngoại lệ."
    assert preserve_qualifiers(source.replace("remain","do not remain"), "Không ổn định.") == "Không ổn định."


def test_approval_that_echoes_the_review_instructions_is_invalid():
    from json import dumps
    from app.features.assistant.claim_review import ClaimCheck, _PROMPT
    with pytest.raises(ExecutionError):
        ClaimCheck().validate(dumps(dict(meaning=_PROMPT.instruction, support="YES", unsupported_detail="NONE")))


@pytest.mark.asyncio
@pytest.mark.parametrize("preposition", ["by","before"])
async def test_deadline_review_uses_source_and_respects_negative_verdict(monkeypatch, preposition):
    from json import dumps
    from app.features.assistant import claim_review
    from app.features.assistant.document_evidence import EvidenceQuote

    async def evaluate(execution, command, window, prompt, messages, schema, validator):
        expected = claim_review._DEADLINE_CHECK if preposition == "by" else claim_review._PROMPT
        assert prompt is expected
        return {"support": "NO", "unsupported_detail": "changed date"}

    monkeypatch.setattr(claim_review, "_evaluate", evaluate)
    proof = [EvidenceQuote(chunk("Report"), f"Submit {preposition} 12/02/2029.")]
    result = dumps({"sections": [{"text": "Nộp chậm nhất ngày 13/02/2029.", "sources": [1]}]})
    with pytest.raises(ExecutionError):
        await claim_review.check_claims(None, None, result, proof, 1024)


def test_retention_must_begin_at_the_named_event():
    from app.features.assistant.compound_evidence import retention_statement
    source = "Retain original invoices for 8 months after approval."
    assert retention_statement(source) == "Lưu giữ bản gốc hóa đơn trong 8 tháng kể từ khi phê duyệt."
    assert retention_statement(source.replace("after", "before")) is None
    assert retention_statement(source[:-1] + " unless disputed.") is None
    assert retention_statement("Never " + source) is None


def test_subquestions_are_bounded_and_do_not_expand_short_queries():
    from app.features.assistant.compound_evidence import subquestions
    assert not subquestions("Ai phụ trách?")
    query = "Cho biết tên người phụ trách; địa điểm tiếp nhận hồ sơ; thời gian làm việc; hồ sơ cần mang; tên đơn vị ký."
    parts = subquestions(query)
    assert len(parts)==4
    assert all(part in query for part in parts)


def test_ranking_preserves_repeated_attribute_from_a_second_document():
    hits = [chunk(f"Hội đồng xét cấp phép hoạt động tại địa điểm số {i}.", 1) for i in range(5)]
    hits.append(chunk("Hội đồng xét cấp phép hoạt động tại Nam Định.", 2))
    result=select_passages(hits,"Hội đồng xét cấp phép hoạt động tại địa điểm nào?",2)
    assert {e.hit.document_id for e,_ in result} == {1,2}


@pytest.mark.asyncio
@pytest.mark.parametrize("linked", [True,False])
async def test_rejected_translation_batch_requires_independent_support(monkeypatch,linked):
    import json
    from app.core.errors import ErrorCode
    from app.features.assistant import compound_evidence as module
    quotes = [module.EvidenceQuote(chunk(text),text) for text in (
        "The notice is valid for 6 days.", "Unless revised." if linked else "The vessel leaves at noon.")]
    sections=[dict(text="Sáu ngày.",sources=[1]),dict(text="Không xác minh được.",sources=[2])]
    async def review(execution,command,answer,proof,window):
        assert proof is quotes
        if json.loads(answer)['sections'] != sections[:1]:
            raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
    monkeypatch.setattr(module, 'check_claims',review)
    args=(None,None,json.dumps(dict(sections=sections)),quotes,8192)
    if linked:
        with pytest.raises(ExecutionError):
            await module.review_translation(*args)
    else:
        assert await module.review_translation(*args)==sections[:1]


def test_legacy_year_table_preserves_column_order_and_stops_at_different_width():
    from app.documents.legacy_doc import preserve_year_tables

    text = "Tên\t2029\t2027\t\nHọc phí\t40 đồng\t30 đồng\t\nGhi chú\tCuối kỳ\nA\tB\tC\n"
    assert preserve_year_tables(text) == (
        "Cột A: Tên | Cột B: 2029 | Cột C: 2027\n"
        "Cột A: Học phí | Cột B: 40 đồng | Cột C: 30 đồng\n"
        "Ghi chú\tCuối kỳ\nA\tB\tC\n"
    )


@pytest.mark.parametrize("header", ["Tên\t2027\t2027", "Tên\tNăm nay\tNăm sau", "Tên\t\t2027"])
def test_legacy_year_table_ignores_ambiguous_headers(header):
    from app.documents.legacy_doc import preserve_year_tables

    text = header + "\nHọc phí\t40 đồng\t30 đồng\n"
    assert preserve_year_tables(text) == text


def test_technical_terms_do_not_allow_english_sentences():
    from app.core.vietnamese_policy import is_vietnamese_prose

    assert is_vietnamese_prose("Mỗi cabin có thể vận chuyển bao nhiêu pallet?")
    assert not is_vietnamese_prose("How many pallets fit in a cabin?")


def test_assignment_beats_incidental_role_but_ambiguous_assignments_go_to_reranking():
    from app.features.assistant.compound_evidence import distinct_fields

    rows = [(None, t) for t in (
        "The team is led by Sam.", "A coordinator checks the printer.", "The lab is located in Rome."
    )]
    question = "Ai phụ trách và địa điểm ở đâu?"
    assert distinct_fields(rows, question, False) == [rows[0], rows[2]]
    assert not distinct_fields(rows + [(None, "The lab is led by John.")], question, False)


def test_delay_and_registration_are_not_a_table_of_durations():
    from app.features.assistant.compound_evidence import distinct_fields

    rows = [(None, t) for t in (
        "Maximum minutes per session | 45", "Registration opens at noon.", "Report delays within 20 minutes."
    )]
    assert distinct_fields(rows, "Khi nào mở đăng ký và cần báo chậm trễ sau bao lâu?", False) == rows[1:]
