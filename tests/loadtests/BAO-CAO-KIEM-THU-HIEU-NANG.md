# Rà soát và đính chính kết quả kiểm thử tải BizConnect

## Kết quả tải mới 20/11/2026

Đã chạy bài đọc landing/articles công khai (nay là bài 3, `03-landing-articles-load.js`) đạt đỉnh **1.000 VUs**. Kết quả **KHÔNG ĐẠT**: 11.242 request nghiệp vụ, 759 lỗi HTTP (6,75%), p95 13.983,79 ms, p99 15.019,15 ms. Đây là một lần đo thật được ghi nhận là thất bại, không phải kết quả pass. Lần đo mới tăng tải dần (250 → 500 → 1.000 VUs, mỗi VU nghỉ 1–3 giây) bằng `run-all.sh full` để tìm mức chịu tải cao nhất.

Các mục bên dưới giữ lại phần đính chính kết quả cũ.

Ngày rà soát: 20/11/2026. Trạng thái: **chưa có kết quả tải cao hợp lệ cho nghiệp vụ check-in/B2B/AI**.

## 1. Lần chạy cũ 1.000 VUs

Tag: `extreme-1000-vus-run01`. Prometheus xác nhận VUs đạt 1.000.
Tổng các giá trị lớn nhất đã xuất của bộ đếm HTTP khớp 126.474 requests:

| Luồng | HTTP status | Requests |
|---|---:|---:|
| QR check-in | 401 | 50.543 |
| B2B directory | 404 | 38.082 |
| Tin tức | 401 | 25.257 |
| Gateway / | 404 | 12.592 |
| Tổng | Toàn bộ 401/404 | 126.474 |

Truy vấn dùng để đối chiếu dữ liệu lịch sử, khi lần chạy còn nằm trong retention:

```promql
sum by(status, name) (
  max_over_time(k6_http_reqs_total{testid="extreme-1000-vus-run01"}[24h])
)
```

Không có request 2xx trong các bộ đếm này. Script cũ khai báo 401/404 là trạng thái
mong đợi và kiểm tra `status < 500`; do đó "100% checks pass" không có nghĩa
check-in hay truy vấn dữ liệu thành công.

Các số latency/RPS được ghi trước đây (p95 125,04 ms; p99 1,57 s; khoảng 2.285,5 RPS)
chỉ mô tả tập request lỗi của lần chạy đó. Chưa đối chiếu được chúng với raw summary gốc.
Rút lại các kết luận "hoàn hảo", "an toàn tuyệt đối", đạt SLA nghiệp vụ và hiệu quả Redis.
Giữ số liệu lịch sử trong `test-summary-result.json` để truy vết, đánh dấu
`INVALID_BUSINESS_VALIDATION`, không sử dụng làm chứng cứ đạt NFR.

Lần Master All-In-One 19.963 requests cũng dùng điều kiện chấp nhận lỗi tương tự.
Các nhận định đạt SLA của báo cáo cũ được rút lại; chưa xác minh lại phân bố status của lần đó.

## 2. Cách sửa

- API đọc công khai dùng tenant cụ thể và kiểm tra cấu trúc response.
- B2B dùng endpoint đúng, token thật và kiểm tra quyền trước khi phát tải.
- Check-in dùng registration CONFIRMED riêng cho từng VU, QR hiện hành và receipt
  `accepted=true, duplicate=false`; theo dõi check-in mới và trùng riêng biệt.
- Bài đọc 1.000 VUs tách khỏi bài ghi check-in. Không còn gọi workload đọc là toàn hệ thống.
- Thiếu fixture, token/quyền không hợp lệ hoặc sai endpoint làm dừng preflight.
- Lưu raw summary riêng theo testid; trả mã lỗi khi k6 thất bại.
- Đã xóa các kịch bản AI/mixed cũ (05, 06, all-in-one) và hai bài cần dữ liệu riêng (QR check-in ghi dữ liệu thật, danh bạ B2B riêng). Bộ test còn 3 bài: 1 health, 2 bài viết công khai, 3 tải đọc tới 1.000 VUs (tùy chọn thêm B2B).
- Grafana hiển thị status, assertions nghiệp vụ và tách setup/control khỏi workload.
- Không suy luận hiệu quả Redis, khả năng scale hoặc giới hạn tải từ một biểu đồ latency.

## 3. Kiểm chứng sau sửa

Bài verify trên backend thật: tag `corrected-public-read-verify-20261120`,
2 VUs trong 5 giây, **44 mẫu nghiệp vụ đọc landing/articles hợp lệ**,
đạt các điều kiện đã cấu hình. Nguồn:
`results/corrected-public-read-verify-20261120.summary.json`.

Đây là kiểm tra hoạt động ở tải nhỏ, **không phải kết quả benchmark 1.000 VUs mới**.
Các lần kiểm tra tiếp theo cũng lưu trong results với testid riêng.

Bộ kiểm tra hồi quy cục bộ gồm 12 tình huống, bao phủ luồng đọc hợp lệ và các lỗi
401/404, body sai, kết nối, thiếu credential/fixture, QR mới/trùng/hết hạn,
registration lặp. Stub không đại diện cho hiệu năng backend và không xuất lên Prometheus.

Chưa chạy check-in thật vì chưa có fixture tài khoản đã đăng ký CONFIRMED và mã staff
đủ điều kiện cho một đợt test riêng. Không tự thay đổi dữ liệu sự kiện hoặc reset attendance.

## 4. Điều kiện báo cáo tải cao mới

Chỉ cập nhật kết luận khi có raw summary từ lần chạy mới, URL/môi trường cụ thể,
tải và thời lượng cụ thể, dữ liệu hợp lệ, phân bố HTTP status và kết quả nghiệp vụ.
Để kết luận về Redis hoặc giới hạn chịu tải cần thêm metrics Redis/DB/CPU/RAM,
thời gian giữ tải đủ dài, và các mức tải tăng dần. 1.000 VUs không đồng nghĩa
1.000 người dùng đăng nhập riêng biệt hay 1.000 RPS.
