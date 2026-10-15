# Kênh thanh toán gói nền tảng

GET `/billing-payment/api/billing/platform-payment-channel` qua Gateway.
Endpoint chỉ đọc metadata công khai, không cần Bearer để quản trị viên hiệp hội chưa kích hoạt cũng đọc được.

Response: `{ available: boolean, providerCode: string | null, displayName: string | null }`.
Chỉ trả kênh supported ACTIVE do SA chọn. Không có kênh active: `available=false` và hai trường còn lại null.
Hai kênh active: 409 `PAYMENT_CHANNEL_SELECTION_AMBIGUOUS`.
Không trả merchant, ngân hàng, khóa hoặc secret reference; không gọi provider, không tạo giao dịch.

Web hiển thị kênh nhận tiền của nền tảng ở thanh toán kỳ đầu và gia hạn/đổi gói, không cho AA tự chọn kênh thu của SA.
Billing vẫn chọn kênh tại thời điểm tạo payment intent; metadata trước đó không phải bằng chứng thanh toán hay xác thực merchant.
Các intent cũ giữ kênh/tài khoản riêng của chúng. Không suy đoán provider từ nhãn UI.

Local cần `PlatformIntegration:Enabled=true` để gửi invoice outbox sang Billing, và `OutboxProcessor:Enabled=true` để xử lý cấp quyền IAM.
Bootstrap local cấp cả hai flag, URL và trust keys; Production phải cấu hình các service boundary riêng.
