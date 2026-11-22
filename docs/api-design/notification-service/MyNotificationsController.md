# MyNotificationsController

Notification — email, thông báo và push.
Nhóm API `MyNotificationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/notifications/me` | `List` | [Chi tiết](#1-get-apinotificationsme) |
| 2 | `GET` | `/api/notifications/me/{notificationId}` | `Get` | [Chi tiết](#2-get-apinotificationsmenotificationid) |
| 3 | `GET` | `/api/notifications/me/unread-count` | `UnreadCount` | [Chi tiết](#3-get-apinotificationsmeunread-count) |
| 4 | `POST` | `/api/notifications/me/{notificationId}/read` | `Read` | [Chi tiết](#4-post-apinotificationsmenotificationidread) |
| 5 | `POST` | `/api/notifications/me/read-all` | `ReadAll` | [Chi tiết](#5-post-apinotificationsmeread-all) |

## 1. GET /api/notifications/me

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `MyNotificationsController`. Luồng được xử lý bởi `ListNotificationsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/notifications/me` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me` |
| Xác thực / permission | Yêu cầu xác thực; policy: `NotificationAccount` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 4096 bytes.

### Request sample

```http
GET /api/notifications/me?unreadOnly=false&page=1&pageSize=20 HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `unreadOnly` | query | `boolean` | Default: `false` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `InAppNotificationPage` (ví dụ):
```json
{
  "items": [
    {
      "notificationId": "11111111-1111-4111-8111-111111111111",
      "topicCode": "EXAMPLE",
      "tenantId": null,
      "title": "Ví dụ",
      "body": "Ví dụ",
      "objectType": null,
      "objectId": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "readAt": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1,
  "unreadCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<InAppNotificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].notificationId` | Trường `NotificationId` của `InAppNotificationPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].topicCode` | Trường `TopicCode` của `InAppNotificationPage` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].title` | Trường `Title` của `InAppNotificationPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].body` | Trường `Body` của `InAppNotificationPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].objectType` | Trường `ObjectType` của `InAppNotificationPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].objectId` | Trường `ObjectId` của `InAppNotificationPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].readAt` | Trường `ReadAt` của `InAppNotificationPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `InAppNotificationPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `unreadCount` | Trường `UnreadCount` của `InAppNotificationPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PAGINATION",
  "code": "INVALID_PAGINATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyNotificationsController-List-0696093e096b-activity.svg)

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
    N3["MyNotificationsController.List"]
    N2 --> N3
    N4["ListNotificationsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InAppNotificationStore.ListAsync"]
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

![Sequence Diagram](diagrams/MyNotificationsController-List-0696093e096b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNotificationsController | `List` |
| ListNotificationsQueryHandler | `Handle` |
| InAppNotificationStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNotificationsController
    participant P2 as ListNotificationsQueryHandler
    participant P3 as InAppNotificationStore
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

## 2. GET /api/notifications/me/{notificationId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `MyNotificationsController`. Luồng được xử lý bởi `GetNotificationQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/notifications/me/{notificationId:guid}` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/{notificationId}` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/{notificationId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `NotificationAccount` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 4096 bytes.

### Request sample

```http
GET /api/notifications/me/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `notificationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/notifications/me/{notificationId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `InAppNotificationView` (ví dụ):
```json
{
  "notificationId": "11111111-1111-4111-8111-111111111111",
  "topicCode": "EXAMPLE",
  "tenantId": null,
  "title": "Ví dụ",
  "body": "Ví dụ",
  "objectType": null,
  "objectId": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "readAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `notificationId` | Trường `NotificationId` của `InAppNotificationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `topicCode` | Trường `TopicCode` của `InAppNotificationView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `title` | Trường `Title` của `InAppNotificationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `InAppNotificationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `objectType` | Trường `ObjectType` của `InAppNotificationView` | `string` | Cho phép null | Xem Validation | `null` |
| `objectId` | Trường `ObjectId` của `InAppNotificationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `readAt` | Trường `ReadAt` của `InAppNotificationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `NOTIFICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "NOTIFICATION_NOT_FOUND",
  "code": "NOTIFICATION_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyNotificationsController-Get-697fcb7dcdce-activity.svg)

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
    N3["MyNotificationsController.Get"]
    N2 --> N3
    N4["GetNotificationQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InAppNotificationStore.GetAsync"]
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

![Sequence Diagram](diagrams/MyNotificationsController-Get-697fcb7dcdce-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNotificationsController | `Get` |
| GetNotificationQueryHandler | `Handle` |
| InAppNotificationStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNotificationsController
    participant P2 as GetNotificationQueryHandler
    participant P3 as InAppNotificationStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: GetAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/notifications/me/unread-count

Action: `UnreadCount`.

### Overview

Đọc/tra cứu thao tác `UnreadCount` của `MyNotificationsController`. Luồng được xử lý bởi `GetUnreadCountQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/notifications/me/unread-count` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/unread-count` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/unread-count` |
| Xác thực / permission | Yêu cầu xác thực; policy: `NotificationAccount` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 4096 bytes.

### Request sample

```http
GET /api/notifications/me/unread-count HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `integer` (ví dụ):
```json
1
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/MyNotificationsController-UnreadCount-28b52f8f45bf-activity.svg)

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
    N3["MyNotificationsController.UnreadCount"]
    N2 --> N3
    N4["GetUnreadCountQueryHandler.Handle"]
    N3 --> N4
    N5["InAppNotificationStore.UnreadCountAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MyNotificationsController-UnreadCount-28b52f8f45bf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNotificationsController | `UnreadCount` |
| GetUnreadCountQueryHandler | `Handle` |
| InAppNotificationStore | `UnreadCountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNotificationsController
    participant P2 as GetUnreadCountQueryHandler
    participant P3 as InAppNotificationStore
    participant P4 as PostgreSQL
    P0->>P1: GET UnreadCount
    P1->>P2: Handle
    P2->>P3: UnreadCountAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/notifications/me/{notificationId}/read

Action: `Read`.

### Overview

Thực hiện thao tác `Read` của `MyNotificationsController`. Luồng được xử lý bởi `MarkNotificationReadCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/notifications/me/{notificationId:guid}/read` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/{notificationId}/read` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/{notificationId}/read` |
| Xác thực / permission | Yêu cầu xác thực; policy: `NotificationAccount` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 4096 bytes.

### Request sample

```http
POST /api/notifications/me/11111111-1111-4111-8111-111111111111/read HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `notificationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/notifications/me/{notificationId:guid}/read` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `NOTIFICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "NOTIFICATION_NOT_FOUND",
  "code": "NOTIFICATION_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyNotificationsController-Read-096a049ef838-activity.svg)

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
    N3["MyNotificationsController.Read"]
    N2 --> N3
    N4["MarkNotificationReadCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["InAppNotificationStore.MarkReadAsync"]
    N5 --> N6
    N7["PostgreSQL"]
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

![Sequence Diagram](diagrams/MyNotificationsController-Read-096a049ef838-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNotificationsController | `Read` |
| MarkNotificationReadCommandHandler | `Handle` |
| InAppNotificationStore | `MarkReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNotificationsController
    participant P2 as MarkNotificationReadCommandHandler
    participant P3 as InAppNotificationStore
    participant P4 as PostgreSQL
    P0->>P1: POST Read
    P1->>P2: Handle
    P2->>P3: MarkReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 5. POST /api/notifications/me/read-all

Action: `ReadAll`.

### Overview

Thực hiện thao tác `ReadAll` của `MyNotificationsController`. Luồng được xử lý bởi `MarkAllNotificationsReadCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/notifications/me/read-all` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/read-all` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/read-all` |
| Xác thực / permission | Yêu cầu xác thực; policy: `NotificationAccount` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 4096 bytes.

### Request sample

```http
POST /api/notifications/me/read-all HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `integer` (ví dụ):
```json
1
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/MyNotificationsController-ReadAll-6ef5e628b546-activity.svg)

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
    N3["MyNotificationsController.ReadAll"]
    N2 --> N3
    N4["MarkAllNotificationsReadCommandHandler.Handle"]
    N3 --> N4
    N5["InAppNotificationStore.MarkAllReadAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MyNotificationsController-ReadAll-6ef5e628b546-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNotificationsController | `ReadAll` |
| MarkAllNotificationsReadCommandHandler | `Handle` |
| InAppNotificationStore | `MarkAllReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNotificationsController
    participant P2 as MarkAllNotificationsReadCommandHandler
    participant P3 as InAppNotificationStore
    participant P4 as PostgreSQL
    P0->>P1: POST ReadAll
    P1->>P2: Handle
    P2->>P3: MarkAllReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
