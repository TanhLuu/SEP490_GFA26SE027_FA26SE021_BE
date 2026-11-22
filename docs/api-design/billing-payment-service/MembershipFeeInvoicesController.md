# MembershipFeeInvoicesController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `MembershipFeeInvoicesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/billing/membership-fee-invoices/by-source/{sourceId}/cancel` | `Cancel` | [Chi tiết](#1-post-apiinternalbillingmembership-fee-invoicesby-sourcesourceidcancel) |

## 1. POST /api/internal/billing/membership-fee-invoices/by-source/{sourceId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `MembershipFeeInvoicesController`. Luồng được xử lý bởi `BySourceQuery`, `CancelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/billing/membership-fee-invoices/by-source/{sourceId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5601/api/internal/billing/membership-fee-invoices/by-source/{sourceId}/cancel` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingService` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_SOURCE_ID` |
| `INVOICE_SOURCE_INVARIANT_VIOLATION` |
| `INVALID_COMPANY_ID` |
| `INVALID_TENANT_ID` |
| `UNAUTHENTICATED_SERVICE` |
| `MEMBERSHIP_INVOICE_CALLER_FORBIDDEN` |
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
POST /api/internal/billing/membership-fee-invoices/by-source/11111111-1111-4111-8111-111111111111/cancel?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `sourceId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/billing/membership-fee-invoices/by-source/{sourceId:guid}/cancel` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `request` — `CancelMembershipInvoice`:
```json
{
  "companyId": "11111111-1111-4111-8111-111111111111",
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "reason": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `reason` | Trường `Reason` của `CancelMembershipInvoice` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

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
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SOURCE_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SUBSCRIPTION_CANCELLATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED_SERVICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_INVOICE_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "INVALID_COMPANY_ID",
  "code": "INVALID_COMPANY_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipFeeInvoicesController-Cancel-4099e78161ba-activity.svg)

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
    N3["MembershipFeeInvoicesController.Cancel"]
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

![Sequence Diagram](diagrams/MembershipFeeInvoicesController-Cancel-4099e78161ba-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipFeeInvoicesController | `Cancel` |
| CancelCommandHandler | `Handle` |
| PaymentCancellationActions | `PrepareUnpaidAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipFeeInvoicesController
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
