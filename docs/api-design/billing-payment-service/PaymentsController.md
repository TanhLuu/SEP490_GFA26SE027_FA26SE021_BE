# PaymentsController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `PaymentsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/billing/invoices/{invoiceId}/payment-attempts` | `PaymentAttempts` | [Chi tiết](#1-get-apibillinginvoicesinvoiceidpayment-attempts) |
| 2 | `GET` | `/api/billing/invoices/{invoiceId}/receipt` | `Receipt` | [Chi tiết](#2-get-apibillinginvoicesinvoiceidreceipt) |
| 3 | `GET` | `/api/billing/invoices/{invoiceId}/checkout-summary` | `Summary` | [Chi tiết](#3-get-apibillinginvoicesinvoiceidcheckout-summary) |
| 4 | `POST` | `/api/billing/invoices/{invoiceId}/payment-intents` | `Create` | [Chi tiết](#4-post-apibillinginvoicesinvoiceidpayment-intents) |
| 5 | `GET` | `/api/billing/payment-intents/{id}` | `Get` | [Chi tiết](#5-get-apibillingpayment-intentsid) |
| 6 | `POST` | `/api/billing/payment-intents/{id}/refresh` | `Refresh` | [Chi tiết](#6-post-apibillingpayment-intentsidrefresh) |

## 1. GET /api/billing/invoices/{invoiceId}/payment-attempts

Action: `PaymentAttempts`.

### Overview

Đọc/tra cứu thao tác `PaymentAttempts` của `PaymentsController`. Luồng được xử lý bởi `PaymentAttemptsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/invoices/{invoiceId:guid}/payment-attempts` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/{invoiceId}/payment-attempts` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/{invoiceId}/payment-attempts` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `PAYMENT_SCOPE_FORBIDDEN` |

### Request sample

```http
GET /api/billing/invoices/11111111-1111-4111-8111-111111111111/payment-attempts HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `invoiceId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/invoices/{invoiceId:guid}/payment-attempts` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<PaymentAttemptView>` (ví dụ):
```json
[
  {
    "paymentIntentId": "11111111-1111-4111-8111-111111111111",
    "amount": 100000,
    "status": "CREATED",
    "provider": "PAYOS",
    "providerReference": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "paidAt": null,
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
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].paymentIntentId` | Trường `PaymentIntentId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].amount` | Số tiền | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `CREATED`, `PENDING`, `SUCCEEDED`, `FAILED`, `CANCELLED`, `EXPIRED` | `"CREATED"` |
| `[].provider` | Trường `Provider` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PAYOS` | `"PAYOS"` |
| `[].providerReference` | Trường `ProviderReference` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].paidAt` | Trường `PaidAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].providerStatus` | Trường `ProviderStatus` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerAmountPaid` | Trường `ProviderAmountPaid` của `IReadOnlyList` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `[].expiresAt` | Trường `ExpiresAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].providerSyncedAt` | Trường `ProviderSyncedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].providerDetails` | Trường `ProviderDetails` của `IReadOnlyList` | `PayOsPaymentDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `[].providerDetails.paymentLinkId` | Trường `PaymentLinkId` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerDetails.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerDetails.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].providerDetails.cancelledAt` | Trường `CancelledAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].providerDetails.cancellationReason` | Trường `CancellationReason` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerDetails.amountRemaining` | Trường `AmountRemaining` của `IReadOnlyList` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `[].providerDetails.transactions` | Trường `Transactions` của `IReadOnlyList` | `array<PayOsTransfer>` | Không nullable theo kiểu | Xem Validation | `[{"reference":"Ví dụ","amount":100000,"occurredAt":null}]` |
| `[].providerDetails.transactions[].reference` | Trường `Reference` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].providerDetails.transactions[].amount` | Số tiền | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `[].providerDetails.transactions[].occurredAt` | Trường `OccurredAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SCOPE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "UNAUTHENTICATED",
  "code": "UNAUTHENTICATED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PaymentsController-PaymentAttempts-fe0d89c1d3c4-activity.svg)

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
    N3["PaymentsController.PaymentAttempts"]
    N2 --> N3
    N4["PaymentAttemptsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["FinancialStore.InvoiceAsync"]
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

![Sequence Diagram](diagrams/PaymentsController-PaymentAttempts-fe0d89c1d3c4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PaymentsController | `PaymentAttempts` |
| PaymentAttemptsQueryHandler | `Handle` |
| FinancialStore | `InvoiceAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PaymentsController
    participant P2 as PaymentAttemptsQueryHandler
    participant P3 as FinancialStore
    participant P4 as PostgreSQL
    P0->>P1: GET PaymentAttempts
    P1->>P2: Handle
    P2->>P3: InvoiceAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/billing/invoices/{invoiceId}/receipt

Action: `Receipt`.

### Overview

Đọc/tra cứu thao tác `Receipt` của `PaymentsController`. Luồng được xử lý bởi `InvoiceReceiptQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/invoices/{invoiceId:guid}/receipt` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/{invoiceId}/receipt` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/{invoiceId}/receipt` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `PAYMENT_SCOPE_FORBIDDEN` |

### Request sample

```http
GET /api/billing/invoices/11111111-1111-4111-8111-111111111111/receipt HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `invoiceId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/invoices/{invoiceId:guid}/receipt` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ReceiptView` (ví dụ):
```json
{
  "receiptId": "11111111-1111-4111-8111-111111111111",
  "invoiceId": "11111111-1111-4111-8111-111111111111",
  "paymentTransactionId": "11111111-1111-4111-8111-111111111111",
  "receiptNumber": "Ví dụ",
  "issuedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `receiptId` | Trường `ReceiptId` của `ReceiptView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `paymentTransactionId` | Trường `PaymentTransactionId` của `ReceiptView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `receiptNumber` | Trường `ReceiptNumber` của `ReceiptView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `issuedAt` | Trường `IssuedAt` của `ReceiptView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SCOPE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RECEIPT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "UNAUTHENTICATED",
  "code": "UNAUTHENTICATED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PaymentsController-Receipt-fc6101ee31df-activity.svg)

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
    N3["PaymentsController.Receipt"]
    N2 --> N3
    N4["InvoiceReceiptQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["FinancialStore.InvoiceAsync"]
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

![Sequence Diagram](diagrams/PaymentsController-Receipt-fc6101ee31df-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PaymentsController | `Receipt` |
| InvoiceReceiptQueryHandler | `Handle` |
| FinancialStore | `InvoiceAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PaymentsController
    participant P2 as InvoiceReceiptQueryHandler
    participant P3 as FinancialStore
    participant P4 as PostgreSQL
    P0->>P1: GET Receipt
    P1->>P2: Handle
    P2->>P3: InvoiceAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/billing/invoices/{invoiceId}/checkout-summary

Action: `Summary`.

### Overview

Đọc/tra cứu thao tác `Summary` của `PaymentsController`. Luồng được xử lý bởi `CheckoutSummaryQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/invoices/{invoiceId:guid}/checkout-summary` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/{invoiceId}/checkout-summary` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/{invoiceId}/checkout-summary` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `PAYMENT_SCOPE_FORBIDDEN` |

### Request sample

```http
GET /api/billing/invoices/11111111-1111-4111-8111-111111111111/checkout-summary HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `invoiceId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/invoices/{invoiceId:guid}/checkout-summary` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `InvoiceCheckoutSummary` (ví dụ):
```json
{
  "invoiceId": "11111111-1111-4111-8111-111111111111",
  "status": "DRAFT",
  "totalAmount": 100000,
  "paidAmount": 100000,
  "remainingAmount": 100000,
  "dueAt": null,
  "discountAmount": 100000,
  "discountDescription": null,
  "invoiceNumber": null,
  "issuedAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `totalAmount` | Trường `TotalAmount` của `InvoiceCheckoutSummary` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `paidAmount` | Trường `PaidAmount` của `InvoiceCheckoutSummary` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `remainingAmount` | Trường `RemainingAmount` của `InvoiceCheckoutSummary` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `dueAt` | Trường `DueAt` của `InvoiceCheckoutSummary` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `discountAmount` | Trường `DiscountAmount` của `InvoiceCheckoutSummary` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `discountDescription` | Trường `DiscountDescription` của `InvoiceCheckoutSummary` | `string` | Cho phép null | Xem Validation | `null` |
| `invoiceNumber` | Trường `InvoiceNumber` của `InvoiceCheckoutSummary` | `string` | Cho phép null | Xem Validation | `null` |
| `issuedAt` | Trường `IssuedAt` của `InvoiceCheckoutSummary` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SCOPE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "UNAUTHENTICATED",
  "code": "UNAUTHENTICATED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PaymentsController-Summary-14e02311c9c4-activity.svg)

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
    N3["PaymentsController.Summary"]
    N2 --> N3
    N4["CheckoutSummaryQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PaymentSettlementActions.InvoiceAsync"]
    N5 --> N6
    N7["PaymentStore.InvoiceAsync"]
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

![Sequence Diagram](diagrams/PaymentsController-Summary-14e02311c9c4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PaymentsController | `Summary` |
| CheckoutSummaryQueryHandler | `Handle` |
| PaymentSettlementActions | `InvoiceAsync` |
| PaymentStore | `InvoiceAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PaymentsController
    participant P2 as CheckoutSummaryQueryHandler
    participant P3 as PaymentSettlementActions
    participant P4 as PaymentStore
    participant P5 as PostgreSQL
    P0->>P1: GET Summary
    P1->>P2: Handle
    P2->>P3: InvoiceAsync
    P3->>P4: InvoiceAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/billing/invoices/{invoiceId}/payment-intents

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `PaymentsController`. Luồng được xử lý bởi `CreateCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/billing/invoices/{invoiceId:guid}/payment-intents` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/{invoiceId}/payment-intents` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/{invoiceId}/payment-intents` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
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
POST /api/billing/invoices/11111111-1111-4111-8111-111111111111/payment-intents HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `invoiceId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/invoices/{invoiceId:guid}/payment-intents` |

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
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SCOPE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_PAYMENT_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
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

![Activity Diagram](diagrams/PaymentsController-Create-02a514d62707-activity.svg)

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
    N3["PaymentsController.Create"]
    N2 --> N3
    N4["CreateCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/PaymentsController-Create-02a514d62707-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PaymentsController | `Create` |
| CreateCommandHandler | `Handle` |
| PaymentCheckoutActions | `CreateAsync` |
| PaymentSettlementActions | `ObserveOtherClosuresAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PaymentsController
    participant P2 as CreateCommandHandler
    participant P3 as PaymentCheckoutActions
    participant P4 as PaymentSettlementActions
    participant P5 as PayOsClient
    P0->>P1: POST Create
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

## 5. GET /api/billing/payment-intents/{id}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PaymentsController`. Luồng được xử lý bởi `GetQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/payment-intents/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payment-intents/{id}` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payment-intents/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `PAYMENT_SCOPE_FORBIDDEN` |

### Request sample

```http
GET /api/billing/payment-intents/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/payment-intents/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PaymentStatusView` (ví dụ):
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
  "invoice": {
    "invoiceId": "11111111-1111-4111-8111-111111111111",
    "status": "DRAFT",
    "totalAmount": 100000,
    "paidAmount": 100000,
    "remainingAmount": 100000,
    "paidAt": null,
    "version": 1,
    "sourceType": null,
    "sourceId": null,
    "tenantId": null,
    "invoiceNumber": null,
    "issuedAt": null,
    "dueAt": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `intent` | Trường `Intent` của `PaymentStatusView` | `PaymentIntentView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `intent.paymentIntentId` | Trường `PaymentIntentId` của `PaymentStatusView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `intent.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `intent.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `intent.requestedAmount` | Trường `RequestedAmount` của `PaymentStatusView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `intent.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `CREATED`, `PENDING`, `SUCCEEDED`, `FAILED`, `CANCELLED`, `EXPIRED` | `"CREATED"` |
| `intent.providerReference` | Trường `ProviderReference` của `PaymentStatusView` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `intent.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `intent.providerStatus` | Trường `ProviderStatus` của `PaymentStatusView` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerAmountPaid` | Trường `ProviderAmountPaid` của `PaymentStatusView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `intent.expiresAt` | Trường `ExpiresAt` của `PaymentStatusView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerSyncedAt` | Trường `ProviderSyncedAt` của `PaymentStatusView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails` | Trường `ProviderDetails` của `PaymentStatusView` | `PayOsPaymentDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `intent.providerDetails.paymentLinkId` | Trường `PaymentLinkId` của `PaymentStatusView` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.cancelledAt` | Trường `CancelledAt` của `PaymentStatusView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.cancellationReason` | Trường `CancellationReason` của `PaymentStatusView` | `string` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.amountRemaining` | Trường `AmountRemaining` của `PaymentStatusView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `intent.providerDetails.transactions` | Trường `Transactions` của `PaymentStatusView` | `array<PayOsTransfer>` | Không nullable theo kiểu | Xem Validation | `[{"reference":"Ví dụ","amount":100000,"occurredAt":null}]` |
| `intent.providerDetails.transactions[].reference` | Trường `Reference` của `PaymentStatusView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `intent.providerDetails.transactions[].amount` | Số tiền | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `intent.providerDetails.transactions[].occurredAt` | Trường `OccurredAt` của `PaymentStatusView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice` | Trường `Invoice` của `PaymentStatusView` | `InvoicePaymentView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.totalAmount` | Trường `TotalAmount` của `PaymentStatusView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.paidAmount` | Trường `PaidAmount` của `PaymentStatusView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.remainingAmount` | Trường `RemainingAmount` của `PaymentStatusView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.paidAt` | Trường `PaidAt` của `PaymentStatusView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.version` | Trường `Version` của `PaymentStatusView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.sourceType` | Trường `SourceType` của `PaymentStatusView` | `enum (string)` | Cho phép null | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `null` |
| `invoice.sourceId` | Trường `SourceId` của `PaymentStatusView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.invoiceNumber` | Trường `InvoiceNumber` của `PaymentStatusView` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.issuedAt` | Trường `IssuedAt` của `PaymentStatusView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.dueAt` | Trường `DueAt` của `PaymentStatusView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SCOPE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PaymentsController-Get-ca5de631df64-activity.svg)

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
    N3["PaymentsController.Get"]
    N2 --> N3
    N4["GetQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PaymentSettlementActions.InvoiceAsync"]
    N5 --> N6
    N7["PaymentStore.InvoiceAsync"]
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

![Sequence Diagram](diagrams/PaymentsController-Get-ca5de631df64-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PaymentsController | `Get` |
| GetQueryHandler | `Handle` |
| PaymentSettlementActions | `InvoiceAsync` |
| PaymentStore | `InvoiceAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PaymentsController
    participant P2 as GetQueryHandler
    participant P3 as PaymentSettlementActions
    participant P4 as PaymentStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: InvoiceAsync
    P3->>P4: InvoiceAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/billing/payment-intents/{id}/refresh

Action: `Refresh`.

### Overview

Thực hiện thao tác `Refresh` của `PaymentsController`. Luồng được xử lý bởi `RefreshCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/billing/payment-intents/{id:guid}/refresh` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payment-intents/{id}/refresh` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payment-intents/{id}/refresh` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `PAYMENT_SCOPE_FORBIDDEN` |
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
POST /api/billing/payment-intents/11111111-1111-4111-8111-111111111111/refresh HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/payment-intents/{id:guid}/refresh` |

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

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SCOPE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYMENT_INTENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVOICE_PAYMENT_INVARIANT_VIOLATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/PaymentsController-Refresh-3e13290c47ad-activity.svg)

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
    N3["PaymentsController.Refresh"]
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

![Sequence Diagram](diagrams/PaymentsController-Refresh-3e13290c47ad-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PaymentsController | `Refresh` |
| RefreshCommandHandler | `Handle` |
| PaymentSettlementActions | `ObserveOtherClosuresAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PaymentsController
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
