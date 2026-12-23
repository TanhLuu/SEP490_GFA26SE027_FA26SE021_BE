# Khoản thu hiệp hội, quyền xem và hủy của bên nhận

- SA được xem tổng thu và chi tiết hóa đơn/giao dịch/biên nhận của hiệp hội. Quyền xem không cấp quyền hủy khoản thu của hiệp hội.
- AA chỉ xem khoản thu của tenant mình và phí nền tảng mình trả; Business chỉ đọc khoản của công ty mình. Shared PayOS Client ID không thay đổi quyền này.
- `GET /billing-payment/api/admin/billing/association-revenue?fromDate=YYYY-MM-DD&toDate=YYYY-MM-DD&tenantId?&page=1&pageSize=20` yêu cầu SA PLATFORM. Mặc định đầu tháng đến hôm nay theo giờ VN. Ngày cuối được tính trọn ngày.
- Response `{fromDate,toDate,totals:{membershipRevenue,eventRevenue,invoiceCount,totalRevenue,recordedRefunds,revenueAfterRefunds},associations:{items:[{tenantId,membershipRevenue,eventRevenue,totalRevenue,recordedRefunds,revenueAfterRefunds,invoiceCount,lastPaidAt}],pageNumber,pageSize,total}}`.
- Chỉ cộng hóa đơn PAID đã xác minh đủ tiền, đúng payer COMPANY/payee TENANT; không cộng phí nền tảng, ISSUED, VOID hoặc tiền provider chưa phân bổ. Thời điểm lọc là Invoice.paid_at, không phải ngày tạo. Tổng không phụ thuộc phân trang.
- Từ 23/12/2026, `recordedRefunds` là phí sự kiện hiệp hội đã ghi nhận hoàn (hiệp hội tự chuyển khoản bên ngoài), chỉ tính ghi nhận còn hiệu lực và tính theo hóa đơn thuộc kỳ đang xem; `revenueAfterRefunds` = tổng đã thu trừ khoản đó. Hóa đơn và giao dịch gốc không đổi. `GET /billing-payment/api/billing/invoices/overview` của AA thêm `recordedRefundAmount`.
- Drilldown dùng GET invoices với tenantId, payerType=COMPANY, status=PAID, paidFromDate/paidToDate (cặp ngày VN); InvoiceResultV1 bổ sung paidAt nullable. Các endpoint chi tiết/giao dịch/biên nhận hiện có tiếp tục kiểm tra scope.
- POST `/billing-payment/api/billing/invoices/{id}/void?tenantId={invoice.tenantId}` body `{version,reason?}`: SA chỉ hủy PLATFORM_SUBSCRIPTION nhận bởi PLATFORM; AA chỉ hủy MEMBERSHIP_FEE/EVENT_FEE nhận bởi tenant mình. Business không gọi API quản trị này. Không cần nhập lý do; Web gửi câu hệ thống.
- Backend khóa hóa đơn, kiểm tra version, xác nhận PayOS chưa thu tiền và đóng mọi checkout trước khi commit VOID/history/outbox. Không bỏ chốt khi đã thu tiền, kết quả chưa rõ hoặc provider lỗi. Không nhận trạng thái do FE gửi.
- Company xử lý VOID để hủy đơn chờ; Platform đồng bộ kỳ gói chờ; Community poll VOID và hủy đăng ký PENDING_PAYMENT/trả chỗ. Không hủy gói đã trả tiền hoặc đăng ký CONFIRMED đã thu phí.
- Merchant GET/PUT thêm `sharedWithOtherUnits` boolean. Cho phép trùng Client ID, chỉ cảnh báo cùng nơi nhận tiền/bộ khóa dùng chung. Không trả danh tính đơn vị khác hoặc khóa. Một webhook dùng chung.
- Không đổi schema DB; không sửa tài khoản nhận tiền hay lịch sử hiện có.

Biên nhận do Backend tự phát hành sau khi xác minh thanh toán đủ. SA, AA và Business chỉ đọc theo phạm vi hóa đơn; không còn quyền hoặc API phát hành thủ công. Xem [biên nhận tự động](automatic-receipts.md).
