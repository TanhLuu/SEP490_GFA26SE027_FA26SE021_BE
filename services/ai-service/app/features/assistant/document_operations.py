"""Small semantic decisions; no document content or catalog can supply an intent."""
import json
from app.prompts.registry import PromptContract
from app.features.execution.schemas import Message
from app.features.assistant.intent_router import DecisionValidator, user_intent_payload

OPERATION_PROMPT = PromptContract('assistant.understanding','document-operation-v2',
    'Select the requested document operation only. ANSWER looks up a fact, name, value, condition or rule. '
    'EXPLAIN explains a mechanism or process. COMPARE contrasts sources. SUMMARIZE_SECTION condenses a particular '
    'section; SUMMARIZE_DOCUMENT gives an explicitly requested overview of identified documents. '
    'Mentioning a document does not ask for its summary. Use the current message and prior user request to '
    'resolve follow-ups. Do not answer, select sources or infer an operation from a document catalog. '
    'Use ANSWER for a follow-up asking for another fact about the same subject. '
    'Vietnamese without accents has the same meaning. Follow a requested factual lookup even when the user '
    'says not to summarize. An explicit overview of the selected document is SUMMARIZE_DOCUMENT, regardless of old topics.')
OPERATION_VALIDATOR = DecisionValidator('operation',('ANSWER','EXPLAIN','COMPARE','SUMMARIZE_SECTION','SUMMARIZE_DOCUMENT'))


def operation_messages(state):
    examples=[('Tác giả của văn bản là ai?','ANSWER'),('Điều kiện để tham dự được quy định thế nào?','ANSWER'),
        ('ho so dang ky can nhung giay to nao','ANSWER'),
        ('What method is proposed in the report?','ANSWER'),('Tóm lược các tài liệu đã chọn.','SUMMARIZE_DOCUMENT'),
        ('Giải thích cách cơ chế hoạt động.','EXPLAIN'),('Đối chiếu hai chính sách.','COMPARE'),
        ('Rút gọn riêng phần kết luận.','SUMMARIZE_SECTION')]
    messages=[Message(role='system',content=OPERATION_PROMPT.instruction)]
    for message,operation in examples:
        messages.extend((Message(role='user',content=message),
            Message(role='assistant',content=json.dumps({'operation':operation}))))
    payload=user_intent_payload(state)
    current=payload['current_message']
    if payload['prior_user_requests']:
        current='Previous user requests: '+json.dumps(payload['prior_user_requests'],ensure_ascii=False)+'\nCurrent user request: '+current
    messages.append(Message(role='user',content=current))
    return tuple(messages)
