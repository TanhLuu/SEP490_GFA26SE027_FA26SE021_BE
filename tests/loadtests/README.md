# Kiểm thử tải BizConnect

Bộ test dùng API thật và chỉ coi HTTP 200 kèm nội dung đúng hợp đồng là thành công.
Các số liệu cũ 401/404 không phải kết quả hiệu năng nghiệp vụ.

| Bài | File | Nội dung | Chế độ `load` |
|---|---|---|---|
| 1 | `01-smoke-test.js` | Gateway `/health` trả 200 Healthy | 3 VUs trong 15 giây |
| 2 | `02-community-feed-cache.js` | API bài viết công khai của một hiệp hội | Tự tăng tới 100 VUs, khoảng 1 phút 45 giây |
| 3 | `03-extreme-stress-1000-vus.js` | Tải đọc trang chủ + bài viết, tùy chọn thêm danh bạ B2B | `LOADTEST_VUS` VUs (1–1.000), khoảng 55 giây |

Chế độ `verify` chạy mỗi bài vài giây với 1–2 VUs, an toàn khi hệ thống đang có người dùng.
Không có lựa chọn mặc định âm thầm chạy 1.000 VUs khi nhập sai.

## Chạy tất cả trên VPS bằng một lệnh

Tại thư mục gốc BE trên VPS (chế độ server). Hiệp hội mặc định là `hoabinh`; muốn test hiệp hội khác thì
truyền tên miền con của nó làm tham số đầu (ví dụ `run-all.sh tanbinh full`) hoặc đặt `LOADTEST_TENANT`:

```bash
bash tests/loadtests/run-all.sh                    # bản nhỏ: bài 1, 2, 3 mỗi bài vài giây
bash tests/loadtests/run-all.sh full               # đo chịu tải trọn gói, khoảng 7 phút
```

`full` chạy liền một mạch (khoảng 10 phút):

1. Bài 1 và bài 2 ở tải thật.
2. Bài 3 **stress**: mỗi VU nghỉ 0,1–0,35 giây giữa các request (bấm liên tục), lần lượt 100 → 300 → 500 → 1.000 VUs. Cho thấy giới hạn cực đại của máy.
3. Bài 3 **người dùng thật**: mỗi VU nghỉ 1–3 giây giữa các thao tác, lần lượt 250 → 500 → 1.000 VUs. Đây là con số "bao nhiêu người dùng đồng thời".

Mỗi chuỗi dừng ở mức đầu tiên không đạt (chuỗi sau vẫn chạy); cả lần chạy dừng khi RAM trống còn dưới 700 MB.
Giữa mỗi bước script chụp CPU/RAM của các container **lúc đang chịu tải**, cuối cùng in một bảng
(thời gian nghỉ, VUs, số request, req/s, p95, p99, % lỗi, RAM trống) kèm mức cao nhất đạt của từng chuỗi.
Tùy chỉnh: `LOADTEST_STEPS="100 200 300"` (stress), `LOADTEST_USER_STEPS="500 1000"` và
`LOADTEST_USER_THINK=2-5` (người dùng thật), `LOADTEST_MIN_FREE_MB=1000`.
k6 chạy cùng máy với hệ thống, nên chạy lúc không có người dùng; nhấn Ctrl+C để dừng bất cứ lúc nào.

Chạy từng phần khi cần: `bash tests/loadtests/run-all.sh load` (bài 3 dùng 20 VUs), hoặc
`LOADTEST_TESTS=3 LOADTEST_VUS=500 LOADTEST_THINK=1-3 bash tests/loadtests/run-all.sh load` cho riêng một bài.

Script tự lấy slot gateway đang phục vụ (header Traefik), đổi tên miền con thành tenant GUID, tải image k6 (giới hạn 10 phút) và trả mã khác 0 nếu có bước không đạt. `BIZCONNECT_DOMAIN` và `BIZCONNECT_HTTP_PORT` được đọc theo đúng thứ tự của Compose (`.env` trước, rồi `deploy/server.conf`).

## Chạy nhanh bằng Compose

Compose chính của BE đã có Prometheus, Grafana và dashboard k6. Tại thư mục gốc BE,
chạy job k6 bằng Docker (dùng được trên Ubuntu, không cần cài k6 trên host):

```bash
docker compose run --rm k6
docker compose run --rm -e TEST_NUMBER=3 -e TEST_PROFILE=verify -e TENANT_ID=GUID_HIEP_HOI_THAT k6
```

Job mặc định kiểm tra Gateway với 1 VU trong 5 giây. `up` bình thường không chạy
load test; summary được lưu trong `tests/loadtests/results`. Ở chế độ server, đặt
`-e BASE_URL=http://gateway-blue:8080` hoặc `gateway-green` theo slot đang phục vụ
(`run-all.sh` tự làm việc này).
Xem [hướng dẫn Compose](../../deploy/README.md) để lấy mật khẩu Grafana và cấu hình VPS.

Nếu backend chạy native, có thể dùng Compose trong thư mục này để chạy riêng bộ
giám sát. Chỉ chạy một bộ giám sát trên các cổng 9090/3000. Runner PowerShell dưới
đây yêu cầu cài k6 trên host; đặt `BASE_URL=http://localhost:5001` nếu gọi vào
Gateway của Compose chính.

```powershell
$env:TENANT_ID = "GUID_HIEP_HOI_THAT"
.\run-suite.ps1 -TestNumber 3 -Verify
```

Nếu PowerShell chặn script, dùng chính sách chỉ áp dụng cho tiến trình chạy lệnh:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\run-suite.ps1 -TestNumber 3 -Verify
```

`-Verify` chạy 2 VUs trong 5 giây (health: 1 VU). Sau khi kiểm tra nhỏ thành công:

```powershell
$env:LOADTEST_VUS = "100"
.\run-suite.ps1 -TestNumber 3
```

Bài 3 đọc API công khai của landing và articles, giữ đỉnh 20 giây, tổng các giai đoạn 55 giây.
Không đặt `LOADTEST_VUS` thì bài 3 chạy 1.000 VUs. Đây không phải 1.000 tài khoản,
không đo ghi dữ liệu, không đo AI hay chứng minh hiệu quả Redis.
URL backend mặc định `https://localhost:5000`, đổi bằng `BASE_URL`.
Remote Write mặc định `http://localhost:9090/api/v1/write`, đổi bằng `PROMETHEUS_RW`.

## Thêm danh bạ B2B vào bài 3 (tùy chọn)

Đặt `INCLUDE_B2B=1` cùng `ACCESS_TOKEN` đang còn hạn, hoặc `LOADTEST_EMAIL` và
`LOADTEST_PASSWORD` của một doanh nghiệp đang là hội viên của hiệp hội được test.
Script đăng nhập **một lần trong setup**, không đăng nhập theo request. Không ghi token/mật khẩu vào Git.

```bash
read -r -p 'Email doanh nghiệp hội viên: ' LOADTEST_EMAIL
read -r -s -p 'Mật khẩu: ' LOADTEST_PASSWORD; echo
export INCLUDE_B2B=1 LOADTEST_EMAIL LOADTEST_PASSWORD
bash tests/loadtests/run-all.sh verify
unset INCLUDE_B2B LOADTEST_EMAIL LOADTEST_PASSWORD
```

B2B dùng chung một danh tính doanh nghiệp: không được gọi là mô phỏng nhiều tài khoản khác nhau.
401/403/404 ở setup làm dừng bài test trước khi phát tải; không tự bỏ qua B2B khi tài khoản thiếu quyền.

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
Bao phủ luồng đọc hợp lệ, HTTP 401/404, body sai, lỗi kết nối, lỗi phát sinh sau preflight
và thiếu credentials B2B.
Các file trong `.local/regression` chỉ là bằng chứng kiểm tra hợp đồng, không phải benchmark.
