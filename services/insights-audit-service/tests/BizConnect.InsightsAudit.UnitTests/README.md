# Insights Audit · Unit Test

## Phạm vi

Chạy từ thư mục chứa dự án Unit Test.

Chạy `dotnet test -c Release` để kiểm tra 76 ca trên 15 handler. Mỗi ca có nhãn `Type` gồm N (hợp lệ), A (bất thường) hoặc B (giá trị biên).

Chọn handler theo rủi ro. Ưu tiên:

- phân quyền và cách ly dữ liệu giữa các hiệp hội;
- quyền riêng của từng nhóm báo cáo, trong đó báo cáo thanh toán cần quyền tài chính;
- quyền sở hữu, vòng đời và dọn tệp xuất;
- phân loại mức độ gắn kết của hội viên: ưu tiên trạng thái đã gia hạn trước thời gian quan sát, bỏ qua hội viên mà nguồn dữ liệu không phản hồi, không gửi cảnh báo lặp, giới hạn tần suất làm mới và số lượt chạy đồng thời;
- tác vụ phân tích AI: cách thử lại, mất quyền xử lý tác vụ, gói dịch vụ và mã lỗi công khai;
- quyền chia sẻ dữ liệu huấn luyện, ngưỡng cảnh báo.

Các phần sau nằm ngoài nhóm chính:

- tra cứu đơn giản: tên người thực hiện trong nhật ký, trạng thái hoặc danh sách tệp xuất, đọc lịch phân loại, đọc cài đặt của hiệp hội;
- bộ nhớ đệm và đồng bộ ở tầng Infrastructure;
- thứ tự hiển thị trên bảng điều khiển.

## Khi thêm test

Đặt lớp test cùng đường dẫn tương đối với handler. Dùng `[Trait("Scope", "Core")]` cho nhóm chính. Ghi rõ quy tắc cần bảo vệ trong phần mô tả lớp.

Mỗi test gọi `Handle` của đúng một handler thật. Không tính một test chỉ kiểm tra fake, gọi thẳng một quy tắc, hoặc chạy chuỗi nhiều handler là test của một handler.

Mỗi ca cần chỉ rõ dữ liệu ban đầu, thao tác, kết quả và những thay đổi được phép. Với lỗi phân quyền, phiên bản cũ hoặc dữ liệu sai, kiểm tra thêm:

- dữ liệu không bị ghi;
- nguồn dữ liệu, bộ phân loại hoặc dịch vụ AI không bị gọi ngoài ý muốn.

Fake mô phỏng hành vi trong bộ nhớ, với thời gian cố định. Các phần sau thuộc phạm vi integration test:

- ràng buộc thật của PostgreSQL;
- khóa của tác vụ;
- kiểm tra gói dịch vụ trong pipeline MediatR;
- giao tiếp giữa các service.
