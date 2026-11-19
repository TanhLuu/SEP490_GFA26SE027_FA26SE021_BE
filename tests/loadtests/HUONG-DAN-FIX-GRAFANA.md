# 🛠️ GIẢI THÍCH HIỆN TƯỢNG GRAFANA & CÁCH KHẮC PHỤC TRIỆT ĐỂ

Tài liệu này giải thích chi tiết 2 vấn đề bạn gặp phải trên giao diện Grafana Dashboard khi kiểm thử với k6:

---

## ❓ Vấn đề 1: Tại sao "HTTP request failures" lại hiện "No data" (Màu đỏ)?

### 🔍 Nguyên nhân gốc rễ:
1. **Hệ thống của bạn chạy quá tốt:** Trong đợt test 19,963 requests vừa qua, kết quả đạt **100% thành công**, số lượng request thất bại là **0 (0.00%)**.
2. **Cơ chế lưu trữ của Prometheus:** Prometheus là cơ sở dữ liệu chuỗi thời gian (TSDB). Prometheus **chỉ tạo và lưu time-series khi có dữ liệu phát sinh**. 
   - Khi không có bất kỳ request nào thất bại (`expected_response="false"`), Prometheus hoàn toàn **không có dòng dữ liệu nào** tương ứng với nhãn lỗi này.
3. **Cơ chế hiển thị mặc định của Grafana:** Câu truy vấn PromQL ban đầu là:
   ```promql
   sum(k6_http_reqs_total{testid=~"$testid", expected_response="false"})
   ```
   Do Prometheus trả về tập rỗng (empty result), Grafana mặc định không biết hiển thị số mấy nên ghi là **`No data`**!

### ✅ Cách khắc phục đã được cấu hình sẵn trong file `k6-prometheus-dashboard.json`:
1. **Fallback về giá trị 0 bằng PromQL:**
   Thêm toán tử `or vector(0)` vào câu query:
   ```promql
   sum(k6_http_reqs_total{testid=~"$testid", expected_response="false"}) or vector(0)
   ```
   *(Nếu không có lỗi, query sẽ tự động trả về giá trị 0)*.
2. **Cấu hình Field -> `No value = 0`:**
   Trong cài đặt panel, thiết lập giá trị hiển thị khi rỗng là `0`.
3. **Chỉnh màu Threshold:**
   Đổi màu từ cố định màu đỏ sang trạng thái động:
   - Nếu lỗi $= 0$: Hiển thị số **0 màu XANH LÁ** (Hệ thống an toàn, pass SLA).
   - Nếu lỗi $\ge 1$: Chuyển sang **màu ĐỎ** cảnh báo.

---

## ❓ Vấn đề 2: "Trend Metrics Query" không có gì để chọn và "HTTP Request Duration" bị "No data"?

### 🔍 Nguyên nhân gốc rễ:
1. **Lỗi trong Template Dashboard gốc của cộng đồng (ID: 19665):**
   - Trên Grafana Dashboard mẫu 19665 tải về từ mạng, biến `Trend Metrics Query` (tên biến là `quantile_stat`) được định cấu hình dạng **Query tự động**.
   - Biến này cố gắng tìm các label thống kê từ Prometheus, nhưng k6 khi đẩy qua Remote Write lại lưu chỉ số dưới dạng tên metric (ví dụ: `k6_http_req_duration_p95`, `k6_http_req_duration_p90`), chứ không phải lưu trong label. Do đó dropdown bị rỗng, không có mục nào để bấm!
2. **Ảnh hưởng dây chuyền:**
   - Panel **HTTP Request Duration** có câu truy vấn:
     ```promql
     avg(k6_http_req_duration_$quantile_stat{testid=~"$testid"})
     ```
   - Khi biến `$quantile_stat` bị rỗng (chuỗi trống `""`), Prometheus nhận câu query:
     ```promql
     avg(k6_http_req_duration_{testid=~"$testid"})
     ```
     *(Tên metric kết thúc bằng dấu gạch dưới `_`, không tồn tại trong hệ thống)* ➔ Dẫn đến panel báo **`No data`**!
3. **Cache trên thanh địa chỉ URL:**
   - Trình duyệt lưu lại param `&var-quantile_stat=` rỗng trên thanh URL, khiến mỗi lần F5 Grafana vẫn giữ giá trị rỗng này.

### ✅ Cách khắc phục đã được cấu hình sẵn trong file `k6-prometheus-dashboard.json`:
1. **Chuyển biến `quantile_stat` thành Custom List:**
   Đã sửa biến `quantile_stat` thành danh sách cố định:
   ```text
   p95, p90, p99, avg, min, max
   ```
   và đặt giá trị mặc định được chọn sẵn là **`p95`**.
2. **Thêm cơ chế tự động Fallback vào câu truy vấn Panel:**
   ```promql
   avg(k6_http_req_duration_${quantile_stat}{testid=~"$testid"}) or avg(k6_http_req_duration_p95{testid=~"$testid"})
   ```
   *(Ngay cả khi người dùng chưa chọn gì trên dropdown, hệ thống sẽ tự động dùng giá trị `p95` để vẽ biểu đồ và hiển thị thẻ Stat)*.
3. **Cập nhật UID Dashboard:**
   UID mới là `bizconnect-k6-performance` giúp tránh bị lưu đè cache param rỗng từ URL cũ.

---

## 🚀 2 Bước áp dụng ngay Dashboard mới:

### Cách nhanh nhất: Import lại file đã fix
1. Truy cập [http://localhost:3000](http://localhost:3000).
2. Vào **Dashboards** ➔ Click nút **New** (góc trên bên phải) ➔ Chọn **Import**.
3. Bấm **Upload dashboard JSON file** ➔ Chọn file `k6-prometheus-dashboard.json`.
4. Nếu được hỏi chọn Data source Prometheus: Chọn `prometheus` ➔ Click **Import**.
5. Bây giờ màn hình Dashboard sẽ hiển thị:
   - **HTTP request failures:** Số `0` to rõ ràng màu xanh lá.
   - **Trend Metrics Query:** Đã có đầy đủ menu chọn `p95`, `p90`, `p99`, `avg`, `min`, `max`.
   - **HTTP Request Duration:** Hiển thị chính xác độ trễ $p95$ (ví dụ: `2.88 ms`).
