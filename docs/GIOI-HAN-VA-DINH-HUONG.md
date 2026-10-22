# Giới Hạn Kiến Trúc Và Định Hướng Phát Triển Hệ Thống BizConnect

Tài liệu này xác định phạm vi hiện tại (Baseline), lý do kỹ thuật đằng sau các quyết định kiến trúc, cùng định hướng phát triển trong các giai đoạn tiếp theo của dự án BizConnect (SEP490).

---

## 1. Kiến Trúc Cô Lập Dữ Liệu Đa Khách Hàng (Multi-Tenancy Isolation)

### Hiện trạng
- **Mô hình cô lập lai (Hybrid Isolation Model)**:
  - **Community & Event Service**: Sử dụng mô hình **Schema-per-tenant** (`t_<tenantId>`). Mỗi hiệp hội doanh nghiệp khi hoàn tất provisioning sẽ sở hữu schema riêng biệt, bảng `__EFMigrationsHistory` độc lập, tự động cô lập hoàn toàn phạm vi dữ liệu bảng và chỉ mục.
  - **Company Membership & B2B Networking**: Áp dụng **Row-Level Security (RLS)** ở tầng PostgreSQL kết hợp `ENABLE ROW LEVEL SECURITY` và `FORCE ROW LEVEL SECURITY`. Mọi truy vấn bắt buộc khớp ngữ cảnh `app.tenant_id` từ token/route được xác thực hoặc quyền hệ thống `app.tenant_scope = 'system'`.
  - **Billing Payment & AI Service**: Được bảo vệ bằng kiểm tra ràng buộc tenant chặt chẽ ở tầng Application / Domain Handler và Service Verification Token (`kid` / RSA key binding).

### Giới hạn & Định hướng giai đoạn sau
- **Schema riêng cho Membership và AI**: Việc tách schema độc lập cho `CompanyMembership` và `ai-service` được xếp vào giai đoạn nâng cấp tiếp theo khi số lượng hội viên và tài liệu RAG tăng quy mô lớn. Hiện tại RLS và logic cô lập ở tầng code đảm bảo 100% tính toàn vẹn và ngăn chặn tuyệt đối rò rỉ dữ liệu chéo giữa các hiệp hội (Cross-Tenant Leakage).
- **Mở rộng RLS cho Billing & AI**: Sẽ bổ sung migration RLS tự động cho các bảng thanh toán và bảng tri thức AI khi hoàn thiện các luồng thanh toán đa kênh nâng cao.

---

## 2. Danh Mục Tính Năng & Trải Nghiệm Mở Rộng

Các hạng mục dưới đây thuộc định hướng phát triển ở các phiên bản tiếp theo:

### 2.1. Catalog Sản Phẩm Doanh Nghiệp Chuyên Sâu
- **Hiện tại**: B2B Networking tập trung vào nhu cầu cung ứng, tìm kiếm đối tác, bài đăng giao thương (Business Needs) và hồ sơ năng lực cốt lõi.
- **Định hướng**: Mở rộng module Catalog sản phẩm/dịch vụ chi tiết với thư viện ảnh, thông số kỹ thuật đa ngành và bảng giá ưu đãi nội bộ giữa các hội viên.

### 2.2. AI Matching Playground
- **Hiện tại**: Thuật toán B2B Matching chạy tự động dựa trên vector embedding của hồ sơ doanh nghiệp và nhu cầu đăng tải, tính điểm tương đồng Cosine Similarity và kết hợp luật kinh doanh.
- **Định hướng**: Cung cấp giao diện trực quan hóa không gian vector (Embedding Space Playground) dành cho Quản trị viên (Admin) để mô phỏng, tinh chỉnh trọng số matching và kiểm tra độ chính xác của các cặp ghép nối trước khi phát hành diện rộng.

### 2.3. Trung Tâm Gửi Thông Báo Thủ Công (Manual Push Broadcast)
- **Hiện tại**: Notification Service xử lý thông báo tự động theo sự kiện nghiệp vụ (đơn gia nhập, phê duyệt, hóa đơn PayOS, lời mời B2B, điểm danh QR).
- **Định hướng**: Bổ sung màn hình soạn thảo và gửi thông báo thủ công theo phân khúc (segmentation: toàn hiệp hội, nhóm ngành nghề, hội viên VIP, trạng thái hội phí) qua Web Push, Mobile Notification và Email chiến dịch.

### 2.4. Dashboard Giám Sát Đo Lường Từ Xa (Super Admin Telemetry)
- **Hiện tại**: Nhật ký kiểm toán (Audit Logs) và số liệu tổng hợp được ghi nhận tại `insights-audit-service`.
- **Định hướng**: Xây dựng dashboard tập trung hiển thị trực tiếp APM metrics, latency P95/P99 từng microservice, tỷ lệ lỗi HTTP, và thông số GPU / Ollama runtime theo thời gian thực.

### 2.5. Trang Đối Soát Tài Chính Nâng Cao (Financial Reconciliation Dashboard)
- **Hiện tại**: Đồng bộ trạng thái giao dịch tức thời qua Webhook PayOS (có chữ ký HMAC SHA256) và worker kiểm tra hóa đơn định kỳ.
- **Định hướng**: Trang đối soát đối chiếu tự động giữa lịch sử sao kê ngân hàng/PayOS và sổ cái hóa đơn hệ thống, tự động đánh dấu và xử lý chênh lệch (Discrepancy Resolution).

---

## 3. Quản Trị Gói Hội Viên & Bảo Mật Dữ Liệu

### 3.1. Nâng Cấp Gói Giữa Kỳ (Mid-cycle Prorated Upgrade)
- **Hiện tại**: Hội viên đăng ký và gia hạn gói theo chu kỳ trọn vẹn (tháng/năm). Khi gói hết hạn hoặc chuyển đổi, hệ thống kích hoạt gói mới từ thời điểm hoàn tất thanh toán.
- **Định hướng**: Bổ sung thuật toán tính phí bù trừ theo ngày sử dụng thực tế (Prorated calculation) khi doanh nghiệp nâng cấp từ gói Tiêu chuẩn lên gói Nâng cao ngay trong kỳ hội viên đang hoạt động.

### 3.2. Mã Hóa Dữ Liệu Định Danh Theo Trường (Field-Level Encryption)
- **Hiện tại**: Toàn bộ cơ sở dữ liệu được mã hóa ở mức lưu trữ (At-Rest Encryption trên ổ đĩa VPS/Docker volume) và truyền thông bảo mật (In-Transit qua TLS/HTTPS).
- **Định hướng**: Triển khai mã hóa ứng dụng (Application-Level Encryption với AES-256-GCM) đối với các trường thông tin nhạy cảm đặc thù như Mã số thuế (TaxId) và Số điện thoại cá nhân của đại diện pháp luật trước khi lưu vào DB.

---

## 4. Kiến Trúc AI: Pipeline RAG & Vector Embeddings

### 4.1. Tự Xây Dựng RAG Pipeline Thay Vì Dùng LangChain/LlamaIndex
- **Quyết định kỹ thuật**: BizConnect chủ động thiết kế pipeline RAG riêng biệt bằng Python FastAPI:
  - **Kiểm soát chặt chẽ trích dẫn (Citations)**: Đảm bảo mọi câu trả lời đều truy nguyên chính xác đến văn bản, trang và đoạn trích từ tài liệu gốc của hiệp hội.
  - **Quản lý hạn mức & Quota**: Tích hợp chặt chẽ với hệ thống Quota Token và quyền hạn hội viên của nền tảng, ngăn chặn cạn kiệt tài nguyên.
  - **Tối ưu hóa Cache**: Kết hợp Redis Cache theo hash câu hỏi và ngữ cảnh để giảm thiểu chi phí tính toán LLM.
  - **Loại bỏ sự phụ thuộc phức tạp**: Tránh các lớp trừu tượng nặng nề, khó debug và tiềm ẩn rủi ro bảo mật của các framework đóng gói sẵn.

### 4.2. Vector Embeddings: `nomic-embed-text` Qua Ollama Cục Bộ
- **Quyết định kỹ thuật**: Hệ thống sử dụng mô hình embedding tiên tiến `nomic-embed-text` triển khai trực tiếp trên cụm máy chủ cục bộ thông qua Ollama:
  - Hoạt động trên cùng nguyên lý toán học (vector đa chiều 768 dimensions + độ tương đồng Cosine Similarity) tương đương với các thư viện `sentence-transformers`.
  - Kết hợp với extension `pgvector` trên PostgreSQL 18 cho phép đánh chỉ mục HNSW/IVFFlat tốc độ cao.
  - Hoàn toàn tự chủ dữ liệu, bảo mật tài liệu nội bộ hiệp hội, không gửi dữ liệu ra API bên thứ ba.

---

## 5. Hạ Tầng Phân Tán, Lưu Trữ & Tự Động Hóa Vận Hành

### 5.1. Nguồn Dữ Liệu Chuẩn & Độ Bền Vững (Single Source of Truth)
- **PostgreSQL là nguồn chuẩn**: Mọi trạng thái nghiệp vụ, tài khoản, hội viên, hóa đơn đều được cam kết bền vững (ACID) trong PostgreSQL.
- **Redis đóng vai trò hỗ trợ phân tán**: Redis không lưu trữ vĩnh viễn dữ liệu nghiệp vụ thay thế database, mà được sử dụng đúng mục đích:
  - Distributed Cache tăng tốc truy vấn nóng.
  - Distributed Lock & Idempotency key.
  - Rate Limiting phân tầng.
  - SignalR Redis Backplane hỗ trợ đồng bộ thông báo thời gian thực giữa nhiều instance.

### 5.2. Giao Tiếp Đa Dịch Vụ & Khả Năng Mở Rộng
- **Hiện tại**: Kết hợp mô hình **Transactional Outbox Pattern** với giao tiếp HTTP REST / gRPC và RabbitMQ message broker cho các tác vụ bất đồng bộ then chốt.
- **Định hướng**: Mở rộng RabbitMQ Event-Driven Architecture thành chuẩn chung bắt buộc cho toàn bộ 100% các domain event giữa tất cả các service khi triển khai trên hạ tầng Kubernetes đa cụm.

### 5.3. Triển Khai Blue-Green & GitOps
- **Hiện tại**: Sử dụng Docker Compose kết hợp Traefik Reverse Proxy và script chuyển đổi traffic không gián đoạn (Blue-Green Switch) sau khi kiểm tra trạng thái sức khỏe `/health/ready`.
- **Định hướng**: Xây dựng quy trình GitOps hoàn chỉnh với ArgoCD/FluxCD trên Kubernetes khi chuyển sang môi trường Production quy mô doanh nghiệp lớn.

---

## 6. Bảng Đối Chiếu Hiện Trạng Và Định Hướng (P2)

| Hạng mục | Hiện trạng (Baseline) | Định hướng phát triển |
|---|---|---|
| **Schema cho Membership & AI** | Đã có RLS ở DB và lọc tenant ở code; bảo vệ độc lập ngữ cảnh. | Chuyển sang Schema-per-tenant chuyên biệt khi mở rộng quy mô. |
| **Catalog sản phẩm** | Hồ sơ năng lực doanh nghiệp và bài đăng nhu cầu B2B. | Danh mục sản phẩm chi tiết, thư viện ảnh và báo giá B2B. |
| **AI Matching Playground** | Thuật toán vector matching chạy tự động theo sự kiện. | Giao diện mô phỏng không gian vector và tùy biến trọng số cho Admin. |
| **Gửi thông báo thủ công** | Thông báo tự động theo sự kiện nghiệp vụ và mẫu sẵn có. | Trung tâm phát sóng thông báo tùy biến theo nhóm đối tượng. |
| **Dashboard SA Telemetry** | Ghi nhận Audit Log tập trung tại `insights-audit-service`. | Dashboard quan sát APM, latency P95/P99 và đo lường GPU LLM thời gian thực. |
| **Trang đối soát tài chính** | Webhook đồng bộ PayOS tức thì + worker đối soát định kỳ. | Màn hình đối soát sao kê tự động với xử lý chênh lệch đa trạng thái. |
| **Nâng cấp gói giữa kỳ** | Kích hoạt chu kỳ gói mới sau khi thanh toán thành công. | Thuật toán khấu trừ tỷ lệ theo ngày sử dụng còn lại (Prorated). |
| **Mã hóa theo trường (TaxId/SĐT)** | Mã hóa at-rest toàn bộ DB và truyền thông mã hóa TLS. | Ứng dụng mã hóa cấp trường (AES-256-GCM) trước khi ghi DB. |
| **Framework RAG (LangChain)** | Pipeline tự phát triển: kiểm soát trích dẫn, quota, cache. | Tối ưu hóa pipeline tự viết, mở rộng reranker và chunking ngữ nghĩa. |
| **Mô hình Embeddings** | `nomic-embed-text` qua Ollama + `pgvector` Cosine Similarity. | Nâng cấp mô hình đa ngôn ngữ và tối ưu batch embeddings GPU. |
| **Session & Message Queue** | PostgreSQL là nguồn chuẩn; Outbox + HTTP/gRPC + RabbitMQ. | Mở rộng RabbitMQ Event Bus toàn diện cho mọi nghiệp vụ microservices. |
| **Tự động hóa triển khai** | Script Blue-Green deployment với Traefik và healthcheck. | Quy trình GitOps đầy đủ với Kubernetes và ArgoCD. |

