# Báo cáo kiểm thử tải 1.000 VUs — BizConnect

## 1. Kết luận

KHÔNG ĐẠT các ngưỡng đã cấu hình trong lần chạy này (k6 exit code 99). Đã đạt đỉnh 1.000 VUs thực tế, nhưng tỷ lệ lỗi HTTP là 6,75%, p95 là 13,98 giây.

Kết luận chỉ áp dụng cho bài đọc landing và bài viết công khai trên môi trường localhost trong lần chạy này. Không kết luận về check-in, B2B, AI hoặc số tài khoản đồng thời. Không xác định được công suất tối đa bền vững từ một lần chạy.

## 2. Phạm vi và môi trường

| Thông tin | Giá trị |
| --- | --- |
| Test ID | verified-public-1000vus-20261120-014031 |
| Thời điểm bắt đầu | 01:40:31 20/11/26 (UTC+07) |
| Thời điểm kết thúc tiến trình | 01:41:32 20/11/26 (UTC+07) |
| Backend | https://localhost:5000 |
| Tenant | c5b9fdf2-8907-59bc-b721-fb92b9b1c0c9 |
| Xác thực | Đọc công khai, không đăng nhập |
| API landing | /community-event/api/public/tenants/{tenantId}/landing |
| API bài viết | /community-event/api/public/tenants/{tenantId}/articles?page=1&pageSize=9 |
| Phân bổ request | Chọn ngẫu nhiên: khoảng 70% articles, 30% landing theo mỗi iteration; thời gian nghỉ 0,10–0,35 giây |
| Timeout HTTP | 15 giây; không tự retry |
| Điều kiện thành công | HTTP 200 và body đúng cấu trúc; landing khớp tenant, articles có items/totalCount/page/pageSize hợp lệ |
| k6 | k6.exe v2.4.0 (commit/dd9395906d, go1.26.11, windows/amd64) |
| Prometheus / Grafana | 3.16.0 / 13.3.1 |
| Máy phát tải | AMD Ryzen 7 4800H with Radeon Graphics; 16 CPU logic; RAM 15.42 GiB; win32 10.0.26200 |
| Giới hạn quan sát tài nguyên | Không thu thập CPU/RAM/DB/Redis theo thời gian trong đợt này; thông tin máy không phải cấu hình tài nguyên riêng của từng backend service |



## 3. Lịch tải

| Giai đoạn | Thời lượng | Mức tải mục tiêu |
| --- | --- | --- |
| Tăng tải ban đầu | 10 giây | 0 → 200 VUs |
| Tăng lên đỉnh | 15 giây | 200 → 1.000 VUs |
| Giữ đỉnh | 20 giây | 1.000 VUs |
| Hạ tải | 10 giây | 1.000 → 0 VUs |

Tổng lịch tải: 55 giây. Thời gian chạy k6 ghi trong raw summary: 58,58 giây, có thời gian kết thúc request/iteration. Đây là mô hình VUs lặp kín: khi response chậm, RPS giảm; không phải phát cố định 1.000 request/giây.

## 4. Số liệu cuối cùng từ raw k6 summary

| Chỉ số | Kết quả |
| --- | --- |
| Đỉnh VUs quan sát | 1.000 |
| Request nghiệp vụ | 11.242 |
| Request setup | 2 |
| Tổng request gồm setup | 11.244 |
| RPS trung bình nghiệp vụ | 191,91 |
| HTTP thất bại | 759 / 11.242 (6,75%) |
| HTTP 200 | 10.483 |
| Latency trung bình | 2.839,84 ms |
| Latency trung vị | 217,74 ms |
| p90 | 9.820,65 ms |
| p95 | 13.983,79 ms |
| p99 | 15.019,15 ms |
| Latency tối đa | 15.208,07 ms |
| Checks nội dung thành công | 10.483 / 11.009 (95,22%) |
| Checks nội dung thất bại | 526 |
| Iterations hoàn tất | 10.998 |
| Iterations bị ngắt | 346 |
| Dữ liệu nhận / gửi (gồm setup) | 5.687.905 / 2.361.629 bytes |



## 5. Đối chiếu HTTP status

| Luồng | Phase | Status | Số request |
| --- | --- | --- | --- |
| Public_Landing | workload | 200 | 3.415 |
| articles_preflight | setup | 200 | 1 |
| landing_preflight | setup | 200 | 1 |
| Public_Articles | workload | 200 | 7.068 |
| Public_Articles | workload | 500 | 304 |
| Public_Articles | workload | 0 | 455 |

Tổng counter Prometheus của workload khớp raw k6 summary: 11.242. Status 0 là không nhận được HTTP status, không phải một mã HTTP do server trả về. Console ghi nhận nhiều request timeout ở articles; không mặc định mọi status 0 đều có cùng nguyên nhân.

Lỗi 500 và status 0 quan sát được đều thuộc Public_Articles. Public_Landing có 3.415 response 200 trong đợt này. Chưa có log backend/DB để kết luận nguyên nhân gốc.

## 6. Kết quả checks và các vòng lặp bị ngắt

| Assertion | Pass | Fail |
| --- | --- | --- |
| Articles returns a valid page | 7.068 | 526 |
| Landing returns the requested tenant | 3.415 | 0 |

Số request nghiệp vụ (11.242) lớn hơn số checks đã thực thi (11.009) là 233. Console ghi nhận 346 interrupted iterations; request metrics có thể được ghi trước khi mã JavaScript phía sau request bị ngắt. Chưa gán được từng request chênh lệch với một assertion cụ thể.

Không coi các request chưa có check là thành công. Tỷ lệ checks 95,22% có mẫu số riêng và không thay thế tỷ lệ lỗi HTTP 6,75%. Các percentile trong báo cáo lấy từ raw metric phase=workload, gồm cả request lỗi, không phải latency chỉ của request thành công.

## 7. Đánh giá ngưỡng cấu hình

| Metric | Điều kiện | Kết quả |
| --- | --- | --- |
| http_req_failed{phase:workload} | rate<0.01 | KHÔNG ĐẠT |
| checks | rate==1 | KHÔNG ĐẠT |
| http_reqs{phase:workload} | count>0 | ĐẠT |
| http_req_duration{phase:workload} | p(95)<1000 | KHÔNG ĐẠT |
| http_req_duration{phase:workload} | p(99)<2500 | KHÔNG ĐẠT |
| business_success | rate==1 | KHÔNG ĐẠT |

Đây là ngưỡng của script chạy thử, không tự khẳng định là SLA sản phẩm đã được phê duyệt. Không nới ngưỡng hoặc loại bỏ request lỗi sau khi chạy để đổi kết quả.

## 8. Kiểm tra sau khi hạ tải

| Probe | Kết quả | Thời gian |
| --- | --- | --- |
| /health | HTTP 200 | 28 ms |
| /community-event/api/public/tenants/c5b9fdf2-8907-59bc-b721-fb92b9b1c0c9/articles?page=1&pageSize=9 | HTTP 200 | 39 ms |

Các probe đơn sau tải đã nhận 200 trở lại. Đây chỉ là kiểm tra tức thời, không chứng minh hệ thống ổn định lâu dài hoặc không có rò rỉ tài nguyên.

## 9. Hướng điều tra tiếp theo

Ưu tiên đối chiếu log Community Event/Gateway trong cửa sổ chạy để tìm exception HTTP 500 và thời gian truy vấn bài viết. Kiểm tra pool kết nối DB, truy vấn/phân trang bài viết, hàng đợi và timeout ở từng tầng.

Thu thập CPU, RAM, GC, thread pool, DB pool/query duration và Redis metrics ở các lần sau; tách tài nguyên máy phát tải khỏi backend nếu cần đánh giá năng lực triển khai.

Sau khi xử lý điểm nghẽn, chạy các mức tải tăng dần và giữ tải lâu hơn với cùng bộ điều kiện. Không suy ra mức tải an toàn từ lần chạy 55 giây này. Không đối chiếu hiệu năng trực tiếp với lần cũ 126.474 request 401/404 vì workload khác nhau.

## 10. Bằng chứng và khả năng tái lập

- [verified-public-1000vus-20261120-014031.summary.json](../results/verified-public-1000vus-20261120-014031.summary.json)
- [verified-public-1000vus-20261120-014031.manifest.json](../results/verified-public-1000vus-20261120-014031.manifest.json)
- [verified-public-1000vus-20261120-014031.environment.json](../results/verified-public-1000vus-20261120-014031.environment.json)
- [verified-public-1000vus-20261120-014031.prometheus-evidence.json](../results/verified-public-1000vus-20261120-014031.prometheus-evidence.json)
- [verified-public-1000vus-20261120-014031.console.log](../results/verified-public-1000vus-20261120-014031.console.log)
- [Grafana — đúng testid và khoảng thời gian](http://localhost:3000/d/bizconnect-k6-performance?var-testid=verified-public-1000vus-20261120-014031&from=1795113626663&to=1795113697157)

Manifest lưu hash SHA-256 của script/config tại thời điểm chạy. Raw evidence được giữ nguyên; báo cáo được sinh từ các file này.
