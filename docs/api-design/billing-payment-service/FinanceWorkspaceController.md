# FinanceWorkspaceController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `FinanceWorkspaceController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/billing/finance/invoices` | `List` | [Chi tiết](#1-get-apiadminbillingfinanceinvoices) |
| 2 | `GET` | `/api/admin/billing/finance/invoices/{id}` | `Detail` | [Chi tiết](#2-get-apiadminbillingfinanceinvoicesid) |

## 1. GET /api/admin/billing/finance/invoices

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `FinanceWorkspaceController`. Luồng được xử lý bởi `FinanceWorkspaceListQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/billing/finance/invoices` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/finance/invoices` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/finance/invoices` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_FINANCE_FILTER` |
| `INVALID_FINANCE_PERIOD` |
| `UNAUTHENTICATED` |
| `PLATFORM_FINANCE_FORBIDDEN` |
| `INVALID_PAGINATION` |
| `FINANCE_TENANT_LOOKUP_UNAVAILABLE` |

### Request sample

```http
GET /api/admin/billing/finance/invoices?dateField=V%C3%AD+d%E1%BB%A5&page=1&pageSize=1&unlinkedPage=1 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `sourceType` | query | `enum (string)` | Cho phép null | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` |
| `status` | query | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` |
| `overdueOnly` | query | `boolean` | `false` | Chỉ hóa đơn chờ thanh toán đã qua hạn và còn thiếu tiền |
| `excludeOverdue` | query | `boolean` | `false` | Bỏ hóa đơn chờ thanh toán đã qua hạn (không còn trả được) |
| `search` | query | `string` | Cho phép null | Xem Validation |
| `searchTenantIds` | query | `string` | Cho phép null | Xem Validation |
| `fromDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation |
| `toDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation |
| `dateField` | query | `string` | Theo kiểu dữ liệu | Xem Validation |
| `page` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `pageSize` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `unlinkedPage` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `FinanceInvoicePage` (ví dụ):
```json
{
  "items": [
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
  ],
  "pageNumber": 1,
  "pageSize": 1,
  "total": 1,
  "summary": {
    "invoiceCount": 1,
    "unpaidInvoiceCount": 1,
    "paidInvoiceCount": 1,
    "remainingAmount": 100000,
    "platformReceivedAmount": 100000,
    "associationReceivedAmount": 100000
  },
  "unlinkedTransactions": {
    "items": [
      {
        "paymentTransactionId": "11111111-1111-4111-8111-111111111111",
        "paymentIntentId": null,
        "providerTransactionId": null,
        "transactionType": "PAYMENT",
        "status": "PENDING",
        "amount": 100000,
        "occurredAt": null,
        "verifiedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "pageNumber": 1,
    "pageSize": 1,
    "total": 1
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<InvoiceResultV1>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].invoiceNumber` | Trường `InvoiceNumber` của `FinanceInvoicePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].sourceType` | Trường `SourceType` của `FinanceInvoicePage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `items[].sourceId` | Trường `SourceId` của `FinanceInvoicePage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payerType` | Trường `PayerType` của `FinanceInvoicePage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `items[].payerId` | Trường `PayerId` của `FinanceInvoicePage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payeeType` | Trường `PayeeType` của `FinanceInvoicePage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `items[].payeeId` | Trường `PayeeId` của `FinanceInvoicePage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].subtotal` | Trường `Subtotal` của `FinanceInvoicePage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].totalAmount` | Trường `TotalAmount` của `FinanceInvoicePage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].paidAmount` | Trường `PaidAmount` của `FinanceInvoicePage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `items[].issuedAt` | Trường `IssuedAt` của `FinanceInvoicePage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].dueAt` | Trường `DueAt` của `FinanceInvoicePage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].version` | Trường `Version` của `FinanceInvoicePage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].discountAmount` | Trường `DiscountAmount` của `FinanceInvoicePage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].discountDescription` | Trường `DiscountDescription` của `FinanceInvoicePage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].paidAt` | Trường `PaidAt` của `FinanceInvoicePage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].priceSourceType` | Trường `PriceSourceType` của `FinanceInvoicePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].priceSourceId` | Trường `PriceSourceId` của `FinanceInvoicePage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `pageNumber` | Trường `PageNumber` của `FinanceInvoicePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `FinanceInvoicePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary` | Trường `Summary` của `FinanceInvoicePage` | `FinanceSummary` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `summary.invoiceCount` | Trường `InvoiceCount` của `FinanceInvoicePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.unpaidInvoiceCount` | Trường `UnpaidInvoiceCount` của `FinanceInvoicePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.paidInvoiceCount` | Trường `PaidInvoiceCount` của `FinanceInvoicePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.remainingAmount` | Trường `RemainingAmount` của `FinanceInvoicePage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `summary.platformReceivedAmount` | Trường `PlatformReceivedAmount` của `FinanceInvoicePage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `summary.associationReceivedAmount` | Trường `AssociationReceivedAmount` của `FinanceInvoicePage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `unlinkedTransactions` | Trường `UnlinkedTransactions` của `FinanceInvoicePage` | `Page` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `unlinkedTransactions.items` | Danh sách kết quả | `array<FinanceTransactionView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `unlinkedTransactions.items[].paymentTransactionId` | Trường `PaymentTransactionId` của `FinanceInvoicePage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `unlinkedTransactions.items[].paymentIntentId` | Trường `PaymentIntentId` của `FinanceInvoicePage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `unlinkedTransactions.items[].providerTransactionId` | Trường `ProviderTransactionId` của `FinanceInvoicePage` | `string` | Cho phép null | Xem Validation | `null` |
| `unlinkedTransactions.items[].transactionType` | Trường `TransactionType` của `FinanceInvoicePage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PAYMENT` | `"PAYMENT"` |
| `unlinkedTransactions.items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `SUCCEEDED`, `FAILED`, `REVERSED` | `"PENDING"` |
| `unlinkedTransactions.items[].amount` | Số tiền | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `unlinkedTransactions.items[].occurredAt` | Trường `OccurredAt` của `FinanceInvoicePage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `unlinkedTransactions.items[].verifiedAt` | Trường `VerifiedAt` của `FinanceInvoicePage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `unlinkedTransactions.items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `unlinkedTransactions.pageNumber` | Trường `PageNumber` của `FinanceInvoicePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `unlinkedTransactions.pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `unlinkedTransactions.total` | Trường `Total` của `FinanceInvoicePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `FINANCE_SEARCH_TOO_BROAD` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_FINANCE_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_FINANCE_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_FINANCE_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_FINANCE_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_FINANCE_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_FINANCE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `FINANCE_TENANT_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |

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

![Activity Diagram](diagrams/FinanceWorkspaceController-List-6ca1d54dfa22-activity.svg)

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
    N3["FinanceWorkspaceController.List"]
    N2 --> N3
    N4["FinanceWorkspaceListQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["FinanceWorkspaceStore.ListAsync"]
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

![Sequence Diagram](diagrams/FinanceWorkspaceController-List-6ca1d54dfa22-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| FinanceWorkspaceController | `List` |
| FinanceWorkspaceListQueryHandler | `Handle` |
| FinanceWorkspaceStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as FinanceWorkspaceController
    participant P2 as FinanceWorkspaceListQueryHandler
    participant P3 as FinanceWorkspaceStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/billing/finance/invoices/{id}

Action: `Detail`.

### Overview

Đọc/tra cứu thao tác `Detail` của `FinanceWorkspaceController`. Luồng được xử lý bởi `FinanceWorkspaceDetailQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/billing/finance/invoices/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/finance/invoices/{id}` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/finance/invoices/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `PLATFORM_FINANCE_FORBIDDEN` |
| `INVALID_INVOICE_ID` |
| `INVOICE_NOT_FOUND` |

### Request sample

```http
GET /api/admin/billing/finance/invoices/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/billing/finance/invoices/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `FinanceInvoiceDetail` (ví dụ):
```json
{
  "invoice": {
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
  },
  "canCancel": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoice` | Trường `Invoice` của `FinanceInvoiceDetail` | `InvoiceDetail` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoice` | Trường `Invoice` của `FinanceInvoiceDetail` | `InvoiceResultV1` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.invoice.invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoice.invoiceNumber` | Trường `InvoiceNumber` của `FinanceInvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.invoice.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoice.sourceType` | Trường `SourceType` của `FinanceInvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `invoice.invoice.sourceId` | Trường `SourceId` của `FinanceInvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoice.payerType` | Trường `PayerType` của `FinanceInvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `invoice.invoice.payerId` | Trường `PayerId` của `FinanceInvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.invoice.payeeType` | Trường `PayeeType` của `FinanceInvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `invoice.invoice.payeeId` | Trường `PayeeId` của `FinanceInvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.invoice.subtotal` | Trường `Subtotal` của `FinanceInvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.invoice.totalAmount` | Trường `TotalAmount` của `FinanceInvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.invoice.paidAmount` | Trường `PaidAmount` của `FinanceInvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.invoice.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.invoice.issuedAt` | Trường `IssuedAt` của `FinanceInvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.invoice.dueAt` | Trường `DueAt` của `FinanceInvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.invoice.version` | Trường `Version` của `FinanceInvoiceDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoice.invoice.discountAmount` | Trường `DiscountAmount` của `FinanceInvoiceDetail` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `invoice.invoice.discountDescription` | Trường `DiscountDescription` của `FinanceInvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.invoice.paidAt` | Trường `PaidAt` của `FinanceInvoiceDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invoice.invoice.description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.invoice.priceSourceType` | Trường `PriceSourceType` của `FinanceInvoiceDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `invoice.invoice.priceSourceId` | Trường `PriceSourceId` của `FinanceInvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.history` | Trường `History` của `FinanceInvoiceDetail` | `array<InvoiceHistoryView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invoice.history[].invoiceStatusHistoryId` | Trường `InvoiceStatusHistoryId` của `FinanceInvoiceDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoice.history[].fromStatus` | Trường `FromStatus` của `FinanceInvoiceDetail` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `null` |
| `invoice.history[].toStatus` | Trường `ToStatus` của `FinanceInvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `invoice.history[].reason` | Trường `Reason` của `FinanceInvoiceDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `invoice.history[].changedByType` | Trường `ChangedByType` của `FinanceInvoiceDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SYSTEM`, `ACCOUNT`, `PROVIDER` | `"SYSTEM"` |
| `invoice.history[].changedById` | Trường `ChangedById` của `FinanceInvoiceDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invoice.history[].changedAt` | Trường `ChangedAt` của `FinanceInvoiceDetail` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `canCancel` | Trường `CanCancel` của `FinanceInvoiceDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_INVOICE_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_FINANCE_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_INVOICE_ID",
  "code": "INVALID_INVOICE_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/FinanceWorkspaceController-Detail-e7b1b9f5dd76-activity.svg)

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
    N3["FinanceWorkspaceController.Detail"]
    N2 --> N3
    N4["FinanceWorkspaceDetailQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["FinanceWorkspaceStore.DetailAsync"]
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

![Sequence Diagram](diagrams/FinanceWorkspaceController-Detail-e7b1b9f5dd76-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| FinanceWorkspaceController | `Detail` |
| FinanceWorkspaceDetailQueryHandler | `Handle` |
| FinanceWorkspaceStore | `DetailAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as FinanceWorkspaceController
    participant P2 as FinanceWorkspaceDetailQueryHandler
    participant P3 as FinanceWorkspaceStore
    participant P4 as PostgreSQL
    P0->>P1: GET Detail
    P1->>P2: Handle
    P2->>P3: DetailAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
