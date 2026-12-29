# Chính sách AI và hạn mức theo lượt

## Gói và chu kỳ

- Số câu hỏi AI mỗi tháng do AA đặt trong từng gói hội viên (`aiQuestionsPerMonth`, bắt buộc; 0 là không cho dùng) và do Company thực thi. Gói nền tảng chỉ bật/tắt Trợ lý AI bằng `AI_ACCESS`, không có số lượt.
- `AI_ANALYSES_PER_MONTH` do AI thực thi: lượt **AI giải thích** mức độ tham gia của hiệp hội/tháng. Thao tác Tính điểm bằng quy tắc/ML không tính lượt.
- `AI_ACCESS` không kèm hạn mức; `ADVANCED_ANALYTICS` yêu cầu lượt AI giải thích là số nguyên không âm, 0 tắt phần giải thích và vẫn cho tính điểm quy tắc/ML. Thiếu cấu hình không có nghĩa là không giới hạn. SA phải cấu hình đủ hạn mức cho các tính năng được chọn.
- Lượt theo tháng tính lại từ 00:00 ngày 1 (giờ Việt Nam) và khi một kỳ gói đã thanh toán bắt đầu: mua, đổi gói hoặc tham gia lại thì tính lại ngay; gia hạn sớm chỉ tính lại khi kỳ mới bắt đầu. Quyền lợi `AI_ASSISTANT_QUESTION` dùng số của phiên bản gói hội viên đã mua; hiệp hội không có `AI_ACCESS` thì hạn mức là 0.
- Company giữ ledger câu hỏi chống lặp và hoàn lại lượt khi lỗi, hủy hoặc không có bằng chứng. Quá dài bị chặn trước khi giữ lượt.
- AI đếm execution `engagement.analysis` thành công với `resolution_kind=PROVIDER`; đang chạy chỉ chiếm chỗ chống vượt hạn mức đồng thời. Thất bại/hủy/cache không tính lượt. Không tạo bảng đếm mới.

## Cấu hình máy chủ và model dùng chung

SA chỉ quản lý provider/model và chọn cặp Chat/Embedding; không có CRUD chính sách sử dụng. Mặc định STANDARD, câu hỏi 2000 ký tự, cache 86400 giây, B2B 10 lần/doanh nghiệp/phút. Trí nhớ tối đa 6 tin/2000 ký tự chỉ giúp hiểu câu hỏi nối tiếp, không xóa lịch sử hoặc thay thế bằng chứng. Tối đa một lần thử lại cùng model cho lỗi kết nối an toàn, không tự chuyển model. Quyền và lượt trong gói giữ nguyên.

Lựa chọn lưu trong ai_runtime_models bằng hai khóa ngoại; migration chuyển lựa chọn cũ trước khi xóa ai_usage_policy. GET/PUT usage-policy đã bỏ. Xem [vận hành, bảo mật và migration](AI-MODEL-RUNTIME.md).

## API và lỗi

- GET `/company-membership/api/companies/{companyId}/tenants/{tenantId}/membership-benefits`: bổ sung `maxQuestionChars`; benefit AI có `limit`, `used`, `remaining`, `periodEnd`.
- GET `/platform-tenant/api/admin/platform/ai/tenant-usage?page=&pageSize=&search=`: bảng thống kê của SA, mỗi dòng một hiệp hội với lượt hỏi hội viên (Company), lượt phân tích đã dùng/tối đa và số yêu cầu thành công/lỗi trong tháng (AI, một lần gọi nội bộ `GET /internal/ai/admin/tenants/usage?tenant_ids=…` cho cả trang).
- GET trang hạn mức AA qua API usage hiện có: số hội viên từ Company, lượt phân tích từ AI; không đọc snapshot.
- Nội bộ Company → AI POST `/internal/ai/assistant/limits` với tenant ký xác thực → `{max_question_chars, max_document_pages, document_chars_per_page}`.

| Mã | Thông báo giao diện |
|---|---|
| AI_QUESTION_TOO_LONG | Câu hỏi tối đa {n} ký tự, vui lòng viết ngắn hơn. HTTP 422 kèm `maxQuestionChars` (nội bộ AI: `max_question_chars`). |
| AI_ASSISTANT_NOT_INCLUDED | Gói dịch vụ của hiệp hội không có Trợ lý AI. Nhập 0 cho số câu hỏi AI rồi lưu lại. HTTP 422 khi lưu gói hội viên. |
| MEMBERSHIP_BENEFIT_LIMIT_REACHED | Đã hết lượt hỏi AI của tháng này. |
| AI_ANALYSIS_LIMIT_REACHED | Hiệp hội đã dùng hết lượt AI phân tích của tháng này. |
| AI_RATE_LIMITED | Thao tác quá nhanh, vui lòng thử lại sau ít phút. |
| AI_BUSY | Hệ thống AI đang bận, vui lòng thử lại sau. |

Web/Mobile đọc độ dài và lượt từ API, hiển thị bộ đếm và chặn gửi khi vượt. Không cắt câu hỏi. Lịch sử cũ được bỏ trước, sau đó các đoạn tài liệu xếp hạng thấp hơn; giữ câu hỏi hiện tại. Câu trả lời văn bản chạm trần token được cắt ở câu hoàn chỉnh cuối cùng rồi mới kiểm tra/lưu; phần còn lại dưới 40 ký tự hoặc đầu ra JSON (phân loại…) vẫn bị chặn như cũ.

## Cache, matching và gói hội viên

Chat chỉ chia sẻ câu hỏi độc lập có cùng hiệp hội, quyền xem tài liệu, phiên bản nguồn/model/prompt và fingerprint nội dung chính sách. Ngữ cảnh hội thoại không dùng chung. TTL theo cài đặt cache hiệu lực, không tự gia hạn khi đọc.

AI giải thích dùng lại kết quả có cùng dữ liệu tổng hợp và fingerprint nguồn/model/chính sách, kể cả đã qua TTL cache nóng. Khóa theo hiệp hội/doanh nghiệp gộp yêu cầu đồng thời; cache không trừ thêm lượt. Dữ liệu/model/chính sách thay đổi thì phải phân tích mới. Mã chống lặp giữ kết quả ban đầu của cùng yêu cầu.

Matching và embedding tài liệu không dùng lượt hỏi/phân tích. Tính gợi ý ghi admission theo tenant + doanh nghiệp để kiểm tra tần suất. Mọi lời gọi model dùng cổng đồng thời chung; vượt tải trả AI_BUSY. Giới hạn HTTP sẵn có của Gateway vẫn giữ như lớp bảo vệ mạng.

Chatbot chỉ trả lời từ tài liệu ACTIVE được Company cấp quyền đọc. Không có công cụ đọc tài khoản, gói đang dùng, hạn thực tế, hóa đơn hoặc dữ liệu dịch vụ. Xác thực, entitlement và hạn mức tiếp tục được kiểm tra để quyết định quyền sử dụng.

Mặc định AA lưu tối đa 5 tài liệu/hiệp hội, 25 trang quy đổi và 10 MB/tệp, định dạng TXT/DOC/DOCX; mỗi tệp tối đa 75.000 ký tự trích xuất (3.000 ký tự/trang). Client đọc giới hạn từ API. Ngữ cảnh 12.000 ký tự là trần mỗi lô đọc, còn phụ thuộc cửa sổ model. Một câu hỏi có thể đọc nhiều lô; không phải giới hạn số tài liệu/trang được lưu.
