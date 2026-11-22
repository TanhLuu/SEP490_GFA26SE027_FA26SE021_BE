"""Trim optional history before lower-ranked document blocks, never the current question."""
import json
from app.features.execution.schemas import Message
from app.core.errors import ErrorCode, ExecutionError


def fit_messages(messages, selection):
    if selection.model_kind == 'EMBEDDING' or selection.context_window is None:
        return messages
    available = selection.context_window - (selection.max_output_tokens or 0)
    rows = list(messages)
    def size(): return sum(len(row.content) for row in rows)
    current = max((i for i, row in enumerate(rows) if row.role == 'user'), default=len(rows)-1)
    index = 1
    # Oldest role pairs first. They include routing examples; the system contract stays intact.
    while index < current and size() > available:
        if rows[index].role == 'user' and index+1 < current and rows[index+1].role == 'assistant':
            del rows[index:index+2]
            current -= 2
        else:
            index += 1
    # A routing request carries its bounded history in JSON, separately from current_message.
    if size() > available and current >= 0:
        try:
            payload = json.loads(rows[current].content)
            if isinstance(payload, dict) and isinstance(payload.get('current_message'), str):
                for key in ('context', 'previous_grounded_reply', 'clarification', 'topic'):
                    if size() <= available: break
                    payload.pop(key, None)
                    rows[current] = Message(role='user', content=json.dumps(payload, ensure_ascii=False, separators=(',',':')))
        except (ValueError, TypeError):
            pass
    for index, row in enumerate(rows[:current]):
        if size() <= available: break
        if row.role != 'user': continue
        # Context payloads are complete JSON objects in relevance order; never cut a fact midway.
        if row.content.startswith('Tài liệu tham khảo:\n'):
            blocks = row.content.split('\n')[1:]
            while blocks and size() > available:
                blocks.pop()
                rows[index] = Message(role='user', content='Tài liệu tham khảo:\n'+'\n'.join(blocks))
        elif row.content.startswith('[CONTEXT '):
            content = row.content
            while content and size() > available:
                tail = content.rfind('[CONTEXT ')
                content = content[:tail].rstrip() if tail >= 0 else ''
                if content: rows[index] = Message(role='user', content=content)
                else: rows[index] = Message(role='user', content='Không có đoạn tài liệu trong giới hạn ngữ cảnh.')
    if size() > available:
        raise ExecutionError(ErrorCode.POLICY_NOT_CONFIGURED)
    return tuple(rows)
