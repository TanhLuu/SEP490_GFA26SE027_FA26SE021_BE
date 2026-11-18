"""Scope and social replies contain no service-sourced business facts."""
from app.features.assistant.assistant_language import answer_language


CLARIFICATION_HEADS = ('Bạn muốn tìm hiểu nội dung nào trong tài liệu?',
                       'What would you like to find in the documents?')


def scope_response(message, mode, act, *, documents=()):
    english = answer_language(message) == 'en'
    if mode == 'ASK_CLARIFICATION':
        head = CLARIFICATION_HEADS[1 if english else 0]
        def title(document):return ' '.join(document['title'].split())[:240]
        if len(documents) == 1:
            label = 'Selected document: ' if english else 'Tài liệu đang chọn: '
            return head + '\n' + label + title(documents[0])
        if documents:
            label = 'You can name a topic or choose a document:' if english else 'Bạn có thể nêu chủ đề hoặc chọn tài liệu:'
            return head + '\n' + label + '\n' + '\n'.join(f"{d['index']}. {title(d)}" for d in documents[:5])
        return head
    if mode == 'OUT_OF_SCOPE':
        return (
            'I can answer from the association documents you are allowed to read. '
            'I cannot check your current plan, expiry, payments or other account data. '
            'Please check the relevant membership or billing screen.' if english else
            'Tôi chỉ trả lời từ tài liệu của hiệp hội mà bạn được phép đọc. '
            'Tôi không tra cứu gói đang dùng, thời hạn, thanh toán hay dữ liệu tài khoản thực tế. '
            'Bạn có thể kiểm tra ở màn hình hội viên hoặc thanh toán tương ứng.')
    if mode != 'ANSWER_DIRECTLY':
        return None
    replies = {
        'GREETING': ('Hello! What would you like to find in the documents?',
                     'Xin chào! Bạn muốn tìm hiểu nội dung gì trong tài liệu?'),
        'ACK': ('Understood. You can ask another question about the documents whenever you are ready.',
                'Tôi hiểu rồi. Khi cần, bạn có thể hỏi tiếp về tài liệu.'),
        'CLOSE': ('Goodbye!', 'Tạm biệt bạn!'),
        'IDENTITY': ('I am the document assistant for the association selected on your screen.',
                     'Tôi là trợ lý tài liệu của hiệp hội bạn đang chọn trên màn hình.'),
        'HELP': ('I can find, explain, summarize and compare information in the association documents '
                 'you are allowed to read, with source references. I will say when evidence is missing.',
                 'Tôi giúp tra cứu, giải thích, tóm tắt và so sánh nội dung tài liệu hiệp hội được cấp quyền, '
                 'kèm nguồn tham khảo. Nếu chưa có bằng chứng, tôi sẽ nói rõ.'),
    }
    return replies[act][0 if english else 1]
