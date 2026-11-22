# TenantBrandingImageViewsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantBrandingImageViewsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/branding/logo/view` | `Logo` | [Chi tiết](#1-get-apitenantstenantidbrandinglogoview) |
| 2 | `GET` | `/api/tenants/{tenantId}/branding/favicon/view` | `Favicon` | [Chi tiết](#2-get-apitenantstenantidbrandingfaviconview) |

## 1. GET /api/tenants/{tenantId}/branding/logo/view

Action: `Logo`.

### Overview

Đọc/tra cứu thao tác `Logo` của `TenantBrandingImageViewsController`. Luồng được xử lý bởi `GetTenantBrandingImageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding/logo/view` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding/logo/view` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding/logo/view` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_BRANDING_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/branding/logo/view HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding/logo/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantBrandingImage` (ví dụ):
```json
{
  "content": "AQID",
  "contentType": "Ví dụ",
  "checksum": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `content` | Trường `Content` của `TenantBrandingImage` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checksum` | Trường `Checksum` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Hiệp hội chưa có ảnh này hoặc không còn hoạt động. |
| 404 | `NotFoundException` | Không tìm thấy ảnh hiệp hội. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/branding/logo/view",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantBrandingImageViewsController-Logo-8b9fed93b35b-activity.svg)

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
    N3["TenantBrandingImageViewsController.Logo"]
    N2 --> N3
    N4["GetTenantBrandingImageQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantWorkspaceStore.ReadAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantBrandingImageViewsController-Logo-8b9fed93b35b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantBrandingImageViewsController | `Logo` |
| GetTenantBrandingImageQueryHandler | `Handle` |
| TenantWorkspaceStore | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantBrandingImageViewsController
    participant P2 as GetTenantBrandingImageQueryHandler
    participant P3 as TenantWorkspaceStore
    participant P4 as PostgreSQL
    P0->>P1: GET Logo
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/tenants/{tenantId}/branding/favicon/view

Action: `Favicon`.

### Overview

Đọc/tra cứu thao tác `Favicon` của `TenantBrandingImageViewsController`. Luồng được xử lý bởi `GetTenantBrandingImageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding/favicon/view` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding/favicon/view` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding/favicon/view` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_BRANDING_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/branding/favicon/view HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding/favicon/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantBrandingImage` (ví dụ):
```json
{
  "content": "AQID",
  "contentType": "Ví dụ",
  "checksum": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `content` | Trường `Content` của `TenantBrandingImage` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checksum` | Trường `Checksum` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Hiệp hội chưa có ảnh này hoặc không còn hoạt động. |
| 404 | `NotFoundException` | Không tìm thấy ảnh hiệp hội. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/branding/favicon/view",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantBrandingImageViewsController-Favicon-0362d69c16b7-activity.svg)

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
    N3["TenantBrandingImageViewsController.Favicon"]
    N2 --> N3
    N4["GetTenantBrandingImageQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantWorkspaceStore.ReadAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantBrandingImageViewsController-Favicon-0362d69c16b7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantBrandingImageViewsController | `Favicon` |
| GetTenantBrandingImageQueryHandler | `Handle` |
| TenantWorkspaceStore | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantBrandingImageViewsController
    participant P2 as GetTenantBrandingImageQueryHandler
    participant P3 as TenantWorkspaceStore
    participant P4 as PostgreSQL
    P0->>P1: GET Favicon
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
