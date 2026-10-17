# Danh thiếp cá nhân và hiệp hội đang xem

- Business vẫn có danh tính COMPANY do IAM xác nhận. Hiệp hội đang xem chỉ là phạm vi nội dung; không đổi tài khoản, gói hoặc quyền.
- Web/Mobile dùng cùng danh sách hội viên của doanh nghiệp để chọn hiệp hội. Bộ chọn dùng chung trong khu vực Business; khi đổi hiệp hội từ trang chi tiết sẽ quay về danh sách.
- Danh thiếp cá nhân lấy tên từ IAM `/api/accounts/me` và tên doanh nghiệp từ Company authority. Không nhận tên hay chức danh từ client.
- `POST /b2b-networking/api/companies/{companyId}/b2b/business-cards/personal`: tạo mặc định nếu chưa có, hoặc mở lại cùng danh thiếp; body rỗng.
- `POST .../business-cards/personal/rotate`: đổi mã, vô hiệu hóa các mã cũ; body rỗng.
- Response: `{card: BusinessCardView, companyDisplayName, qrToken}`. `qrToken` có thể null nếu đã thu hồi. Không lưu mã vào URL, log hoặc lưu trữ client.
- Mã mới có tiền tố `bc1.`, được bảo vệ bằng ASP.NET Data Protection và gắn với bản ghi/nonce hiện tại. Resolve tiếp tục dùng POST body. Mã cũ 43 ký tự vẫn được kiểm tra như trước.
- Không đổi schema DB. Có thể đặt `BusinessCards__DataProtectionKeysPath` trỏ tới thư mục key ring trên volume. Khóa Data Protection phải được giữ bền vững khi triển khai container; các instance B2B phải dùng chung key ring và ApplicationName `BizConnect.B2BNetworking`. Mất key ring làm mã đã chia sẻ không còn giải được.
- Xem danh thiếp của mình không cần chọn hiệp hội. Kết nối B2B vẫn được BE kiểm tra quyền hội viên/gói tại hiệp hội tương ứng.
