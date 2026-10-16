# Tạm đình chỉ hiệp hội và kiểm tra thanh toán

- SA: POST `/platform-tenant/api/admin/tenants/{tenantId}/suspend` hoặc `/restore`, body `{version, reason}`. Lý do bắt buộc, tối đa 500 ký tự; version lấy từ chi tiết hiệp hội.
- Chỉ chuyển ACTIVE → SUSPENDED hoặc SUSPENDED → ACTIVE. Không đổi tài khoản, quyền AA, tư cách hội viên hoặc thời hạn gói.
- GET `/platform-tenant/api/associations/{tenantId}/availability` cần đăng nhập, trả `{tenantId,status,reason,changedAt,version}`. Lý do chỉ trả cho SA hoặc người có scope hiệp hội tương ứng; Business chỉ thấy trạng thái.
- AA đang bị đình chỉ vẫn đọc thông tin, hóa đơn và gửi hỗ trợ. Các thao tác nghiệp vụ bị từ chối ở BE.
- Đóng hiệp hội giữ endpoint và hành vi riêng; không thay bằng tạm đình chỉ.
- Billing kiểm tra trạng thái hiện tại của Company và Platform trước khi tạo payment intent. Lỗi `PAYER_ON_HOLD`, `TENANT_ON_HOLD` (409), `PAYMENT_ACTIVITY_UNAVAILABLE` (503). Không tự cho qua khi thiếu cấu hình hoặc dịch vụ nguồn lỗi.
- Giao dịch đã tạo vẫn được truy vấn, đối soát và ghi nhận; webhook không tự mở lại hiệp hội/doanh nghiệp.
- Endpoint máy nội bộ: GET `/api/internal/payments/companies/{id}/activity` ở Company, GET `/api/internal/payments/tenants/{id}/activity` ở Platform. JWT RS256 của Billing, audience đúng service, scope `payments.activity.read`, resource_id phải khớp id route. Không trả hồ sơ hoặc khóa bí mật.
- Bàn giao tài khoản: người nhận phải xác minh email mới rồi đổi mật khẩu tạm. `emailAccepted=false` không được hiển thị đã gửi mật khẩu.

- IAM kiểm tra trạng thái tenant khi cấp phép thao tác ghi nhân sự/vai trò; vẫn trả quyền đọc và không thu hồi grant AA. Private JWT IAM có scope `tenant.activity.read`, audience Platform và resource_id đúng tenant.
- Community kiểm tra `/api/internal/community/tenants/{tenantId}/operational` trước thao tác ghi của nhân sự. Dùng trust Community hiện có và tenant_id gắn với route. Các callback nội bộ tiếp tục xử lý.
- Thông báo `TENANT_STATUS_CHANGED` được lưu outbox trong cùng transaction với thay đổi trạng thái, gửi tới AA bằng kênh thông báo nội bộ.
- Đăng ký gói nền tảng kỳ đầu vẫn thanh toán được khi tenant PENDING/PROVISIONING. Gói trả tiền trước khi đình chỉ giữ thời hạn đã mua; khôi phục không tự gia hạn bù hoặc mở khóa tài khoản/hội viên.
