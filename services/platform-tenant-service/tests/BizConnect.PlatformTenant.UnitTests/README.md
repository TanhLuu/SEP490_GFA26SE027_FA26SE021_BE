# Platform Tenant · Unit Test

## Phạm vi

Chạy từ thư mục chứa dự án Unit Test.

Chạy `dotnet test -c Release` để kiểm tra toàn bộ 82 handler nghiệp vụ chính trong Application/Features. Không cần bộ lọc.

Chọn handler theo rủi ro. Ưu tiên xử lý hồ sơ pháp lý, phân quyền giữa các hiệp hội, hạn mức, thanh toán, cấp quyền, vòng đời gói, xử lý yêu cầu hỗ trợ và quản lý tên miền con. Giữ tác vụ nội bộ khi quyết định trạng thái hoặc xử lý lặp có thể ảnh hưởng đến quyền và tiền. Cấu hình trang giới thiệu, màu sắc và ảnh nhận diện, đọc nội dung tệp hồ sơ pháp lý, truy vấn danh sách đơn giản và thao tác chỉ chuyển tiếp nằm ngoài nhóm chính.

## Khi thêm test

Đặt lớp test cùng đường dẫn tương đối với handler. Dùng `[Trait("Scope", "Core")]` cho nhóm chính. Ghi rõ quy tắc cần bảo vệ trong phần mô tả lớp. Mỗi ca cần chỉ rõ dữ liệu ban đầu, thao tác, kết quả và thay đổi được phép. Với lỗi phân quyền, phiên bản cũ hoặc dữ liệu sai, kiểm tra thêm dữ liệu không bị ghi và yêu cầu thanh toán không bị gửi ngoài ý muốn.

Fake mô phỏng hành vi trong bộ nhớ. Kiểm tra ràng buộc thật của PostgreSQL và giao tiếp giữa các service thuộc phạm vi integration test.
