# AdminTenantSitesController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminTenantSitesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/tenants/{tenantId}/site` | `Get` | [Chi tiết](#1-get-apiadmintenantstenantidsite) |
| 2 | `PUT` | `/api/admin/tenants/{tenantId}/site` | `Set` | [Chi tiết](#2-put-apiadmintenantstenantidsite) |

## 1. GET /api/admin/tenants/{tenantId}/site

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminTenantSitesController`. Luồng được xử lý bởi `GetTenantSubdomainQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/site` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/site` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/site` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111/site HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/site` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantSubdomainView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantCode": "EXAMPLE",
  "subdomain": null,
  "version": 1,
  "shortName": null,
  "suggestedSubdomain": null,
  "canManageSubdomain": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantCode` | Trường `TenantCode` của `TenantSubdomainView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `subdomain` | Trường `Subdomain` của `TenantSubdomainView` | `string` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `TenantSubdomainView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `shortName` | Trường `ShortName` của `TenantSubdomainView` | `string` | Cho phép null | Xem Validation | `null` |
| `suggestedSubdomain` | Trường `SuggestedSubdomain` của `TenantSubdomainView` | `string` | Cho phép null | Xem Validation | `null` |
| `canManageSubdomain` | Trường `CanManageSubdomain` của `TenantSubdomainView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/admin/tenants/{tenantId}/site",
  "detail": "Nhánh lỗi tại GetTenantSubdomainQueryHandler.Handle"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantSitesController-Get-aac2b9f37281-activity.svg)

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
    N3["AdminTenantSitesController.Get"]
    N2 --> N3
    N4["GetTenantSubdomainQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSiteStore.GetAsync"]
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

![Sequence Diagram](diagrams/AdminTenantSitesController-Get-aac2b9f37281-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantSitesController | `Get` |
| GetTenantSubdomainQueryHandler | `Handle` |
| TenantSiteStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantSitesController
    participant P2 as GetTenantSubdomainQueryHandler
    participant P3 as TenantSiteStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: GetAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. PUT /api/admin/tenants/{tenantId}/site

Action: `Set`.

### Overview

Cập nhật thao tác `Set` của `AdminTenantSitesController`. Luồng được xử lý bởi `SetTenantSubdomainCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/site` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/site` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/site` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/tenants/11111111-1111-4111-8111-111111111111/site HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/site` |

Body `request` — `SetTenantSubdomainRequest`:
```json
{
  "subdomain": null,
  "expectedVersion": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subdomain` | Trường `Subdomain` của `SetTenantSubdomainRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `expectedVersion` | Trường `ExpectedVersion` của `SetTenantSubdomainRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `TenantSubdomainView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantCode": "EXAMPLE",
  "subdomain": null,
  "version": 1,
  "shortName": null,
  "suggestedSubdomain": null,
  "canManageSubdomain": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantCode` | Trường `TenantCode` của `TenantSubdomainView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `subdomain` | Trường `Subdomain` của `TenantSubdomainView` | `string` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `TenantSubdomainView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `shortName` | Trường `ShortName` của `TenantSubdomainView` | `string` | Cho phép null | Xem Validation | `null` |
| `suggestedSubdomain` | Trường `SuggestedSubdomain` của `TenantSubdomainView` | `string` | Cho phép null | Xem Validation | `null` |
| `canManageSubdomain` | Trường `CanManageSubdomain` của `TenantSubdomainView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Subdomain chỉ gồm chữ thường, số và dấu gạch ngang, dài 3–63 ký tự, không bắt đầu hay kết thúc bằng dấu gạch ngang. |
| 400 | `ApplicationValidationException` | Subdomain này được dành riêng cho hệ thống. |
| 400 | `DomainValidationException` | Complete association provisioning and activation before assigning a subdomain. |
| 400 | `DomainValidationException` | Subdomain must be a lowercase DNS label of 3 to 63 characters. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Hiệp hội vừa được cập nhật. Hãy tải lại rồi thử lại. |
| 409 | `ConflictException` | Chỉ được tạo hoặc thay đổi subdomain sau khi hiệp hội hoàn tất khởi tạo và đang hoạt động. |
| 409 | `ConflictException` | Subdomain đã được hiệp hội khác sử dụng. |
| 409 | `ConflictException` | Hiệp hội vừa được cập nhật. Hãy tải lại rồi thử lại. |
| 409 | `ConflictException` | Subdomain đã được hiệp hội khác sử dụng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/site",
  "detail": "Subdomain chỉ gồm chữ thường, số và dấu gạch ngang, dài 3–63 ký tự, không bắt đầu hay kết thúc bằng dấu gạch ngang."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantSitesController-Set-b67e00937af8-activity.svg)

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
    N3["AdminTenantSitesController.Set"]
    N2 --> N3
    N4["SetTenantSubdomainCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSiteStore.TenantAsync"]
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

![Sequence Diagram](diagrams/AdminTenantSitesController-Set-b67e00937af8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantSitesController | `Set` |
| SetTenantSubdomainCommandHandler | `Handle` |
| TenantSiteStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantSitesController
    participant P2 as SetTenantSubdomainCommandHandler
    participant P3 as TenantSiteStore
    participant P4 as PostgreSQL
    P0->>P1: PUT Set
    P1->>P2: Handle
    P2->>P3: TenantAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
