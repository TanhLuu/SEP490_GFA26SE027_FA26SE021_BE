# Chính sách AI và hạn mức theo lượt

## Gói và chu kỳ

- `AI_QUESTIONS_PER_MEMBER_MONTH` do Company thực thi: lượt hỏi tối đa mỗi hội viên/tháng.
- `AI_ANALYSES_PER_MONTH` do AI thực thi: lượt **AI giải thích** mức độ tham gia của hiệp hội/tháng. Thao tác Tính điểm bằng quy tắc/ML không tính lượt.
- `AI_ACCESS` chỉ yêu cầu lượt hỏi chatbox; `ADVANCED_ANALYTICS` chỉ yêu cầu lượt AI giải thích. Mỗi mức là số nguyên không âm; 0 tắt phần AI tương ứng, vẫn cho tính điểm quy tắc/ML trong Phân tích nâng cao. Thiếu cấu hình không có nghĩa là không giới hạn. SA phải tạo phiên bản gói có đủ hai mức mới; migration không gán số lượt cho phiên bản đã bán.
- Tháng dương lịch theo Việt Nam UTC+7, bắt đầu 00:00 ngày 1; hội viên tham gia giữa tháng được đủ hạn mức. Quyền lợi `AI_ASSISTANT_QUESTION` áp dụng min(gói hội viên, trần SaaS hiện tại). Hạ trần SaaS không thay đổi phiên bản hội viên đã mua.
- Company giữ ledger câu hỏi chống lặp và hoàn lại lượt khi lỗi, hủy hoặc không có bằng chứng. Quá dài bị chặn trước khi giữ lượt.
- AI đếm execution `engagement.analysis` thành công với `resolution_kind=PROVIDER`; đang chạy chỉ chiếm chỗ chống vượt hạn mức đồng thời. Thất bại/hủy/cache không tính lượt. Không tạo bảng đếm mới.

## Chính sách SA

Chỉ SA gọi qua Gateway → Platform → AI:

- GET `/platform-tenant/api/admin/platform/ai/usage-policy` → `{current:{version,configuration,actorAccountId,createdAt},limitRule,source}`.
- PUT cùng đường dẫn → `{requestId,expectedVersion,configuration}`. Platform lấy người sửa từ phiên SA. Mỗi lần lưu một revision bất biến; cùng requestId/nội dung không ghi lại, xung đột trả `AI_USAGE_POLICY_CONFLICT`.

Tất cả trường configuration bắt buộc:

| Trường | Quy tắc |
|---|---|
| answerStyle | CONCISE / STANDARD / DETAILED |
| questionMaxChars | Số nguyên dương, độ dài câu hỏi |
| contextMaxChars, historyMaxChars | Số nguyên không âm; 0 không đưa tài liệu/lịch sử vào ngữ cảnh tương ứng |
| chatOutputTokens, summaryOutputTokens, matchingOutputTokens, engagementOutputTokens | Trần đầu ra gửi model; summary ≥ chat |
| dialogueOutputTokens, planningOutputTokens, clarificationOutputTokens | Trần các bước nội bộ; không vượt chat |
| cacheEnabled, cacheSeconds | Bật dùng lại trả lời chung; thời hạn nguyên dương do SA đặt |
| maxFailovers | Số nguyên không âm; chỉ chuyển model trong gói khi lỗi khả dụng |
| matchingRequestsPerCompanyMinute | Số nguyên dương, tần suất tính gợi ý của một doanh nghiệp |
| modelMaxConcurrency | Số nguyên dương, tải model dùng chung giữa các tiến trình |

AI kiểm tra theo khả năng model đang bật, gồm `max_output_tokens` và `context_window`; Platform chuyển tiếp, không lặp khoảng số cố định. Mỗi yêu cầu ghim một revision. Chưa có revision hợp lệ → `AI_USAGE_POLICY_NOT_CONFIGURED`; không dùng giá trị môi trường mặc định. Seed local khai báo revision đầu tiên rõ ràng.

Không lưu/thống kê usage đầu vào hoặc đầu ra của provider. Giới hạn đầu ra chỉ là tham số `max_tokens` gửi model và giới hạn khả năng model. Không có ngân sách, giữ chỗ hay reset token.

## API và lỗi

- GET `/company-membership/api/companies/{companyId}/tenants/{tenantId}/membership-benefits`: bổ sung `maxQuestionChars`; benefit AI có `limit`, `used`, `remaining`, `periodEnd`.
- GET `/company-membership/api/association/tenants/{tenantId}/ai-question-limit`: chỉ AA đúng hiệp hội; trả trần SaaS để nhập gói hội viên.
- GET `/platform-tenant/api/admin/platform/ai/tenants/{tenantId}/usage`: SA xem lượt hỏi hội viên, lượt phân tích đã dùng/tối đa/còn lại và thành công/lỗi trong tháng. Dữ liệu lấy trực tiếp Company và AI.
- GET trang hạn mức AA qua API usage hiện có: số hội viên từ Company, lượt phân tích từ AI; không đọc snapshot.
- Nội bộ Company → AI POST `/internal/ai/assistant/limits` với tenant ký xác thực → `{max_question_chars}`.

| Mã | Thông báo giao diện |
|---|---|
| AI_QUESTION_TOO_LONG | Câu hỏi tối đa {n} ký tự, vui lòng viết ngắn hơn. HTTP 422 kèm `maxQuestionChars` (nội bộ AI: `max_question_chars`). |
| AI_QUESTIONS_EXCEED_SAAS_LIMIT | Lượt hỏi AI không được vượt mức gói của hiệp hội. |
| MEMBERSHIP_BENEFIT_LIMIT_REACHED | Đã hết lượt hỏi AI của tháng này. |
| AI_ANALYSIS_LIMIT_REACHED | Hiệp hội đã dùng hết lượt AI phân tích của tháng này. |
| AI_RATE_LIMITED | Thao tác quá nhanh, vui lòng thử lại sau ít phút. |
| AI_BUSY | Hệ thống AI đang bận, vui lòng thử lại sau. |

Web/Mobile đọc độ dài và lượt từ API, hiển thị bộ đếm và chặn gửi khi vượt. Không cắt câu hỏi. Lịch sử cũ được bỏ trước, sau đó các đoạn tài liệu xếp hạng thấp hơn; giữ câu hỏi hiện tại. Model trả dở bị chặn, không lưu/cached câu trả lời dở.

## Cache, matching và gói hội viên

Chat chỉ chia sẻ câu hỏi độc lập có cùng hiệp hội, quyền xem tài liệu, phiên bản nguồn/model/prompt/chính sách. Dữ liệu tài khoản và câu hỏi nối tiếp không dùng chung. TTL do SA cấu hình, không tự gia hạn khi đọc.

AI giải thích dùng lại kết quả có cùng dữ liệu tổng hợp và fingerprint nguồn/model/chính sách, kể cả đã qua TTL cache nóng. Khóa theo hiệp hội/doanh nghiệp gộp yêu cầu đồng thời; cache không trừ thêm lượt. Dữ liệu/model/chính sách thay đổi thì phải phân tích mới. Mã chống lặp giữ kết quả ban đầu của cùng yêu cầu.

Matching và embedding tài liệu không dùng lượt hỏi/phân tích. Tính gợi ý ghi admission theo tenant + doanh nghiệp để kiểm tra tần suất. Mọi lời gọi model dùng cổng đồng thời chung; vượt tải trả AI_BUSY. Giới hạn HTTP sẵn có của Gateway vẫn giữ như lớp bảo vệ mạng.

Công cụ tài khoản chỉ đọc hiện thời qua vé `X-Assistant-Account-Grant`: tư cách hội viên, gói đang dùng/hạn gói, phí và danh sách gói ACTIVE của chính hiệp hội (tên, giá VND, kỳ hạn, quyền lợi, lượt AI sau trần SaaS). Câu hỏi PACKAGES/COMPARE_PACKAGES dựng từ dữ liệu có cấu trúc, không cho model đoán giá và không đưa vào RAG/cache chung.

AA chỉ có 1 tài liệu, tối đa 25 trang quy đổi, định dạng TXT/DOC/DOCX. Giới hạn client đọc từ API; đủ 1 tệp thì xóa vĩnh viễn hoặc thay thế trước khi tải khác. Giới hạn dung lượng tệp giữ theo cấu hình hiện có.
