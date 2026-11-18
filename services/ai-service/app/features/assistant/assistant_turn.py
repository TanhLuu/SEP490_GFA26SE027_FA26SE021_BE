"""Bounded semantic turn planning; documents and old model prose never grant authority."""
import hashlib
import json
import re
from dataclasses import dataclass, replace


from app.features.execution.schemas import ExecutionRequest, Message
from app.core.errors import ErrorCode, ExecutionError
from app.features.execution.output_validation import strict_object, reject_output


PLANNING_CAPABILITY = 'assistant.understanding'


def text_schema(*, questions=True, dialogue=False):
    # Keep the provider grammar simple. Some local runtimes mishandle Unicode
    # regexes (invalid escapes / continued generation). Validate decoded prose
    # and turn-specific constraints in JsonTextValidator, for every provider.
    prose = {'type':'string'}
    if dialogue:
        # A short social reply needs only Latin/Vietnamese characters. Keep the
        # grammar to one range expression; no Unicode escapes or huge bounds.
        prose['pattern'] = '^[ -~À-ɏ̀-ͯḀ-ỿ]*$' if questions else '^[ ->@-~À-ɏ̀-ͯḀ-ỿ]*$'
    elif not questions:
        prose['pattern'] = '^[^?]*$'
    # Large string bounds produce huge/invalid grammars on some local runtimes.
    # The token cap plus decoded max_chars validator enforce the actual limit.
    return {'type': 'object', 'properties': {'text': prose},
        'required': ['text'], 'additionalProperties': False}


@dataclass(frozen=True)
class JsonTextValidator:
    inner: object
    questions: bool = True
    require_question: bool = False
    # Plain-prose generation: under a JSON grammar small models sometimes switch to unicode escapes and
    # misspell Vietnamese. A {"text"} object is still accepted when the model writes one by itself.
    allow_plain: bool = False
    output_language: str | None = None
    language_evidence: str = ''

    @property
    def failure_code(self):
        return self.inner.failure_code

    @property
    def repair_instruction(self):
        guidance='' if self.questions else ('Đây là lời ghi nhận hoặc kết thúc. Chỉ đáp ngắn gọn rồi dừng. '
            'Không viết câu hỏi, kể cả câu hỏi dùng dấu chấm; không hỏi người dùng có cần hỗ trợ nữa không.')
        if self.output_language:
            guidance+=' Ngôn ngữ giải thích: '+('English' if self.output_language=='en' else 'tiếng Việt')+'. Giữ nguyên tên riêng/đoạn trích có nguồn.'
        return guidance+' '+getattr(self.inner,'repair_instruction','')

    def validate(self, value):
        text = None
        try:
            data = json.loads(value, object_pairs_hook=strict_object)
            if isinstance(data, dict) and set(data) == {'text'} and isinstance(data['text'], str):
                text = data['text']
        except (TypeError, ValueError):
            pass
        if text is None and self.allow_plain and isinstance(value, str) and not value.lstrip().startswith(('{', '[')):
            text = value.strip()
        if text is None:
            reject_output(self.failure_code, 'TEXT_JSON_CONTRACT')
        # Validate the outgoing speech act, never match user messages.
        interrogative=re.search(r'\b(?:có|cần|muốn)\b[^.!?\n]{0,120}\b(?:không|chưa|gì|nào)\s*(?:ạ|nhỉ|nhé|vậy)?[.!]?\s*$',text,re.I)
        if (not self.questions and ('?' in text or interrogative)) or (self.require_question and '?' not in text):
            reject_output(self.failure_code, 'DIALOGUE_STATE')
        validated=self.inner.validate(text)
        if self.output_language:
            from app.features.assistant.assistant_answer_language import validate_preferred_language
            validate_preferred_language(validated,self.output_language,self.language_evidence,self.failure_code)
        return validated


def _clip(value, limit):
    if len(value) <= limit:
        return value
    marker = ' … [đã rút gọn] … '
    if limit <= len(marker) + 2:
        return value[:limit]
    available = limit - len(marker)
    return value[:(available + 1) // 2] + marker + value[-(available // 2):]


def compact_history(rows, budget):
    """Preserve paired roles and recent user subjects even if the latest answer is long.

    This is an ephemeral view of owned messages, not a second persistent memory.
    Zero budget means no history. Partial text is visibly marked and never evidence.
    """
    pairs, used = [], 0
    for index in range(0, len(rows) - 1, 2):
        assistant, user = rows[index:index + 2]
        if assistant.role != 'ASSISTANT' or user.role != 'USER' or assistant.execution_id != user.execution_id:
            break
        remaining = budget - used
        if remaining < 64:
            break
        # Bounded per-pair context leaves room for the earlier named subject
        # across short follow-ups/social turns. Never send an orphan role.
        allowance = min(1600, remaining)
        u = _clip(user.content, min(700, allowance // 2))
        a = _clip(assistant.content, allowance - len(u))
        pairs.insert(0, (Message(role='user', content=u), Message(role='assistant', content=a)))
        used += len(u) + len(a)
    return tuple(message for pair in pairs for message in pair)


def planning_key(request):
    if request.idempotency_key is None:
        return None
    # Different capability namespace; callers cannot collide a final-turn key
    # with an internal planning step. Bind actor/conversation as well as key.
    value = [str(request.conversation_id), request.external_actor_id, request.idempotency_key]
    return hashlib.sha256(json.dumps(value, separators=(',', ':')).encode()).hexdigest()


def state_payload(users, pending_question, topic_hint, message):
    choices = []
    if pending_question:
        choices = re.findall(r'(?m)^\s*\d+[.)]\s+(.+)$', pending_question)
        if not choices:
            alternatives = re.split(r'\s+(?:hay|hoặc)\s+', pending_question.rstrip('?'), maxsplit=1, flags=re.I)
            choices = alternatives if len(alternatives) == 2 else []
    # This annotates the assistant's explicit question syntax, never matches a
    # user's response or decides which option they meant. The model resolves it.
    return json.dumps({'state': {'recent_user_requests': users, 'pending_question': pending_question,
        'offered_choices': [{'position': i+1, 'text': c[:400]} for i,c in enumerate(choices[:5])],
        'topic_hint': topic_hint}, 'current_message': message}, ensure_ascii=False, separators=(',', ':'))


def grounded_reference(history, budget):
    """A bounded discourse reference, never reusable factual evidence.

    Only owned, paired turns already selected by the history budget qualify.
    Both answer and cited text are retained so the planner cannot turn an
    unsupported name invented in old model prose into a validated subject.
    """
    if budget < 256:
        return None
    for assistant, user in zip(history[::2], history[1::2]):
        citations = getattr(assistant, 'citations', ())
        if (assistant.role != 'ASSISTANT' or user.role != 'USER'
                or assistant.execution_id != user.execution_id or not citations):
            continue
        sources = []
        for citation in citations:
            # Persisted citations are dictionaries; no raw document/ID lookup.
            if not isinstance(citation, dict):
                continue
            for key in ('title', 'excerpt'):
                value = citation.get(key)
                if isinstance(value, str) and value.strip() and value not in sources:
                    sources.append(value)
        if sources:
            from app.features.assistant.assistant_topic import stored_topic, quoted_topic
            topic=next((stored_topic(c) for c in citations if isinstance(c,dict) and stored_topic(c)),None)
            if topic is None:
                # Compatibility with conversations written before topic labels.
                # Only the same cited document may lend an earlier named label.
                for previous in history[::2]:
                    for old in getattr(previous,'citations',()):
                        if not isinstance(old,dict):continue
                        if any(isinstance(c,dict) and (
                                (old.get('external_document_id') and all(c.get(k)==old.get(k) for k in
                                    ('source_type','external_source_id','external_document_id','source_version')))
                                or (not old.get('external_document_id') and not c.get('external_document_id')
                                    and old.get('title') and old.get('excerpt') and
                                    c.get('title')==old['title'] and c.get('excerpt')==old['excerpt']))
                                for c in citations):
                            topic=stored_topic(old) or quoted_topic(previous.content,old.get('title'))
                            if topic:break
                    if topic:break
            title=next((c.get('title') for c in citations if isinstance(c,dict)
                and isinstance(c.get('title'),str) and c['title'].strip()),None)
            title=title[:256] if title else None
            # Reserve identity and JSON overhead BEFORE dividing the text
            # budget. Dropping IDs after allocating all space to prose made
            # ordinary follow-ups lose their selected document.
            value={'reply':'','cited_text':'','document_ids':list(dict.fromkeys(
                c['external_document_id'] for c in citations if isinstance(c,dict) and c.get('external_document_id')))}
            if title:value['document_title']=title
            if topic:value['topic']=topic
            cap=min(1200,budget)
            allowance=cap-len(json.dumps(value,ensure_ascii=False))
            cited_limit=max(len(title)+1 if title else 0,allowance//2)
            reply_limit=allowance-cited_limit
            if reply_limit<64:return None
            cited='\n'.join(sources)
            # The identity comes from persisted citation metadata, not from
            # whether the latest generated sentence repeats the program name.
            if title:
                remainder=cited[len(sources[0]):].lstrip('\n')
                cited=title+'\n'+_clip(remainder,max(0,cited_limit-len(title)-1))
            else:cited=_clip(cited,cited_limit)
            value.update(reply=_clip(assistant.content,reply_limit),cited_text=cited)
            # Quotes/newlines take extra JSON characters. Trim prose, keeping
            # the identity and at least a short source-backed reference.
            overflow=len(json.dumps(value,ensure_ascii=False))-cap
            if overflow>0:value['reply']=_clip(value['reply'],max(0,len(value['reply'])-overflow))
            return value if len(value['reply'])>=64 and len(json.dumps(value,ensure_ascii=False))<=cap else None
    return None


def turn_source(assistant,user):
    return 'DOCUMENTS' if getattr(assistant, 'citations', ()) else 'CHAT'


def active_history_users(history,selected,source):
    """An ephemeral topic segment inside the existing history budget.

    Keep each document's topic separate from the next one. This cannot grant source access.
    """
    users=[m.content for m in selected if m.role=='user']
    if source=='CHAT':return users
    active=[];documents=None
    for index,(assistant,user) in enumerate(zip(history[:len(selected):2],history[1:len(selected):2])):
        kind=turn_source(assistant,user)
        if kind not in {'CHAT',source}:break
        if kind=='DOCUMENTS':
            ids={c.get('external_document_id') for c in assistant.citations if isinstance(c,dict) and c.get('external_document_id')}
            if ids and documents and not ids.intersection(documents):break
            if ids:documents=ids if documents is None else documents.intersection(ids)
        active.append(users[-1-index])
    return list(reversed(active))


def planning_command(request, message, settings, history):
    from app.features.assistant.assistant_planner import planner_prefix, planner_payload
    from app.features.assistant.assistant_policy import document_history
    history = document_history(history)
    # Reserve for the larger prefix first; add its examples only when an
    # actual grounded referent survived the history allowance.
    overhead = sum(len(m.content) for m in planner_prefix(reference=True))
    budget = min(settings.assistant_history_max_chars, settings.conversation_history_max_chars,
                 max(0, settings.conversation_input_max_chars - overhead - len(message) - 512))
    # Reserve room for the explicit topic hint/pending question as well as the
    # paired dialogue view. A zero SA budget disables both representations.
    selected = compact_history(history, budget // 2)
    users = [m.content for m in selected if m.role == 'user']
    pending = selected[-1].content if selected and history and getattr(history[0],'turn_kind','').startswith('documents-dialogue-clarify-v1') and '?' in selected[-1].content else None
    hint = None
    for i in range(0, len(selected), 2):
        assistant, user = history[i:i+2]
        if getattr(assistant, 'citations', ()):
            hint = _clip(user.content, min(700, budget // 2))
            break
    hint = hint or next((u for u in reversed(users) if '?' in u), None)
    state = state_payload(users, pending, hint, message)
    if selected and history:
        # A clarification/social turn does not replace the business topic.
        source='CHAT'
        for assistant,user in zip(history[:len(selected):2],history[1:len(selected):2]):
            if assistant.execution_id!=user.execution_id:
                break
            kind=turn_source(assistant,user)
            if kind!='CHAT':source=kind;break
        data=json.loads(state);data['state']['last_answer_source']=source
        scoped=active_history_users(history,selected,source)
        data['state']['recent_user_requests']=scoped
        data['state']['topic_hint']=scoped[-1] if scoped else None
        state=json.dumps(data,ensure_ascii=False,separators=(',',':'))
    if selected and json.loads(state)['state'].get('last_answer_source')=='DOCUMENTS':
        data = json.loads(state)
        # Sharing the same SA history allowance prevents a second unbounded
        # memory channel. With history disabled no reference is created.
        remaining = budget - len(json.dumps(data['state'], ensure_ascii=False))
        reference = grounded_reference(history[:len(selected)], remaining)
        if reference is not None:
            data['state']['grounded_reference'] = reference
            state = json.dumps(data, ensure_ascii=False, separators=(',', ':'))
    prefix = planner_prefix(reference=bool(json.loads(state)['state'].get('grounded_reference')))
    if sum(len(m.content) for m in prefix) + len(state) > settings.conversation_input_max_chars:
        raise ExecutionError(ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE)
    return ExecutionRequest(tenant_id=request.tenant_id, capability=PLANNING_CAPABILITY,
        correlation_id=request.correlation_id, idempotency_key=planning_key(request),
        requested_max_output_tokens=settings.planning_output_tokens,
        messages=(*prefix, Message(role='user', content=planner_payload(state)))), len(selected), selected, state


def turn_metadata(result, planning, history_count):
    return replace(result, history_message_count_used=history_count,
        output_repaired=result.output_repaired or planning.output_repaired)
