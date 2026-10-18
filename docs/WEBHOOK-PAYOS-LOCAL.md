# Webhook PayOS khi chạy local

Webhook đã được đăng ký với tài khoản PayOS của Hiệp hội Doanh nghiệp Hòa Bình.

URL đang dùng:

```text
https://creek-vocabulary-alan-sri.trycloudflare.com/billing-payment/api/billing/payos/webhook
```

- Tunnel chỉ chuyển tiếp POST đúng đường dẫn này. Trang Web, Swagger và API quản trị không được công khai.
- Cần giữ Gateway, Billing, bộ chuyển tiếp và cloudflared đang chạy; máy phải có Internet.
- URL đã lưu trong user-secrets của Billing: `PayOS:WebhookUrl`. Khóa PayOS không nằm trong file hướng dẫn.
- Đây là tunnel tạm. Khi tạo tunnel mới, URL có thể thay đổi và phải đăng ký lại với PayOS. VPS triển khai thật cần URL HTTPS cố định.

## Để Business thanh toán

AA mở **Gói & thanh toán → Tài khoản nhận tiền**, lưu đủ khóa PayOS và bấm **Bật nhận thanh toán**. Đăng ký webhook không tự bật nhận tiền.

## Tắt tunnel

Chạy PowerShell từ thư mục gốc BE:

```powershell
$webhookState = Get-Content deploy/local-dev/.artifacts/payos-webhook/processes.json -Raw | ConvertFrom-Json
foreach ($webhookPid in @($webhookState.relayPid, $webhookState.tunnelPid)) {
    $webhookProcess = Get-CimInstance Win32_Process -Filter "ProcessId = $webhookPid" -ErrorAction SilentlyContinue
    if ($webhookProcess -and ($webhookProcess.CommandLine -match 'payos_webhook_proxy\.py' -or
        $webhookProcess.ExecutablePath -like '*\payos-webhook\cloudflared.exe')) {
        Stop-Process -Id $webhookProcess.ProcessId
    }
}
```

Sau khi tắt, PayOS không gọi được webhook local. Không thử thanh toán khi tunnel hoặc Billing đang dừng.

## File liên quan

- Bộ chuyển tiếp: `deploy/local-dev/payos_webhook_proxy.py`.
- URL, PID, công cụ và log local: `deploy/local-dev/.artifacts/payos-webhook/` (đã được Git bỏ qua).
- Script cấu hình khi có tên miền: `deploy/local-dev/Configure-PayOsCallbacks.ps1`.
