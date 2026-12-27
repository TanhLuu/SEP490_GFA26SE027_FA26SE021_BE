# FCM cho Mobile Android

Phạm vi: BUSINESS_OWNER trên Android. Web vẫn SignalR/polling. API qua Gateway `/notification`.

| API | Contract |
|---|---|
| GET /api/notifications/me/push-configuration | `{enabled:boolean}`; cần BUSINESS_OWNER được IAM xác nhận |
| POST /api/notifications/me/push-devices | `{installationId:string, previousDeviceId?:uuid}` → `{deviceId:uuid}`; Android, tài khoản lấy từ phiên IAM, tối đa 20 thiết bị hoạt động |
| DELETE /api/notifications/me/push-devices/{deviceId} | Thu hồi đúng thiết bị thuộc tài khoản, 204 kể cả đã thu hồi |
| DELETE /api/notifications/me/push-devices | Thu hồi toàn bộ thiết bị của tài khoản (đăng xuất mọi nơi), 204 |
| GET /api/notifications/me/{notificationId} | Trả InAppNotificationView của chính người gọi; 404 nếu không thuộc tài khoản |

Token được mã hóa Data Protection, hash SHA256 phục vụ chống trùng; API không trả token. Luân chuyển token đăng ký token mới và thu hồi previousDeviceId của cùng tài khoản. Một native token chỉ gắn một tài khoản ở một thời điểm.

Mỗi thiết bị nhớ phiên IAM đã đăng ký nó (`device_token.session_id`, lấy từ access token, app không gửi thêm gì). Khi một phiên hoặc thiết bị bị đăng xuất từ xa, đăng xuất mọi nơi, đổi/đặt lại mật khẩu hoặc tài khoản bị khóa, IAM báo cho Notification (gRPC nội bộ `NotificationPushDevices.KeepSignedIn`, kiểm tra mỗi 5 giây, tự gửi lại khi Notification gián đoạn) và máy đó ngừng nhận push dù app đang đóng. Phiên chỉ hết hạn do lâu không dùng thì máy vẫn nhận push như trước. Thiết bị đăng ký từ bản cũ chưa có phiên được ghi bổ sung ở lần mở app kế tiếp.

Khi tạo thông báo trong ứng dụng và Push:Fcm:Enabled=true, enqueue một outbox job cho từng thiết bị Android ACTIVE trong cùng transaction. Worker kiểm tra mỗi giây, gửi song song 5 luồng đến khi hết hàng đợi, dùng Firebase Admin SDK (HTTP v1), loại token Unregistered, retry lỗi tạm với backoff, tối đa 8 lần mặc định, hạn mặc định 24h. Không enqueue ngược lịch sử trước khi bật FCM hoặc trước khi thiết bị đăng ký. Job đã đọc, thiết bị thu hồi/đổi tài khoản/cũ hơn 90 ngày thì bỏ qua. Gửi ít nhất một lần: trường hợp mất phản hồi có thể gửi lại; Android tag theo notificationId thay thế thông báo cùng mã.

Push mang `{notificationId}` cùng tiêu đề và nội dung của chính thông báo trong ứng dụng (tối đa 100 và 240 ký tự). Service tạo thông báo không được đưa dữ liệu riêng vào đó: tin nhắn B2B chỉ có tên doanh nghiệp gửi, không có nội dung chat. Khi bấm, Mobile đọc chi tiết qua API tài khoản rồi mở route cho phép. Khi app đang mở, chỉ cập nhật inbox/badge, không tạo popup hệ thống thứ hai cạnh SignalR.

FCM chưa cấu hình không làm lỗi startup BE/Mobile. Mặc định BE tắt push; chưa có google-services.json thì Mobile không đăng ký Firebase. Push bật sẵn: lần đăng nhập đầu tiên trên máy, app hỏi quyền thông báo của Android đúng một lần (Android 12 trở xuống không cần hỏi). Người dùng bật/tắt lại trong màn Thông báo; đã từ chối thì cho phép trong Cài đặt Android rồi mở lại app là đủ. IAM đăng xuất luôn chạy dù gỡ token thất bại; xóa native token là dự phòng khi BE offline.

Không cần Firebase Authentication, không cần Firebase project riêng cho tenant. Credential BE qua ADC/GOOGLE_APPLICATION_CREDENTIALS, ProjectId qua cấu hình. Private key không đi vào Android. Dùng lại device_token (thêm cột `session_id`) và outbox_message.

SDK hiện tại dùng Firebase Installation ID (FID), register/onRegistered/unregister và Message.Fid, không dùng API token cũ đã deprecated. Bảng device_token lưu FID đã mã hóa/hash.
