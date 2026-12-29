# Tóm tắt khoản thanh toán

`GET /billing-payment/api/billing/invoices/{invoiceId}/checkout-summary` qua Gateway.

Yêu cầu Bearer và IAM scope đã xác minh. Business chỉ đọc hóa đơn có payer Company của mình; AA được đọc hóa đơn của tenant mình hoặc khoản nền tảng mình trả; SA được đọc theo quyền hiện có. Dùng cùng `PaymentRules.Access` như đọc phiên thanh toán. Không mở rộng API hóa đơn quản trị cho Business.

Response trực tiếp: `{invoiceId,status,totalAmount,paidAmount,remainingAmount,dueAt,discountAmount,discountDescription,invoiceNumber,issuedAt}`.

- Số tiền và trạng thái lấy từ hóa đơn Billing, không lấy từ tham số client.
- `remainingAmount` bằng 0 khi VOID; trường hợp khác là max(0, totalAmount - paidAmount).
- Không tạo phiên PayOS, không ghi dữ liệu, không trả khóa nhận tiền hoặc lịch sử quản trị.
- 401 khi chưa xác thực; 403 khi không có quyền đọc; 404 khi không tìm thấy hóa đơn.

Web dùng response để hiển thị khoản phải trả trước khi bắt đầu thanh toán. Đơn VOID được đồng bộ lại với nguồn mua gói theo API reconcile hiện có, rồi quay về chọn gói. Đơn cũ không trở thành yêu cầu thanh toán mới.

## Đồng bộ PayOS

Cả ba nguồn MEMBERSHIP_FEE, PLATFORM_SUBSCRIPTION và EVENT_FEE dùng cùng cơ chế xác minh PayOS, đóng hóa đơn chưa thu tiền và cập nhật service nguồn. Các API phiên/lịch sử thanh toán trả thêm expiresAt, providerSyncedAt và providerDetails (dữ liệu chọn lọc, không chứa credential hoặc response thô). Xem [tài liệu đồng bộ](../../docs/van-hanh/DONG-BO-THANH-TOAN-PAYOS.md).
