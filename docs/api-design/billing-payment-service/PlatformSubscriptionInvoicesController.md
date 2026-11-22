# PlatformSubscriptionInvoicesController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `PlatformSubscriptionInvoicesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/billing/platform-subscription-invoices` | `Create` | [Chi tiết](#1-post-apiinternalbillingplatform-subscription-invoices) |
| 2 | `GET` | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}` | `Get` | [Chi tiết](#2-get-apiinternalbillingplatform-subscription-invoicesby-sourcesubscriptionid) |
| 3 | `POST` | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/payment-intents` | `Pay` | [Chi tiết](#3-post-apiinternalbillingplatform-subscription-invoicesby-sourcesubscriptionidpayment-intents) |
| 4 | `POST` | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/payment-intents/{intentId}/refresh` | `Refresh` | [Chi tiết](#4-post-apiinternalbillingplatform-subscription-invoicesby-sourcesubscriptionidpayment-intentsintentidrefresh) |
| 5 | `POST` | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/cancel` | `Cancel` | [Chi tiết](#5-post-apiinternalbillingplatform-subscription-invoicesby-sourcesubscriptionidcancel) |

## 1. POST /api/internal/billing/platform-subscription-invoices

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `PlatformSubscriptionInvoicesController`. Luồng được xử lý bởi `CreateCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/billing/platform-subscription-invoices` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/platform-subscription-invoices` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_PLATFORM_SUBSCRIPTION_REQUEST` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `SOURCE_IDEMPOTENCY_CONFLICT` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` |
| `INVALID_INVOICE_IDENTITY` |
| `INVALID_DUE_AT` |
| `INVALID_INVOICE_DISCOUNT` |
| `INVOICE_VERSION_CONFLICT` |
| `INVALID_HISTORY_REASON` |
| `INVALID_INVOICE_TRANSITION` |
| `INVALID_INVOICE_PARTIES` |
| `INVALID_INVOICE_ACTOR` |
| `INVALID_INVOICE_DESCRIPTION` |
| `INVALID_PRICE_SOURCE` |
| `INVALID_INVOICE_PRICE` |
| `INVOICE_TOTAL_INVARIANT_VIOLATION` |

### Request sample

```http
POST /api/internal/billing/platform-subscription-invoices HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `PlatformSubscriptionInvoiceRequestV1`:
```json
{
  "subscriptionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "planVersionId": "11111111-1111-4111-8111-111111111111",
  "amount": 100000,
  "billingPeriod": "Ví dụ",
  "operation": "Ví dụ",
  "dueAt": "2026-11-22T09:00:00+07:00",
  "planName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `amount` | Số tiền | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `billingPeriod` | Trường `BillingPeriod` của `PlatformSubscriptionInvoiceRequestV1` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `operation` | Trường `Operation` của `PlatformSubscriptionInvoiceRequestV1` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `dueAt` | Trường `DueAt` của `PlatformSubscriptionInvoiceRequestV1` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `planName` | Trường `PlanName` của `PlatformSubscriptionInvoiceRequestV1` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `InvoiceResultV1` (ví dụ):
```json
{
  "invoiceId": "11111111-1111-4111-8111-111111111111",
  "invoiceNumber": "Ví dụ",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "sourceType": "PLATFORM_SUBSCRIPTION",
  "sourceId": "11111111-1111-4111-8111-111111111111",
  "payerType": "TENANT",
  "payerId": "11111111-1111-4111-8111-111111111111",
  "payeeType": "PLATFORM",
  "payeeId": null,
  "subtotal": 1,
  "totalAmount": 100000,
  "paidAmount": 100000,
  "status": "DRAFT",
  "issuedAt": null,
  "dueAt": null,
  "version": 1,
  "discountAmount": 100000,
  "discountDescription": null,
  "paidAt": null,
  "description": "Ví dụ",
  "priceSourceType": "Ví dụ",
  "priceSourceId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoiceNumber` | Trường `InvoiceNumber` của `InvoiceResultV1` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `sourceType` | Trường `SourceType` của `InvoiceResultV1` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `sourceId` | Trường `SourceId` của `InvoiceResultV1` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `payerType` | Trường `PayerType` của `InvoiceResultV1` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `payerId` | Trường `PayerId` của `InvoiceResultV1` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `payeeType` | Trường `PayeeType` của `InvoiceResultV1` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `payeeId` | Trường `PayeeId` của `InvoiceResultV1` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subtotal` | Trường `Subtotal` của `InvoiceResultV1` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalAmount` | Trường `TotalAmount` của `InvoiceResultV1` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `paidAmount` | Trường `PaidAmount` của `InvoiceResultV1` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `issuedAt` | Trường `IssuedAt` của `InvoiceResultV1` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `dueAt` | Trường `DueAt` của `InvoiceResultV1` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `InvoiceResultV1` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `discountAmount` | Trường `DiscountAmount` của `InvoiceResultV1` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `discountDescription` | Trường `DiscountDescription` của `InvoiceResultV1` | `string` | Cho phép null | Xem Validation | `null` |
| `paidAt` | Trường `PaidAt` của `InvoiceResultV1` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `priceSourceType` | Trường `PriceSourceType` của `InvoiceResultV1` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `priceSourceId` | Trường `PriceSourceId` của `InvoiceResultV1` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

Schema `MembershipFeeInvoiceOutcome` (ví dụ):
```json
{
  "created": false,
  "invoice": {
    "invoiceId": "11111111-1111-4111-8111-111111111111",
    "invoiceNumber": "Ví dụ",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "sourceType": "PLATFORM_SUBSCRIPTION",
    "sourceId": "11111111-1111-4111-8111-111111111111",
    "payerType": "TENANT",
    "payerId": "11111111-1111-4111-8111-111111111111",
    "payeeType": "PLATFORM",
    "payeeId": null,
    "subtotal": 1,
    "totalAmount": 100000,
    "paidAmount": 100000,
    "status": "DRAFT",
    "issuedAt": null,
    "dueAt": null,
    "version": 1,
    "discountAmount": 100000,
    "discountDescription": null,
    "paidAt": null,
    "description": "Ví dụ",
    "priceSourceType": "Ví dụ",
    "priceSourceId": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `created` | Trường `Created` của `MembershipFeeInvoiceOutcome` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `invoice` | Trường `Invoice` của `MembershipFeeInvoiceOutcome` | `InvoiceResultV1` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoiceNumber` | Trường `InvoiceNumber` của `MembershipFeeInvoiceOutcome` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.sourceType` | Trường `SourceType` của `MembershipFeeInvoiceOutcome` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `invoice.sourceId` | Trường `SourceId` của `MembershipFeeInvoiceOutcome` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payerType` | Trường `PayerType` của `MembershipFeeInvoiceOutcome` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `invoice.payerId` | Trường `PayerId` của `MembershipFeeInvoiceOutcome` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payeeType` | Trường `PayeeType` của `MembershipFeeInvoiceOutcome` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `invoice.payeeId` | Trường `PayeeId` của `MembershipFeeInvoiceOutcome` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.subtotal` | Trường `Subtotal` của `MembershipFeeInvoiceOutcome` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.totalAmount` | Trường `TotalAmount` của `MembershipFeeInvoiceOutcome` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.paidAmount` | Trường `PaidAmount` của `MembershipFeeInvoiceOutcome` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.issuedAt` | Trường `IssuedAt` của `MembershipFeeInvoiceOutcome` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.dueAt` | Trường `DueAt` của `MembershipFeeInvoiceOutcome` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.version` | Trường `Version` của `MembershipFeeInvoiceOutcome` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.discountAmount` | Trường `DiscountAmount` của `MembershipFeeInvoiceOutcome` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.discountDescription` | Trường `DiscountDescription` của `MembershipFeeInvoiceOutcome` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.paidAt` | Trường `PaidAt` của `MembershipFeeInvoiceOutcome` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceType` | Trường `PriceSourceType` của `MembershipFeeInvoiceOutcome` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceId` | Trường `PriceSourceId` của `MembershipFeeInvoiceOutcome` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PLATFORM_SUBSCRIPTION_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `SOURCE_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InvoicePolicyException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PLATFORM_SUBSCRIPTION_REQUEST",
  "code": "INVALID_PLATFORM_SUBSCRIPTION_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PlatformSubscriptionInvoicesController-Create-95aebd2ee5f3-activity.svg)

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
    N3["PlatformSubscriptionInvoicesController.Create"]
    N2 --> N3
    N4["CreateCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InvoiceStore.InSourceTransactionAsync"]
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

![Sequence Diagram](diagrams/PlatformSubscriptionInvoicesController-Create-95aebd2ee5f3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformSubscriptionInvoicesController | `Create` |
| CreateCommandHandler | `Handle` |
| InvoiceStore | `InSourceTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformSubscriptionInvoicesController
    participant P2 as CreateCommandHandler
    participant P3 as InvoiceStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: InSourceTransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PlatformSubscriptionInvoicesController`. Luồng được xử lý bởi `GetQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_SOURCE_ID` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` |

### Request sample

```http
GET /api/internal/billing/platform-subscription-invoices/by-source/11111111-1111-4111-8111-111111111111?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `InvoiceDetail` (ví dụ):
```json
{
  "invoice": {
    "invoiceId": "11111111-1111-4111-8111-111111111111",
    "invoiceNumber": "Ví dụ",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "sourceType": "PLATFORM_SUBSCRIPTION",
    "sourceId": "11111111-1111-4111-8111-111111111111",
    "payerType": "TENANT",
    "payerId": "11111111-1111-4111-8111-111111111111",
    "payeeType": "PLATFORM",
    "payeeId": null,
    "subtotal": 1,
    "totalAmount": 100000,
    "paidAmount": 100000,
    "status": "DRAFT",
    "issuedAt": null,
    "dueAt": null,
    "version": 1,
    "discountAmount": 100000,
    "discountDescription": null,
    "paidAt": null,
    "description": "Ví dụ",
    "priceSourceType": "Ví dụ",
    "priceSourceId": null
  },
  "history": [
    {
      "invoiceStatusHistoryId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "DRAFT",
      "reason": null,
      "changedByType": "SYSTEM",
      "changedById": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoice` | Trường `Invoice` của `InvoiceDetail` | `InvoiceResultV1` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoiceNumber` | Trường `InvoiceNumber` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.sourceType` | Trường `SourceType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `invoice.sourceId` | Trường `SourceId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payerType` | Trường `PayerType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `invoice.payerId` | Trường `PayerId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payeeType` | Trường `PayeeType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `invoice.payeeId` | Trường `PayeeId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.subtotal` | Trường `Subtotal` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.totalAmount` | Trường `TotalAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.paidAmount` | Trường `PaidAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.issuedAt` | Trường `IssuedAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.dueAt` | Trường `DueAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.version` | Trường `Version` của `InvoiceDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.discountAmount` | Trường `DiscountAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.discountDescription` | Trường `DiscountDescription` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.paidAt` | Trường `PaidAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceType` | Trường `PriceSourceType` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceId` | Trường `PriceSourceId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history` | Trường `History` của `InvoiceDetail` | `array<InvoiceHistoryView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].invoiceStatusHistoryId` | Trường `InvoiceStatusHistoryId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `InvoiceDetail` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `history[].reason` | Trường `Reason` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedByType` | Trường `ChangedByType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SYSTEM`, `ACCOUNT`, `PROVIDER` | `"SYSTEM"` |
| `history[].changedById` | Trường `ChangedById` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `InvoiceDetail` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_SOURCE_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_SOURCE_ID",
  "code": "INVALID_SOURCE_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PlatformSubscriptionInvoicesController-Get-f7da2129cea1-activity.svg)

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
    N3["PlatformSubscriptionInvoicesController.Get"]
    N2 --> N3
    N4["GetQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InvoiceDetailActions.DetailAsync"]
    N5 --> N6
    N7["InvoiceStore.HistoryAsync"]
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

![Sequence Diagram](diagrams/PlatformSubscriptionInvoicesController-Get-f7da2129cea1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformSubscriptionInvoicesController | `Get` |
| GetQueryHandler | `Handle` |
| InvoiceDetailActions | `DetailAsync` |
| InvoiceStore | `HistoryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformSubscriptionInvoicesController
    participant P2 as GetQueryHandler
    participant P3 as InvoiceDetailActions
    participant P4 as InvoiceStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: DetailAsync
    P3->>P4: HistoryAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/payment-intents

Action: `Pay`.

### Overview

Thực hiện thao tác `Pay` của `PlatformSubscriptionInvoicesController`. Luồng được xử lý bởi `PlatformSourceQuery`, `CreatePlatformCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}/payment-intents` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/payment-intents` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_SOURCE_ID` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` |
| `INVALID_PAYMENT_REQUEST` |
| `PLATFORM_PAYMENT_SOURCE_MISMATCH` |
| `PAYMENT_REQUEST_CONFLICT` |
| `EVENT_PAYMENT_HOLD_EXPIRED` |
| `PAYMENT_DEADLINE_EXPIRED` |
| `PAYMENT_REQUIRES_RECONCILIATION` |
| `INVALID_PAYMENT_PAYEE` |
| `INVALID_RETURN_PATH` |
| `UNAUTHENTICATED` |
| `PAYMENT_SCOPE_FORBIDDEN` |
| `TENANT_ON_HOLD` |
| `PAYER_ON_HOLD` |
| `INVOICE_NOT_PAYABLE` |
| `PAYMENT_AMOUNT_UNSUPPORTED` |
| `PAYMENT_CHANNEL_UNAVAILABLE` |
| `PAYMENT_DESTINATION_CHANGED` |
| `PAYOS_RESULT_MISMATCH` |
| `PAYOS_RESULT_TIME_INVALID` |
| `PAYMENT_INTENT_TERMINAL_CONFLICT` |
| `PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED` |
| `INVOICE_PAYMENT_INVARIANT_VIOLATION` |
| `INVOICE_VERSION_CONFLICT` |
| `INVALID_HISTORY_REASON` |
| `INVALID_INVOICE_TRANSITION` |
| `MERCHANT_CREDENTIAL_NOT_AVAILABLE` |
| `PAYMENT_INVOICE_MISMATCH` |
| `RECEIPT_INVOICE_NOT_COLLECTED` |
| `INVALID_INVOICE_ACTOR` |
| `INVALID_INVOICE_IDENTITY` |
| `INVALID_INVOICE_PARTIES` |
| `PAYMENT_NOT_VERIFIED` |

### Request sample

```http
POST /api/internal/billing/platform-subscription-invoices/by-source/11111111-1111-4111-8111-111111111111/payment-intents?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}/payment-intents` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `request` — `CreatePaymentIntent`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "returnOrigin": null,
  "registrationId": null,
  "returnPath": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `returnOrigin` | Trường `ReturnOrigin` của `CreatePaymentIntent` | `string` | Cho phép null | Xem Validation | `null` |
| `registrationId` | Trường `RegistrationId` của `CreatePaymentIntent` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `returnPath` | Trường `ReturnPath` của `CreatePaymentIntent` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PaymentLaunch` (ví dụ):
```json
{
  "intent": {
    "paymentIntentId": "11111111-1111-4111-8111-111111111111",
    "invoiceId": "11111111-1111-4111-8111-111111111111",
    "clientRequestId": "11111111-1111-4111-8111-111111111111",
    "requestedAmount": 100000,
    "status": "CREATED",
    "providerReference": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "providerStatus": null,
    "providerAmountPaid": null,
    "expiresAt": null,
    "providerSyncedAt": null,
    "providerDetails": {
      "paymentLinkId": null,
      "description": null,
      "createdAt": null,
      "cancelledAt": null,
      "cancellationReason": null,
      "amountRemaining": null,
      "transactions": [
        {
          "reference": "Ví dụ",
          "amount": 100000,
          "occurredAt": null
        }
      ]
    }
  },
  "payUrl": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `intent` | Trường `Intent` của `PaymentLaunch` | `PaymentIntentView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `intent.paymentIntentId` | Trường `PaymentIntentId` của `PaymentLaunch` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `intent.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `intent.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `intent.requestedAmount` | Trường `RequestedAmount` của `PaymentLaunch` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `intent.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `CREATED`, `PENDING`, `SUCCEEDED`, `FAILED`, `CANCELLED`, `EXPIRED` | `"CREATED"` |
| `intent.providerReference` | Trường `ProviderReference` của `PaymentLaunch` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `intent.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `intent.providerStatus` | Trường `ProviderStatus` của `PaymentLaunch` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerAmountPaid` | Trường `ProviderAmountPaid` của `PaymentLaunch` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `intent.expiresAt` | Trường `ExpiresAt` của `PaymentLaunch` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerSyncedAt` | Trường `ProviderSyncedAt` của `PaymentLaunch` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails` | Trường `ProviderDetails` của `PaymentLaunch` | `PayOsPaymentDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `intent.providerDetails.paymentLinkId` | Trường `PaymentLinkId` của `PaymentLaunch` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.cancelledAt` | Trường `CancelledAt` của `PaymentLaunch` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.cancellationReason` | Trường `CancellationReason` của `PaymentLaunch` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.amountRemaining` | Trường `AmountRemaining` của `PaymentLaunch` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.transactions` | Trường `Transactions` của `PaymentLaunch` | `array<PayOsTransfer>` | Không nullable theo kiểu | Xem Validation | `[{"reference":"Ví dụ","amount":100000,"occurredAt":null}]` |
| `intent.providerDetails.transactions[].reference` | Trường `Reference` của `PaymentLaunch` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `intent.providerDetails.transactions[].amount` | Số tiền | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `intent.providerDetails.transactions[].occurredAt` | Trường `OccurredAt` của `PaymentLaunch` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `payUrl` | Trường `PayUrl` của `PaymentLaunch` | `string` | Cho phép null | Xem Validation | `null` |

Schema `InvoiceDetail` (ví dụ):
```json
{
  "invoice": {
    "invoiceId": "11111111-1111-4111-8111-111111111111",
    "invoiceNumber": "Ví dụ",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "sourceType": "PLATFORM_SUBSCRIPTION",
    "sourceId": "11111111-1111-4111-8111-111111111111",
    "payerType": "TENANT",
    "payerId": "11111111-1111-4111-8111-111111111111",
    "payeeType": "PLATFORM",
    "payeeId": null,
    "subtotal": 1,
    "totalAmount": 100000,
    "paidAmount": 100000,
    "status": "DRAFT",
    "issuedAt": null,
    "dueAt": null,
    "version": 1,
    "discountAmount": 100000,
    "discountDescription": null,
    "paidAt": null,
    "description": "Ví dụ",
    "priceSourceType": "Ví dụ",
    "priceSourceId": null
  },
  "history": [
    {
      "invoiceStatusHistoryId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "DRAFT",
      "reason": null,
      "changedByType": "SYSTEM",
      "changedById": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoice` | Trường `Invoice` của `InvoiceDetail` | `InvoiceResultV1` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoiceNumber` | Trường `InvoiceNumber` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.sourceType` | Trường `SourceType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `invoice.sourceId` | Trường `SourceId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payerType` | Trường `PayerType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `invoice.payerId` | Trường `PayerId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payeeType` | Trường `PayeeType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `invoice.payeeId` | Trường `PayeeId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.subtotal` | Trường `Subtotal` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.totalAmount` | Trường `TotalAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.paidAmount` | Trường `PaidAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.issuedAt` | Trường `IssuedAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.dueAt` | Trường `DueAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.version` | Trường `Version` của `InvoiceDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.discountAmount` | Trường `DiscountAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.discountDescription` | Trường `DiscountDescription` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.paidAt` | Trường `PaidAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceType` | Trường `PriceSourceType` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceId` | Trường `PriceSourceId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history` | Trường `History` của `InvoiceDetail` | `array<InvoiceHistoryView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].invoiceStatusHistoryId` | Trường `InvoiceStatusHistoryId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `InvoiceDetail` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `history[].reason` | Trường `Reason` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedByType` | Trường `ChangedByType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SYSTEM`, `ACCOUNT`, `PROVIDER` | `"SYSTEM"` |
| `history[].changedById` | Trường `ChangedById` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `InvoiceDetail` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `FINANCE_SEARCH_TOO_BROAD` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_PAYMENT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_RETURN_PATH` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SOURCE_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SOURCE_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SCOPE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_PAYMENT_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 403 | `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EVENT_PAYMENT_HOLD_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EVENT_PAYMENT_HOLD_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_NOT_PAYABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_NOT_PAYABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_NOT_PAYABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_PAYMENT_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYER_ON_HOLD` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_DEADLINE_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_DEADLINE_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_DEADLINE_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_INTENT_TERMINAL_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_INVOICE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_REQUEST_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_REQUEST_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_REQUIRES_RECONCILIATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_REQUIRES_RECONCILIATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_TIME_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_BANK_ACCOUNT_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_ON_HOLD` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `INVALID_PAYMENT_PAYEE` | Thông tin yêu cầu không hợp lệ. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_AMOUNT_UNSUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_CHANNEL_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `PAYMENT_DESTINATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_NOT_VERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CALLBACK_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CREDENTIAL_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_DESTINATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_RETURN_ORIGIN_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_RETURN_ORIGIN_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_RETURN_ORIGIN_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `RECEIPT_INVOICE_NOT_COLLECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_CANCELLATION_NOT_CONFIRMED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_CREATE_NOT_CONFIRMED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_HTTP_ERROR` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_ORDER_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 502 | `PAYOS_PAYMENT_URL_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_QUERY_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_SIGNATURE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PAYOS_ENDPOINT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PAYOS_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PAYOS_TRANSACTION_TIME_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InvoicePolicyException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "FINANCE_SEARCH_TOO_BROAD",
  "code": "FINANCE_SEARCH_TOO_BROAD",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PlatformSubscriptionInvoicesController-Pay-b33f139146f3-activity.svg)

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
    N3["PlatformSubscriptionInvoicesController.Pay"]
    N2 --> N3
    N4["CreatePlatformCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PaymentCheckoutActions.CreateAsync"]
    N5 --> N6
    N7["PaymentSettlementActions.ObserveOtherClosuresAsync"]
    N6 --> N7
    N8["PayOsClient.QueryAsync"]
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

![Sequence Diagram](diagrams/PlatformSubscriptionInvoicesController-Pay-b33f139146f3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformSubscriptionInvoicesController | `Pay` |
| CreatePlatformCommandHandler | `Handle` |
| PaymentCheckoutActions | `CreateAsync` |
| PaymentSettlementActions | `ObserveOtherClosuresAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformSubscriptionInvoicesController
    participant P2 as CreatePlatformCommandHandler
    participant P3 as PaymentCheckoutActions
    participant P4 as PaymentSettlementActions
    participant P5 as PayOsClient
    P0->>P1: POST Pay
    P1->>P2: Handle
    P2->>P3: CreateAsync
    P3->>P4: ObserveOtherClosuresAsync
    P4->>P5: QueryAsync
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/payment-intents/{intentId}/refresh

Action: `Refresh`.

### Overview

Thực hiện thao tác `Refresh` của `PlatformSubscriptionInvoicesController`. Luồng được xử lý bởi `PlatformSourceQuery`, `RefreshCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}/payment-intents/{intentId:guid}/refresh` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/payment-intents/{intentId}/refresh` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_SOURCE_ID` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `PLATFORM_PAYMENT_SOURCE_MISMATCH` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` |
| `PAYMENT_CHANNEL_UNAVAILABLE` |
| `PAYMENT_DESTINATION_CHANGED` |
| `PAYOS_RESULT_MISMATCH` |
| `PAYOS_RESULT_TIME_INVALID` |
| `PAYMENT_INTENT_TERMINAL_CONFLICT` |
| `PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED` |
| `INVOICE_PAYMENT_INVARIANT_VIOLATION` |
| `INVOICE_VERSION_CONFLICT` |
| `INVALID_HISTORY_REASON` |
| `INVALID_INVOICE_TRANSITION` |
| `MERCHANT_CREDENTIAL_NOT_AVAILABLE` |
| `PAYMENT_INVOICE_MISMATCH` |
| `RECEIPT_INVOICE_NOT_COLLECTED` |
| `INVALID_INVOICE_ACTOR` |
| `INVALID_INVOICE_IDENTITY` |
| `INVALID_INVOICE_PARTIES` |
| `PAYMENT_NOT_VERIFIED` |

### Request sample

```http
POST /api/internal/billing/platform-subscription-invoices/by-source/11111111-1111-4111-8111-111111111111/payment-intents/11111111-1111-4111-8111-111111111111/refresh?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}/payment-intents/{intentId:guid}/refresh` |
| `intentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}/payment-intents/{intentId:guid}/refresh` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PaymentIntentView` (ví dụ):
```json
{
  "paymentIntentId": "11111111-1111-4111-8111-111111111111",
  "invoiceId": "11111111-1111-4111-8111-111111111111",
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "requestedAmount": 100000,
  "status": "CREATED",
  "providerReference": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "providerStatus": null,
  "providerAmountPaid": null,
  "expiresAt": null,
  "providerSyncedAt": null,
  "providerDetails": {
    "paymentLinkId": null,
    "description": null,
    "createdAt": null,
    "cancelledAt": null,
    "cancellationReason": null,
    "amountRemaining": null,
    "transactions": [
      {
        "reference": "Ví dụ",
        "amount": 100000,
        "occurredAt": null
      }
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `paymentIntentId` | Trường `PaymentIntentId` của `PaymentIntentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `requestedAmount` | Trường `RequestedAmount` của `PaymentIntentView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `CREATED`, `PENDING`, `SUCCEEDED`, `FAILED`, `CANCELLED`, `EXPIRED` | `"CREATED"` |
| `providerReference` | Trường `ProviderReference` của `PaymentIntentView` | `string` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `providerStatus` | Trường `ProviderStatus` của `PaymentIntentView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAmountPaid` | Trường `ProviderAmountPaid` của `PaymentIntentView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `PaymentIntentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `providerSyncedAt` | Trường `ProviderSyncedAt` của `PaymentIntentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `providerDetails` | Trường `ProviderDetails` của `PaymentIntentView` | `PayOsPaymentDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `providerDetails.paymentLinkId` | Trường `PaymentLinkId` của `PaymentIntentView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerDetails.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `providerDetails.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `providerDetails.cancelledAt` | Trường `CancelledAt` của `PaymentIntentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `providerDetails.cancellationReason` | Trường `CancellationReason` của `PaymentIntentView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerDetails.amountRemaining` | Trường `AmountRemaining` của `PaymentIntentView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `providerDetails.transactions` | Trường `Transactions` của `PaymentIntentView` | `array<PayOsTransfer>` | Không nullable theo kiểu | Xem Validation | `[{"reference":"Ví dụ","amount":100000,"occurredAt":null}]` |
| `providerDetails.transactions[].reference` | Trường `Reference` của `PaymentIntentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `providerDetails.transactions[].amount` | Số tiền | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `providerDetails.transactions[].occurredAt` | Trường `OccurredAt` của `PaymentIntentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

Schema `InvoiceDetail` (ví dụ):
```json
{
  "invoice": {
    "invoiceId": "11111111-1111-4111-8111-111111111111",
    "invoiceNumber": "Ví dụ",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "sourceType": "PLATFORM_SUBSCRIPTION",
    "sourceId": "11111111-1111-4111-8111-111111111111",
    "payerType": "TENANT",
    "payerId": "11111111-1111-4111-8111-111111111111",
    "payeeType": "PLATFORM",
    "payeeId": null,
    "subtotal": 1,
    "totalAmount": 100000,
    "paidAmount": 100000,
    "status": "DRAFT",
    "issuedAt": null,
    "dueAt": null,
    "version": 1,
    "discountAmount": 100000,
    "discountDescription": null,
    "paidAt": null,
    "description": "Ví dụ",
    "priceSourceType": "Ví dụ",
    "priceSourceId": null
  },
  "history": [
    {
      "invoiceStatusHistoryId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "DRAFT",
      "reason": null,
      "changedByType": "SYSTEM",
      "changedById": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoice` | Trường `Invoice` của `InvoiceDetail` | `InvoiceResultV1` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoiceNumber` | Trường `InvoiceNumber` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.sourceType` | Trường `SourceType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `invoice.sourceId` | Trường `SourceId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payerType` | Trường `PayerType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `invoice.payerId` | Trường `PayerId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payeeType` | Trường `PayeeType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `invoice.payeeId` | Trường `PayeeId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.subtotal` | Trường `Subtotal` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.totalAmount` | Trường `TotalAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.paidAmount` | Trường `PaidAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.issuedAt` | Trường `IssuedAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.dueAt` | Trường `DueAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.version` | Trường `Version` của `InvoiceDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.discountAmount` | Trường `DiscountAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.discountDescription` | Trường `DiscountDescription` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.paidAt` | Trường `PaidAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceType` | Trường `PriceSourceType` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceId` | Trường `PriceSourceId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history` | Trường `History` của `InvoiceDetail` | `array<InvoiceHistoryView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].invoiceStatusHistoryId` | Trường `InvoiceStatusHistoryId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `InvoiceDetail` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `history[].reason` | Trường `Reason` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedByType` | Trường `ChangedByType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SYSTEM`, `ACCOUNT`, `PROVIDER` | `"SYSTEM"` |
| `history[].changedById` | Trường `ChangedById` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `InvoiceDetail` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SOURCE_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_PAYMENT_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 403 | `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_PAYMENT_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_INTENT_TERMINAL_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYMENT_INVOICE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYMENT_OVERPAYMENT_OR_INVOICE_CLOSED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_TIME_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_CHANNEL_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `PAYMENT_DESTINATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_NOT_VERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CALLBACK_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CREDENTIAL_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_DESTINATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `RECEIPT_INVOICE_NOT_COLLECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_CANCELLATION_NOT_CONFIRMED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_HTTP_ERROR` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_ORDER_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 502 | `PAYOS_QUERY_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_SIGNATURE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PAYOS_ENDPOINT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PAYOS_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PAYOS_TRANSACTION_TIME_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InvoicePolicyException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_REQUEST",
  "code": "INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PlatformSubscriptionInvoicesController-Refresh-45830fccc1ef-activity.svg)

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
    N3["PlatformSubscriptionInvoicesController.Refresh"]
    N2 --> N3
    N4["RefreshCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PaymentSettlementActions.ObserveOtherClosuresAsync"]
    N5 --> N6
    N7["PayOsClient.QueryAsync"]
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

![Sequence Diagram](diagrams/PlatformSubscriptionInvoicesController-Refresh-45830fccc1ef-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformSubscriptionInvoicesController | `Refresh` |
| RefreshCommandHandler | `Handle` |
| PaymentSettlementActions | `ObserveOtherClosuresAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformSubscriptionInvoicesController
    participant P2 as RefreshCommandHandler
    participant P3 as PaymentSettlementActions
    participant P4 as PayOsClient
    P0->>P1: POST Refresh
    P1->>P2: Handle
    P2->>P3: ObserveOtherClosuresAsync
    P3->>P4: QueryAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `PlatformSubscriptionInvoicesController`. Luồng được xử lý bởi `PlatformSourceQuery`, `CancelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/cancel` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_SOURCE_ID` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` |
| `INVALID_SUBSCRIPTION_CANCELLATION` |
| `CONCURRENCY_CONFLICT` |
| `INVOICE_VERSION_CONFLICT` |
| `INVALID_HISTORY_REASON` |
| `INVALID_INVOICE_TRANSITION` |
| `PAYMENT_DESTINATION_CHANGED` |
| `PAYOS_RESULT_MISMATCH` |
| `INVALID_INVOICE_ACTOR` |
| `INVALID_INVOICE_IDENTITY` |
| `INVALID_INVOICE_PARTIES` |
| `MERCHANT_CREDENTIAL_NOT_AVAILABLE` |

### Request sample

```http
POST /api/internal/billing/platform-subscription-invoices/by-source/11111111-1111-4111-8111-111111111111/cancel?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:guid}/cancel` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `request` — `CancelPlatformPayment`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "reason": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `reason` | Trường `Reason` của `CancelPlatformPayment` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Response sample

Schema `PaymentCancellationView` (ví dụ):
```json
{
  "invoiceId": "11111111-1111-4111-8111-111111111111",
  "status": "DRAFT"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |

Schema `InvoiceDetail` (ví dụ):
```json
{
  "invoice": {
    "invoiceId": "11111111-1111-4111-8111-111111111111",
    "invoiceNumber": "Ví dụ",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "sourceType": "PLATFORM_SUBSCRIPTION",
    "sourceId": "11111111-1111-4111-8111-111111111111",
    "payerType": "TENANT",
    "payerId": "11111111-1111-4111-8111-111111111111",
    "payeeType": "PLATFORM",
    "payeeId": null,
    "subtotal": 1,
    "totalAmount": 100000,
    "paidAmount": 100000,
    "status": "DRAFT",
    "issuedAt": null,
    "dueAt": null,
    "version": 1,
    "discountAmount": 100000,
    "discountDescription": null,
    "paidAt": null,
    "description": "Ví dụ",
    "priceSourceType": "Ví dụ",
    "priceSourceId": null
  },
  "history": [
    {
      "invoiceStatusHistoryId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "DRAFT",
      "reason": null,
      "changedByType": "SYSTEM",
      "changedById": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoice` | Trường `Invoice` của `InvoiceDetail` | `InvoiceResultV1` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoiceNumber` | Trường `InvoiceNumber` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.sourceType` | Trường `SourceType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `invoice.sourceId` | Trường `SourceId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payerType` | Trường `PayerType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `invoice.payerId` | Trường `PayerId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.payeeType` | Trường `PayeeType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `invoice.payeeId` | Trường `PayeeId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.subtotal` | Trường `Subtotal` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.totalAmount` | Trường `TotalAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.paidAmount` | Trường `PaidAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.issuedAt` | Trường `IssuedAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.dueAt` | Trường `DueAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.version` | Trường `Version` của `InvoiceDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.discountAmount` | Trường `DiscountAmount` của `InvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.discountDescription` | Trường `DiscountDescription` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.paidAt` | Trường `PaidAt` của `InvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceType` | Trường `PriceSourceType` của `InvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.priceSourceId` | Trường `PriceSourceId` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history` | Trường `History` của `InvoiceDetail` | `array<InvoiceHistoryView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].invoiceStatusHistoryId` | Trường `InvoiceStatusHistoryId` của `InvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `InvoiceDetail` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `history[].reason` | Trường `Reason` của `InvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedByType` | Trường `ChangedByType` của `InvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SYSTEM`, `ACCOUNT`, `PROVIDER` | `"SYSTEM"` |
| `history[].changedById` | Trường `ChangedById` của `InvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `InvoiceDetail` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SOURCE_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SUBSCRIPTION_CANCELLATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_DESTINATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CALLBACK_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CREDENTIAL_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_DESTINATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_CANCELLATION_NOT_CONFIRMED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_HTTP_ERROR` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_ORDER_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 502 | `PAYOS_QUERY_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESPONSE_SIGNATURE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_RESULT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 502 | `PAYOS_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PAYOS_ENDPOINT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PAYOS_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InvoicePolicyException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_REQUEST",
  "code": "INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PlatformSubscriptionInvoicesController-Cancel-c8fdf06be249-activity.svg)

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
    N3["PlatformSubscriptionInvoicesController.Cancel"]
    N2 --> N3
    N4["CancelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PaymentCancellationActions.PrepareUnpaidAsync"]
    N5 --> N6
    N7["PayOsClient.QueryAsync"]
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

![Sequence Diagram](diagrams/PlatformSubscriptionInvoicesController-Cancel-c8fdf06be249-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformSubscriptionInvoicesController | `Cancel` |
| CancelCommandHandler | `Handle` |
| PaymentCancellationActions | `PrepareUnpaidAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformSubscriptionInvoicesController
    participant P2 as CancelCommandHandler
    participant P3 as PaymentCancellationActions
    participant P4 as PayOsClient
    P0->>P1: POST Cancel
    P1->>P2: Handle
    P2->>P3: PrepareUnpaidAsync
    P3->>P4: QueryAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
