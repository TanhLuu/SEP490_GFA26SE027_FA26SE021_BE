> Nhật ký phiên bản cũ, đã thay thế ngày 18/11/2026 bởi [chatbot chỉ đọc tài liệu](AI-CONVERSATION-PIPELINE.md). Các chốt profile/account bên dưới không còn trong runtime.

# Phân biệt hiệp hội đang chọn và đối tượng trong tài liệu — 17/11/2026

Đã triển khai vào AI service local. Không đổi hợp đồng API Mobile/Web; không cần cài lại APK. Không gửi tin hoặc sửa hội thoại đang mở trên A71.

## Nguồn tài liệu hiện hành

File cũ `FA26SE021_AI_POWERED_MULTI_TENANT_PLATFORM_FOR_SMA_huynx23 (1).docx` có 31.021 byte; bản trích xuất không có dữ liệu nhóm trưởng. File người dùng chọn mới nhất `(2) (1).docx` có 1.695.700 byte và bảng ghi **Lưu Tiến Anh — Leader**. Bộ trích xuất hiện có đọc được bảng; đây là hai bản nguồn khác nhau, không phải parser luôn bỏ bảng.

Người dùng ban đầu chọn giữ cả hai, sau đó chỉ định dùng bản mới nhất. Đã cập nhật qua API phiên bản của tài liệu hiện hữu, không tăng giới hạn tài liệu local/production và không tạo nguồn trùng. Document ID `d98b668e-ae4a-49f9-9218-eaba1b1c6cf0`, sourceVersion **3**, trạng thái **ACTIVE**, 14.160 ký tự, 6 trang. Title: “Đơn đăng ký đề tài FA26SE021 — bản có thông tin nhóm”. SHA-256 file: `462bbd736342c44c923d83d6ab4210b837ff644f1d71133779ba073dc54054f0`.

File gốc cũ được tải qua API và sao lưu dưới `.local/knowledge-backup/` trước cập nhật. Chỉ một phiên bản đang ACTIVE. Biên nhận private tại `.local/run-logs/registered-proposal-upload-20261117.private.json`. Không ghi token/MFA vào báo cáo.

## Sửa BE

- Bước `source-target-v1` phân biệt tên hiệp hội đang chọn, lãnh đạo hiệp hội, vai trò thiếu đối tượng, tài liệu và yêu cầu khác trước khi đọc cache/RAG. Đầu vào là yêu cầu hiện tại, không lấy câu trả lời sai cũ làm sự thật. Model dùng schema enum; validator không cho model cung cấp thêm tên người/tổ chức hoặc công cụ tùy ý.
- Tên hiệp hội dùng ASSOCIATION_PROFILE cùng tenant, ACTIVE, chưa hết hạn: **Hiệp hội Doanh nghiệp Hòa Bình**. Trình bày bằng mẫu, không sinh lại tên từ tài liệu và không gắn citation tài liệu.
- Vai trò thiếu đối tượng như “Leader là ai” được hỏi làm rõ. Chưa có dữ liệu lãnh đạo hiệp hội được xác thực thì nói chưa thể xác nhận, không lấy leader nhóm đề tài thay cho người đứng đầu hiệp hội.
- Tôn trọng chỉ định nguồn rõ trong lời người dùng, như “trong tài liệu”/“in the report”, bằng bộ nhận diện mệnh đề nguồn có xét phủ định. Đây không phải danh sách chủ đề được phép hỏi hoặc từ điển câu hỏi–đáp án. Một biến thể nhóm trưởng vẫn bị model phân loại thô nhầm; chốt nguồn đã đưa đúng về DOCUMENT. Không lấy tỷ lệ sau chốt làm tỷ lệ đúng thô của model.
- Khi người dùng trả lời câu hỏi làm rõ, giữ câu hỏi và ngữ cảnh lựa chọn. Chuyển sang tài liệu rõ ràng không tiếp tục dùng chủ đề tài khoản/hiệp hội cũ. Các câu trả lời về hiệp hội có loại nguồn riêng trong lịch sử.
- Truy hồi giữ bản dịch query khi neo lại chủ thể vào câu hỏi thật. Chỉ loại dòng thứ ba nếu đó chính xác là tên catalog bị lặp; câu hỏi thứ ba tùy ý vẫn bị từ chối. Bước dịch riêng `search-translation-v1` bổ sung query Anh khi chưa có, không cấp quyền đọc hay tạo dữ kiện. Validator giữ giới hạn, script, số và cấu trúc; không thêm repair vượt ngân sách hiện có.
- Lexical English có word prefix từ token đã chuẩn hóa; xếp hạng ưu tiên nhãn/cell ngắn trong bảng khi khớp câu hỏi. Không thêm từ điển trả lời cho “nhóm trưởng” hoặc tên Lưu Tiến Anh. TopK, tenant, allowlist, ACTIVE, hạn dùng, model và embedding giữ nguyên. Cache revision **bilingual-document-chat-20261117-v8** tách đáp án cũ.

## Kiểm chứng

Unit suite: **196 passed** với `pytest tests --ignore=tests/integration -q -p no:cacheprovider --tb=short`. Gồm nguồn khai báo/phủ định, target có kiểu, tên hiệp hội và vai trò mơ hồ không đi qua cache/tài liệu, bảng tiếng Anh, giữ query dịch, giới hạn query và bảo toàn quyền đọc. Không chạy bộ DB integration vào DB ứng dụng.

Qua Gateway, hội thoại QA tự deactivate sau kiểm tra:

| Tình huống | Quan sát |
|---|---|
| Hiệp hội chúng ta tên gì | Tên Hòa Bình từ hồ sơ; 0 citation tài liệu. |
| Leader là ai | Hỏi rõ nhóm/dự án hay hiệp hội; 0 citation. |
| Leader nhóm đề tài trong tài liệu là ai? | Lưu Tiến Anh, citation sourceVersion 3. |
| Sau hỏi tài liệu, hỏi lại tên hiệp hội | Hòa Bình; không lấy tên trong đề tài. |
| Người đứng đầu hiệp hội đang chọn là ai? | Chưa có dữ liệu xác thực, không suy đoán tên. |
| Ai là nhóm trưởng đề tài trong tài liệu? | Ca cuối trả “Nhóm trưởng đề tài là Lưu Tiến Anh”, 5 citation sourceVersion 3; 5,33 giây. |
| Leader là ai → Trong tài liệu | 2/2 bước cuối qua trên QA b1; trả Lưu Tiến Anh, 5 citation phiên bản 3; 1,33 và 4,53 giây. |

Các lần thử đầu có 7/8 ca đạt, biến thể “nhóm trưởng” từng trả thiếu thông tin và một lượt 503. Sau đó sửa truy vấn và xếp hạng; đã chạy lại ca nhóm trưởng cùng chuỗi làm rõ trên bản cuối. Không báo toàn bộ 8/8 là đã chạy lại cùng một bản cuối. Log riêng: `identity-leader-validation`, `identity-leader-final-validation`, `role-synonym-final-validation`, `leader-clarification-reply-validation` trong `.local/run-logs/`.

Lời hỏi vai trò không có đối tượng có thể được hỏi lại ngay cả khi người dùng kỳ vọng nối ngữ cảnh; đây là lựa chọn thận trọng hiện tại. Source guard thêm một lượt model nhỏ với câu chưa chỉ định nguồn, nên có chi phí/độ trễ; cache công khai vẫn phải đi qua chốt nguồn. Model 3B còn có thể phân loại hoặc diễn đạt sai. Bộ thử tình huống không bảo đảm chính xác tổng quát. Chưa commit/push; thay đổi có sẵn ở `TenantSchemas.cs` được giữ nguyên.
