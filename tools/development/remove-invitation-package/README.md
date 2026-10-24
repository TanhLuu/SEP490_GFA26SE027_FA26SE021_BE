# Xóa gói đề xuất trong lời mời và ba bảng chính sách đánh giá cũ

Người dùng đã duyệt cả hai SQL; đã triển khai DB thật ngày 24/10/2026. Không tạo/reset DB/container ứng dụng. Các script Up có guard migration head và không dùng để chạy lại sau khi đã áp.

## SQL đã được duyệt

1. `services/insights-audit-service/scripts/remove-unused-engagement-policies-up.sql` vào insights_audit_db: chỉ xóa ba bảng EngagementRiskPolicyWeight, EngagementRiskPolicy, EngagementSignalDefinition cùng dữ liệu cấu hình bên trong. Không CASCADE; dependency ngoài phạm vi làm transaction thất bại. Giữ snapshot hội viên và job/kết quả AI.
2. `tools/development/remove-invitation-package/UP.sql` vào company_membership_db: chỉ bỏ proposed_package_id, FK và index trên MembershipInvitation ở public và mọi schema t_<32 ký tự hex> có bảng này; ghi migration history public/tenant và cập nhật applied_migrations trong registry READY. Không xóa lời mời/hội viên/gói.

Cả hai tệp có BEGIN/COMMIT, guard đúng database và migration head. Có Down tương ứng. Down khôi phục cấu trúc bảng/cột rỗng/NULL, không khôi phục cấu hình đánh giá hoặc gói đề xuất đã xóa; Down Insights bật lại RLS của bảng policy.

## Triển khai sau duyệt

Dừng đúng service InsightsAudit và CompanyMembership để không dùng hợp đồng DB cũ. Áp từng SQL với ON_ERROR_STOP=1; kiểm history và sự vắng mặt của bảng/cột, đối chiếu toàn bộ giá trị còn lại của lời mời, snapshot và job. Khởi động lại qua deploy/local-dev/Start-Service.ps1 đúng service, giữ Insights 5800/5801 và Company 5300/5301. Kiểm readiness, Swagger không còn proposedPackageId/Name, API chưa đăng nhập vẫn 401. Không cần restart AI.

Trong code đã gỡ entity/DbSet/mapping/seed của ba bảng chính sách và trường đề xuất gói, bỏ cả đối chiếu đề xuất trong idempotency. Tiếp tục đối chiếu tenant/doanh nghiệp/người mời/hạn phản hồi; luồng chấp nhận/duyệt/chọn gói không đổi. Seed mẫu không ghi cột cũ nữa, chưa chạy lại seed.

## Kết quả triển khai

- Insights: head `20261024180000_RemoveUnusedEngagementPolicies`; ba bảng policy/weight/signal không còn. Giữ nguyên toàn bộ dữ liệu của 4 projection và 28 job AI.
- Company: public head `20261024181000_RemoveInvitationPackage`; cả hai schema READY head `20261024181010_RemoveInvitationPackage`, registry `applied_migrations=5`. Cột/FK/index đề xuất gói không còn ở public/cả hai schema. Giữ nguyên các trường lời mời còn lại (5 + 5 + 0 dòng), hội viên, hồ sơ gia nhập, gói và phiên bản gói; đối chiếu trước/sau trong bộ nhớ khi service dừng.
- Đã restart Company 5300/5301 và Insights 5800/5801: live/ready đều 200. Swagger tạo lời mời chỉ có `clientRequestId`, `companyId`, `expiresAt`; không còn thuộc tính gói đề xuất. API bảo vệ chưa đăng nhập trả 401; module lời mời Web đang chạy trả 200.
- Không restart AI, không chạy seed, không commit/push.
