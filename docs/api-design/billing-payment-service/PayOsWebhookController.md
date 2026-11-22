# PayOsWebhookController

Billing-Payment — hóa đơn và thanh toán.
Tiếp nhận thông báo PayOS, kiểm tra chữ ký và đối soát trạng thái từ PayOS.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/billing/payos/webhook` | `Webhook` | [Chi tiết](#1-post-apibillingpayoswebhook) |

## 1. POST /api/billing/payos/webhook

Action: `Webhook`.

### Overview

Mục đích: PayOS authenticates by HMAC over `data`, never by user Bearer. The notification only triggers settlement: the payment state is re-read from PayOS. PayOS requires a 2xx answer, including for its URL check.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/billing/payos/webhook` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payos/webhook` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payos/webhook` |
| Xác thực / permission | PayOS: xác thực HMAC của data/signature; không dùng user Bearer. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_PAYOS_WEBHOOK` |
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
POST /api/billing/payos/webhook HTTP/1.1
Host: localhost:5601
Accept: application/json
Content-Type: application/json
```

Body `payload` — `JSON`:
```json
{
  "data": {
    "orderCode": 123456,
    "amount": 100000,
    "description": "Ví dụ",
    "code": "00"
  },
  "signature": "EXAMPLE_PAYOS_SIGNATURE"
}
```

Payload JSON được kiểm tra theo các quy tắc tại phần Validation.

### Response sample

Schema `` (ví dụ):
```json
{
  "success": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Trường `success` của `` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 400 | `INVALID_PAYOS_WEBHOOK` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAYOS_WEBHOOK` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 401 | `PAYOS_WEBHOOK_SIGNATURE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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
  "title": "INVALID_PAYOS_WEBHOOK",
  "code": "INVALID_PAYOS_WEBHOOK",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PayOsWebhookController-Webhook-a86a7a74ec61-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PayOsWebhookController.Webhook"]
    N1 --> N2
    N3["WebhookCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["PaymentSettlementActions.ObserveOtherClosuresAsync"]
    N4 --> N5
    N6["PayOsClient.QueryAsync"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PayOsWebhookController-Webhook-a86a7a74ec61-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayOsWebhookController | `Webhook` |
| WebhookCommandHandler | `Handle` |
| PaymentSettlementActions | `ObserveOtherClosuresAsync` |
| PayOsClient | `QueryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as PayOS
    participant P1 as PayOsWebhookController
    participant P2 as WebhookCommandHandler
    participant P3 as PaymentSettlementActions
    participant P4 as PayOsClient
    P0->>P1: POST Webhook
    P1->>P2: Handle
    P2->>P3: ObserveOtherClosuresAsync
    P3->>P4: QueryAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
