"""Scope, ambiguity and contextual indexing must not change source text."""
from types import SimpleNamespace
import json

import pytest

from app.features.assistant.assistant_documents import explicit_document_choice
from app.features.assistant.question_focus import (
    aspect_for, choices_for, choose, expand_question, pending_selection, selection_prompt,
)
from app.features.knowledge.context_embeddings import contextual_identity, embedding_text


@pytest.mark.parametrize("text,expected", [
    ("Phiếu AQ123 cần bn phút?", "Phiếu AQ123 cần bao nhiêu phút?"),
    ("Cho mình hỏi, mẫu AB700 nặng bn gam?", "mẫu AB700 nặng bao nhiêu gam?"),
    ("Phiếu BN có giá trị bao nhiêu?", "Phiếu BN có giá trị bao nhiêu?"),
    ("tg xử lý đơn PP12?", "thời gian xử lý đơn PP12?"),
    ("Không phải AB215, mà AB2150?", "Không phải AB215, mà AB2150?"),
])
def test_expand_without_changing_codes(text, expected):
    assert expand_question(text) == expected


def test_ambiguous_label_needs_unique_subject():
    aspect = aspect_for("Phí bao nhiêu?")
    labels = choices_for(aspect, [SimpleNamespace(content=(
        "Phí sử dụng phòng thu là 250.000 đồng. Phí sử dụng phòng thu lớn là 370.000 đồng."))])
    assert len(labels) == 2
    assert choose(labels, "phòng thu") is None
    assert choose(labels, "phòng thu lớn") == "Phí sử dụng phòng thu lớn"
    assert choose(labels, "phí") is None
    assert "250.000" not in selection_prompt(aspect, labels)


def test_pending_choice_only_from_clarification():
    aspect = aspect_for("Ai phụ trách?")
    prompt = selection_prompt(aspect, ["dịch thuật", "kiểm tra máy"])
    last = SimpleNamespace(content=prompt, turn_kind="documents-dialogue-clarify-v1")
    assert pending_selection([last, None], "2") == (aspect, "kiểm tra máy")
    assert pending_selection([last, None], "Ai phụ trách dịch thuật?") is None
    last.turn_kind = "documents-answer"
    assert pending_selection([last, None], "2") is None


def test_topic_named_as_one_document_does_not_hide_other_topics():
    docs = [{"document_id":"A","title":"Điêu khắc"}]
    def choice(message):
        return explicit_document_choice(json.dumps({"current_message":message}), docs)
    assert choice("Ai phụ trách hội họa và điêu khắc?") is None
    assert choice("Trong tài liệu Điêu khắc, ai dạy lớp A và lớp B?") == ("A",)


def test_context_only_in_same_section_and_versioned():
    text = "[Sách › Ánh sáng]\nSố liệu ở bảng sau."
    prior = "[Sách › Ánh sáng]\nTần số quan sát"
    assert "Tần số" in embedding_text(text, "Sách", prior)
    assert "Tần số" not in embedding_text(text, "Sách", prior.replace("Ánh sáng", "Chuyển động"))
    assert embedding_text(text, "Sách", prior).endswith(text)
    assert contextual_identity("a") != contextual_identity("b")


def test_reason_keeps_causes_and_corrections_without_unrelated_background():
    from app.features.assistant.answer_verification import focused_mentions
    rows = [{"quote": value} for value in (
        "Buổi triển lãm bị hoãn vì mất điện.",
        "Lối ra nằm phía bên trái hội trường.",
        "Tuy nhiên thời gian vẫn có thể thay đổi.",
    )]
    assert focused_mentions("Tại sao buổi triển lãm bị hoãn?", rows, ()) == [rows[0], rows[2]]


def test_partial_reply_does_not_silently_choose_an_overlapping_subject():
    aspect = aspect_for("Phí bao nhiêu?")
    prompt = selection_prompt(aspect, ["Phí phòng thu", "Phí phòng thu lớn"])
    last = SimpleNamespace(content=prompt, turn_kind="documents-dialogue-clarify-v1")
    assert pending_selection([last, None], "phòng thu") == (aspect, "phòng thu")
    assert pending_selection([last, None], "1") == (aspect, "Phí phòng thu")


def test_cause_omits_attached_table_header_only_when_verbatim():
    from app.features.assistant.answer_verification import focused_mentions
    sentence = "Hội thảo bị hoãn do mưa lớn."
    rows = [dict(source=1, quote=sentence + "\nTổ | Người | Dụng cụ")]
    assert focused_mentions("Vì sao hội thảo bị hoãn?", rows, ()) == [dict(source=1, quote=sentence)]
