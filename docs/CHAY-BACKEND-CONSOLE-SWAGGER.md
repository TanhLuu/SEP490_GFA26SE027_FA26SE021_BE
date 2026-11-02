# Chạy toàn bộ Backend: 9 service + Gateway

Dùng **Windows PowerShell**, không cần mở IDE. Máy mới clone cần hoàn thành [cấu hình lần đầu](CAU-HINH-BACKEND-LAN-DAU.md) trước: .NET 8, PostgreSQL, user-secrets, migration và Python 3.12 + `.venv` cho AI.

## 1. Chạy cả 10 ứng dụng

Mở PowerShell, dán toàn bộ đoạn dưới. Nhập đường dẫn thư mục Backend trên **máy mình**, không kèm dấu ngoặc kép.

```powershell
$repo = (Resolve-Path -LiteralPath (Read-Host 'Duong dan thu muc Backend')).Path
$runner = Join-Path $repo 'deploy/local-dev/Start-Service.ps1'
if (!(Test-Path -LiteralPath $runner)) { throw 'Chon sai thu muc Backend.' }

# 8 service .NET + Gateway = 9 console.
$services = @(
    'IAM', 'PlatformTenant', 'CompanyMembership', 'CommunityEvent',
    'B2BNetworking', 'BillingPayment', 'Notification', 'InsightsAudit', 'Gateway'
)
foreach ($service in $services) {
    Start-Process powershell.exe -WorkingDirectory $repo -ArgumentList @(
        '-NoExit', '-ExecutionPolicy', 'Bypass',
        '-File', ('"{0}"' -f $runner), '-Service', $service
    )
}

# AI = console thu 10.
$aiRunner = Join-Path $repo 'deploy/local-dev/Start-Ai.ps1'
Start-Process powershell.exe -WorkingDirectory $repo -ArgumentList @(
    '-NoExit', '-ExecutionPolicy', 'Bypass', '-File', ('"{0}"' -f $aiRunner)
)
```

Mỗi ứng dụng mở một console riêng để xem log. Đợi .NET hiện **`Now listening on...`**, AI hiện **`Application startup complete`**. Nếu báo lỗi màu đỏ, ứng dụng đó chưa chạy thành công.

## 2. Mở tất cả Swagger

Sau khi các ứng dụng đã chạy, dán đoạn này vào PowerShell:

```powershell
foreach ($port in @(5100, 5200, 5300, 5400, 5500, 5600, 5700, 5800)) {
    Start-Process "https://localhost:$port/swagger"
}
Start-Process 'http://localhost:5901/swagger'
Start-Process 'https://localhost:5000/health'
```

| Ứng dụng | HTTPS | HTTP |
|---|---:|---:|
| Gateway | 5000 | 5001 |
| IAM | 5100 | 5101 |
| Platform & Tenant | 5200 | 5201 |
| Company & Membership | 5300 | 5301 |
| Community & Event | 5400 | 5401 |
| B2B Networking | 5500 | 5501 |
| Billing & Payment | 5600 | 5601 |
| Notification | 5700 | 5701 |
| Insights & Audit | 5800 | 5801 |
| AI | — | 5901; gRPC 5900 khi bật |

Gateway không có Swagger riêng, chỉ mở `/health`.

## 3. Dừng / lỗi thường gặp

- **Dừng:** nhấn **Ctrl+C** trong từng console rồi đóng cửa sổ. Đóng Swagger không dừng service.
- **Trùng port:** dừng bản đang chạy trong IDE/console khác; không chạy đoạn lệnh trên hai lần.
- **Lỗi chứng chỉ:** chạy `dotnet dev-certs https --trust` rồi mở lại Swagger.
- **Thiếu RSA, cấu hình DB hoặc `.venv`:** hoàn thành hướng dẫn cấu hình lần đầu trên máy mình.

`Bypass` chỉ áp dụng cho console mới, không đổi policy lâu dài. Lệnh chạy trên không tự tạo DB, apply migration hay seed dữ liệu.

## AI local: chờ model sẵn sàng

`Start-Ai.ps1` bật `AI_LOCAL_MODEL_WARMUP_ENABLED` mặc định khi chạy local. AI đọc danh sách model đang được các gói còn hiệu lực sử dụng, chỉ nạp model chính cho Chat và Embedding trên Ollama loopback. Không nạp mọi model đang bật trong danh mục, không gọi phân tích hội viên, không trừ hạn mức hoặc sửa gói.

`/health` kiểm tra tiến trình. `/health/ready` trả 503 với `local_models=warming|unavailable` khi model chưa sẵn sàng; trả 200 khi DB và model đã sẵn sàng. Bước nạp model có ngân sách riêng 240 giây mỗi model, không dùng timeout suy luận 60 giây. Kiểm tra lại mỗi 15 giây; Ollama khởi động lại thì tự nạp lại. Các yêu cầu phân tích đã xác thực nhận `AI_BUSY` trong lúc chờ; worker Insights giữ cùng job và thử lại theo hàng đợi hiện có.

Warmup chạy một embedding kỹ thuật và một câu JSON kiểm tra rất nhỏ (tối đa 16 token đầu ra), không dùng dữ liệu hội viên. Chỉ có trọng số resident chưa đủ để báo sẵn sàng: cả hai probe phải trả kết quả hợp lệ. Kết quả probe có hiệu lực 300 giây, tự làm mới để phát hiện engine bị chậm sau thời gian máy nghỉ; dùng `keep_alive=-1` giữ model trong bộ nhớ. Không đổi model/context. `AI_LOCAL_OLLAMA_URL` mặc định `http://127.0.0.1:11434`; chỉ cho phép loopback HTTP trong Development. Có thể tắt qua `AI_LOCAL_MODEL_WARMUP_ENABLED=false`. Production và CI không bật tính năng local này mặc định.

Local Ollama mặc định nhận một yêu cầu thực thi tại một thời điểm (`AI_LOCAL_OLLAMA_MAX_CONCURRENCY=1`, khớp `OLLAMA_NUM_PARALLEL=1`). Đây là trần phần cứng theo endpoint, không sửa chính sách/gói đã bán và không giảm công suất endpoint khác. Yêu cầu chờ ở AI service trước khi bắt đầu timeout suy luận. Nếu đổi số luồng Ollama, cập nhật trần local tương ứng. Insights chờ 180 giây cho cả truy xuất dữ liệu, chờ slot và suy luận; timeout suy luận AI vẫn 60 giây ở cấu hình local hiện hành.
