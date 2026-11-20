# Kiểm tra dữ liệu Grafana

Dashboard hiện tại: [BizConnect - Verified Load Tests](http://localhost:3000/d/bizconnect-k6-performance).

1. Chọn đúng testid; chọn thời gian bao phủ lần chạy (Last 5 minutes chỉ phù hợp lúc vừa chạy).
2. Kiểm tra bảng HTTP status trước khi đọc số latency. 401/403/404 không phải nghiệp vụ thành công.
3. Kiểm tra business_success: HTTP 200 nhưng body sai vẫn thất bại.
4. Các truy vấn nghiệp vụ lọc phase=workload; setup và control vẫn hiện trong bảng status.
5. Xem raw summary k6 trong results để lấy số liệu cuối cùng và p95/p99 toàn đợt.

Không có time-series lỗi có thể do chưa nhận metrics, sai bộ lọc hoặc mọi request
được script đánh dấu expected. Không được suy ra "100% thành công" từ No data hay số 0.
Fallback của panel non-2xx chỉ trả 0 khi có request; không ép mọi trường hợp mất dữ liệu thành 0.

Dashboard dùng datasource variable thay UID gắn cứng cho các biến phụ,
đã sửa dấu ngoặc kép ở selector testid và bật refresh 5s.
Biểu đồ latency là trung bình các statistic của series, không phải percentile toàn cục.
Bảng counts dùng cực đại counter đã xuất trong khoảng chọn, không phải tổng tăng trong khoảng;
chọn toàn bộ thời gian của một testid duy nhất và đối chiếu raw summary.

Nếu import trên máy khác: tạo Prometheus datasource với URL
`http://prometheus:9090` khi cùng Docker network, rồi import
`k6-prometheus-dashboard.json` và chọn datasource đó.
