import json
from types import SimpleNamespace

from unittest.mock import AsyncMock

import pytest

from app.core.vietnamese_policy import is_vietnamese_prose
from app.features.assistant import structured_reading as reading
from app.features.assistant.requested_fact import relevant_fact
from app.features.assistant.structured_reading import (
    attributed_answer, cover_parts, question_parts, exact_measurements, normalize_terms, numeric_row, preserves_scope, records, record_vectors, select_records, workflow_lines,
)


@pytest.mark.parametrize("label", ["p50", "p95", "p99.9", "P99"])
def test_accepts_percentiles_in_vietnamese(label):
    assert is_vietnamese_prose(f"Độ trễ {label} là bao nhiêu?")
    assert not is_vietnamese_prose(f"What is the latency at {label}?")


def test_rank_keeps_original_labels_and_drops_private_or_duplicate_rows():
    row = "Region: Central | Temperature: 35 | Humidity: 78"
    hit = SimpleNamespace(content=f"[Weather › Observations]\n{row}\n{row}\nAccount: x@example.com | Value: 10")
    pool = tuple(records([hit]))
    assert [(q.hit, q.quote) for q in pool] == [(hit, row)]


def test_missing_vectors_or_unrelated_rows_do_not_authorize_an_answer():
    pool = ("row1", "row2")
    assert select_records(pool, [[1, 0], [1, 0]], 2) == ()
    assert select_records(pool, [[1, 0], [0, 1], [-1, 0]], 2) == ()
    assert select_records(pool, [[1, 0], [0, 1], [1, 0]], 1) == ("row2",)


@pytest.mark.parametrize("ids", [[], [-1], [False], [3], [1, 3], "1"])
def test_generated_sources_must_reference_the_selected_pool(ids):
    assert not attributed_answer({"answer": "Có", "sources": ids}, ("a", "b"))


def test_joint_claim_keeps_all_distinct_citations():
    result = attributed_answer({"answer": "Đã đủ", "sources": [2, 1, 2]}, ("a", "b"))
    assert result == ("Đã đủ", ("b", "a"))


def test_preserve_numeric_columns_and_units_without_ambiguous_row_selection():
    row = SimpleNamespace(quote="Region: East | VUs: 31 | p95 (ms): 43 | p99 (ms): 55")
    question = "Số người dùng ảo, p95 và p99 là bao nhiêu?"
    assert numeric_row([row], question) == ((row, "Số người dùng ảo: 31. p95: 43 ms. p99: 55 ms."),)
    assert not numeric_row([row, row], question)
    assert not numeric_row([row], question + " và p90?")
    assert not numeric_row([row], "Tính chênh lệch giữa p95 và p99.")


def test_policy_question_cannot_be_answered_by_an_isolated_identifier():
    field = '• Program Code: SX302'
    assert not relevant_fact('Chương trình có hỗ trợ đổi hàng không?', iter([field]))
    assert relevant_fact('Mã chương trình là gì?', [field])
    assert relevant_fact('Chương trình có hỗ trợ đổi hàng không?', [field, 'Returns are supported.'])


def test_version_control_terms_still_require_vietnamese_prose():
    assert is_vietnamese_prose('Nhánh main và nhánh develop khác nhau như thế nào?')
    assert not is_vietnamese_prose('How do I use the main branch?')


def test_result_metrics_do_not_reverse_failed_and_pending():
    row = SimpleNamespace(quote='Run: A | Passed: 19 | Pending: 16 | Failed: 3 | Test cases: 38')
    data = numeric_row([row], 'Đạt, thất bại, đang chờ trên tổng số bao nhiêu?')
    assert data[0][1] == 'Đạt: 19. Đang chờ: 16. Thất bại: 3. Tổng số ca: 38.'


def test_numeric_output_with_units_passes_the_language_policy():
    assert is_vietnamese_prose('Số người dùng ảo: 32. p95: 45 ms. p99: 71 ms.')
    assert is_vietnamese_prose('AA và SA sử dụng trang quản trị.')


def test_no_confusion_between_round_and_service_totals():
    rows = [SimpleNamespace(quote=f'Round: Round {i} | Passed: {i} | Failed: 5') for i in range(1, 4)]
    assert exact_measurements(rows, 'Vòng thứ hai có mấy ca đạt và thất bại?') == (rows[1],)
    assert not exact_measurements(rows, 'Có mấy ca đạt và thất bại?')


def test_consecutive_steps_stay_in_order_and_stop_at_a_new_procedure():
    lines = ['1. Open the form.', '2. Submit the form.', '1. Open the receipt.', 'Notes']
    assert list(workflow_lines(lines)) == ['\n'.join(lines[:2]), *lines[2:]]


def test_each_is_not_an_aggregate_even_if_both_limits_are_numerically_equal():
    source = 'Packages must weigh at most 15 kg each.'
    assert not preserves_scope(source, 'Tổng khối lượng tối đa là 15 kg.')
    assert preserves_scope(source, 'Mỗi kiện tối đa 15 kg.')
    assert preserves_scope('Each set has a total capacity of 4 GB.', 'Mỗi bộ có tổng dung lượng 4 GB.')


def test_technical_terms_preserve_adjacent_names_and_values():
    assert normalize_terms('AI assistant Orion 7') == 'trợ lý AI Orion 7'
    assert normalize_terms('API contracts (Swagger)') == 'hợp đồng API (Swagger)'


@pytest.mark.parametrize('original, wrong, right', [
    ('The question is not counted.', 'Câu hỏi bị trừ lượt.', 'Câu hỏi không bị trừ lượt.'),
    ('There is no charge.', 'Khách phải trả phí.', 'Khách không cần trả phí.'),
    ('Users must not share the file.', 'Người dùng chia sẻ tệp.', 'Người dùng không được chia sẻ tệp.'),
])
def test_negative_obligations_cannot_be_reversed(original, wrong, right):
    assert not preserves_scope(original, wrong)
    assert preserves_scope(original, right)


@pytest.mark.asyncio
async def test_embedding_variants_stay_bounded_and_return_only_original_records():
    paragraph = 'The coastal team handles submissions and reviews. The inland team does not process these requests.'
    pool = [SimpleNamespace(hit=SimpleNamespace(content=f'[Operations › Regional offices {i}]'),
                            quote=paragraph) for i in range(16)]
    async def embed(tenant, texts):
        assert tenant == 'authorized' and len(texts) == 32
        return 'model', [[1.0, 0.0] for _ in texts]
    service = SimpleNamespace(embed_with_model=AsyncMock(side_effect=embed))
    vectors = await record_vectors(service, 'authorized', 'Ai xử lý yêu cầu?', pool)
    assert len(vectors) == 17
    assert select_records(pool, vectors, 1)[0].quote == paragraph
    service.embed_with_model.assert_awaited_once()


def test_penalty_requires_its_own_evidence_even_if_a_budget_is_available():
    question = 'Tiền phạt mỗi ngày là bao nhiêu?'
    assert not relevant_fact(question, ['The project budget is 950 euros.'])
    assert relevant_fact(question, ['A daily penalty of 5 euros applies.'])
    assert relevant_fact(question, ['Không có tiền phạt.'])


def test_secondary_records_must_clear_relevance_threshold_individually():
    vectors = [[1, 0], [.41, .91], [.39, .92]]
    assert select_records(("primary", "other"), vectors, 2) == ("primary",)


def test_item_count_is_not_the_frequency_of_an_operation():
    source = "Three departments share a ledger. The entry is posted exactly once."
    assert not preserves_scope(source, "Bút toán được ghi ba lần.")
    assert preserves_scope(source, "Ba phòng ban dùng chung sổ, bút toán chỉ ghi một lần.")


def test_usage_translation_requires_counting_context():
    assert normalize_terms("Không được tính toán.", "The request is not counted.") == "không bị tính lượt."
    assert normalize_terms("Không được tính toán.", "Unknown coefficient.") == "Không được tính toán."


def test_multi_role_steps_cannot_drop_or_swap_actors():
    source = "1. QA: Check the item.\n2. PM: Authorize delivery."
    assert not preserves_scope(source, "Nhân viên duyệt giao hàng.")
    assert not preserves_scope(source, "1. PM: Kiểm tra hàng.\n2. QA: Duyệt giao hàng.")
    assert preserves_scope(source, "1. QA: Kiểm tra hàng.\n2. PM: Duyệt giao hàng.")


def test_split_distinct_questions_but_not_lists_or_unbounded_input():
    assert question_parts("Ai được cấp thẻ? Khi nào cần đổi thẻ?") == [
        "Ai được cấp thẻ", "Khi nào cần đổi thẻ"]
    assert question_parts("Màu, kích cỡ và khối lượng của mỗi hộp?") == []
    assert question_parts("Ai có quyền phê duyệt? " * 12) == []


def test_add_evidence_for_secondary_question_only_when_context_matches():
    group = [("primary", [1, 0]), ("second", [.92, .39]), ("unrelated", [0, 1])]
    assert cover_parts(group, [1, 0], [[.92, .39], [0, 1]], ("primary",), 3) == ("primary", "second")
    assert cover_parts(group, [1, 0], [[.6, .8]], ("primary",), 1) == ("primary",)


@pytest.mark.asyncio
@pytest.mark.parametrize('identity', ['current', 'changed'])
async def test_query_reuse_requires_same_model_identity(identity):
    service = SimpleNamespace(embed_with_model=AsyncMock(return_value=('model', identity, [[.5, .5]])))
    record = SimpleNamespace(hit=SimpleNamespace(content='Text'), quote='One record.')
    previous = ('model', 'current', [[1, 0]])
    result = await record_vectors(service, 'tenant', 'Ai là người ký biên bản?', [record], previous=previous)
    service.embed_with_model.assert_awaited_once_with('tenant', [record.quote], with_identity=True)
    assert result == ([[1, 0], [.5, .5]] if identity == 'current' else ())


def test_rejection_requires_explicit_refusal():
    source = 'An unsigned form is rejected.'
    assert not preserves_scope(source, 'Hồ sơ chưa ký không được xử lý.')
    assert preserves_scope(source, 'Hồ sơ chưa ký bị từ chối.')


def test_percentile_without_units_falls_back_without_assuming_milliseconds():
    row = SimpleNamespace(quote="VUs: 35 | p95: 20 | p99: 32")
    assert not numeric_row([row], "Số người dùng ảo, p95 và p99 là bao nhiêu?")


@pytest.mark.parametrize("text", [
    "Cảm biến Arcturus và Helios đo được bao xa?",
    "Sản phẩm Mariner có còn được bảo hành không?",
    "Thiết bị Orpheus có công suất bao nhiêu?",
])
def test_product_names_in_vietnamese_questions(text):
    assert is_vietnamese_prose(text)


@pytest.mark.parametrize("text", [
    "Thiết bị Orpheus can you explain?",
    "Cảm biến Arcturus và how to configure it?",
    "Can you describe this product?",
])
def test_product_names_do_not_allow_english_questions(text):
    assert not is_vietnamese_prose(text)


def test_personal_name_cannot_be_shortened_or_swapped_in_translation():
    source = 'Người ký là bà Trần Lam Anh.'
    assert preserves_scope(source, 'Bà Trần Lam Anh ký.')
    assert not preserves_scope(source, 'Bà Trần Lam ký.')
    assert not preserves_scope(source, 'Bà Trần Anh Lam ký.')


@pytest.mark.asyncio
@pytest.mark.parametrize("foreign_first", [False, True])
async def test_mixed_sources_keep_original_citation_positions(monkeypatch, foreign_first):
    local = reading.EvidenceQuote(SimpleNamespace(document_id=1), "Cửa hàng đóng vào ngày thứ hai.")
    foreign = reading.EvidenceQuote(SimpleNamespace(document_id=2), "The shop opens on Tuesday.")
    proof = (foreign, local) if foreign_first else (local, foreign)
    result = SimpleNamespace(content=json.dumps({
        "sections": [{"text": "Cửa hàng mở vào thứ ba.", "sources": [1]}]}))
    translator = AsyncMock(return_value=result)
    verifier = AsyncMock()
    monkeypatch.setattr(reading, "translate", translator)
    monkeypatch.setattr(reading, "check_claims", verifier)
    monkeypatch.setattr(reading, "context_window", AsyncMock(return_value=8192))
    rows = await reading.translate_structured(SimpleNamespace(execution=None), None,
                                              "Cửa hàng mở và đóng vào ngày nào?", proof)
    assert translator.await_args.args[4] == {"1": foreign.quote}
    assert rows[proof.index(local)] == (local, local.quote)
    assert rows[proof.index(foreign)] == (foreign, "Cửa hàng mở vào thứ ba.")
    verifier.assert_awaited_once()
    checked = json.loads(verifier.await_args.args[2])
    assert [row["sources"] for row in checked["sections"]] == [[1], [2]]


@pytest.mark.parametrize("unit", ["W", "kWh", "MHz", "mA", "°C"])
def test_physical_units_allowed_after_measurements_only(unit):
    assert is_vietnamese_prose(f"Giá trị đo được là 73 {unit}.")
    assert not is_vietnamese_prose(f"The measurement is 73 {unit}.")


def test_only_leading_record_label_can_be_restored():
    source = "AB-72: Repairs take 9 days."
    assert reading.restore_record_label(source, "Sửa mất 9 ngày.") == "AB-72: Sửa mất 9 ngày."
    assert reading.restore_record_label(source, "XY-21: Khác.") == "XY-21: Khác."
    assert not reading.aligned(source, reading.restore_record_label(source, "Sửa mất 5 ngày."))


def test_chunk_tail_is_not_a_labelled_record():
    tail = "tion | Priority: Medium | Status: Pending"
    full = "Operation: Inspection | Priority: Medium | Status: Pending"
    hit = SimpleNamespace(content=tail + "\n" + full)
    assert [q.quote for q in records([hit])] == [full]


def test_named_summary_keeps_each_explicit_field():
    from app.features.assistant.compound_evidence import focused_passages
    proof = SimpleNamespace(hit=SimpleNamespace(document_id=1))
    rows = [(proof, t) for t in ("Mã dự án là K8.", "Địa điểm là Hà Nội.", "Chi phí là 35 triệu.")]
    assert focused_passages("Tóm tắt, chỉ gồm mã dự án và địa điểm.", rows) == tuple(rows[:2])
    assert not focused_passages("Tóm tắt, chỉ gồm mã dự án và tác giả.", rows)


@pytest.mark.asyncio
async def test_draft_comparison_keeps_separately_requested_retention():
    from app.features.assistant.compound_evidence import rerank
    proof = SimpleNamespace(hit=SimpleNamespace(document_id=1))
    rows = [(proof, t) for t in ("Dự thảo đề xuất kiểm định mỗi 8 tháng.",
        "Quy định phải kiểm định mỗi 6 tháng.", "Biên bản lưu trong 2 năm.")]
    result = await rerank(None, None, "Kiểm định theo dự thảo, quy định và thời gian lưu biên bản?", rows, 8192)
    assert len(result) == 3


@pytest.mark.asyncio
async def test_unrelated_heading_does_not_lower_a_compound_body_match():
    service = SimpleNamespace(embed_with_model=AsyncMock(return_value=(
        "m", [[1, 0], [1, 0], [1, 0], [0, 1]])))
    row = SimpleNamespace(hit=SimpleNamespace(content="[Manual › Overview]"), quote="The inspection is due today.")
    vectors = await record_vectors(service, "tenant", "Khi nào cần kiểm tra?", [row], ["ngày kiểm tra"])
    assert vectors == [[1, 0], [1, 0], [1, 0]]


def test_history_filters_incidental_locations_but_keeps_both_years():
    from app.features.assistant.compound_evidence import focused_passages
    proof = SimpleNamespace(hit=SimpleNamespace(document_id=1))
    rows = [(proof, t) for t in ("Năm 2024 sản lượng là 54 tấn.", "Năm 2025 sản lượng là 68 tấn.",
                                "Nhà máy đóng tại Bắc Giang.")]
    assert focused_passages("So sánh sản lượng tại Bắc Giang năm 2024 và năm 2025.", rows) == tuple(rows[:2])
    assert not focused_passages("So sánh sản lượng năm 2024 và năm 2026.", rows)


def test_conditions_stay_when_requested():
    from app.features.assistant.compound_evidence import focused_passages
    proof = SimpleNamespace(hit=SimpleNamespace(document_id=1))
    rows = [(proof, t) for t in ("Trưởng ca là Mai.", "Khi mưa thì gọi trưởng ca.", "Kho đặt tại Đà Nẵng.")]
    assert not focused_passages("Ai là trưởng ca, khi mưa thì gọi ai?", rows)


def test_negative_condition_is_not_the_outcome():
    assert reading.negative_branch("Khi thiếu hồ sơ thì sao?", [
        SimpleNamespace(quote="Approval or an incomplete-file notice.")])
    assert not reading.explicit_fallback("Khi thiếu hồ sơ, hệ thống duyệt yêu cầu.")
    assert reading.explicit_fallback("Khi thiếu hồ sơ, hệ thống báo không đủ giấy tờ.")


def test_selected_measurements_leave_followups_and_explanations_to_the_planner():
    from app.features.assistant.lookup_evidence import selected_fact_question
    assert selected_fact_question("Cảm biến Vega có thời gian hoạt động là bao nhiêu?")
    assert not selected_fact_question("Còn cái kia bao nhiêu?")
    assert not selected_fact_question("Giải thích vì sao thời gian lại dài bao nhiêu?")


def test_named_laboratory_is_not_misclassified_as_english():
    assert is_vietnamese_prose("Phòng thí nghiệm Kepler kiểm tra mẫu vào mỗi sáng.")
    assert not is_vietnamese_prose("Phòng thí nghiệm Kepler is open on Tuesday.")


@pytest.mark.parametrize('text,expected', [
    ('Mỗi kiện tối đa 8 kg.', True),
    ('Mỗi kiện tối đa 8kg.', True),
    ('Mỗi kiện tối đa 8 ml.', False),
    ('Mỗi kiện tối đa 18 kg.', False),
    ('Tổng khối lượng tối đa là 8 kg.', False),
])
def test_limit_preserves_number_and_unit(text, expected):
    assert preserves_scope('No more than 8 kg per package.', text) is expected


def test_generation_focus_excludes_unrequested_positive_outcome():
    source = "The result is approval or an incomplete-record warning."
    assert reading.alternative_focus(source) == {
        "requested_alternative": "an incomplete-record warning"}
    assert reading.alternative_focus("Approval is pending.") == "Approval is pending."
    assert not reading.explicit_fallback("Trường hợp thiếu dữ liệu, hệ thống chấp nhận hoặc báo thiếu.")


def test_explicit_paired_conditions_are_not_a_followup():
    from app.features.assistant.lookup_evidence import selected_fact_question
    assert selected_fact_question("Nếu trời mưa thì đóng cửa, còn nếu trời nắng thì sao?")
    assert not selected_fact_question("Nếu việc đó xảy ra, còn nếu trời nắng thì sao?")


def test_simultaneous_limits_cannot_be_replaced_by_alternatives():
    source = "The uploads allow 14 MB and 35 pages each."
    assert reading.paired_limits(source) == ['14 MB', '35 pages']
    assert reading.paired_limits("1.5 kg and 30 cm each") == ['1.5 kg', '30 cm']
    assert reading.paired_limits("4 kg or 5 kg each") == []
    assert reading.preserves_scope(source, "Mỗi tệp tối đa 14 MB và 35 trang.")
    assert not reading.preserves_scope(source, "Mỗi tệp được phép 14 MB hoặc 35 trang.")


@pytest.mark.asyncio
async def test_duplicate_texts_keep_their_own_evidence_positions():
    service = SimpleNamespace(embed_with_model=AsyncMock(return_value=('model', 'id', [[1, 0]])))
    record = SimpleNamespace(hit=SimpleNamespace(content='Text'), quote='One record.')
    result = await record_vectors(service, 'tenant', 'Ai là người ký biên bản?',
                                  [record, record], previous=('model', 'id', [[0, 1]]))
    service.embed_with_model.assert_awaited_once_with('tenant', ['One record.'], with_identity=True)
    assert result == [[0, 1], [1, 0], [1, 0]]


def test_following_condition_is_a_separate_retrieval_facet():
    assert question_parts('Ai có quyền tiếp nhận và nếu đơn quá hạn thì sao?') == [
        'Ai có quyền tiếp nhận', 'nếu đơn quá hạn thì sao']


def test_translate_insufficient_evidence_without_changing_identifier():
    assert normalize_terms('Báo lỗi E205, insufficient evidence.') == 'Báo lỗi E205, không đủ bằng chứng.'


@pytest.mark.parametrize('text', [
    'Trường hợp này vẫn được nhận.',
    'Đơn không bị từ chối.',
])
def test_rejection_cannot_be_reversed_in_translated_evidence(text):
    assert not preserves_scope('Cơ quan từ chối hồ sơ nếu thiếu chữ ký.', text)


def test_compulsory_packaging_is_not_just_a_colour():
    source = 'Sites must use a sealed green envelope.'
    assert not preserves_scope(source, 'Các điểm phải dùng phong bì xanh lá.')
    assert preserves_scope(source, 'Các điểm phải dùng phong bì xanh lá có niêm phong.')


@pytest.mark.asyncio
async def test_batch_without_previous_query_deduplicates_repeated_evidence():
    service = SimpleNamespace(embed_with_model=AsyncMock(return_value=('model', [[0, 1], [1, 0]])))
    record = SimpleNamespace(hit=SimpleNamespace(content='Text'), quote='One record.')
    vectors = await record_vectors(service, 'tenant', 'Ai ký?', [record, record])
    service.embed_with_model.assert_awaited_once_with('tenant', ['Ai ký?', 'One record.'])
    assert vectors == [[0, 1], [1, 0], [1, 0]]
