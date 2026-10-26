# SA: hồ sơ hóa đơn và thanh toán hợp nhất

Qua Gateway, prefix `/billing-payment`. Chỉ SYSTEM `SUPER_ADMIN` với IAM scope `PLATFORM` được đọc hai API mới; 401 khi chưa xác thực, 403 cho AA/Business/CUSTOM hoặc SA ở scope khác. Không thay đổi API hóa đơn của AA/Business.

## Danh sách

`GET /api/admin/billing/finance/invoices`

Query: `tenantId?`, `sourceType?` (`PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE`), `status?` (trạng thái Invoice), `search?` (tối đa 100 ký tự, tìm chuỗi nguyên văn trong số hóa đơn, mã đơn PayOS hoặc mã giao dịch provider), `fromDate?`, `toDate?` (`YYYY-MM-DD`, phải gửi cùng nhau), `dateField=CREATED|PAID`, `page=1`, `pageSize=20`, `unlinkedPage=1`. Page 1–100000, size 1–100. Khoảng ngày tối đa 366 ngày, bao gồm trọn ngày cuối theo UTC+07:00; CREATED theo Invoice.created_at, PAID theo Invoice.paid_at. Không gửi ngày thì lấy toàn bộ lịch sử, bao gồm hóa đơn chưa có lần thanh toán nào.

Response `{items,pageNumber,pageSize,total,summary,unlinkedTransactions}`:

- Mỗi item `{invoice:InvoiceResultV1,createdAt,remainingAmount,attemptCount,verifiedTransactionCount,latestAttemptStatus,canCancel}`. Mỗi hóa đơn đúng một dòng; nhiều lần thanh toán/giao dịch không nhân đôi hóa đơn.
- `summary` áp dụng toàn bộ kết quả lọc, không chỉ trang hiện tại: `{invoiceCount,unpaidInvoiceCount,paidInvoiceCount,remainingAmount,platformReceivedAmount,associationReceivedAmount}`. Số tiền đã nhận chỉ lấy hóa đơn PAID, dùng Invoice.paid_amount đã ghi nhận. Hai nơi nhận tiền luôn tách riêng. Còn phải thu chỉ tính ISSUED; VOID không tạo công nợ.
- `unlinkedTransactions` là Page của giao dịch lịch sử chưa tìm được hóa đơn qua PaymentIntent. Đây là danh sách ngoại lệ toàn hệ thống, không áp dụng bộ lọc hóa đơn và không cộng vào summary; có phân trang riêng bằng unlinkedPage. Không gán một tenant/payer giả cho bản ghi chưa liên kết.

## Hồ sơ chi tiết

`GET /api/admin/billing/finance/invoices/{invoiceId}?attemptPage=1&transactionPage=1&pageSize=20`

Response `{invoice:InvoiceDetail,createdAt,remainingAmount,canCancel,attempts,transactions,receipts}`. `InvoiceDetail` gồm invoice, lines và history như contract cũ. attempts/transactions phân trang độc lập và trả total chính xác:

- attempts: `Page<{attempt:PaymentAttemptView,canRefresh}>`; giữ cả CREATED/PENDING/SUCCEEDED/FAILED/CANCELLED/EXPIRED. Thông tin provider được parse theo PayOsPaymentDetails; không serialize ProviderDetailsJson hoặc khóa/cấu hình merchant.
- transactions: `Page<{paymentTransactionId,paymentIntentId,providerTransactionId,transactionType,status,amount,occurredAt,verifiedAt,createdAt}>`. providerTransactionId dùng để đối chiếu; không dùng mã hóa đơn thay cho mã giao dịch ngân hàng.
- receipts: danh sách ReceiptView của hóa đơn, liên kết bằng paymentTransactionId. Không phát hành thủ công.

Danh sách và chi tiết đọc trong PostgreSQL REPEATABLE READ để tránh ghép các trạng thái khác thời điểm. GET không gọi PayOS, không chạy migration, không sửa hóa đơn hoặc tạo giao dịch. Provider báo PAID/amountPaid chưa trở thành bằng chứng Invoice.PAID; frontend trình bày riêng tình trạng cần đối soát.

`canCancel` chỉ là khả năng hiển thị thao tác cho hóa đơn nền tảng chưa thu tiền (DRAFT/ISSUED); POST void hiện có vẫn khóa invoice, kiểm version, quyền bên nhận và đóng đơn PayOS trước khi hủy. SA không được hủy hóa đơn nhận tiền bởi tenant. `canRefresh` cho phép frontend hiển thị nút đối soát cho đơn PayOS hợp lệ chưa SUCCEEDED; thao tác bấm nút mới POST `/api/billing/payment-intents/{id}/refresh`, luôn qua xác thực/kiểm tra hiện có và đọc lại hồ sơ sau đó.

## Frontend và tương thích

Một mục SA “Hóa đơn & thanh toán”, danh sách “Hóa đơn & giao dịch” dùng API mới; mở hóa đơn để xem toàn bộ hồ sơ. Trang và mục menu nhật ký riêng đã gỡ, URL `/admin/finance/transactions` chuyển sang `/admin/finance/invoices`. “Tổng thu hiệp hội” vẫn là phần báo cáo tổng hợp có drilldown, không phải danh sách giao dịch trùng.

API cũ `/api/admin/billing/transactions` giữ đọc tương thích cho công cụ/consumer cũ, không còn là nguồn dữ liệu của trang Web. Không xóa Invoice, PaymentIntent, PaymentTransaction, Receipt hoặc dữ liệu lịch sử; không cần migration.

Ngày 26/10/2026: ReceiptView gồm receiptId, invoiceId, paymentTransactionId, receiptNumber, issuedAt. Bỏ objectKey không có luồng tải biên lai trên giao diện; migration RemoveUnusedReceiptFileKey bỏ riêng Receipt.object_key. Không thay đổi tệp của tính năng khác hoặc dữ liệu thanh toán.
