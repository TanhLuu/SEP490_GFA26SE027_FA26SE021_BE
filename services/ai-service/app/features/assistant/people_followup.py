"""A question about people that leans on the conversation: "còn số điện thoại thì sao" after "email của Sơn".

Such a question has two places, whom and which detail. What it leaves out is taken from the turns before it, and the reader gets
the whole question. A small model that rewrites the question itself forgets the person or answers for everybody.
"""
import re

from app.features.assistant.assistant_policy import document_history
from app.features.assistant.document_lists import list_followup
from app.features.assistant.each_item import each_followup
from app.features.assistant.people_roster import _GUIDE, _LISTING, _MEMBER, _ONE, _PEOPLE, _SEVERAL, _TEAM, _TOGETHER, _WHO, _table
from app.features.assistant.person_details import _REACHING, _asked_fields, _asked_names, _named, _tokens, folded_words, meant_fields
from app.features.assistant.question_followup import question_followup
from app.features.assistant.role_evidence import _KNOWN
from app.features.assistant.section_numbers import asks_by_number, section_named
from app.features.assistant.table_evidence import fold

_CONTINUING = re.compile(r'^(?:con|the|vay|roi|a|va|u|uh|ok|oke|tiep)\b|\b(?:thi sao|nua|luon)\b')
_LINKING = frozenset('con the vay thi sao roi a va u uh ok oke tiep nua luon ho hai ba bon cua la do nay ay kia ta tren neu noi vua ke vi ong em co thay chi anh gi ai nhu nao'.split())
_THIS_PERSON = re.compile(r'(?<!\w)(?:người|bạn|anh|chị|thầy|cô|em|thành viên|sinh viên|giảng viên) (?:đó|ấy|này|kia)(?!\w)', re.I)
_NUMBERED = re.compile(r'\b(?:phan|muc|chuong|dieu|bai) (?:\d+(?:\.\d+)*|[ivx]+)\b')
_MOST_WORDS, _MOST_NAMES, _TURNS = 14, 8, 6


def _slots(question, people):
    """(details asked for, whom it is about in words the readers understand, words left unexplained)."""
    said = _tokens(question)
    folded = folded_words(said)
    text = ' '.join(folded)
    fields, taken = _asked_fields(folded, set())
    if not fields:
        fields, left = meant_fields(text, people)
        kept = left.split()
        taken = {i for i, word in enumerate(folded) if word not in kept} if fields else set()
    pointing = _SEVERAL.search(text) or _ONE.search(text)
    names = _asked_names(said, folded, taken, people)
    if pointing:
        names = [item for item in names if item[1] - item[0] > 1]  # "Anh ấy" is not Tiến Anh, but "Ho Mai Nga" is a name.
        pointing = None if names else pointing
    used = taken | {i for start, end, _ in names for i in range(start, end)}
    rest = ' '.join(word for i, word in enumerate(folded) if i not in used)
    whom = ' và '.join(dict.fromkeys(name for _, _, found in names for name in found))
    if pointing:
        rest = _ONE.sub(' ', _SEVERAL.sub(' ', rest))
    if not whom:
        whom, rest = _role(rest)
    if not whom and not pointing and (
            _MEMBER.search(rest) or _PEOPLE.search(rest) or re.search(rf'\b{_TEAM}\b', rest) and (_WHO.search(rest) or fields)):
        whom, rest = 'tất cả thành viên', _MEMBER.sub(' ', _PEOPLE.sub(' ', rest))
    unknown = set(re.findall(r'[a-z0-9_]+', _TOGETHER.sub(' ', rest))) - _LISTING - _REACHING - _LINKING
    return fields, whom, unknown


def _role(text):
    words = text.split()
    for size in range(min(5, len(words)), 0, -1):
        for start in range(len(words) - size + 1):
            role = ' '.join(words[start:start + size])
            for form in (role, f'nguoi {role}'):
                if len(form) > 3 and form in _KNOWN and _KNOWN[form] != _KNOWN['thanh vien']:
                    left = ' '.join(words[:start] + words[start + size:])
                    return ('người hướng dẫn' if _KNOWN[form] == _KNOWN['nguoi huong dan'] else form), left
    return ('người hướng dẫn', _GUIDE.sub(' ', text)) if _GUIDE.search(text) else ('', text)


def _whom(asked, answered, people):
    """The person or people a turn was about; its answer says who "the third in the list" or "họ Trần" is."""
    _, whom, _ = _slots(asked, people)
    everybody = list(dict.fromkeys(item[0] for item in people))
    if whom and whom != 'tất cả thành viên' and any(name in whom for name in everybody):
        return whom
    plain = f' {fold(answered)} '
    named = [name for name in everybody if f' {fold(name)} ' in re.sub(r'\W+', ' ', plain)]
    if len(named) == 1 or named and len(named) <= _MOST_NAMES and len(named) < len(everybody) and whom != 'người hướng dẫn':
        return ' và '.join(named)
    return whom


def completed(hits, question, turns):
    """The whole question, or None when it stands on its own or says something else. `turns`: (question, answer), latest first."""
    people = _table(hits)
    text = ' '.join(folded_words(_tokens(question)))
    if not turns or not text or len(text.split()) > _MOST_WORDS or len({item[0] for item in people}) < 2:
        return None
    fields, whom, unknown = _slots(question, people)
    if not fields and not whom and _THIS_PERSON.search(question) and not _SEVERAL.search(text):
        # "Bạn ấy làm phần nào": the same question with the name in it.
        name = _whom(*turns[0], people)
        return _THIS_PERSON.sub(name, question, count=1) if name in {item[0] for item in people} else None
    if unknown:
        return None
    several = not whom and bool(_SEVERAL.search(text))
    pointing, going_on = several or not whom and bool(_ONE.search(text)), bool(_CONTINUING.search(text))
    if whom and not (going_on and not fields):
        return None  # Complete in itself.
    if not (fields or whom or pointing):
        return None
    if not whom:
        before = [_whom(asked, answered, people) for asked, answered in turns[:_TURNS]]
        # "Số điện thoại" alone goes on with the person just spoken of; only a word that points back reaches further.
        whom = next(filter(None, before if pointing or going_on else before[:1]), '')
        if not whom or pointing and not several and whom == 'tất cả thành viên':
            return None
    if not fields:
        fields = next(filter(None, (_slots(asked, people)[0] for asked, _ in turns[:_TURNS])), []) if not pointing else []
        if not fields:
            return f'{whom} là ai' if whom != 'tất cả thành viên' else None
    return f"{' và '.join(_named(key, key) for key in fields)} của {whom}"


def followup(hits, message, turns):
    """The whole question for a turn that leans on the ones before it or names a section by its number alone. `turns`: latest first."""
    earlier, going_on = [], False
    for asked, _ in reversed(turns):  # "Tóm tắt I" is "tóm tắt phần I" for "còn II" as well.
        rewritten = section_named(hits, asked, going_on)
        whole, going_on = rewritten or asked, bool(rewritten or _NUMBERED.search(fold(asked)))
        earlier.insert(0, whole)
    numbered = section_named(hits, message, going_on)
    said, turns = numbered or message, [(asked, answer) for asked, (_, answer) in zip(earlier, turns)]
    return completed(hits, said, turns) or each_followup(hits, said, earlier) or list_followup(hits, said, earlier) or question_followup(hits, said, earlier) or numbered


async def people_followup(grounded, request, message, history):
    from app.features.assistant.assistant_documents import retrieval_request
    from app.features.assistant.document_reading import document_hits
    from app.features.knowledge.postgres_context_retriever import PostgresContextRetriever

    history = document_history(history[:grounded.settings.conversation_history_max_messages])
    if not (history or asks_by_number(message)) or len(_tokens(message)) > _MOST_WORDS:
        return None
    base = PostgresContextRetriever(grounded.execution.database, grounded.settings).statement(
        retrieval_request(request), match_only=False).order_by(None).limit(None)
    hits = await document_hits(grounded.execution.database, base)
    turns = [(user.content, assistant.content) for assistant, user in zip(history[::2], history[1::2])]
    return followup(hits, message, turns)
