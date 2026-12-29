# Khoản thu hiệp hội và hủy hóa đơn

- SA → **Tài chính → Hóa đơn & thanh toán → Khoản thu hiệp hội**: chọn tháng/năm hoặc khoảng ngày → Xem hóa đơn → mở mã hóa đơn để xem chi tiết, giao dịch PayOS và biên nhận.
- **Khoản thu nền tảng** tách riêng khoản AA trả nền tảng. SA có nút **Hủy hóa đơn** trên hóa đơn nền tảng chưa thu tiền.
- AA → **Hóa đơn & thanh toán → Chi tiết**: được hủy hóa đơn phí hội viên/sự kiện chưa thu tiền của hiệp hội mình. Không nhập lý do; có hộp xác nhận.
- Backend phải xác minh PayOS chưa thu tiền và đóng các checkout rồi mới ghi nhận hủy. Không hủy tiền đã thu, không bỏ qua lỗi nhà cung cấp. Luồng gói/đăng ký cập nhật theo VOID; sự kiện giải phóng chỗ của đăng ký đang chờ.
- SA xem chi tiết khoản thu của AA nhưng không được hủy thay AA. AA không xem/hủy hiệp hội khác; Business chỉ đọc khoản doanh nghiệp mình.
- Cho phép dùng chung kênh PayOS, hiển thị cảnh báo. Một webhook chung; phân biệt đơn và xác minh bằng cấu hình merchant của từng đơn. Không tự thay tài khoản nhận tiền.
- Tổng thu chỉ tính hóa đơn PAID, đủ tiền đã xác minh, theo paidAt/giờ Việt Nam. Không dùng ngày lập hóa đơn hoặc số tiền PayOS quan sát chưa xác minh. Tổng tính toàn kỳ, không cộng riêng các dòng trên một trang.

Kiểm tra: Billing 202 unit test; Web 93 test liên quan, typecheck và lint đạt. Truy vấn báo cáo, danh sách đối chiếu và phát hiện kênh chung đã chạy ở chế độ read-only trên PostgreSQL local, không tạo DB/container. Không chạy giao dịch thật hoặc integration suite tạo DB. Không cần migration.

Hợp đồng: [API](../../contracts/api/association-revenue-and-receiver-cancellation.md).
