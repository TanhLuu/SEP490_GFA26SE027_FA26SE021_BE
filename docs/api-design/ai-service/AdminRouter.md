# AdminRouter

## Cấu hình dùng chung (12/12/2026)

SA quản lý provider/model, chọn một CHAT và một EMBEDDING dùng chung qua Platform. Gói không chọn model. Xem [vận hành và hợp đồng hiện tại](../../AI-MODEL-RUNTIME.md).

GET runtime trả configured, code, version, chat, embedding, default_provider_base_url (Platform chuyển camelCase). PUT runtime nhận chat/embedding gồm provider_code/model_code, expected_version và embedding_reindex_confirmed. Backend probe trước khi lưu; version cũ trả 409, model không hợp lệ hoặc không kết nối được trả 422. Đổi embedding cần xác nhận tạo vector mới trong nền. Cặp dùng chung không thể tắt/xóa/thay danh tính khi đang chọn.

Cặp model lưu trong ai_runtime_models. Các giá trị cách trả lời, độ dài, cache và tần suất B2B do máy chủ quản lý; không có API chính sách sử dụng hoặc ngân sách chỉ xem.


API nội bộ dành cho vận hành catalog và model phân loại. SA không sửa provider/model qua Platform. GET `/internal/ai/admin/runtime` trả cặp model dùng chung, source DEPLOYMENT và trạng thái cấu hình; không thực hiện inference. Chính sách sử dụng chỉ đọc từ triển khai.

JSON, ID, token và chỉ số dưới đây là ví dụ minh họa cấu trúc; không phải kết quả chạy API. Thay bằng dữ liệu thực tế đã được service sở hữu kiểm tra.

[Hướng dẫn tích hợp và mục lục AI](README.md)

## Mục lục API

| # | Method | Route | Chức năng |
| --- | --- | --- | --- |
| 3 | `DELETE` | `/internal/ai/admin/providers/{provider_code}` | [Xóa provider](#api-3) |
| 4 | `DELETE` | `/internal/ai/admin/models/{model_code}` | [Xóa model](#api-4) |
| 5 | `GET` | `/internal/ai/admin/providers` | [Danh sách provider](#api-5) |
| 6 | `PUT` | `/internal/ai/admin/providers/{provider_code}` | [Tạo hoặc cập nhật provider](#api-6) |
| 7 | `GET` | `/internal/ai/admin/models` | [Danh sách model đã đăng ký](#api-7) |
| 8 | `POST` | `/internal/ai/admin/providers/{provider_code}/test` | [Kiểm tra kết nối provider](#api-8) |
| 9 | `GET` | `/internal/ai/admin/providers/{provider_code}/available-models` | [Các model provider có sẵn](#api-9) |
| 10 | `POST` | `/internal/ai/admin/models/{model_code}/test` | [Kiểm tra model tại provider](#api-10) |
| 11 | `PUT` | `/internal/ai/admin/models/{model_code}` | [Tạo hoặc cập nhật model](#api-11) |
| 13 | `GET` | `/internal/ai/admin/tenants/usage` | [Thống kê sử dụng nhiều hiệp hội](#api-13) |
| 14 | `GET` | `/internal/ai/admin/tenants/{tenant_id}/usage` | [Hạn mức và sử dụng của một hiệp hội](#api-14) |
| 15 | `GET` | `/internal/ai/admin/engagement-model` | [Model phân loại đang dùng](#api-15) |

<a id="api-1"></a>

## 3. DELETE /internal/ai/admin/providers/{provider_code}

### Overview

Xóa provider khi không còn model nào và không được chọn trong cấu hình dùng chung. Không ảnh hưởng máy chủ của provider.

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
| 409 | `AI_ADMIN_RESOURCE_IN_USE` | Tài nguyên vừa được dùng trong lúc xóa; thử lại. |
| 409 | `AI_ADMIN_PROVIDER_HAS_MODELS` | Provider vẫn còn model; phải xử lý model trước. |
| 409 | `AI_ADMIN_RESOURCE_IN_USE` | Tài nguyên vừa được dùng trong lúc xóa; thử lại. |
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

Xóa model khi model không được chọn trong cấu hình dùng chung. Với model EMBEDDING, vector do model đó tạo ở mọi hiệp hội bị xóa cùng lúc; số lượt đã dùng và lịch sử hỏi đáp được giữ. Không xóa file model ở provider.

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
| 409 | `AI_ADMIN_RESOURCE_IN_USE` | Tài nguyên vừa được dùng trong lúc xóa; thử lại. |
| 409 | `AI_ADMIN_RESOURCE_IN_USE` | Tài nguyên vừa được dùng trong lúc xóa; thử lại. |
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
    "max_concurrency": 2,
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
| `[].max_concurrency` | Số yêu cầu máy chủ model chạy cùng lúc | `integer` | Bắt buộc | ≥ 1; ≤ 16 | `2` |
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
  "is_enabled": true,
  "max_concurrency": 2
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `display_name` | Tên hiển thị | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"Ollama local"` |
| `base_url` | Địa chỉ API provider | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 512 | `"http://ollama:11434/v1"` |
| `is_enabled` | Giá trị is enabled | `boolean` | Bắt buộc | Xem Validation | `true` |
| `max_concurrency` | Số yêu cầu máy chủ model chạy cùng lúc (bằng OLLAMA_NUM_PARALLEL); nhà cung cấp cùng địa chỉ dùng chung | `integer` | Bắt buộc | ≥ 1; ≤ 16 | `2` |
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
  "max_concurrency": 2,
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
| `max_concurrency` | Số yêu cầu máy chủ model chạy cùng lúc (bằng OLLAMA_NUM_PARALLEL); nhà cung cấp cùng địa chỉ dùng chung | `integer` | Bắt buộc | ≥ 1; ≤ 16 | `2` |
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
| 409 | `AI_RUNTIME_RESOURCE_IN_USE` | Nhà cung cấp đang được chọn trong cấu hình dùng chung. |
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
  "model_kind_supported": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Kết quả thao tác | `boolean` | Bắt buộc | Xem Validation | `true` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"AI_CONNECTION_OK"` |
| `model_kind_supported` | Provider xác nhận hỗ trợ thao tác; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `null` |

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
  "model_kind_supported": null,
  "models": [
    "qwen2.5:3b",
    "qwen3-embedding:0.6b"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Kết quả thao tác | `boolean` | Bắt buộc | Xem Validation | `true` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"AI_CONNECTION_OK"` |
| `model_kind_supported` | Provider xác nhận hỗ trợ thao tác; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `models` | Các model hoặc thống kê theo model | `array<string>` | Bắt buộc | Xem Validation | `["qwen2.5:3b", "qwen3-embedding:0.6b"]` |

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
  "model_kind_supported": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Kết quả thao tác | `boolean` | Bắt buộc | Xem Validation | `true` |
| `code` | Mã provider/model hoặc mã kết quả/lỗi tùy response | `string` | Bắt buộc | Xem Validation | `"AI_CONNECTION_OK"` |
| `model_kind_supported` | Provider xác nhận hỗ trợ thao tác; null nếu chưa xác định | `boolean / null` | Bắt buộc; nhận null | Xem Validation | `true` |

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
| 409 | `AI_RUNTIME_RESOURCE_IN_USE` | Mô hình đang được chọn trong cấu hình dùng chung. |
| 400 | `AI_ADMIN_CONTEXT_WINDOW_EXCEEDS_SERVER` | `context_window` vượt `AI_MODEL_CONTEXT_WINDOW_MAX` (OLLAMA_CONTEXT_LENGTH, mặc định 8192); để trống thì nhận mức này. |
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
      "analyses_limit": 20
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
  "analyses_remaining": 17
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

### Validation

analyses_used chỉ tính engagement.analysis SUCCEEDED có resolution PROVIDER. Hạn mức chưa cấu hình trả lỗi.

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

## 15. GET /internal/ai/admin/engagement-model

### Overview

Đọc model phân loại đi kèm ứng dụng (file `renewal_model.json`): nguồn dữ liệu, ngưỡng đề xuất và chỉ số đánh giá. Model được huấn luyện ngoài hệ thống; không có API huấn luyện, kích hoạt hay xóa.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/internal/ai/admin/engagement-model` |
| URL Compose Development | `http://localhost:5901/internal/ai/admin/engagement-model` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/admin/engagement-model` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist. Thêm allowlist admin; Platform dùng khóa entitlement quản trị. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
GET /internal/ai/admin/engagement-model HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
```

Không có body.

### Response sample

```json
{
  "model_version": "member-renewal-example-v1",
  "source": "SYNTHETIC",
  "synthetic": true,
  "threshold": 0.5,
  "threshold_curve": [
    {
      "threshold": 0.5,
      "precision": 0.75,
      "recall": 0.66
    }
  ],
  "metrics": {
    "test": {
      "auc": 0.8,
      "f1": 0.7,
      "precision": 0.75,
      "recall": 0.66
    }
  },
  "parameters": {
    "companies": 400,
    "observations_per_company": 5,
    "seed": 20261108,
    "lr_c": 1.0,
    "target_precision": 0.6,
    "minimum_recall": 0.5,
    "maximum_flagged_share": 0.4
  },
  "training_rows": 1600,
  "positive_rows": 500,
  "trained_at": "2026-11-22T02:00:00Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `model_version` | Phiên bản model | `string` | Bắt buộc | Xem Validation | `"member-renewal-example-v1"` |
| `source` | Nguồn chính sách hoặc nguồn dữ liệu huấn luyện | `string` | Bắt buộc | Xem Validation | `"SYNTHETIC"` |
| `synthetic` | Huấn luyện bằng dữ liệu mô phỏng | `boolean` | Bắt buộc | Xem Validation | `true` |
| `threshold` | Ngưỡng do huấn luyện đề xuất | `number` | Bắt buộc | Xem Validation | `0.5` |
| `threshold_curve` | Các điểm so sánh ngưỡng | `array<object>` | Bắt buộc | Xem Validation | `[{"threshold": 0.5, "precision": 0.75, "recall": 0.66}]` |
| `metrics` | Kết quả đánh giá của model | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `parameters` | Các tham số huấn luyện | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `training_rows` | Số dòng huấn luyện | `integer` | Bắt buộc | Xem Validation | `1600` |
| `positive_rows` | Số mẫu không gia hạn | `integer` | Bắt buộc | Xem Validation | `500` |
| `trained_at` | Thời gian huấn luyện | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |

### Validation

Không trả hệ số artifact huấn luyện.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_ADMIN_FORBIDDEN` | Caller chưa được cấp quyền quản trị AI hoặc dùng sai khóa quản trị Platform. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 503 | `AI_ENGAGEMENT_MODEL_UNAVAILABLE` | File model thiếu hoặc không hợp lệ. |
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

![Activity Diagram](diagrams/AdminRouter-engagement-model-activity.svg)

[Mermaid](diagrams/AdminRouter-engagement-model-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AdminRouter-engagement-model-sequence.svg)

[Mermaid](diagrams/AdminRouter-engagement-model-sequence.mmd)
