# AI service — API Design

AI là service thứ chín của BizConnect, dùng FastAPI cho HTTP và gRPC cho đồng bộ nội bộ. Bộ tài liệu này gồm **4 router, 38 API HTTP và 2 phương thức gRPC**; mỗi API/phương thức có Overview, API Specification, Request sample, Response sample, Validation, Activity Diagram và Sequence Diagram.

[Mục lục toàn bộ service](../README.md) · [Hướng dẫn chạy hệ thống](../../../README.md)

## Mục lục

| Nhóm | HTTP API / RPC | Tài liệu |
| --- | --- | --- |
| Health — tiến trình và readiness | 2 HTTP | [HealthRouter](HealthRouter.md) |
| Integration — tài liệu, ứng viên, trợ lý và tương tác | 15 HTTP | [IntegrationRouter](IntegrationRouter.md) |
| Admin — provider, model, usage policy, thống kê và huấn luyện | 19 HTTP | [AdminRouter](AdminRouter.md) |
| Tenant Storage — chuẩn bị/đọc lưu trữ hiệp hội | 2 HTTP | [TenantStorageRouter](TenantStorageRouter.md) |
| Đồng bộ quyền và hội viên | 2 RPC | [AiInternalService](AiInternalService.md) |

## Địa chỉ và cách mở tài liệu

| Mục đích | Compose Development trên máy host | Trong mạng Compose |
| --- | --- | --- |
| REST HTTP | http://localhost:5901 | http://ai-service:8080 |
| gRPC | localhost:5900 | ai-service:5900 |
| Swagger | http://localhost:5901/swagger | /swagger |
| OpenAPI | http://localhost:5901/swagger/v1/swagger.json | /swagger/v1/swagger.json |

Trên VPS, thay localhost bằng địa chỉ host khi truy cập từ máy khác; cổng phải được cấu hình cho truy cập đó. Service gọi nội bộ dùng địa chỉ trong mạng Compose. Swagger/OpenAPI chỉ bật trong Development/Test. Tenant Storage không hiển thị trong Swagger nhưng vẫn có hai API như tài liệu. Swagger chỉ mô tả HTTP, không bao gồm gRPC. Các route tự sinh phục vụ Swagger/OpenAPI không tính vào 38 API nghiệp vụ/vận hành.

## Service nào được gọi

Web/Mobile gọi service nghiệp vụ sở hữu dữ liệu; service đó kiểm tra người dùng, tenant và quyền rồi gọi AI bằng machine JWT. AI không có route nghiệp vụ công khai qua Gateway. JWT đăng nhập tài khoản IAM không dùng để gọi các API machine của AI.

| Luồng | Caller / điều kiện |
| --- | --- |
| GET /health và /health/ready | Không yêu cầu token |
| Hồ sơ công khai hiệp hội | Platform, khóa entitlement riêng |
| Nạp/bật/xóa tài liệu | Context writer trong cấu hình; ASSOCIATION_DOCUMENT chỉ Company, khóa context riêng, tenant_id ký trong token và external_source_id cùng tenant |
| Hội thoại/trợ lý của Company | Company, khóa context và tenant_id khớp body |
| Phân tích/phân loại tương tác | Insights, khóa engagement; scope ai.engagement.analyze hoặc ai.engagement.classify; claim tenant khớp body |
| API admin | Caller trong allowlist admin; Platform phải dùng khóa entitlement riêng |
| Tenant Storage | Token Platform theo AI_PLATFORM_STORAGE_*, scope ai.tenant-storage.manage và tenant_id khớp path |
| SyncEntitlements gRPC | Platform, khóa entitlement |
| SyncCompanyMembership gRPC | Company trong trust allowlist |

Machine JWT dùng RS256, đúng issuer/audience/kid được tin cậy, sub=service, không mang sid/sst của tài khoản; lifetime tối đa 300 giây, nbf=iat và jti là UUID khác rỗng. Tùy luồng, token thêm tenant_id hoặc tenant/scope như bảng trên. Các placeholder SERVICE_JWT/PLATFORM_STORAGE_JWT trong ví dụ phải được thay bằng token do backend tương ứng tạo.

Với /internal/ai, luôn gửi X-Correlation-Id hợp lệ. Gửi Content-Type application/json cho thao tác khác GET/HEAD, kể cả API không có body; upload dùng multipart/form-data. Middleware xác thực trước kiểm tra DTO. Token hợp lệ chưa đủ để sử dụng mọi khả năng: AI còn kiểm tra quyền gói, model của gói, hạn mức và trạng thái tài liệu/hội thoại khi luồng đó yêu cầu.

## Cách sử dụng từ đầu đến cuối

1. Chạy hệ thống theo README gốc; kiểm tra GET /health, sau đó GET /health/ready. Liveness trả healthy không chứng minh model/database đã sẵn sàng.
2. Quản trị viên cấu hình provider và catalog model qua Platform. Với Ollama, thường có model CHAT qwen2.5:3b và EMBEDDING nomic-embed-text; tên/mã phải khớp catalog thực tế. API lưu model chỉ lưu metadata; việc tải model thuộc quy trình khởi động/Ollama được mô tả trong README chạy hệ thống.
3. Platform chuẩn bị Tenant Storage khi quy trình kích hoạt hiệp hội cần; đồng bộ quyền/model/hạn mức bằng SyncEntitlements. Company đồng bộ hội viên bằng SyncCompanyMembership. Hai RPC này không phải REST POST.
4. Company nạp tài liệu hiệp hội bằng context/files, lưu document_id và source_version trả về. Dùng activation để bật/ngừng phiên bản; purge để xóa tài liệu khỏi AI. Không dùng bản upload gốc làm bằng chứng sau khi nó đã bị xóa.
5. Company tạo conversation, sau đó gửi assistant/answer với tenant, actor, conversation và document_selection_ids. Cũng có thể hỏi không lưu hội thoại bằng cách bỏ conversation_id. Nếu muốn hiển thị dần lời đáp, dùng assistant/answer/stream: đọc progress/delta và kết thúc bằng done hoặc error.
6. Luồng B2B đồng bộ match-candidates, gửi recommendations cho bài NEED, rồi dùng recommendation_run_id/recommendation_result_id để yêu cầu explain. Tránh tái sử dụng Idempotency-Key cho nội dung mới.
7. Insights gửi bộ đếm sang engagement/classify; model huấn luyện trả nhóm, xác suất và lý do. Khi cần lời nhận xét hỗ trợ bằng tiếng Việt, gọi engagement/analyze với snapshot; phân biệt lời tư vấn của chat model với kết quả phân loại đã huấn luyện.
8. Dùng admin statistics/tenants usage để theo dõi; sửa usage policy qua Platform; huấn luyện, kích hoạt và điều chỉnh ngưỡng model phân loại qua nhóm engagement-models.

Các API nội bộ trong tài liệu dành cho backend tích hợp và vận hành. Khi thử trực tiếp bằng curl/Swagger, cần token của service gọi, ID có thật và dữ liệu đã được đồng bộ. JSON minh họa không tạo tenant/gói/hội viên thực tế.

## Lỗi và thử lại

Body lỗi HTTP thường có code, message và correlation_id. 401: kiểm tra token; 403: kiểm tra caller/khóa/tenant/quyền gói; 422: sửa dữ liệu theo schema hoặc giới hạn câu hỏi; 409: kiểm tra version và nội dung gắn với idempotency; 429: hết quota hoặc vượt rate limit; 503: chưa sẵn sàng; 504: provider timeout. Với SSE sau khi đã nhận sự kiện đầu tiên, phải đọc event:error vì status HTTP có thể vẫn 200. Với gRPC, đọc gRPC status/detail.

| Code dùng chung trong luồng gọi model | HTTP |
| --- | --- |
| AI_ENTITLEMENT_DENIED | 403 |
| AI_MODEL_NOT_CONFIGURED, AI_MODEL_DISABLED, AI_MODEL_UNSUPPORTED_KIND | 503 |
| AI_PROVIDER_DISABLED, AI_PROVIDER_CONFIGURATION_INVALID | 503 |
| AI_USAGE_LIMIT_NOT_CONFIGURED, AI_USAGE_POLICY_NOT_CONFIGURED | 503 |
| AI_TENANT_NOT_CONFIGURED, AI_TENANT_DISABLED | 503 |
| AI_BUSY, AI_PROVIDER_UNAVAILABLE | 503 |
| AI_PROVIDER_TIMEOUT | 504 |
| AI_PROVIDER_REJECTED, AI_PROVIDER_INVALID_RESPONSE, AI_OUTPUT_TRUNCATED | 502 |

Thử lại cùng thao tác chỉ giữ Idempotency-Key nếu API đó có hỗ trợ idempotency. Upload dùng định danh nguồn/tài liệu/phiên bản; tạo conversation không được chống lặp bằng header này. Không lặp tự động các thao tác mới có thể tạo thêm tài nguyên nếu chưa rõ kết quả trước đó.

## Phạm vi tài liệu và kiểm tra

Các route, schema và luồng chính được đối chiếu với mã hiện tại. Ví dụ được kiểm tra cấu trúc JSON và request DTO; sơ đồ SVG/Mermaid thể hiện các bước chính cùng nhánh lỗi. Giới hạn ghi là mặc định ứng dụng trừ khi nói khác; môi trường có thể ghi đè. Chưa gọi API, provider hoặc database để chứng minh kết quả vận hành từ những ví dụ này.
