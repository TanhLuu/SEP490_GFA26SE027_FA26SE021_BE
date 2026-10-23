# Kiểm thử BizConnect

**Phạm vi mới nhất 23/10:** trước khi làm lại ba mẫu, đã đọc lại mẫu và đơn đăng ký, lập [khung thiết kế 202 ca / 24 nhóm](../../plans/report5-tc-scope-20261023.md). Khung mới phải ánh xạ đầy đủ vào source BE sau tối giản; hiện vẫn ở bước thiết kế, chưa sửa/xóa bộ test nguồn và chưa thực thi v2. Bộ 36 ca ở dưới là smoke v1, không phải tổng số test BE.

Ba mẫu Report 5 **chỉ lấy test Backend**, bắt đầu từ [bộ 36 ca đại diện](report5/README.md). Danh sách này dùng lại test thật và ghi riêng các ca cần kiểm tra trên môi trường chạy thật. Web/mobile giữ kiểm tra gọn các luồng chính khi thay đổi, không lấy số test giao diện để điền báo cáo BE.

| Mục đích | Nơi xem |
|---|---|
| Điền mẫu Unit Test | `report5/catalog.py`: UT-01 đến UT-20 |
| Điền mẫu Test Report | `report5/catalog.py`: IT-01 đến IT-08, ST-01 đến ST-08 |
| Viết Test Documentation | Kết quả và phạm vi thực tế do `report5/run.py` xuất |
| Xem đợt rà soát, gộp test trong cả ba repo | [Biên bản tối giản](TEST-SIMPLIFICATION.md) |
| Xem bộ test giao diện đã rút gọn theo yêu cầu mới nhất | [Phạm vi Web/mobile](FE-TEST-REDUCTION.md) |
| Chạy toàn bộ test hiện có | Các project `services/*/tests`, `gateway/tests`, Web `tests`/`src`, mobile `test`; giữ các job CI hiện có |

Chạy bộ đại diện từ repo BE:

```powershell
services/ai-service/.venv/Scripts/python.exe tests/report5/run.py
```

Số ca được chọn cho báo cáo không phải tổng số test của hệ thống. Không cộng từng assertion hoặc từng giá trị trong bảng dữ liệu thành một ca báo cáo riêng.

Web/mobile hiện giữ **60/50 ca smoke đại diện**, tổng 110 ca FE; không phải bộ hồi quy chi tiết cho mọi chức năng. Đã giảm trực tiếp trong source và dọn fixture không dùng. Kiểm tra khi có thay đổi tập trung vào đăng nhập/phiên và điều hướng đúng quyền, dữ liệu gửi/nhận API, thao tác thanh toán không gửi trùng, và ngữ cảnh hiệp hội trong chat. Mobile cần kiểm tra thêm luồng Business và chức năng thiết bị có thay đổi. Không tạo thêm ca cho từng lớp CSS, màu trang trí, snapshot lặp lại hay toàn bộ quy tắc nghiệp vụ đã kiểm chứng ở BE. Không đổi CI, không dùng bộ lọc hoặc `skip` để giảm số test. Phạm vi hồi quy FE sau rút gọn hẹp hơn trước; các ca được bỏ không còn được xác minh tự động ở FE.

Test tích hợp PostgreSQL, Redis, broker và test tải cần môi trường biệt lập đúng cấu hình. Thiếu môi trường là **chưa xác minh**, không phải Đạt. Không chạy fixture reset dữ liệu vào DB ứng dụng.
