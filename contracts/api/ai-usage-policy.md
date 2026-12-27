# Hợp đồng sử dụng AI theo lượt

## Ngôn ngữ trợ lý tài liệu

- Câu hỏi và phần giải thích của trợ lý dùng tiếng Việt. Tên riêng và thuật ngữ tiếng Anh được giữ nguyên. Tên, nội dung và trích đoạn của tài liệu giữ ngôn ngữ gốc. Phần giải thích diễn đạt ý của nguồn bằng tiếng Việt.
- AA tải mới/thay thế TXT, DOC hoặc DOCX ở mọi ngôn ngữ mà bộ trích xuất đọc được. Preview kiểm tra khả năng đọc tệp và các giới hạn trước khi Company ghi bản gốc/phiên bản.
- HTTP 422 `AI_ASSISTANT_VIETNAMESE_REQUIRED` yêu cầu viết lại câu hỏi bằng tiếng Việt. Mã được giữ khi chuyển tiếp qua SSE và áp dụng cơ chế hoàn lượt hiện có.
- Yêu cầu lấy trực tiếp giá trị như mật khẩu, mã xác thực, số căn cước hoặc khóa truy cập nhận HTTP 422 `AI_ASSISTANT_SENSITIVE_REQUEST` trước khi truy xuất tài liệu hoặc gọi model. Mã được giữ qua SSE và áp dụng cơ chế hoàn lượt hiện có. Câu hỏi về khái niệm và quy trình bảo mật vẫn theo phạm vi tài liệu được phép.
- Trợ lý kiểm tra quyền, trạng thái và phiên bản nguồn khi đọc tài liệu. Câu trả lời không dùng chung giữa các hội viên. Cuộc trò chuyện bị xóa khi mở cuộc mới hoặc sau 15 phút không có tin nhắn mới.
- Bộ kiểm tra câu hỏi và phần giải thích dùng quy tắc và danh mục thuật ngữ tại `app/core/vietnamese_policy.py`. Tên riêng được nhận theo dạng tên và ngữ cảnh. Thuật ngữ lạ có thể cần bổ sung danh mục.

## Gói và chu kỳ

- Số câu hỏi AI mỗi tháng do AA đặt trong từng gói hội viên (`aiQuestionsPerMonth`, bắt buộc; 0 là không cho dùng) và do Company thực thi. Gói nền tảng chỉ bật/tắt Trợ lý AI bằng `AI_ACCESS`, không có số lượt.
- `AI_ANALYSES_PER_MONTH` do AI thực thi: lượt **AI giải thích** mức độ tham gia của hiệp hội/tháng. Thao tác Tính điểm bằng quy tắc/ML không tính lượt.
- `AI_ACCESS` không kèm hạn mức; `ADVANCED_ANALYTICS` yêu cầu lượt AI giải thích là số nguyên không âm, 0 tắt phần giải thích và vẫn cho tính điểm quy tắc/ML. Thiếu cấu hình không có nghĩa là không giới hạn. SA phải cấu hình đủ hạn mức cho các tính năng được chọn.
- Lượt theo tháng tính lại từ 00:00 ngày 1 (giờ Việt Nam) và khi một kỳ gói đã thanh toán bắt đầu: mua, đổi gói hoặc tham gia lại thì tính lại ngay; gia hạn sớm chỉ tính lại khi kỳ mới bắt đầu. Quyền lợi `AI_ASSISTANT_QUESTION` dùng số của phiên bản gói hội viên đã mua; hiệp hội không có `AI_ACCESS` thì hạn mức là 0.
- Company giữ ledger câu hỏi chống lặp và hoàn lại lượt khi lỗi, hủy hoặc không có bằng chứng. Quá dài bị chặn trước khi giữ lượt.
- AI đếm execution `engagement.analysis` thành công với `resolution_kind=PROVIDER`; đang chạy chỉ chiếm chỗ chống vượt hạn mức đồng thời. Thất bại/hủy/cache không tính lượt. Không tạo bảng đếm mới.

## Model và cấu hình máy chủ

SA quản lý provider/model và chọn một CHAT, một EMBEDDING dùng chung, không cấu hình qua gói. Không có API usage-policy hoặc màn hình/ngân sách chỉ xem. Lựa chọn model dùng ai_runtime_models, có expectedVersion để chặn tab cũ.

Giá trị máy chủ: STANDARD (đủ ý, chỉ theo tài liệu, có nguồn), câu hỏi tối đa 2000 ký tự, cache 86400 giây, B2B 10 lần/doanh nghiệp/phút. Trí nhớ tối đa 6 tin/2000 ký tự chỉ dùng hiểu câu hỏi nối tiếp; không xóa lịch sử hiển thị. Lỗi kết nối an toàn được thử lại cùng model tối đa một lần trước khi phát nội dung; không tự đổi model.

Mobile vẫn đọc maxQuestionChars và lượt hỏi từ membership-benefits, chặn quá dài và giữ nháp khi lỗi; không mặc định có quyền khi thiếu dữ liệu. AI_CONFIGURATION_INVALID là lỗi cấu hình máy chủ; AI_USAGE_LIMIT_NOT_CONFIGURED là thiếu quyền lợi gói. Quyền, quota, ledger chống trùng và hoàn lượt giữ nguyên.

Cache chỉ dùng chung cho cùng tenant, quyền xem, nội dung/phiên bản nguồn, model/prompt và cấu hình hiệu lực. Câu hỏi theo ngữ cảnh không dùng chung. Thay nguồn/quyền/model thì cache cũ không dùng được. Chat, B2B và MF06 có phạm vi quyền riêng. Lịch và chu kỳ nghiệp vụ theo Việt Nam UTC+7, thời điểm lưu/API theo UTC.

Đổi embedding cần xác nhận lập lại chỉ mục trong nền; vector cũ được giữ riêng và không trộn vào không gian mới. Trong lúc chờ, tìm từ khóa và đọc tài liệu vẫn hoạt động. Không có cơ chế chọn model theo gói hoặc tự gán thêm lượt.

## API và lỗi

- GET `/company-membership/api/companies/{companyId}/tenants/{tenantId}/membership-allowances`: bổ sung `maxQuestionChars`; allowance `aiQuestionsPerMonth` có `limit`, `used`, `remaining`, `periodEnd`.
- GET `/platform-tenant/api/admin/platform/ai/tenant-usage?page=&pageSize=&search=`: bảng thống kê của SA, mỗi dòng một hiệp hội với lượt hỏi hội viên (Company), lượt phân tích đã dùng/tối đa.
- GET `/platform-tenant/api/tenants/{tenantId}/ai-usage` (quyền `TENANT_USAGE_READ`): số đã dùng trong tháng của một hiệp hội, gồm lượt hỏi của mọi hội viên (Company) và lượt AI giải thích đã dùng/tối đa (AI). Dịch vụ nào chưa đọc được thì số của dịch vụ đó là `null`. Web AA: Tính năng & tài liệu AI, "Xem chi tiết" của từng tính năng.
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

Chat chỉ chia sẻ câu hỏi độc lập có cùng hiệp hội, quyền xem tài liệu, phiên bản nguồn/model/prompt và fingerprint cấu hình máy chủ. Ngữ cảnh hội thoại không dùng chung. TTL do SA cấu hình, không tự gia hạn khi đọc.

AI giải thích dùng lại kết quả có cùng dữ liệu tổng hợp và fingerprint nguồn/model/cấu hình, kể cả đã qua TTL cache nóng. Khóa theo hiệp hội/doanh nghiệp gộp yêu cầu đồng thời; cache không trừ thêm lượt. Dữ liệu/model/chính sách thay đổi thì phải phân tích mới. Mã chống lặp giữ kết quả ban đầu của cùng yêu cầu.

Matching và embedding tài liệu không dùng lượt hỏi/phân tích. Tính gợi ý ghi admission theo tenant + doanh nghiệp để kiểm tra tần suất. Mọi lời gọi model dùng cổng đồng thời chung; vượt tải trả AI_BUSY. Giới hạn HTTP sẵn có của Gateway vẫn giữ như lớp bảo vệ mạng.

Chatbot chỉ trả lời từ tài liệu ACTIVE được Company cấp quyền đọc. Không có công cụ đọc tài khoản, gói đang dùng, hạn thực tế, hóa đơn hoặc dữ liệu dịch vụ. Xác thực, entitlement và hạn mức tiếp tục được kiểm tra để quyết định quyền sử dụng.

Mặc định AA lưu tối đa 5 tài liệu/hiệp hội, 25 trang quy đổi và 10 MB/tệp, định dạng TXT/DOC/DOCX; mỗi tệp tối đa 75.000 ký tự trích xuất (3.000 ký tự/trang). Client đọc giới hạn từ API. Ngữ cảnh 12.000 ký tự là trần trích đoạn của một lô đọc; một câu hỏi có thể đọc nhiều lô rồi tổng hợp. Đây không phải giới hạn số tài liệu/trang được lưu, và không đảm bảo đọc hết cả kho.

## Quyền độc lập và thời gian nghiệp vụ

Chat dùng AI_ACCESS; matching và giải thích matching dùng B2B_NETWORKING, không tiêu lượt tháng; AI giải thích mức độ tham gia dùng ADVANCED_ANALYTICS và AI_ANALYSES_PER_MONTH. Mỗi chức năng có projection/cơ chế kiểm tra và cache đúng phạm vi, gồm cả embedding lồng nhau. Model gói vẫn do SA chọn; B2B cần CHAT và EMBEDDING.

Nhập/hiển thị thời gian và chu kỳ ngày/tháng theo Việt Nam UTC+7, kể cả sự kiện, lịch hẹn, hết hạn bài và bộ lọc báo cáo. DB/API/chữ ký/TTL dùng thời điểm UTC; không cộng 7 giờ vào thời điểm lưu. Báo cáo ngày Việt Nam không trộn snapshot ngày UTC cũ. Các kỳ gói đã mua không bị sửa ngày kết thúc; kỳ mới cộng tháng/năm theo lịch Việt Nam.

### Ngân sách đọc nhiều tài liệu

Cấu hình triển khai của ai-service (không có màn hình SA): `AI_DOCUMENT_READ_MAX_CALLS=8`, `AI_DOCUMENT_READ_MAX_CHUNKS=40`,
`AI_DOCUMENT_READ_OUTPUT_TOKENS=768`, `AI_DOCUMENT_READ_MAX_CITATIONS=16`, `AI_DOCUMENT_WORKFLOW_TIMEOUT_SECONDS=180`.
Giới hạn 16 nguồn áp dụng cho câu hỏi thường; bản tóm tắt tài liệu dùng `AI_DOCUMENT_SUMMARY_MAX_CITATIONS=32` (mức cao nhất Company chấp nhận) để mọi con số đều có dòng gốc kèm theo.
Mỗi câu hỏi thành công vẫn trừ một lượt Company; các execution chọn đoạn/tổng hợp chỉ ghi chi phí model.
