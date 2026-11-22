# PublicArticlesController

Community-Event — nội dung và sự kiện.
Nhóm API `PublicArticlesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/public/tenants/{tenantId}/articles` | `Get` | [Chi tiết](#1-get-apipublictenantstenantidarticles) |

## 1. GET /api/public/tenants/{tenantId}/articles

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PublicArticlesController`. Luồng được xử lý bởi `GetPublicArticlesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/public/tenants/{tenantId:guid}/articles` |
| URL service (Compose Development) | `http://localhost:5401/api/public/tenants/{tenantId}/articles` |
| URL Gateway | `http://localhost:5001/community-event/api/public/tenants/{tenantId}/articles` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/public/tenants/11111111-1111-4111-8111-111111111111/articles?page=1&pageSize=9 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/public/tenants/{tenantId:guid}/articles` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `9` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "articleId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "summary": null,
      "publishedAt": "2026-11-22T09:00:00+07:00",
      "coverObjectKey": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<PublicArticle>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].articleId` | Trường `ArticleId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].summary` | Trường `Summary` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].publishedAt` | Trường `PublishedAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].coverObjectKey` | Trường `CoverObjectKey` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |

### Activity Diagram

![Activity Diagram](diagrams/PublicArticlesController-Get-d0cc99122c06-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PublicArticlesController.Get"]
    N1 --> N2
    N3["GetPublicArticlesQueryHandler.Handle"]
    N2 --> N3
    N4["PublicLandingStore.ArticlesAsync"]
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

![Sequence Diagram](diagrams/PublicArticlesController-Get-d0cc99122c06-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PublicArticlesController | `Get` |
| GetPublicArticlesQueryHandler | `Handle` |
| PublicLandingStore | `ArticlesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PublicArticlesController
    participant P2 as GetPublicArticlesQueryHandler
    participant P3 as PublicLandingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ArticlesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
