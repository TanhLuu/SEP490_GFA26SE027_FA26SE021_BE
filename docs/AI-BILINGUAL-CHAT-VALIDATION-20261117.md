# Kiểm chứng chatbot Việt–Anh — 17/11/2026

Bản BE đã nạp vào AI service local. Không đổi API Mobile/Web, model, embedding, chỉ mục hay cấu trúc DB; không cần build lại APK. Đây là đợt tiếp theo của [bản sửa hội thoại tài liệu](AI-DOCUMENT-CHAT-VALIDATION-20261117.md).

## Thay đổi

- Nhánh tài liệu chấp nhận văn xuôi Việt–Anh, giữ nguyên tên/đoạn trích theo nguồn. Validator cũ từng loại cả tên tiếng Anh chính xác. Các kiểm tra HTML, script ngoài phạm vi, marker nội bộ, độ dài, số/ngày/định danh vẫn giữ; caller cũ giữ mặc định cũ.
- Câu tiếp nối giữ thêm câu hỏi người dùng trước đó trong giới hạn hai query/topK, tránh chỉ tìm tên file. Bước sinh nhận tối đa ba yêu cầu người dùng từ ngân sách lịch sử; lời AI cũ không là bằng chứng.
- Planner lỗi hợp đồng được phục hồi bằng tìm kiếm literal trong allowlist, không tự mở công cụ tài khoản. Query Việt có thêm query Anh tương đương.
- Sửa hồi quy chọn công cụ: trạng thái gói cá nhân dùng READ_MY_ACCOUNT, kể cả sau câu trả lời tài liệu. Rào sở hữu và ticket Company vẫn xác thực quyền đọc.
- Đáp án mới sinh có lịch sử riêng không ghi vào cache dùng chung. Prompt hiểu ý v18/v19, trả lời v9, cache revision `bilingual-document-chat-20261117-v4`.

## Kiểm tra

`pytest tests --ignore=tests/integration -q -p no:cacheprovider --tb=short`: **155 passed**. Không chạy bộ tích hợp tạo DB riêng vào DB ứng dụng của người dùng. `git diff --check` qua.

Với ba đoạn tài liệu thuần Anh giả lập, embedding `nomic-embed-text:latest`, model `qwen2.5:3b`, prompt và validator thật: **4/4 ca mục tiêu qua**. Bao gồm hỏi Việt về thời hạn 12 tháng, hỏi Anh cùng dữ kiện, lấy nguyên tên dự án Anh, và yêu cầu Anh giải thích mục đích bằng Việt. Retrieval fixture dùng cosine; chưa phải thử upload/index tài liệu Anh qua toàn bộ Gateway. Probe chọn công cụ riêng xác nhận hai câu Việt/Anh về gói cá nhân chọn PACKAGE, quy định hội phí trong tài liệu chọn SEARCH.

Kiểm tra qua Gateway dùng cuộc trò chuyện QA mới của b104 tại Hòa Bình, tự deactivate khi kết thúc. Không gửi tin hoặc sửa cuộc trò chuyện hiện tại trên điện thoại.

| Yêu cầu | Kết quả bản cuối |
|---|---|
| Tên đề tài tiếng anh là gì | Đúng tên Anh đầy đủ từ nội dung, lời dẫn Việt; 4 citation; 0,34 giây, cache hit. |
| Tôi hỏi bạn đấy | Giữ câu hỏi trước và trả đúng tên Anh; 5 citation; 20,06 giây. |
| What is the English project title in the document? | Đáp Anh, đúng tên; 5 citation; 6,92 giây. |
| Summarize this document in English. | Tóm tắt Anh, nhãn chỉ bao phủ phần đã đọc; 5 citation; 7,11 giây. |
| Tôi đang sử dụng gói hội viên nào? | Công cụ tài khoản trả “Hội viên Cơ bản” của b104; 0 citation tài liệu; 1,94 giây. |

Tên kiểm tra: “AI-Powered Multi-Tenant Platform for Smart Management, Communication, and B2B Trade Promotion in Enterprise Associations in Ho Chi Minh City”.

**5/5** yêu cầu HTTP 200 và đạt kiểm tra nội dung mục tiêu. SSE replay cùng clientRequestId trả đúng nội dung với duplicate. Đối chiếu sổ quota: **5 lượt ròng cho 5 yêu cầu**, mỗi yêu cầu 1 lượt kể cả yêu cầu replay. HTTP thành công/citation hợp lệ không chứng minh mọi câu văn chính xác. Các mẫu đã được dùng điều chỉnh prompt, chưa phải tập đánh giá độc lập.

IAM, PlatformTenant, CompanyMembership, CommunityEvent, B2BNetworking, BillingPayment, Notification, InsightsAudit, Gateway, AI và Web đều ready. Log QA/đối chiếu ở `.local/run-logs/bilingual-*.json`, không chứa token/mật khẩu. b105 đã hết quota trong quá trình kiểm tra thủ công và chẩn đoán; không reset quota. Bản cuối được kiểm tra bằng b104.

## Giới hạn

Ngôn ngữ đáp án tài liệu theo câu hỏi/yêu cầu dịch, mặc định Việt khi không rõ; nhận diện là heuristic, chưa bảo đảm mọi câu pha trộn. Prompt yêu cầu phân biệt bản dịch với nguyên văn. Template dữ liệu tài khoản vẫn bằng Việt.

Embedding hiện tại chưa bảo đảm tìm đúng đa ngôn ngữ: query Anh bổ sung cải thiện các ca Việt → nguồn Anh đã đo, không chứng minh mọi cặp ngôn ngữ đều đúng. Chưa kiểm tra tích hợp upload/index tài liệu thuần Anh hoặc tập đánh giá độc lập quy mô lớn.

Model 3B vẫn có thể thiếu ý hoặc giải thích sai thuật ngữ. Tóm tắt dài giới hạn topK/context và gắn nhãn phần đã đọc; chưa có tóm tắt phân cấp toàn tài liệu. Không cam kết chất lượng tương đương ChatGPT.

Giữ thay đổi có sẵn ở `building-blocks/Tenancy/TenantSchemas.cs`. Chưa commit/push.
