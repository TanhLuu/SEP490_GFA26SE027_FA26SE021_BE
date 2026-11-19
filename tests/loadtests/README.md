# 🚀 BIZCONNECT - BỘ KIỂM THỬ HIỆU NĂNG & TẢI (k6 + Prometheus + Grafana)
> **Đồ án Tốt nghiệp SEP490** - FPT University TP.HCM  
> **Đề tài FA26SE021:** AI-Powered Multi-Tenant Platform for Small and Medium Enterprises & Associations in HCMC (BizConnect)  
> **Nhóm thực hiện:** SE180529 (Duy, Anh, Thảo, Sơn, Kha)

---

## 📌 1. Giới thiệu tổng quan
Thư mục này chứa toàn bộ kịch bản, hạ tầng giám sát và cấu hình kiểm thử tải (Load / Spike / Stress / Soak Test) cho hệ thống **BizConnect**.
Bộ kiểm thử được xây dựng bằng công nghệ hiện đại tiêu chuẩn công nghiệp:
- **Grafana k6 (v2.4.0):** Công cụ sinh tải lập trình bằng JavaScript, hiệu năng cao, tiêu tốn ít RAM/CPU.
- **Prometheus (v2.51.0):** Cơ sở dữ liệu chuỗi thời gian (TSDB) nhận số liệu thời gian thực từ k6 qua giao thức *Prometheus Remote Write*.
- **Grafana (v10.4.0):** Bảng điều khiển trực quan hóa Dashboard giám sát chỉ số RPS, Latency ($p95, p90, \text{avg}$), VUs và Tỉ lệ lỗi trong thời gian thực.

---

## 📂 2. Cấu trúc thư mục
```text
loadtests/
│── 01-smoke-test.js            # Kịch bản 1: Kiểm tra nhanh kết nối Gateway (3 VUs - 15s)
│── 02-event-qr-spike.js        # Kịch bản 2: Spike Test Quét mã QR Check-in Sự kiện (120 VUs - 35s)
│── 03-b2b-directory-load.js    # Kịch bản 3: Load Test Tra cứu Danh bạ & Nhu cầu B2B (60 VUs - 40s)
│── 04-community-feed-cache.js  # Kịch bản 4: Cache Read Test Bản tin Hội viên qua Redis (100 VUs - 40s)
│── 05-ai-rag-stress.js         # Kịch bản 5: Stress Test Trợ lý AI Knowledge Assistant (20 VUs - 40s)
│── 06-full-system-soak.js      # Kịch bản 6: Chạy đồng thời tổng lực tất cả microservices (80 VUs - 1m)
│── all-in-one-suite.js         # [KHUYÊN DÙNG] Chạy tuần tự cả 6 kịch bản chung 1 Task (~4 phút)
│── config.js                   # File cấu hình URL API Gateway, Header, Timeout dùng chung
│── docker-compose.yml          # File dựng Prometheus (:9090) và Grafana (:3000) qua Docker
│── prometheus.yml              # File cấu hình bật Remote Write Receiver cho Prometheus
│── run-suite.ps1               # Menu tương tác PowerShell để chạy kiểm thử 1-click
│── k6-prometheus-dashboard.json# Dashboard Grafana chuẩn hóa đã fix lỗi No Data & biến p95
│── test-summary-result.json    # File JSON lưu kết quả mẫu đợt test 19,963 requests đạt 100%
│── README.md                   # Tài liệu hướng dẫn sử dụng cho Teammate (File này)
│── BAO-CAO-KIEM-THU-HIEU-NANG.md# Báo cáo Kiểm thử Hiệu năng chính thức chuẩn đồ án SEP490
└── HUONG-DAN-FIX-GRAFANA.md    # Hướng dẫn giải thích & xử lý các hiện tượng trên Grafana
```

---

## 🛠️ 3. Yêu cầu cài đặt trước (Prerequisites cho Teammate)
Mỗi thành viên trong nhóm khi pull code về máy cần có:
1. **Docker Desktop:** Đã cài đặt và đang chạy để dựng Prometheus & Grafana.
2. **k6:** Cài đặt nhanh trên Windows bằng PowerShell (Admin):
   ```powershell
   winget install k6 --source winget
   ```
   *(Kiểm tra cài đặt thành công: gõ `k6 version` trong PowerShell).*
3. **Backend BizConnect:** Đang chạy tại `https://localhost:5000` (hoặc cấu hình IP trong file `config.js`).

---

## 🚦 4. Hướng dẫn từng bước sử dụng (Step-by-Step)

### Bước 1: Khởi động hệ thống giám sát (Prometheus & Grafana)
Mở terminal tại thư mục này và gõ:
```powershell
docker compose up -d
```
- **Prometheus:** Truy cập tại [http://localhost:9090](http://localhost:9090)
- **Grafana:** Truy cập tại [http://localhost:3000](http://localhost:3000) (Tài khoản mặc định: `admin` / `admin`)

---

### Bước 2: Import Dashboard chuẩn vào Grafana (Chỉ làm 1 lần)
1. Mở trình duyệt vào [http://localhost:3000](http://localhost:3000).
2. Vào menu bên trái chọn **Dashboards** ➔ Click nút **New** ➔ Chọn **Import**.
3. Click **Upload dashboard JSON file** ➔ Chọn file `k6-prometheus-dashboard.json` nằm trong thư mục này.
4. Tại ô chọn Data Source: Chọn `prometheus` ➔ Click **Import**.
5. Dashboard **BizConnect - k6 Load & Performance Monitoring** sẽ hiển thị đầy đủ, không bị lỗi "No data" và tự động chọn mốc thời gian.

---

### Bước 3: Chạy kiểm thử (1 câu lệnh)
Mở PowerShell tại thư mục này và gõ:
```powershell
.\run-suite.ps1
```
Giao diện menu tương tác sẽ xuất hiện:
```text
==========================================================
   BIZCONNECT LOAD TESTING SUITE (k6 + Prometheus + Grafana)
==========================================================
1. Smoke Test (Kiểm tra nhanh kết nối 3 VUs - 15s)
2. Spike Test: Quét mã QR Check-in Sự kiện (120 VUs - 35s)
3. Load Test: Tra cứu danh bạ & Nhu cầu B2B (60 VUs - 40s)
4. Cache Test: Đọc bản tin & Thông báo Redis (100 VUs - 40s)
5. Stress Test: Trợ lý AI Knowledge Assistant (20 VUs - 40s)
6. Multi-Scenario Mix: Chạy kết hợp các luồng (1m20s)
7. [KHUYÊN DÙNG] MASTER ALL-IN-ONE: Chạy cả 6 bài chung 1 Task duy nhất (~4 phút)
==========================================================
Chọn kịch bản muốn chạy (1-7):
```
👉 **Khuyên dùng:** Nhập số **`7`** để chạy kịch bản tổng hợp toàn diện. 

---

## 📊 5. Theo dõi kết quả
- **Trực tiếp trên Terminal:** k6 sẽ in ra tiến độ chạy từng kịch bản và bảng tổng kết các ngưỡng SLA ($p95$, Tỉ lệ lỗi, RPS).
- **Trực tiếp trên Grafana:** Mở [http://localhost:3000](http://localhost:3000) để thấy:
  - Biểu đồ sóng VUs và lưu lượng RPS tăng giảm theo từng giai đoạn.
  - Số lượng HTTP requests đã phục vụ.
  - Tỉ lệ lỗi (hiển thị số 0 xanh lá khi không có lỗi).
  - Độ trễ phản hồi $p95$ được cập nhật theo thời gian thực.
