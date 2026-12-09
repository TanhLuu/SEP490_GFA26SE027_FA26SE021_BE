# Hợp đồng sử dụng AI theo lượt

## Ngôn ngữ trợ lý tài liệu

- Câu hỏi và phần giải thích của trợ lý dùng tiếng Việt. Tên riêng và thuật ngữ tiếng Anh được giữ nguyên. Tên, nội dung và trích đoạn của tài liệu giữ ngôn ngữ gốc. Phần giải thích diễn đạt ý của nguồn bằng tiếng Việt.
- AA tải mới/thay thế TXT, DOC hoặc DOCX ở mọi ngôn ngữ mà bộ trích xuất đọc được. Preview kiểm tra khả năng đọc tệp và các giới hạn trước khi Company ghi bản gốc/phiên bản.
- HTTP 422 `AI_ASSISTANT_VIETNAMESE_REQUIRED` yêu cầu viết lại câu hỏi bằng tiếng Việt. Mã được giữ khi chuyển tiếp qua SSE và áp dụng cơ chế hoàn lượt hiện có.
- Yêu cầu lấy trực tiếp giá trị như mật khẩu, mã xác thực, số căn cước hoặc khóa truy cập nhận HTTP 422 `AI_ASSISTANT_SENSITIVE_REQUEST` trước khi truy xuất tài liệu hoặc gọi model. Mã được giữ qua SSE và áp dụng cơ chế hoàn lượt hiện có. Câu hỏi về khái niệm và quy trình bảo mật vẫn theo phạm vi tài liệu được phép.
- Trợ lý kiểm tra quyền, trạng thái và phiên bản nguồn khi đọc tài liệu. Câu trả lời lưu trước đây cũng phải qua kiểm tra ngôn ngữ trước khi trả về.
- Bộ kiểm tra câu hỏi và phần giải thích dùng quy tắc và danh mục thuật ngữ tại `app/core/vietnamese_policy.py`. Tên riêng được nhận theo dạng tên và ngữ cảnh. Thuật ngữ lạ có thể cần bổ sung danh mục.

## Gói và chu kỳ

- `AI_QUESTIONS_PER_MEMBER_MONTH` do Company thực thi: lượt hỏi tối đa mỗi hội viên/tháng.
- `AI_ANALYSES_PER_MONTH` do AI thực thi: lượt **AI giải thích** mức độ tham gia của hiệp hội/tháng. Thao tác Tính điểm bằng quy tắc/ML không tính lượt.
- `AI_ACCESS` chỉ yêu cầu lượt hỏi chatbox; `ADVANCED_ANALYTICS` chỉ yêu cầu lượt AI giải thích. Mỗi mức là số nguyên không âm; 0 tắt phần AI tương ứng, vẫn cho tính điểm quy tắc/ML trong Phân tích nâng cao. Thiếu cấu hình không có nghĩa là không giới hạn. SA phải cấu hình đủ hạn mức cho các tính năng được chọn; migration không gán số lượt cho phiên bản đã bán.
- Tháng dương lịch theo Việt Nam UTC+7, bắt đầu 00:00 ngày 1; hội viên tham gia giữa tháng được đủ hạn mức. Quyền lợi `AI_ASSISTANT_QUESTION` áp dụng min(gói hội viên, trần SaaS hiện tại). Hạ trần SaaS không thay đổi phiên bản hội viên đã mua.
- Company giữ ledger câu hỏi chống lặp và hoàn lại lượt khi lỗi, hủy hoặc không có bằng chứng. Quá dài bị chặn trước khi giữ lượt.
- AI đếm execution `engagement.analysis` thành công với `resolution_kind=PROVIDER`; đang chạy chỉ chiếm chỗ chống vượt hạn mức đồng thời. Thất bại/hủy/cache không tính lượt. Không tạo bảng đếm mới.

## Chính sách SA

Chỉ SA gọi qua Gateway → Platform → AI:

- GET `/platform-tenant/api/admin/platform/ai/usage-policy` → `{configuration,serverLimits,limitRule,source}`.
- PUT cùng đường dẫn → `{configuration}`; trả cùng cấu trúc như GET. Chỉ SA được thay đổi.
- DB chỉ giữ một bản ghi hiện hành trong `ai_usage_policy`, không lưu số phiên bản, người sửa hay thời điểm lưu. Lưu sẽ thay cấu hình hiện tại; các thao tác ghi được tuần tự hóa, lần ghi sau cùng có hiệu lực. Gửi lại cùng nội dung không tạo thêm bản ghi. Không gửi `requestId` hoặc `expectedVersion`.
- Migration giữ nguyên configuration của revision có version lớn nhất rồi bỏ bảng lịch sử. Downgrade chỉ khôi phục cấu trúc và một revision đại diện cho cấu hình hiện hành; muốn lấy lại lịch sử/metadata cũ phải dùng backup trước migration.

Tất cả trường configuration bắt buộc:

| Trường | Quy tắc |
|---|---|
| answerStyle | CONCISE / STANDARD / DETAILED |
| questionMaxChars | 50–8000, độ dài câu hỏi |
| cacheEnabled, cacheSeconds | Bật dùng lại trả lời chung; thời hạn 60 giây–30 ngày |
| maxFailovers | 0–5; chỉ chuyển model trong gói khi lỗi khả dụng |
| matchingRequestsPerCompanyMinute | 1–600, tần suất tính gợi ý của một doanh nghiệp |
| modelMaxConcurrency | 1–16, số yêu cầu chạy cùng lúc trên **mỗi máy chủ model** (theo địa chỉ `base_url`; nhiều nhà cung cấp trỏ cùng máy chủ dùng chung suất; tính chung mọi tiến trình AI). Yêu cầu thừa xếp vào hàng chờ riêng của hiệp hội: chat trước việc nền, rồi hiệp hội có `đang chạy / trọng số` thấp hơn; hàng đầy hoặc quá thời gian chờ mới trả `AI_BUSY`. Phần của từng hiệp hội đặt trong gói (xem dưới) |

Tài nguyên AI theo gói (tính năng `AI_ACCESS`, tùy chọn; bỏ trống thì dùng mặc định máy chủ):

| Quota | Phạm vi | Ý nghĩa |
|---|---|---|
| AI_CONCURRENT_REQUESTS | 1–16 (mặc định 2) | Số yêu cầu của hiệp hội chạy cùng lúc trên một máy chủ model |
| AI_RESERVED_SLOTS | 0–16 (mặc định 0) | Suất chỉ dành cho hiệp hội; luôn chừa ít nhất 1 suất chung, phần vượt không được giữ |
| AI_PRIORITY_WEIGHT | 1–10 (mặc định 1) | Phần lượt trên suất chung khi nhiều hiệp hội cùng chờ |

Ngoài phạm vi trả `PLAN_AI_CAPACITY_OUT_OF_RANGE` (400) khi SA lưu phiên bản gói. Chi tiết: `docs/AI-MODEL-RUNTIME.md` mục 5.

Ngân sách sinh văn bản do máy chủ ai-service quản lý (biến môi trường, có khoảng an toàn), không còn trong chính sách SA; GET trả `serverLimits` chỉ đọc:

| Biến môi trường | Mặc định | Khoảng | Ý nghĩa |
|---|---|---|---|
| AI_CHAT_OUTPUT_TOKENS | 384 | 128–4096 | Trần trả lời dữ kiện từ tài liệu, áp dụng cách trả lời được cấu hình |
| AI_SUMMARY_OUTPUT_TOKENS | 768 | 128–8192 | Trả lời tóm tắt/so sánh/liệt kê; ≥ chat |
| AI_MATCHING_OUTPUT_TOKENS, AI_ENGAGEMENT_OUTPUT_TOKENS | 512 | 128–4096 | Giải thích ghép đối tác, AI phân tích |
| AI_PLANNING_OUTPUT_TOKENS, AI_CLARIFICATION_OUTPUT_TOKENS | 384 / 128 | 128 / 64 – 1024 | Xác định yêu cầu và hỏi làm rõ; không vượt chat |
| AI_ASSISTANT_CONTEXT_MAX_CHARS | 12000 | 2000–24000 | Trần trích đoạn mỗi lô đọc; còn bị giới hạn bởi context model |
| AI_ASSISTANT_HISTORY_MAX_CHARS | 3000 | 0–16000 | Lịch sử hội thoại; 0 tắt trí nhớ |

AI kiểm tra theo khả năng model đang bật, gồm `max_output_tokens` và `context_window`; Platform chuyển tiếp, không lặp khoảng số cố định. Mỗi yêu cầu ghim nội dung cấu hình lúc bắt đầu; lần lưu mới áp dụng từ yêu cầu tiếp theo. Chưa có bản ghi thì dùng cấu hình mặc định; dữ liệu đã lưu không hợp lệ trả `AI_USAGE_POLICY_NOT_CONFIGURED`.

Không lưu/thống kê usage đầu vào hoặc đầu ra của provider. Giới hạn đầu ra chỉ là tham số `max_tokens` gửi model và giới hạn khả năng model. Không có ngân sách, giữ chỗ hay reset token.

## API và lỗi

- GET `/company-membership/api/companies/{companyId}/tenants/{tenantId}/membership-allowances`: bổ sung `maxQuestionChars`; allowance `aiQuestionsPerMonth` có `limit`, `used`, `remaining`, `periodEnd`.
- GET `/company-membership/api/association/tenants/{tenantId}/ai-question-limit`: chỉ AA đúng hiệp hội; trả trần SaaS để nhập gói hội viên.
- GET `/platform-tenant/api/admin/platform/ai/tenant-usage?page=&pageSize=&search=`: bảng thống kê của SA, mỗi dòng một hiệp hội với lượt hỏi hội viên (Company), lượt phân tích đã dùng/tối đa và số yêu cầu thành công/lỗi trong tháng (AI, một lần gọi nội bộ `GET /internal/ai/admin/tenants/usage?tenant_ids=…` cho cả trang).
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

Web/Mobile đọc độ dài và lượt từ API, hiển thị bộ đếm và chặn gửi khi vượt. Không cắt câu hỏi. Lịch sử cũ được bỏ trước, sau đó các đoạn tài liệu xếp hạng thấp hơn; giữ câu hỏi hiện tại. Câu trả lời văn bản chạm trần token được cắt ở câu hoàn chỉnh cuối cùng rồi mới kiểm tra/lưu; phần còn lại dưới 40 ký tự hoặc đầu ra JSON (phân loại…) vẫn bị chặn như cũ.

## Cache, matching và gói hội viên

Chat chỉ chia sẻ câu hỏi độc lập có cùng hiệp hội, quyền xem tài liệu, phiên bản nguồn/model/prompt và fingerprint nội dung chính sách. Ngữ cảnh hội thoại không dùng chung. TTL do SA cấu hình, không tự gia hạn khi đọc.

AI giải thích dùng lại kết quả có cùng dữ liệu tổng hợp và fingerprint nguồn/model/chính sách, kể cả đã qua TTL cache nóng. Khóa theo hiệp hội/doanh nghiệp gộp yêu cầu đồng thời; cache không trừ thêm lượt. Dữ liệu/model/chính sách thay đổi thì phải phân tích mới. Mã chống lặp giữ kết quả ban đầu của cùng yêu cầu.

Matching và embedding tài liệu không dùng lượt hỏi/phân tích. Tính gợi ý ghi admission theo tenant + doanh nghiệp để kiểm tra tần suất. Mọi lời gọi model dùng cổng đồng thời chung; vượt tải trả AI_BUSY. Giới hạn HTTP sẵn có của Gateway vẫn giữ như lớp bảo vệ mạng.

Chatbot chỉ trả lời từ tài liệu ACTIVE được Company cấp quyền đọc. Không có công cụ đọc tài khoản, gói đang dùng, hạn thực tế, hóa đơn hoặc dữ liệu dịch vụ. Xác thực, entitlement và hạn mức tiếp tục được kiểm tra để quyết định quyền sử dụng.

Mặc định AA lưu tối đa 5 tài liệu/hiệp hội, 50 trang quy đổi và 10 MB/tệp, định dạng TXT/DOC/DOCX; AI trích xuất tối đa 200.000 ký tự. Client đọc giới hạn từ API. Ngữ cảnh 12.000 ký tự là trần trích đoạn của một lô đọc; một câu hỏi có thể đọc nhiều lô rồi tổng hợp. Đây không phải giới hạn số tài liệu/trang được lưu, và không đảm bảo đọc hết cả kho.

## Quyền độc lập và thời gian nghiệp vụ

Chat dùng AI_ACCESS; matching và giải thích matching dùng B2B_NETWORKING, không tiêu lượt tháng; AI giải thích mức độ tham gia dùng ADVANCED_ANALYTICS và AI_ANALYSES_PER_MONTH. Mỗi chức năng có projection/cơ chế kiểm tra và cache đúng phạm vi, gồm cả embedding lồng nhau. Model gói vẫn do SA chọn; B2B cần CHAT và EMBEDDING.

Nhập/hiển thị thời gian và chu kỳ ngày/tháng theo Việt Nam UTC+7, kể cả sự kiện, lịch hẹn, hết hạn bài và bộ lọc báo cáo. DB/API/chữ ký/TTL dùng thời điểm UTC; không cộng 7 giờ vào thời điểm lưu. Báo cáo ngày Việt Nam không trộn snapshot ngày UTC cũ. Các kỳ gói đã mua không bị sửa ngày kết thúc; kỳ mới cộng tháng/năm theo lịch Việt Nam.

## Dọn chính sách SA cho chatbot tài liệu — 18/11/2026

- Bỏ `dialogueOutputTokens` khỏi `serverLimits` và bỏ biến `AI_DIALOGUE_OUTPUT_TOKENS`; xã giao dùng mẫu cố định, không gọi model để sinh lời chào.
- Web chia giới hạn chỉ đọc thành Chatbot tài liệu và AI gợi ý đối tác/phân tích hiệp hội. Tần suất B2B có nhóm nhập riêng; không phải nguồn trả lời chatbot.
- Giữ nguyên lựa chọn hiện có của SA: cách trả lời, độ dài câu hỏi, concurrency, failover, cache và tần suất matching. 604.800 giây tương đương 7 ngày.
- Trường ngân sách cũ trong configuration lưu trước đây vẫn được bộ đọc bỏ qua để giữ tương thích; không sửa migration lịch sử và không reset chính sách/DB.
- Thứ tự triển khai: Web mới trước (đã bỏ hiển thị field cũ), sau đó AI bỏ field response. Không cần nâng Mobile cho thay đổi màn SA này.


### Ngân sách đọc nhiều tài liệu (18/11/2026)

Các field chỉ xem trong `serverLimits` (AI nội bộ dùng snake_case) gồm
`documentReadMaxCalls=8`, `documentReadMaxChunks=40`, `documentReadOutputTokens=768`,
`documentReadMaxCitations=16`, `documentWorkflowTimeoutSeconds=180`.
Đây là cấu hình triển khai `AI_DOCUMENT_READ_MAX_CALLS`, `AI_DOCUMENT_READ_MAX_CHUNKS`,
`AI_DOCUMENT_READ_OUTPUT_TOKENS`, `AI_DOCUMENT_READ_MAX_CITATIONS`,
`AI_DOCUMENT_WORKFLOW_TIMEOUT_SECONDS`, không nhận trong PUT cấu hình SA.
Mỗi câu hỏi thành công vẫn trừ một lượt Company; các execution chọn đoạn/tổng hợp chỉ ghi chi phí model.
Một request có tối đa 8 lô đọc (mỗi lô tối đa hai phần nguồn), một lượt tổng hợp và tối đa một
lần sửa đầu ra cuối khi được phép; planner có cơ chế sửa riêng. Mỗi model có failover hữu hạn.
Timeout, hủy, không có bằng chứng giữ quy tắc bù lượt hiện hành.
Context model tính từ model được cấp cho tenant và các model dự phòng; dành chỗ cho câu hỏi,
chỉ dẫn và đầu ra. Ước lượng byte UTF-8 bảo thủ dùng để chặn đầu vào, không được gọi là số token chính xác.
Quyền tài liệu/phiên bản được kiểm tra lại từng lô và ngay trước khi lưu câu trả lời.
UI nhận progress, readCoverage và nguồn theo đoạn theo hợp đồng membership-benefits-knowledge.md.
