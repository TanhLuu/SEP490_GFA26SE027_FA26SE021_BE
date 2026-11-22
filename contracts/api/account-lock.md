# Khóa và mở khóa tài khoản IAM

Quyền quản trị: `iam.accounts.manage` tại PLATFORM, với phiên/MFA hợp lệ theo IAM.
API qua Gateway có tiền tố `/iam`.

| Thao tác | API | Body |
|---|---|---|
| Khóa | `POST /api/admin/accounts/{id}/suspend` | `{ "version": 0, "reason": "Lý do khóa" }` |
| Mở khóa | `POST /api/admin/accounts/{id}/reactivate` | `{ "version": 1, "reason": "Lý do mở khóa" }` |

Không còn API `/api/admin/accounts/{id}/deactivate`. Trạng thái tài khoản hiện hành chỉ gồm
`PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`. Không thay trạng thái hiệp hội, doanh nghiệp, hội viên hay vai trò.

- Khóa được tài khoản ACTIVE hoặc PENDING_VERIFICATION; kết quả SUSPENDED.
- Mở khóa tài khoản SUSPENDED: có EmailVerifiedAt thì ACTIVE, chưa xác minh thì PENDING_VERIFICATION.
  Mở khóa không xác minh email thay người dùng. Tài khoản vẫn SUSPENDED thì mã xác minh không thể mở khóa.
- Cả hai thao tác yêu cầu lý do và đúng version, thay security stamp, thu hồi phiên/refresh theo cơ chế IAM,
  lưu sự kiện và thay đổi trạng thái trong cùng transaction. Mở khóa không phục hồi phiên đã thu hồi.
- Cấm tự khóa và khóa Super Admin hợp lệ cuối cùng. Sai quyền/version giữ nguyên quy tắc hiện tại.
- Login đúng mật khẩu với tài khoản SUSPENDED trả `ACCOUNT_SUSPENDED`; thông báo người dùng là “Tài khoản đã bị khóa”.
  `ACCOUNT_TEMPORARILY_LOCKED` vẫn dành cho khóa tạm do đăng nhập sai.
- Bộ lọc `status`, profile, admin account và chi tiết nhân sự dùng ba trạng thái trên; phân trang vẫn do BE thực hiện.
- Sự kiện mới là `AccountLocked` và `AccountUnlocked`. Reader và báo cáo tiếp tục đọc các sự kiện lịch sử
  `AccountSuspended`, `AccountReactivated`, `AccountDeactivated` và chuỗi trạng thái cũ trong payload lịch sử.

## Nâng cấp DB

Migration `MergeDisabledAccountStatus` chuyển DEACTIVATED thành SUSPENDED, tăng version của các dòng chuyển đổi,
giữ dữ liệu xác minh, lý do, người thao tác, thời điểm và Outbox. Constraint mới không nhận DEACTIVATED.
Không sửa migration lịch sử. Trước khi triển khai cần backup IAM và thống kê dữ liệu hiện hành.
Down chỉ khôi phục constraint cũ; không thể tự phân biệt hai trạng thái cũ sau khi đã gộp.
