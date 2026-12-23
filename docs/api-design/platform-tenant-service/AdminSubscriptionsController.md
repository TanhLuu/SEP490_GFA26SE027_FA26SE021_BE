# AdminSubscriptionsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminSubscriptionsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/tenants/{tenantId}/subscriptions/{subscriptionId}` | `GetById` | [Chi tiết](#1-get-apiadmintenantstenantidsubscriptionssubscriptionid) |
| 2 | `GET` | `/api/admin/tenants/{tenantId}/subscriptions` | `GetAll` | [Chi tiết](#2-get-apiadmintenantstenantidsubscriptions) |

## 1. GET /api/admin/tenants/{tenantId}/subscriptions/{subscriptionId}

Action: `GetById`.

### Overview

Đọc/tra cứu thao tác `GetById` của `AdminSubscriptionsController`. Luồng được xử lý bởi `GetTenantSubscriptionQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/subscriptions/{subscriptionId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/subscriptions/{subscriptionId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_READ` |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111/subscriptions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SubscriptionResponse` (ví dụ):
```json
{
  "subscriptionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "planVersion": {
    "planId": "11111111-1111-4111-8111-111111111111",
    "planVersionId": "11111111-1111-4111-8111-111111111111",
    "versionNo": 1,
    "priceAmount": 100000,
    "billingPeriod": "MONTHLY",
    "planName": "Ví dụ"
  },
  "status": "ACTIVE",
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "billingInvoiceId": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "operation": "INITIAL",
  "cancelledAt": null,
  "paymentVerified": false,
  "tenantOperational": false,
  "activatesImmediatelyOnPayment": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `planVersion` | Trường `PlanVersion` của `SubscriptionResponse` | `SubscriptionPlanResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `planVersion.planId` | Trường `PlanId` của `SubscriptionResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `planVersion.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `planVersion.versionNo` | Trường `VersionNo` của `SubscriptionResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `planVersion.priceAmount` | Trường `PriceAmount` của `SubscriptionResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `planVersion.billingPeriod` | Trường `BillingPeriod` của `SubscriptionResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `planVersion.planName` | Tên gói; Trường `PlanName` của `SubscriptionResponse` | `string` | Cho phép null | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `"ACTIVE"` |
| `startsAt` | Trường `StartsAt` của `SubscriptionResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `SubscriptionResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `SubscriptionResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `operation` | Trường `Operation` của `SubscriptionResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `RENEW`, `CHANGE_PLAN` | `"INITIAL"` |
| `cancelledAt` | Trường `CancelledAt` của `SubscriptionResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `paymentVerified` | Trường `PaymentVerified` của `SubscriptionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `tenantOperational` | Trường `TenantOperational` của `SubscriptionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `activatesImmediatelyOnPayment` | Trường `ActivatesImmediatelyOnPayment` của `SubscriptionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Subscription was not found in this Tenant. |
| 409 | `ConflictException` | Thiếu nội dung yêu cầu đổi gói. |
| 409 | `ConflictException` | Yêu cầu đổi gói không khớp nguồn thanh toán. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/admin/tenants/{tenantId}/subscriptions/{subscriptionId}",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSubscriptionsController-GetById-78d4a749193e-activity.svg)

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
    N3["AdminSubscriptionsController.GetById"]
    N2 --> N3
    N4["GetTenantSubscriptionQueryHandler.ReadInstructionsAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSubscriptionsActions.GetImmediateChangeInstructionsAsync"]
    N5 --> N6
    N7["SubscriptionStore.InstructionsAsync"]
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

![Sequence Diagram](diagrams/AdminSubscriptionsController-GetById-78d4a749193e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSubscriptionsController | `GetById` |
| GetTenantSubscriptionQueryHandler | `ReadInstructionsAsync` |
| TenantSubscriptionsActions | `GetImmediateChangeInstructionsAsync` |
| SubscriptionStore | `InstructionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSubscriptionsController
    participant P2 as GetTenantSubscriptionQueryHandler
    participant P3 as TenantSubscriptionsActions
    participant P4 as SubscriptionStore
    participant P5 as PostgreSQL
    P0->>P1: GET GetById
    P1->>P2: ReadInstructionsAsync
    P2->>P3: GetImmediateChangeInstructionsAsync
    P3->>P4: InstructionsAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/tenants/{tenantId}/subscriptions

Action: `GetAll`.

### Overview

Đọc/tra cứu thao tác `GetAll` của `AdminSubscriptionsController`. Luồng được xử lý bởi `GetAdminTenantSubscriptionsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/subscriptions` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/subscriptions` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/subscriptions` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_READ` |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111/subscriptions?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/subscriptions` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResponse` (ví dụ):
```json
{
  "items": [
    {
      "subscriptionId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "planVersion": {
        "planId": "11111111-1111-4111-8111-111111111111",
        "planVersionId": "11111111-1111-4111-8111-111111111111",
        "versionNo": 1,
        "priceAmount": 100000,
        "billingPeriod": "MONTHLY",
        "planName": "Ví dụ"
      },
      "status": "ACTIVE",
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "billingInvoiceId": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "operation": "INITIAL",
      "cancelledAt": null,
      "paymentVerified": false,
      "tenantOperational": false,
      "activatesImmediatelyOnPayment": false
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SubscriptionResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].planVersion` | Trường `PlanVersion` của `PagedResponse` | `SubscriptionPlanResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].planVersion.planId` | Trường `PlanId` của `PagedResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].planVersion.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].planVersion.versionNo` | Trường `VersionNo` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].planVersion.priceAmount` | Trường `PriceAmount` của `PagedResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].planVersion.billingPeriod` | Trường `BillingPeriod` của `PagedResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `items[].planVersion.planName` | Tên gói; Trường `PlanName` của `PagedResponse` | `string` | Cho phép null | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `"ACTIVE"` |
| `items[].startsAt` | Trường `StartsAt` của `PagedResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].endsAt` | Trường `EndsAt` của `PagedResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].billingInvoiceId` | Trường `BillingInvoiceId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].operation` | Trường `Operation` của `PagedResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `RENEW`, `CHANGE_PLAN` | `"INITIAL"` |
| `items[].cancelledAt` | Trường `CancelledAt` của `PagedResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].paymentVerified` | Trường `PaymentVerified` của `PagedResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].tenantOperational` | Trường `TenantOperational` của `PagedResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].activatesImmediatelyOnPayment` | Trường `ActivatesImmediatelyOnPayment` của `PagedResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalPages` | Trường `TotalPages` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Page >= 1 and pageSize between 1 and 100 are required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Thiếu nội dung yêu cầu đổi gói. |
| 409 | `ConflictException` | Yêu cầu đổi gói không khớp nguồn thanh toán. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/subscriptions",
  "detail": "Page >= 1 and pageSize between 1 and 100 are required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSubscriptionsController-GetAll-72c839bd4af2-activity.svg)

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
    N3["AdminSubscriptionsController.GetAll"]
    N2 --> N3
    N4["GetAdminTenantSubscriptionsQueryHandler.ReadInstructionsAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSubscriptionsActions.GetImmediateChangeInstructionsAsync"]
    N5 --> N6
    N7["SubscriptionStore.InstructionsAsync"]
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

![Sequence Diagram](diagrams/AdminSubscriptionsController-GetAll-72c839bd4af2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSubscriptionsController | `GetAll` |
| GetAdminTenantSubscriptionsQueryHandler | `ReadInstructionsAsync` |
| TenantSubscriptionsActions | `GetImmediateChangeInstructionsAsync` |
| SubscriptionStore | `InstructionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSubscriptionsController
    participant P2 as GetAdminTenantSubscriptionsQueryHandler
    participant P3 as TenantSubscriptionsActions
    participant P4 as SubscriptionStore
    participant P5 as PostgreSQL
    P0->>P1: GET GetAll
    P1->>P2: ReadInstructionsAsync
    P2->>P3: GetImmediateChangeInstructionsAsync
    P3->>P4: InstructionsAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
