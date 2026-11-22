# MyNoticesController

Community-Event — nội dung và sự kiện.
Nhóm API `MyNoticesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/my-notices` | `List` | [Chi tiết](#1-get-apitenantstenantidmy-notices) |
| 2 | `GET` | `/api/tenants/{tenantId}/my-notices/{noticeId}` | `Get` | [Chi tiết](#2-get-apitenantstenantidmy-noticesnoticeid) |
| 3 | `POST` | `/api/tenants/{tenantId}/my-notices/{noticeId}/read` | `Read` | [Chi tiết](#3-post-apitenantstenantidmy-noticesnoticeidread) |

## 1. GET /api/tenants/{tenantId}/my-notices

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `MyNoticesController`. Luồng được xử lý bởi `GetMyNoticesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/my-notices` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/my-notices` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/my-notices` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/my-notices?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/my-notices` |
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
| `items` | Danh sách kết quả | `array<MemberNoticeView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].noticeId` | Trường `NoticeId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].body` | Trường `Body` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].priority` | Trường `Priority` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NORMAL`, `IMPORTANT` | `"NORMAL"` |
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
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

### Activity Diagram

![Activity Diagram](diagrams/MyNoticesController-List-21a3f3098dfa-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["MyNoticesController.List"]
    N1 --> N2
    N3["GetMyNoticesQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["NoticeStore.MemberNoticesAsync"]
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

![Sequence Diagram](diagrams/MyNoticesController-List-21a3f3098dfa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNoticesController | `List` |
| GetMyNoticesQueryHandler | `Handle` |
| NoticeStore | `MemberNoticesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNoticesController
    participant P2 as GetMyNoticesQueryHandler
    participant P3 as NoticeStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: MemberNoticesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/tenants/{tenantId}/my-notices/{noticeId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `MyNoticesController`. Luồng được xử lý bởi `GetMyNoticeQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/my-notices/{noticeId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/my-notices/{noticeId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/my-notices/{noticeId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/my-notices/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/my-notices/{noticeId:guid}` |
| `noticeId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/my-notices/{noticeId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MemberNoticeView` (ví dụ):
```json
{
  "noticeId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "body": "Ví dụ",
  "priority": "NORMAL",
  "deliveredAt": "2026-11-22T09:00:00+07:00",
  "readAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `noticeId` | Trường `NoticeId` của `MemberNoticeView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `MemberNoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `MemberNoticeView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `priority` | Trường `Priority` của `MemberNoticeView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NORMAL`, `IMPORTANT` | `"NORMAL"` |
| `deliveredAt` | Trường `DeliveredAt` của `MemberNoticeView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `readAt` | Trường `ReadAt` của `MemberNoticeView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyNoticesController-Get-7870f3f7fde4-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["MyNoticesController.Get"]
    N1 --> N2
    N3["GetMyNoticeQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["NoticeStore.MemberNoticeAsync"]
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

![Sequence Diagram](diagrams/MyNoticesController-Get-7870f3f7fde4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNoticesController | `Get` |
| GetMyNoticeQueryHandler | `Handle` |
| NoticeStore | `MemberNoticeAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNoticesController
    participant P2 as GetMyNoticeQueryHandler
    participant P3 as NoticeStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: MemberNoticeAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/tenants/{tenantId}/my-notices/{noticeId}/read

Action: `Read`.

### Overview

Thực hiện thao tác `Read` của `MyNoticesController`. Luồng được xử lý bởi `RecordNoticeReadCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/my-notices/{noticeId:guid}/read` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/my-notices/{noticeId}/read` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/my-notices/{noticeId}/read` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/my-notices/11111111-1111-4111-8111-111111111111/read HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/my-notices/{noticeId:guid}/read` |
| `noticeId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/my-notices/{noticeId:guid}/read` |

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
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyNoticesController-Read-ab233d40e9c0-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["MyNoticesController.Read"]
    N1 --> N2
    N3["RecordNoticeReadCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["PostgreSQL"]
    N4 --> N5
    N6["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/MyNoticesController-Read-ab233d40e9c0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyNoticesController | `Read` |
| RecordNoticeReadCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyNoticesController
    participant P2 as RecordNoticeReadCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Read
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
