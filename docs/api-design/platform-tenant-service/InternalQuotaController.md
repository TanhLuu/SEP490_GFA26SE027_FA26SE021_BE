# InternalQuotaController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `InternalQuotaController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/quotas/tenants/{tenantId}/{code}` | `Get` | [Chi tiết](#1-get-apiinternalquotastenantstenantidcode) |

## 1. GET /api/internal/quotas/tenants/{tenantId}/{code}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `InternalQuotaController`. Luồng được xử lý bởi `GetQuotaPolicyQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/quotas/tenants/{tenantId:guid}/{code}` |
| URL service (Compose Development) | `http://localhost:5201/api/internal/quotas/tenants/{tenantId}/{code}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CommunityLookup,CompanyQuota` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/quotas/tenants/11111111-1111-4111-8111-111111111111/EXAMPLE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/quotas/tenants/{tenantId:guid}/{code}` |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/internal/quotas/tenants/{tenantId:guid}/{code}` |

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
  "instance": "/api/internal/quotas/tenants/{tenantId}/{code}",
  "detail": "Nhánh lỗi tại TenantOperationsActions.ResolveTenantFeaturesAsync"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InternalQuotaController-Get-c6af9147d434-activity.svg)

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
    N3["InternalQuotaController.Get"]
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

![Sequence Diagram](diagrams/InternalQuotaController-Get-c6af9147d434-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalQuotaController | `Get` |
| GetQuotaPolicyQueryHandler | `Handle` |
| TenantOperationsActions | `LoadActiveSubscriptionAsync` |
| TenantOperationsStore | `SubscriptionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalQuotaController
    participant P2 as GetQuotaPolicyQueryHandler
    participant P3 as TenantOperationsActions
    participant P4 as TenantOperationsStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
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
