"""Scope and social replies contain no service-sourced business facts."""

from app.core.vietnamese_policy import is_vietnamese_prose

CLARIFICATION_HEADS = ('Bạn muốn tìm hiểu nội dung nào trong tài liệu?',
                       'What would you like to find in the documents?')


def document_label(document):
    title = ' '.join(document['title'].split())[:240]
    return title if title and is_vietnamese_prose(title) else 'Tài liệu'


def document_choices(documents):
    return '\n'.join(f"{document['index']}. {document_label(document)}" for document in documents)


def scope_response(message, mode, act, *, documents=()):
    if mode == 'ASK_CLARIFICATION':
        head = CLARIFICATION_HEADS[0]
        if len(documents) == 1:
            return head + '\nTài liệu đang chọn:\n' + document_choices(documents)
        if documents:
            label = 'Bạn có thể nêu chủ đề hoặc chọn tài liệu:'
            return head + '\n' + label + '\n' + document_choices(documents[:5])
        return head
    if mode == 'OUT_OF_SCOPE':
        return (
            'Tôi chỉ trả lời từ tài liệu của hiệp hội mà bạn được phép đọc. '
            'Tôi không tra cứu gói đang dùng, thời hạn, thanh toán hay dữ liệu tài khoản thực tế. '
            'Bạn có thể kiểm tra ở màn hình hội viên hoặc thanh toán tương ứng.')
    if mode != 'ANSWER_DIRECTLY':
        return None
    replies = {
        'GREETING': 'Xin chào! Bạn muốn tìm hiểu nội dung gì trong tài liệu?',
        'ACK': 'Tôi hiểu rồi. Khi cần, bạn có thể hỏi tiếp về tài liệu.',
        'CLOSE': 'Tạm biệt bạn!',
        'IDENTITY': 'Tôi là trợ lý tài liệu của hiệp hội bạn đang chọn trên màn hình.',
        'HELP': 'Tôi giúp tra cứu, giải thích, tóm tắt và so sánh nội dung tài liệu hiệp hội được cấp quyền, '
                'kèm nguồn tham khảo. Nếu chưa có bằng chứng, tôi sẽ nói rõ.',
    }
    return replies[act]
