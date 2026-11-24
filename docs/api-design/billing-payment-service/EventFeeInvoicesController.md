# EventFeeInvoicesController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `EventFeeInvoicesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/billing/event-fees/invoices` | `Create` | [Chi tiết](#1-post-apiinternalbillingevent-feesinvoices) |
| 2 | `POST` | `/api/internal/billing/event-fees/cancel-unpaid` | `CancelUnpaid` | [Chi tiết](#2-post-apiinternalbillingevent-feescancel-unpaid) |
| 3 | `GET` | `/api/internal/billing/event-fees/invoices/by-source/{registrationId}` | `BySource` | [Chi tiết](#3-get-apiinternalbillingevent-feesinvoicesby-sourceregistrationid) |

## 1. POST /api/internal/billing/event-fees/invoices

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `EventFeeInvoicesController`. Luồng được xử lý bởi `CreateEventFeeInvoiceCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/billing/event-fees/invoices` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/event-fees/invoices` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 524288 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_EVENT_FEE_REQUEST` |
| `INVALID_EVENT_FEE_PRICE` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `SOURCE_IDEMPOTENCY_CONFLICT` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `EVENT_FEE_CALLER_FORBIDDEN` |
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
POST /api/internal/billing/event-fees/invoices HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `EventFeeInvoiceRequestV1`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "eventId": "11111111-1111-4111-8111-111111111111",
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "dueAt": "2026-11-22T09:00:00+07:00",
  "amount": 100000,
  "eventTitle": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registrationId` | Trường `RegistrationId` của `EventFeeInvoiceRequestV1` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `dueAt` | Trường `DueAt` của `EventFeeInvoiceRequestV1` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `amount` | Số tiền | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `eventTitle` | Trường `EventTitle` của `EventFeeInvoiceRequestV1` | `string` | Cho phép null | Xem Validation | `null` |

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
| 400 | `INVALID_EVENT_FEE_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `EVENT_FEE_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `SOURCE_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `INVALID_EVENT_FEE_PRICE` | Thông tin yêu cầu không hợp lệ. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InvoicePolicyException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_EVENT_FEE_REQUEST",
  "code": "INVALID_EVENT_FEE_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EventFeeInvoicesController-Create-ccf7ab4b1929-activity.svg)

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
    N3["EventFeeInvoicesController.Create"]
    N2 --> N3
    N4["CreateEventFeeInvoiceCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/EventFeeInvoicesController-Create-ccf7ab4b1929-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventFeeInvoicesController | `Create` |
| CreateEventFeeInvoiceCommandHandler | `Handle` |
| InvoiceStore | `InSourceTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventFeeInvoicesController
    participant P2 as CreateEventFeeInvoiceCommandHandler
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

## 2. POST /api/internal/billing/event-fees/cancel-unpaid

Action: `CancelUnpaid`.

### Overview

Thực hiện thao tác `CancelUnpaid` của `EventFeeInvoicesController`. Luồng được xử lý bởi `PaymentCancelEventFeesCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/billing/event-fees/cancel-unpaid` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/event-fees/cancel-unpaid` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 524288 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_EVENT_CANCELLATION` |
| `EVENT_INVOICE_SOURCE_MISMATCH` |
| `EVENT_PAYMENT_CANCELLATION_PENDING` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `EVENT_FEE_CALLER_FORBIDDEN` |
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
POST /api/internal/billing/event-fees/cancel-unpaid HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `CancelFeesRequest`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "operationId": "11111111-1111-4111-8111-111111111111",
  "registrationIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "keepCollected": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `operationId` | Trường `OperationId` của `CancelFeesRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registrationIds` | Trường `RegistrationIds` của `CancelFeesRequest` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `keepCollected` | `true` khi hiệp hội hủy cả sự kiện: hóa đơn đã thu tiền giữ nguyên `PAID` (BizConnect không hoàn tiền), chỉ hóa đơn chưa thanh toán bị hủy. `false` (doanh nghiệp tự hủy đăng ký): hóa đơn đã thu tiền làm yêu cầu bị từ chối `409 EVENT_PAYMENT_ALREADY_COLLECTED` | `boolean` | Không bắt buộc, mặc định `false` | — | `false` |

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_EVENT_CANCELLATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `EVENT_FEE_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EVENT_INVOICE_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `EVENT_PAYMENT_CANCELLATION_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "INVALID_EVENT_CANCELLATION",
  "code": "INVALID_EVENT_CANCELLATION",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EventFeeInvoicesController-CancelUnpaid-501f0ce28c35-activity.svg)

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
    N3["EventFeeInvoicesController.CancelUnpaid"]
    N2 --> N3
    N4["PaymentCancelEventFeesCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PaymentCancellationActions.PrepareUnpaidAsync"]
    N5 --> N6
    N7["PayOsClient.QueryAsync"]
    N6 --> N7
    N8["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/EventFeeInvoicesController-CancelUnpaid-501f0ce28c35-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventFeeInvoicesController | `CancelUnpaid` |
| PaymentCancelEventFeesCommandHandler | `Handle` |
| PaymentCancellationActions | `PrepareUnpaidAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventFeeInvoicesController
    participant P2 as PaymentCancelEventFeesCommandHandler
    participant P3 as PaymentCancellationActions
    participant P4 as PayOsClient
    P0->>P1: POST CancelUnpaid
    P1->>P2: Handle
    P2->>P3: PrepareUnpaidAsync
    P3->>P4: QueryAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 3. GET /api/internal/billing/event-fees/invoices/by-source/{registrationId}

Action: `BySource`.

### Overview

Đọc/tra cứu thao tác `BySource` của `EventFeeInvoicesController`. Luồng được xử lý bởi `PaymentReconcileEventFeeCommand`, `EventFeeInvoiceBySourceQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/billing/event-fees/invoices/by-source/{registrationId:guid}` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/event-fees/invoices/by-source/{registrationId}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 524288 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_SOURCE_ID` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `EVENT_FEE_CALLER_FORBIDDEN` |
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
GET /api/internal/billing/event-fees/invoices/by-source/11111111-1111-4111-8111-111111111111?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/billing/event-fees/invoices/by-source/{registrationId:guid}` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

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
| 403 | `EVENT_FEE_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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
| 409 | `PAYOS_RESULT_TIME_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `MERCHANT_CREDENTIAL_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_DESTINATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYMENT_NOT_VERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CALLBACK_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CREDENTIAL_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_DESTINATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `RECEIPT_INVOICE_NOT_COLLECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventFeeInvoicesController-BySource-ea570f55b6ec-activity.svg)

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
    N3["EventFeeInvoicesController.BySource"]
    N2 --> N3
    N4["PaymentReconcileEventFeeCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/EventFeeInvoicesController-BySource-ea570f55b6ec-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventFeeInvoicesController | `BySource` |
| PaymentReconcileEventFeeCommandHandler | `Handle` |
| PaymentSettlementActions | `ObserveOtherClosuresAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventFeeInvoicesController
    participant P2 as PaymentReconcileEventFeeCommandHandler
    participant P3 as PaymentSettlementActions
    participant P4 as PayOsClient
    P0->>P1: GET BySource
    P1->>P2: Handle
    P2->>P3: ObserveOtherClosuresAsync
    P3->>P4: QueryAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
