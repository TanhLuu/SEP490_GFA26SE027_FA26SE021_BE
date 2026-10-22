# Kiểm thử BizConnect

Để làm ba mẫu Report 5, bắt đầu từ [bộ ca đại diện](report5/README.md). Danh sách này dùng lại test thật và ghi riêng các ca cần kiểm tra trên môi trường chạy thật.

| Mục đích | Nơi xem |
|---|---|
| Điền mẫu Unit Test | `report5/catalog.py`: UT-01 đến UT-20 |
| Điền mẫu Test Report | `report5/catalog.py`: IT-01 đến IT-22, ST-01 đến ST-08 |
| Viết Test Documentation | Kết quả và phạm vi thực tế do `report5/run.py` xuất |
| Xem đợt rà soát, gộp test trong cả ba repo | [Biên bản tối giản](TEST-SIMPLIFICATION.md) |
| Chạy hồi quy đầy đủ | Các project `services/*/tests`, `gateway/tests`, Web `tests`/`src`, mobile `test`; giữ các job CI hiện có |

Chạy bộ đại diện từ repo BE:

```powershell
services/ai-service/.venv/Scripts/python.exe tests/report5/run.py
```

Số ca được chọn cho báo cáo không phải tổng số test của hệ thống. Không cộng từng assertion hoặc từng giá trị trong bảng dữ liệu thành một ca báo cáo riêng.

Test tích hợp PostgreSQL, Redis, broker và test tải cần môi trường biệt lập đúng cấu hình. Thiếu môi trường là **chưa xác minh**, không phải Đạt. Không chạy fixture reset dữ liệu vào DB ứng dụng.
