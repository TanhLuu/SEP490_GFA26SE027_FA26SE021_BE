# Community Event · Unit Test

## Phạm vi

Chạy `dotnet test -c Release` để kiểm tra 151 ca trên 52 handler. Mỗi ca có nhãn `Type` gồm N (hợp lệ), A (bất thường) hoặc B (giá trị biên).

| Nhóm | Handler | Ca kiểm thử |
|---|---:|---:|
| Tin tức | 5 | 15 |
| Sự kiện | 16 | 54 |
| Điểm danh | 5 | 15 |
| Khảo sát | 10 | 20 |
| Biểu quyết | 12 | 31 |
| Thông báo | 2 | 5 |
| Vòng đời tự động | 2 | 11 |

Ưu tiên quyền truy cập, chuyển trạng thái, bảo vệ danh tính người trả lời, tính hợp lệ của phiếu, giới hạn tệp, giữ chỗ, thanh toán, hoàn tiền và điểm danh. Tác vụ nền được giữ khi trực tiếp quyết định trạng thái hoặc xử lý hạn.

Mỗi lớp kiểm thử nằm cùng đường dẫn tương đối với handler. Mô tả quy tắc trong phần tóm tắt lớp. Kiểm tra kết quả và tác động phụ, nhất là thao tác lặp, thời điểm sát hạn và yêu cầu bị từ chối.

Các kho dữ liệu và dịch vụ ngoài được giả lập. Bộ này không xác minh giao dịch PostgreSQL, kết nối liên dịch vụ, xác thực gRPC, chuyển phát thông báo thực tế hoặc hành vi của thiết bị.
