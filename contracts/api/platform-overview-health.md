# Tổng quan và sức khỏe nền tảng (G4)

Hai API chỉ nhận phiên **SUPER_ADMIN** đã được IAM xác nhận. Web gọi qua Gateway `/platform-tenant`, không gọi Prometheus hay database trực tiếp. Phản hồi không cache trên trình duyệt.

## GET `/api/admin/platform/overview`

```json
{
  "totalTenants": 12,
  "activeTenants": 9,
  "expiringWithin30Days": 2,
  "provisioningTenants": 3,
  "suspendedTenants": 1
}
```

Ví dụ là dữ liệu kiểm thử. Số liệu thật đọc DB Platform trong phạm vi hệ thống và transaction snapshot. Mỗi hiệp hội được đếm một lần. Sắp hết hạn nghĩa là kỳ đang hiệu lực kết thúc trong 30 ngày tới; các kỳ nối tiếp đã xác minh thanh toán được gộp vào thời hạn bao phủ, kỳ cách quãng hoặc chưa thanh toán không kéo dài thời hạn này. Chỉ xét hiệp hội ACTIVE.

Trang chủ SA chỉ hiển thị 5 thẻ số này; mỗi thẻ mở danh sách hiệp hội (lọc theo trạng thái khi có). Trạng thái lưu trữ nằm ở trang chi tiết hiệp hội: `GET /api/admin/tenants/{id}/storage` trả `{tenantId, ready, services: [{service, status, failureCode}]}`; giao diện chỉ liệt kê dịch vụ chưa sẵn sàng kèm nút khởi tạo lại.

## GET `/api/admin/platform/system-health`

```json
{
  "checkedAt": "2035-04-01T00:00:00Z",
  "services": [{
    "service": "gateway", "reporting": true, "uptimeSeconds": 3660,
    "p95Milliseconds": 123.4, "errorRate": 0.01,
    "lastReportAt": "2035-04-01T00:00:00Z"
  }]
}
```

BE truy vấn Prometheus; danh sách service lấy từ cấu hình `Observability:Services`. P95 và tỷ lệ HTTP 5xx dùng cửa sổ 5 phút. `errorRate` là tỷ lệ 0–1. Chưa có mẫu hợp lệ trả `null`, không giả thành 0. Heartbeat quá 30 giây thì `reporting=false`, uptime/P95/errorRate trả `null`. Lỗi kết nối Prometheus trả 503.

Metric chỉ gồm service, instance sinh ngẫu nhiên và nhóm status HTTP; không có tenant/account/path/query/email/token/nội dung. Lỗi nghiệp vụ trong SSE có HTTP 200 không được tính thành lỗi HTTP 5xx. `/health` được loại khỏi histogram để probe readiness không làm sai số liệu request.

Compose: `deploy/docker-compose.observability.yml`; chỉ bind loopback 9090/3000. Grafana không cho anonymous/signup; mật khẩu admin lấy từ secret ngoài Git. Chưa cấu hình phơi metric công khai trên VPS.
