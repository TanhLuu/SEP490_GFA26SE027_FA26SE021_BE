# Kiểm thử tải BizConnect

Bộ test dùng API thật và chỉ coi HTTP 200 kèm nội dung đúng hợp đồng là thành công.
Các số liệu cũ 401/404 không phải kết quả hiệu năng nghiệp vụ.

## Chạy tất cả trên VPS bằng một lệnh

Tại thư mục gốc BE trên VPS (chế độ server), truyền tên miền con của một hiệp hội có thật:

```bash
bash tests/loadtests/run-all.sh tanbinh            # bản nhỏ: mỗi bài vài giây, an toàn khi đang có người dùng
bash tests/loadtests/run-all.sh tanbinh load       # tải thật: bài 8 dùng 20 VUs, bài 4 tự tăng tới 100 VUs
LOADTEST_VUS=50 bash tests/loadtests/run-all.sh tanbinh load   # tăng tải bài 8
```

Script tự lấy slot gateway đang phục vụ, đổi tên miền con thành tenant GUID, tải image k6 (giới hạn 10 phút), chạy bài 1, 4, 8 rồi in bảng tổng kết. Bài 3 chỉ chạy khi đã `export ACCESS_TOKEN`, hoặc `LOADTEST_EMAIL` cùng `LOADTEST_PASSWORD`. Bài 2 ghi check-in thật nên không chạy trong lệnh này. Bài 5, 6, 7 đã bị chặn trong code. Lệnh trả mã khác 0 nếu có bài không đạt.

## Chạy nhanh

Compose chính của BE đã có Prometheus, Grafana và dashboard k6. Tại thư mục gốc BE,
chạy job k6 bằng Docker (dùng được trên Ubuntu, không cần cài k6 trên host):

```bash
docker compose up -d --build
docker compose run --rm k6
docker compose run --rm -e TEST_NUMBER=8 -e TEST_PROFILE=verify -e TENANT_ID=GUID_HIEP_HOI_THAT k6
```

Job mặc định kiểm tra Gateway với 1 VU trong 5 giây. `up` bình thường không chạy
load test; summary được lưu trong `tests/loadtests/results`. Trong container,
Gateway là `http://gateway:8080`, Prometheus là `http://prometheus:9090`.
Xem [hướng dẫn Compose](../../deploy/README.md) để lấy mật khẩu Grafana và cấu hình VPS.

Nếu backend chạy native, có thể dùng Compose trong thư mục này để chạy riêng bộ
giám sát. Chỉ chạy một bộ giám sát trên các cổng 9090/3000. Runner PowerShell dưới
đây vẫn yêu cầu cài k6 trên host; đặt `BASE_URL=http://localhost:5001` nếu gọi vào
Gateway của Compose chính.

```powershell
$env:TENANT_ID = "GUID_HIEP_HOI_THAT"
.\run-suite.ps1 -TestNumber 8 -Verify
```

Nếu PowerShell chặn script, dùng chính sách chỉ áp dụng cho tiến trình chạy lệnh:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\run-suite.ps1 -TestNumber 8 -Verify
```

`-Verify` chạy 2 VUs trong 5 giây (health: 1 VU). Sau khi kiểm tra nhỏ thành công:

```powershell
.\run-suite.ps1 -TestNumber 8
```

Bài số 8 mặc định tăng lên **1.000 VUs đọc API công khai** của landing và articles;
giữ đỉnh 20 giây, tổng các giai đoạn 55 giây. Đây không phải 1.000 tài khoản,
không đo ghi check-in, không đo AI hay chứng minh hiệu quả Redis.
Đổi tải bằng `$env:LOADTEST_VUS = "100"`.
URL backend mặc định `https://localhost:5000`, đổi bằng `BASE_URL`.
Remote Write mặc định `http://localhost:9090/api/v1/write`, đổi bằng `PROMETHEUS_RW`.

## Các lựa chọn

| Menu | Nội dung | Điều kiện |
|---|---|---|
| 1 | Gateway /health trả 200 Healthy | Backend đang chạy |
| 2 | Ghi check-in mới, một lần cho mỗi VU | Fixture người tham dự riêng biệt |
| 3 | Danh bạ B2B | Tenant và tài khoản doanh nghiệp có hội viên đủ điều kiện |
| 4 | API bài viết công khai | Tenant thật |
| 8 | Tải đọc landing/articles, tùy chọn B2B | Tenant thật |
| 5, 6, 7 | Kịch bản AI/mixed cũ | Đã chặn để tránh phát sinh kết quả sai |

Các file 05, 06 và all-in-one được giữ làm tham chiếu, có chặn thực thi.
Chưa được dùng để kết luận SLA; cần thiết kế lại theo hợp đồng AI và dữ liệu nghiệp vụ riêng.
Không có lựa chọn mặc định âm thầm chạy 1.000 VUs khi nhập sai.

## Xác thực B2B

Truyền `ACCESS_TOKEN` đang còn hạn, hoặc dùng `LOADTEST_EMAIL` và `LOADTEST_PASSWORD`
qua môi trường; script đăng nhập **một lần trong setup**, không đăng nhập theo request.
Tài khoản MFA cần token đã hoàn tất MFA. Không ghi token/mật khẩu vào Git.

```powershell
# Nhập ACCESS_TOKEN qua môi trường riêng của bạn.
$env:INCLUDE_B2B = "1"
.\run-suite.ps1 -TestNumber 8 -Verify
```

Bài 3 luôn kiểm tra B2B. Bài 8 chỉ bật B2B khi `INCLUDE_B2B=1`.
B2B dùng chung một danh tính doanh nghiệp: không được gọi là mô phỏng nhiều tài khoản khác nhau.
401/403/404 ở setup làm dừng bài test trước khi phát tải.
Không tự bỏ qua B2B khi tài khoản thiếu quyền.

## Check-in QR đúng nghiệp vụ

Sao chép `fixture.example.json` vào `.local/fixture.json` (đã gitignore), thay toàn bộ dữ liệu mẫu:

- Tenant và sự kiện test có thật, đang cho phép check-in.
- `staffToken` có quyền lấy venue QR.
- `participants`: mỗi phần tử là access token của **một tài khoản khác nhau**, đã đăng ký CONFIRMED và chưa check-in sự kiện.
- Số tài khoản phải ít nhất bằng LOADTEST_VUS. Không nhân bản một token để đủ số lượng.
- Token phải còn hạn trong toàn bộ preflight và test.

```powershell
$env:LOADTEST_FIXTURE = (Resolve-Path .local/fixture.json).Path
$env:LOADTEST_VUS = "2"
.\run-suite.ps1 -TestNumber 2 -Verify
```

Bài 2 là một đợt spike: mỗi VU thực hiện **một lần check-in mới** bằng
`POST /community-event/api/tenants/{tenantId}/events/{eventId}/check-in/venue`,
body `{ "code": "..." }`. Mã QR được lấy ngay trước POST để tránh dùng mã hết hạn.
Preflight chỉ đọc registration, attendance và QR; không tiêu thụ lượt check-in đầu tiên.
Test yêu cầu `accepted=true`, `duplicate=false`, thời điểm hợp lệ và đủ số check-in mới.
Chạy lại cần người đăng ký/sự kiện test mới; không tự xóa attendance hoặc reset DB.

## Kết quả và Grafana

Mỗi lần chạy có testid riêng và file `results/<testid>.summary.json`.
File chứa raw metrics, thresholds, business_success và đánh giá dựa trên dữ liệu đó;
không sửa tay bảng tổng kết để tạo số liệu mới. Không cho ghi đè kết quả cùng testid.
Lệnh trả mã lỗi của k6; setup thất bại, thiếu dữ liệu hoặc trượt ngưỡng không được báo pass.

[Dashboard](http://localhost:3000/d/bizconnect-k6-performance):
chọn testid và khoảng thời gian bao phủ lần chạy. Dashboard tự làm mới mỗi 5 giây.
Bảng status luôn hiển thị cả setup/control để chẩn đoán.
Các biểu đồ latency/thông lượng nghiệp vụ lọc `phase=workload`.
Chỉ số business_success kiểm tra schema/kết quả; HTTP 200 nhưng body sai vẫn thất bại.
Raw summary k6 là nguồn để lấy p95/p99 toàn đợt; trung bình các percentile theo time-series
trên Grafana không tương đương percentile toàn bộ request.

Dữ liệu Prometheus chỉ là các snapshot xuất theo chu kỳ. Dùng raw summary cho tổng cuối cùng.
Không coi số 0 ở panel lỗi hoặc không có dữ liệu là bằng chứng nghiệp vụ thành công.

## Kiểm tra hồi quy

```powershell
node .\verify-workloads.cjs
```

Các test chạy trên HTTP stub cục bộ, không đẩy số liệu giả lên Prometheus.
Bao phủ HTTP 401/404, body sai, lỗi kết nối, lỗi phát sinh sau preflight,
thiếu credentials, thiếu fixture, check-in mới, check-in trùng, registration lặp và QR hết hạn.
Các file trong `.local/regression` chỉ là bằng chứng kiểm tra hợp đồng, không phải benchmark.
