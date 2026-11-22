# Ảnh và tài liệu trong tin nhắn

Chat hỗ trợ PNG, JPEG, WebP, DOC, DOCX và PDF. Mỗi tin tối đa 5 tệp; mỗi tệp tối đa 10 MB. Loại tệp được Backend kiểm tra bằng đuôi và nội dung, không dựa vào MIME client gửi. Đây không phải chức năng quét virus.

## Cấu hình lưu trữ

`Messaging:AttachmentStoragePath` (biến môi trường `Messaging__AttachmentStoragePath`) chọn thư mục riêng có quyền đọc/ghi cho tiến trình B2B. Mặc định: `<ContentRoot>/App_Data/PrivateMessageFiles`. Không trỏ vào wwwroot hoặc thư mục được Nginx phục vụ trực tiếp. Không chứa ảnh/tài liệu trong Git, Docker build context hay output publish.

`Messaging:MaxAttachments`: 1–5. `Messaging:MaxAttachmentBytes`: 1–10485760. Các giá trị mặc định là 5 và 10485760. Gateway và endpoint nhận body tổng tối đa 55 MB gồm phần bao multipart; giới hạn riêng từng tệp vẫn do B2B áp dụng.

Docker Compose đã gắn volume `b2b-message-files` vào `/app/App_Data/PrivateMessageFiles`; Dockerfile tạo thư mục thuộc user app. Nếu chọn đường dẫn khác, gắn persistent volume tương ứng và cấp quyền user app. Khi triển khai nhiều instance B2B, các instance phải dùng chung kho tệp ở đường dẫn này, vì metadata DB tham chiếu cùng ObjectKey.

Sao lưu/khôi phục cả DB B2B và thư mục tệp để metadata và nội dung đi cùng nhau. Đổi đường dẫn lưu trữ cần đưa nội dung đang có sang đường dẫn mới trước khi chạy. Lần triển khai này không thay đổi schema DB; không chạy migration hay tạo/xóa container tự động.

## API và quyền

POST `api/companies/{companyId}/b2b/conversations/{conversationId}/messages/files` dùng multipart `files` và `content` tùy chọn. GET `api/companies/{companyId}/b2b/attachments/{attachmentId}/content` trả dữ liệu sau xác thực owner và kiểm tra cuộc trò chuyện. Không cấp URL công khai hoặc URL chứa token.

Các màn hình chat giữ cùng quy tắc quyền/hội viên/gói hiện hành. Bị chặn thì không gửi thêm; tin cũ/tệp cũ được đọc theo quyền hiện có. Không có migration vì bảng MessageAttachment đã có metadata cần thiết.
