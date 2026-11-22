# TenantBrandingImagesController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantBrandingImagesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/tenants/{tenantId}/branding/logo` | `UploadLogo` | [Chi tiết](#1-post-apitenantstenantidbrandinglogo) |
| 2 | `POST` | `/api/tenants/{tenantId}/branding/favicon` | `UploadFavicon` | [Chi tiết](#2-post-apitenantstenantidbrandingfavicon) |
| 3 | `DELETE` | `/api/tenants/{tenantId}/branding/logo` | `DeleteLogo` | [Chi tiết](#3-delete-apitenantstenantidbrandinglogo) |
| 4 | `DELETE` | `/api/tenants/{tenantId}/branding/favicon` | `DeleteFavicon` | [Chi tiết](#4-delete-apitenantstenantidbrandingfavicon) |

## 1. POST /api/tenants/{tenantId}/branding/logo

Action: `UploadLogo`.

### Overview

Thực hiện thao tác `UploadLogo` của `TenantBrandingImagesController`. Luồng được xử lý bởi controller và thành phần được gọi trực tiếp.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding/logo` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding/logo` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding/logo` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 2162688 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_BRANDING_UPDATE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/branding/logo HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding/logo` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `file` | Field form-data | `file` | Theo binding | Xem Validation | `example.png` |
| `expectedUpdatedAt` | Field form-data | `string (ISO-8601)` | Theo binding | Xem Validation | `2026-11-22T09:00:00+07:00` |

### Response sample

Schema `TenantBrandingResponse` (ví dụ):
```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "logoUrl": null,
  "faviconUrl": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `logoObjectKey` | Trường `LogoObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconObjectKey` | Trường `FaviconObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `primaryColor` | Trường `PrimaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `secondaryColor` | Trường `SecondaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `logoUrl` | Trường `LogoUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconUrl` | Trường `FaviconUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BRANDING_IMAGE_SIZE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BRANDING_IMAGE_SIZE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BRANDING_IMAGE_TYPE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BRANDING_VERSION_REQUIRED` | Vui lòng tải lại nhận diện hiệp hội trước khi lưu ảnh. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Vui lòng đăng nhập để cập nhật ảnh hiệp hội. |
| 403 | `ForbiddenException` | Bạn không có quyền cập nhật ảnh hoặc gói hiệp hội không còn hiệu lực. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không tìm thấy hiệp hội. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `BRANDING_TENANT_NOT_ACTIVE` | Hiệp hội đang bị đình chỉ hoặc không còn hoạt động. |
| 409 | `BRANDING_VERSION_CONFLICT` | Nhận diện hiệp hội đã thay đổi. Vui lòng tải lại trước khi lưu. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | Tenant workspace data changed concurrently. |
| 409 | `ConflictException` | Tenant workspace data conflicts with current data. |
| 503 | `ServiceUnavailableException` | Không thể lưu ảnh. Vui lòng thử lại sau. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/branding/logo",
  "detail": "Nhánh lỗi tại TenantBrandingImagesController.Upload",
  "code": "BRANDING_IMAGE_SIZE_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantBrandingImagesController-UploadLogo-d737050770fa-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["Xác thực và kiểm tra policy"]
    N1 --> N2
    N3["TenantBrandingImagesController.UploadLogo"]
    N2 --> N3
    N4["UploadTenantBrandingImageCommandHandler.AuthorizeWriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantBrandingImagesController-UploadLogo-d737050770fa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantBrandingImagesController | `UploadLogo` |
| UploadTenantBrandingImageCommandHandler | `AuthorizeWriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantBrandingImagesController
    participant P2 as UploadTenantBrandingImageCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST UploadLogo
    P1->>P2: AuthorizeWriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/tenants/{tenantId}/branding/favicon

Action: `UploadFavicon`.

### Overview

Thực hiện thao tác `UploadFavicon` của `TenantBrandingImagesController`. Luồng được xử lý bởi controller và thành phần được gọi trực tiếp.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding/favicon` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding/favicon` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding/favicon` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 589824 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_BRANDING_UPDATE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/branding/favicon HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding/favicon` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `file` | Field form-data | `file` | Theo binding | Xem Validation | `example.png` |
| `expectedUpdatedAt` | Field form-data | `string (ISO-8601)` | Theo binding | Xem Validation | `2026-11-22T09:00:00+07:00` |

### Response sample

Schema `TenantBrandingResponse` (ví dụ):
```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "logoUrl": null,
  "faviconUrl": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `logoObjectKey` | Trường `LogoObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconObjectKey` | Trường `FaviconObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `primaryColor` | Trường `PrimaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `secondaryColor` | Trường `SecondaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `logoUrl` | Trường `LogoUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconUrl` | Trường `FaviconUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BRANDING_IMAGE_SIZE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BRANDING_IMAGE_SIZE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BRANDING_IMAGE_TYPE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BRANDING_VERSION_REQUIRED` | Vui lòng tải lại nhận diện hiệp hội trước khi lưu ảnh. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Vui lòng đăng nhập để cập nhật ảnh hiệp hội. |
| 403 | `ForbiddenException` | Bạn không có quyền cập nhật ảnh hoặc gói hiệp hội không còn hiệu lực. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không tìm thấy hiệp hội. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `BRANDING_TENANT_NOT_ACTIVE` | Hiệp hội đang bị đình chỉ hoặc không còn hoạt động. |
| 409 | `BRANDING_VERSION_CONFLICT` | Nhận diện hiệp hội đã thay đổi. Vui lòng tải lại trước khi lưu. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | Tenant workspace data changed concurrently. |
| 409 | `ConflictException` | Tenant workspace data conflicts with current data. |
| 503 | `ServiceUnavailableException` | Không thể lưu ảnh. Vui lòng thử lại sau. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/branding/favicon",
  "detail": "Nhánh lỗi tại TenantBrandingImagesController.Upload",
  "code": "BRANDING_IMAGE_SIZE_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantBrandingImagesController-UploadFavicon-9440b40505ef-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["Xác thực và kiểm tra policy"]
    N1 --> N2
    N3["TenantBrandingImagesController.UploadFavicon"]
    N2 --> N3
    N4["UploadTenantBrandingImageCommandHandler.AuthorizeWriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantBrandingImagesController-UploadFavicon-9440b40505ef-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantBrandingImagesController | `UploadFavicon` |
| UploadTenantBrandingImageCommandHandler | `AuthorizeWriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantBrandingImagesController
    participant P2 as UploadTenantBrandingImageCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST UploadFavicon
    P1->>P2: AuthorizeWriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. DELETE /api/tenants/{tenantId}/branding/logo

Action: `DeleteLogo`.

### Overview

Xóa/thu hồi thao tác `DeleteLogo` của `TenantBrandingImagesController`. Luồng được xử lý bởi `DeleteTenantBrandingImageCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding/logo` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding/logo` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding/logo` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_BRANDING_UPDATE` |

### Request sample

```http
DELETE /api/tenants/11111111-1111-4111-8111-111111111111/branding/logo HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding/logo` |

Body `input` — `DeleteBrandingImageRequest`:
```json
{
  "expectedUpdatedAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedUpdatedAt` | Phiên bản thời gian để kiểm tra đồng thời | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `TenantBrandingResponse` (ví dụ):
```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "logoUrl": null,
  "faviconUrl": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `logoObjectKey` | Trường `LogoObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconObjectKey` | Trường `FaviconObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `primaryColor` | Trường `PrimaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `secondaryColor` | Trường `SecondaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `logoUrl` | Trường `LogoUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconUrl` | Trường `FaviconUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Vui lòng đăng nhập để cập nhật ảnh hiệp hội. |
| 403 | `ForbiddenException` | Bạn không có quyền cập nhật ảnh hoặc gói hiệp hội không còn hiệu lực. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không tìm thấy hiệp hội. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `BRANDING_TENANT_NOT_ACTIVE` | Hiệp hội đang bị đình chỉ hoặc không còn hoạt động. |
| 409 | `BRANDING_VERSION_CONFLICT` | Nhận diện hiệp hội đã thay đổi. Vui lòng tải lại trước khi lưu. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | Tenant workspace data changed concurrently. |
| 409 | `ConflictException` | Tenant workspace data conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/branding/logo",
  "detail": "Nhánh lỗi tại Guard.Optional"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantBrandingImagesController-DeleteLogo-d2fd0ccfacd6-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["Xác thực và kiểm tra policy"]
    N1 --> N2
    N3["TenantBrandingImagesController.DeleteLogo"]
    N2 --> N3
    N4["DeleteTenantBrandingImageCommandHandler.AuthorizeWriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantBrandingImagesController-DeleteLogo-d2fd0ccfacd6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantBrandingImagesController | `DeleteLogo` |
| DeleteTenantBrandingImageCommandHandler | `AuthorizeWriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantBrandingImagesController
    participant P2 as DeleteTenantBrandingImageCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE DeleteLogo
    P1->>P2: AuthorizeWriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. DELETE /api/tenants/{tenantId}/branding/favicon

Action: `DeleteFavicon`.

### Overview

Xóa/thu hồi thao tác `DeleteFavicon` của `TenantBrandingImagesController`. Luồng được xử lý bởi `DeleteTenantBrandingImageCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding/favicon` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding/favicon` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding/favicon` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_BRANDING_UPDATE` |

### Request sample

```http
DELETE /api/tenants/11111111-1111-4111-8111-111111111111/branding/favicon HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding/favicon` |

Body `input` — `DeleteBrandingImageRequest`:
```json
{
  "expectedUpdatedAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedUpdatedAt` | Phiên bản thời gian để kiểm tra đồng thời | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `TenantBrandingResponse` (ví dụ):
```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "logoUrl": null,
  "faviconUrl": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `logoObjectKey` | Trường `LogoObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconObjectKey` | Trường `FaviconObjectKey` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `primaryColor` | Trường `PrimaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `secondaryColor` | Trường `SecondaryColor` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `logoUrl` | Trường `LogoUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconUrl` | Trường `FaviconUrl` của `TenantBrandingResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Vui lòng đăng nhập để cập nhật ảnh hiệp hội. |
| 403 | `ForbiddenException` | Bạn không có quyền cập nhật ảnh hoặc gói hiệp hội không còn hiệu lực. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không tìm thấy hiệp hội. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `BRANDING_TENANT_NOT_ACTIVE` | Hiệp hội đang bị đình chỉ hoặc không còn hoạt động. |
| 409 | `BRANDING_VERSION_CONFLICT` | Nhận diện hiệp hội đã thay đổi. Vui lòng tải lại trước khi lưu. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | Tenant workspace data changed concurrently. |
| 409 | `ConflictException` | Tenant workspace data conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/branding/favicon",
  "detail": "Nhánh lỗi tại Guard.Optional"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantBrandingImagesController-DeleteFavicon-a2d9758f6530-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["Xác thực và kiểm tra policy"]
    N1 --> N2
    N3["TenantBrandingImagesController.DeleteFavicon"]
    N2 --> N3
    N4["DeleteTenantBrandingImageCommandHandler.AuthorizeWriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantBrandingImagesController-DeleteFavicon-a2d9758f6530-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantBrandingImagesController | `DeleteFavicon` |
| DeleteTenantBrandingImageCommandHandler | `AuthorizeWriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantBrandingImagesController
    participant P2 as DeleteTenantBrandingImageCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE DeleteFavicon
    P1->>P2: AuthorizeWriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
