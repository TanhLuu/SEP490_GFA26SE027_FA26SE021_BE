# Ranh giới transaction khi thao tác PayOS

Query/cancel/create PayOS chạy ngoài transaction DB tài chính. Áp dụng cho hủy phí sự kiện,
hủy nghĩa vụ mua gói, SA/AA hủy hóa đơn, tạo checkout và đối chiếu các lần thanh toán khác
khi một checkout được provider xác nhận đóng.

- Trước I/O, kiểm quyền và nguồn nghĩa vụ; giữ danh tính bất biến của các checkout và version hóa đơn.
- Sau I/O, transaction ngắn lấy lại khóa invoice theo cùng thứ tự, xóa tracking cũ rồi đọc lại DB.
  Chỉ áp bằng chứng khi invoice/checkout/merchant/order/amount còn khớp. Có checkout mới thì
  yêu cầu đối chiếu lại; có tiền hoặc PAID thì không VOID đè. Hủy batch không báo thành công từng phần.
- HTTP timeout không chứng minh provider đã hủy/tạo xong. Retry đọc lại provider bằng order code cũ.
  CREATED hiện có là reservation bền vững; không thêm trạng thái hóa đơn hay bảng tiến trình mới.
- Provider có thể đã xử lý trước khi DB bị lỗi hoặc service dừng. Không thể rollback phía PayOS
  bằng rollback PostgreSQL. Lượt gọi lại xác minh lại và hoàn tất an toàn; lịch sử/outbox ghi cùng DB transaction.
- Hủy phí sự kiện vẫn query cả attempt đã FAILED/CANCELLED cục bộ. Mọi kết quả phải đúng merchant,
  mã đơn, số tiền; status cục bộ không thay cho bằng chứng từ provider.
- Lời gọi tạo checkout đến muộn không ghi đè SUCCEEDED/PAID đã được webhook xử lý. Không cấp
  checkout URL cho hóa đơn đã đóng hoặc đã nhận tiền. Chuyển tiền đến muộn sau khi nghĩa vụ đã đóng
  giữ thông tin provider để đối soát theo quy tắc hiện có, không tự mở lại nghĩa vụ đã hủy.
- Lỗi transaction xóa tracked changes để lần save audit/retry sau đó trong cùng scope không ghi dở dữ liệu.

Không thay enum, payload API, migration hoặc cách mã hóa merchant credentials. Giữ idempotency,
khóa dùng chung với webhook/worker, kiểm merchant và quy tắc chỉ service nguồn xử lý nghĩa vụ của nó.
