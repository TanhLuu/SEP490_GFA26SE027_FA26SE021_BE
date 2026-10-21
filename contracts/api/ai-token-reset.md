# Đặt lại hạn mức token AI

Chỉ tài khoản Super Admin đang được IAM xác nhận có quyền gọi API. AA, Business và nhân sự không được dùng; quyền này không được suy ra từ header hoặc dữ liệu request.

| API qua Gateway | Phạm vi |
|---|---|
| `POST /platform-tenant/api/admin/platform/ai/tenants/{tenantId}/token-usage/reset` | Một hiệp hội tồn tại |
| `POST /platform-tenant/api/admin/platform/ai/token-usage/reset` | Tất cả hiệp hội có dữ liệu kỳ hiện tại, không phụ thuộc phân trang/bộ lọc Web |

Body `{periodKind: "DAILY" | "MONTHLY" | "BOTH", requestId: UUID khác rỗng}`. Không nhận actor từ trình duyệt; Platform gắn AccountId của SA đã xác thực và ký request bằng khóa quản trị AI riêng. AI chỉ nhận qua `POST /internal/ai/admin/token-usage/reset` với subject/key Platform được phép.

Response `{requestId, tenantId: UUID|null, periodKind, affectedTenants, clearedTokens, resetAt, duplicate}`. Lặp lại cùng requestId và cùng actor/phạm vi/chu kỳ trả kết quả cũ, không đặt lại thêm lần nữa. Dùng lại ID cho tham số khác trả `409 AI_TOKEN_RESET_CONFLICT`. Khi chưa biết kết quả vì lỗi mạng, giữ nguyên requestId khi thử lại.

Đặt `used_tokens` về 0 chỉ trong chu kỳ UTC hiện tại được chọn. Ngày và tháng độc lập. Không thay hạn mức gói, lịch sử model/execution, reservation đã quyết toán, kỳ cũ hoặc quyền sử dụng AI. Reset cả hai cộng số token xóa ở hai bộ đếm; đây không phải thống kê token tiêu thụ thực tế mới.

Giữ `reserved_tokens` và reservation đang chạy; lượt đó hoàn tất sau reset vẫn tính vào bộ đếm. Reset dùng cùng advisory lock theo tenant với reserve, reconcile và recovery; bulk khóa tenant theo thứ tự cố định. Hiệp hội không có dữ liệu kỳ hiện tại vốn có bộ đếm 0.

Migration AI `d8a1f203b467` thêm `ai_token_budget_resets`. Ghi nhật ký và đổi bộ đếm trong cùng giao dịch, gồm người thực hiện, scope, chu kỳ, thời điểm, số hiệp hội, token xóa và chi tiết trước reset/token giữ lại. Không tự động reset khi deploy migration hay khi đồng bộ/nâng gói.

Web: Quản trị AI → Thống kê sử dụng AI có nút reset toàn bộ; trang chi tiết hiệp hội có nút reset ngày/tháng ở từng thẻ chu kỳ. Cả hai đều yêu cầu xác nhận.
