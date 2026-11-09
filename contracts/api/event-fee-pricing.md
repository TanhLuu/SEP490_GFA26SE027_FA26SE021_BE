# Phí tham dự sự kiện (09/11/2026)

Community sở hữu giá vé. `EventConfiguration`, `EventDto` và `EventSummary` có `feeAmount: number | null`. Form tạo/sửa gửi số tiền cùng `paymentRequired` trong một lần lưu sự kiện.

- Sự kiện thu phí yêu cầu số nguyên VND từ 1.000 đến 50.000.000. Thiếu hoặc sai trả 400 `INVALID_EVENT_FEE`, trường `feeAmount`. Sự kiện miễn phí lưu `feeAmount = null`.
- Phí chỉ được sửa khi còn DRAFT theo quy tắc cấu hình sự kiện hiện có. Publish kiểm tra phí trong Event, không gọi Billing để kiểm tra cấu hình giá.
- Community gọi `POST /api/internal/billing/event-fees/invoices` với `{tenantId,eventId,registrationId,companyId,dueAt,amount}`. Billing kiểm tra giá, trả 422 `INVALID_EVENT_FEE_PRICE` nếu sai; nguồn giá hóa đơn là `EVENT`, mã nguồn giá là `eventId`. Khóa chống trùng vẫn là registration; gửi lại phải khớp số tiền, sự kiện, bên trả/nhận và hạn thanh toán.
- Các API cấu hình biểu phí cũ và endpoint kiểm tra cấu hình phí sự kiện đã gỡ.
- Hóa đơn hội viên yêu cầu `packageVersionId`, `amount`, `billingCycle` (`MONTHLY` hoặc `YEARLY`) từ Company Membership. Thiếu trả 400 `INVALID_MEMBERSHIP_PACKAGE_PRICE`. Proto gRPC giữ nguyên; không tự tra biểu phí dự phòng.

Đăng ký và thanh toán giữ nguyên trạng thái, thời hạn hiện có và cơ chế xác minh PayOS. Redirect của nhà cung cấp không xác nhận thanh toán.

Triển khai dữ liệu: duyệt SQL rồi áp migration Community trước; chạy xem trước và duyệt script `tools/development/migrate_event_fees.py`, sau đó mới chạy với `--apply`; cuối cùng mới áp migration Billing xóa bảng biểu phí. Script mặc định chỉ đọc và dừng nếu có giá trùng, sai, thiếu hoặc sự kiện không thuộc schema tenant READY. Không chạy script/migration tự động trên DB dev.
