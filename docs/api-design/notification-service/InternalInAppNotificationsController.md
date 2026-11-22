# InternalInAppNotificationsController

Notification — email, thông báo và push.
Nhóm API `InternalInAppNotificationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/notifications/in-app` | `Create` | [Chi tiết](#1-post-apiinternalnotificationsin-app) |

## 1. POST /api/internal/notifications/in-app

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `InternalInAppNotificationsController`. Luồng được xử lý bởi `CreateInAppNotificationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/notifications/in-app` |
| URL service (Compose Development) | `http://localhost:5701/api/internal/notifications/in-app` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; policy: `InAppNotificationProducer`. Producer dùng cặp delivery key/credential của service được chấp nhận; ví dụ ở đây là Community. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

### Request sample

```http
POST /api/internal/notifications/in-app HTTP/1.1
Host: localhost:5701
Accept: application/json
X-Community-Delivery-KeyId: EXAMPLE_KEY_ID
X-Community-Delivery-Credential: EXAMPLE_CREDENTIAL_REPLACE_WITH_RUNTIME_VALUE
Content-Type: application/json
```

Body `request` — `InAppNotificationRequest`:
```json
{
  "eventId": "11111111-1111-4111-8111-111111111111",
  "topicCode": "EXAMPLE",
  "tenantId": null,
  "title": "Ví dụ",
  "body": "Ví dụ",
  "objectType": null,
  "objectId": null,
  "recipientAccountIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `topicCode` | Trường `TopicCode` của `InAppNotificationRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `title` | Trường `Title` của `InAppNotificationRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `InAppNotificationRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `objectType` | Trường `ObjectType` của `InAppNotificationRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `objectId` | Trường `ObjectId` của `InAppNotificationRequest` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientAccountIds` | Trường `RecipientAccountIds` của `InAppNotificationRequest` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

Schema `InAppNotificationResult` (ví dụ):
```json
{
  "notificationId": "11111111-1111-4111-8111-111111111111",
  "duplicate": false,
  "recipients": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `notificationId` | Trường `NotificationId` của `InAppNotificationResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `duplicate` | Trường `Duplicate` của `InAppNotificationResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `recipients` | Trường `Recipients` của `InAppNotificationResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `IN_APP_NOTIFICATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "IN_APP_NOTIFICATION_INVALID",
  "code": "IN_APP_NOTIFICATION_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InternalInAppNotificationsController-Create-5b7d0934b4e0-activity.svg)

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
    N3["InternalInAppNotificationsController.Create"]
    N2 --> N3
    N4["CreateInAppNotificationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InAppNotificationStore.CreateAsync"]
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

![Sequence Diagram](diagrams/InternalInAppNotificationsController-Create-5b7d0934b4e0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalInAppNotificationsController | `Create` |
| CreateInAppNotificationCommandHandler | `Handle` |
| InAppNotificationStore | `CreateAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalInAppNotificationsController
    participant P2 as CreateInAppNotificationCommandHandler
    participant P3 as InAppNotificationStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: CreateAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
