# NoticesController

Community-Event — nội dung và sự kiện.
Nhóm API `NoticesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/tenants/{tenantId}/notices` | `Send` | [Chi tiết](#1-post-apitenantstenantidnotices) |
| 2 | `GET` | `/api/tenants/{tenantId}/notices` | `List` | [Chi tiết](#2-get-apitenantstenantidnotices) |
| 3 | `GET` | `/api/tenants/{tenantId}/notices/{noticeId}` | `Get` | [Chi tiết](#3-get-apitenantstenantidnoticesnoticeid) |
| 4 | `GET` | `/api/tenants/{tenantId}/notices/{noticeId}/recipients` | `Recipients` | [Chi tiết](#4-get-apitenantstenantidnoticesnoticeidrecipients) |
| 5 | `POST` | `/api/tenants/{tenantId}/notices/{noticeId}/reminders` | `Remind` | [Chi tiết](#5-post-apitenantstenantidnoticesnoticeidreminders) |

## 1. POST /api/tenants/{tenantId}/notices

Action: `Send`.

### Overview

Thực hiện thao tác `Send` của `NoticesController`. Luồng được xử lý bởi `SendNoticeCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/notices` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/notices` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/notices` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |
| `NOTICE_PRIORITY_INVALID` |
| `NOTICE_AUDIENCE_INVALID` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/notices HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices` |

Body `request` — `NoticeWriteRequest`:
```json
{
  "title": "Ví dụ",
  "body": "Ví dụ",
  "priority": "NORMAL",
  "audienceType": "ALL_MEMBERS",
  "packageIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "expiringWithinDays": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `NoticeWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `NoticeWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `priority` | Trường `Priority` của `NoticeWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NORMAL`, `IMPORTANT` | `"NORMAL"` |
| `audienceType` | Trường `AudienceType` của `NoticeWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE`, `EXPIRING_MEMBERS` | `"ALL_MEMBERS"` |
| `packageIds` | Trường `PackageIds` của `NoticeWriteRequest` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `expiringWithinDays` | Trường `ExpiringWithinDays` của `NoticeWriteRequest` | `integer` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `NoticeView` (ví dụ):
```json
{
  "noticeId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "body": "Ví dụ",
  "priority": "NORMAL",
  "audienceType": "ALL_MEMBERS",
  "packageIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "expiringWithinDays": null,
  "status": "SENDING",
  "recipientCount": 1,
  "readCount": 1,
  "reminderCount": 1,
  "lastRemindedAt": null,
  "reminderBlockedBy": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "sentAt": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `noticeId` | Trường `NoticeId` của `NoticeView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `NoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `NoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `priority` | Trường `Priority` của `NoticeView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NORMAL`, `IMPORTANT` | `"NORMAL"` |
| `audienceType` | Trường `AudienceType` của `NoticeView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE`, `EXPIRING_MEMBERS` | `"ALL_MEMBERS"` |
| `packageIds` | Trường `PackageIds` của `NoticeView` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `expiringWithinDays` | Trường `ExpiringWithinDays` của `NoticeView` | `integer` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SENDING`, `SENT` | `"SENDING"` |
| `recipientCount` | Trường `RecipientCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `readCount` | Trường `ReadCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `reminderCount` | Trường `ReminderCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastRemindedAt` | Trường `LastRemindedAt` của `NoticeView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reminderBlockedBy` | Trường `ReminderBlockedBy` của `NoticeView` | `string` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `sentAt` | Trường `SentAt` của `NoticeView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `NoticeView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/NoticesController-Send-dfac2257c8f8-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["NoticesController.Send"]
    N1 --> N2
    N3["SendNoticeCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["PostgreSQL"]
    N4 --> N5
    N6["Trả HTTP 201"]
    N5 --> N6
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N6 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/NoticesController-Send-dfac2257c8f8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| NoticesController | `Send` |
| SendNoticeCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as NoticesController
    participant P2 as SendNoticeCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Send
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 2. GET /api/tenants/{tenantId}/notices

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `NoticesController`. Luồng được xử lý bởi `GetNoticesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/notices` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/notices` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/notices` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/notices?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "noticeId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "body": "Ví dụ",
      "priority": "NORMAL",
      "audienceType": "ALL_MEMBERS",
      "packageIds": [
        "11111111-1111-4111-8111-111111111111"
      ],
      "expiringWithinDays": null,
      "status": "SENDING",
      "recipientCount": 1,
      "readCount": 1,
      "reminderCount": 1,
      "lastRemindedAt": null,
      "reminderBlockedBy": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "sentAt": null,
      "version": 1
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<NoticeView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].noticeId` | Trường `NoticeId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].body` | Trường `Body` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].priority` | Trường `Priority` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NORMAL`, `IMPORTANT` | `"NORMAL"` |
| `items[].audienceType` | Trường `AudienceType` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE`, `EXPIRING_MEMBERS` | `"ALL_MEMBERS"` |
| `items[].packageIds` | Trường `PackageIds` của `PageResult` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `items[].expiringWithinDays` | Trường `ExpiringWithinDays` của `PageResult` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SENDING`, `SENT` | `"SENDING"` |
| `items[].recipientCount` | Trường `RecipientCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].readCount` | Trường `ReadCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].reminderCount` | Trường `ReminderCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].lastRemindedAt` | Trường `LastRemindedAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].reminderBlockedBy` | Trường `ReminderBlockedBy` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].sentAt` | Trường `SentAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].version` | Trường `Version` của `PageResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/NoticesController-List-c9eac6a6c17e-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["NoticesController.List"]
    N1 --> N2
    N3["GetNoticesQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["NoticeStore.ListAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/NoticesController-List-c9eac6a6c17e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| NoticesController | `List` |
| GetNoticesQueryHandler | `Handle` |
| NoticeStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as NoticesController
    participant P2 as GetNoticesQueryHandler
    participant P3 as NoticeStore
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

## 3. GET /api/tenants/{tenantId}/notices/{noticeId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `NoticesController`. Luồng được xử lý bởi `GetNoticeQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/notices/{noticeId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/notices/{noticeId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/notices/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}` |
| `noticeId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `NoticeView` (ví dụ):
```json
{
  "noticeId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "body": "Ví dụ",
  "priority": "NORMAL",
  "audienceType": "ALL_MEMBERS",
  "packageIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "expiringWithinDays": null,
  "status": "SENDING",
  "recipientCount": 1,
  "readCount": 1,
  "reminderCount": 1,
  "lastRemindedAt": null,
  "reminderBlockedBy": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "sentAt": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `noticeId` | Trường `NoticeId` của `NoticeView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `NoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `NoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `priority` | Trường `Priority` của `NoticeView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NORMAL`, `IMPORTANT` | `"NORMAL"` |
| `audienceType` | Trường `AudienceType` của `NoticeView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE`, `EXPIRING_MEMBERS` | `"ALL_MEMBERS"` |
| `packageIds` | Trường `PackageIds` của `NoticeView` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `expiringWithinDays` | Trường `ExpiringWithinDays` của `NoticeView` | `integer` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SENDING`, `SENT` | `"SENDING"` |
| `recipientCount` | Trường `RecipientCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `readCount` | Trường `ReadCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `reminderCount` | Trường `ReminderCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastRemindedAt` | Trường `LastRemindedAt` của `NoticeView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reminderBlockedBy` | Trường `ReminderBlockedBy` của `NoticeView` | `string` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `sentAt` | Trường `SentAt` của `NoticeView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `NoticeView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/NoticesController-Get-69eb93a5f3a3-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["NoticesController.Get"]
    N1 --> N2
    N3["GetNoticeQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["NoticeStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/NoticesController-Get-69eb93a5f3a3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| NoticesController | `Get` |
| GetNoticeQueryHandler | `Handle` |
| NoticeStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as NoticesController
    participant P2 as GetNoticeQueryHandler
    participant P3 as NoticeStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/tenants/{tenantId}/notices/{noticeId}/recipients

Action: `Recipients`.

### Overview

Đọc/tra cứu thao tác `Recipients` của `NoticesController`. Luồng được xử lý bởi `GetNoticeRecipientsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}/recipients` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/notices/{noticeId}/recipients` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/notices/{noticeId}/recipients` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/notices/11111111-1111-4111-8111-111111111111/recipients?unreadOnly=false&page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}/recipients` |
| `noticeId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}/recipients` |
| `unreadOnly` | query | `boolean` | Default: `false` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "companyName": null,
      "accountId": "11111111-1111-4111-8111-111111111111",
      "deliveredAt": "2026-11-22T09:00:00+07:00",
      "readAt": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<NoticeRecipientView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyName` | Trường `CompanyName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].deliveredAt` | Trường `DeliveredAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].readAt` | Trường `ReadAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/NoticesController-Recipients-d747bb4d91cd-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["NoticesController.Recipients"]
    N1 --> N2
    N3["GetNoticeRecipientsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["NoticeStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/NoticesController-Recipients-d747bb4d91cd-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| NoticesController | `Recipients` |
| GetNoticeRecipientsQueryHandler | `Handle` |
| NoticeStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as NoticesController
    participant P2 as GetNoticeRecipientsQueryHandler
    participant P3 as NoticeStore
    participant P4 as PostgreSQL
    P0->>P1: GET Recipients
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/tenants/{tenantId}/notices/{noticeId}/reminders

Action: `Remind`.

### Overview

Thực hiện thao tác `Remind` của `NoticesController`. Luồng được xử lý bởi `RemindNoticeCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}/reminders` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/notices/{noticeId}/reminders` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/notices/{noticeId}/reminders` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/notices/11111111-1111-4111-8111-111111111111/reminders HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}/reminders` |
| `noticeId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/notices/{noticeId:guid}/reminders` |

Body `request` — `NoticeReminderRequest`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `NoticeReminderRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `NoticeView` (ví dụ):
```json
{
  "noticeId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "body": "Ví dụ",
  "priority": "NORMAL",
  "audienceType": "ALL_MEMBERS",
  "packageIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "expiringWithinDays": null,
  "status": "SENDING",
  "recipientCount": 1,
  "readCount": 1,
  "reminderCount": 1,
  "lastRemindedAt": null,
  "reminderBlockedBy": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "sentAt": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `noticeId` | Trường `NoticeId` của `NoticeView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `NoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `NoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `priority` | Trường `Priority` của `NoticeView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NORMAL`, `IMPORTANT` | `"NORMAL"` |
| `audienceType` | Trường `AudienceType` của `NoticeView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE`, `EXPIRING_MEMBERS` | `"ALL_MEMBERS"` |
| `packageIds` | Trường `PackageIds` của `NoticeView` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `expiringWithinDays` | Trường `ExpiringWithinDays` của `NoticeView` | `integer` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SENDING`, `SENT` | `"SENDING"` |
| `recipientCount` | Trường `RecipientCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `readCount` | Trường `ReadCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `reminderCount` | Trường `ReminderCount` của `NoticeView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastRemindedAt` | Trường `LastRemindedAt` của `NoticeView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reminderBlockedBy` | Trường `ReminderBlockedBy` của `NoticeView` | `string` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `sentAt` | Trường `SentAt` của `NoticeView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `NoticeView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InputValidationException` | notice |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/NoticesController-Remind-ed7781343868-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["NoticesController.Remind"]
    N1 --> N2
    N3["RemindNoticeCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["PostgreSQL"]
    N4 --> N5
    N6["Trả HTTP 200"]
    N5 --> N6
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N6 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/NoticesController-Remind-ed7781343868-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| NoticesController | `Remind` |
| RemindNoticeCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as NoticesController
    participant P2 as RemindNoticeCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Remind
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
