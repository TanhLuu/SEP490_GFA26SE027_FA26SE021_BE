# InvoicesController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `InvoicesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/billing/invoices` | `List` | [Chi tiết](#1-get-apibillinginvoices) |
| 2 | `GET` | `/api/billing/invoices/overview` | `Overview` | [Chi tiết](#2-get-apibillinginvoicesoverview) |
| 3 | `GET` | `/api/billing/invoices/{id}` | `Get` | [Chi tiết](#3-get-apibillinginvoicesid) |
| 4 | `POST` | `/api/billing/invoices/{id}/issue` | `Issue` | [Chi tiết](#4-post-apibillinginvoicesidissue) |
| 5 | `POST` | `/api/billing/invoices/{id}/void` | `Void` | [Chi tiết](#5-post-apibillinginvoicesidvoid) |

## 1. GET /api/billing/invoices

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `InvoicesController`. Luồng được xử lý bởi `ListQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/invoices` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_TENANT_ID` |
| `INVOICE_READ_FORBIDDEN` |
| `INVALID_REVENUE_PERIOD` |
| `INVALID_PAGINATION` |
| `INVALID_INVOICE_FILTER` |
| `UNAUTHENTICATED` |

### Request sample

```http
GET /api/billing/invoices?overdueOnly=false&page=1&pageSize=1 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `sourceType` | query | `enum (string)` | Cho phép null | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` |
| `sourceId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `payerType` | query | `enum (string)` | Cho phép null | Giá trị: `TENANT`, `COMPANY` |
| `payerId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `status` | query | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` |
| `overdueOnly` | query | `boolean` | Theo kiểu dữ liệu | Xem Validation |
| `excludeOverdue` | query | `boolean` | `false` | Bỏ hóa đơn chờ thanh toán đã qua hạn (không còn trả được) |
| `paidFromDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation |
| `paidToDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation |
| `search` | query | `string` | Cho phép null | Tối đa 100 ký tự; một phần mã hóa đơn, hoặc tên doanh nghiệp trả tiền khi người gọi thuộc hiệp hội (không phân biệt hoa thường, dấu) |
| `fromDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Ngày phát hành từ (giờ Việt Nam); phải đi cùng `toDate` |
| `toDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Ngày phát hành đến (giờ Việt Nam); phải đi cùng `fromDate` |
| `page` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `pageSize` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `Page` (ví dụ):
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
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<InvoiceResultV1>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].invoiceId` | ID hóa đơn | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].invoiceNumber` | Trường `InvoiceNumber` của `Page` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].sourceType` | Trường `SourceType` của `Page` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM_SUBSCRIPTION`, `MEMBERSHIP_FEE`, `EVENT_FEE` | `"PLATFORM_SUBSCRIPTION"` |
| `items[].sourceId` | Trường `SourceId` của `Page` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payerType` | Trường `PayerType` của `Page` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT`, `COMPANY` | `"TENANT"` |
| `items[].payerId` | Trường `PayerId` của `Page` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payeeType` | Trường `PayeeType` của `Page` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT` | `"PLATFORM"` |
| `items[].payeeId` | Trường `PayeeId` của `Page` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].subtotal` | Trường `Subtotal` của `Page` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].totalAmount` | Trường `TotalAmount` của `Page` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].paidAmount` | Trường `PaidAmount` của `Page` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `ISSUED`, `PAID`, `VOID` | `"DRAFT"` |
| `items[].issuedAt` | Trường `IssuedAt` của `Page` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].dueAt` | Trường `DueAt` của `Page` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].version` | Trường `Version` của `Page` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].discountAmount` | Trường `DiscountAmount` của `Page` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].discountDescription` | Trường `DiscountDescription` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].paidAt` | Trường `PaidAt` của `Page` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].priceSourceType` | Trường `PriceSourceType` của `Page` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].priceSourceId` | Trường `PriceSourceId` của `Page` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `pageNumber` | Trường `PageNumber` của `Page` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `Page` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_INVOICE_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REVENUE_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REVENUE_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_INVOICE_PERIOD` | Chỉ gửi một trong hai ngày `fromDate`, `toDate`. |
| 400 | `FINANCE_SEARCH_TOO_BROAD` | Quá nhiều doanh nghiệp khớp từ khóa. |
| 503 | `PAYMENT_ACTIVITY_UNAVAILABLE` | Chưa tra được tên doanh nghiệp ở Company-Membership. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `INVOICE_READ_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `INVOICE_READ_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `INVOICE_READ_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_INVOICE_FILTER",
  "code": "INVALID_INVOICE_FILTER",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InvoicesController-List-43fb5fb1f29e-activity.svg)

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
    N3["InvoicesController.List"]
    N2 --> N3
    N4["ListQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InvoiceStore.ListAsync"]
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

![Sequence Diagram](diagrams/InvoicesController-List-43fb5fb1f29e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InvoicesController | `List` |
| ListQueryHandler | `Handle` |
| InvoiceStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InvoicesController
    participant P2 as ListQueryHandler
    participant P3 as InvoiceStore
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

## 2. GET /api/billing/invoices/overview

Action: `Overview`.

### Overview

Đọc/tra cứu thao tác `Overview` của `InvoicesController`. Luồng được xử lý bởi `AssociationBillingOverviewQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/invoices/overview` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/overview` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/overview` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
GET /api/billing/invoices/overview?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationBillingOverview` (ví dụ):
```json
{
  "invoiceCount": 1,
  "paidCount": 1,
  "overdueCount": 1,
  "collectedAmount": 100000,
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "months": [
    {
      "year": 1,
      "month": 1,
      "amount": 100000
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invoiceCount` | Trường `InvoiceCount` của `AssociationBillingOverview` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `paidCount` | Trường `PaidCount` của `AssociationBillingOverview` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `overdueCount` | Trường `OverdueCount` của `AssociationBillingOverview` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `collectedAmount` | Trường `CollectedAmount` của `AssociationBillingOverview` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `evaluatedAt` | Trường `EvaluatedAt` của `AssociationBillingOverview` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `months` | Trường `Months` của `AssociationBillingOverview` | `array<MonthlyCollection>` | Không nullable theo kiểu | Xem Validation | `[{"year":1,"month":1,"amount":100000}]` |
| `months[].year` | Trường `Year` của `AssociationBillingOverview` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `months[].month` | Trường `Month` của `AssociationBillingOverview` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `months[].amount` | Số tiền | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_TENANT_ID",
  "code": "INVALID_TENANT_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InvoicesController-Overview-afd7061464df-activity.svg)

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
    N3["InvoicesController.Overview"]
    N2 --> N3
    N4["AssociationBillingOverviewQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationBillingOverviewStore.TotalsAsync"]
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

![Sequence Diagram](diagrams/InvoicesController-Overview-afd7061464df-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InvoicesController | `Overview` |
| AssociationBillingOverviewQueryHandler | `Handle` |
| AssociationBillingOverviewStore | `TotalsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InvoicesController
    participant P2 as AssociationBillingOverviewQueryHandler
    participant P3 as AssociationBillingOverviewStore
    participant P4 as PostgreSQL
    P0->>P1: GET Overview
    P1->>P2: Handle
    P2->>P3: TotalsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/billing/invoices/{id}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `InvoicesController`. Luồng được xử lý bởi `GetQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/invoices/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/{id}` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED` |
| `INVOICE_READ_FORBIDDEN` |

### Request sample

```http
GET /api/billing/invoices/11111111-1111-4111-8111-111111111111?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/invoices/{id:guid}` |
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
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `INVOICE_READ_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_TENANT_ID",
  "code": "INVALID_TENANT_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InvoicesController-Get-740ba6a06a28-activity.svg)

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
    N3["InvoicesController.Get"]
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

![Sequence Diagram](diagrams/InvoicesController-Get-740ba6a06a28-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InvoicesController | `Get` |
| GetQueryHandler | `Handle` |
| InvoiceDetailActions | `DetailAsync` |
| InvoiceStore | `HistoryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InvoicesController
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

## 4. POST /api/billing/invoices/{id}/issue

Action: `Issue`.

### Overview

Thực hiện thao tác `Issue` của `InvoicesController`. Luồng được xử lý bởi `IssueCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/billing/invoices/{id:guid}/issue` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/{id}/issue` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/{id}/issue` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVOICE_VERSION_REQUIRED` |
| `INVOICE_VERSION_CONFLICT` |
| `INVALID_INVOICE_TRANSITION` |
| `PLATFORM_INVOICE_ADMINISTRATION_FORBIDDEN` |
| `UNAUTHENTICATED` |
| `INVOICE_RECEIVER_REQUIRED` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |
| `CONCURRENCY_CONFLICT` |
| `INVALID_HISTORY_REASON` |
| `PAYOS_RESULT_MISMATCH` |
| `INVALID_INVOICE_DESCRIPTION` |
| `INVALID_PRICE_SOURCE` |
| `INVALID_INVOICE_PRICE` |
| `INVALID_INVOICE_DISCOUNT` |
| `INVOICE_TOTAL_INVARIANT_VIOLATION` |
| `INVALID_INVOICE_ACTOR` |
| `INVALID_INVOICE_IDENTITY` |
| `INVALID_INVOICE_PARTIES` |
| `PAYMENT_DESTINATION_CHANGED` |
| `MERCHANT_CREDENTIAL_NOT_AVAILABLE` |

### Request sample

```http
POST /api/billing/invoices/11111111-1111-4111-8111-111111111111/issue?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/invoices/{id:guid}/issue` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `request` — `InvoiceAction`:
```json
{
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `InvoiceAction` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVOICE_VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `INVOICE_RECEIVER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PLATFORM_INVOICE_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_INVOICE_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVOICE_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/InvoicesController-Issue-1eb6a1d8a5b0-activity.svg)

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
    N3["InvoicesController.Issue"]
    N2 --> N3
    N4["IssueCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/InvoicesController-Issue-1eb6a1d8a5b0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InvoicesController | `Issue` |
| IssueCommandHandler | `Handle` |
| PaymentCancellationActions | `PrepareUnpaidAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InvoicesController
    participant P2 as IssueCommandHandler
    participant P3 as PaymentCancellationActions
    participant P4 as PayOsClient
    P0->>P1: POST Issue
    P1->>P2: Handle
    P2->>P3: PrepareUnpaidAsync
    P3->>P4: QueryAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/billing/invoices/{id}/void

Action: `Void`.

### Overview

Thực hiện thao tác `Void` của `InvoicesController`. Luồng được xử lý bởi `VoidCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/billing/invoices/{id:guid}/void` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/invoices/{id}/void` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/invoices/{id}/void` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVOICE_VERSION_REQUIRED` |
| `INVOICE_VERSION_CONFLICT` |
| `INVALID_INVOICE_TRANSITION` |
| `PLATFORM_INVOICE_ADMINISTRATION_FORBIDDEN` |
| `UNAUTHENTICATED` |
| `INVOICE_RECEIVER_REQUIRED` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |
| `CONCURRENCY_CONFLICT` |
| `INVALID_HISTORY_REASON` |
| `PAYOS_RESULT_MISMATCH` |
| `INVALID_INVOICE_DESCRIPTION` |
| `INVALID_PRICE_SOURCE` |
| `INVALID_INVOICE_PRICE` |
| `INVALID_INVOICE_DISCOUNT` |
| `INVOICE_TOTAL_INVARIANT_VIOLATION` |
| `INVALID_INVOICE_ACTOR` |
| `INVALID_INVOICE_IDENTITY` |
| `INVALID_INVOICE_PARTIES` |
| `PAYMENT_DESTINATION_CHANGED` |
| `MERCHANT_CREDENTIAL_NOT_AVAILABLE` |

### Request sample

```http
POST /api/billing/invoices/11111111-1111-4111-8111-111111111111/void?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/billing/invoices/{id:guid}/void` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `request` — `InvoiceAction`:
```json
{
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `InvoiceAction` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVOICE_VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `INVOICE_RECEIVER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PLATFORM_INVOICE_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_INVOICE_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVOICE_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/InvoicesController-Void-dd3d699d8163-activity.svg)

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
    N3["InvoicesController.Void"]
    N2 --> N3
    N4["VoidCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/InvoicesController-Void-dd3d699d8163-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InvoicesController | `Void` |
| VoidCommandHandler | `Handle` |
| PaymentCancellationActions | `PrepareUnpaidAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InvoicesController
    participant P2 as VoidCommandHandler
    participant P3 as PaymentCancellationActions
    participant P4 as PayOsClient
    P0->>P1: POST Void
    P1->>P2: Handle
    P2->>P3: PrepareUnpaidAsync
    P3->>P4: QueryAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
