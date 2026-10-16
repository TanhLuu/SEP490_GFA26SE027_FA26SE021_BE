# Vòng đời hội viên

- Business: POST `/api/companies/{companyId}/memberships/{id}/leave` với `{version}`. Có xác nhận, hiệu lực ngay; không qua AA duyệt.
- AA: POST `/api/association/tenants/{tenantId}/memberships/{id}/suspend` hoặc `/cancel` với `{version,reason}` (lý do bắt buộc, tối đa 2000 ký tự). Cancel là chấm dứt tư cách hội viên.
- AA: POST cùng prefix `/restore` với `{version}`, chỉ áp dụng hội viên tạm ngưng. Chỉ ACTIVE khi có kỳ PAID còn hiệu lực; nếu hết kỳ chuyển EXPIRED, nếu chưa có kỳ chuyển PENDING_FEE. ACTIVE/PENDING_FEE phải còn chỗ theo quota.
- Không cho rời/tạm ngưng/chấm dứt/khôi phục khi còn kỳ mua gói PENDING; hoàn tất hoặc hủy thanh toán trước, chờ Billing đồng bộ.
- Không còn API change-requests hoặc expire thủ công. Worker hết hạn vẫn hoạt động.
- GET `{membership-prefix}/{id}/history`: AA đúng tenant hoặc Business chủ doanh nghiệp tương ứng.
- Mỗi thay đổi ghi lịch sử và outbox trong cùng transaction. Rời hiệp hội thông báo AA; các thao tác AA thông báo Business.
- Đã rời/chấm dứt có thể xin gia nhập lại; AA xét duyệt như hồ sơ mới, giữ cùng mã hội viên và lịch sử; phải mua gói mới.
- Migration lưu yêu cầu cũ vào MembershipHistory (không thực thi yêu cầu chờ) rồi xóa MembershipChangeRequest. Migration lịch sử giữ nguyên.

Company tra AA qua IAM nội bộ `POST /api/internal/company/association-admins` với `{tenantId}` và machine JWT có scope `iam.company-owner.lookup`, tenant ký phải trùng body. Chỉ lấy assignment AA đang hiệu lực và account ACTIVE; không mở endpoint này qua Gateway.
