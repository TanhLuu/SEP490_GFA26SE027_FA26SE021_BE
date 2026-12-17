"""Small semantic decisions; no document content or catalog can supply an intent."""
import json
import re
from app.prompts.registry import PromptContract
from app.features.execution.schemas import Message
from app.features.assistant.intent_router import DecisionValidator, user_intent_payload

OPERATION_PROMPT = PromptContract('assistant.understanding','document-operation-v3',
    'Select the requested document operation only. ANSWER looks up a fact, name, value, condition or rule. '
    'EXTRACT_ALL lists every item of one kind in the selected documents, such as all members, people, '
    'companies, participants, products or deadlines; use it when the user asks for a complete list, all or every item. '
    'EXPLAIN explains a mechanism or process. COMPARE contrasts sources. SUMMARIZE_SECTION condenses a particular '
    'section; SUMMARIZE_DOCUMENT gives an explicitly requested overview of identified documents. '
    'Mentioning a document does not ask for its summary. Use the current message and prior user request to '
    'resolve follow-ups. Do not answer, select sources or infer an operation from a document catalog. '
    'Use ANSWER for a follow-up asking for another fact about the same subject. '
    'Vietnamese without accents has the same meaning. Follow a requested factual lookup even when the user '
    'says not to summarize. An explicit overview of the selected document is SUMMARIZE_DOCUMENT, regardless of old topics.')
DOCUMENT_OPERATIONS = ('ANSWER','EXPLAIN','COMPARE','SUMMARIZE_SECTION','SUMMARIZE_DOCUMENT','EXTRACT_ALL')
OPERATION_VALIDATOR = DecisionValidator('operation',DOCUMENT_OPERATIONS)

SOCIAL_PROMPT = PromptContract('assistant.understanding','social-operation-v1',
    'Choose the current social act, without answering or returning to an earlier document topic. '
    'GREETING is a greeting; ACK is thanks, correction or request withdrawal; CLOSE is goodbye; '
    'HELP asks what the assistant can do; IDENTITY asks who the assistant is. Return only the supplied JSON schema.')
SOCIAL_VALIDATOR = DecisionValidator('operation',('GREETING','ACK','CLOSE','HELP','IDENTITY'))

# Explicit complete-list wording. A small classifier can still call these ANSWER,
# which keeps only the few best passages; the wording alone is enough evidence.
_LIST_VERB = re.compile(r'\b(?:liet ke|ke ten|ke ra|danh sach|list all|list every|list the|enumerate|show all)\b')
_ALL_ITEMS = re.compile(r'\b(?:dua ra|cho (?:toi |minh )?(?:biet |xem )?|neu|show|give me|tra ve)\s*(?:het\s+)?'
                        r'(?:tat ca|toan bo|het)\b')
_WHO_ALL = re.compile(r'\b(?:tat ca|toan bo)\b.*\b(?:la ai|gom (?:nhung )?ai|co (?:nhung )?ai|nhung ai|gom nhung gi|nhung gi)\b')
_SUMMARY_WORDS = re.compile(r'\b(?:tom tat|tom luoc|tong hop|khai quat|summary|summari[sz]e|overview)\b')


def extraction_request(message):
    from app.features.assistant.assistant_grounding import words
    folded = ' '.join(words(message))
    if not folded or _SUMMARY_WORDS.search(folded):
        return False
    return bool(_LIST_VERB.search(folded) or _ALL_ITEMS.search(folded) or _WHO_ALL.search(folded))


def operation_messages(state, *, social=False):
    if social:
        examples=[('Chào bạn','GREETING'),('Không cần nữa, mình vừa nhập thử.','ACK'),
            ('Tạm biệt','CLOSE'),('Bạn có thể giúp tôi những gì?','HELP'),('Who are you?','IDENTITY')]
        prompt=SOCIAL_PROMPT
    else:
        examples=[('Tác giả của văn bản là ai?','ANSWER'),('Điều kiện để tham dự được quy định thế nào?','ANSWER'),
            ('ho so dang ky can nhung giay to nao','ANSWER'),
            ('What method is proposed in the report?','ANSWER'),('Tóm lược các tài liệu đã chọn.','SUMMARIZE_DOCUMENT'),
            ('Giải thích cách cơ chế hoạt động.','EXPLAIN'),('Đối chiếu hai chính sách.','COMPARE'),
            ('Rút gọn riêng phần kết luận.','SUMMARIZE_SECTION'),
            ('Liệt kê tất cả thành viên trong báo cáo.','EXTRACT_ALL'),
            ('Danh sách các công ty tham dự','EXTRACT_ALL'),
            ('ke ten toan bo nguoi trong ban dieu hanh','EXTRACT_ALL'),
            ('List every product mentioned in the document.','EXTRACT_ALL'),
            ('Ai là trưởng ban tổ chức?','ANSWER')]
        prompt=OPERATION_PROMPT
    messages=[Message(role='system',content=prompt.instruction)]
    for message,operation in examples:
        messages.extend((Message(role='user',content=message),
            Message(role='assistant',content=json.dumps({'operation':operation}))))
    payload=user_intent_payload(state)
    current=payload['current_message']
    if payload['prior_user_requests'] and not social:
        current='Previous user requests: '+json.dumps(payload['prior_user_requests'],ensure_ascii=False)+'\nCurrent user request: '+current
    messages.append(Message(role='user',content=current))
    return tuple(messages)
