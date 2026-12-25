# TenantWorkspaceController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantWorkspaceController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/profile` | `GetProfile` | [Chi tiết](#1-get-apitenantstenantidprofile) |
| 2 | `PUT` | `/api/tenants/{tenantId}/profile` | `UpdateProfile` | [Chi tiết](#2-put-apitenantstenantidprofile) |
| 3 | `GET` | `/api/tenants/{tenantId}/branding` | `GetBranding` | [Chi tiết](#3-get-apitenantstenantidbranding) |
| 4 | `PUT` | `/api/tenants/{tenantId}/branding` | `UpdateBranding` | [Chi tiết](#4-put-apitenantstenantidbranding) |

## 1. GET /api/tenants/{tenantId}/profile

Action: `GetProfile`.

### Overview

Đọc/tra cứu thao tác `GetProfile` của `TenantWorkspaceController`. Luồng được xử lý bởi `GetTenantProfileQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/profile` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/profile` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/profile` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_PROFILE_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/profile HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/profile` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantProfileResponse` (ví dụ):
```json
{
  "displayName": "Ví dụ",
  "shortName": null,
  "description": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "subdomain": null,
  "legalName": null,
  "taxId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `shortName` | Trường `ShortName` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `contactEmail` | Trường `ContactEmail` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `contactPhone` | Trường `ContactPhone` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subdomain` | Trường `Subdomain` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `legalName` | Trường `LegalName` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `taxId` | Mã số thuế của hiệp hội (chỉ đọc; đổi qua yêu cầu thay đổi) | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | Khai báo response | Theo ProducesResponseType |
| 409 | Khai báo response | Theo ProducesResponseType |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. Riêng hiệp hội tạm đình chỉ (`SUSPENDED`) vẫn đọc được. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/profile",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantWorkspaceController-GetProfile-b57e3e8e3876-activity.svg)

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
    N3["TenantWorkspaceController.GetProfile"]
    N2 --> N3
    N4["GetTenantProfileQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/TenantWorkspaceController-GetProfile-b57e3e8e3876-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantWorkspaceController | `GetProfile` |
| GetTenantProfileQueryHandler | `Handle` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantWorkspaceController
    participant P2 as GetTenantProfileQueryHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: GET GetProfile
    P1->>P2: Handle
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. PUT /api/tenants/{tenantId}/profile

Action: `UpdateProfile`.

### Overview

Cập nhật thao tác `UpdateProfile` của `TenantWorkspaceController`. Luồng được xử lý bởi `UpdateTenantProfileCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/profile` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/profile` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/profile` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_PROFILE_UPDATE` |

### Request sample

```http
PUT /api/tenants/11111111-1111-4111-8111-111111111111/profile HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/profile` |

Body `request` — `UpdateTenantProfileRequest`:
```json
{
  "description": null,
  "expectedUpdatedAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `expectedUpdatedAt` | Phiên bản thời gian để kiểm tra đồng thời | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `TenantProfileResponse` (ví dụ):
```json
{
  "displayName": "Ví dụ",
  "shortName": null,
  "description": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "subdomain": null,
  "legalName": null,
  "taxId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `shortName` | Trường `ShortName` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `contactEmail` | Trường `ContactEmail` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `contactPhone` | Trường `ContactPhone` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subdomain` | Trường `Subdomain` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `legalName` | Trường `LegalName` của `TenantProfileResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `taxId` | Mã số thuế của hiệp hội (chỉ đọc; đổi qua yêu cầu thay đổi) | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | Khai báo response | Theo ProducesResponseType |
| 403 | Khai báo response | Theo ProducesResponseType |
| 409 | Khai báo response | Theo ProducesResponseType |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant profile changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | Tenant workspace data changed concurrently. |
| 409 | `ConflictException` | Tenant workspace data conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/profile",
  "detail": "Nhánh lỗi tại ProfileValidation.Text"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantWorkspaceController-UpdateProfile-06100e96d1b2-activity.svg)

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
    N3["TenantWorkspaceController.UpdateProfile"]
    N2 --> N3
    N4["UpdateTenantProfileCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantWorkspaceActions.SaveWorkspaceDescriptionAsync"]
    N5 --> N6
    N7["TenantOperationalPolicy.EnsureAsync"]
    N6 --> N7
    N8["TenantPolicyStore.TenantAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantWorkspaceController-UpdateProfile-06100e96d1b2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantWorkspaceController | `UpdateProfile` |
| UpdateTenantProfileCommandHandler | `Handle` |
| TenantWorkspaceActions | `SaveWorkspaceDescriptionAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantWorkspaceController
    participant P2 as UpdateTenantProfileCommandHandler
    participant P3 as TenantWorkspaceActions
    participant P4 as TenantOperationalPolicy
    participant P5 as TenantPolicyStore
    participant P6 as PostgreSQL
    P0->>P1: PUT UpdateProfile
    P1->>P2: Handle
    P2->>P3: SaveWorkspaceDescriptionAsync
    P3->>P4: EnsureAsync
    P4->>P5: TenantAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/tenants/{tenantId}/branding

Action: `GetBranding`.

### Overview

Đọc/tra cứu thao tác `GetBranding` của `TenantWorkspaceController`. Luồng được xử lý bởi `GetTenantBrandingQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/branding HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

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
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | Khai báo response | Theo ProducesResponseType |
| 409 | Khai báo response | Theo ProducesResponseType |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. Riêng hiệp hội tạm đình chỉ (`SUSPENDED`) vẫn đọc được. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/branding",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantWorkspaceController-GetBranding-f9221b5788df-activity.svg)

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
    N3["TenantWorkspaceController.GetBranding"]
    N2 --> N3
    N4["GetTenantBrandingQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/TenantWorkspaceController-GetBranding-f9221b5788df-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantWorkspaceController | `GetBranding` |
| GetTenantBrandingQueryHandler | `Handle` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantWorkspaceController
    participant P2 as GetTenantBrandingQueryHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: GET GetBranding
    P1->>P2: Handle
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. PUT /api/tenants/{tenantId}/branding

Action: `UpdateBranding`.

### Overview

Cập nhật thao tác `UpdateBranding` của `TenantWorkspaceController`. Luồng được xử lý bởi `UpdateTenantBrandingCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/branding` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/branding` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/branding` |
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
PUT /api/tenants/11111111-1111-4111-8111-111111111111/branding HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/branding` |

Body `request` — `UpdateTenantBrandingRequest`:
```json
{
  "primaryColor": null,
  "secondaryColor": null,
  "expectedUpdatedAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `primaryColor` | Trường `PrimaryColor` của `UpdateTenantBrandingRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `secondaryColor` | Trường `SecondaryColor` của `UpdateTenantBrandingRequest` | `string` | Cho phép null | Xem Validation | `null` |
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
| 400 | Khai báo response | Theo ProducesResponseType |
| 403 | Khai báo response | Theo ProducesResponseType |
| 409 | Khai báo response | Theo ProducesResponseType |
| 400 | `ApplicationValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant branding changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | Tenant workspace data changed concurrently. |
| 409 | `ConflictException` | Tenant workspace data conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/branding",
  "detail": "Nhánh lỗi tại TenantWorkspaceRules.ValidateColor"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantWorkspaceController-UpdateBranding-9c5b2a8722aa-activity.svg)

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
    N3["TenantWorkspaceController.UpdateBranding"]
    N2 --> N3
    N4["UpdateTenantBrandingCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantWorkspaceActions.SaveWorkspaceBrandingAsync"]
    N5 --> N6
    N7["TenantOperationalPolicy.EnsureAsync"]
    N6 --> N7
    N8["TenantPolicyStore.TenantAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantWorkspaceController-UpdateBranding-9c5b2a8722aa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantWorkspaceController | `UpdateBranding` |
| UpdateTenantBrandingCommandHandler | `Handle` |
| TenantWorkspaceActions | `SaveWorkspaceBrandingAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantWorkspaceController
    participant P2 as UpdateTenantBrandingCommandHandler
    participant P3 as TenantWorkspaceActions
    participant P4 as TenantOperationalPolicy
    participant P5 as TenantPolicyStore
    participant P6 as PostgreSQL
    P0->>P1: PUT UpdateBranding
    P1->>P2: Handle
    P2->>P3: SaveWorkspaceBrandingAsync
    P3->>P4: EnsureAsync
    P4->>P5: TenantAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
