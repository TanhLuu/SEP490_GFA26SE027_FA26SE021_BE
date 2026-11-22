# Tra cứu tên hiệp hội khi SA tìm hóa đơn

Web chỉ gửi `search` đến `GET /billing-payment/api/admin/billing/finance/invoices`.
Sau khi xác thực SYSTEM SUPER_ADMIN trong PLATFORM, Billing gọi một lượt
`GET /api/internal/billing/tenant-search?search=...` trên Platform-Tenant.
Phản hồi là mảng UUID khớp LegalName hoặc TenantCode, không phân biệt dấu tiếng Việt
và hoa/thường. `%`, `_`, `\` trong từ khóa được hiểu nguyên văn.

Kênh nội bộ tái sử dụng trust RSA của BillingActivityAuthentication, audience
`platform-tenant-service`, sub/service `billing-payment-service`, scope riêng
`payments.finance.read`. `query_hash` là SHA256 UTF8 của giá trị search, dạng hex chữ hoa,
được đối chiếu với đúng query. JWT người dùng hoặc token `payments.activity.read`
không được dùng thay. Token finance cũng không mở được endpoint activity.

Từ khóa 1–100 ký tự sau trim, không có ký tự điều khiển. Tối đa 10.000 ID khớp;
vượt giới hạn trả lỗi 400 yêu cầu tìm cụ thể hơn, không cắt dữ liệu âm thầm.
Lỗi nguồn trả lỗi phụ thuộc, không giả thành danh sách rỗng. Billing ghép OR các ID
với mã hóa đơn/đơn PayOS/giao dịch trước khi tính total, summary và phân trang.
`searchTenantIds` tối đa 100 UUID còn được nhận để tương thích client cũ, nhưng Web mới không cần gửi.

Không JOIN database của nhau, không đổi schema, không trả tên/tài khoản/credential trong kết quả lookup.
Triển khai Platform hỗ trợ scope và endpoint trước Billing, rồi Web mới. Cấu hình trust/key
và ActivityAuthorities đang có được giữ nguyên, không tạo key mới.
