# CommunityCapabilityController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `CommunityCapabilityController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/community/tenants/{tenantId}/status` | `Status` | [Chi tiết](#1-get-apiinternalcommunitytenantstenantidstatus) |
| 2 | `GET` | `/api/internal/community/tenants/{tenantId}/operational` | `Operational` | [Chi tiết](#2-get-apiinternalcommunitytenantstenantidoperational) |

## 1. GET /api/internal/community/tenants/{tenantId}/status

Action: `Status`.

### Overview

Đọc/tra cứu thao tác `Status` của `CommunityCapabilityController`. Luồng được xử lý bởi `GetCommunityTenantStatusQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/community/tenants/{tenantId:guid}/status` |
| URL service (Compose Development) | `http://localhost:5201/api/internal/community/tenants/{tenantId}/status` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CommunityLookup` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/community/tenants/11111111-1111-4111-8111-111111111111/status HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/community/tenants/{tenantId:guid}/status` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `CommunityTenantStatus` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantStatus": "ACTIVE",
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "validUntil": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantStatus` | Trường `TenantStatus` của `CommunityTenantStatus` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `evaluatedAt` | Trường `EvaluatedAt` của `CommunityTenantStatus` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `validUntil` | Trường `ValidUntil` của `CommunityTenantStatus` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/CommunityCapabilityController-Status-da1684e196b9-activity.svg)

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
    N3["CommunityCapabilityController.Status"]
    N2 --> N3
    N4["GetCommunityTenantStatusQueryHandler.Handle"]
    N3 --> N4
    N5["TenantPolicyStore.TenantAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/CommunityCapabilityController-Status-da1684e196b9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CommunityCapabilityController | `Status` |
| GetCommunityTenantStatusQueryHandler | `Handle` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CommunityCapabilityController
    participant P2 as GetCommunityTenantStatusQueryHandler
    participant P3 as TenantPolicyStore
    participant P4 as PostgreSQL
    P0->>P1: GET Status
    P1->>P2: Handle
    P2->>P3: TenantAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/internal/community/tenants/{tenantId}/operational

Action: `Operational`.

### Overview

Đọc/tra cứu thao tác `Operational` của `CommunityCapabilityController`. Luồng được xử lý bởi `GetQuotaPolicyQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/community/tenants/{tenantId:guid}/operational` |
| URL service (Compose Development) | `http://localhost:5201/api/internal/community/tenants/{tenantId}/operational` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CommunityLookup` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/community/tenants/11111111-1111-4111-8111-111111111111/operational HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/community/tenants/{tenantId:guid}/operational` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `QuotaPolicy` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "operational": false,
  "limitValue": null,
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "validUntil": "2026-11-22T09:00:00+07:00",
  "tenantStatus": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `operational` | Trường `Operational` của `QuotaPolicy` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `limitValue` | Trường `LimitValue` của `QuotaPolicy` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `evaluatedAt` | Trường `EvaluatedAt` của `QuotaPolicy` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `validUntil` | Trường `ValidUntil` của `QuotaPolicy` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `tenantStatus` | Trường `TenantStatus` của `QuotaPolicy` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant has no ACTIVE subscription for entitlement resolution. |
| 409 | `ConflictException` | Tenant has no ACTIVE subscription for entitlement resolution. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/internal/community/tenants/{tenantId}/operational",
  "detail": "Nhánh lỗi tại TenantOperationsActions.ResolveTenantFeaturesAsync"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CommunityCapabilityController-Operational-338b3bd5fb7e-activity.svg)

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
    N3["CommunityCapabilityController.Operational"]
    N2 --> N3
    N4["GetQuotaPolicyQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationsActions.LoadActiveSubscriptionAsync"]
    N5 --> N6
    N7["TenantOperationsStore.SubscriptionsAsync"]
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

![Sequence Diagram](diagrams/CommunityCapabilityController-Operational-338b3bd5fb7e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CommunityCapabilityController | `Operational` |
| GetQuotaPolicyQueryHandler | `Handle` |
| TenantOperationsActions | `LoadActiveSubscriptionAsync` |
| TenantOperationsStore | `SubscriptionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CommunityCapabilityController
    participant P2 as GetQuotaPolicyQueryHandler
    participant P3 as TenantOperationsActions
    participant P4 as TenantOperationsStore
    participant P5 as PostgreSQL
    P0->>P1: GET Operational
    P1->>P2: Handle
    P2->>P3: LoadActiveSubscriptionAsync
    P3->>P4: SubscriptionsAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
