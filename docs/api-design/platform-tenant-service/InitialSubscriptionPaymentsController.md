# InitialSubscriptionPaymentsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `InitialSubscriptionPaymentsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/association-registrations/{registrationId}/initial-billing/cancel` | `Cancel` | [Chi tiết](#1-post-apiassociation-registrationsregistrationidinitial-billingcancel) |
| 2 | `GET` | `/api/association-registrations/{registrationId}/initial-billing/invoice` | `Invoice` | [Chi tiết](#2-get-apiassociation-registrationsregistrationidinitial-billinginvoice) |
| 3 | `POST` | `/api/association-registrations/{registrationId}/initial-billing/payment-intents` | `Pay` | [Chi tiết](#3-post-apiassociation-registrationsregistrationidinitial-billingpayment-intents) |
| 4 | `POST` | `/api/association-registrations/{registrationId}/initial-billing/payment-intents/{intentId}/refresh` | `Refresh` | [Chi tiết](#4-post-apiassociation-registrationsregistrationidinitial-billingpayment-intentsintentidrefresh) |

## 1. POST /api/association-registrations/{registrationId}/initial-billing/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `InitialSubscriptionPaymentsController`. Luồng được xử lý bởi `CancelInitialPaymentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association-registrations/{registrationId:guid}/initial-billing/cancel` |
| URL service (Compose Development) | `http://localhost:5201/api/association-registrations/{registrationId}/initial-billing/cancel` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/association-registrations/{registrationId}/initial-billing/cancel` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/association-registrations/11111111-1111-4111-8111-111111111111/initial-billing/cancel HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association-registrations/{registrationId:guid}/initial-billing/cancel` |

Body `request` — `InitialCancellationRequest`:
```json
{
  "subscriptionId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Mã khoản mua không hợp lệ. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Authentication is required. |
| 404 | `NotFoundException` | Registration was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Subscription was not found in this Tenant. |
| 409 | `ConflictException` | Không có kỳ gói đầu đang chờ thanh toán. |
| 409 | `ConflictException` | Kỳ gói đầu không còn chờ thanh toán. |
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
  "instance": "/api/association-registrations/{registrationId}/initial-billing/cancel",
  "detail": "Mã khoản mua không hợp lệ."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InitialSubscriptionPaymentsController-Cancel-5ce3877b128d-activity.svg)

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
    N3["InitialSubscriptionPaymentsController.Cancel"]
    N2 --> N3
    N4["CancelInitialPaymentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantSubscriptionsActions.CancelCoreAsync"]
    N5 --> N6
    N7["SubscriptionStore.InTransactionAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/InitialSubscriptionPaymentsController-Cancel-5ce3877b128d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InitialSubscriptionPaymentsController | `Cancel` |
| CancelInitialPaymentCommandHandler | `Handle` |
| TenantSubscriptionsActions | `CancelCoreAsync` |
| SubscriptionStore | `InTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InitialSubscriptionPaymentsController
    participant P2 as CancelInitialPaymentCommandHandler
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
    P1-->>P0: HTTP 204
```

</details>

## 2. GET /api/association-registrations/{registrationId}/initial-billing/invoice

Action: `Invoice`.

### Overview

Đọc/tra cứu thao tác `Invoice` của `InitialSubscriptionPaymentsController`. Luồng được xử lý bởi `GetInitialPaymentInvoiceQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association-registrations/{registrationId:guid}/initial-billing/invoice` |
| URL service (Compose Development) | `http://localhost:5201/api/association-registrations/{registrationId}/initial-billing/invoice` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/association-registrations/{registrationId}/initial-billing/invoice` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
GET /api/association-registrations/11111111-1111-4111-8111-111111111111/initial-billing/invoice HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association-registrations/{registrationId:guid}/initial-billing/invoice` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `JSON` (ví dụ):
```json
{
  "example": "value"
}
```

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
| 403 | `ForbiddenException` | Authentication is required. |
| 404 | `NotFoundException` | Registration was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Subscription was not found. |
| 409 | `ConflictException` | Initial payment requires an association created by Super Admin. |
| 409 | `ConflictException` | Select an initial subscription plan before payment. |
| 409 | `ConflictException` | Initial payment is no longer available. |
| 409 | `ConflictException` | Billing invoice does not match the Platform subscription. |
| 409 | `ConflictException` | A collected invoice cannot cancel a subscription. |
| 409 | `ConflictException` | Billing amount does not match the subscribed plan. |
| 409 | `ConflictException` | A paid or active term cannot be cancelled by an unpaid invoice. |
| 503 | `ServiceUnavailableException` | Initial billing is temporarily unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/association-registrations/{registrationId}/initial-billing/invoice",
  "detail": "Initial plan does not match the cancelled subscription."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InitialSubscriptionPaymentsController-Invoice-4f713e511bc8-activity.svg)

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
    N3["InitialSubscriptionPaymentsController.Invoice"]
    N2 --> N3
    N4["GetInitialPaymentInvoiceQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InitialPaymentContext.SendAsync"]
    N5 --> N6
    N7["SubscriptionInvoiceSynchronization.SynchronizeAsync"]
    N6 --> N7
    N8["SubscriptionInvoiceCancellationStore.InTenantLockAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/InitialSubscriptionPaymentsController-Invoice-4f713e511bc8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InitialSubscriptionPaymentsController | `Invoice` |
| GetInitialPaymentInvoiceQueryHandler | `Handle` |
| InitialPaymentContext | `SendAsync` |
| SubscriptionInvoiceSynchronization | `SynchronizeAsync` |
| SubscriptionInvoiceCancellationStore | `InTenantLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InitialSubscriptionPaymentsController
    participant P2 as GetInitialPaymentInvoiceQueryHandler
    participant P3 as InitialPaymentContext
    participant P4 as SubscriptionInvoiceSynchronization
    participant P5 as SubscriptionInvoiceCancellationStore
    participant P6 as PostgreSQL
    P0->>P1: GET Invoice
    P1->>P2: Handle
    P2->>P3: SendAsync
    P3->>P4: SynchronizeAsync
    P4->>P5: InTenantLockAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/association-registrations/{registrationId}/initial-billing/payment-intents

Action: `Pay`.

### Overview

Thực hiện thao tác `Pay` của `InitialSubscriptionPaymentsController`. Luồng được xử lý bởi `CreateInitialPaymentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association-registrations/{registrationId:guid}/initial-billing/payment-intents` |
| URL service (Compose Development) | `http://localhost:5201/api/association-registrations/{registrationId}/initial-billing/payment-intents` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/association-registrations/{registrationId}/initial-billing/payment-intents` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
POST /api/association-registrations/11111111-1111-4111-8111-111111111111/initial-billing/payment-intents HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association-registrations/{registrationId:guid}/initial-billing/payment-intents` |

Body `request` — `InitialPaymentRequest`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "returnOrigin": null,
  "returnPath": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `returnOrigin` | Trường `ReturnOrigin` của `InitialPaymentRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `returnPath` | Trường `ReturnPath` của `InitialPaymentRequest` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `JSON` (ví dụ):
```json
{
  "example": "value"
}
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | ClientRequestId is required. |
| 400 | `DomainValidationException` | Initial plan does not match the cancelled subscription. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán. |
| 403 | `ForbiddenException` | Authentication is required. |
| 404 | `NotFoundException` | Registration was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Subscription was not found. |
| 409 | `ConflictException` | Initial payment requires an association created by Super Admin. |
| 409 | `ConflictException` | Select an initial subscription plan before payment. |
| 409 | `ConflictException` | Initial payment is no longer available. |
| 409 | `ConflictException` | Billing invoice does not match the Platform subscription. |
| 409 | `ConflictException` | A collected invoice cannot cancel a subscription. |
| 409 | `ConflictException` | Billing amount does not match the subscribed plan. |
| 409 | `ConflictException` | A paid or active term cannot be cancelled by an unpaid invoice. |
| 503 | `ServiceUnavailableException` | Initial billing is temporarily unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/association-registrations/{registrationId}/initial-billing/payment-intents",
  "detail": "ClientRequestId is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InitialSubscriptionPaymentsController-Pay-39821c17b722-activity.svg)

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
    N3["InitialSubscriptionPaymentsController.Pay"]
    N2 --> N3
    N4["CreateInitialPaymentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InitialPaymentContext.SendAsync"]
    N5 --> N6
    N7["SubscriptionInvoiceSynchronization.SynchronizeAsync"]
    N6 --> N7
    N8["SubscriptionInvoiceCancellationStore.InTenantLockAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/InitialSubscriptionPaymentsController-Pay-39821c17b722-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InitialSubscriptionPaymentsController | `Pay` |
| CreateInitialPaymentCommandHandler | `Handle` |
| InitialPaymentContext | `SendAsync` |
| SubscriptionInvoiceSynchronization | `SynchronizeAsync` |
| SubscriptionInvoiceCancellationStore | `InTenantLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InitialSubscriptionPaymentsController
    participant P2 as CreateInitialPaymentCommandHandler
    participant P3 as InitialPaymentContext
    participant P4 as SubscriptionInvoiceSynchronization
    participant P5 as SubscriptionInvoiceCancellationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Pay
    P1->>P2: Handle
    P2->>P3: SendAsync
    P3->>P4: SynchronizeAsync
    P4->>P5: InTenantLockAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/association-registrations/{registrationId}/initial-billing/payment-intents/{intentId}/refresh

Action: `Refresh`.

### Overview

Thực hiện thao tác `Refresh` của `InitialSubscriptionPaymentsController`. Luồng được xử lý bởi `RefreshInitialPaymentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association-registrations/{registrationId:guid}/initial-billing/payment-intents/{intentId:guid}/refresh` |
| URL service (Compose Development) | `http://localhost:5201/api/association-registrations/{registrationId}/initial-billing/payment-intents/{intentId}/refresh` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/association-registrations/{registrationId}/initial-billing/payment-intents/{intentId}/refresh` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
POST /api/association-registrations/11111111-1111-4111-8111-111111111111/initial-billing/payment-intents/11111111-1111-4111-8111-111111111111/refresh HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association-registrations/{registrationId:guid}/initial-billing/payment-intents/{intentId:guid}/refresh` |
| `intentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association-registrations/{registrationId:guid}/initial-billing/payment-intents/{intentId:guid}/refresh` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `JSON` (ví dụ):
```json
{
  "example": "value"
}
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | PaymentIntentId is required. |
| 400 | `DomainValidationException` | Initial plan does not match the cancelled subscription. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán. |
| 403 | `ForbiddenException` | Authentication is required. |
| 404 | `NotFoundException` | Registration was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 404 | `NotFoundException` | Subscription was not found. |
| 409 | `ConflictException` | Initial payment requires an association created by Super Admin. |
| 409 | `ConflictException` | Select an initial subscription plan before payment. |
| 409 | `ConflictException` | Initial payment is no longer available. |
| 409 | `ConflictException` | Billing invoice does not match the Platform subscription. |
| 409 | `ConflictException` | A collected invoice cannot cancel a subscription. |
| 409 | `ConflictException` | Billing amount does not match the subscribed plan. |
| 409 | `ConflictException` | A paid or active term cannot be cancelled by an unpaid invoice. |
| 503 | `ServiceUnavailableException` | Initial billing is temporarily unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/association-registrations/{registrationId}/initial-billing/payment-intents/{intentId}/refresh",
  "detail": "PaymentIntentId is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InitialSubscriptionPaymentsController-Refresh-d953573e02cb-activity.svg)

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
    N3["InitialSubscriptionPaymentsController.Refresh"]
    N2 --> N3
    N4["RefreshInitialPaymentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InitialPaymentContext.SendAsync"]
    N5 --> N6
    N7["SubscriptionInvoiceSynchronization.SynchronizeAsync"]
    N6 --> N7
    N8["SubscriptionInvoiceCancellationStore.InTenantLockAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/InitialSubscriptionPaymentsController-Refresh-d953573e02cb-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InitialSubscriptionPaymentsController | `Refresh` |
| RefreshInitialPaymentCommandHandler | `Handle` |
| InitialPaymentContext | `SendAsync` |
| SubscriptionInvoiceSynchronization | `SynchronizeAsync` |
| SubscriptionInvoiceCancellationStore | `InTenantLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InitialSubscriptionPaymentsController
    participant P2 as RefreshInitialPaymentCommandHandler
    participant P3 as InitialPaymentContext
    participant P4 as SubscriptionInvoiceSynchronization
    participant P5 as SubscriptionInvoiceCancellationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Refresh
    P1->>P2: Handle
    P2->>P3: SendAsync
    P3->>P4: SynchronizeAsync
    P4->>P5: InTenantLockAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
