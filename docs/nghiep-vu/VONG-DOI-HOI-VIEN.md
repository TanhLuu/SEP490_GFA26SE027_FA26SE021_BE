# Vòng đời hội viên — 16/10/2026

## Cách dùng

- **Business (Web/Android):** Chi tiết hội viên → **Rời hiệp hội** → xác nhận. Hiệu lực ngay; AA nhận thông báo, không phải duyệt.
- **AA:** Chi tiết hội viên → **Tạm ngưng hội viên**, **Khôi phục hội viên**, hoặc **Chấm dứt tư cách hội viên**. Tạm ngưng/chấm dứt bắt buộc có lý do; thao tác mở hộp thoại xác nhận.
- Khôi phục chỉ từ tạm ngưng. Kỳ PAID còn hiệu lực mới được ACTIVE; kỳ hết hạn trở về EXPIRED để mua tiếp. Chưa có kỳ thì PENDING_FEE. Khôi phục không gia hạn hoặc cấp quyền miễn phí, vẫn kiểm tra quota.
- Nếu kỳ còn hạn nhưng không có bằng chứng PAID, khôi phục bị từ chối để kiểm tra thanh toán.
- Đã rời/chấm dứt có thể xin gia nhập lại. AA duyệt lại; giữ mã hội viên và lịch sử cũ, phải mua gói mới.
- Có giao dịch mua gói PENDING thì chặn thay đổi trạng thái. Hoàn tất thanh toán hoặc liên hệ AA hủy hóa đơn phù hợp, chờ Billing đồng bộ rồi tải lại.
- Hết hạn do worker tự xử lý, không có nút hết hạn thủ công.

## Đã dọn

Gỡ trang/khu vực Yêu cầu hội viên, API gửi/hủy/duyệt/từ chối change-requests, handler, reader, store, entity, mapping, enum, DI, form và test luồng cũ. Seed không tạo yêu cầu cũ. Giữ hồ sơ xin gia nhập và lời mời hiệp hội vì đây là nghiệp vụ khác.

Trạng thái mới vẫn dùng ACTIVE / PENDING_FEE / SUSPENDED / EXPIRED / CANCELLED. Thay đổi ghi MembershipHistory và OutboxMessage cùng transaction; các lệnh khóa theo tenant và kiểm tra version.

## Database

Đã áp `20261016045836_SimplifyMembershipLifecycle`. Toàn bộ 4 yêu cầu cũ được lưu đầy đủ từng trường trong MembershipHistory, không thực thi yêu cầu chờ; xóa bảng MembershipChangeRequest. Hội viên 4 → 4; kỳ gói 4 → 4; lịch sử 4 → 8. Entity/snapshot/migration khớp nhau. Migration lịch sử giữ nguyên; Down có thể dựng lại yêu cầu từ bản lưu trong lịch sử.

Sao lưu và script SQL: `E:/Project/SEP490/audit-membership-lifecycle-2026-10-16`.

## Kiểm chứng

- Company: 152 unit test; IAM: 57; Notification: 52 — đều qua.
- Company và IAM Release solution build qua, 0 warning/error; Notification API và unit project build qua.
- Web: toàn bộ 436 test qua; lượt kiểm tra cuối 60 test liên quan qua. TypeScript và ESLint sạch. Production build qua, có cảnh báo kích thước bundle.
- Mobile: 177 test qua; analyze sạch.
- PostgreSQL chỉ đọc: migration hiện tại, EF không drift, các bảng mapping tồn tại, 4 loại thông báo mới chọn đúng AA/Business. Sender thông báo được giả lập; không gửi thông báo thật.
- Seed: kiểm tra kế hoạch 328 dòng trên schema 9 DB trong transaction chỉ đọc; không chạy ghi seed.
- Integration suite tạo DB/container không chạy; đã build nguồn integration của Company/IAM.

## Nạp bản sửa

Khởi động lại **Company/Membership, IAM, Notification** bằng công cụ đang dùng, rồi tải lại Web hoặc chạy lại Android. Chưa kiểm chứng end-to-end qua Gateway và thiết bị thật sau restart; không có commit/push.

Contract API: `contracts/api/membership-lifecycle.md` (đồng bộ Web/Mobile).
