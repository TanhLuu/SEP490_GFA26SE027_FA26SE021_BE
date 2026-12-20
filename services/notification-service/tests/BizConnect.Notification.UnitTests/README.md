# Notification · Unit Test

## Phạm vi

Chạy từ thư mục chứa dự án Unit Test (`services/notification-service/tests/BizConnect.Notification.UnitTests`).

Chạy `dotnet test -c Release` để kiểm tra 35 ca trên 11 handler. Mỗi ca có nhãn `Type` gồm N (hợp lệ), A (bất thường) hoặc B (giá trị biên).

Nhóm chính tập trung vào cấu hình và gửi email (`SaveConfiguration`, `SetConfigurationActive`, `TestConfiguration`, `GetEmailConfiguration`, `DeliverEmail`), vòng đời mẫu email (`CreateTemplateVersion`, `SetTemplateVersionActive`), thông báo trong ứng dụng (`CreateInAppNotification`, `DeleteAllNotifications`) và đẩy thông báo di động (`DispatchMobilePush`, `RegisterPushDevice`, `RevokePushDevices`). Các truy vấn đọc danh sách, đếm chưa đọc hoặc xem cấu hình đơn giản (`GetTemplate`, `GetTemplates`, `GetNotification`, `GetUnreadCount`, `ListNotifications`, `GetPushConfiguration`) nằm ngoài phạm vi bộ unit test này.

## Khi thêm test

Đặt lớp test cùng đường dẫn tương đối với handler. Dùng `[Trait("Scope", "Core")]` cho nhóm chính và mô tả ngắn quy tắc cần bảo vệ trong XML summary của lớp. Mỗi ca kiểm thử trình bày theo cấu trúc Arrange, Act, Assert, kiểm tra kết quả nghiệp vụ, mã lỗi chính xác và đảm bảo không ghi dữ liệu hay gửi thông báo ngoài ý muốn khi bị từ chối.

Fake mô phỏng hành vi trong bộ nhớ (không gọi SMTP, FCM hay PostgreSQL thật). Các kiểm tra ràng buộc PostgreSQL và giao tiếp qua message broker thuộc phạm vi integration test.
