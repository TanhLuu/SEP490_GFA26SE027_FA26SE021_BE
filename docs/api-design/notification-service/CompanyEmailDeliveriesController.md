# CompanyEmailDeliveriesController

Notification — email, thông báo và push.
Nhóm API `CompanyEmailDeliveriesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/company/membership-invitation-email` | `Deliver` | [Chi tiết](#1-post-apiinternalcompanymembership-invitation-email) |

## 1. POST /api/internal/company/membership-invitation-email

Action: `Deliver`.

### Overview

Thực hiện thao tác `Deliver` của `CompanyEmailDeliveriesController`. Luồng được xử lý bởi `DeliverEmailCommand`.

`templateCode` nhận `MEMBERSHIP_RENEWAL_REMINDER`, `BUSINESS_REGISTRATION_APPROVED`, `BUSINESS_REGISTRATION_MORE_INFO`, `BUSINESS_REGISTRATION_CANCELLED`. Lời mời vào hiệp hội không còn gửi email (22/12/2026); tên route được giữ để không đổi cấu hình giữa các service. Email nhắc gia hạn mặc định không có liên kết: `actionUrl` là biến tùy chọn, dành cho mẫu SA đã tự sửa và trỏ tới trang `/mobile-app-only` của Web.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/company/membership-invitation-email` |
| URL service (Compose Development) | `http://localhost:5701/api/internal/company/membership-invitation-email` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; policy: `CompanyMembershipEmailProducer`. Dùng credential delivery riêng của service gọi. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 32768 bytes.

### Request sample

```http
POST /api/internal/company/membership-invitation-email HTTP/1.1
Host: localhost:5701
Accept: application/json
X-Company-Delivery-KeyId: EXAMPLE_KEY_ID
X-Company-Delivery-Credential: EXAMPLE_CREDENTIAL_REPLACE_WITH_RUNTIME_VALUE
Content-Type: application/json
```

Body `request` — `InternalEmailDelivery`:
```json
{
  "requestId": "11111111-1111-4111-8111-111111111111",
  "templateCode": "EXAMPLE",
  "recipientAccountId": null,
  "recipientEmail": "user@example.com",
  "recipientDisplayName": null,
  "templateVariables": [
    {
      "name": "Ví dụ",
      "value": null
    }
  ],
  "correlationId": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `requestId` | Trường `RequestId` của `InternalEmailDelivery` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `templateCode` | Trường `TemplateCode` của `InternalEmailDelivery` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `recipientAccountId` | Trường `RecipientAccountId` của `InternalEmailDelivery` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientEmail` | Trường `RecipientEmail` của `InternalEmailDelivery` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `recipientDisplayName` | Trường `RecipientDisplayName` của `InternalEmailDelivery` | `string` | Cho phép null | Xem Validation | `null` |
| `templateVariables` | Trường `TemplateVariables` của `InternalEmailDelivery` | `array<EmailVariable>` | Không nullable theo kiểu | Xem Validation | `[{"name":"Ví dụ","value":null}]` |
| `templateVariables[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `templateVariables[].value` | Trường `Value` của `InternalEmailDelivery` | `string` | Cho phép null | Xem Validation | `null` |
| `correlationId` | ID tương quan | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Response sample

Schema `EmailDeliveryResult` (ví dụ):
```json
{
  "requestId": "11111111-1111-4111-8111-111111111111",
  "deliveryAttemptId": null,
  "status": null,
  "code": "EXAMPLE",
  "accepted": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `requestId` | Trường `RequestId` của `EmailDeliveryResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `deliveryAttemptId` | Trường `DeliveryAttemptId` của `EmailDeliveryResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `SENT`, `DELIVERED`, `FAILED`, `BOUNCED` | `null` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `accepted` | Trường `Accepted` của `EmailDeliveryResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_DELIVERY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_DELIVERY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_NOT_SUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_NOT_SUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_VARIABLE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `TEMPLATE_PLACEHOLDER_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `EMAIL_TEMPLATE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `EMAIL_CONFIGURATION_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_REQUEST_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_TEMPLATE_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_TEMPLATE_VERSION_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `CREDENTIAL_ENCRYPTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AdminFault` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Invalid credential envelope. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "EMAIL_CONFIGURATION_INVALID",
  "code": "EMAIL_CONFIGURATION_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyEmailDeliveriesController-Deliver-01e15c7ba64b-activity.svg)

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
    N3["CompanyEmailDeliveriesController.Deliver"]
    N2 --> N3
    N4["DeliverEmailCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MailKitEmailTransport.SendAsync"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/CompanyEmailDeliveriesController-Deliver-01e15c7ba64b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyEmailDeliveriesController | `Deliver` |
| DeliverEmailCommandHandler | `Handle` |
| MailKitEmailTransport | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyEmailDeliveriesController
    participant P2 as DeliverEmailCommandHandler
    participant P3 as MailKitEmailTransport
    P0->>P1: POST Deliver
    P1->>P2: Handle
    P2->>P3: SendAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
