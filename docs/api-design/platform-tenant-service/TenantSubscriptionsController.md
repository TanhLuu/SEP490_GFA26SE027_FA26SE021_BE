# TenantSubscriptionsController

Platform-Tenant — nền tảng và hiệp hội.
Xem, gia hạn, đổi gói, đối soát, kích hoạt và hủy đăng ký SaaS.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/subscriptions` | `GetAll` | [Chi tiết](#1-get-apitenantstenantidsubscriptions) |
| 2 | `GET` | `/api/tenants/{tenantId}/subscriptions/current` | `GetCurrent` | [Chi tiết](#2-get-apitenantstenantidsubscriptionscurrent) |
| 3 | `GET` | `/api/tenants/{tenantId}/subscriptions/{subscriptionId}` | `GetById` | [Chi tiết](#3-get-apitenantstenantidsubscriptionssubscriptionid) |
| 4 | `POST` | `/api/tenants/{tenantId}/subscriptions/renew` | `Renew` | [Chi tiết](#4-post-apitenantstenantidsubscriptionsrenew) |
| 5 | `GET` | `/api/tenants/{tenantId}/subscriptions/renewal-preview` | `RenewalPreview` | [Chi tiết](#5-get-apitenantstenantidsubscriptionsrenewal-preview) |
| 6 | `POST` | `/api/tenants/{tenantId}/subscriptions/change-plan` | `ChangePlan` | [Chi tiết](#6-post-apitenantstenantidsubscriptionschange-plan) |
| 7 | `POST` | `/api/tenants/{tenantId}/subscriptions/{subscriptionId}/reconcile` | `Reconcile` | [Chi tiết](#7-post-apitenantstenantidsubscriptionssubscriptionidreconcile) |
| 8 | `POST` | `/api/tenants/{tenantId}/subscriptions/{subscriptionId}/activate-now` | `ActivateNow` | [Chi tiết](#8-post-apitenantstenantidsubscriptionssubscriptionidactivate-now) |
| 9 | `POST` | `/api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel` | `Cancel` | [Chi tiết](#9-post-apitenantstenantidsubscriptionssubscriptionidcancel) |

## 1. GET /api/tenants/{tenantId}/subscriptions

Action: `GetAll`.

### Overview

Đọc/tra cứu thao tác `GetAll` của `TenantSubscriptionsController`. Luồng được xử lý bởi `GetTenantSubscriptionsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions` |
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
  "instance": "/api/tenants/{tenantId}/subscriptions",
  "detail": "Page >= 1 and pageSize between 1 and 100 are required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-GetAll-5301742e4660-activity.svg)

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
    N3["TenantSubscriptionsController.GetAll"]
    N2 --> N3
    N4["GetTenantSubscriptionsQueryHandler.ReadInstructionsAsync"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-GetAll-5301742e4660-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `GetAll` |
| GetTenantSubscriptionsQueryHandler | `ReadInstructionsAsync` |
| TenantSubscriptionsActions | `GetImmediateChangeInstructionsAsync` |
| SubscriptionStore | `InstructionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as GetTenantSubscriptionsQueryHandler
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

## 2. GET /api/tenants/{tenantId}/subscriptions/current

Action: `GetCurrent`.

### Overview

Đọc/tra cứu thao tác `GetCurrent` của `TenantSubscriptionsController`. Luồng được xử lý bởi `GetCurrentTenantSubscriptionQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/current` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/current` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/current` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/current HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/current` |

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
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Tenant has no current effective subscription. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/subscriptions/current",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-GetCurrent-0043df882d58-activity.svg)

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
    N3["TenantSubscriptionsController.GetCurrent"]
    N2 --> N3
    N4["GetCurrentTenantSubscriptionQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SubscriptionStore.ExistsAsync"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-GetCurrent-0043df882d58-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `GetCurrent` |
| GetCurrentTenantSubscriptionQueryHandler | `Handle` |
| SubscriptionStore | `ExistsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as GetCurrentTenantSubscriptionQueryHandler
    participant P3 as SubscriptionStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetCurrent
    P1->>P2: Handle
    P2->>P3: ExistsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/tenants/{tenantId}/subscriptions/{subscriptionId}

Action: `GetById`.

### Overview

Đọc/tra cứu thao tác `GetById` của `TenantSubscriptionsController`. Luồng được xử lý bởi `GetTenantSubscriptionQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/{subscriptionId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/{subscriptionId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}` |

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
  "instance": "/api/tenants/{tenantId}/subscriptions/{subscriptionId}",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-GetById-ee1e674cfc61-activity.svg)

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
    N3["TenantSubscriptionsController.GetById"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-GetById-ee1e674cfc61-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `GetById` |
| GetTenantSubscriptionQueryHandler | `ReadInstructionsAsync` |
| TenantSubscriptionsActions | `GetImmediateChangeInstructionsAsync` |
| SubscriptionStore | `InstructionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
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

## 4. POST /api/tenants/{tenantId}/subscriptions/renew

Action: `Renew`.

### Overview

Thực hiện thao tác `Renew` của `TenantSubscriptionsController`. Luồng được xử lý bởi `RenewTenantSubscriptionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/renew` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/renew` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/renew` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/renew HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/renew` |

Body `request` — `RenewSubscriptionRequest`:
```json
{
  "expectedPlanVersionId": "11111111-1111-4111-8111-111111111111",
  "expectedSubscriptionId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedPlanVersionId` | Trường `ExpectedPlanVersionId` của `RenewSubscriptionRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `expectedSubscriptionId` | Trường `ExpectedSubscriptionId` của `RenewSubscriptionRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `SubscriptionChangeResponse` (ví dụ):
```json
{
  "subscription": {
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
  },
  "warnings": [
    {
      "quotaId": "11111111-1111-4111-8111-111111111111",
      "usageValue": 1,
      "targetLimit": 1,
      "code": "EXAMPLE"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscription` | Trường `Subscription` của `SubscriptionChangeResponse` | `SubscriptionResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.planVersion` | Trường `PlanVersion` của `SubscriptionChangeResponse` | `SubscriptionPlanResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `subscription.planVersion.planId` | Trường `PlanId` của `SubscriptionChangeResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.planVersion.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.planVersion.versionNo` | Trường `VersionNo` của `SubscriptionChangeResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `subscription.planVersion.priceAmount` | Trường `PriceAmount` của `SubscriptionChangeResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `subscription.planVersion.billingPeriod` | Trường `BillingPeriod` của `SubscriptionChangeResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `subscription.planVersion.planName` | Tên gói; Trường `PlanName` của `SubscriptionChangeResponse` | `string` | Cho phép null | Xem Validation | `"Ví dụ"` |
| `subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `"ACTIVE"` |
| `subscription.startsAt` | Trường `StartsAt` của `SubscriptionChangeResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.endsAt` | Trường `EndsAt` của `SubscriptionChangeResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `SubscriptionChangeResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.operation` | Trường `Operation` của `SubscriptionChangeResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `RENEW`, `CHANGE_PLAN` | `"INITIAL"` |
| `subscription.cancelledAt` | Trường `CancelledAt` của `SubscriptionChangeResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.paymentVerified` | Trường `PaymentVerified` của `SubscriptionChangeResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `subscription.tenantOperational` | Trường `TenantOperational` của `SubscriptionChangeResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `subscription.activatesImmediatelyOnPayment` | Trường `ActivatesImmediatelyOnPayment` của `SubscriptionChangeResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `warnings` | Trường `Warnings` của `SubscriptionChangeResponse` | `array<QuotaChangeWarning>` | Không nullable theo kiểu | Xem Validation | `[{"quotaId":"11111111-1111-4111-8111-111111111111","usageValue":1,"targetLimit":1,"code":"EXAMPLE"}]` |
| `warnings[].quotaId` | Trường `QuotaId` của `SubscriptionChangeResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `warnings[].usageValue` | Trường `UsageValue` của `SubscriptionChangeResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].targetLimit` | Trường `TargetLimit` của `SubscriptionChangeResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Số tiền gói phải là số nguyên từ 1.000 đến 50.000.000 đồng để thanh toán qua PayOS. |
| 400 | `ApplicationValidationException` | Vui lòng xem thông tin gia hạn trước khi xác nhận. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | EndsAt must be later than StartsAt. |
| 400 | `DomainValidationException` | BillingPeriod has an unsupported value. |
| 400 | `DomainValidationException` | A future subscription cannot start before creation. |
| 400 | `SUBSCRIPTION_RENEWAL_UNAVAILABLE` | Gói hiện tại đã ngừng bán hoặc chưa có cấu hình được phép gia hạn. Vui lòng chọn Đổi gói. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Target PlanVersion was not found. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Hiệp hội phải đang hoạt động để mua hoặc gia hạn gói. |
| 409 | `ConflictException` | Đã có kỳ đăng ký chờ xử lý. Thanh toán hoặc hủy yêu cầu chưa trả tiền trước khi mua tiếp. |
| 409 | `ConflictException` | Không có gói đã thanh toán để gia hạn. |
| 409 | `ConflictException` | A current or completed subscription is required for renewal. |
| 409 | `ConflictException` | Thông tin gói hoặc kỳ đăng ký đã thay đổi. Vui lòng xem lại thông tin gia hạn trước khi xác nhận. |
| 409 | `ConflictException` | Target PlanVersion is not selectable at request time. |
| 409 | `ConflictException` | Change-plan requires a different PlanVersion. |
| 409 | `ConflictException` | Chỉ đổi gói mới được kích hoạt ngay sau thanh toán. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "instance": "/api/tenants/{tenantId}/subscriptions/renew",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-Renew-0ddd96099fe1-activity.svg)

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
    N3["TenantSubscriptionsController.Renew"]
    N2 --> N3
    N4["RenewTenantSubscriptionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSubscriptionsActions.GetWarningsAsync"]
    N5 --> N6
    N7["SubscriptionStore.QuotaCodeAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-Renew-0ddd96099fe1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `Renew` |
| RenewTenantSubscriptionCommandHandler | `Handle` |
| TenantSubscriptionsActions | `GetWarningsAsync` |
| SubscriptionStore | `QuotaCodeAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as RenewTenantSubscriptionCommandHandler
    participant P3 as TenantSubscriptionsActions
    participant P4 as SubscriptionStore
    participant P5 as PostgreSQL
    P0->>P1: POST Renew
    P1->>P2: Handle
    P2->>P3: GetWarningsAsync
    P3->>P4: QuotaCodeAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 5. GET /api/tenants/{tenantId}/subscriptions/renewal-preview

Action: `RenewalPreview`.

### Overview

Đọc/tra cứu thao tác `RenewalPreview` của `TenantSubscriptionsController`. Luồng được xử lý bởi `GetSubscriptionRenewalPreviewQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/renewal-preview` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/renewal-preview` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/renewal-preview` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_MANAGE` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/renewal-preview HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/renewal-preview` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SubscriptionRenewalPreviewResponse` (ví dụ):
```json
{
  "subscriptionId": "11111111-1111-4111-8111-111111111111",
  "planName": "Ví dụ",
  "currentConfiguration": {
    "planVersionId": "11111111-1111-4111-8111-111111111111",
    "planId": "11111111-1111-4111-8111-111111111111",
    "versionNo": 1,
    "priceAmount": 100000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-11-22T09:00:00+07:00",
    "effectiveTo": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "features": [
      {
        "featureId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "status": "ACTIVE"
      }
    ],
    "quotas": [
      {
        "quotaId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "unit": "Ví dụ",
        "limitValue": 1
      }
    ]
  },
  "renewalConfiguration": {
    "planVersionId": "11111111-1111-4111-8111-111111111111",
    "planId": "11111111-1111-4111-8111-111111111111",
    "versionNo": 1,
    "priceAmount": 100000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-11-22T09:00:00+07:00",
    "effectiveTo": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "features": [
      {
        "featureId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "status": "ACTIVE"
      }
    ],
    "quotas": [
      {
        "quotaId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "unit": "Ví dụ",
        "limitValue": 1
      }
    ]
  },
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "priceChanged": false,
  "benefitsChanged": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `planName` | Trường `PlanName` của `SubscriptionRenewalPreviewResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `currentConfiguration` | Trường `CurrentConfiguration` của `SubscriptionRenewalPreviewResponse` | `PlanVersionResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `currentConfiguration.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentConfiguration.planId` | Trường `PlanId` của `SubscriptionRenewalPreviewResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentConfiguration.versionNo` | Trường `VersionNo` của `SubscriptionRenewalPreviewResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `currentConfiguration.priceAmount` | Trường `PriceAmount` của `SubscriptionRenewalPreviewResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `currentConfiguration.billingPeriod` | Trường `BillingPeriod` của `SubscriptionRenewalPreviewResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `currentConfiguration.effectiveFrom` | Trường `EffectiveFrom` của `SubscriptionRenewalPreviewResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `currentConfiguration.effectiveTo` | Trường `EffectiveTo` của `SubscriptionRenewalPreviewResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `currentConfiguration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `currentConfiguration.features` | Trường `Features` của `SubscriptionRenewalPreviewResponse` | `array<PlanVersionFeatureResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `currentConfiguration.features[].featureId` | Trường `FeatureId` của `SubscriptionRenewalPreviewResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentConfiguration.features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `currentConfiguration.features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `currentConfiguration.features[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `currentConfiguration.quotas` | Trường `Quotas` của `SubscriptionRenewalPreviewResponse` | `array<PlanVersionQuotaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `currentConfiguration.quotas[].quotaId` | Trường `QuotaId` của `SubscriptionRenewalPreviewResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentConfiguration.quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `currentConfiguration.quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `currentConfiguration.quotas[].unit` | Trường `Unit` của `SubscriptionRenewalPreviewResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `currentConfiguration.quotas[].limitValue` | Trường `LimitValue` của `SubscriptionRenewalPreviewResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `renewalConfiguration` | Trường `RenewalConfiguration` của `SubscriptionRenewalPreviewResponse` | `PlanVersionResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `renewalConfiguration.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `renewalConfiguration.planId` | Trường `PlanId` của `SubscriptionRenewalPreviewResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `renewalConfiguration.versionNo` | Trường `VersionNo` của `SubscriptionRenewalPreviewResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `renewalConfiguration.priceAmount` | Trường `PriceAmount` của `SubscriptionRenewalPreviewResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `renewalConfiguration.billingPeriod` | Trường `BillingPeriod` của `SubscriptionRenewalPreviewResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `renewalConfiguration.effectiveFrom` | Trường `EffectiveFrom` của `SubscriptionRenewalPreviewResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `renewalConfiguration.effectiveTo` | Trường `EffectiveTo` của `SubscriptionRenewalPreviewResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `renewalConfiguration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `renewalConfiguration.features` | Trường `Features` của `SubscriptionRenewalPreviewResponse` | `array<PlanVersionFeatureResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `renewalConfiguration.features[].featureId` | Trường `FeatureId` của `SubscriptionRenewalPreviewResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `renewalConfiguration.features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `renewalConfiguration.features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `renewalConfiguration.features[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `renewalConfiguration.quotas` | Trường `Quotas` của `SubscriptionRenewalPreviewResponse` | `array<PlanVersionQuotaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `renewalConfiguration.quotas[].quotaId` | Trường `QuotaId` của `SubscriptionRenewalPreviewResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `renewalConfiguration.quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `renewalConfiguration.quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `renewalConfiguration.quotas[].unit` | Trường `Unit` của `SubscriptionRenewalPreviewResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `renewalConfiguration.quotas[].limitValue` | Trường `LimitValue` của `SubscriptionRenewalPreviewResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `startsAt` | Trường `StartsAt` của `SubscriptionRenewalPreviewResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `SubscriptionRenewalPreviewResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `priceChanged` | Trường `PriceChanged` của `SubscriptionRenewalPreviewResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `benefitsChanged` | Trường `BenefitsChanged` của `SubscriptionRenewalPreviewResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | BillingPeriod has an unsupported value. |
| 400 | `SUBSCRIPTION_RENEWAL_UNAVAILABLE` | Gói hiện tại đã ngừng bán hoặc chưa có cấu hình được phép gia hạn. Vui lòng chọn Đổi gói. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Không tìm thấy hiệp hội. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Hiệp hội phải đang hoạt động để mua hoặc gia hạn gói. |
| 409 | `ConflictException` | Đã có kỳ đăng ký chờ xử lý. Thanh toán hoặc hủy yêu cầu chưa trả tiền trước khi mua tiếp. |
| 409 | `ConflictException` | Không có gói đã thanh toán để gia hạn. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/subscriptions/renewal-preview",
  "detail": "Nhánh lỗi tại Guard.Defined"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-RenewalPreview-3e00ede1afb2-activity.svg)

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
    N3["TenantSubscriptionsController.RenewalPreview"]
    N2 --> N3
    N4["GetSubscriptionRenewalPreviewQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SubscriptionStore.InTransactionAsync"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-RenewalPreview-3e00ede1afb2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `RenewalPreview` |
| GetSubscriptionRenewalPreviewQueryHandler | `Handle` |
| SubscriptionStore | `InTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as GetSubscriptionRenewalPreviewQueryHandler
    participant P3 as SubscriptionStore
    participant P4 as PostgreSQL
    P0->>P1: GET RenewalPreview
    P1->>P2: Handle
    P2->>P3: InTransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/tenants/{tenantId}/subscriptions/change-plan

Action: `ChangePlan`.

### Overview

Thực hiện thao tác `ChangePlan` của `TenantSubscriptionsController`. Luồng được xử lý bởi `ChangeTenantSubscriptionPlanCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/change-plan` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/change-plan` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/change-plan` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/change-plan HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/change-plan` |

Body `request` — `ChangeSubscriptionPlanRequest`:
```json
{
  "targetPlanVersionId": "11111111-1111-4111-8111-111111111111",
  "acceptRemainingTimeLoss": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `targetPlanVersionId` | Trường `TargetPlanVersionId` của `ChangeSubscriptionPlanRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `acceptRemainingTimeLoss` | Trường `AcceptRemainingTimeLoss` của `ChangeSubscriptionPlanRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Response sample

Schema `SubscriptionChangeResponse` (ví dụ):
```json
{
  "subscription": {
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
  },
  "warnings": [
    {
      "quotaId": "11111111-1111-4111-8111-111111111111",
      "usageValue": 1,
      "targetLimit": 1,
      "code": "EXAMPLE"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscription` | Trường `Subscription` của `SubscriptionChangeResponse` | `SubscriptionResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.planVersion` | Trường `PlanVersion` của `SubscriptionChangeResponse` | `SubscriptionPlanResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `subscription.planVersion.planId` | Trường `PlanId` của `SubscriptionChangeResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.planVersion.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.planVersion.versionNo` | Trường `VersionNo` của `SubscriptionChangeResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `subscription.planVersion.priceAmount` | Trường `PriceAmount` của `SubscriptionChangeResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `subscription.planVersion.billingPeriod` | Trường `BillingPeriod` của `SubscriptionChangeResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `subscription.planVersion.planName` | Tên gói; Trường `PlanName` của `SubscriptionChangeResponse` | `string` | Cho phép null | Xem Validation | `"Ví dụ"` |
| `subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `"ACTIVE"` |
| `subscription.startsAt` | Trường `StartsAt` của `SubscriptionChangeResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.endsAt` | Trường `EndsAt` của `SubscriptionChangeResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `SubscriptionChangeResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.operation` | Trường `Operation` của `SubscriptionChangeResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `RENEW`, `CHANGE_PLAN` | `"INITIAL"` |
| `subscription.cancelledAt` | Trường `CancelledAt` của `SubscriptionChangeResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.paymentVerified` | Trường `PaymentVerified` của `SubscriptionChangeResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `subscription.tenantOperational` | Trường `TenantOperational` của `SubscriptionChangeResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `subscription.activatesImmediatelyOnPayment` | Trường `ActivatesImmediatelyOnPayment` của `SubscriptionChangeResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `warnings` | Trường `Warnings` của `SubscriptionChangeResponse` | `array<QuotaChangeWarning>` | Không nullable theo kiểu | Xem Validation | `[{"quotaId":"11111111-1111-4111-8111-111111111111","usageValue":1,"targetLimit":1,"code":"EXAMPLE"}]` |
| `warnings[].quotaId` | Trường `QuotaId` của `SubscriptionChangeResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `warnings[].usageValue` | Trường `UsageValue` của `SubscriptionChangeResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].targetLimit` | Trường `TargetLimit` của `SubscriptionChangeResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Số tiền gói phải là số nguyên từ 1.000 đến 50.000.000 đồng để thanh toán qua PayOS. |
| 400 | `ApplicationValidationException` | TargetPlanVersionId is required. |
| 400 | `ApplicationValidationException` | Cần xác nhận mất thời gian còn lại của gói cũ trước khi đổi gói ngay. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | EndsAt must be later than StartsAt. |
| 400 | `DomainValidationException` | BillingPeriod has an unsupported value. |
| 400 | `DomainValidationException` | A future subscription cannot start before creation. |
| 400 | `SUBSCRIPTION_RENEWAL_UNAVAILABLE` | Gói hiện tại đã ngừng bán hoặc chưa có cấu hình được phép gia hạn. Vui lòng chọn Đổi gói. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Target PlanVersion was not found. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Hiệp hội phải đang hoạt động để mua hoặc gia hạn gói. |
| 409 | `ConflictException` | Đã có kỳ đăng ký chờ xử lý. Thanh toán hoặc hủy yêu cầu chưa trả tiền trước khi mua tiếp. |
| 409 | `ConflictException` | Không có gói đã thanh toán để gia hạn. |
| 409 | `ConflictException` | A current or completed subscription is required for renewal. |
| 409 | `ConflictException` | Thông tin gói hoặc kỳ đăng ký đã thay đổi. Vui lòng xem lại thông tin gia hạn trước khi xác nhận. |
| 409 | `ConflictException` | Target PlanVersion is not selectable at request time. |
| 409 | `ConflictException` | Change-plan requires a different PlanVersion. |
| 409 | `ConflictException` | Chỉ đổi gói mới được kích hoạt ngay sau thanh toán. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "instance": "/api/tenants/{tenantId}/subscriptions/change-plan",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-ChangePlan-c63255798ebc-activity.svg)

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
    N3["TenantSubscriptionsController.ChangePlan"]
    N2 --> N3
    N4["ChangeTenantSubscriptionPlanCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSubscriptionsActions.GetWarningsAsync"]
    N5 --> N6
    N7["SubscriptionStore.QuotaCodeAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-ChangePlan-c63255798ebc-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `ChangePlan` |
| ChangeTenantSubscriptionPlanCommandHandler | `Handle` |
| TenantSubscriptionsActions | `GetWarningsAsync` |
| SubscriptionStore | `QuotaCodeAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as ChangeTenantSubscriptionPlanCommandHandler
    participant P3 as TenantSubscriptionsActions
    participant P4 as SubscriptionStore
    participant P5 as PostgreSQL
    P0->>P1: POST ChangePlan
    P1->>P2: Handle
    P2->>P3: GetWarningsAsync
    P3->>P4: QuotaCodeAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 7. POST /api/tenants/{tenantId}/subscriptions/{subscriptionId}/reconcile

Action: `Reconcile`.

### Overview

Thực hiện thao tác `Reconcile` của `TenantSubscriptionsController`. Luồng được xử lý bởi `ReconcileTenantSubscriptionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/reconcile` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/{subscriptionId}/reconcile` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/{subscriptionId}/reconcile` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_MANAGE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/11111111-1111-4111-8111-111111111111/reconcile HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/reconcile` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/reconcile` |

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
| 400 | `DomainValidationException` | Initial plan does not match the cancelled subscription. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Subscription was not found. |
| 404 | `NotFoundException` | Subscription was not found in this Tenant. |
| 409 | `ConflictException` | Billing invoice does not match the Platform subscription. |
| 409 | `ConflictException` | A collected invoice cannot cancel a subscription. |
| 409 | `ConflictException` | Billing amount does not match the subscribed plan. |
| 409 | `ConflictException` | A paid or active term cannot be cancelled by an unpaid invoice. |
| 409 | `ConflictException` | Thiếu nội dung yêu cầu đổi gói. |
| 409 | `ConflictException` | Yêu cầu đổi gói không khớp nguồn thanh toán. |
| 503 | `ServiceUnavailableException` | Subscription synchronization is unavailable. |
| 503 | `ServiceUnavailableException` | Initial billing is temporarily unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/subscriptions/{subscriptionId}/reconcile",
  "detail": "Initial plan does not match the cancelled subscription."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-Reconcile-91cc952e86e3-activity.svg)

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
    N3["TenantSubscriptionsController.Reconcile"]
    N2 --> N3
    N4["ReconcileTenantSubscriptionCommandHandler.ReadInstructionsAsync"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-Reconcile-91cc952e86e3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `Reconcile` |
| ReconcileTenantSubscriptionCommandHandler | `ReadInstructionsAsync` |
| TenantSubscriptionsActions | `GetImmediateChangeInstructionsAsync` |
| SubscriptionStore | `InstructionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as ReconcileTenantSubscriptionCommandHandler
    participant P3 as TenantSubscriptionsActions
    participant P4 as SubscriptionStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reconcile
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

## 8. POST /api/tenants/{tenantId}/subscriptions/{subscriptionId}/activate-now

Action: `ActivateNow`.

### Overview

Thực hiện thao tác `ActivateNow` của `TenantSubscriptionsController`. Luồng được xử lý bởi `ActivateTenantSubscriptionNowCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/activate-now` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/{subscriptionId}/activate-now` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/{subscriptionId}/activate-now` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/11111111-1111-4111-8111-111111111111/activate-now HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/activate-now` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/activate-now` |

Body `request` — `ActivateSubscriptionNowRequest`:
```json
{
  "acceptRemainingTimeLoss": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `acceptRemainingTimeLoss` | Trường `AcceptRemainingTimeLoss` của `ActivateSubscriptionNowRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Cần xác nhận mất thời gian còn lại của gói cũ trước khi kích hoạt ngay. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | BillingPeriod has an unsupported value. |
| 400 | `DomainValidationException` | Chỉ áp dụng ngay kỳ đổi gói hoặc gia hạn đã xác nhận thanh toán. |
| 400 | `DomainValidationException` | Kỳ đã thanh toán không còn chờ áp dụng. |
| 400 | `DomainValidationException` | Chỉ kết thúc sớm gói đang có hiệu lực. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Không tìm thấy kỳ đăng ký của hiệp hội. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Hiệp hội phải đang hoạt động để đổi gói ngay. |
| 409 | `ConflictException` | Chỉ áp dụng ngay kỳ đổi gói hoặc gia hạn đã xác nhận thanh toán của hiệp hội. |
| 409 | `ConflictException` | Kỳ đã thanh toán không còn chờ áp dụng. |
| 409 | `ConflictException` | Kỳ đổi gói sẽ trùng với một kỳ đã có hiệu lực. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/subscriptions/{subscriptionId}/activate-now",
  "detail": "Cần xác nhận mất thời gian còn lại của gói cũ trước khi kích hoạt ngay."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-ActivateNow-da82d4f62eaf-activity.svg)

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
    N3["TenantSubscriptionsController.ActivateNow"]
    N2 --> N3
    N4["ActivateTenantSubscriptionNowCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SubscriptionStore.InTransactionAsync"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-ActivateNow-da82d4f62eaf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `ActivateNow` |
| ActivateTenantSubscriptionNowCommandHandler | `Handle` |
| SubscriptionStore | `InTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as ActivateTenantSubscriptionNowCommandHandler
    participant P3 as SubscriptionStore
    participant P4 as PostgreSQL
    P0->>P1: POST ActivateNow
    P1->>P2: Handle
    P2->>P3: InTransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. POST /api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `TenantSubscriptionsController`. Luồng được xử lý bởi `CancelTenantSubscriptionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUBSCRIPTION_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/cancel` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/subscriptions/{subscriptionId:guid}/cancel` |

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
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Subscription was not found in this Tenant. |
| 409 | `ConflictException` | Subscription changes are unavailable while the Tenant is suspended. |
| 409 | `ConflictException` | The original subscription invoice request is missing. |
| 409 | `ConflictException` | The original subscription invoice request is invalid. |
| 409 | `ConflictException` | Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán. Gói đã thanh toán tiếp tục theo thời hạn đã mua. |
| 409 | `ConflictException` | Chỉ hủy gói đầu khi hiệp hội còn chờ kích hoạt và chưa thanh toán. |
| 409 | `ConflictException` | The original subscription invoice request is missing. |
| 409 | `ConflictException` | The subscription invoice request does not match its source. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Chưa thể hủy kỳ: hóa đơn đã thu tiền hoặc chưa xác nhận đóng thanh toán. Kiểm tra hóa đơn trước khi thử lại. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `ServiceUnavailableException` | Subscription billing cancellation is unavailable. |
| 503 | `ServiceUnavailableException` | Billing has not confirmed invoice cancellation. |
| 503 | `ServiceUnavailableException` | Chưa hủy được hóa đơn tại Billing. Kỳ đăng ký chưa được hủy; vui lòng thử lại. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel",
  "detail": "Nhánh lỗi tại AssociationRegistrationStatusRules.EnsureStatus"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantSubscriptionsController-Cancel-79c6ce06b368-activity.svg)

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
    N3["TenantSubscriptionsController.Cancel"]
    N2 --> N3
    N4["CancelTenantSubscriptionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSubscriptionsActions.CancelCoreAsync"]
    N5 --> N6
    N7["SubscriptionStore.InTransactionAsync"]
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

![Sequence Diagram](diagrams/TenantSubscriptionsController-Cancel-79c6ce06b368-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantSubscriptionsController | `Cancel` |
| CancelTenantSubscriptionCommandHandler | `Handle` |
| TenantSubscriptionsActions | `CancelCoreAsync` |
| SubscriptionStore | `InTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantSubscriptionsController
    participant P2 as CancelTenantSubscriptionCommandHandler
    participant P3 as TenantSubscriptionsActions
    participant P4 as SubscriptionStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: Handle
    P2->>P3: CancelCoreAsync
    P3->>P4: InTransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
