"""Presentation preferences, never document authority or tool authorization."""
import json
import re

from app.features.assistant.assistant_planner import normalized_phrase
from app.features.execution.output_validation import VIETNAMESE_MARKS


def answer_language(message):
    folded=normalized_phrase(message)
    # Only explicit output/translation requests override the question language.
    # Asking for an English NAME is not a request to translate the whole reply.
    if re.search(r'\b(?:in|into) (?:vietnamese|tieng viet)\b|\b(?:bang|sang) tieng viet\b',folded):
        return 'vi'
    if re.search(r'\b(?:in|into) english\b|\b(?:bang|sang) tieng anh\b|\b(?:tra loi|giai thich|tom tat) tieng anh\b',folded):
        return 'en'
    if re.match(r'^(?:who|whom|whose|what|which|how|why|where|when|explain|summarize|translate|please|can you|could you|tell me)\b',folded):
        return 'en'
    if any(c in VIETNAMESE_MARKS for c in message.casefold()):
        return 'vi'
    tokens=set(folded.split())
    english=tokens & {'what','which','how','why','does','this','document','please','explain','summarize','translate','tell','english','the','is','are','of'}
    return 'en' if len(english)>=2 or re.match(r'^(?:explain|summarize|translate)\b',folded) else 'vi'


def language_instruction(message):
    language='English' if answer_language(message)=='en' else 'tiếng Việt'
    return ('BẮT BUỘC viết phần giải thích bằng '+language+'. Truy vấn tìm kiếm tiếng Anh không thay đổi ngôn ngữ trả lời. Giữ nguyên tên riêng, tiêu đề và đoạn trích từ nguồn, '
        'kể cả khi khác ngôn ngữ giải thích. Khi người dùng hỏi tên tiếng Anh, trích đúng tên tiếng Anh trong nguồn, '
        'không dịch thành tên tiếng Việt. Bản dịch/diễn giải phải ghi rõ và không thay thế nguyên văn nguồn. '
        'Khi hỏi tên, trả đúng tên với lời dẫn ngắn; không tự thêm mô tả chủ đề hoặc nhắc tên file. '
        'Thuật ngữ giữ nguyên hoặc dịch trọn vẹn, không ghép nửa từ tiếng Việt với nửa từ tiếng Anh. '
        'Tổ chức/nhóm trong đoạn tài liệu không chứng minh danh tính hoặc người đứng đầu hiệp hội đang chọn trên ứng dụng. '
        'Không đồng nhất hai đối tượng này và không dùng câu trả lời AI cũ để xác nhận danh tính. '
        'Ưu tiên trả lời câu hỏi cụ thể; không lặp câu hỏi để yêu cầu người dùng tự trả lời.')


def generation_question(message, task, state):
    # Earlier USER requests can resolve "I was asking you" without treating old
    # assistant prose as verified facts. Their length is in the history budget.
    previous=json.loads(state).get('state',{}).get('recent_user_requests',[])
    return json.dumps({'response_language':answer_language(message),'current_request':message,'resolved_question':task.splitlines()[0],
        'previous_user_requests':previous[-3:]},ensure_ascii=False,separators=(',',':'))


def bounded_search_plan(state, message):
    from app.features.assistant.assistant_planner import TurnPlan
    # Failed understanding is not proof that the user's question lacks a subject.
    # Search only already-approved documents; never execute an invented tool.
    previous=json.loads(state).get('state',{}).get('recent_user_requests',[])
    queries=tuple(dict.fromkeys(q[:700] for q in [message,*reversed(previous[-1:])]))[:2]
    return TurnPlan('SEARCH_ASSOCIATION_DOCUMENTS',queries,subject=message[:200])


def reference_queries(queries,state,used_reference,message=''):
    # The rewrite can preserve a filename yet lose the original requested field.
    # Keep the owned user's question alongside it, under the same total topK.
    from app.features.assistant.assistant_evidence import needs_previous_context
    if not used_reference and not needs_previous_context(message):
        return queries
    from app.features.assistant.assistant_social import social_act
    previous=json.loads(state).get('state',{}).get('recent_user_requests',[])
    candidate=next((q[:700] for q in reversed(previous) if not social_act(q)),None)
    return list(dict.fromkeys([*queries[:1],*([candidate] if candidate else queries[1:])]))[:2]
