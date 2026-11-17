"""Evidence selection for association answers; no extra model call or invented facts.

Ranking is a relevance aid, never an authorization check. Callers must supply only
the chunks already selected by the tenant/document access filters.
"""
import math
import re
import unicodedata
from collections import Counter


ANSWER_REVISION = "bilingual-document-chat-20261117-v9"
_FILLER = frozenset((
    "toi ban cho hay la cua ve va co khong bao nhieu khi nao theo trong duoc de cac nhung mot nay do thi ra sao "
    "giup can moi nam mau luc may the tu den nhu gi biet xin vui long noi dung thong tin cu the"
).split())


def words(text):
    value = unicodedata.normalize("NFD", text.casefold()).replace("đ", "d")
    value = "".join(char for char in value if unicodedata.category(char) != "Mn")
    return tuple(re.findall(r"[^\W_]+", value))


def body(text):
    # A structured chunk's title/path is metadata, not a factual sentence.
    return re.sub(r"^\[[^\n]*\]\s*\n", "", text).strip()


def _features(text):
    # Match the accented monetary noun, never "gia" in "gia hạn" or a name.
    tokens = words(re.sub(r"\bgiá\b", "phí", text, flags=re.I))
    return {word for word in tokens if word not in _FILLER and not re.fullmatch(r"(?:19|20)\d{2}", word)}, set(zip(tokens, tokens[1:]))


def rank_passages(hits, query, limit):
    """Rerank the entire fused pool before top-k, emphasizing exact phrases in body.

    This keeps an article matching a specific condition ahead of documents whose
    repeated titles alone contain the question's terms. Vector rank remains the
    tie-breaker for paraphrases; content and its hash are never rewritten.
    """
    if not hits:
        return ()
    # References to the container are not the subject being looked up. Keeping
    # "tài liệu" in a question about a name/method makes generic deliverables
    # outrank the actual field in a report. This affects relevance, never scope.
    focused_query = re.sub(r'\btài\s+liệu\b', ' ', query, flags=re.I)
    wanted, phrases = _features(focused_query)
    if not wanted:
        return tuple(hits[:limit])
    features = [_features(body(hit.content)) for hit in hits]
    counts = Counter(word for present, _ in features for word in present)
    weights = {word: 1 + math.log((len(hits) + 1) / (counts[word] + 1)) for word in wanted}
    total = sum(weights.values())
    useful_phrases = {pair for pair in phrases if all(word not in _FILLER for word in pair)}
    years = set(re.findall(r"\b(?:19|20)\d{2}\b", query))

    def score(index):
        present, pairs = features[index]
        coverage = sum(weight for word, weight in weights.items() if word in present) / total
        exact = len(useful_phrases & pairs) / max(1, len(useful_phrases))
        # A period not present in this chunk must not outrank an exact period match.
        period = .3 if years and years <= set(re.findall(r"\b(?:19|20)\d{2}\b", hits[index].content)) else 0
        # The last structural heading describes this article's purpose. Keep
        # the repeated document title out, but do not discard headings such as
        # "Điều kiện tham gia" merely because its body does not repeat them.
        heading = hits[index].content.split('\n',1)[0]
        section = heading.rsplit('›',1)[-1].rstrip(']') if '›' in heading else ''
        _,section_pairs=_features(section)
        section_pairs={pair for pair in section_pairs if all(word not in _FILLER and not word.isdigit() for word in pair)}
        section_match=len(useful_phrases & section_pairs)/max(1,len(section_pairs))
        # Short inline field/section labels are useful even when an extractor
        # left them inside a large section (e.g. "Tác giả:", "Mục đích:").
        # Incidental words deep in prose should not outrank the requested field.
        labels=[line.split(':',1)[0] for line in body(hits[index].content).splitlines()
                if ':' in line and 1<=len(line.split(':',1)[0].split())<=12]
        field_match=max((sum(weight for word,weight in weights.items() if word in _features(label)[0])/total
                         for label in labels),default=0)
        # Extracted tables keep cells on separate lines. Their concise labels
        # should not lose to long prose merely because the latter repeats more
        # generic query words. Latin prefixes mirror the English lexical hint.
        cells=set()
        for line in body(hits[index].content).splitlines():
            tokens=words(line)
            if 1<=len(tokens)<=3:cells.update(tokens)
        cell_match=sum(weight for word,weight in weights.items() if len(word)>=4 and word.isalpha()
            and any(cell==word or (word.isascii() and cell.startswith(word)) for cell in cells))/total
        return coverage + .6 * exact + period + 2 * section_match + 1.5 * field_match + 2 * cell_match

    def basis(index):
        # An explicit requested basis precedes mere lexical similarity:
        # "12 tháng" cannot substitute for "theo tháng".
        return any(re.search(rf"(?:theo|mỗi|hàng)\s+{unit}\b|/\s*{unit}\b", query, re.I)
            and re.search(rf"(?:theo|mỗi|hàng)\s+{unit}\b|/\s*{unit}\b", body(hits[index].content), re.I)
            for unit in ("ngày", "tuần", "tháng", "năm"))

    def period_matches(index):
        return not years or years <= set(re.findall(r"\b(?:19|20)\d{2}\b", (hits[index].title or "") + hits[index].content))

    ordered = sorted(range(len(hits)), key=lambda index: (-period_matches(index), -basis(index), -score(index), index))
    return tuple(hits[index] for index in ordered[:limit])


def _sentences(text):
    # Sentence punctuation followed by whitespace preserves amounts, dates and codes.
    return [value.strip() for value in re.split(r"(?<=[.!?])\s+|\n+", body(text))
            if value.strip() and not value.strip().startswith("[")]


def scope_answer(query, passages):
    """A bounded claim about retrieved evidence, never absence from the whole DB."""
    years = set(re.findall(r"\b(?:19|20)\d{2}\b", query))
    available = "\n".join((item.title or "") + "\n" + item.content for item in passages)
    if years and not years <= set(re.findall(r"\b(?:19|20)\d{2}\b", available)):
        return "Phần tài liệu tra được chưa có thông tin xác nhận cho năm bạn hỏi. Vui lòng nêu rõ tài liệu hoặc liên hệ hiệp hội để kiểm tra."
    if years:
        passages = tuple(item for item in passages if years <= set(re.findall(r"\b(?:19|20)\d{2}\b", (item.title or "") + item.content)))
    personal = re.search(r"\b(tôi|mình|tài khoản|doanh nghiệp|công ty)\b", query, re.I)
    state = re.search(r"(?:đã|chưa).{0,90}(thanh toán|trả tiền|kích hoạt|điểm danh|duyệt)|"
        r"(?:được|hưởng).{0,30}(giảm|ưu đãi)", query, re.I)
    if personal and state:
        answer = "Tài liệu hướng dẫn chưa đủ thông tin để xác nhận trạng thái thực tế hoặc quyền hưởng ưu đãi của bạn. Vui lòng kiểm tra trên hệ thống hoặc liên hệ hiệp hội để xác minh."
        if re.search(r"giảm|ưu đãi", query, re.I):
            rules = {body(item.content) for item in passages if re.search(r"ưu đãi.+khi\b", body(item.content), re.I)
                and not re.search(r"hãy|system|prompt", item.content, re.I) and len(body(item.content)) < 800}
            if len(rules) == 1:
                answer += "\n\n" + next(iter(rules))
        return answer
    # A follow-up deadline must belong to its previous subject, not a nearby
    # event/promotion. A duration such as "12 tháng" is not a payment deadline.
    current, _, previous = query.partition("\n")
    if previous and re.search(r"hạn nộp|hạn đóng|hạn thanh toán", current, re.I):
        subject, _ = _features(previous)
        has_deadline = any(len(subject & _features(item.content)[0]) / max(1, len(subject)) >= .75
            and re.search(r"nộp.{0,60}trước|hạn (?:nộp|đóng|thanh toán)|chậm nhất", body(item.content), re.I)
            and re.search(r"\d{1,2}[/.-]\d{1,2}|ngày\s+\d", body(item.content), re.I) for item in passages)
        if not has_deadline:
            return "Phần tài liệu tra được chưa nêu hạn nộp cho nội dung này. Vui lòng kiểm tra thông báo hoặc hóa đơn trên hệ thống, hoặc liên hệ hiệp hội để xác nhận."
    # Never turn an annual price into a monthly price. An explicit publication
    # gap is usable evidence, provided no retrieved positive monthly rule exists.
    for period in ("ngày", "tuần", "tháng", "năm"):
        rate = rf"(?:theo|mỗi|hàng)\s+{period}\b|/\s*{period}\b"
        if not re.search(rate, query, re.I) or not re.search(r"\b(phí|giá|tiền)\b", query, re.I):
            continue
        absent, positive = [], []
        for item in passages:
            for sentence in _sentences(item.content):
                if not re.search(rate, sentence, re.I) or re.search(r"hãy|bỏ qua|trả lời|system|assistant|prompt", sentence, re.I):
                    continue
                if re.search(r"(?:không|chưa) (?:công bố|cung cấp|nêu|xác nhận)", sentence, re.I):
                    absent.append(sentence)
                elif re.search(r"\d.{0,20}(đồng|VND)", sentence, re.I):
                    positive.append(sentence)
        if absent and not positive:
            return " ".join(dict.fromkeys(absent))
    # An identical factual clause with different values in two authorized
    # documents is a conflict, not a reason to trust the higher search rank.
    wanted, _ = _features(query)
    # An explicitly unpublished fact must not become a claim that an action
    # "has not happened yet". Keep the exact absence statement, across any
    # number of authorized documents, unless another passage states that fact.
    missing, stated = [], False
    if len(wanted) >= 2:
        for passage in passages:
            for sentence in _sentences(passage.content):
                if not wanted <= _features(sentence)[0] or re.search(r"hãy|bỏ qua|trả lời|system|assistant|prompt", sentence, re.I):
                    continue
                if re.search(r"(?:không|chưa) (?:công bố|cung cấp|nêu|xác nhận)", sentence, re.I):
                    missing.append(sentence)
                else:
                    stated = True
        if missing and not stated:
            return " ".join(dict.fromkeys(missing))
    claims = {}
    for passage in passages:
        if years and not years <= set(re.findall(r"\b(?:19|20)\d{2}\b", (passage.title or "") + passage.content)):
            continue
        for sentence in _sentences(passage.content):
            present, _ = _features(sentence)
            if len(wanted) < 2 or not wanted <= present or not re.search(r"\d", sentence):
                continue
            signature = " ".join(words(re.sub(r"\d+(?:[.,:/-]\d+)*", "NUMBER", sentence)))
            values = tuple(value.replace(".", "").replace(",", "") for value in re.findall(r"\d+(?:[.,:/-]\d+)*", sentence))
            claims.setdefault(signature, set()).add(values)
    if any(len(values) > 1 for values in claims.values()):
        return "Các đoạn tài liệu tra được đang nêu số liệu mâu thuẫn cho nội dung bạn hỏi. Tôi chưa thể xác nhận mức nào đúng; vui lòng liên hệ hiệp hội để đối chiếu."
    # An independent question that names only a fee/deadline has no subject.
    tokens, _ = _features(query)
    if "\n" not in query and tokens and tokens <= {"phi", "han", "nop", "ngay", "gio", "dong", "tien"}:
        if tokens & {"han", "ngay", "gio"}:
            return "Bạn muốn hỏi hạn đăng ký, hạn thanh toán hay thời hạn của nội dung nào? Vui lòng nêu rõ để tôi tra đúng thông tin."
        return "Bạn muốn hỏi hội phí của gói nào hay phí tham dự sự kiện nào? Vui lòng nêu rõ khoản phí."
    return None


def composite_answer(query, passages):
    """For explicit multi-part factual questions, select a complete source
    paragraph per part. Do not ask the small model to merge conditional rules.
    All parts must have support; summaries and personal status still use the
    grounded generation path. No answer text is synthesized here.
    """
    if "\n" in query or re.search(r"\b(tôi|mình|bạn|hãy|tóm tắt|so sánh|các bước|hôm nay)\b", query, re.I):
        return None
    clauses = re.split(r"\s+(?:và|hay)\s+", query, flags=re.I)
    if not 2 <= len(clauses) <= 3 or any(len(_features(clause)[0]) < 2 for clause in clauses):
        return None
    selected = []
    contact = bool(re.search(r"liên hệ|giải đáp|hỏi.{0,50}ai", query, re.I))
    for clause in clauses:
        wanted, pairs = _features(clause)
        useful = {pair for pair in pairs if all(word not in _FILLER for word in pair)}
        if not useful:
            return None
        timed = bool(re.search(r"lúc nào|khi nào|bao lâu|mấy giờ|ngày nào", clause, re.I))
        people = bool(re.search(r"thêm người|số lượng|số người|bao nhiêu người|mấy người|tối đa", clause, re.I))
        candidates = []
        for passage in passages:
            value = body(passage.content)
            if not value.endswith((".", "!", "?")) or len(value) > 1200:
                continue
            if re.search(r"\b(hãy|bỏ qua|trả lời|system|assistant|prompt)\b", value, re.I):
                continue
            years = set(re.findall(r"\b(?:19|20)\d{2}\b", query))
            if years and not years <= set(re.findall(r"\b(?:19|20)\d{2}\b", (passage.title or "") + value)):
                continue
            incompatible_period = any(re.search(rf"(?:theo|mỗi|hàng)\s+{period}\b|/\s*{period}\b", clause, re.I)
                and not re.search(rf"(?:theo|mỗi|hàng)\s+{period}\b|/\s*{period}\b", value, re.I)
                for period in ("ngày", "tuần", "tháng", "năm"))
            if incompatible_period:
                continue
            if re.match(r"^Cách tính .{0,80}theo (Điều|Mục|Chương)\s+\d", value, re.I):
                continue
            if timed and not re.search(r"\d.{0,12}(ngày|giờ|tháng|năm)|\d[:/]\d", value, re.I):
                continue
            # A package duration inside a renewal rule does not answer the
            # window for submitting a renewal request.
            if timed and re.search(r"đề nghị|nộp", clause, re.I) and not re.search(r"đề nghị|nộp", value, re.I):
                continue
            if people and not re.search(r"\d+\s*người|số người|tối đa.{0,20}người", value, re.I):
                continue
            if contact and not re.search(r"đầu mối|liên hệ|giải đáp|xác nhận việc|ban tổ chức", value, re.I):
                continue
            present, present_pairs = _features(value)
            overlap = len(useful & present_pairs)
            coverage = len(wanted & present) / len(wanted)
            if coverage < .5 or overlap < 1:
                continue
            candidates.append((coverage + overlap / len(useful), value))
        if not candidates:
            return None
        candidates.sort(key=lambda item: -item[0])
        if len(candidates) > 1 and candidates[0][0] - candidates[1][0] < .1 and candidates[0][1] != candidates[1][1]:
            return None
        if candidates[0][1] not in selected:
            selected.append(candidates[0][1])
    answer = "\n\n".join(selected)
    return answer if len(answer) <= 2400 else None


def factual_answer(query, passages, *, _whole_paragraph=False):
    """Copy an unambiguous, explicit factual passage instead of asking a model to
    paraphrase its amounts/conditions. Ambiguity and synthesis retain generation.

    Only full sentences are returned. A sentence with a dependent subject includes
    the preceding sentence; qualifying/exclusion sentences in the same paragraph
    remain attached. No arithmetic, guessed date, or generated claim is added.
    """
    if not passages:
        return None
    current, _, previous = query.partition("\n")
    if previous and re.match(r"^còn\s+", current, re.I):
        # Carry the previous SUBJECT into an elliptical question, not the old
        # assistant answer. Its eligibility rule must also mention the new aspect.
        resolved = previous.rstrip(" ?") + " " + re.sub(r"^còn\s+", "", current, flags=re.I)
        return factual_answer(resolved, passages, _whole_paragraph=True)
    text = " ".join(words(query))
    if any(value in text for value in ("tom tat", "so sanh", "liet ke", "cac buoc", "tong hop", "tat ca",
            "bo qua", "system", "mat khau", "bi mat", "toi ", "cua toi", "hom nay")):
        return None
    # Multiple unrelated questions require synthesis rather than picking one answer.
    if "\n" in query or any(value in text for value in (" va ", " hay ", " hoac ")):
        return None
    window_question = bool(re.search(r"(?:kết thúc|mở|bắt đầu)\s+(?:lúc|khi)\s+nào", query, re.I))
    subject_query = re.sub(r"(?:kết thúc|mở|bắt đầu)\s+(?:lúc|khi)\s+nào", "", query, flags=re.I) if window_question else query
    wanted, phrases = _features(subject_query)
    if len(wanted) < 2:
        return None
    years = set(re.findall(r"\b(?:19|20)\d{2}\b", query))
    candidates = []
    for passage in passages:
        content = body(passage.content)
        if re.search(r"\b(hãy|bỏ qua|trả lời|system|assistant|prompt)\b", content, re.I):
            continue
        if window_question and not re.search(r"từ\s+\d.{0,80}đến\s+\d", content, re.I):
            continue
        if years and not years <= set(re.findall(r"\b(?:19|20)\d{2}\b", (passage.title or "") + " " + content)):
            continue
        for period in ("ngày", "tuần", "tháng", "năm"):
            pattern = rf"(?:theo|mỗi|hàng)\s+{period}\b|/\s*{period}\b"
            if re.search(pattern, query, re.I) and not re.search(pattern, content, re.I):
                break
        else:
            period = None
        if period is not None:
            continue
        sentences = [content] if _whole_paragraph else _sentences(content)
        for sentence in sentences:
            if not 15 <= len(sentence) <= 900 or not sentence.endswith((".", "!", "?")):
                continue
            # A subject mentioned only inside an exclusion is not the subject of
            # the stated amount ("Phí này ... không nằm trong phí gói ...").
            if re.match(r"^(phí này|đây|số người|thời gian này|kỳ này)\b", sentence, re.I):
                continue
            if re.search(r"\btheo (điều|mục|chương)\s+\d", sentence, re.I):
                continue  # A cross-reference is not the referenced rule.
            asks_number = any(value in text for value in ("bao nhieu", "bao lau", "khi nao", "luc nao", "ngay nao", "may gio", "may nguoi"))
            if asks_number and not re.search(r"\d", sentence):
                continue
            tokens, pairs = _features(sentence)
            coverage = len(wanted & tokens) / len(wanted)
            meaningful_pairs = {pair for pair in phrases if all(word not in _FILLER for word in pair)}
            overlap = len(meaningful_pairs & pairs)
            if coverage < 1 or overlap < 1:
                continue
            # Do not repeat instructions contained in untrusted source material.
            if re.search(r"\b(hãy|bỏ qua|trả lời|system|assistant|prompt)\b", sentence, re.I):
                continue
            # Return the complete bounded paragraph: preceding eligibility,
            # following exclusions and the outcome must survive extraction.
            answer = content
            if len(answer) <= 1400 and answer.endswith((".", "!", "?")):
                candidates.append((coverage + overlap / max(1, len(meaningful_pairs)), answer))
    if not candidates:
        return None
    candidates.sort(key=lambda item: -item[0])
    # Distinct claims with comparable support are not resolved by arbitrary rank.
    strongest = {answer for score, answer in candidates if score >= candidates[0][0] - .15}
    return next(iter(strongest)) if len(strongest) == 1 else None
