# Đồng bộ thanh toán PayOS

Áp dụng cho cả ba nguồn: AA trả phí nền tảng cho SA; Business trả phí hội viên cho AA; Business trả phí sự kiện cho AA.

- Backend hỏi API PayOS bằng merchant của từng phiên, xác minh số tiền, orderCode và chữ ký. URL quay về không quyết định trạng thái.
- Chưa thu tiền + PayOS xác nhận CANCELLED/EXPIRED + không có phiên khác đang mở: hóa đơn VOID, gửi kết quả sang Company/Platform/Community để đóng kỳ mua hoặc đăng ký. Giữ lịch sử; cho chọn lại gói/đăng ký khi đủ điều kiện.
- Trả dư: hóa đơn vẫn PAID theo đúng tổng tiền; phần dư chỉ hiện ở chi tiết hóa đơn ("Nhận thừa"), không tính vào doanh thu.
- Trả thiếu: chưa tính là đã trả. Khi hóa đơn quá hạn, hệ thống yêu cầu PayOS đóng QR; chỉ khi PayOS xác nhận CANCELLED hoặc EXPIRED thì hóa đơn mới tự VOID để khách mua lại. Hủy sự kiện cũng đóng QR của người trả thiếu; số đã nhận vẫn giữ trong chi tiết hóa đơn.
- Tiền về sau khi hủy: giữ bằng chứng PayOS, không tự mở lại nguồn đã đóng.
- Cả ba trường hợp: bên nhận tiền tự chuyển trả bên ngoài BizConnect; hệ thống không tự trả lại tiền.
- Worker kiểm tra phiên chưa hoàn tất theo batch và bổ sung thông tin các phiên thành công cũ có mã PayOS hợp lệ. Mặc định chu kỳ 30 giây, batch 20. Cấu hình `Payments:Synchronization:Enabled`, `IntervalSeconds` (15–300), `BatchSize` (1–50). Service nguồn còn cần worker/broker tương ứng để nhận kết quả; không cam kết cập nhật tức thời khi chúng đang dừng.

## Mã và thời gian

Mã hóa đơn nội bộ giữ nguyên. Tạo link mới gửi đầy đủ mã này trong tên mặt hàng PayOS. Mã đơn PayOS (orderCode số) riêng cho mỗi lần thanh toán, liên kết về hóa đơn; mã link và tham chiếu ngân hàng lấy từ response đã xác minh. Không đổi mã các link cũ.

Ngày lập hóa đơn, lúc tạo link PayOS, thời điểm chuyển tiền và lúc Backend xác minh là những mốc khác nhau. Thời điểm thanh toán lấy từ lần chuyển cuối làm đủ đơn. Khi hỏi lại giao dịch cũ, nếu xác minh được thời gian chuyển tiền khác lịch sử đã lưu, sửa thời gian thanh toán trong transaction/hóa đơn và ghi lịch sử đối chiếu; không thu tiền hay kích hoạt gói lần nữa. Lưu UTC, phần đối chiếu Web/Mobile hiển thị giờ Việt Nam. Không dựng ngày PayOS khi API không trả dữ liệu.

Hạn hóa đơn gửi qua expiredAt; phiên lưu cùng mốc theo giây. Worker đóng link cũ còn mở khi hạn đã qua và PayOS xác nhận chưa có tiền. Không cho tạo thanh toán mới trên hóa đơn hết hạn.

## DB và API

Migration `20261017231844_PersistPayOsSynchronizationDetails` thêm hai cột nullable vào PaymentIntent: provider_details (JSONB chọn lọc, không chứa credential/signature/raw body), provider_synced_at (lần đồng bộ thành công). Đã áp dụng DB local, số bản ghi cũ không đổi.

Các màn SA/AA đọc cùng payment-attempts của Billing; Business đọc phiên thanh toán có quyền của công ty mình. Các response thêm mã hóa đơn, các mốc hóa đơn và chi tiết PayOS. Gói đầu/nền tảng có bước reconcile dựa trên bằng chứng Billing VOID, đóng kỳ đang chờ và cho chọn lại gói.

Dữ liệu mẫu không có đơn thực trên PayOS không thể đối chiếu. Merchant/credential cũ bị gỡ hoặc PayOS gián đoạn sẽ giữ dữ liệu chờ kiểm tra. Chưa chạy giao dịch thu tiền thật cho lần sửa này.

Tài liệu nhà cung cấp: https://payos.vn/docs/api/ và https://payos.vn/docs/du-lieu-tra-ve/return-url/.

## Kiểm chứng trong lần sửa này

| Phần | Kết quả |
|---|---|
| Billing unit | 160/160 |
| Company unit | 295/295 |
| Community unit | 101/101 |
| Platform PostgreSQL test | 6/6: gói đầu, gia hạn, đổi gói, sai tenant, đã nhận tiền, lặp yêu cầu |
| Web liên quan | 178/178; tsc, eslint và build đạt |
| Mobile liên quan | 61/61; analyze đạt |

Platform test chỉ tạo schema tạm trong database test đã có sẵn; không tạo database/container. Billing IntegrationTests chỉ build, chưa chạy suite tạo DB. Build Web còn cảnh báo chunk lớn đã có. Billing và Platform đã được nạp lại, health trực tiếp và qua Gateway đều 200; Swagger đã có route reconcile và schema chi tiết PayOS. Chưa thu tiền thật hay xác nhận E2E bằng merchant thật.

File chính: Billing PaymentService/PayOsClient/PaymentSynchronizationWorker và migration lưu chi tiết; Platform SubscriptionInvoiceSynchronization/BillingInvoiceEvents/InitialSubscriptionPayment; Web PayOsFacts/PaymentReturnPage/TermPayment/EventFee; Mobile PaymentCubit/EventFeePaymentCubit và phần đối chiếu PayOS.

## Thanh toán đủ hóa đơn (18/10/2026)

- Luồng người dùng: Chờ thanh toán (`ISSUED`) → Đã thanh toán (`PAID`) hoặc Đã hủy (`VOID`).
- `DRAFT` chỉ phục vụ lập hóa đơn nội bộ. Mua gói nền tảng, gói hội viên và đăng ký sự kiện đều tự phát hành ngay, không thêm bước cho người dùng.
- Bỏ trạng thái hóa đơn trả một phần và nhánh chia khoản thu. Phiên thanh toán mới yêu cầu đúng toàn bộ tổng hóa đơn, bao gồm ưu đãi đã chốt.
- PayOS thực nhận thiếu tiền vẫn được lưu ở `providerAmountPaid` và thông tin ngân hàng để đối soát; hóa đơn chưa ghi nhận thanh toán, không kích hoạt quyền lợi, không mở thêm đơn thu trùng. Khi cùng đơn được xác minh đủ tiền thì ghi nhận đúng một lần.
- Migration `20261017235926_RequireFullInvoiceSettlement` đã áp dụng: thu hẹp trạng thái và thêm `CK_Invoice_full_settlement`. Tự dừng nếu có dữ liệu/historic trả một phần; không sửa số tiền hoặc xóa lịch sử. DB local giữ nguyên 9 hóa đơn (4 ISSUED, 3 PAID, 2 VOID).
- Đã kiểm: Billing 170 test, Company 295 test; Web 52 test liên quan + typecheck/lint/build; Mobile 41 test liên quan + analyze. Integration project Billing và Company build được, không chạy suite tạo DB. Chưa kiểm thử giao dịch tiền thật.
