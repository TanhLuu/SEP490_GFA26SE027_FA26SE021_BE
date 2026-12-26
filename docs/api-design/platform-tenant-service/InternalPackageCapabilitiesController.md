# InternalPackageCapabilitiesController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `InternalPackageCapabilitiesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/package-capabilities/tenants/{tenantId}/{code}` | `Get` | [Chi tiết](#1-get-apiinternalpackage-capabilitiestenantstenantidcode) |

## 1. GET /api/internal/package-capabilities/tenants/{tenantId}/{code}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `InternalPackageCapabilitiesController`. Luồng được xử lý bởi `GetPackageCapabilityQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/package-capabilities/tenants/{tenantId:guid}/{code}` |
| URL service (Compose Development) | `http://localhost:5201/api/internal/package-capabilities/tenants/{tenantId}/{code}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CommunityLookup,B2BLookup,InsightsRead,CompanyQuota` (Company chỉ đọc được `AI_ACCESS`) |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/package-capabilities/tenants/11111111-1111-4111-8111-111111111111/EXAMPLE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/package-capabilities/tenants/{tenantId:guid}/{code}` |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/internal/package-capabilities/tenants/{tenantId:guid}/{code}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PackageCapability` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "isEnabled": true,
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "validUntil": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `evaluatedAt` | Trường `EvaluatedAt` của `PackageCapability` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `validUntil` | Trường `ValidUntil` của `PackageCapability` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant has no ACTIVE subscription for entitlement resolution. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/internal/package-capabilities/tenants/{tenantId}/{code}",
  "detail": "Nhánh lỗi tại TenantOperationsActions.ResolveTenantFeaturesAsync"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InternalPackageCapabilitiesController-Get-f763f52f4b9c-activity.svg)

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
    N3["InternalPackageCapabilitiesController.Get"]
    N2 --> N3
    N4["GetPackageCapabilityQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogActions.ResolvePackageCapabilityAsync"]
    N5 --> N6
    N7["TenantOperationsActions.ResolveTenantFeaturesAsync"]
    N6 --> N7
    N8["TenantOperationsStore.TenantAsync"]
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

![Sequence Diagram](diagrams/InternalPackageCapabilitiesController-Get-f763f52f4b9c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalPackageCapabilitiesController | `Get` |
| GetPackageCapabilityQueryHandler | `Handle` |
| PlatformCatalogActions | `ResolvePackageCapabilityAsync` |
| TenantOperationsActions | `ResolveTenantFeaturesAsync` |
| TenantOperationsStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalPackageCapabilitiesController
    participant P2 as GetPackageCapabilityQueryHandler
    participant P3 as PlatformCatalogActions
    participant P4 as TenantOperationsActions
    participant P5 as TenantOperationsStore
    participant P6 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ResolvePackageCapabilityAsync
    P3->>P4: ResolveTenantFeaturesAsync
    P4->>P5: TenantAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
