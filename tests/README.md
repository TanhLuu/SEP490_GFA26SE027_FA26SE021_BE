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

CI/CD tự động chạy riêng theo service trên **mọi nhánh**: mỗi workflow chỉ nhận push có thay đổi trong thư mục service của nó (`services/<service>/**`, hoặc `gateway/**`) và file workflow tương ứng. Ví dụ chỉ sửa Billing thì chỉ chạy `billing-payment-ci.yml`; sửa Billing và IAM thì chạy đúng hai workflow đó. Không có trigger pull request riêng để tránh chạy hai lần cho cùng commit push trong repo. Không tự chạy CI cho PR từ fork.

Mười workflow service gọi chung `service-ci.yml`, gồm đúng hai job:

1. **validate**: checkout, cài runtime và cache dependencies, build Release (.NET) hoặc kiểm tra dependencies/correctness (AI), chạy Unit rồi Integration của đúng service. Gateway không có Unit riêng và chạy Integration HTTP không cần PostgreSQL. Các service có DB dùng PostgreSQL/pgvector tạm, chỉ dọn container khi nhãn ownership khớp. Kết quả TRX/XML và log được upload kể cả khi test lỗi; thiếu kết quả hoặc không tìm thấy test sẽ làm runner Integration thất bại.
2. **image**: chỉ chạy sau validate thành công; build **linux/amd64**, đăng nhập GHCR bằng `GITHUB_TOKEN` và publish image. Không build ARM64/QEMU. Docker dùng cache và summary ghi các tag/digest đã publish.

Mỗi image có tag `branch-<tên-nhánh-đã-chuẩn-hóa>` và `sha-<commit-đầy-đủ>`; chỉ nhánh `main` có thêm `latest`. Ví dụ `feature/capstone-completion` tạo `branch-feature-capstone-completion`. Tiền tố `branch-` tách namespace tag nhánh khỏi `latest` và tag SHA. Push và chạy thủ công trên một nhánh đều publish sau khi test đạt. Push tag Git không kích hoạt các workflow này; không publish từ ref tag hoặc sự kiện PR. Publish GHCR chưa tự deploy lên server.

Workflow `backend-ci.yml` chỉ chạy thủ công bằng **Actions → Backend Validation → Run workflow**, để không tự build/test lại toàn bộ BE mỗi lần sửa một service. Workflow này build các solution và chạy Unit .NET, sau đó chạy AI Unit và toàn bộ Integration với PostgreSQL tạm. Workflow tổng không build/publish image trùng với các service. Khi cần publish một service thủ công, chọn workflow của service đó và nhánh cần dùng.

Thay đổi chỉ ở phần dùng chung như `building-blocks/**`, `contracts/**`, `tests/shared/**`, `tests/requirements-python.txt`, `Directory.Build.props`, `Directory.Build.targets`, `.dockerignore`, `service-ci.yml`, runner Integration hoặc hạ tầng deploy không tự kích hoạt các service. Khi sửa các phần này, chạy thủ công workflow service bị ảnh hưởng hoặc **Backend Validation** để kiểm tra toàn bộ. Full Integration vẫn là thủ công; Integration từng service chạy tự động trước publish.

Chạy Integration từng service tại local bằng runner:

```powershell
# .NET: không cần Python. Gateway còn không cần Docker.
powershell -NoProfile -ExecutionPolicy Bypass -File tests/report5-integration/run.ps1 -Service billing-payment
powershell -NoProfile -ExecutionPolicy Bypass -File tests/report5-integration/run.ps1 -Service gateway

# AI: cần Python 3.12 đã cài runtime AI và dependencies test.
powershell -NoProfile -ExecutionPolicy Bypass -File tests/report5-integration/run.ps1 -Service ai -Python services/ai-service/.venv/Scripts/python.exe
```

Tham số `-Service` nhận `iam`, `platform-tenant`, `company-membership`, `billing-payment`, `community-event`, `b2b-networking`, `notification`, `insights-audit`, `gateway`, `ai`; mặc định `All` giữ cách chạy toàn bộ trước đây. CI truyền `-NoBuild` sau khi build solution để tránh build/restore lại .NET. Local mặc định vẫn build/restore; chỉ dùng `-NoBuild` sau khi đã build đúng configuration. Trên Linux gọi cùng runner bằng `pwsh`; chỉ AI/All cần truyền Python của môi trường AI. Kết quả remote cần xem ở từng lượt GitHub Actions sau khi push.

Kế hoạch Integration đã rà 195 dòng thành 122 kịch bản nằm ở [bảng đối chiếu](report5-integration/audit-195.md). Bộ 46 test hiện có chưa hoàn thành toàn bộ kế hoạch đó. Báo cáo `KET-QUA.md` trong thư mục Integration ghi nhận lượt kiểm tra trước khi ghép; kết quả mới phải lấy từ lượt chạy trên nhánh chung.

Thư mục `load/` giữ các kịch bản tải hiện có, không nằm trong lệnh Unit/Integration trên.
