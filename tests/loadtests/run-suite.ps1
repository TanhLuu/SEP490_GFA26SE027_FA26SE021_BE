# Script chạy bộ kiểm thử k6 và đẩy dữ liệu lên Grafana qua Prometheus Remote Write
param(
    [string]$TestNumber = "0"
)

# Cấu hình k6 xuất đầy đủ các chỉ số Trend metrics (p90, p95, p99, avg, min, max) vào Prometheus
$env:K6_PROMETHEUS_RW_TREND_STATS = "p(90),p(95),p(99),avg,min,med,max"
$PROMETHEUS_ENDPOINT = "http://localhost:9090/api/v1/write"

# Tìm lệnh k6 trên hệ thống
$k6Cmd = if (Get-Command k6 -ErrorAction SilentlyContinue) { "k6" } elseif (Test-Path "C:\Program Files\k6\k6.exe") { "C:\Program Files\k6\k6.exe" } else { "k6" }

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   BIZCONNECT LOAD TESTING SUITE (k6 + Prometheus + Grafana)" -ForegroundColor Yellow
Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "1. Smoke Test (Kiểm tra nhanh kết nối 3 VUs - 15s)"
Write-Host "2. Spike Test: Quét mã QR Check-in Sự kiện (120 VUs - 35s)"
Write-Host "3. Load Test: Tra cứu danh bạ & Nhu cầu B2B (60 VUs - 40s)"
Write-Host "4. Cache Test: Đọc bản tin & Thông báo Redis (100 VUs - 40s)"
Write-Host "5. Stress Test: Trợ lý AI Knowledge Assistant (20 VUs - 40s)"
Write-Host "6. Multi-Scenario Mix: Chạy kết hợp các luồng (1m20s)"
Write-Host "7. [KHUYÊN DÙNG] MASTER ALL-IN-ONE: Chạy cả 6 bài chung 1 Task duy nhất (~4 phút)" -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Cyan

if ($TestNumber -eq "0") {
    $choice = Read-Host "Chọn kịch bản muốn chạy (1-7)"
} else {
    $choice = $TestNumber
}

$file = switch ($choice) {
    "1" { "01-smoke-test.js" }
    "2" { "02-event-qr-spike.js" }
    "3" { "03-b2b-directory-load.js" }
    "4" { "04-community-feed-cache.js" }
    "5" { "05-ai-rag-stress.js" }
    "6" { "06-full-system-soak.js" }
    "7" { "all-in-one-suite.js" }
    Default { "all-in-one-suite.js" }
}

Write-Host "`n[STARTING] Chạy kịch bản: $file" -ForegroundColor Green
Write-Host "[EXPORT] Đang truyền metrics vào Prometheus: $PROMETHEUS_ENDPOINT" -ForegroundColor DarkGray
Write-Host "[METRICS] Đã bật đầy đủ p90, p95, p99, avg, max" -ForegroundColor Cyan
Write-Host "[MONITOR] Mở trình duyệt xem đồ thị trực tiếp tại: http://localhost:3000`n" -ForegroundColor Yellow

& $k6Cmd run `
    --insecure-skip-tls-verify `
    -o "experimental-prometheus-rw=$PROMETHEUS_ENDPOINT" `
    $file

Write-Host "`n[COMPLETED] Đợt kiểm thử đã hoàn tất! Xem đồ thị kết quả trên Grafana Dashboard." -ForegroundColor Green
