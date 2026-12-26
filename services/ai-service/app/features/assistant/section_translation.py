"""English text of a document for a member who reads Vietnamese, line by line and checked against the original."""
import json
import re

from app.core.errors import ErrorCode, ExecutionError
from app.core.vietnamese_policy import fold, mostly_vietnamese, vietnamese_word
from app.features.assistant.grounded_reader import other_language
from app.features.assistant.question_reasoning import FieldsValidator, SECTION_TRANSLATION_PROMPT, TRANSLATION_SCHEMA, month_numbers
from app.features.execution.output_validation import evidence_numbers
from app.features.execution.schemas import ExecutionRequest, Message

_CODE = re.compile(r'(?:[-•*]\s+(?:[^\W\d][^:.|]{0,40}: )?)?(?:[A-Z]{1,4}-?\d+\s*:\s*)?')  # "- LinkedIn: ", "LI-1: ".
_SENTENCES = re.compile(r'(?<=[.!?])\s+(?=[A-Z])')
_ASIDE = re.compile(r'\([^()\n]{12,}\)')  # (Source: LinkedIn Help, What is LinkedIn and how can I use it?)
_LABELS = dict(pros='Ưu điểm', advantages='Ưu điểm', strengths='Điểm mạnh', cons='Nhược điểm', disadvantages='Nhược điểm', weaknesses='Điểm yếu')
_OURS = re.compile(r'(?:Mục )?“[^”]+” có \d+ ')  # Written by the server around a list.
_LABEL = re.compile(rf"({'|'.join(_LABELS)})\s*:\s*", re.I)
_WORDS = re.compile(r'[^\W\d_]+')
_ACRONYM = re.compile(r'\b[A-Z]{2,5}\b')  # AI, SA, PDF.
_PRODUCT = re.compile(r'\b[A-Z][a-z]+[A-Z]\w*\b')  # BizConnect, LinkedIn.


def foreign_lines(text):
    """The lines that need a translation. Table rows and fields ("Project Code: FA26SE021") stay as written."""
    return [line for line in text.splitlines() if other_language(line) and not _OURS.match(line) and ' | ' not in line and len(line.split()) >= 5
            and re.search(r'[.!?;)]$', line.strip()) and not re.fullmatch(r'\s*•[^:.]{1,40}: .{1,120}', line)]


async def sections_in_vietnamese(grounded, command, sections):
    """Translate what is in English. A line whose translation fails its checks stays as the document writes it."""
    usage = None
    for section in sections:
        translated = False
        for line in foreign_lines(section['text']):
            mark = _CODE.match(line)[0]
            original = line[len(mark):]
            # A small model once turned "Pros" into "Nhược điểm": these labels are not left to it.
            label = _LABEL.match(original)
            if label:
                original = original[label.end():]
                mark += _LABELS[label[1].casefold()] + ': '
            used, text = await _vietnamese(grounded, command, original)
            usage = used or usage
            sentences = _SENTENCES.split(original)
            if not text and len(sentences) > 1:
                # One sentence the model gets wrong must not leave the whole paragraph in English.
                parts = []
                for sentence in sentences:
                    used, part = await _vietnamese(grounded, command, sentence) if len(sentence.split()) >= 4 else (None, '')
                    usage = used or usage
                    parts.append(part or sentence)
                text = ' '.join(parts) if parts != sentences else ''
            if text:
                section['text'], translated = section['text'].replace(line, mark + text), True
        if translated:
            section['text'] += '\n(Dịch từ bản tiếng Anh trong tài liệu.)'
    return usage


def _spaced(text, source):
    """"mộtreference", "việcNetworking": the space the model leaves out between a Vietnamese word and an English one."""
    known = {word.casefold() for word in _WORDS.findall(source)}

    def apart(match):
        word = match[0]
        if vietnamese_word(word) or word.casefold() in known:
            return word
        # "thànhviên": two Vietnamese words written as one.
        return next((f'{word[:i]} {word[i:]}' for i in range(2, len(word) - 1) if vietnamese_word(word[:i])
                     and (len(word) - i > 2 and word[i:].casefold() in known or not word.isascii() and vietnamese_word(word[i:]))), word)
    return _WORDS.sub(apart, text)


async def _vietnamese(grounded, command, source):
    """The translation of one line, '' when it does not hold up against the original. One that loses a name is asked for differently."""
    kept = list(dict.fromkeys(_ACRONYM.findall(_ASIDE.sub('', source)) + _PRODUCT.findall(_ASIDE.sub('', source))))
    kept = [name for name in kept if name != 'ID']
    usage = None
    names = ', '.join(kept)
    for request, reminder in ((f"Dịch câu sau sang tiếng Việt{f' (giữ nguyên các từ {names})' if kept else ''}:\n", ''),
                              *((('', f' Bắt buộc giữ nguyên các từ: {names}.'),) if kept else ()), ('', '')):
        used, text = await _translated(grounded, command, source, request, reminder)
        usage = used or usage
        if text:
            break
    return usage, text


async def _translated(grounded, command, source, opening, reminder):
    prompt = SECTION_TRANSLATION_PROMPT
    asides = _ASIDE.findall(source)
    source = re.sub(r'\s+(?=[.,;])', '', _ASIDE.sub('', source)) if asides else source
    request = ExecutionRequest(tenant_id=command.tenant_id, correlation_id=command.correlation_id, capability=prompt.key,
        requested_max_output_tokens=min(768, 120 + len(source)), messages=(
            Message(role='system', content=prompt.instruction + reminder), Message(role='user', content=opening + source)))
    try:
        usage = await grounded.execution.execute(request, prompt=prompt, response_schema=TRANSLATION_SCHEMA,
            validator=FieldsValidator(('text',)), repair_invalid_output=False)
    except ExecutionError as error:
        if error.code not in {ErrorCode.ASSISTANT_INVALID_RESPONSE, ErrorCode.OUTPUT_TRUNCATED}:
            raise
        return None, ''
    text = re.sub(r'(?<=[.!?])(?=[A-ZĐÀ-Ỹ][a-zà-ỹ])', ' ', ' '.join(json.loads(usage.content)['text'].split()))
    text = _spaced(text, source)
    for name in set(_PRODUCT.findall(source)):
        text = re.sub(rf'\b{name}\b', name, text, flags=re.I)  # "Linkedin"
    told, stated = evidence_numbers(text), evidence_numbers(source)
    needed = evidence_numbers(re.sub(r'\b[A-Z]\d[A-Z]\b', '', source))  # "B2B" may be translated.
    faithful = (mostly_vietnamese(text) and told <= stated | month_numbers(source) and needed <= told and len(text) >= .5 * len(source)
                and all(name in text for name in _PRODUCT.findall(source))
                and all(re.search(rf'\b{name}\b', text) for name in _ACRONYM.findall(source) if name != 'ID')  # "Tax ID" is "mã số thuế".
                and not re.search(r'[\u3040-\u30ff\u4e00-\u9fff\uac00-\ud7af]', text))
    faithful = faithful and all(vietnamese_word(word) or fold(word) == word.casefold() or word in source for word in _WORDS.findall(text))
    if faithful and asides:
        text = f"{text} {' '.join(asides)}"
    return usage, text if faithful else ''
