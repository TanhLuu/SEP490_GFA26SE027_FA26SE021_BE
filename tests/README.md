# Kiểm thử BizConnect BE

Cả Unit và Integration cùng nằm trong repo BE, nhánh `feature/capstone-completion`.

| Bộ test hiện tại | .NET | Python AI | Tổng |
|---|---:|---:|---:|
| Unit | 1392 | 57 | 1449 |
| Integration | 43 | 3 | 46 |

Đây là số ca hiện có; kết quả chạy không tự chứng minh đã bao phủ toàn bộ nghiệp vụ. Bộ Unit được viết lại cho Report 5: 172 function của `Phan_Tich_Nghiep_Vu.xlsx`, mỗi function đủ tối thiểu 100 ca/KLOC. Mỗi ca gắn `[UnitCase]` (C#, `tests/shared/UnitCase.cs`) hoặc `@unit_case` (Python, `services/ai-service/tests/report5.py`); repository, đồng hồ và dịch vụ ngoài đều là fake trong bộ nhớ, không dùng DB. Project Integration chỉ chứa test Integration.


## Chạy chung hoặc riêng

Cần .NET 8 runtime/SDK phù hợp, Python 3.12 có dependencies AI + `pytest`, `pytest-asyncio`. Integration cần Docker đang chạy.

Từ gốc repo BE trên Windows:

```powershell
# Unit trước; chỉ chạy tiếp Integration khi Unit thành công.
powershell -NoProfile -ExecutionPolicy Bypass -File tests/run-tests.ps1 -Suite All

# Chạy riêng khi cần.
powershell -NoProfile -ExecutionPolicy Bypass -File tests/run-tests.ps1 -Suite Unit
powershell -NoProfile -ExecutionPolicy Bypass -File tests/run-tests.ps1 -Suite Integration
```

Runner tự tìm Python trong `services/ai-service/.venv`. Có thể truyền `-Python <đường-dẫn-python>`, `-Docker <đường-dẫn-docker>`, `-Configuration Debug|Release` và `-ResultsDirectory <thư-mục>`. Mặc định chạy Release và lưu log/TRX/JUnit/summary vào `.artifacts/tests/<lượt-chạy>/unit` và `integration`.

Unit không cần database ngoài. Integration tạo PostgreSQL18/pgvector tạm trong container riêng, chạy migration hiện có trong DB kiểm thử, rồi dọn đúng tài nguyên do runner tạo. Không dùng DB chương trình và không gọi PayOS/FCM/SMTP/model thương mại. Chi tiết: [bộ Integration](report5-integration/README.md).

Hai solution tiện mở/chạy test .NET:

- `tests/BizConnect.UnitTests.sln`: chỉ 8 project Unit .NET.
- `tests/BizConnect.IntegrationTests.sln`: 8 project Integration .NET + Gateway.

AI được chọn rõ từng đường dẫn: `tests/test_report5_units.py` cho Unit; `tests/integration` cho Integration. Không dùng `pytest tests` để suy đó là một bộ Unit riêng.

## CI/CD

Workflow `backend-ci.yml` build các solution và chạy riêng 1392 Unit .NET. Job tiếp theo cài dependencies AI và test đã chốt trong `requirements-python.txt`, chạy 57 Unit AI, rồi gọi runner cho 46 Integration với PostgreSQL tạm. Job image của workflow này phụ thuộc cả bước validate và Integration. Các workflow service chọn project Unit cụ thể để không vô tình chạy Integration khi chưa có DB fixture.

Trên Linux runner dùng `pwsh -File tests/run-tests.ps1 ...` và Python của môi trường AI đã cài. Log TRX/XML được lưu thành artifact của GitHub Actions; kết quả remote cần xem ở từng lượt chạy sau khi push.

Kế hoạch Integration đã rà 195 dòng thành 122 kịch bản nằm ở [bảng đối chiếu](report5-integration/audit-195.md). Bộ 46 test hiện có chưa hoàn thành toàn bộ kế hoạch đó. Báo cáo `KET-QUA.md` trong thư mục Integration ghi nhận lượt kiểm tra trước khi ghép; kết quả mới phải lấy từ lượt chạy trên nhánh chung.

Thư mục `load/` giữ các kịch bản tải hiện có, không nằm trong lệnh Unit/Integration trên.
