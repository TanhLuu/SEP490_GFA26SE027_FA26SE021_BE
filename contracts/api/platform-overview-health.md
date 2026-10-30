# Tình trạng hệ thống trên trang Tổng quan SA (G4)

API chỉ nhận phiên **SUPER_ADMIN** đã được IAM xác nhận. Web gọi qua Gateway `/platform-tenant`, không gọi Prometheus hay database trực tiếp. Phản hồi không cache trên trình duyệt.

## GET `/api/admin/platform/system-health`

```json
{
  "checkedAt": "2035-04-01T00:00:00Z",
  "p95ThresholdMilliseconds": 500,
  "errorRateThreshold": 0.05,
  "services": [{
    "service": "gateway", "reporting": true, "uptimeSeconds": 3660,
    "p95Milliseconds": 123.4, "errorRate": 0.01,
    "lastReportAt": "2035-04-01T00:00:00Z"
  }]
}
```

BE truy vấn Prometheus; danh sách service lấy từ cấu hình `Observability:Services`. P95 và tỷ lệ HTTP 5xx dùng cửa sổ 5 phút. `errorRate` là tỷ lệ 0–1. Chưa có mẫu hợp lệ trả `null`, không giả thành 0. Heartbeat quá 30 giây thì `reporting=false`, uptime/P95/errorRate trả `null`. Lỗi kết nối Prometheus trả 503. Ngưỡng lấy từ `Observability:P95ThresholdMilliseconds` (mặc định 500) và `Observability:ErrorRateThreshold` (mặc định 0,05); service vượt một trong hai ngưỡng được hiển thị "Vượt ngưỡng". Trang Tổng quan SA gọi lại API này sau mỗi 15 giây; không có API lịch sử hay biểu đồ theo thời gian.

Metric chỉ gồm service, instance sinh ngẫu nhiên và nhóm status HTTP; không có tenant/account/path/query/email/token/nội dung. P95 và tỷ lệ 5xx chỉ tính request API thông thường: kết nối WebSocket đã nhận (HTTP 101) và luồng SSE (`text/event-stream`) không được ghi vì thời lượng của chúng là thời gian giữ kết nối, không phải độ trễ phản hồi; request lỗi trước khi mở kết nối/luồng vẫn được tính. Lỗi nghiệp vụ trong SSE có HTTP 200 không được tính thành lỗi HTTP 5xx. `/health` được loại khỏi histogram để probe readiness không làm sai số liệu request.

Compose: `deploy/docker-compose.observability.yml`; chỉ bind loopback 9090/3000. Grafana không cho anonymous/signup; mật khẩu admin lấy từ secret ngoài Git. Chưa cấu hình phơi metric công khai trên VPS.
