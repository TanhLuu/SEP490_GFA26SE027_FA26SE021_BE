# Bộ test Report 5 (66 ca)

Từ 27/10/2026, toàn bộ test tự động của dự án chỉ còn các test phục vụ 66 ca Report 5. Các test không thuộc 66 ca đã bị xóa khỏi BE, Web và Mobile.

| Nhóm | Số ca | Cách thực hiện |
|---|---:|---|
| Tính năng (15 × 3) | 45 | Tự động (xUnit) |
| Chuyển trạng thái | 12 | 11 tự động; TC-ST-12 tự động phần chốt cử tri, phần công bố làm tay |
| Phi chức năng | 4 | 3 tự động; TC-NFR-01 đo bằng k6 (`tests/load`) |
| E2E | 5 | Làm tay trên môi trường local; có test tự động cho từng đoạn |

`catalog.py` là danh sách duy nhất: mỗi ca ghi tên, tiền điều kiện, các bước, kết quả mong đợi, người sở hữu và các test xUnit tương ứng. Bảng đầy đủ cho báo cáo nằm ở `plans/report5-66-test-cases.md` (thư mục cha của repo); sửa ca thì sửa cả hai nơi.

## Chạy

Cần Docker đang chạy (Company và Billing tự tạo container `pgvector/pgvector:pg18` rồi tự dọn) và PostgreSQL local cho các biến sau:

| Biến | Giá trị |
|---|---|
| `B2B_POSTGRES_TEST_ADMIN` | Tài khoản có quyền CREATEDB; fixture tự tạo và xóa DB riêng |
| `COMMUNITYEVENT_POSTGRES_TEST_CONNECTION` | DB trống tên `communityevent_test_<32 hex>`, tạo mới cho mỗi lượt |
| `ConnectionStrings__DefaultConnection` | DB `platform_tenant_db_test`; mỗi test dùng schema ngẫu nhiên rồi xóa |

Thiếu biến thì test PostgreSQL tương ứng bị Skip, và runner ghi **Không đạt** (Skip không bao giờ được tính là đạt).

```powershell
.\tests\report5\Run-Report5.ps1            # chạy cả 66 ca
.\tests\report5\Run-Report5.ps1 -List      # chỉ kiểm tra catalog
.\tests\report5\Run-Report5.ps1 -Group 'Tính năng'
```

Mỗi test chỉ chạy một lần dù nhiều ca dùng chung. Một ca đạt khi mọi test của nó đạt (với Theory là mọi bộ dữ liệu). Ca làm tay luôn ở trạng thái **Chưa chạy**, kèm số test tự động hỗ trợ đã đạt.

Mỗi lượt tạo thư mục mới trong `.artifacts/report5/`:
- `Test-Cases.csv`: 8 cột của bảng Report 5, thêm kết quả và thời điểm chạy.
- `ket-qua.md`: bảng kết quả ngắn.
- `results.json`: kết quả có cấu trúc.

Log thô (`runner.private.log`) chỉ dùng để chẩn đoán, không đưa vào báo cáo.
