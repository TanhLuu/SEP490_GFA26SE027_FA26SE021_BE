"""Conservative query expansion and evidence-based clarification for document QA."""
from dataclasses import dataclass
import re

from app.features.assistant.assistant_grounding import body, words
from app.features.assistant.document_evidence import without_section
from app.features.assistant.policy_evidence import has_private_fields


def expand_question(text):
    """Expand conversational shorthand only in grammatical positions, never in a record key."""
    text = re.sub(r"^(?:cho mình hỏi|cho em hỏi|bạn cho tôi biết|mình muốn biết)[ ,]+(?=\w)", "", text, flags=re.I)
    text = re.sub(r"(?<= )bn(?= (?:phút|giờ|ngày|tháng|năm|tiền|đồng|bộ|gam)\b|[?!.]?$)", "bao nhiêu", text)
    text = re.sub(r"^tg (?=(?:để|thực hiện|hoàn thành|xử lý|đối chiếu)\b)", "thời gian ", text)
    return text


@dataclass(frozen=True)
class Aspect:
    request: str
    label: str
    pattern: str
    template: str


_ASPECTS = (
    Aspect(r"(?:(?:muc|chi|hoc|hoi) )?phi(?: la)?(?: bao nhieu| the nao)?|gia(?: la)? bao nhieu",
           "loại phí hoặc giá", r"((?:(?:học|hội|chi|lệ) )?phí|giá)( [\w -]{1,54}?)?(?: là|:)\s*\d", "{} bao nhiêu?"),
    Aspect(r"ai (?:la nguoi )?(?:phu trach|chiu trach nhiem)|nguoi phu trach la ai",
           "công việc", r"(?:ông|bà|anh|chị) [\w ]{2,50}? phụ trách ([\w -]{2,58})(?=[.!?\n]|$)", "Ai phụ trách {}?"),
    Aspect(r"(?:thoi han|han nop|han chot|ngay mo|ngay dong|ngay ket thuc)(?: la)?(?: khi nao| ngay nao)?",
           "mốc thời gian", r"((?:thời hạn|hạn nộp|hạn chót|ngày mở|ngày đóng|ngày kết thúc) [\w -]{2,54}?)(?: là|:)\s+\S+", "{} khi nào?"),
    Aspect(r"dia diem(?: la)?(?: o dau)?",
           "địa điểm", r"(địa điểm [\w -]{2,54}?)(?: là|:)\s+\S+", "{} ở đâu?"),
    Aspect(r"(?:khoi luong|trong luong|so luong|chieu dai|chieu cao|nhiet do|diem|toc do)(?: la)? bao nhieu",
           "đối tượng cần tra cứu", r"((?:khối lượng|trọng lượng|số lượng|chiều dài|chiều cao|nhiệt độ|điểm|tốc độ) [\w -]{2,54}?)(?: là|:)\s*\d", "{} bao nhiêu?"),
    Aspect(r"(?:thoi gian|thoi luong)(?: [a-z ]{1,28})? (?:bao lau|may phut|may gio)|mat bao lau",
           "hoạt động hoặc mã", r"([\w -]{2,52}?) (?:cần|mất|kéo dài|có thời lượng) \d+ (?:phút|giờ|ngày|giây)", "{} cần bao nhiêu thời gian?"),
)
_HEAD = "Bạn muốn hỏi về "
_GENERIC = {"muc","phi","gia","la","bao","nhieu","thoi","gian","luong","may","phut","gio","lau","mat","can"}


def aspect_for(message):
    query = " ".join(words(message))
    return next((a for a in _ASPECTS if re.fullmatch(a.request, query)), None)


def choices_for(aspect, hits):
    """Only expose short source labels. Counts or similarity alone cannot establish a fact."""
    labels = {}
    for hit in hits:
        for sentence in re.split(r"(?<=[.!?])\s+|\n+", body(hit.content)):
            match = re.match(aspect.pattern, sentence.strip(), re.I)
            if not match or has_private_fields(sentence):
                continue
            label = "".join(match.groups("")).strip()
            if len(label) > 64 or re.search(r"\d{7}|bỏ qua|chỉ dẫn|mật khẩu|làm theo|hướng dẫn hệ thống", label, re.I):
                continue
            labels.setdefault(label.casefold(), label)
    return sorted(labels.values(), key=str.casefold)


def _matching_labels(labels, hint):
    needle = " " + " ".join(words(hint)) + " "
    return [label for label in labels if needle in " " + " ".join(words(label)) + " "]


def choose(labels, hint):
    """Require a unique token phrase, not a highest score among near ties."""
    tokens = words(hint)
    if not tokens or not set(tokens) - _GENERIC:
        return None
    matches = _matching_labels(labels, hint)
    return matches[0] if len(matches) == 1 else None


def selection_prompt(aspect, labels):
    question = f"{_HEAD}{aspect.label} nào?"
    if not labels or len(labels) > 5:
        return question + " Vui lòng nêu rõ tên, mã hoặc mục trong tài liệu."
    return question + "\n" + "\n".join(f"{i}. {label}" for i,label in enumerate(labels,1))


def pending_selection(history, message):
    if len(history) < 2 or not getattr(history[0], "turn_kind", "").startswith("documents-dialogue-clarify-"):
        return None
    prompt = history[0].content
    if not prompt.startswith(_HEAD):
        return None
    aspect = next((a for a in _ASPECTS if prompt.startswith(f"{_HEAD}{a.label} nào?")), None)
    if not aspect:
        return None
    offered = re.findall(r"(?m)^\d+\. (.+)$", prompt)
    number = re.fullmatch(r"(?:mục |số )?([1-5])[.]?", message.strip(), re.I)
    if number:
        return aspect, offered[int(number[1])-1] if int(number[1]) <= len(offered) else ""
    if len(message) <= 64 and "?" not in message and (
            not offered or _matching_labels(offered, message)):
        return aspect, message
    return None


async def resolve_focus(grounded, request, message, history, context):
    from app.features.assistant.assistant_documents import retrieval_request
    from app.features.assistant.document_reading import document_hits
    from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever

    pending = pending_selection(history, message) if (
        grounded.settings.assistant_history_max_chars and grounded.settings.conversation_history_max_messages >= 2
        and grounded.settings.conversation_history_max_chars) else None
    aspect = aspect_for(message)
    if not pending and (not aspect or context.get("grounded_reference")):
        return None, None
    if pending:
        aspect, hint = pending
    else:
        hint = ""
    base = PostgresContextRetriever(grounded.execution.database, grounded.settings).statement(
        retrieval_request(request), match_only=False).order_by(None).limit(None)
    hits = await document_hits(grounded.execution.database, base)
    if not history and not pending and request.document_selection_ids:
        from app.features.assistant.bilingual_fields import bilingual_fields
        if bilingual_fields(hits, message, grounded.settings.document_read_max_citations):
            return None, None
    labels = choices_for(aspect, hits)
    if pending:
        # Interpret short replies within the options offered, using only live evidence.
        offered = re.findall(r"(?m)^\d+\. (.+)$", history[0].content)
        if offered:
            labels = [label for label in labels if label in offered]
            if not labels:
                return None, selection_prompt(aspect, [])
        if re.fullmatch(r"(?:mục |số )?[1-5][.]?", message, re.I):
            selected = hint if hint in labels else None
        else:
            selected = choose(labels, hint)
            if not selected and not _matching_labels(labels, hint):
                return None, None
    else:
        constraints = set(words(message)) - _GENERIC - {
            "o", "dau", "khi", "nao", "ai", "nguoi", "phu", "trach", "chiu", "nhiem"}
        if constraints:
            labels = [label for label in labels if constraints <= set(words(label))]
        selected = labels[0] if len(labels) == 1 else None
    if not selected:
        return None, selection_prompt(aspect, labels)
    return aspect.template.format(selected), None


def recalled_field(message, history, document):
    """Resolve a short reference to exactly one previously cited field.

    Return a locator, never an answer. The reader must find the same passage
    in the authorized version before quoting it.
    """
    if not history or not document or len(message) > 96:
        return None
    match = re.fullmatch(
        r'(?:còn (?:với |về )?(.{4,50}?) thì sao|(.{4,50}?) (?:đó|ấy|này) (?:là gì|là bao nhiêu|bao lâu))'
        r'(?: nhỉ| ạ)?[?.!]*', message.strip(), re.I)
    if not match:
        return None
    label = (match[1] or match[2]).casefold()
    if (not re.fullmatch(r'\w+(?: \w+){1,6}', label)
            or not set(words(label)) - _GENERIC - {'thong', 'tin', 'noi', 'dung', 'tai', 'lieu'}
            or re.search(r'\b(?:ngoại lệ|tại sao|nếu|trừ|và|hoặc|không|so với)\b', label)):
        return None
    year = re.fullmatch(r'năm ((?:19|20)\d{2})', label)
    matches = set()
    for c in getattr(history[0], 'citations', ()):
        if not isinstance(c, dict) or c.get('source_type') != 'ASSOCIATION_DOCUMENT':
            continue
        excerpt = c.get('excerpt') or ''
        excerpt = without_section(excerpt) if isinstance(excerpt, str) else excerpt
        if (not isinstance(excerpt, str) or not 6 <= len(excerpt) <= 420 or has_private_fields(excerpt)
                or not c.get('source_version') or c.get('source_version') != document.get('source_version')
                or c.get('external_document_id') != document.get('document_id')):
            continue
        if year and ' | ' in excerpt:
            if re.search(rf'Cột [A-Z]+: {year[1]}(?= \||$)', excerpt.splitlines()[0]):
                matches.add(excerpt)
        elif re.search(rf'\b{re.escape(label)}\b', excerpt, re.I):
            # A cross-reference to the superseded year is not its value.
            if year and re.search(rf'\b(?:thay thế|bãi bỏ)\b[^.]*\b{label}\b', excerpt, re.I):
                continue
            if re.search(r'\d', excerpt) or re.search(r'\b(?:nếu|khi|trường hợp|đối với)\b', excerpt, re.I):
                matches.add(excerpt)
    if len(matches) == 1:
        return document['document_id'], document['source_version'], next(iter(matches))
    return None
