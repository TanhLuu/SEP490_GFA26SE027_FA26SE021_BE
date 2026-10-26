# Kiểm tra thay đổi Support — 26/10/2026

Phạm vi: BE Platform Tenant và IAM, FE Web, FE Mobile Business. Hướng dẫn cập nhật cho teammate: [SUPPORT-DON-GIAN.md](SUPPORT-DON-GIAN.md).

## Kết quả

- Platform Tenant: **29/29** kiểm thử đạt, không bỏ qua kiểm thử. Chạy với PostgreSQL thật trong database test và schema ngẫu nhiên. Bao gồm ba kênh, phân quyền SA/AA/Business, chặn nhân viên nhận thư Business, live IAM revocation, kiểm tra người nhận, idempotency, version conflict, mở lại sau 30 ngày và gửi ảnh ngay khi tạo yêu cầu. Xác minh bên nhận tải đúng nội dung ảnh, bên ngoài không đọc được; chặn hơn ba ảnh, quá 2 MB, PDF và nội dung giả mạo ảnh mà không tạo yêu cầu/ảnh dở dang.
- Migration: kiểm thử từ schema cũ với đủ sáu trạng thái, message, ảnh, thông tin phân loại và quyền cũ dài 16.000 ký tự. Xác minh dữ liệu được lưu vào lịch sử trước khi bỏ cột/bảng, ngừng outbox nhắc cũ và chạy lại upgrader không tạo bản ghi trùng.
- IAM: **1/1** kiểm thử PostgreSQL đạt. Catalog cũ có quyền hủy được seed lại thành công; gỡ mapping ở cả role hệ thống và role tùy chỉnh, giữ quyền đọc và role khác, seed lần hai vẫn thành công.
- Web: **12/12** kiểm thử form/nơi nhận/phản hồi/giải quyết/mở lại/gửi ảnh/xem ảnh đạt. TypeScript, production build và ESLint trên các file thay đổi đạt. Kiểm tra form Business/AA có thể chọn, bỏ ảnh và gửi đúng multipart cùng thông tin người nhận; ảnh hiển thị dạng thu nhỏ, mở cửa sổ phóng to, đóng bằng Escape, thử tải lại và giải phóng blob URL khi rời yêu cầu. Vite còn cảnh báo dung lượng chunk của ứng dụng.
- Mobile: **8/8** kiểm thử repository/widget đạt; Flutter analyze và debug bundle build đạt. Kiểm tra multipart ảnh, chính sách ảnh, thao tác chọn/bỏ/giới hạn ba ảnh, xem toàn màn hình có InteractiveViewer và thử tải lại khi lỗi. Xem lại cùng ảnh không gọi HTTP lần nữa hoặc mở hộp thoại lưu file. Không cài APK lên thiết bị trong đợt này.

## Database local

Đã áp `20261026145800_SimplifySupportWorkflow` trên `platform_tenant_db`, giữ hai yêu cầu và bảy message gốc. Nội dung, người gửi/nơi nhận và ảnh được kiểm tra không thay đổi. Thêm lịch sử thông tin cũ cho hai yêu cầu, bỏ đủ chín cột và bảng support_access_grants. IAM được khởi động lại với bước dọn quyền TENANT_SUPPORT_CANCEL. Hai database liên quan đã có bản sao lưu local trước nâng cấp; không reset database.

## Giới hạn kiểm tra mở rộng

Một lần chạy filter rộng hơn có ba lỗi ngoài luồng Support, ở hai bài TenantOperationsApiTests và bài OperationalAccessTests về gia hạn: fixture gói có hạn mức không thuộc chức năng được chọn, và JSON gia hạn chứa targetPlanVersionId không còn được API chấp nhận. Chúng không nằm trong kết quả 29/29 ở trên. Chưa sửa các fixture ngoài phạm vi này; không coi toàn bộ bộ kiểm thử dự án đã đạt.
