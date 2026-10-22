# Kiểm thử BizConnect

Ba mẫu Report 5 **chỉ lấy test Backend**, bắt đầu từ [bộ 36 ca đại diện](report5/README.md). Danh sách này dùng lại test thật và ghi riêng các ca cần kiểm tra trên môi trường chạy thật. Web/mobile giữ kiểm tra gọn các luồng chính khi thay đổi, không lấy số test giao diện để điền báo cáo BE.

| Mục đích | Nơi xem |
|---|---|
| Điền mẫu Unit Test | `report5/catalog.py`: UT-01 đến UT-20 |
| Điền mẫu Test Report | `report5/catalog.py`: IT-01 đến IT-08, ST-01 đến ST-08 |
| Viết Test Documentation | Kết quả và phạm vi thực tế do `report5/run.py` xuất |
| Xem đợt rà soát, gộp test trong cả ba repo | [Biên bản tối giản](TEST-SIMPLIFICATION.md) |
| Chạy hồi quy đầy đủ | Các project `services/*/tests`, `gateway/tests`, Web `tests`/`src`, mobile `test`; giữ các job CI hiện có |

Chạy bộ đại diện từ repo BE:

```powershell
services/ai-service/.venv/Scripts/python.exe tests/report5/run.py
```

Số ca được chọn cho báo cáo không phải tổng số test của hệ thống. Không cộng từng assertion hoặc từng giá trị trong bảng dữ liệu thành một ca báo cáo riêng.

Với Web/mobile, kiểm tra khi có thay đổi chỉ tập trung vào đăng nhập/phiên và điều hướng đúng quyền, dữ liệu gửi/nhận API, các trạng thái tải/rỗng/lỗi, thao tác thanh toán không gửi trùng, và ngữ cảnh hiệp hội trong chat. Mobile cần kiểm tra thêm luồng Business trên màn hình nhỏ và khả năng dùng chức năng thiết bị có thay đổi. Không tạo thêm ca cho từng lớp CSS, màu trang trí, snapshot lặp lại hay toàn bộ quy tắc nghiệp vụ đã kiểm chứng ở BE. Các kiểm tra giao diện độc lập đang bảo vệ luồng thực tế vẫn giữ; không đổi CI hoặc xóa hàng loạt để giảm con số.

Test tích hợp PostgreSQL, Redis, broker và test tải cần môi trường biệt lập đúng cấu hình. Thiếu môi trường là **chưa xác minh**, không phải Đạt. Không chạy fixture reset dữ liệu vào DB ứng dụng.
