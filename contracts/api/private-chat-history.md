# Lịch sử trò chuyện riêng của Business

Gateway prefix: `/b2b-networking`. Mọi API dưới đây xác thực tài khoản `BUSINESS_OWNER`, scope `COMPANY` đúng công ty và quyền gói B2B hiện hành. Backend lấy AccountId từ danh tính đã xác thực; client không truyền tài khoản cần xóa.

## Xóa toàn bộ lịch sử phía người bấm

`POST /api/companies/{companyId}/b2b/conversations/{conversationId}/clear-history`

Body: `{ "clientRequestId": "UUID khác rỗng" }`.

HTTP 200: `{ "conversationId": "UUID", "clearedAt": "thời điểm UTC" }`.

- Chỉ tài khoản bấm xóa mất quyền đọc toàn bộ tin và tệp trước mốc xóa; đối tác và tài khoản khác trong cùng doanh nghiệp vẫn giữ lịch sử.
- Không xóa kết nối, cuộc trò chuyện chung, tin nhắn hay tệp dùng chung trong DB/storage. Trò chuyện đang bị chặn/đóng vẫn có thể xóa lịch sử riêng nếu tài khoản còn quyền truy cập.
- GET danh sách tin, tổng số tin, số chưa đọc, tải tệp và đánh dấu đã nhận/đọc đều áp dụng cùng mốc xóa của tài khoản. Tin cũ/tệp cũ không thể được đọc lại bằng URL trực tiếp.
- Tin gửi sau mốc xóa xuất hiện bình thường nếu kết nối cho phép gửi. Thứ tự nội bộ dùng sequence, không dùng thời gian máy khách. Gửi tin và xóa lịch sử khóa cùng cuộc trò chuyện trong transaction để tránh đua dữ liệu.
- Mỗi thao tác mới tạo một clientRequestId. Khi retry do mất phản hồi, giữ nguyên ID: cùng ID/cùng tài khoản/cùng cuộc trò chuyện trả lại kết quả cũ, không xóa các tin mới đến sau thao tác ban đầu. Dùng lại ID ở ngữ cảnh khác trả 409.
- Web/Mobile hỏi xác nhận, sau thành công tải lại tin và số chưa đọc. Thiết bị khác của cùng tài khoản nhận kết quả khi tải lại; thao tác xóa không phát sự kiện realtime riêng.

Lỗi: 400 khi ID rỗng; 401 khi chưa xác thực; 403 khi sai role/scope/công ty hoặc quyền gói; 404 khi cuộc trò chuyện không thuộc công ty; 409 khi ID thao tác xung đột hoặc ghi đồng thời cần retry.

## Tin nhắn bất biến

Không có API chỉnh sửa hoặc xóa từng tin. `SendMessageInput` chỉ gồm `messageType`, `content`; upload vẫn dùng multipart `content`, `files`.

`MessageView` không còn `editedAt`, `deletedAt`, `replyToMessageId`. Không có placeholder “tin đã xóa”, chức năng sửa hay tham chiếu trả lời tin cũ. Dữ liệu giao nhận/đã đọc và tệp đính kèm vẫn sử dụng.

Migration B2B `20261026083609_RetireMessagePlaceholdersAndAddPersonalHistoryClear` bỏ ba cột trên, thêm `Message.Sequence` và bảng mốc xóa `ConversationHistoryClear`. Migration lịch sử được giữ nguyên để DB mới dựng lại đầy đủ.
