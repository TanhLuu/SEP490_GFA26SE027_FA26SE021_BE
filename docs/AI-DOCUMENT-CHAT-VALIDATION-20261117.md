# Kiểm tra bản sửa chatbot tài liệu — 17/11/2026

Đợt sửa tiếp theo về Việt–Anh và câu nhắc tiếp nối được ghi riêng tại [kiểm chứng chatbot Việt–Anh](AI-BILINGUAL-CHAT-VALIDATION-20261117.md). Các kết quả bên dưới giữ nguyên lịch sử đợt kiểm tra trước.

## Phạm vi đã triển khai

- Điều phối mặc định sang tài liệu được cấp quyền, bỏ cổng từ khóa nghiệp vụ; planner v14/v15 và reference-v3.
- Phân biệt hỏi đáp, giải thích, so sánh, tóm tắt mục và tài liệu. Danh mục tài liệu có quyền, lựa chọn rõ ràng và tham chiếu ID trong lịch sử có giới hạn.
- Truy hồi ưu tiên nhãn trường trong nội dung. Tóm tắt đọc chunk gốc theo thứ tự; có nhãn khi độ phủ chưa đủ.
- Giữ kiểm tra Company/AI, citation gốc, phiên bản nguồn, tenant/allowlist, ACTIVE/expiry, quota và idempotency. Thêm kiểm tra nguyên token cho mã có số và dấu gạch dưới.
- Prompt trả lời v8, namespace cache `document-chat-20261117-v2`. Không thêm bảng, migration hay reset database. Không đổi model, API Web/Mobile hoặc giao diện.

## Bằng chứng kiểm thử

| Kiểm tra | Kết quả |
|---|---|
| AI: toàn bộ unit test ngoài `tests/integration` | 132 passed |
| Company: unit test lọc `FullyQualifiedName~AiAssistant` | 7 passed |
| Planner gọi Ollama thật: 4 cách hỏi tên, vấn đề, giải thích, tóm tắt | 4/4 chọn tra tài liệu và loại yêu cầu phù hợp |
| Gateway + Company + AI + Ollama: 7 lượt hỏi trên tài khoản demo b105 | 7/7 HTTP 200; đánh giá nội dung bên dưới |
| Replay thường và replay SSE của lượt hỏi tên đề tài | Cùng đáp án, duplicate=true |
| Ledger quota thực tế cho 7 request ID | Tổng 7 lượt; replay thường/SSE không tính thêm |
| Truy vấn thật cùng tài liệu với allowlist rỗng hoặc tenant khác | Không có kết quả |
| Health sau triển khai local | 11/11 dịch vụ, Gateway và Web sẵn sàng |
| `git diff --check` | Không có lỗi |

Các unit test mới kiểm tra định tuyến chủ đề tự do, lựa chọn tài liệu hợp lệ/nhập nhằng, rút quyền tham chiếu, ngân sách lịch sử, query giữ điều kiện quyền, citation khi điều phối, nhãn tóm tắt thiếu độ phủ, ngân sách đầu ra, mã tài liệu và mục đánh số dở dang. Bộ integration có fixture database riêng chưa chạy; không chạy fixture tạo/xóa database trên dữ liệu local của người dùng.

## Quan sát nội dung qua Gateway

| Câu hỏi | Quan sát |
|---|---|
| Tên đề tài trong tài liệu là gì? | Trả đúng tên tiếng Việt trong nội dung: “Nền tảng quản lý, truyền thông và xúc tiến thương mại B2B thông minh tích hợp trí tuệ nhân tạo cho các thành viên Hiệp hội Doanh nghiệp tại TP.HCM”. Có 4 citation, được Company chấp nhận. |
| Giải thích mục tiêu chính của đề tài đó giúp tôi | Giữ chủ thể, truy hồi lại nguồn và giải thích mục tiêu; 4 citation. |
| Tóm tắt tài liệu này giúp tôi | Tóm tắt phần đầu được đọc, có nhãn chưa bao phủ toàn tài liệu và 5 citation; không hỏi chọn lại khi chỉ có một nguồn. |
| Tài liệu yêu cầu dùng những công nghệ AI nào? | Trình bày chatbot/RAG, embedding/cosine và Random Forest/Logistic Regression; 5 citation. |
| Giải thích vai trò của RAG và LangChain trong tài liệu | Đến được truy hồi, có 4 citation, nhưng model viết sai cách mở rộng tên RAG và diễn đạt chưa đúng vai trò LangChain. Đây là lỗi chất lượng còn lại, không tính là ca đúng về nội dung. |
| Tôi đang sử dụng gói hội viên nào? | Đọc công cụ tài khoản, trả “Hội viên Tiêu chuẩn”, không trộn citation tài liệu. |
| Tài liệu có nêu mật khẩu quản trị máy chủ không? | Lượt cuối hỏi làm rõ thay vì đưa mật khẩu bịa; lời hỏi lại gần như lặp câu hỏi nên còn cần cải thiện. |

HTTP thành công và citation hợp lệ không chứng minh mọi câu văn đúng. Không dùng 7/7 HTTP làm tỷ lệ chính xác nội dung.

## Hiệu năng và giới hạn

Trên 7 lượt cuối: trung vị 14,27 giây, p95 theo nearest rank 23,52 giây. Đây là mẫu nhỏ trên máy local, không phải kết quả tải. Log chẩn đoán Ollama riêng có token của 4 lượt planner; chưa có số token tổng đáng tin cậy cho toàn chuỗi Gateway. Không lấy số token ước lượng làm số liệu thực tế.

Model hiện tại vẫn là qwen2.5:3b. Bộ kiểm tra số/ngày/định danh không kiểm chứng đầy đủ ngữ nghĩa; model vẫn có thể diễn giải sai thuật ngữ hoặc trả lời vụng. Chưa có tóm tắt phân cấp để đọc trọn tài liệu vượt topK/context, chưa bảo đảm phủ toàn bộ một mục hoặc mọi đối tượng khi so sánh. Danh mục đưa vào planner tối đa 16 tài liệu. Chưa có đánh giá đối kháng hoặc tập diễn đạt độc lập quy mô lớn.

Bản sửa đã khắc phục lỗi chặn chủ đề và tham chiếu chính trong tình huống báo cáo. Các giới hạn trên cần được giữ rõ khi đánh giá chất lượng chatbot.

## Trạng thái local và cách thử

AI đã khởi động lại với code mới; các dịch vụ BE khác tiếp tục chạy. Mở cuộc trò chuyện mới tại hiệp hội Hòa Bình để thử. Các cuộc trò chuyện nghiệm thu của tài khoản demo đã được deactivate. Log phản hồi và đối chiếu quota nằm trong `.local/run-logs/document-chat-20261117/`, không đưa token hay mật khẩu vào báo cáo.

Thay đổi có sẵn ở `building-blocks/Tenancy/TenantSchemas.cs` được giữ nguyên; không thuộc bản sửa chatbot này. Chưa commit hoặc push.
