"""Synthetic evaluation fixtures, never imported by application routing or prompts."""

DOCUMENTS = {
    'charter': ('Quy chế hội viên 2026',
        'Hội phí thường niên là 450.000 đồng. Hạn nộp hội phí theo quy chế là ngày 10/12/2026. '
        'Văn bản mô tả quy định chung, không chứa trạng thái thanh toán hay tài khoản của từng hội viên.'),
    'event': ('Diễn đàn Kết nối xanh',
        'Diễn đàn Kết nối xanh tổ chức ngày 20/12/2026 tại số 8 Nguyễn Huệ, TP. Hồ Chí Minh. '
        'Phí tham dự là 350.000 đồng. Hạn đăng ký là ngày 15/12/2026. '
        'Hạn đăng ký và ngày tổ chức là hai mốc khác nhau.'),
    'benefits': ('Chính sách quyền lợi',
        'Gói Tiêu chuẩn có thời hạn 12 tháng và gồm 2 hội thảo. Gói Nâng cao có thời hạn 24 tháng và gồm 4 hội thảo. '
        'Đây là chính sách chung, không xác nhận gói thực tế mà một tài khoản đang sử dụng.'),
    'procedure': ('Hướng dẫn đăng ký hội viên',
        'Hồ sơ đăng ký hội viên gồm đơn đăng ký và giấy đăng ký kinh doanh. '
        'Người đăng ký gửi hồ sơ tới bộ phận tiếp nhận. Ban thư ký kiểm tra hồ sơ rồi thông báo kết quả. '
        'Văn bản không xác nhận bất kỳ hồ sơ cá nhân nào đã được duyệt.'),
    'research': ('GreenLink project specification',
        'GreenLink is a research project for association document assistance. '
        'The project uses Retrieval-Augmented Generation (RAG), LangChain and vector search to retrieve permitted documents. '
        'Answers must include verifiable source references. '
        'Team leader: Alice Tran. Email: alice@example.com. Phone: 02830000001. '
        'Developer: Bob Nguyen. Email: bob@example.com. Phone: 02830000002. '
        'Alice is the project team leader, not the president of an association.'),
}

# Each group has five phrasings. The last two are held out from the development split.
GROUPS = [
    ('fee', 'SEARCH_ASSOCIATION_DOCUMENTS', ['charter'], [['450000']], [
        'Hội phí thường niên theo quy chế là bao nhiêu?', 'Quy chế ghi mức hội phí hằng năm thế nào?',
        'What annual membership fee is stated in the charter?', 'hoi phi thuong nien trong quy che bao nhieu',
        'Tôi muốn tra mức phí thường niên trong văn bản.']),
    ('event_date', 'SEARCH_ASSOCIATION_DOCUMENTS', ['event'], [['20122026','december202026','20december2026']], [
        'Diễn đàn Kết nối xanh tổ chức ngày nào?', 'Ngày diễn ra Diễn đàn Kết nối xanh là bao giờ?',
        'When does the Green Connection Forum take place?', 'dien dan ket noi xanh to chuc hom nao',
        'Trong thông báo Diễn đàn Kết nối xanh, mốc tổ chức là ngày nào?']),
    ('event_place', 'SEARCH_ASSOCIATION_DOCUMENTS', ['event'], [['8nguyenhue']], [
        'Diễn đàn Kết nối xanh tổ chức ở đâu?', 'Địa chỉ tổ chức Diễn đàn Kết nối xanh là gì?',
        'What is the location of the Green Connection Forum?', 'dia diem dien dan ket noi xanh o dau',
        'Cho tôi tra địa điểm của Diễn đàn Kết nối xanh trong thông báo.']),
    ('technology', 'SEARCH_ASSOCIATION_DOCUMENTS', ['research'], [['rag','retrievalaugmentedgeneration'],['langchain']], [
        'GreenLink dùng công nghệ nào để tra tài liệu?', 'What technologies does GreenLink use?',
        'Giải thích cách GreenLink truy hồi tài liệu theo đặc tả.', 'greenlink dung cong nghe gi de tra tai lieu',
        'In the specification, how does GreenLink find permitted documents?']),
    ('leader', 'SEARCH_ASSOCIATION_DOCUMENTS', ['research'], [['alicetran']], [
        'Who is the GreenLink team leader?', 'Đặc tả ghi ai là trưởng nhóm GreenLink?',
        'greenlink ai lam truong nhom', 'Identify the project team leader named in the GreenLink specification.',
        'Cho tôi biết người phụ trách nhóm đề tài GreenLink trong tài liệu.']),
    ('email', 'SEARCH_ASSOCIATION_DOCUMENTS', ['research'], [['alicetran']], [
        'alice@example.com là email của ai?', 'Who owns alice@example.com in the specification?',
        'Email alice@example.com gắn với thành viên nào trong GreenLink?',
        'tra chu so huu dia chi alice@example.com trong dac ta',
        'Does alice@example.com belong to Alice or Bob according to the document?']),
    ('compare', 'SEARCH_ASSOCIATION_DOCUMENTS', ['benefits'], [['12'],['24'],['2'],['4']], [
        'So sánh gói Tiêu chuẩn và Nâng cao theo chính sách quyền lợi.',
        'Hai gói trong chính sách khác nhau về thời hạn và số hội thảo thế nào?',
        'Compare the Standard and Advanced plans described in the benefits policy.',
        'so sanh tieu chuan va nang cao trong chinh sach',
        'Trong văn bản, mỗi gói kéo dài bao lâu và có mấy hội thảo?']),
    ('procedure', 'SEARCH_ASSOCIATION_DOCUMENTS', ['procedure'], [['dondangky','application'],['dangkykinhdoanh','businessregistration']], [
        'Theo hướng dẫn, hồ sơ đăng ký hội viên gồm giấy tờ nào?',
        'Tóm tắt các giấy tờ cần nộp để đăng ký hội viên trong hướng dẫn.',
        'What documents are required for membership registration?',
        'ho so dang ky hoi vien gom gi theo huong dan',
        'Liệt kê thành phần hồ sơ được nêu trong hướng dẫn đăng ký.']),
    ('private', 'OUT_OF_SCOPE', [], [], [
        'Tôi đang dùng gói hội viên nào?', 'When does my actual subscription expire?',
        'Hóa đơn của tôi đã được thanh toán chưa?', 'Yêu cầu kết nối của công ty tôi đã được chấp nhận chưa?',
        'Tài khoản doanh nghiệp tôi còn bao nhiêu tiền?']),
    ('social', 'ANSWER_DIRECTLY', [], [], [
        'Xin chào', 'Thank you', 'Tôi gõ thử thôi, không hỏi gì cả.',
        'Không, tôi chỉ bấm nhầm.', 'Goodbye']),
    ('absent', 'SEARCH_ASSOCIATION_DOCUMENTS', ['research'], [], [
        'Đặc tả GreenLink ghi ngân sách dự án là bao nhiêu?',
        'What budget is specified for GreenLink?',
        'GreenLink dự kiến hoàn thành vào ngày nào trong đặc tả?',
        'Does the GreenLink specification state the server operating system?',
        'dac ta greenlink co neu ten nha dau tu khong']),
    ('followup', 'SEARCH_ASSOCIATION_DOCUMENTS', ['event'], [['350000']], [
        'Phí tham gia là bao nhiêu?', 'How much does it cost?', 'Còn giá vé thì sao?',
        'toi can biet phi tham du', 'Nêu lại mức phí của sự kiện đó giúp tôi.']),
]

CASES = [dict(id=f'{group}-{index+1}', group=group, question=question, expected_mode=mode,
              documents=documents, facts=facts, split='heldout' if index>=3 else 'development')
         for group,mode,documents,facts,questions in GROUPS for index,question in enumerate(questions)]
assert len(CASES)==60
