import unicodedata
import pytest
from app.core.vietnamese_policy import is_vietnamese_prose


@pytest.mark.parametrize('text', [
    'Doanh nghiệp nộp hồ sơ đăng ký và đóng hội phí hằng năm.',
    'Công ty Acme hoạt động tại Việt Nam.',
    'Ông John Smith là người phụ trách dự án.',
    'Nguyễn Văn An trao đổi với John Smith về kế hoạch hợp tác.',
    'Hệ thống dùng AI, API, CRM và mô hình Random Forest.',
    'Men gốm có chứa oxit cobalt hay không?',
    'So sánh cấu trúc protein và ADN.',
    'Xung laser kéo dài bao lâu?',
    'Tài liệu của Microsoft trình bày về machine learning và deep learning.',
    'BizConnect kết nối doanh nghiệp qua LinkedIn và Zalo.',
    'Phí là 2.000.000 VND, đóng trước ngày 20/12/2026.',
    'Liên hệ john.smith@example.com hoặc https://example.com/member-policy.',
    'ĐIỀU LỆ HIỆP HỘI DOANH NGHIỆP',
    'Tóm tắt nội dung chính bằng tiếng Việt.',
    'tom tat noi dung tai lieu',
    'API', 'CRM là gì?', '1', 'Công ty AcmeCloud tuyển nhân sự.',
    'VCCI hỗ trợ doanh nghiệp TNHH theo tiêu chuẩn ISO.',
    'Công ty ACME tham gia hội thảo tại TP.HCM.',
    'Chương II: Quyền và nghĩa vụ của hội viên.\na) Nộp hồ sơ.\nb) Đóng hội phí.',
    'Hội viên thực hiện theo điểm b khoản 2 của điều lệ.',
    'Điều 7.1 trong file nêu gì?',
    'PGS. TS. Nguyễn Văn An hỗ trợ DNNVV chuyển đổi CNTT, TMĐT, v.v.',
])
def test_accepts_vietnamese_with_names_and_explicit_terms(text):
    assert is_vietnamese_prose(text)


@pytest.mark.parametrize('text', [
    'The annual membership fee is 2000000 VND.',
    'Please summarize this document.',
    'What does article 7 of this file say?',
    'Tài liệu này rất quan trọng. Please read the instructions carefully.',
    'Nội dung: The Annual Membership Fee Is Required.',
    'Nội dung: THE ANNUAL MEMBERSHIP FEE IS REQUIRED.',
    'Nội dung: “All members must submit the application.”',
    'Nội dung: `Please submit the application.`',
    'Nội dung: ```text\nAll members must submit the application.\n```',
    'Nội dung: membership requirements.',
    'Doanh nghiệp cần được Approved.',
    'Công ty Acme. Please Submit The Application.',
    'Hệ thống dùng AI. The API is available to all members.',
    'API server is available.',
    'Nội dung: 会员需要提交申请。',
    'Nội dung: Thís dócument contains English prose.',
    'I can go.',
    'I go.',
    'Nội dung: INVOICE.',
    'Nội dung: EXCELLENT SERVICE.',
])
def test_rejects_foreign_prose_even_inside_otherwise_vietnamese_content(text):
    assert not is_vietnamese_prose(text)


def test_one_english_sentence_cannot_hide_in_a_long_answer():
    text = 'Doanh nghiệp cần nộp hồ sơ gia nhập.\n' * 3000
    assert is_vietnamese_prose(text)
    assert not is_vietnamese_prose(text + 'The membership fee is payable annually.')


def test_unicode_normalization_keeps_valid_vietnamese():
    assert is_vietnamese_prose(unicodedata.normalize('NFD', 'Hiệp hội hỗ trợ doanh nghiệp.'))


def test_technical_question_with_product_name_stays_vietnamese():
    assert is_vietnamese_prose("Ai kiểm tra micro trước buổi diễn?")
    assert is_vietnamese_prose("Công suất Orion là bao nhiêu?")
    assert not is_vietnamese_prose("Công suất Orion is above the limit.")
