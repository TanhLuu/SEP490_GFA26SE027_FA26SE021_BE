# TenantOperationsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantOperationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/quotas` | `GetQuotas` | [Chi tiết](#1-get-apitenantstenantidquotas) |
| 2 | `GET` | `/api/tenants/{tenantId}/usage` | `GetUsage` | [Chi tiết](#2-get-apitenantstenantidusage) |

## 1. GET /api/tenants/{tenantId}/quotas

Action: `GetQuotas`.

### Overview

Đọc/tra cứu thao tác `GetQuotas` của `TenantOperationsController`. Luồng được xử lý bởi `GetTenantEffectiveQuotasQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/quotas` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/quotas` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/quotas` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_QUOTA_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/quotas HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/quotas` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EffectiveQuotasResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantOperational": false,
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "quotas": [
    {
      "quotaId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "unit": "Ví dụ",
      "limitValue": 1,
      "source": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantOperational` | Trường `TenantOperational` của `EffectiveQuotasResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `evaluatedAt` | Trường `EvaluatedAt` của `EffectiveQuotasResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `quotas` | Trường `Quotas` của `EffectiveQuotasResponse` | `array<EffectiveQuotaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `quotas[].quotaId` | Trường `QuotaId` của `EffectiveQuotasResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `quotas[].unit` | Trường `Unit` của `EffectiveQuotasResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `quotas[].limitValue` | Trường `LimitValue` của `EffectiveQuotasResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `quotas[].source` | Trường `Source` của `EffectiveQuotasResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant has no ACTIVE subscription for entitlement resolution. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/quotas",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantOperationsController-GetQuotas-5e82d54a2c37-activity.svg)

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
    N3["TenantOperationsController.GetQuotas"]
    N2 --> N3
    N4["GetTenantEffectiveQuotasQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/TenantOperationsController-GetQuotas-5e82d54a2c37-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantOperationsController | `GetQuotas` |
| GetTenantEffectiveQuotasQueryHandler | `Handle` |
| TenantOperationsActions | `LoadActiveSubscriptionAsync` |
| TenantOperationsStore | `SubscriptionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantOperationsController
    participant P2 as GetTenantEffectiveQuotasQueryHandler
    participant P3 as TenantOperationsActions
    participant P4 as TenantOperationsStore
    participant P5 as PostgreSQL
    P0->>P1: GET GetQuotas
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

## 2. GET /api/tenants/{tenantId}/usage

Action: `GetUsage`.

### Overview

Đọc/tra cứu thao tác `GetUsage` của `TenantOperationsController`. Luồng được xử lý bởi `GetTenantUsageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/usage` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/usage` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/usage` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_USAGE_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/usage?quotaId=11111111-1111-4111-8111-111111111111&periodStart=2026-11-22T09%3A00%3A00%2B07%3A00&periodEnd=2026-11-22T09%3A00%3A00%2B07%3A00 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/usage` |
| `quotaId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `periodStart` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |
| `periodEnd` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<TenantUsageResponse>` (ví dụ):
```json
[
  {
    "quota": {
      "quotaId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "unit": "Ví dụ"
    },
    "usageValue": 1,
    "effectiveLimit": null,
    "percentageUsed": null,
    "periodStart": "2026-11-22T09:00:00+07:00",
    "periodEnd": "2026-11-22T09:00:00+07:00",
    "capturedAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].quota` | Trường `Quota` của `IReadOnlyList` | `QuotaSummaryResponse` | Không nullable theo kiểu | Xem Validation | `{"quotaId":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ","unit":"Ví dụ"}` |
| `[].quota.quotaId` | Trường `QuotaId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].quota.code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].quota.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].quota.unit` | Trường `Unit` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].usageValue` | Trường `UsageValue` của `IReadOnlyList` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].effectiveLimit` | Trường `EffectiveLimit` của `IReadOnlyList` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `[].percentageUsed` | Trường `PercentageUsed` của `IReadOnlyList` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `[].periodStart` | Trường `PeriodStart` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].periodEnd` | Trường `PeriodEnd` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].capturedAt` | Trường `CapturedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | periodEnd must be later than periodStart. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant has no ACTIVE subscription for entitlement resolution. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_USAGE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/usage",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantOperationsController-GetUsage-c2cec1d1f444-activity.svg)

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
    N3["TenantOperationsController.GetUsage"]
    N2 --> N3
    N4["GetTenantUsageQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/TenantOperationsController-GetUsage-c2cec1d1f444-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantOperationsController | `GetUsage` |
| GetTenantUsageQueryHandler | `Handle` |
| TenantOperationsActions | `LoadActiveSubscriptionAsync` |
| TenantOperationsStore | `SubscriptionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantOperationsController
    participant P2 as GetTenantUsageQueryHandler
    participant P3 as TenantOperationsActions
    participant P4 as TenantOperationsStore
    participant P5 as PostgreSQL
    P0->>P1: GET GetUsage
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
