# AdminRouter

Quản trị provider, catalog model, chính sách sử dụng và model phân loại.

JSON, ID, token và chỉ số dưới đây là ví dụ minh họa cấu trúc; không phải kết quả chạy API. Thay bằng dữ liệu thực tế đã được service sở hữu kiểm tra.

[Hướng dẫn tích hợp và mục lục AI](README.md)

## Mục lục API

| # | Method | Route | Chức năng |
| --- | --- | --- | --- |
| 1 | `GET` | `/internal/ai/admin/usage-policy` | [Đọc chính sách sử dụng](#api-1) |
| 2 | `PUT` | `/internal/ai/admin/usage-policy` | [Cập nhật chính sách sử dụng](#api-2) |
| 3 | `DELETE` | `/internal/ai/admin/providers/{provider_code}` | [Xóa provider](#api-3) |
| 4 | `DELETE` | `/internal/ai/admin/models/{model_code}` | [Xóa model](#api-4) |
| 5 | `GET` | `/internal/ai/admin/providers` | [Danh sách provider](#api-5) |
| 6 | `PUT` | `/internal/ai/admin/providers/{provider_code}` | [Tạo hoặc cập nhật provider](#api-6) |
| 7 | `GET` | `/internal/ai/admin/models` | [Danh sách model đã đăng ký](#api-7) |
| 8 | `POST` | `/internal/ai/admin/providers/{provider_code}/test` | [Kiểm tra kết nối provider](#api-8) |
| 9 | `GET` | `/internal/ai/admin/providers/{provider_code}/available-models` | [Các model provider có sẵn](#api-9) |
| 10 | `POST` | `/internal/ai/admin/models/{model_code}/test` | [Kiểm tra model tại provider](#api-10) |
| 11 | `PUT` | `/internal/ai/admin/models/{model_code}` | [Tạo hoặc cập nhật model](#api-11) |
| 12 | `GET` | `/internal/ai/admin/statistics` | [Thống kê thực thi theo model](#api-12) |
| 13 | `GET` | `/internal/ai/admin/tenants/usage` | [Thống kê sử dụng nhiều hiệp hội](#api-13) |
| 14 | `GET` | `/internal/ai/admin/tenants/{tenant_id}/usage` | [Hạn mức và sử dụng của một hiệp hội](#api-14) |
| 15 | `GET` | `/internal/ai/admin/engagement-models` | [Lịch sử model phân loại](#api-15) |
| 16 | `POST` | `/internal/ai/admin/engagement-models/train` | [Huấn luyện model phân loại](#api-16) |
| 17 | `POST` | `/internal/ai/admin/engagement-models/{model_id}/activate` | [Kích hoạt model phân loại](#api-17) |
| 18 | `PUT` | `/internal/ai/admin/engagement-models/{model_id}/threshold` | [Đổi ngưỡng model phân loại](#api-18) |
| 19 | `DELETE` | `/internal/ai/admin/engagement-models/{model_id}` | [Xóa model phân loại chưa dùng](#api-19) |

<a id="api-1"></a>

## 1. GET /internal/ai/admin/usage-policy

### Overview

Đọc cấu hình đang áp dụng; nếu chưa lưu dùng chính sách mặc định.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/usage-policy` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/usage-policy` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/usage-policy` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/usage-policy HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

### Response sample

```json
{
  "configuration": {
    "answer_style": "STANDARD",
    "question_max_chars": 2000,
    "cache_enabled": true,
    "cache_seconds": 604800,
    "max_failovers": 1,
    "matching_requests_per_company_minute": 10,
    "model_max_concurrency": 2
  },
  "server_limits": {
    "chat_output_tokens": 384,
    "summary_output_tokens": 768,
    "matching_output_tokens": 512,
    "engagement_output_tokens": 512,
    "planning_output_tokens": 384,
    "clarification_output_tokens": 128,
    "context_max_chars": 12000,
    "history_max_chars": 3000,
    "document_read_max_calls": 8,
    "document_read_max_chunks": 40,
    "document_read_output_tokens": 768,
    "document_read_max_citations": 16,
    "document_workflow_timeout_seconds": 180
  },
  "limit_rule": "MIN_FUNCTION_MODEL",
  "source": "DEFAULT"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configuration` | Chính sách sử dụng hiện tại | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `configuration.answer_style` | Độ chi tiết của lời đáp | `string` | Bắt buộc | CONCISE, STANDARD, DETAILED | `"STANDARD"` |
| `configuration.question_max_chars` | Độ dài tối đa câu hỏi | `integer` | Bắt buộc | ≥ 50; ≤ 8000 | `2000` |
| `configuration.cache_enabled` | Bật cache câu trả lời | `boolean` | Bắt buộc | Xem Validation | `true` |
| `configuration.cache_seconds` | Thời gian lưu cache, giây | `integer` | Bắt buộc | ≥ 60; ≤ 2592000 | `604800` |
| `configuration.max_failovers` | Số lần chuyển sang model khác tối đa | `integer` | Bắt buộc | ≥ 0; ≤ 5 | `1` |
| `configuration.matching_requests_per_company_minute` | Giới hạn lượt gợi ý cho mỗi doanh nghiệp mỗi phút | `integer` | Bắt buộc | ≥ 1; ≤ 600 | `10` |
| `configuration.model_max_concurrency` | Số yêu cầu đồng thời trên model | `integer` | Bắt buộc | ≥ 1; ≤ 16 | `2` |
| `server_limits` | Giới hạn kỹ thuật chỉ đọc do máy chủ cấu hình | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `server_limits.chat_output_tokens` | Giá trị chat output tokens | `integer` | Bắt buộc | Xem Validation | `384` |
| `server_limits.summary_output_tokens` | Giá trị summary output tokens | `integer` | Bắt buộc | Xem Validation | `768` |
| `server_limits.matching_output_tokens` | Giá trị matching output tokens | `integer` | Bắt buộc | Xem Validation | `512` |
| `server_limits.engagement_output_tokens` | Giá trị engagement output tokens | `integer` | Bắt buộc | Xem Validation | `512` |
| `server_limits.planning_output_tokens` | Giá trị planning output tokens | `integer` | Bắt buộc | Xem Validation | `384` |
| `server_limits.clarification_output_tokens` | Giá trị clarification output tokens | `integer` | Bắt buộc | Xem Validation | `128` |
| `server_limits.context_max_chars` | Giá trị context max chars | `integer` | Bắt buộc | Xem Validation | `12000` |
| `server_limits.history_max_chars` | Giá trị history max chars | `integer` | Bắt buộc | Xem Validation | `3000` |
| `server_limits.document_read_max_calls` | Giá trị document read max calls | `integer` | Bắt buộc | Xem Validation | `8` |
| `server_limits.document_read_max_chunks` | Giá trị document read max chunks | `integer` | Bắt buộc | Xem Validation | `40` |
| `server_limits.document_read_output_tokens` | Giá trị document read output tokens | `integer` | Bắt buộc | Xem Validation | `768` |
| `server_limits.document_read_max_citations` | Giá trị document read max citations | `integer` | Bắt buộc | Xem Validation | `16` |
| `server_limits.document_workflow_timeout_seconds` | Giá trị document workflow timeout seconds | `integer` | Bắt buộc | Xem Validation | `180` |
| `limit_rule` | Quy tắc lấy giới hạn giữa chức năng và model | `string` | Bắt buộc | Xem Validation | `"MIN_FUNCTION_MODEL"` |
| `source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | Xem Validation | `"DEFAULT"` |

### Validation

Chỉ configuration được gửi khi cập nhật. server_limits do môi trường máy chủ quy định và chỉ đọc; source=DEFAULT khi chưa có chính sách, ADMIN_POLICY khi đã lưu. Những trường kỹ thuật cũ được bỏ qua để tương thích client cũ.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-usage-policy-activity.svg)

[Mermaid](diagrams/AdminRouter-usage-policy-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-usage-policy-sequence.svg)

[Mermaid](diagrams/AdminRouter-usage-policy-sequence.mmd)

<a id="api-2"></a>

## 2. PUT /internal/ai/admin/usage-policy

### Overview

Lưu các lựa chọn nghiệp vụ sau khi kiểm tra model đang bật chịu được giới hạn đầu vào/đầu ra của máy chủ.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/internal/ai/admin/usage-policy` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/usage-policy` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/usage-policy` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
PUT /internal/ai/admin/usage-policy HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "configuration": {
    "answer_style": "STANDARD",
    "question_max_chars": 2000,
    "cache_enabled": true,
    "cache_seconds": 604800,
    "max_failovers": 1,
    "matching_requests_per_company_minute": 10,
    "model_max_concurrency": 2
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configuration` | Chính sách sử dụng hiện tại | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `configuration.answer_style` | Độ chi tiết của lời đáp | `string` | Bắt buộc | CONCISE, STANDARD, DETAILED | `"STANDARD"` |
| `configuration.question_max_chars` | Độ dài tối đa câu hỏi | `integer` | Bắt buộc | ≥ 50; ≤ 8000 | `2000` |
| `configuration.cache_enabled` | Bật cache câu trả lời | `boolean` | Bắt buộc | Xem Validation | `true` |
| `configuration.cache_seconds` | Thời gian lưu cache, giây | `integer` | Bắt buộc | ≥ 60; ≤ 2592000 | `604800` |
| `configuration.max_failovers` | Số lần chuyển sang model khác tối đa | `integer` | Bắt buộc | ≥ 0; ≤ 5 | `1` |
| `configuration.matching_requests_per_company_minute` | Giới hạn lượt gợi ý cho mỗi doanh nghiệp mỗi phút | `integer` | Bắt buộc | ≥ 1; ≤ 600 | `10` |
| `configuration.model_max_concurrency` | Số yêu cầu đồng thời trên model | `integer` | Bắt buộc | ≥ 1; ≤ 16 | `2` |

### Response sample

```json
{
  "configuration": {
    "answer_style": "STANDARD",
    "question_max_chars": 2000,
    "cache_enabled": true,
    "cache_seconds": 604800,
    "max_failovers": 1,
    "matching_requests_per_company_minute": 10,
    "model_max_concurrency": 2
  },
  "server_limits": {
    "chat_output_tokens": 384,
    "summary_output_tokens": 768,
    "matching_output_tokens": 512,
    "engagement_output_tokens": 512,
    "planning_output_tokens": 384,
    "clarification_output_tokens": 128,
    "context_max_chars": 12000,
    "history_max_chars": 3000,
    "document_read_max_calls": 8,
    "document_read_max_chunks": 40,
    "document_read_output_tokens": 768,
    "document_read_max_citations": 16,
    "document_workflow_timeout_seconds": 180
  },
  "limit_rule": "MIN_FUNCTION_MODEL",
  "source": "ADMIN_POLICY"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configuration` | Chính sách sử dụng hiện tại | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `configuration.answer_style` | Độ chi tiết của lời đáp | `string` | Bắt buộc | CONCISE, STANDARD, DETAILED | `"STANDARD"` |
| `configuration.question_max_chars` | Độ dài tối đa câu hỏi | `integer` | Bắt buộc | ≥ 50; ≤ 8000 | `2000` |
| `configuration.cache_enabled` | Bật cache câu trả lời | `boolean` | Bắt buộc | Xem Validation | `true` |
| `configuration.cache_seconds` | Thời gian lưu cache, giây | `integer` | Bắt buộc | ≥ 60; ≤ 2592000 | `604800` |
| `configuration.max_failovers` | Số lần chuyển sang model khác tối đa | `integer` | Bắt buộc | ≥ 0; ≤ 5 | `1` |
| `configuration.matching_requests_per_company_minute` | Giới hạn lượt gợi ý cho mỗi doanh nghiệp mỗi phút | `integer` | Bắt buộc | ≥ 1; ≤ 600 | `10` |
| `configuration.model_max_concurrency` | Số yêu cầu đồng thời trên model | `integer` | Bắt buộc | ≥ 1; ≤ 16 | `2` |
| `server_limits` | Giới hạn kỹ thuật chỉ đọc do máy chủ cấu hình | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `server_limits.chat_output_tokens` | Giá trị chat output tokens | `integer` | Bắt buộc | Xem Validation | `384` |
| `server_limits.summary_output_tokens` | Giá trị summary output tokens | `integer` | Bắt buộc | Xem Validation | `768` |
| `server_limits.matching_output_tokens` | Giá trị matching output tokens | `integer` | Bắt buộc | Xem Validation | `512` |
| `server_limits.engagement_output_tokens` | Giá trị engagement output tokens | `integer` | Bắt buộc | Xem Validation | `512` |
| `server_limits.planning_output_tokens` | Giá trị planning output tokens | `integer` | Bắt buộc | Xem Validation | `384` |
| `server_limits.clarification_output_tokens` | Giá trị clarification output tokens | `integer` | Bắt buộc | Xem Validation | `128` |
| `server_limits.context_max_chars` | Giá trị context max chars | `integer` | Bắt buộc | Xem Validation | `12000` |
| `server_limits.history_max_chars` | Giá trị history max chars | `integer` | Bắt buộc | Xem Validation | `3000` |
| `server_limits.document_read_max_calls` | Giá trị document read max calls | `integer` | Bắt buộc | Xem Validation | `8` |
| `server_limits.document_read_max_chunks` | Giá trị document read max chunks | `integer` | Bắt buộc | Xem Validation | `40` |
| `server_limits.document_read_output_tokens` | Giá trị document read output tokens | `integer` | Bắt buộc | Xem Validation | `768` |
| `server_limits.document_read_max_citations` | Giá trị document read max citations | `integer` | Bắt buộc | Xem Validation | `16` |
| `server_limits.document_workflow_timeout_seconds` | Giá trị document workflow timeout seconds | `integer` | Bắt buộc | Xem Validation | `180` |
| `limit_rule` | Quy tắc lấy giới hạn giữa chức năng và model | `string` | Bắt buộc | Xem Validation | `"MIN_FUNCTION_MODEL"` |
| `source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | Xem Validation | `"ADMIN_POLICY"` |

### Validation

Chỉ configuration được gửi khi cập nhật. server_limits do môi trường máy chủ quy định và chỉ đọc; source=DEFAULT khi chưa có chính sách, ADMIN_POLICY khi đã lưu. Những trường kỹ thuật cũ được bỏ qua để tương thích client cũ.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 422 | `AI_MODEL_NOT_CONFIGURED` | Chưa cấu hình model phù hợp. |
| 422 | `AI_USAGE_POLICY_INPUT_EXCEEDS_MODEL` | Câu hỏi và đầu ra vượt cửa sổ ngữ cảnh model. |
| 422 | `AI_USAGE_POLICY_OUTPUT_EXCEEDS_MODEL` | Giới hạn đầu ra máy chủ lớn hơn mức model hỗ trợ. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-update-usage-policy-activity.svg)

[Mermaid](diagrams/AdminRouter-update-usage-policy-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-update-usage-policy-sequence.svg)

[Mermaid](diagrams/AdminRouter-update-usage-policy-sequence.mmd)

<a id="api-3"></a>

## 3. DELETE /internal/ai/admin/providers/{provider_code}

### Overview

Xóa metadata provider nếu không có tham chiếu gói quyền hoặc lịch sử thực thi. Xóa catalog model không xóa file model ở provider.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/internal/ai/admin/providers/{provider_code}` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/providers/{provider_code}` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/providers/{provider_code}` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
DELETE /internal/ai/admin/providers/ollama HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `provider_code` | path | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |

### Response sample

```json
{
  "deleted": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deleted` | Đã xóa tài nguyên | `boolean` | Bắt buộc | Xem Validation | `true` |

### Validation

Provider phải không còn model mới được xóa. Model được nhận diện bằng provider_code (query) và model_code (path).

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ADMIN_PROVIDER_NOT_FOUND` | Không có provider với mã này. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Tài nguyên đang được gói quyền tham chiếu. |
| 409 | `AI_ADMIN_PROVIDER_HAS_MODELS` | Provider vẫn còn model; phải xử lý model trước. |
| 409 | `AI_ADMIN_RESOURCE_IN_USE` | Tài nguyên đã có lịch sử sử dụng hoặc tham chiếu đồng thời. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-delete-provider-activity.svg)

[Mermaid](diagrams/AdminRouter-delete-provider-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-delete-provider-sequence.svg)

[Mermaid](diagrams/AdminRouter-delete-provider-sequence.mmd)

<a id="api-4"></a>

## 4. DELETE /internal/ai/admin/models/{model_code}

### Overview

Xóa metadata model nếu không có tham chiếu gói quyền hoặc lịch sử thực thi. Xóa catalog model không xóa file model ở provider.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/internal/ai/admin/models/{model_code}` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/models/{model_code}` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/models/{model_code}` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
DELETE /internal/ai/admin/models/qwen2.5:3b?provider_code=ollama HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `model_code` | path | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |
| `provider_code` | query | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |

### Response sample

```json
{
  "deleted": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deleted` | Đã xóa tài nguyên | `boolean` | Bắt buộc | Xem Validation | `true` |

### Validation

Provider phải không còn model mới được xóa. Model được nhận diện bằng provider_code (query) và model_code (path).

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ADMIN_MODEL_NOT_FOUND` | Không có model trong provider đã chọn. |
| 404 | `AI_ADMIN_PROVIDER_NOT_FOUND` | Không có provider với mã này. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Tài nguyên đang được gói quyền tham chiếu. |
| 409 | `AI_ADMIN_RESOURCE_IN_USE` | Tài nguyên đã có lịch sử sử dụng hoặc tham chiếu đồng thời. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-delete-model-activity.svg)

[Mermaid](diagrams/AdminRouter-delete-model-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-delete-model-sequence.svg)

[Mermaid](diagrams/AdminRouter-delete-model-sequence.mmd)

<a id="api-5"></a>

## 5. GET /internal/ai/admin/providers

### Overview

Đọc catalog provider đã cấu hình; không kiểm tra kết nối và không gọi model.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/providers` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/providers` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/providers` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/providers HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

### Response sample

```json
[
  {
    "id": "11111111-1111-4111-8111-111111111111",
    "code": "ollama",
    "display_name": "Ollama local",
    "base_url": "http://ollama:11434/v1",
    "is_enabled": true,
    "created_at": "2026-11-22T02:00:00Z",
    "updated_at": "2026-11-22T02:00:00Z"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"ollama"` |
| `[].display_name` | Tên hiển thị | `string` | Bắt buộc | Xem Validation | `"Ollama local"` |
| `[].base_url` | Địa chỉ API provider | `string` | Bắt buộc | Xem Validation | `"http://ollama:11434/v1"` |
| `[].is_enabled` | Giá trị is enabled | `boolean` | Bắt buộc | Xem Validation | `true` |
| `[].created_at` | Thời điểm tạo | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |
| `[].updated_at` | Thời điểm cập nhật | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-providers-activity.svg)

[Mermaid](diagrams/AdminRouter-providers-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-providers-sequence.svg)

[Mermaid](diagrams/AdminRouter-providers-sequence.mmd)

<a id="api-6"></a>

## 6. PUT /internal/ai/admin/providers/{provider_code}

### Overview

Lưu địa chỉ API và trạng thái provider theo provider_code. Metadata không chứa trường mật khẩu hay API key.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/internal/ai/admin/providers/{provider_code}` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/providers/{provider_code}` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/providers/{provider_code}` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
PUT /internal/ai/admin/providers/ollama HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "display_name": "Ollama local",
  "base_url": "http://ollama:11434/v1",
  "is_enabled": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `display_name` | Tên hiển thị | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"Ollama local"` |
| `base_url` | Địa chỉ API provider | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 512 | `"http://ollama:11434/v1"` |
| `is_enabled` | Giá trị is enabled | `boolean` | Bắt buộc | Xem Validation | `true` |
| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `provider_code` | path | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |

### Response sample

```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "code": "ollama",
  "display_name": "Ollama local",
  "base_url": "http://ollama:11434/v1",
  "is_enabled": true,
  "created_at": "2026-11-22T02:00:00Z",
  "updated_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"ollama"` |
| `display_name` | Tên hiển thị | `string` | Bắt buộc | Xem Validation | `"Ollama local"` |
| `base_url` | Địa chỉ API provider | `string` | Bắt buộc | Xem Validation | `"http://ollama:11434/v1"` |
| `is_enabled` | Giá trị is enabled | `boolean` | Bắt buộc | Xem Validation | `true` |
| `created_at` | Thời điểm tạo | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |
| `updated_at` | Thời điểm cập nhật | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

provider_code theo pattern ở path. base_url phải là URL provider được chấp nhận; không nhúng username/password/query/fragment. Lưu provider không đồng nghĩa kết nối đã hoạt động.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_ADMIN_PROVIDER_CONFIGURATION_INVALID` | Địa chỉ provider không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 409 | `AI_ADMIN_CONFIGURATION_CONFLICT` | Cấu hình bị xung đột hoặc thay đổi đồng thời. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-provider-activity.svg)

[Mermaid](diagrams/AdminRouter-provider-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-provider-sequence.svg)

[Mermaid](diagrams/AdminRouter-provider-sequence.mmd)

<a id="api-7"></a>

## 7. GET /internal/ai/admin/models

### Overview

Đọc catalog model trong AI; danh sách này khác danh sách model provider thực tế có sẵn.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/models` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/models` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/models` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/models HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

### Response sample

```json
[
  {
    "id": "33333333-3333-4333-8333-333333333333",
    "provider_id": "11111111-1111-4111-8111-111111111111",
    "code": "qwen2.5:3b",
    "display_name": "Qwen 2.5 3B",
    "provider_model_name": "qwen2.5:3b",
    "model_kind": "CHAT",
    "context_window": 32768,
    "max_output_tokens": 4096,
    "is_enabled": true,
    "created_at": "2026-11-22T02:00:00Z",
    "updated_at": "2026-11-22T02:00:00Z"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `[].provider_id` | ID provider | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"qwen2.5:3b"` |
| `[].display_name` | Tên hiển thị | `string` | Bắt buộc | Xem Validation | `"Qwen 2.5 3B"` |
| `[].provider_model_name` | Tên model tại provider | `string` | Bắt buộc | Xem Validation | `"qwen2.5:3b"` |
| `[].model_kind` | CHAT hoặc EMBEDDING | `string` | Bắt buộc | Xem Validation | `"CHAT"` |
| `[].context_window` | Dung lượng ngữ cảnh của model | `integer` | Bắt buộc | Xem Validation | `32768` |
| `[].max_output_tokens` | Giới hạn token đầu ra model | `integer` | Bắt buộc | Xem Validation | `4096` |
| `[].is_enabled` | Giá trị is enabled | `boolean` | Bắt buộc | Xem Validation | `true` |
| `[].created_at` | Thời điểm tạo | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |
| `[].updated_at` | Thời điểm cập nhật | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-models-activity.svg)

[Mermaid](diagrams/AdminRouter-models-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-models-sequence.svg)

[Mermaid](diagrams/AdminRouter-models-sequence.mmd)

<a id="api-8"></a>

## 8. POST /internal/ai/admin/providers/{provider_code}/test

### Overview

Đọc catalog để chọn provider/model rồi thăm dò giao thức và metadata. Không thực hiện inference, tải model hay thay đổi trạng thái enabled.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/admin/providers/{provider_code}/test` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/providers/{provider_code}/test` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/providers/{provider_code}/test` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/admin/providers/ollama/test HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `provider_code` | path | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |

### Response sample

```json
{
  "success": true,
  "code": "AI_CONNECTION_OK",
  "provider_code": "ollama",
  "model_code": null,
  "model_available": null,
  "model_kind_supported": null,
  "checked_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Kết quả thao tác | `boolean` | Bắt buộc | Xem Validation | `true` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"AI_CONNECTION_OK"` |
| `provider_code` | Mã provider | `string` | Bắt buộc | Xem Validation | `"ollama"` |
| `model_code` | Mã model trong provider | `string / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `model_available` | Provider có model; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `model_kind_supported` | Provider xác nhận hỗ trợ thao tác; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `checked_at` | Thời điểm kiểm tra | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

HTTP 200 vẫn có thể chứa success=false. Đọc code trong JSON để phân biệt AI_CONNECTION_OK, AI_CONNECTION_FAILED, AI_CONNECTION_TIMEOUT, AI_CONNECTION_MODELS_UNSUPPORTED, AI_CONNECTION_RATE_LIMITED, AI_CONNECTION_INVALID_RESPONSE, AI_CONNECTION_CONFIGURATION_INVALID, AI_CONNECTION_MODEL_NOT_FOUND hoặc AI_CONNECTION_MODEL_KIND_UNSUPPORTED theo kết quả thăm dò. model_kind_supported=null nghĩa là chưa xác định.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ADMIN_PROVIDER_NOT_FOUND` | Không có provider với mã này. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-test-provider-activity.svg)

[Mermaid](diagrams/AdminRouter-test-provider-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-test-provider-sequence.svg)

[Mermaid](diagrams/AdminRouter-test-provider-sequence.mmd)

<a id="api-9"></a>

## 9. GET /internal/ai/admin/providers/{provider_code}/available-models

### Overview

Đọc catalog để chọn provider/model rồi thăm dò giao thức và metadata. Không thực hiện inference, tải model hay thay đổi trạng thái enabled.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/providers/{provider_code}/available-models` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/providers/{provider_code}/available-models` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/providers/{provider_code}/available-models` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/providers/ollama/available-models HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `provider_code` | path | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |

### Response sample

```json
{
  "success": true,
  "code": "AI_CONNECTION_OK",
  "provider_code": "ollama",
  "model_code": null,
  "model_available": null,
  "model_kind_supported": null,
  "checked_at": "2026-11-22T02:00:00Z",
  "models": [
    "qwen2.5:3b",
    "nomic-embed-text:latest"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Kết quả thao tác | `boolean` | Bắt buộc | Xem Validation | `true` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"AI_CONNECTION_OK"` |
| `provider_code` | Mã provider | `string` | Bắt buộc | Xem Validation | `"ollama"` |
| `model_code` | Mã model trong provider | `string / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `model_available` | Provider có model; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `model_kind_supported` | Provider xác nhận hỗ trợ thao tác; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `checked_at` | Thời điểm kiểm tra | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |
| `models` | Các model hoặc thống kê theo model | `array<string>` | Bắt buộc | Xem Validation | `["qwen2.5:3b", "nomic-embed-text:latest"]` |

### Validation

HTTP 200 vẫn có thể chứa success=false. Đọc code trong JSON để phân biệt AI_CONNECTION_OK, AI_CONNECTION_FAILED, AI_CONNECTION_TIMEOUT, AI_CONNECTION_MODELS_UNSUPPORTED, AI_CONNECTION_RATE_LIMITED, AI_CONNECTION_INVALID_RESPONSE, AI_CONNECTION_CONFIGURATION_INVALID, AI_CONNECTION_MODEL_NOT_FOUND hoặc AI_CONNECTION_MODEL_KIND_UNSUPPORTED theo kết quả thăm dò. model_kind_supported=null nghĩa là chưa xác định.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ADMIN_PROVIDER_NOT_FOUND` | Không có provider với mã này. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-available-models-activity.svg)

[Mermaid](diagrams/AdminRouter-available-models-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-available-models-sequence.svg)

[Mermaid](diagrams/AdminRouter-available-models-sequence.mmd)

<a id="api-10"></a>

## 10. POST /internal/ai/admin/models/{model_code}/test

### Overview

Đọc catalog để chọn provider/model rồi thăm dò giao thức và metadata. Không thực hiện inference, tải model hay thay đổi trạng thái enabled.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/admin/models/{model_code}/test` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/models/{model_code}/test` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/models/{model_code}/test` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/admin/models/qwen2.5:3b/test HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "provider_code": "ollama"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `provider_code` | Mã provider | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` | `"ollama"` |
| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `model_code` | path | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |

### Response sample

```json
{
  "success": true,
  "code": "AI_CONNECTION_OK",
  "provider_code": "ollama",
  "model_code": "qwen2.5:3b",
  "model_available": true,
  "model_kind_supported": true,
  "checked_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Kết quả thao tác | `boolean` | Bắt buộc | Xem Validation | `true` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"AI_CONNECTION_OK"` |
| `provider_code` | Mã provider | `string` | Bắt buộc | Xem Validation | `"ollama"` |
| `model_code` | Mã model trong provider | `string / null` | Bắt buộc; nhận null | Xem Validation | `"qwen2.5:3b"` |
| `model_available` | Provider có model; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `true` |
| `model_kind_supported` | Provider xác nhận hỗ trợ thao tác; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `true` |
| `checked_at` | Thời điểm kiểm tra | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

HTTP 200 vẫn có thể chứa success=false. Đọc code trong JSON để phân biệt AI_CONNECTION_OK, AI_CONNECTION_FAILED, AI_CONNECTION_TIMEOUT, AI_CONNECTION_MODELS_UNSUPPORTED, AI_CONNECTION_RATE_LIMITED, AI_CONNECTION_INVALID_RESPONSE, AI_CONNECTION_CONFIGURATION_INVALID, AI_CONNECTION_MODEL_NOT_FOUND hoặc AI_CONNECTION_MODEL_KIND_UNSUPPORTED theo kết quả thăm dò. model_kind_supported=null nghĩa là chưa xác định.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ADMIN_MODEL_NOT_FOUND` | Không có model trong provider đã chọn. |
| 404 | `AI_ADMIN_PROVIDER_NOT_FOUND` | Không có provider với mã này. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-test-model-activity.svg)

[Mermaid](diagrams/AdminRouter-test-model-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-test-model-sequence.svg)

[Mermaid](diagrams/AdminRouter-test-model-sequence.mmd)

<a id="api-11"></a>

## 11. PUT /internal/ai/admin/models/{model_code}

### Overview

Lưu model theo cặp provider_code/model_code. Khi provider trả được metadata khả năng model, AI kiểm tra model_kind trước khi lưu.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/internal/ai/admin/models/{model_code}` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/models/{model_code}` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/models/{model_code}` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
PUT /internal/ai/admin/models/qwen2.5:3b HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "provider_code": "ollama",
  "display_name": "Qwen 2.5 3B",
  "provider_model_name": "qwen2.5:3b",
  "model_kind": "CHAT",
  "context_window": 32768,
  "max_output_tokens": 4096,
  "is_enabled": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `provider_code` | Mã provider | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` | `"ollama"` |
| `display_name` | Tên hiển thị | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"Qwen 2.5 3B"` |
| `provider_model_name` | Tên model tại provider | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"qwen2.5:3b"` |
| `model_kind` | CHAT hoặc EMBEDDING | `string` | Bắt buộc | CHAT, EMBEDDING | `"CHAT"` |
| `context_window` | Dung lượng ngữ cảnh của model | `integer / null` | Có thể bỏ qua; nhận null | ≥ 1; ≤ 2147483647 | `32768` |
| `max_output_tokens` | Giới hạn token đầu ra model | `integer / null` | Có thể bỏ qua; nhận null | ≥ 1; ≤ 2147483647 | `4096` |
| `is_enabled` | Giá trị is enabled | `boolean` | Bắt buộc | Xem Validation | `true` |
| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `model_code` | path | `string` | Có | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` |

### Response sample

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "provider_id": "11111111-1111-4111-8111-111111111111",
  "code": "qwen2.5:3b",
  "display_name": "Qwen 2.5 3B",
  "provider_model_name": "qwen2.5:3b",
  "model_kind": "CHAT",
  "context_window": 32768,
  "max_output_tokens": 4096,
  "is_enabled": true,
  "created_at": "2026-11-22T02:00:00Z",
  "updated_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `provider_id` | ID provider | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"qwen2.5:3b"` |
| `display_name` | Tên hiển thị | `string` | Bắt buộc | Xem Validation | `"Qwen 2.5 3B"` |
| `provider_model_name` | Tên model tại provider | `string` | Bắt buộc | Xem Validation | `"qwen2.5:3b"` |
| `model_kind` | CHAT hoặc EMBEDDING | `string` | Bắt buộc | Xem Validation | `"CHAT"` |
| `context_window` | Dung lượng ngữ cảnh của model | `integer` | Bắt buộc | Xem Validation | `32768` |
| `max_output_tokens` | Giới hạn token đầu ra model | `integer` | Bắt buộc | Xem Validation | `4096` |
| `is_enabled` | Giá trị is enabled | `boolean` | Bắt buộc | Xem Validation | `true` |
| `created_at` | Thời điểm tạo | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |
| `updated_at` | Thời điểm cập nhật | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

provider phải tồn tại. max_output_tokens không vượt context_window khi cả hai có giá trị. Model đã có lịch sử không được đổi provider_model_name/model_kind. Không tạo hai mã cùng tên model provider và loại. Provider offline hoặc không có metadata vẫn có thể cấu hình; kiểm tra kết nối bằng API test sau đó. API này không tải file model xuống Ollama.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_ADMIN_MODEL_KIND_UNSUPPORTED` | Provider xác nhận model không hỗ trợ loại được chọn. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ADMIN_PROVIDER_NOT_FOUND` | Không có provider với mã này. |
| 409 | `AI_ADMIN_CONFIGURATION_CONFLICT` | Cấu hình bị xung đột hoặc thay đổi đồng thời. |
| 409 | `AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT` | Model đã dùng không thể đổi tên provider-model hoặc loại model. |
| 409 | `AI_ADMIN_MODEL_KIND_ALREADY_CONFIGURED` | Cặp tên model tại provider và loại đã có mã khác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-model-activity.svg)

[Mermaid](diagrams/AdminRouter-model-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-model-sequence.svg)

[Mermaid](diagrams/AdminRouter-model-sequence.mmd)

<a id="api-12"></a>

## 12. GET /internal/ai/admin/statistics

### Overview

Tổng hợp số yêu cầu thành công/thất bại từ các schema hiệp hội theo model. API không gọi provider.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/statistics` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/statistics` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/statistics` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/statistics HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

### Response sample

```json
{
  "models": [
    {
      "model_id": "33333333-3333-4333-8333-333333333333",
      "provider_code": "ollama",
      "model_code": "qwen2.5:3b",
      "display_name": "Qwen 2.5 3B",
      "requests": 12,
      "succeeded": 10,
      "failed": 2
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `models` | Các model hoặc thống kê theo model | `array<object>` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `models[].model_id` | Giá trị model id | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `models[].provider_code` | Mã provider | `string` | Bắt buộc | Xem Validation | `"ollama"` |
| `models[].model_code` | Mã model trong provider | `string` | Bắt buộc | Xem Validation | `"qwen2.5:3b"` |
| `models[].display_name` | Tên hiển thị | `string` | Bắt buộc | Xem Validation | `"Qwen 2.5 3B"` |
| `models[].requests` | Số yêu cầu | `integer` | Bắt buộc | Xem Validation | `12` |
| `models[].succeeded` | Số thực thi thành công | `integer` | Bắt buộc | Xem Validation | `10` |
| `models[].failed` | Số thực thi thất bại/hủy | `integer` | Bắt buộc | Xem Validation | `2` |

### Validation

Thống kê này theo dữ liệu hiện có; không có bộ lọc tháng trong endpoint.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-statistics-activity.svg)

[Mermaid](diagrams/AdminRouter-statistics-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-statistics-sequence.svg)

[Mermaid](diagrams/AdminRouter-statistics-sequence.mmd)

<a id="api-13"></a>

## 13. GET /internal/ai/admin/tenants/usage

### Overview

Đọc cùng kỳ tháng cho một danh sách hiệp hội nhằm hiển thị bảng thống kê quản trị.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/tenants/usage` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/tenants/usage` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/tenants/usage` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/tenants/usage?tenant_ids=11111111-1111-4111-8111-111111111111&tenant_ids=22222222-2222-4222-8222-222222222222 HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenant_ids` | query | `array<string (uuid)>` | Có | Phần tử ≥ 1; Phần tử ≤ 100 |

### Response sample

```json
{
  "period_start": "2026-10-31T17:00:00Z",
  "period_end": "2026-11-30T17:00:00Z",
  "tenants": [
    {
      "tenant_id": "11111111-1111-4111-8111-111111111111",
      "analyses_used": 3,
      "analyses_limit": 20,
      "succeeded": 5,
      "failed": 1
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `period_start` | Đầu kỳ thống kê, theo tháng Việt Nam | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-10-31T17:00:00Z"` |
| `period_end` | Cuối kỳ, không tính thời điểm này | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-30T17:00:00Z"` |
| `tenants` | Thống kê từng hiệp hội | `array<object>` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `tenants[].tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenants[].analyses_used` | Lượt phân tích thành công qua provider trong tháng | `integer` | Bắt buộc | Xem Validation | `3` |
| `tenants[].analyses_limit` | Hạn mức theo gói, có thể null khi đọc nhiều tenant | `integer` | Bắt buộc | Xem Validation | `20` |
| `tenants[].succeeded` | Số thực thi thành công | `integer` | Bắt buộc | Xem Validation | `5` |
| `tenants[].failed` | Số thực thi thất bại/hủy | `integer` | Bắt buộc | Xem Validation | `1` |

### Validation

Query tên tenant_ids, không phải tenant_id. Gửi 1–100 UUID bằng cách lặp query parameter. Service bỏ các UUID lặp. analyses_limit có thể null khi chưa cấu hình hạn mức của một hiệp hội.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-tenants-usage-activity.svg)

[Mermaid](diagrams/AdminRouter-tenants-usage-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-tenants-usage-sequence.svg)

[Mermaid](diagrams/AdminRouter-tenants-usage-sequence.mmd)

<a id="api-14"></a>

## 14. GET /internal/ai/admin/tenants/{tenant_id}/usage

### Overview

Đọc lượt phân tích đã dùng và kết quả thực thi của hiệp hội trong tháng hiện tại theo múi giờ Việt Nam.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/tenants/{tenant_id}/usage` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/tenants/{tenant_id}/usage` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/tenants/{tenant_id}/usage` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/tenants/11111111-1111-4111-8111-111111111111/usage HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenant_id` | path | `string (uuid)` | Có | UUID hợp lệ nếu kiểu UUID |

### Response sample

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "period_start": "2026-10-31T17:00:00Z",
  "period_end": "2026-11-30T17:00:00Z",
  "analyses_used": 3,
  "analyses_limit": 20,
  "analyses_remaining": 17,
  "succeeded": 5,
  "failed": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `period_start` | Đầu kỳ thống kê, theo tháng Việt Nam | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-10-31T17:00:00Z"` |
| `period_end` | Cuối kỳ, không tính thời điểm này | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-30T17:00:00Z"` |
| `analyses_used` | Lượt phân tích thành công qua provider trong tháng | `integer` | Bắt buộc | Xem Validation | `3` |
| `analyses_limit` | Hạn mức theo gói, có thể null khi đọc nhiều tenant | `integer` | Bắt buộc | Xem Validation | `20` |
| `analyses_remaining` | Số lượt phân tích còn lại | `integer` | Bắt buộc | Xem Validation | `17` |
| `succeeded` | Số thực thi thành công | `integer` | Bắt buộc | Xem Validation | `5` |
| `failed` | Số thực thi thất bại/hủy | `integer` | Bắt buộc | Xem Validation | `1` |

### Validation

analyses_used chỉ tính engagement.analysis SUCCEEDED có resolution PROVIDER. succeeded/failed đếm các khả năng trong tháng. Hạn mức chưa cấu hình trả lỗi.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_USAGE_LIMIT_NOT_CONFIGURED` | Hạn mức sử dụng theo gói chưa được cấu hình. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-usage-activity.svg)

[Mermaid](diagrams/AdminRouter-usage-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-usage-sequence.svg)

[Mermaid](diagrams/AdminRouter-usage-sequence.mmd)

<a id="api-15"></a>

## 15. GET /internal/ai/admin/engagement-models

### Overview

Đọc tối đa 50 model gần nhất, gồm nguồn dữ liệu, thuật toán được chọn, ngưỡng và chỉ số đánh giá.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/engagement-models` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/engagement-models` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/engagement-models` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/engagement-models HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

### Response sample

```json
[
  {
    "id": "33333333-3333-4333-8333-333333333333",
    "model_version": "member-renewal-example-v1",
    "source": "SYNTHETIC",
    "synthetic": true,
    "is_active": false,
    "selected_algorithm": "logistic_regression",
    "threshold": 0.5,
    "trained_threshold": 0.5,
    "threshold_source": "TRAINED",
    "threshold_curve": [
      {
        "threshold": 0.5,
        "precision": 0.75,
        "recall": 0.66
      }
    ],
    "metrics": {
      "logistic_regression": {
        "test": {
          "auc": 0.8,
          "f1": 0.7,
          "precision": 0.75,
          "recall": 0.66
        }
      }
    },
    "parameters": {
      "companies": 400,
      "observations_per_company": 5,
      "seed": 20261108,
      "lr_c": 1.0,
      "rf_trees": 150,
      "rf_max_depth": 6,
      "rf_min_samples_leaf": 5,
      "target_precision": 0.6,
      "minimum_recall": 0.5,
      "maximum_flagged_share": 0.4
    },
    "training_rows": 1600,
    "positive_rows": 500,
    "created_by_account_id": "22222222-2222-4222-8222-222222222222",
    "trained_at": "2026-11-22T02:00:00Z"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `[].model_version` | Phiên bản model | `string` | Bắt buộc | Xem Validation | `"member-renewal-example-v1"` |
| `[].source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | Xem Validation | `"SYNTHETIC"` |
| `[].synthetic` | Huấn luyện bằng dữ liệu mô phỏng | `boolean` | Bắt buộc | Xem Validation | `true` |
| `[].is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `false` |
| `[].selected_algorithm` | Thuật toán được chọn sau đánh giá | `string` | Bắt buộc | Xem Validation | `"logistic_regression"` |
| `[].threshold` | Ngưỡng cảnh báo | `number` | Bắt buộc | Xem Validation | `0.5` |
| `[].trained_threshold` | Ngưỡng do huấn luyện đề xuất | `number` | Bắt buộc | Xem Validation | `0.5` |
| `[].threshold_source` | TRAINED hoặc MANUAL | `string` | Bắt buộc | Xem Validation | `"TRAINED"` |
| `[].threshold_curve` | Các điểm so sánh ngưỡng | `array<object>` | Bắt buộc | Xem Validation | `[{"threshold": 0.5, "precision": 0.75, "recall": 0.66}]` |
| `[].metrics` | Kết quả đánh giá từng thuật toán | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `[].parameters` | Các tham số huấn luyện | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `[].training_rows` | Số dòng huấn luyện | `integer` | Bắt buộc | Xem Validation | `1600` |
| `[].positive_rows` | Số mẫu không gia hạn | `integer` | Bắt buộc | Xem Validation | `500` |
| `[].created_by_account_id` | ID người tạo model | `string (uuid) / null` | Bắt buộc; nhận null | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `[].trained_at` | Thời gian huấn luyện | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

Không trả các cây hoặc hệ số artifact huấn luyện.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-engagement-models-activity.svg)

[Mermaid](diagrams/AdminRouter-engagement-models-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-engagement-models-sequence.svg)

[Mermaid](diagrams/AdminRouter-engagement-models-sequence.mmd)

<a id="api-16"></a>

## 16. POST /internal/ai/admin/engagement-models/train

### Overview

Huấn luyện cả Logistic Regression và Random Forest từ dữ liệu mô phỏng hoặc CSV quan sát thực tế, đánh giá và lưu model.

Huấn luyện diễn ra trong luồng nền của request và trả kết quả trực tiếp khi xong; không có mã job để polling.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/admin/engagement-models/train` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/engagement-models/train` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/engagement-models/train` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Body huấn luyện có giới hạn tối thiểu 2 MiB + 4096 byte. `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/admin/engagement-models/train HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "source": "SYNTHETIC",
  "actor_account_id": "22222222-2222-4222-8222-222222222222",
  "activate": false,
  "parameters": {
    "companies": 400,
    "observations_per_company": 5,
    "seed": 20261108,
    "lr_c": 1.0,
    "rf_trees": 150,
    "rf_max_depth": 6,
    "rf_min_samples_leaf": 5,
    "target_precision": 0.6,
    "minimum_recall": 0.5,
    "maximum_flagged_share": 0.4
  },
  "csv": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | SYNTHETIC, OBSERVED | `"SYNTHETIC"` |
| `actor_account_id` | ID quản trị viên yêu cầu huấn luyện | `string (uuid)` | Bắt buộc | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `activate` | Kích hoạt ngay sau huấn luyện | `boolean` | Có thể bỏ qua | Mặc định `false` | `false` |
| `parameters` | Các tham số huấn luyện | `object` | Có thể bỏ qua | Xem Validation | `Xem JSON mẫu` |
| `parameters.companies` | Số doanh nghiệp mô phỏng | `integer` | Có thể bỏ qua | ≥ 50; ≤ 2000; Mặc định `400` | `400` |
| `parameters.observations_per_company` | Số quan sát mỗi doanh nghiệp mô phỏng | `integer` | Có thể bỏ qua | ≥ 1; ≤ 10; Mặc định `5` | `5` |
| `parameters.seed` | Seed tái lập dữ liệu | `integer` | Có thể bỏ qua | ≥ 1; ≤ 2147483647; Mặc định `20261108` | `20261108` |
| `parameters.lr_c` | Tham số C của Logistic Regression | `number` | Có thể bỏ qua | ≥ 0.01; ≤ 100; Mặc định `1.0` | `1.0` |
| `parameters.rf_trees` | Số cây Random Forest | `integer` | Có thể bỏ qua | ≥ 10; ≤ 500; Mặc định `150` | `150` |
| `parameters.rf_max_depth` | Độ sâu tối đa cây | `integer` | Có thể bỏ qua | ≥ 2; ≤ 12; Mặc định `6` | `6` |
| `parameters.rf_min_samples_leaf` | Số mẫu tối thiểu ở lá | `integer` | Có thể bỏ qua | ≥ 1; ≤ 50; Mặc định `5` | `5` |
| `parameters.target_precision` | Precision mục tiêu | `number` | Có thể bỏ qua | ≥ 0.05; ≤ 0.95; Mặc định `0.6` | `0.6` |
| `parameters.minimum_recall` | Recall tối thiểu | `number` | Có thể bỏ qua | ≥ 0.05; ≤ 0.95; Mặc định `0.5` | `0.5` |
| `parameters.maximum_flagged_share` | Tỷ lệ cảnh báo tối đa | `number` | Có thể bỏ qua | ≥ 0.05; ≤ 0.95; Mặc định `0.4` | `0.4` |
| `csv` | Chuỗi CSV kết quả gia hạn quan sát thực tế | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 2000000 | `null` |

### Response sample

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "model_version": "member-renewal-example-v1",
  "source": "SYNTHETIC",
  "synthetic": true,
  "is_active": false,
  "selected_algorithm": "logistic_regression",
  "threshold": 0.5,
  "trained_threshold": 0.5,
  "threshold_source": "TRAINED",
  "threshold_curve": [
    {
      "threshold": 0.5,
      "precision": 0.75,
      "recall": 0.66
    }
  ],
  "metrics": {
    "logistic_regression": {
      "test": {
        "auc": 0.8,
        "f1": 0.7,
        "precision": 0.75,
        "recall": 0.66
      }
    }
  },
  "parameters": {
    "companies": 400,
    "observations_per_company": 5,
    "seed": 20261108,
    "lr_c": 1.0,
    "rf_trees": 150,
    "rf_max_depth": 6,
    "rf_min_samples_leaf": 5,
    "target_precision": 0.6,
    "minimum_recall": 0.5,
    "maximum_flagged_share": 0.4
  },
  "training_rows": 1600,
  "positive_rows": 500,
  "created_by_account_id": "22222222-2222-4222-8222-222222222222",
  "trained_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `model_version` | Phiên bản model | `string` | Bắt buộc | Xem Validation | `"member-renewal-example-v1"` |
| `source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | Xem Validation | `"SYNTHETIC"` |
| `synthetic` | Huấn luyện bằng dữ liệu mô phỏng | `boolean` | Bắt buộc | Xem Validation | `true` |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `false` |
| `selected_algorithm` | Thuật toán được chọn sau đánh giá | `string` | Bắt buộc | Xem Validation | `"logistic_regression"` |
| `threshold` | Ngưỡng cảnh báo | `number` | Bắt buộc | Xem Validation | `0.5` |
| `trained_threshold` | Ngưỡng do huấn luyện đề xuất | `number` | Bắt buộc | Xem Validation | `0.5` |
| `threshold_source` | TRAINED hoặc MANUAL | `string` | Bắt buộc | Xem Validation | `"TRAINED"` |
| `threshold_curve` | Các điểm so sánh ngưỡng | `array<object>` | Bắt buộc | Xem Validation | `[{"threshold": 0.5, "precision": 0.75, "recall": 0.66}]` |
| `metrics` | Kết quả đánh giá từng thuật toán | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `parameters` | Các tham số huấn luyện | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `training_rows` | Số dòng huấn luyện | `integer` | Bắt buộc | Xem Validation | `1600` |
| `positive_rows` | Số mẫu không gia hạn | `integer` | Bắt buộc | Xem Validation | `500` |
| `created_by_account_id` | ID người tạo model | `string (uuid) / null` | Bắt buộc; nhận null | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `trained_at` | Thời gian huấn luyện | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

SYNTHETIC phải bỏ csv hoặc gửi null. OBSERVED bắt buộc csv; cần đủ dữ liệu doanh nghiệp/kết quả để huấn luyện. CSV cần company_key, events_attended, community_participations, b2b_posts_published, b2b_connections_made, previous_total, days_to_term_end, non_renewal, observed_on, outcome_source. non_renewal là 0/1; observed_on định dạng YYYY-MM-DD; outcome_source=PAID_MEMBERSHIP_TERMS_V1; tối đa 50000 dòng. Body của API này được nâng giới hạn tối thiểu lên 2 MiB + 4096 byte; csv trong DTO tối đa 2000000 ký tự. activate=true thay model hoạt động hiện tại sau khi huấn luyện thành công. Dữ liệu mô phỏng dùng để thử nghiệm, cần đọc synthetic trước khi diễn giải chất lượng.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_ENGAGEMENT_INVALID_INPUT` | Snapshot, bộ đếm, CSV hoặc tham số huấn luyện không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-train-engagement-model-activity.svg)

[Mermaid](diagrams/AdminRouter-train-engagement-model-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-train-engagement-model-sequence.svg)

[Mermaid](diagrams/AdminRouter-train-engagement-model-sequence.mmd)

<a id="api-17"></a>

## 17. POST /internal/ai/admin/engagement-models/{model_id}/activate

### Overview

Kiểm tra artifact và đặt model được chọn làm model phân loại hoạt động; ngừng các model đang hoạt động khác.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/admin/engagement-models/{model_id}/activate` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/engagement-models/{model_id}/activate` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/engagement-models/{model_id}/activate` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/admin/engagement-models/11111111-1111-4111-8111-111111111111/activate HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `model_id` | path | `string (uuid)` | Có | UUID hợp lệ nếu kiểu UUID |

### Response sample

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "model_version": "member-renewal-example-v1",
  "source": "SYNTHETIC",
  "synthetic": true,
  "is_active": true,
  "selected_algorithm": "logistic_regression",
  "threshold": 0.5,
  "trained_threshold": 0.5,
  "threshold_source": "TRAINED",
  "threshold_curve": [
    {
      "threshold": 0.5,
      "precision": 0.75,
      "recall": 0.66
    }
  ],
  "metrics": {
    "logistic_regression": {
      "test": {
        "auc": 0.8,
        "f1": 0.7,
        "precision": 0.75,
        "recall": 0.66
      }
    }
  },
  "parameters": {
    "companies": 400,
    "observations_per_company": 5,
    "seed": 20261108,
    "lr_c": 1.0,
    "rf_trees": 150,
    "rf_max_depth": 6,
    "rf_min_samples_leaf": 5,
    "target_precision": 0.6,
    "minimum_recall": 0.5,
    "maximum_flagged_share": 0.4
  },
  "training_rows": 1600,
  "positive_rows": 500,
  "created_by_account_id": "22222222-2222-4222-8222-222222222222",
  "trained_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `model_version` | Phiên bản model | `string` | Bắt buộc | Xem Validation | `"member-renewal-example-v1"` |
| `source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | Xem Validation | `"SYNTHETIC"` |
| `synthetic` | Huấn luyện bằng dữ liệu mô phỏng | `boolean` | Bắt buộc | Xem Validation | `true` |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `true` |
| `selected_algorithm` | Thuật toán được chọn sau đánh giá | `string` | Bắt buộc | Xem Validation | `"logistic_regression"` |
| `threshold` | Ngưỡng cảnh báo | `number` | Bắt buộc | Xem Validation | `0.5` |
| `trained_threshold` | Ngưỡng do huấn luyện đề xuất | `number` | Bắt buộc | Xem Validation | `0.5` |
| `threshold_source` | TRAINED hoặc MANUAL | `string` | Bắt buộc | Xem Validation | `"TRAINED"` |
| `threshold_curve` | Các điểm so sánh ngưỡng | `array<object>` | Bắt buộc | Xem Validation | `[{"threshold": 0.5, "precision": 0.75, "recall": 0.66}]` |
| `metrics` | Kết quả đánh giá từng thuật toán | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `parameters` | Các tham số huấn luyện | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `training_rows` | Số dòng huấn luyện | `integer` | Bắt buộc | Xem Validation | `1600` |
| `positive_rows` | Số mẫu không gia hạn | `integer` | Bắt buộc | Xem Validation | `500` |
| `created_by_account_id` | ID người tạo model | `string (uuid) / null` | Bắt buộc; nhận null | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `trained_at` | Thời gian huấn luyện | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

Model phải tồn tại và có artifact hợp lệ. Thao tác không huấn luyện lại.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_ENGAGEMENT_INVALID_INPUT` | Snapshot, bộ đếm, CSV hoặc tham số huấn luyện không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ENGAGEMENT_MODEL_NOT_FOUND` | Không tìm thấy model huấn luyện. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-activate-engagement-model-activity.svg)

[Mermaid](diagrams/AdminRouter-activate-engagement-model-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-activate-engagement-model-sequence.svg)

[Mermaid](diagrams/AdminRouter-activate-engagement-model-sequence.mmd)

<a id="api-18"></a>

## 18. PUT /internal/ai/admin/engagement-models/{model_id}/threshold

### Overview

Lưu ngưỡng cảnh báo thủ công hoặc phục hồi ngưỡng được đề xuất lúc huấn luyện.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/internal/ai/admin/engagement-models/{model_id}/threshold` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/engagement-models/{model_id}/threshold` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/engagement-models/{model_id}/threshold` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
PUT /internal/ai/admin/engagement-models/11111111-1111-4111-8111-111111111111/threshold HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "threshold": 0.5
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `threshold` | Ngưỡng cảnh báo | `number / null` | Có thể bỏ qua; nhận null | ≥ 0.05; ≤ 0.95 | `0.5` |
| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `model_id` | path | `string (uuid)` | Có | UUID hợp lệ nếu kiểu UUID |

### Response sample

```json
{
  "id": "33333333-3333-4333-8333-333333333333",
  "model_version": "member-renewal-example-v1",
  "source": "SYNTHETIC",
  "synthetic": true,
  "is_active": false,
  "selected_algorithm": "logistic_regression",
  "threshold": 0.6,
  "trained_threshold": 0.5,
  "threshold_source": "MANUAL",
  "threshold_curve": [
    {
      "threshold": 0.5,
      "precision": 0.75,
      "recall": 0.66
    }
  ],
  "metrics": {
    "logistic_regression": {
      "test": {
        "auc": 0.8,
        "f1": 0.7,
        "precision": 0.75,
        "recall": 0.66
      }
    }
  },
  "parameters": {
    "companies": 400,
    "observations_per_company": 5,
    "seed": 20261108,
    "lr_c": 1.0,
    "rf_trees": 150,
    "rf_max_depth": 6,
    "rf_min_samples_leaf": 5,
    "target_precision": 0.6,
    "minimum_recall": 0.5,
    "maximum_flagged_share": 0.4
  },
  "training_rows": 1600,
  "positive_rows": 500,
  "created_by_account_id": "22222222-2222-4222-8222-222222222222",
  "trained_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | ID tài nguyên | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `model_version` | Phiên bản model | `string` | Bắt buộc | Xem Validation | `"member-renewal-example-v1"` |
| `source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | Xem Validation | `"SYNTHETIC"` |
| `synthetic` | Huấn luyện bằng dữ liệu mô phỏng | `boolean` | Bắt buộc | Xem Validation | `true` |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `false` |
| `selected_algorithm` | Thuật toán được chọn sau đánh giá | `string` | Bắt buộc | Xem Validation | `"logistic_regression"` |
| `threshold` | Ngưỡng cảnh báo | `number` | Bắt buộc | Xem Validation | `0.6` |
| `trained_threshold` | Ngưỡng do huấn luyện đề xuất | `number` | Bắt buộc | Xem Validation | `0.5` |
| `threshold_source` | TRAINED hoặc MANUAL | `string` | Bắt buộc | Xem Validation | `"MANUAL"` |
| `threshold_curve` | Các điểm so sánh ngưỡng | `array<object>` | Bắt buộc | Xem Validation | `[{"threshold": 0.5, "precision": 0.75, "recall": 0.66}]` |
| `metrics` | Kết quả đánh giá từng thuật toán | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `parameters` | Các tham số huấn luyện | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `training_rows` | Số dòng huấn luyện | `integer` | Bắt buộc | Xem Validation | `1600` |
| `positive_rows` | Số mẫu không gia hạn | `integer` | Bắt buộc | Xem Validation | `500` |
| `created_by_account_id` | ID người tạo model | `string (uuid) / null` | Bắt buộc; nhận null | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `trained_at` | Thời gian huấn luyện | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

threshold 0.05–0.95; gửi null hoặc bỏ trường để phục hồi trained_threshold, threshold_source=TRAINED.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ENGAGEMENT_MODEL_NOT_FOUND` | Không tìm thấy model huấn luyện. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-engagement-model-threshold-activity.svg)

[Mermaid](diagrams/AdminRouter-engagement-model-threshold-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-engagement-model-threshold-sequence.svg)

[Mermaid](diagrams/AdminRouter-engagement-model-threshold-sequence.mmd)

<a id="api-19"></a>

## 19. DELETE /internal/ai/admin/engagement-models/{model_id}

### Overview

Xóa model huấn luyện khỏi lịch sử quản lý nếu nó đang không hoạt động.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/internal/ai/admin/engagement-models/{model_id}` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/engagement-models/{model_id}` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/engagement-models/{model_id}` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
DELETE /internal/ai/admin/engagement-models/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `model_id` | path | `string (uuid)` | Có | UUID hợp lệ nếu kiểu UUID |

### Response sample

```json
{
  "deleted": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deleted` | Đã xóa tài nguyên | `boolean` | Bắt buộc | Xem Validation | `true` |

### Validation

Không xóa model đang hoạt động. Kết quả phân loại lịch sử ở service sở hữu giữ nhãn phiên bản đã sử dụng.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_ENGAGEMENT_MODEL_NOT_FOUND` | Không tìm thấy model huấn luyện. |
| 409 | `AI_ENGAGEMENT_MODEL_IN_USE` | Không thể xóa model đang hoạt động. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/AdminRouter-delete-engagement-model-activity.svg)

[Mermaid](diagrams/AdminRouter-delete-engagement-model-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-delete-engagement-model-sequence.svg)

[Mermaid](diagrams/AdminRouter-delete-engagement-model-sequence.mmd)
