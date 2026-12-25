# TenantLandingController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantLandingController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/landing` | `Get` | [Chi tiết](#1-get-apitenantstenantidlanding) |
| 2 | `PUT` | `/api/tenants/{tenantId}/landing` | `Save` | [Chi tiết](#2-put-apitenantstenantidlanding) |

## 1. GET /api/tenants/{tenantId}/landing

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `TenantLandingController`. Luồng được xử lý bởi `GetTenantLandingQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/landing` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/landing` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/landing` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_BRANDING_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/landing HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/landing` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `LandingSettingsView` (ví dụ):
```json
{
  "tagline": null,
  "showMemberCount": false,
  "showPackages": false,
  "showEvents": false,
  "showNews": false,
  "showFeaturedMembers": false,
  "version": 1,
  "isDefault": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tagline` | Trường `Tagline` của `LandingSettingsView` | `string` | Cho phép null | Xem Validation | `null` |
| `showMemberCount` | Trường `ShowMemberCount` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showPackages` | Trường `ShowPackages` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showEvents` | Trường `ShowEvents` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showNews` | Trường `ShowNews` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showFeaturedMembers` | Trường `ShowFeaturedMembers` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `version` | Trường `Version` của `LandingSettingsView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `isDefault` | Trường `IsDefault` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. Riêng hiệp hội tạm đình chỉ (`SUSPENDED`) vẫn đọc được. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/landing",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantLandingController-Get-e4a7c455eae1-activity.svg)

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
    N3["TenantLandingController.Get"]
    N2 --> N3
    N4["GetTenantLandingQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSiteStore.GetLandingAsync"]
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

![Sequence Diagram](diagrams/TenantLandingController-Get-e4a7c455eae1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantLandingController | `Get` |
| GetTenantLandingQueryHandler | `Handle` |
| TenantSiteStore | `GetLandingAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantLandingController
    participant P2 as GetTenantLandingQueryHandler
    participant P3 as TenantSiteStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: GetLandingAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. PUT /api/tenants/{tenantId}/landing

Action: `Save`.

### Overview

Cập nhật thao tác `Save` của `TenantLandingController`. Luồng được xử lý bởi `SaveTenantLandingCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/landing` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/landing` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/landing` |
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
PUT /api/tenants/11111111-1111-4111-8111-111111111111/landing HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/landing` |

Body `request` — `UpdateLandingSettingsRequest`:
```json
{
  "expectedVersion": null,
  "tagline": null,
  "showMemberCount": false,
  "showPackages": false,
  "showEvents": false,
  "showNews": false,
  "showFeaturedMembers": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `UpdateLandingSettingsRequest` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `tagline` | Trường `Tagline` của `UpdateLandingSettingsRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `showMemberCount` | Trường `ShowMemberCount` của `UpdateLandingSettingsRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showPackages` | Trường `ShowPackages` của `UpdateLandingSettingsRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showEvents` | Trường `ShowEvents` của `UpdateLandingSettingsRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showNews` | Trường `ShowNews` của `UpdateLandingSettingsRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showFeaturedMembers` | Trường `ShowFeaturedMembers` của `UpdateLandingSettingsRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Response sample

Schema `LandingSettingsView` (ví dụ):
```json
{
  "tagline": null,
  "showMemberCount": false,
  "showPackages": false,
  "showEvents": false,
  "showNews": false,
  "showFeaturedMembers": false,
  "version": 1,
  "isDefault": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tagline` | Trường `Tagline` của `LandingSettingsView` | `string` | Cho phép null | Xem Validation | `null` |
| `showMemberCount` | Trường `ShowMemberCount` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showPackages` | Trường `ShowPackages` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showEvents` | Trường `ShowEvents` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showNews` | Trường `ShowNews` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `showFeaturedMembers` | Trường `ShowFeaturedMembers` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `version` | Trường `Version` của `LandingSettingsView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `isDefault` | Trường `IsDefault` của `LandingSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Câu giới thiệu tối đa 200 ký tự và không chứa ký tự điều khiển. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại. |
| 409 | `ConflictException` | Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại. |
| 409 | `ConflictException` | Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/landing",
  "detail": "Câu giới thiệu tối đa 200 ký tự và không chứa ký tự điều khiển."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantLandingController-Save-2e07955c621b-activity.svg)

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
    N3["TenantLandingController.Save"]
    N2 --> N3
    N4["SaveTenantLandingCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/TenantLandingController-Save-2e07955c621b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantLandingController | `Save` |
| SaveTenantLandingCommandHandler | `Handle` |
| TenantSiteStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantLandingController
    participant P2 as SaveTenantLandingCommandHandler
    participant P3 as TenantSiteStore
    participant P4 as PostgreSQL
    P0->>P1: PUT Save
    P1->>P2: Handle
    P2->>P3: TenantAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
