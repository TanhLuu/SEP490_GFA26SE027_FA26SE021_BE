# SA: hồ sơ hóa đơn và thanh toán hợp nhất

Qua Gateway, prefix `/billing-payment`. Chỉ SYSTEM `SUPER_ADMIN` với IAM scope `PLATFORM` được đọc hai API mới; 401 khi chưa xác thực, 403 cho AA/Business/CUSTOM hoặc SA ở scope khác. Không thay đổi API hóa đơn của AA/Business.

SA chỉ đọc hóa đơn có bên nhận là nền tảng (`payeeType=PLATFORM`). Hóa đơn doanh nghiệp trả cho hiệp hội không nằm trong danh sách/chi tiết SA; SA xem doanh thu hiệp hội ở báo cáo tổng hợp. API hóa đơn dùng chung và các lần thanh toán cũng kiểm tra giới hạn này khi SA đọc.

## Danh sách

`GET /api/admin/billing/finance/invoices`

Query: `searchTenantIds?` (danh sách tối đa 100 UUID phân tách bằng dấu phẩy, tương thích client cũ; Billing tự đối chiếu tên/mã qua Platform; phải kèm `search`; ghép OR với mã hóa đơn/PayOS/giao dịch trước khi tính tổng và phân trang), `tenantId?`, `sourceType?` (`PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE`), `status?` (trạng thái Invoice), `search?` (tối đa 100 ký tự, tìm chuỗi nguyên văn trong số hóa đơn, mã đơn PayOS hoặc mã giao dịch provider), `fromDate?`, `toDate?` (`YYYY-MM-DD`, phải gửi cùng nhau), `dateField=CREATED|PAID|DUE`, `page=1`, `pageSize=20`, `unlinkedPage=1`. Page 1–100000, size 1–100. Khoảng ngày tối đa 366 ngày, bao gồm trọn ngày cuối theo UTC+07:00; CREATED theo Invoice.created_at, PAID theo Invoice.paid_at, DUE theo Invoice.due_at (trang Tổng quan SA dùng để đếm hóa đơn quá hạn và liệt kê hóa đơn sắp đến hạn). Không gửi ngày thì lấy toàn bộ lịch sử, bao gồm hóa đơn chưa có lần thanh toán nào.

Response `{items,pageNumber,pageSize,total,summary,unlinkedTransactions}`:

- Mỗi item là `InvoiceResultV1` (cùng dữ liệu bảng hóa đơn của AA). Mỗi hóa đơn đúng một dòng; nhiều lần thanh toán/giao dịch không nhân đôi hóa đơn.
- `summary` áp dụng toàn bộ kết quả lọc, không chỉ trang hiện tại: `{invoiceCount,unpaidInvoiceCount,paidInvoiceCount,remainingAmount,platformReceivedAmount,associationReceivedAmount}`. Số tiền đã nhận chỉ lấy hóa đơn PAID, dùng Invoice.paid_amount đã ghi nhận. Hai nơi nhận tiền luôn tách riêng. Còn phải thu chỉ tính ISSUED; VOID không tạo công nợ.
- `unlinkedTransactions` là Page của giao dịch lịch sử chưa tìm được hóa đơn qua PaymentIntent. Đây là danh sách ngoại lệ toàn hệ thống, không áp dụng bộ lọc hóa đơn và không cộng vào summary; có phân trang riêng bằng unlinkedPage. Không gán một tenant/payer giả cho bản ghi chưa liên kết.

## Hồ sơ chi tiết

`GET /api/admin/billing/finance/invoices/{invoiceId}`

Response `{invoice:InvoiceDetail,canCancel}`. `InvoiceDetail` gồm invoice và history (cùng dữ liệu trang chi tiết của AA). Các lần thanh toán và biên nhận tải qua API dùng chung `GET /api/billing/invoices/{id}/payment-attempts` và `/receipt` với `iamScopeType=PLATFORM`, giống AA.

Danh sách đọc trong PostgreSQL REPEATABLE READ để tránh ghép các trạng thái khác thời điểm. GET không gọi PayOS, không chạy migration, không sửa hóa đơn hoặc tạo giao dịch. Provider báo PAID/amountPaid chưa trở thành bằng chứng Invoice.PAID; frontend trình bày riêng tình trạng cần đối soát.

`canCancel` chỉ là khả năng hiển thị thao tác cho hóa đơn nền tảng chưa thu tiền (DRAFT/ISSUED); POST void hiện có vẫn khóa invoice, kiểm version, quyền bên nhận và đóng đơn PayOS trước khi hủy. SA không được hủy hóa đơn nhận tiền bởi tenant.

## Frontend và tương thích

Một mục SA “Hóa đơn & thanh toán”, danh sách “Hóa đơn & giao dịch” dùng API mới; mở hóa đơn để xem toàn bộ hồ sơ. Trang và mục menu nhật ký riêng đã gỡ, URL `/admin/finance/transactions` chuyển sang `/admin/finance/invoices`. “Tổng thu hiệp hội” là báo cáo tổng hợp; đã bỏ đường dẫn xem từng hóa đơn doanh nghiệp trả cho hiệp hội. Ô tìm kiếm dùng chung hỗ trợ tên/mã hiệp hội không phân biệt hoa/thường hoặc dấu tiếng Việt; Web gửi search; Billing tự tra tên/mã hiệp hội qua Platform rồi lọc trước khi tính tổng và phân trang.

API cũ `/api/admin/billing/transactions` đã gỡ. Trang tài chính dùng `/api/admin/billing/finance/invoices`. Không xóa Invoice, PaymentIntent, PaymentTransaction, Receipt hoặc dữ liệu lịch sử; không cần migration.

Ngày 26/10/2026: ReceiptView gồm receiptId, invoiceId, paymentTransactionId, receiptNumber, issuedAt. Bỏ objectKey không có luồng tải biên lai trên giao diện; migration RemoveUnusedReceiptFileKey bỏ riêng Receipt.object_key. Không thay đổi tệp của tính năng khác hoặc dữ liệu thanh toán.
