# Biên nhận tự động

Billing tự tạo biên nhận khi đã xác minh giao dịch PAYMENT thành công và hóa đơn PAID đã nhận đủ tiền. Biên nhận và giao dịch thanh toán được lưu trong cùng transaction DB; lỗi lưu sẽ rollback cả lần ghi nhận. Webhook, refresh và đối soát nền dùng cùng luồng này.

- Mỗi giao dịch thành công chỉ có một biên nhận: khóa hóa đơn dùng chung giữa các instance, tra biên nhận theo paymentTransactionId và mã RC-{paymentTransactionId không dấu gạch} dùng unique index có sẵn. Không cần migration.
- Worker chạy mỗi phút, mỗi lượt tối đa 50 giao dịch cũ có bằng chứng xác minh, đã phân bổ tiền và chưa có biên nhận. Mỗi khoản được kiểm tra lại trong transaction; giữ nguyên mã, thời điểm và chứng từ của biên nhận đã có. Không sửa trạng thái hóa đơn, không tự suy diễn thanh toán từ redirect.
- Không tạo biên nhận cho đơn chờ, thất bại, hủy hoặc chưa xác minh đủ tiền. Thời điểm issuedAt là lúc phát hành biên nhận; thời điểm chuyển tiền nằm trong giao dịch, không thay thế lẫn nhau.
- POST /api/billing/invoices/{invoiceId}/transactions/{transactionId}/receipt đã bị gỡ. Không còn thao tác phát hành từ người dùng trên Web/Android.
- Các API đọc giao dịch/biên nhận riêng đã gỡ: GET /api/billing/invoices/{invoiceId}/transactions, GET /api/billing/invoices/{invoiceId}/receipts và GET /api/billing/receipts/{id}. Web/Android dùng GET /api/billing/invoices/{invoiceId}/payment-attempts để xem các lần thanh toán. Biên nhận tự động vẫn lưu và có trong hồ sơ hóa đơn của SA.

Business xem khoản của doanh nghiệp mình. AA xem khoản hiệp hội mình nhận và khoản hiệp hội trả cho nền tảng. SA xem khoản nền tảng nhận và các khoản thu hiệp hội trong phạm vi quyền báo cáo đã thống nhất. Không cấp quyền ghi hoặc truy cập chéo doanh nghiệp/tenant qua endpoint đọc.

Biên nhận này là xác nhận thanh toán nội bộ, không phải hóa đơn VAT/hóa đơn điện tử thuế.
