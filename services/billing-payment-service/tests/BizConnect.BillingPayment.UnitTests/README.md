# Billing Payment · Unit Test

## Phạm vi

Chạy từ thư mục chứa dự án Unit Test.

Chạy `dotnet test -c Release` để kiểm tra 105 ca trên 26 handler. Mỗi ca có nhãn `Type` gồm N (hợp lệ), A (bất thường) hoặc B (giá trị biên).

Chọn handler theo rủi ro tài chính. Ưu tiên tạo và hủy hóa đơn gói nền tảng, phí hội viên và phí sự kiện; mở thanh toán PayOS; kiểm tra chữ ký webhook; thanh toán trùng hoặc đến muộn; đối soát; ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài); duyệt, khóa và đổi tài khoản nhận tiền; biên nhận tự động; phân quyền giữa các hiệp hội. Các truy vấn hóa đơn và chi tiết thanh toán được giữ để kiểm tra quyền đọc và số tiền còn phải trả. Báo cáo doanh thu, bảng điều khiển, Insights, truy vấn đọc đơn giản, gửi outbox và tác vụ nền chỉ chuyển tiếp nằm ngoài nhóm chính.

## Khi thêm test

Đặt lớp test cùng đường dẫn tương đối với handler. Dùng `[Trait("Scope", "Core")]` cho nhóm chính. Ghi rõ quy tắc cần bảo vệ trong phần mô tả lớp. Mỗi ca cần chỉ rõ dữ liệu ban đầu, thao tác, kết quả và thay đổi được phép. Với lỗi phân quyền, phiên bản cũ, số tiền sai hoặc trạng thái không hợp lệ, kiểm tra đúng mã lỗi và kiểm tra thêm dữ liệu không bị ghi, không tạo giao dịch, biên nhận hay lệnh PayOS ngoài ý muốn.

Fake mô phỏng hành vi trong bộ nhớ, kể cả PayOS. Kiểm tra ràng buộc thật của PostgreSQL, khóa đồng thời và giao tiếp giữa các service thuộc phạm vi integration test. Không gọi cổng thanh toán thật.
