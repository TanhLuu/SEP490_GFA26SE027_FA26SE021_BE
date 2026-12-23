# Vòng đời hội viên

- Business: POST `/api/companies/{companyId}/memberships/{id}/leave` với `{version}`. Có xác nhận, hiệu lực ngay; không qua AA duyệt.
- AA: POST `/api/association/tenants/{tenantId}/memberships/{id}/suspend` hoặc `/cancel` với `{version,reason}` (lý do bắt buộc, tối đa 2000 ký tự). Cancel là chấm dứt tư cách hội viên. Khi còn khoản mua chưa thanh toán, cả hai trả 409 `MEMBERSHIP_PAYMENT_IN_PROGRESS`; riêng `/cancel` nhận thêm `cancelPendingPurchase:true` để hủy các khoản đó trước (Billing từ chối nếu đã nhận tiền) rồi chấm dứt.
- AA: POST cùng prefix `/restore` với `{version}`, chỉ áp dụng hội viên tạm ngưng. Chỉ ACTIVE khi có kỳ PAID còn hiệu lực; nếu hết kỳ chuyển EXPIRED, nếu chưa có kỳ chuyển PENDING_FEE. ACTIVE/PENDING_FEE phải còn chỗ theo quota.
- Không cho rời/tạm ngưng/chấm dứt/khôi phục khi còn kỳ mua gói PENDING; hoàn tất hoặc hủy thanh toán trước, chờ Billing đồng bộ.
- Không còn API change-requests hoặc expire thủ công. Worker hết hạn vẫn hoạt động.
- GET `{membership-prefix}/{id}/history`: AA đúng tenant hoặc Business chủ doanh nghiệp tương ứng.
- Mỗi thay đổi ghi lịch sử và outbox trong cùng transaction. Rời hiệp hội thông báo AA; các thao tác AA thông báo Business.
- Đã rời/chấm dứt có thể xin gia nhập lại; AA xét duyệt như hồ sơ mới, giữ cùng mã hội viên và lịch sử; phải mua gói mới.
- Migration lưu yêu cầu cũ vào MembershipHistory (không thực thi yêu cầu chờ) rồi xóa MembershipChangeRequest. Migration lịch sử giữ nguyên.

Company tra AA qua IAM nội bộ `POST /api/internal/company/association-admins` với `{tenantId}` và machine JWT có scope `iam.company-owner.lookup`, tenant ký phải trùng body. Chỉ lấy assignment AA đang hiệu lực và account ACTIVE; không mở endpoint này qua Gateway.


## Business: hiệp hội và gói (17/10/2026)

- GET `/api/companies/{companyId}/association-relationships`: chỉ chủ doanh nghiệp đã được IAM xác nhận; trả mảng `{tenantId,membershipId,membershipStatus,applicationId,applicationStatus}`. Chỉ gồm hội viên chưa CANCELLED và yêu cầu DRAFT/SUBMITTED; dùng để đánh dấu danh bạ, không cấp quyền truy cập.
- Lời mời chỉ báo trên ứng dụng (22/12/2026), không gửi email: mọi chủ doanh nghiệp nhận thông báo `MEMBERSHIP_INVITATION` (objectType `MEMBERSHIP_INVITATION`, objectId là lời mời) ở chuông và push Android; bấm vào mở danh sách lời mời, không phụ thuộc hiệp hội đang chọn. Nội dung có tên hiệp hội, lấy từ Platform `GET /api/internal/associations/{tenantId}/name`; không lấy được tên thì ghi "Một hiệp hội". Notification tạm hỏng thì lời mời vẫn được tạo và thông báo được gửi lại sau; lời mời đã thu hồi hoặc hết hạn trước khi gửi thì không báo nữa.
- POST `/api/companies/{companyId}/membership-invitations/{id}/accept`: sau khi Business xác nhận, chấp nhận lời mời và tạo yêu cầu **SUBMITTED** trong cùng transaction. Response `InvitationAcceptanceView` giữ nguyên cấu trúc, `application.application.status` là SUBMITTED. Không cần gọi submit lần nữa. Chưa tạo hội viên hoặc hóa đơn; vẫn chờ AA duyệt.
- Tạo/nhận lời mời/gửi yêu cầu dùng khóa PostgreSQL theo hiệp hội, đồng bộ với duyệt hồ sơ. Trả 409 `MEMBERSHIP_APPLICATION_ALREADY_EXISTS` nếu đã có yêu cầu SUBMITTED còn trong hạn xét duyệt; `MEMBERSHIP_ALREADY_EXISTS` nếu còn tư cách hội viên (kể cả EXPIRED/SUSPENDED). Đã CANCELLED được xin gia nhập lại. Không đổi/xóa hồ sơ lịch sử.
- POST `/api/membership-applications/{applicationId}/withdraw` (15/11/2026): chủ doanh nghiệp rút yêu cầu chưa có kết quả. Body `{version}`. Chỉ SUBMITTED còn trong hạn xét duyệt → **WITHDRAWN** (quá hạn trả 409 `APPLICATION_EXPIRED`) (`ReviewedAt` = lúc rút, không đổi người duyệt); trạng thái khác trả 409 `INVALID_APPLICATION_TRANSITION`, sai version trả 409. Cùng khóa theo hiệp hội với duyệt hồ sơ. Yêu cầu đã rút rời hàng chờ AA, không chặn việc xin gia nhập lại; không có migration (WITHDRAWN đã có trong ràng buộc trạng thái). Hội viên đã duyệt dùng "Rời hiệp hội". Sau khi rút, AA mở yêu cầu chỉ còn thấy tên pháp lý/tên hiển thị và trạng thái doanh nghiệp: `approvedBusinessRegistration` = null, `taxId` rỗng, email/điện thoại/địa chỉ/giới thiệu/ngày thành lập = null; xem giấy tờ đã duyệt trả 403 `JOIN_REQUEST_WITHDRAWN`.
- Danh sách lời mời Business phải lọc đúng CompanyId; không trả lời mời của doanh nghiệp khác.
- Web và Mobile hiển thị “Hiệp hội & gói”: hiệp hội đã tham gia, yêu cầu đã gửi, lời mời nhận được. Danh sách bao gồm mọi hiệp hội của doanh nghiệp; bộ chuyển hiệp hội chỉ đổi ngữ cảnh cộng đồng/B2B.
- Không thay schema; không yêu cầu migration cho thay đổi này.

## Lý do thao tác

Xem [action-reasons.md](action-reasons.md). Rời hiệp hội có thể gửi `{version,cancelPendingPurchase:true}` để hủy khoản chưa thanh toán trước; không yêu cầu lý do người dùng. Hủy khoản mua của Business/AA không nhận lý do thủ công. Lý do tự ghi vẫn được lưu trong lịch sử.
