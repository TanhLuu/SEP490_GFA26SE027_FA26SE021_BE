# ArticlesController

Community-Event — nội dung và sự kiện.
Nhóm API `ArticlesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/tenants/{tenantId}/articles` | `Create` | [Chi tiết](#1-post-apitenantstenantidarticles) |
| 2 | `GET` | `/api/tenants/{tenantId}/articles` | `List` | [Chi tiết](#2-get-apitenantstenantidarticles) |
| 3 | `GET` | `/api/tenants/{tenantId}/articles/{articleId}` | `Get` | [Chi tiết](#3-get-apitenantstenantidarticlesarticleid) |
| 4 | `PUT` | `/api/tenants/{tenantId}/articles/{articleId}` | `Update` | [Chi tiết](#4-put-apitenantstenantidarticlesarticleid) |
| 5 | `POST` | `/api/tenants/{tenantId}/articles/{articleId}/publish` | `Publish` | [Chi tiết](#5-post-apitenantstenantidarticlesarticleidpublish) |
| 6 | `POST` | `/api/tenants/{tenantId}/articles/{articleId}/duplicate` | `Duplicate` | [Chi tiết](#6-post-apitenantstenantidarticlesarticleidduplicate) |
| 7 | `POST` | `/api/tenants/{tenantId}/articles/{articleId}/archive` | `Archive` | [Chi tiết](#7-post-apitenantstenantidarticlesarticleidarchive) |

## 1. POST /api/tenants/{tenantId}/articles

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `ArticlesController`. Luồng được xử lý bởi `CreateArticleCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/articles HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles` |

Body `request` — `ArticleWriteRequest`:
```json
{
  "title": "Ví dụ",
  "body": "Ví dụ",
  "visibility": "PUBLIC",
  "summary": null,
  "media": [
    {
      "mediaType": "IMAGE",
      "fileName": null,
      "objectKey": null,
      "externalUrl": null,
      "sortOrder": 1
    }
  ],
  "bodyFormat": "Ví dụ",
  "coverObjectKey": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `ArticleWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `body` | Trường `Body` của `ArticleWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `visibility` | Trường `Visibility` của `ArticleWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `summary` | Trường `Summary` của `ArticleWriteRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `media` | Trường `Media` của `ArticleWriteRequest` | `array<MediaMetadata>` | Cho phép null | Xem Validation | `[{"mediaType":"IMAGE","fileName":null,"objectKey":null,"externalUrl":null,"sortOrder":1}]` |
| `media[].mediaType` | Trường `MediaType` của `ArticleWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `media[].objectKey` | Trường `ObjectKey` của `ArticleWriteRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].externalUrl` | Trường `ExternalUrl` của `ArticleWriteRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].sortOrder` | Trường `SortOrder` của `ArticleWriteRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `bodyFormat` | Trường `BodyFormat` của `ArticleWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `coverObjectKey` | Trường `CoverObjectKey` của `ArticleWriteRequest` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `ArticleResponse` (ví dụ):
```json
{
  "articleId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "summary": null,
  "body": "Ví dụ",
  "status": "PUBLISHED",
  "visibility": "PUBLIC",
  "media": [
    {
      "articleMediaId": "11111111-1111-4111-8111-111111111111",
      "mediaType": "IMAGE",
      "fileName": null,
      "objectKey": null,
      "externalUrl": null,
      "sortOrder": 1
    }
  ],
  "authorAccountId": "11111111-1111-4111-8111-111111111111",
  "publishedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "bodyFormat": "Ví dụ",
  "coverObjectKey": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `articleId` | Trường `ArticleId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `summary` | Trường `Summary` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `body` | Trường `Body` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `visibility` | Trường `Visibility` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `media` | Trường `Media` của `ArticleResponse` | `array<MediaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `media[].articleMediaId` | Trường `ArticleMediaId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `media[].mediaType` | Trường `MediaType` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `media[].objectKey` | Trường `ObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].externalUrl` | Trường `ExternalUrl` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].sortOrder` | Trường `SortOrder` của `ArticleResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `authorAccountId` | Trường `AuthorAccountId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `publishedAt` | Trường `PublishedAt` của `ArticleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `ArticleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `bodyFormat` | Trường `BodyFormat` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `coverObjectKey` | Trường `CoverObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticlesController-Create-23cc43484be3-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticlesController.Create"]
    N1 --> N2
    N3["CreateArticleCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticlesController-Create-23cc43484be3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticlesController | `Create` |
| CreateArticleCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticlesController
    participant P2 as CreateArticleCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 2. GET /api/tenants/{tenantId}/articles

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `ArticlesController`. Luồng được xử lý bởi `GetArticlesQuery`.

Danh sách quản lý gồm mọi trạng thái, sắp xếp theo `createdAt` mới nhất. `search` tìm trong tiêu đề, không phân biệt dấu tiếng Việt, chữ hoa/thường và khoảng trắng; lọc trong SQL trước khi đếm và phân trang.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles?page=1&pageSize=1 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles` |
| `page` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `pageSize` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `search` | query | `string` | Cho phép null | Tối đa 200 ký tự; tìm trong tiêu đề, không phân biệt dấu tiếng Việt (Đ/đ = d), chữ hoa/thường và khoảng trắng |
| `status` | query | `string` | Cho phép null | Xem Validation |
| `visibility` | query | `string` | Cho phép null | Xem Validation |
| `publishedFrom` | query | `string (ISO-8601)` | Cho phép null | Xem Validation |
| `publishedTo` | query | `string (ISO-8601)` | Cho phép null | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "articleId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "summary": null,
      "status": "PUBLISHED",
      "visibility": "PUBLIC",
      "publishedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "version": 1,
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
| `items` | Danh sách kết quả | `array<ArticleSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].articleId` | Trường `ArticleId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].summary` | Trường `Summary` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `items[].visibility` | Trường `Visibility` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `items[].publishedAt` | Trường `PublishedAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].version` | Trường `Version` của `PageResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].coverObjectKey` | Trường `CoverObjectKey` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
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

![Activity Diagram](diagrams/ArticlesController-List-cd6dffd88201-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticlesController.List"]
    N1 --> N2
    N3["GetArticlesQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ContentStore.ArticlesAsync"]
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

![Sequence Diagram](diagrams/ArticlesController-List-cd6dffd88201-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticlesController | `List` |
| GetArticlesQueryHandler | `Handle` |
| ContentStore | `ArticlesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticlesController
    participant P2 as GetArticlesQueryHandler
    participant P3 as ContentStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: ArticlesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/tenants/{tenantId}/articles/{articleId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `ArticlesController`. Luồng được xử lý bởi `GetArticleQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ArticleResponse` (ví dụ):
```json
{
  "articleId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "summary": null,
  "body": "Ví dụ",
  "status": "PUBLISHED",
  "visibility": "PUBLIC",
  "media": [
    {
      "articleMediaId": "11111111-1111-4111-8111-111111111111",
      "mediaType": "IMAGE",
      "fileName": null,
      "objectKey": null,
      "externalUrl": null,
      "sortOrder": 1
    }
  ],
  "authorAccountId": "11111111-1111-4111-8111-111111111111",
  "publishedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "bodyFormat": "Ví dụ",
  "coverObjectKey": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `articleId` | Trường `ArticleId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `summary` | Trường `Summary` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `body` | Trường `Body` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `visibility` | Trường `Visibility` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `media` | Trường `Media` của `ArticleResponse` | `array<MediaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `media[].articleMediaId` | Trường `ArticleMediaId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `media[].mediaType` | Trường `MediaType` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `media[].objectKey` | Trường `ObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].externalUrl` | Trường `ExternalUrl` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].sortOrder` | Trường `SortOrder` của `ArticleResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `authorAccountId` | Trường `AuthorAccountId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `publishedAt` | Trường `PublishedAt` của `ArticleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `ArticleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `bodyFormat` | Trường `BodyFormat` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `coverObjectKey` | Trường `CoverObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |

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

![Activity Diagram](diagrams/ArticlesController-Get-8a78281253bc-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticlesController.Get"]
    N1 --> N2
    N3["GetArticleQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ContentStore.FindArticleAsync"]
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

![Sequence Diagram](diagrams/ArticlesController-Get-8a78281253bc-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticlesController | `Get` |
| GetArticleQueryHandler | `Handle` |
| ContentStore | `FindArticleAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticlesController
    participant P2 as GetArticleQueryHandler
    participant P3 as ContentStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: FindArticleAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. PUT /api/tenants/{tenantId}/articles/{articleId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `ArticlesController`. Luồng được xử lý bởi `UpdateArticleCommand`.

Sửa được bài `DRAFT`, `PUBLISHED` và `ARCHIVED`; trạng thái giữ nguyên. Bài lưu trữ vẫn ẩn với hội viên trong lúc sửa và chỉ hiển thị lại khi được khôi phục. Mỗi lần sửa lưu phiên bản trước vào lịch sử và không gửi lại thông báo.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
PUT /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |

Body `request` — `ArticleUpdateRequest`:
```json
{
  "version": 1,
  "content": {
    "title": "Ví dụ",
    "body": "Ví dụ",
    "visibility": "PUBLIC",
    "summary": null,
    "media": [
      {
        "mediaType": "IMAGE",
        "fileName": null,
        "objectKey": null,
        "externalUrl": null,
        "sortOrder": 1
      }
    ],
    "bodyFormat": "Ví dụ",
    "coverObjectKey": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `ArticleUpdateRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `content` | Trường `Content` của `ArticleUpdateRequest` | `ArticleWriteRequest` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `content.title` | Trường `Title` của `ArticleUpdateRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content.body` | Trường `Body` của `ArticleUpdateRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content.visibility` | Trường `Visibility` của `ArticleUpdateRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `content.summary` | Trường `Summary` của `ArticleUpdateRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `content.media` | Trường `Media` của `ArticleUpdateRequest` | `array<MediaMetadata>` | Cho phép null | Xem Validation | `[{"mediaType":"IMAGE","fileName":null,"objectKey":null,"externalUrl":null,"sortOrder":1}]` |
| `content.media[].mediaType` | Trường `MediaType` của `ArticleUpdateRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `content.media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `content.media[].objectKey` | Trường `ObjectKey` của `ArticleUpdateRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `content.media[].externalUrl` | Trường `ExternalUrl` của `ArticleUpdateRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `content.media[].sortOrder` | Trường `SortOrder` của `ArticleUpdateRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `content.bodyFormat` | Trường `BodyFormat` của `ArticleUpdateRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content.coverObjectKey` | Trường `CoverObjectKey` của `ArticleUpdateRequest` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `ArticleResponse` (ví dụ):
```json
{
  "articleId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "summary": null,
  "body": "Ví dụ",
  "status": "PUBLISHED",
  "visibility": "PUBLIC",
  "media": [
    {
      "articleMediaId": "11111111-1111-4111-8111-111111111111",
      "mediaType": "IMAGE",
      "fileName": null,
      "objectKey": null,
      "externalUrl": null,
      "sortOrder": 1
    }
  ],
  "authorAccountId": "11111111-1111-4111-8111-111111111111",
  "publishedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "bodyFormat": "Ví dụ",
  "coverObjectKey": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `articleId` | Trường `ArticleId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `summary` | Trường `Summary` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `body` | Trường `Body` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `visibility` | Trường `Visibility` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `media` | Trường `Media` của `ArticleResponse` | `array<MediaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `media[].articleMediaId` | Trường `ArticleMediaId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `media[].mediaType` | Trường `MediaType` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `media[].objectKey` | Trường `ObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].externalUrl` | Trường `ExternalUrl` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].sortOrder` | Trường `SortOrder` của `ArticleResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `authorAccountId` | Trường `AuthorAccountId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `publishedAt` | Trường `PublishedAt` của `ArticleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `ArticleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `bodyFormat` | Trường `BodyFormat` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `coverObjectKey` | Trường `CoverObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | `version` không khớp phiên bản hiện tại của bài viết. |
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

![Activity Diagram](diagrams/ArticlesController-Update-95aaed5faf54-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticlesController.Update"]
    N1 --> N2
    N3["UpdateArticleCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticlesController-Update-95aaed5faf54-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticlesController | `Update` |
| UpdateArticleCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticlesController
    participant P2 as UpdateArticleCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/tenants/{tenantId}/articles/{articleId}/publish

Action: `Publish`.

### Overview

Thực hiện thao tác `Publish` của `ArticlesController`. Luồng được xử lý bởi `PublishArticleCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/publish` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/publish` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/publish` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/publish HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/publish` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/publish` |

Body `request` — `ArticleTransitionRequest`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `ArticleTransitionRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `ArticleResponse` (ví dụ):
```json
{
  "articleId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "summary": null,
  "body": "Ví dụ",
  "status": "PUBLISHED",
  "visibility": "PUBLIC",
  "media": [
    {
      "articleMediaId": "11111111-1111-4111-8111-111111111111",
      "mediaType": "IMAGE",
      "fileName": null,
      "objectKey": null,
      "externalUrl": null,
      "sortOrder": 1
    }
  ],
  "authorAccountId": "11111111-1111-4111-8111-111111111111",
  "publishedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "bodyFormat": "Ví dụ",
  "coverObjectKey": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `articleId` | Trường `ArticleId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `summary` | Trường `Summary` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `body` | Trường `Body` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `visibility` | Trường `Visibility` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `media` | Trường `Media` của `ArticleResponse` | `array<MediaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `media[].articleMediaId` | Trường `ArticleMediaId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `media[].mediaType` | Trường `MediaType` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `media[].objectKey` | Trường `ObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].externalUrl` | Trường `ExternalUrl` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].sortOrder` | Trường `SortOrder` của `ArticleResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `authorAccountId` | Trường `AuthorAccountId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `publishedAt` | Trường `PublishedAt` của `ArticleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `ArticleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `bodyFormat` | Trường `BodyFormat` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `coverObjectKey` | Trường `CoverObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticlesController-Publish-7173f49a07d6-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticlesController.Publish"]
    N1 --> N2
    N3["PublishArticleCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticlesController-Publish-7173f49a07d6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticlesController | `Publish` |
| PublishArticleCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticlesController
    participant P2 as PublishArticleCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Publish
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/tenants/{tenantId}/articles/{articleId}/duplicate

Action: `Duplicate`.

### Overview

Mục đích: A new draft copied from the article, to publish edited content as a new article.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/duplicate` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/duplicate` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/duplicate` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/duplicate HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/duplicate` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/duplicate` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ArticleResponse` (ví dụ):
```json
{
  "articleId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "summary": null,
  "body": "Ví dụ",
  "status": "PUBLISHED",
  "visibility": "PUBLIC",
  "media": [
    {
      "articleMediaId": "11111111-1111-4111-8111-111111111111",
      "mediaType": "IMAGE",
      "fileName": null,
      "objectKey": null,
      "externalUrl": null,
      "sortOrder": 1
    }
  ],
  "authorAccountId": "11111111-1111-4111-8111-111111111111",
  "publishedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "bodyFormat": "Ví dụ",
  "coverObjectKey": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `articleId` | Trường `ArticleId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `summary` | Trường `Summary` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `body` | Trường `Body` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `visibility` | Trường `Visibility` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `media` | Trường `Media` của `ArticleResponse` | `array<MediaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `media[].articleMediaId` | Trường `ArticleMediaId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `media[].mediaType` | Trường `MediaType` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `media[].objectKey` | Trường `ObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].externalUrl` | Trường `ExternalUrl` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].sortOrder` | Trường `SortOrder` của `ArticleResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `authorAccountId` | Trường `AuthorAccountId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `publishedAt` | Trường `PublishedAt` của `ArticleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `ArticleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `bodyFormat` | Trường `BodyFormat` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `coverObjectKey` | Trường `CoverObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticlesController-Duplicate-03781f43338c-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticlesController.Duplicate"]
    N1 --> N2
    N3["DuplicateArticleCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticlesController-Duplicate-03781f43338c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticlesController | `Duplicate` |
| DuplicateArticleCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticlesController
    participant P2 as DuplicateArticleCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Duplicate
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 7. POST /api/tenants/{tenantId}/articles/{articleId}/archive

Action: `Archive`.

### Overview

Thực hiện thao tác `Archive` của `ArticlesController`. Luồng được xử lý bởi `ArchiveArticleCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/archive` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/archive` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/archive` |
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
POST /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/archive HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/archive` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/archive` |

Body `request` — `ArticleTransitionRequest`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `ArticleTransitionRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `ArticleResponse` (ví dụ):
```json
{
  "articleId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "summary": null,
  "body": "Ví dụ",
  "status": "PUBLISHED",
  "visibility": "PUBLIC",
  "media": [
    {
      "articleMediaId": "11111111-1111-4111-8111-111111111111",
      "mediaType": "IMAGE",
      "fileName": null,
      "objectKey": null,
      "externalUrl": null,
      "sortOrder": 1
    }
  ],
  "authorAccountId": "11111111-1111-4111-8111-111111111111",
  "publishedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "bodyFormat": "Ví dụ",
  "coverObjectKey": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `articleId` | Trường `ArticleId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `summary` | Trường `Summary` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `body` | Trường `Body` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `visibility` | Trường `Visibility` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `media` | Trường `Media` của `ArticleResponse` | `array<MediaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `media[].articleMediaId` | Trường `ArticleMediaId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `media[].mediaType` | Trường `MediaType` của `ArticleResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `media[].objectKey` | Trường `ObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].externalUrl` | Trường `ExternalUrl` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `media[].sortOrder` | Trường `SortOrder` của `ArticleResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `authorAccountId` | Trường `AuthorAccountId` của `ArticleResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `publishedAt` | Trường `PublishedAt` của `ArticleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `ArticleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `bodyFormat` | Trường `BodyFormat` của `ArticleResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `coverObjectKey` | Trường `CoverObjectKey` của `ArticleResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ContentStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticlesController-Archive-dca77df27a33-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticlesController.Archive"]
    N1 --> N2
    N3["ArchiveArticleCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticlesController-Archive-dca77df27a33-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticlesController | `Archive` |
| ArchiveArticleCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticlesController
    participant P2 as ArchiveArticleCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Archive
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
