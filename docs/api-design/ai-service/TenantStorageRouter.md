# TenantStorageRouter

Platform chuẩn bị và đọc trạng thái lưu trữ AI của hiệp hội.

JSON, ID, token và chỉ số dưới đây là ví dụ minh họa cấu trúc; không phải kết quả chạy API. Thay bằng dữ liệu thực tế đã được service sở hữu kiểm tra.

[Hướng dẫn tích hợp và mục lục AI](README.md)

## Mục lục API

| # | Method | Route | Chức năng |
| --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/tenant-storage/{tenant_id}` | [Chuẩn bị lưu trữ hiệp hội](#api-1) |
| 2 | `GET` | `/api/internal/tenant-storage/{tenant_id}` | [Đọc trạng thái lưu trữ hiệp hội](#api-2) |

<a id="api-1"></a>

## 1. POST /api/internal/tenant-storage/{tenant_id}

### Overview

Platform gọi trước khi kích hoạt hiệp hội. Chế độ SHARED đã sẵn sàng; chế độ ISOLATED tạo hoặc nâng cấp schema và chỉ trả READY sau khi hoàn tất.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/tenant-storage/{tenant_id}` |
| URL Compose Development | `http://localhost:5901/api/internal/tenant-storage/{tenant_id}` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/api/internal/tenant-storage/{tenant_id}` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Platform machine JWT riêng: sub/service=platform-tenant-service, audience=ai-service, scope chứa ai.tenant-storage.manage, tenant_id ký trong token khớp path. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

### Request sample

```http
POST /api/internal/tenant-storage/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer PLATFORM_STORAGE_JWT
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenant_id` | path | `string (uuid)` | Có | UUID hợp lệ nếu kiểu UUID |

### Response sample

POST trả SHARED hoặc READY theo kiểu lưu trữ; GET trả MISSING, PROVISIONING, READY hoặc FAILED; failure_code=null nếu không có lỗi.

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "status": "READY"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái kết quả | `string` | Bắt buộc | Xem Validation | `"READY"` |

### Validation

tenant_id path phải khác UUID rỗng. JWT RS256 dùng cấu hình AI_PLATFORM_STORAGE_* và có thời hạn tối đa 300 giây. Các API này không yêu cầu X-Correlation-Id hay Idempotency-Key; correlation nếu có sẽ được đưa vào response lỗi. POST không có body và có thể gọi lại.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_TENANT_STORAGE_UNAVAILABLE` | Không thể đọc, tạo hoặc nâng cấp lưu trữ hiệp hội. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/TenantStorageRouter-ensure-storage-activity.svg)

[Mermaid](diagrams/TenantStorageRouter-ensure-storage-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/TenantStorageRouter-ensure-storage-sequence.svg)

[Mermaid](diagrams/TenantStorageRouter-ensure-storage-sequence.mmd)

<a id="api-2"></a>

## 2. GET /api/internal/tenant-storage/{tenant_id}

### Overview

Platform đọc registry để hiển thị trạng thái lưu trữ. Thao tác chỉ đọc, không tạo schema.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/tenant-storage/{tenant_id}` |
| URL Compose Development | `http://localhost:5901/api/internal/tenant-storage/{tenant_id}` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/api/internal/tenant-storage/{tenant_id}` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Platform machine JWT riêng: sub/service=platform-tenant-service, audience=ai-service, scope chứa ai.tenant-storage.manage, tenant_id ký trong token khớp path. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

### Request sample

```http
GET /api/internal/tenant-storage/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer PLATFORM_STORAGE_JWT
```

Không có body.

| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenant_id` | path | `string (uuid)` | Có | UUID hợp lệ nếu kiểu UUID |

### Response sample

POST trả SHARED hoặc READY theo kiểu lưu trữ; GET trả MISSING, PROVISIONING, READY hoặc FAILED; failure_code=null nếu không có lỗi.

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "status": "READY",
  "failure_code": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái kết quả | `string` | Bắt buộc | Xem Validation | `"READY"` |
| `failure_code` | Mã lỗi lưu trữ tenant nếu có | `null` | Bắt buộc; nhận null | Xem Validation | `null` |

### Validation

tenant_id path phải khác UUID rỗng. JWT RS256 dùng cấu hình AI_PLATFORM_STORAGE_* và có thời hạn tối đa 300 giây. Các API này không yêu cầu X-Correlation-Id hay Idempotency-Key; correlation nếu có sẽ được đưa vào response lỗi. POST không có body và có thể gọi lại.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_TENANT_STORAGE_UNAVAILABLE` | Không thể đọc, tạo hoặc nâng cấp lưu trữ hiệp hội. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/TenantStorageRouter-storage-status-activity.svg)

[Mermaid](diagrams/TenantStorageRouter-storage-status-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/TenantStorageRouter-storage-status-sequence.svg)

[Mermaid](diagrams/TenantStorageRouter-storage-status-sequence.mmd)
