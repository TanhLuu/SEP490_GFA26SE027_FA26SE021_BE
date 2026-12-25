# Các trang quản trị hiệp hội — bố cục gộp

## Web AA

- Tin tức: bảng gọn, các bộ lọc trạng thái, tìm kiếm thu gọn và thao tác xem/sửa theo quyền. Danh mục tin tức đã bỏ theo thay đổi trên remote. Chỉ dùng các trạng thái bài viết đã có; không thêm chức năng lên lịch hoặc ghim bài.
- Sự kiện, khảo sát, biểu quyết: thẻ theo lưới, thời gian/trạng thái, liên kết chi tiết và nút tạo theo quyền. Bộ lọc được gửi BE trước khi phân trang.
- `/association/billing`: **Phí & thanh toán**. Tab mặc định hóa đơn thu phí; `?tab=platform` gộp gói nền tảng với hạn mức hiện hành; `?tab=receiving` quản lý tài khoản nhận tiền. Đối chiếu PayOS và tải lại giao dịch nằm trong chi tiết từng hóa đơn, không có trang hay tab đối soát riêng. Tiền thu của hiệp hội và khoản hiệp hội trả cho nền tảng vẫn là hai nghiệp vụ riêng.
- `/association/access/staff`: **Nhân sự**, tìm theo tên hoặc email, lọc theo vai trò và trạng thái; bộ lọc và số trang nằm trên địa chỉ. `?tab=roles`: **Vai trò & quyền**, xem và sửa vai trò trong hộp thoại. Vai trò đang có người giữ phải còn ít nhất một quyền (IAM trả 409 `ROLE_PERMISSIONS_REQUIRED`).
- Đường dẫn cũ subscription, usage, billing/receiving, access/roles chuyển hướng replace sang tab tương ứng; billing/reconciliation về danh sách hóa đơn. Giá trị tab không được hỗ trợ hiển thị danh sách hóa đơn. Chi tiết hóa đơn/gói vẫn mở được; đường dẫn chi tiết vai trò cũ về danh sách vai trò. Menu giữ trạng thái chọn khi mở các trang chi tiết liên quan.
- Nhân sự CUSTOM có quyền đọc gói/hạn mức vẫn xem đúng phần được cấp; không tải dữ liệu hóa đơn/PayOS hoặc quản trị nhân sự. Việc gộp menu không cấp thêm quyền. AA dùng màu theo token hiệp hội.
- Khi kỳ gói hiện hành thay đổi, phần hạn mức được tải lại; có nút tải lại toàn bộ hạn mức. Gia hạn chờ hiệu lực vẫn hiển thị hạn mức của kỳ hiện tại.

## Hợp đồng API bổ sung (không đổi DB)

Tất cả URL Web qua Gateway.

### Tổng quan thu phí

GET `/billing-payment/api/billing/invoices/overview?tenantId={id}&iamScopeType=TENANT&iamScopeId={id}`. Chỉ AA SYSTEM/TENANT đúng hiệp hội; sai tenant/CUSTOM/Business/SA bị từ chối. Web phải gửi cùng bộ chọn phạm vi IAM như danh sách và chi tiết hóa đơn; `tenantId` chỉ chọn dữ liệu, không tự cấp quyền. Trả:

`{invoiceCount,paidCount,overdueCount,collectedAmount,evaluatedAt,months:[{year,month,amount}]}`.

Nguồn là hóa đơn COMPANY → TENANT của chính hiệp hội, loại MEMBERSHIP_FEE hoặc EVENT_FEE. Tổng quan tính toàn bộ dữ liệu, độc lập phân trang và bộ lọc danh sách.

- Doanh thu đã xác nhận: tổng paidAmount của hóa đơn PAID, paidAmount=totalAmount; cùng cơ sở báo cáo doanh thu đã có.

- Quá hạn: ISSUED, còn nợ và dueAt trước thời điểm đánh giá.
- Biểu đồ: sáu tháng dương lịch gần nhất theo giờ Việt Nam, phân tháng bằng paidAt, tháng không có thu trả 0. Không cộng hóa đơn gói nền tảng.
- GET danh sách hóa đơn bổ sung `overdueOnly=true`; đây là bộ lọc, không thêm trạng thái/cột DB. Các kiểm tra quyền và phân trang hiện có giữ nguyên.

### Danh sách hoạt động

GET `/community-event/api/tenants/{tenantId}/events` và `/voting-sessions` thêm `status` tùy chọn, kiểm tra mã trạng thái hợp lệ và lọc trước count/skip/take.

EventSummary thêm `capacity` nullable và `registeredCount` (đếm CONFIRMED, không tính CANCELLED/PENDING_PAYMENT/WAITLISTED). Chỉ số trên thẻ ghi rõ đăng ký đã xác nhận; không được hiểu là số chỗ đang giữ hoặc số doanh nghiệp. Các field cũ và API Business giữ tương thích.

Cập nhật 15/11/2026 cho trang Tổng quan: danh sách sự kiện của hiệp hội nhận `upcoming=true` (chỉ sự kiện chưa kết thúc và không bị hủy, sắp theo giờ bắt đầu); EventSummary thêm `waitlistedCount` (đếm WAITLISTED). GET `/company-membership/api/association/tenants/{tenantId}/memberships` nhận `endsBefore` (ISO 8601, tùy chọn): chỉ hội viên có `endsAt` không muộn hơn mốc này, dùng để đếm hội viên sắp hết hạn. Tham số mới đều tùy chọn; không gửi thì kết quả như cũ.

Không có migration, thay đổi entity hay bảng mới. Không thay đổi luồng xác nhận thanh toán, gia hạn/đổi gói, gửi phiếu hay quyền hiển thị nội dung.

API tổng hợp đối soát riêng `/api/billing/reconciliation` và thao tác `/synchronize` đã gỡ cùng controller/service/store/DI. Đối chiếu trong chi tiết hóa đơn tiếp tục dùng `invoices/{id}/payment-attempts` và `payment-intents/{id}/refresh`. Phần đã gỡ không có bảng/cột riêng; giữ dữ liệu hóa đơn, giao dịch và bằng chứng PayOS đang dùng.

Cập nhật 23/12/2026: `POST /api/tenants/{tenantId}/subscriptions/change-plan` nhận cả hiệp hội đang hoạt động mà gói đã hết hạn: chọn gói đang bán bất kỳ khác phiên bản cũ, kỳ mới bắt đầu khi thanh toán được xác nhận; chưa trả hoặc hủy thì vẫn hết hạn. Hiệp hội tạm đình chỉ vẫn chỉ gia hạn được gói cũ. Request/response không đổi.
