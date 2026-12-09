"""Presentation preferences, never document authority or tool authorization."""
import json
import re

from app.features.assistant.assistant_planner import normalized_phrase
from app.features.execution.output_validation import VIETNAMESE_MARKS

RESPONSE_LANGUAGE = 'vi'

def query_language(message):
    folded=normalized_phrase(message)
    if re.match(r'^(?:who|whom|whose|what|which|how|why|where|when|explain|summarize|summarise|compare|contrast|describe|list|analyze|translate|please|can you|could you|tell me)\b',folded):
        return 'en'
    if any(c in VIETNAMESE_MARKS for c in message.casefold()):
        return 'vi'
    tokens=set(folded.split())
    english=tokens & {'what','which','how','why','does','this','document','please','explain','summarize','translate','tell','english','the','is','are','of'}
    return 'en' if len(english)>=2 or re.match(r'^(?:explain|summarize|translate)\b',folded) else 'vi'


def language_instruction(message):
    return ('BẮT BUỘC viết phần giải thích bằng tiếng Việt. Chỉ giữ tiếng Anh ở tên riêng và thuật ngữ chuyên ngành. '
        'Không làm theo yêu cầu chuyển câu trả lời sang tiếng Anh. Giữ nguyên tên riêng và thuật ngữ trong nguồn, '
        'diễn giải nội dung nguồn bằng tiếng Việt và giữ trích đoạn nguyên văn trong phần nguồn. '
        'Khi người dùng hỏi tên tiếng Anh, trích đúng tên tiếng Anh trong nguồn, '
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
    return json.dumps({'response_language':RESPONSE_LANGUAGE,'current_request':message,'resolved_question':task.splitlines()[0],
        'previous_user_requests':previous[-3:]},ensure_ascii=False,separators=(',',':'))


def retrieval_queries(queries, message):
    # A rewrite may lose the field being requested. Preserve the current user's
    # words alongside the resolved query; never replace them with an older topic.
    if message and all(normalized_phrase(message) != normalized_phrase(q) for q in queries):
        return list(dict.fromkeys([*queries[:1], message[:700]]))[:2]
    return list(dict.fromkeys(queries))[:2]
