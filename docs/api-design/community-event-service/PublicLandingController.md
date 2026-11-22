# PublicLandingController

Community-Event — nội dung và sự kiện.
Nhóm API `PublicLandingController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/public/tenants/{tenantId}/landing` | `Get` | [Chi tiết](#1-get-apipublictenantstenantidlanding) |

## 1. GET /api/public/tenants/{tenantId}/landing

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PublicLandingController`. Luồng được xử lý bởi `GetPublicLandingContentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/public/tenants/{tenantId:guid}/landing` |
| URL service (Compose Development) | `http://localhost:5401/api/public/tenants/{tenantId}/landing` |
| URL Gateway | `http://localhost:5001/community-event/api/public/tenants/{tenantId}/landing` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/public/tenants/11111111-1111-4111-8111-111111111111/landing?events=0&articles=0 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/public/tenants/{tenantId:guid}/landing` |
| `events` | query | `integer` | Default: `0` | Xem Validation |
| `articles` | query | `integer` | Default: `0` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PublicLandingContent` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "events": [
    {
      "eventId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "venueName": null,
      "addressText": null,
      "online": false,
      "paymentRequired": false,
      "registrationOpen": false
    }
  ],
  "articles": [
    {
      "articleId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "summary": null,
      "publishedAt": "2026-11-22T09:00:00+07:00",
      "coverObjectKey": null
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `events` | Trường `Events` của `PublicLandingContent` | `array<PublicEvent>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `events[].eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `events[].title` | Trường `Title` của `PublicLandingContent` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `events[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `events[].startsAt` | Trường `StartsAt` của `PublicLandingContent` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `events[].endsAt` | Trường `EndsAt` của `PublicLandingContent` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `events[].venueName` | Trường `VenueName` của `PublicLandingContent` | `string` | Cho phép null | Xem Validation | `null` |
| `events[].addressText` | Trường `AddressText` của `PublicLandingContent` | `string` | Cho phép null | Xem Validation | `null` |
| `events[].online` | Trường `Online` của `PublicLandingContent` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `events[].paymentRequired` | Trường `PaymentRequired` của `PublicLandingContent` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `events[].registrationOpen` | Trường `RegistrationOpen` của `PublicLandingContent` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `articles` | Trường `Articles` của `PublicLandingContent` | `array<PublicArticle>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `articles[].articleId` | Trường `ArticleId` của `PublicLandingContent` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `articles[].title` | Trường `Title` của `PublicLandingContent` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `articles[].summary` | Trường `Summary` của `PublicLandingContent` | `string` | Cho phép null | Xem Validation | `null` |
| `articles[].publishedAt` | Trường `PublishedAt` của `PublicLandingContent` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `articles[].coverObjectKey` | Trường `CoverObjectKey` của `PublicLandingContent` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |

### Activity Diagram

![Activity Diagram](diagrams/PublicLandingController-Get-95873e564bb7-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PublicLandingController.Get"]
    N1 --> N2
    N3["GetPublicLandingContentQueryHandler.Handle"]
    N2 --> N3
    N4["PublicLandingStore.ReadAsync"]
    N3 --> N4
    N5["PostgreSQL"]
    N4 --> N5
    N6["Trả HTTP 200"]
    N5 --> N6
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    End(("End"))
    N6 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PublicLandingController-Get-95873e564bb7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PublicLandingController | `Get` |
| GetPublicLandingContentQueryHandler | `Handle` |
| PublicLandingStore | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PublicLandingController
    participant P2 as GetPublicLandingContentQueryHandler
    participant P3 as PublicLandingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
