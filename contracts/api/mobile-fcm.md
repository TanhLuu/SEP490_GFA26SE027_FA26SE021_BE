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

Khi tạo thông báo trong ứng dụng và Push:Fcm:Enabled=true, enqueue một outbox job cho từng thiết bị Android ACTIVE trong cùng transaction. Worker dùng Firebase Admin SDK (HTTP v1), loại token Unregistered, retry lỗi tạm với backoff, tối đa 8 lần mặc định, hạn mặc định 24h. Không enqueue ngược lịch sử trước khi bật FCM hoặc trước khi thiết bị đăng ký. Ưu tiên PUSH trong notification_preference được tôn trọng. Job đã đọc, thiết bị thu hồi/đổi tài khoản/cũ hơn 90 ngày thì bỏ qua. Gửi ít nhất một lần: trường hợp mất phản hồi có thể gửi lại; Android tag theo notificationId thay thế thông báo cùng mã.

Push chỉ mang `{notificationId}` và nội dung chung, không chứa nội dung chat/hồ sơ. Khi bấm, Mobile đọc chi tiết qua API tài khoản rồi mở route cho phép. Khi app đang mở, chỉ cập nhật inbox/badge, không tạo popup hệ thống thứ hai cạnh SignalR.

FCM chưa cấu hình không làm lỗi startup BE/Mobile. Mặc định BE tắt push; chưa có google-services.json thì Mobile không đăng ký Firebase. Người dùng bật/tắt push của thiết bị trong màn Thông báo. IAM đăng xuất luôn chạy dù gỡ token thất bại; xóa native token là dự phòng khi BE offline.

Không cần Firebase Authentication, không cần Firebase project riêng cho tenant. Credential BE qua ADC/GOOGLE_APPLICATION_CREDENTIALS, ProjectId qua cấu hình. Private key không đi vào Android. Reuse device_token và outbox_message, không thay schema.

SDK hiện tại dùng Firebase Installation ID (FID), register/onRegistered/unregister và Message.Fid, không dùng API token cũ đã deprecated. Bảng device_token tái sử dụng để lưu FID được mã hóa/hash, không đổi schema.
