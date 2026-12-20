# ArticleWorkspaceController

Community-Event — nội dung và sự kiện.
Nhóm API `ArticleWorkspaceController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/tenants/{tenantId}/articles/uploads` | `Upload` | [Chi tiết](#1-post-apitenantstenantidarticlesuploads) |
| 2 | `GET` | `/api/tenants/{tenantId}/articles/uploads/{fileId}` | `Draft` | [Chi tiết](#2-get-apitenantstenantidarticlesuploadsfileid) |
| 3 | `GET` | `/api/tenants/{tenantId}/articles/{articleId}/files/{fileId}` | `File` | [Chi tiết](#3-get-apitenantstenantidarticlesarticleidfilesfileid) |
| 4 | `POST` | `/api/tenants/{tenantId}/articles/{articleId}/restore` | `Restore` | [Chi tiết](#4-post-apitenantstenantidarticlesarticleidrestore) |
| 5 | `DELETE` | `/api/tenants/{tenantId}/articles/{articleId}` | `Delete` | [Chi tiết](#5-delete-apitenantstenantidarticlesarticleid) |
| 6 | `GET` | `/api/tenants/{tenantId}/articles/{articleId}/revisions` | `Revisions` | [Chi tiết](#6-get-apitenantstenantidarticlesarticleidrevisions) |
| 7 | `GET` | `/api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}` | `Revision` | [Chi tiết](#7-get-apitenantstenantidarticlesarticleidrevisionsrevisionid) |
| 8 | `GET` | `/api/tenants/{tenantId}/articles/{articleId}/statistics` | `Statistics` | [Chi tiết](#8-get-apitenantstenantidarticlesarticleidstatistics) |
| 9 | `GET` | `/api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}/files/{fileId}` | `RevisionFile` | [Chi tiết](#9-get-apitenantstenantidarticlesarticleidrevisionsrevisionidfilesfileid) |

## 1. POST /api/tenants/{tenantId}/articles/uploads

Action: `Upload`.

### Overview

Thực hiện thao tác `Upload` của `ArticleWorkspaceController`. Luồng được xử lý bởi `UploadArticleFileCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/uploads` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/uploads` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/uploads` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 10600000 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/articles/uploads HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/uploads` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `file` | Field form-data | `file` | Theo binding | Xem Validation | `example.png` |

### Response sample

Schema `ArticleFileView` (ví dụ):
```json
{
  "fileId": "11111111-1111-4111-8111-111111111111",
  "fileName": "Ví dụ",
  "contentType": "Ví dụ",
  "size": 1,
  "mediaType": "IMAGE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `fileId` | Trường `FileId` của `ArticleFileView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `ArticleFileView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `mediaType` | Trường `MediaType` của `ArticleFileView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticleWorkspaceController-Upload-6c138c881200-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.Upload"]
    N1 --> N2
    N3["UploadArticleFileCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticleWorkspaceController-Upload-6c138c881200-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `Upload` |
| UploadArticleFileCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as UploadArticleFileCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Upload
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/tenants/{tenantId}/articles/uploads/{fileId}

Action: `Draft`.

### Overview

Đọc/tra cứu thao tác `Draft` của `ArticleWorkspaceController`. Luồng được xử lý bởi `GetDraftArticleFileQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/uploads/{fileId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/uploads/{fileId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/uploads/{fileId}` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles/uploads/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/uploads/{fileId:guid}` |
| `fileId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/uploads/{fileId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ArticleFileDownload` (ví dụ):
```json
{
  "fileName": "Ví dụ",
  "contentType": "Ví dụ",
  "content": "AQID"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `ArticleFileDownload` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `ArticleFileDownload` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticleWorkspaceController-Draft-bbf846415ee1-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.Draft"]
    N1 --> N2
    N3["GetDraftArticleFileQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ArticleWorkspaceStore.OwnFileAsync"]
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

![Sequence Diagram](diagrams/ArticleWorkspaceController-Draft-bbf846415ee1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `Draft` |
| GetDraftArticleFileQueryHandler | `Handle` |
| ArticleWorkspaceStore | `OwnFileAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as GetDraftArticleFileQueryHandler
    participant P3 as ArticleWorkspaceStore
    participant P4 as PostgreSQL
    P0->>P1: GET Draft
    P1->>P2: Handle
    P2->>P3: OwnFileAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/tenants/{tenantId}/articles/{articleId}/files/{fileId}

Action: `File`.

### Overview

Đọc/tra cứu thao tác `File` của `ArticleWorkspaceController`. Luồng được xử lý bởi `DownloadArticleFileQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/files/{fileId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/files/{fileId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/files/{fileId}` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/files/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/files/{fileId:guid}` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/files/{fileId:guid}` |
| `fileId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/files/{fileId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ArticleFileDownload` (ví dụ):
```json
{
  "fileName": "Ví dụ",
  "contentType": "Ví dụ",
  "content": "AQID"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `ArticleFileDownload` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `ArticleFileDownload` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticleWorkspaceController-File-29ef4e65f2b1-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.File"]
    N1 --> N2
    N3["DownloadArticleFileQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ReadArticleQueryHandler.Handle"]
    N4 --> N5
    N6["ContentStore.FindArticleAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/ArticleWorkspaceController-File-29ef4e65f2b1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `File` |
| DownloadArticleFileQueryHandler | `Handle` |
| ReadArticleQueryHandler | `Handle` |
| ContentStore | `FindArticleAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as DownloadArticleFileQueryHandler
    participant P3 as ReadArticleQueryHandler
    participant P4 as ContentStore
    participant P5 as PostgreSQL
    P0->>P1: GET File
    P1->>P2: Handle
    P2->>P3: Handle
    P3->>P4: FindArticleAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/tenants/{tenantId}/articles/{articleId}/restore

Action: `Restore`.

### Overview

Thực hiện thao tác `Restore` của `ArticleWorkspaceController`. Luồng được xử lý bởi `RestoreArticleCommand`.

Bài `ARCHIVED` trở lại `PUBLISHED` với nội dung hiện tại, kể cả phần đã sửa trong lúc lưu trữ; giữ `publishedAt` và không gửi lại thông báo.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/restore` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/restore` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/restore` |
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
POST /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/restore HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/restore` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/restore` |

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

![Activity Diagram](diagrams/ArticleWorkspaceController-Restore-aa1ccffd1430-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.Restore"]
    N1 --> N2
    N3["RestoreArticleCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticleWorkspaceController-Restore-aa1ccffd1430-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `Restore` |
| RestoreArticleCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as RestoreArticleCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: POST Restore
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. DELETE /api/tenants/{tenantId}/articles/{articleId}

Action: `Delete`.

### Overview

Xóa/thu hồi thao tác `Delete` của `ArticleWorkspaceController`. Luồng được xử lý bởi `DeleteArticleCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_MANAGE` |

### Request sample

```http
DELETE /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111?version=1 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}` |
| `version` | query | `integer (int64)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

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
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticleWorkspaceController-Delete-f2e7baae0221-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.Delete"]
    N1 --> N2
    N3["DeleteArticleCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/ArticleWorkspaceController-Delete-f2e7baae0221-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `Delete` |
| DeleteArticleCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as DeleteArticleCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: DELETE Delete
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 6. GET /api/tenants/{tenantId}/articles/{articleId}/revisions

Action: `Revisions`.

### Overview

Đọc/tra cứu thao tác `Revisions` của `ArticleWorkspaceController`. Luồng được xử lý bởi `GetArticleRevisionsQuery`.

Trả một trang 20 phiên bản trước, mới nhất trước, kèm `totalCount` để biết chính xác số trang (bài có đúng 20 hoặc 40 phiên bản không sinh thêm trang trống). `page` từ 1 đến 10.000.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/revisions` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/revisions` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/revisions?page=1 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions` |
| `page` | query | `integer` | Default: `1` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult<ArticleRevisionSummary>` (ví dụ):
```json
{
  "items": [
    {
      "revisionId": "11111111-1111-4111-8111-111111111111",
      "version": 1,
      "savedAt": "2026-11-22T09:00:00+07:00",
      "editedByAccountId": "11111111-1111-4111-8111-111111111111"
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 20
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Phiên bản của trang, mới nhất trước | `array<ArticleRevisionSummary>` | Không nullable theo kiểu | Tối đa 20 phần tử | `[…]` |
| `items[].revisionId` | ID phiên bản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].version` | Phiên bản của bài trước lần sửa | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].savedAt` | Thời điểm lưu phiên bản | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].editedByAccountId` | Tài khoản thực hiện lần sửa | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `totalCount` | Tổng số phiên bản của bài | `integer (int64)` | Không nullable theo kiểu | Số trang = ceil(totalCount / pageSize) | `1` |
| `page` | Trang hiện tại | `integer` | Không nullable theo kiểu | Từ 1 | `1` |
| `pageSize` | Số phiên bản mỗi trang | `integer` | Không nullable theo kiểu | Luôn 20 | `20` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticleWorkspaceController-Revisions-5c0a79837afc-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.Revisions"]
    N1 --> N2
    N3["GetArticleRevisionsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ReadArticleQueryHandler.Handle"]
    N4 --> N5
    N6["ContentStore.FindArticleAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/ArticleWorkspaceController-Revisions-5c0a79837afc-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `Revisions` |
| GetArticleRevisionsQueryHandler | `Handle` |
| ReadArticleQueryHandler | `Handle` |
| ContentStore | `FindArticleAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as GetArticleRevisionsQueryHandler
    participant P3 as ReadArticleQueryHandler
    participant P4 as ContentStore
    participant P5 as PostgreSQL
    P0->>P1: GET Revisions
    P1->>P2: Handle
    P2->>P3: Handle
    P3->>P4: FindArticleAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. GET /api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}

Action: `Revision`.

### Overview

Đọc/tra cứu thao tác `Revision` của `ArticleWorkspaceController`. Luồng được xử lý bởi `GetArticleRevisionQuery`.

Trả đầy đủ nội dung bài tại phiên bản đó (`content`: tiêu đề, tóm tắt, nội dung, phạm vi, trạng thái, ảnh bìa và `media`). Ảnh và tệp của phiên bản tải qua mục 9, kể cả tệp đã bị gỡ ở lần sửa sau.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/revisions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}` |
| `revisionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ArticleRevisionView` (ví dụ):
```json
{
  "revisionId": "11111111-1111-4111-8111-111111111111",
  "version": 1,
  "savedAt": "2026-11-22T09:00:00+07:00",
  "editedByAccountId": "11111111-1111-4111-8111-111111111111",
  "content": {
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `revisionId` | Trường `RevisionId` của `ArticleRevisionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `version` | Trường `Version` của `ArticleRevisionView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `savedAt` | Trường `SavedAt` của `ArticleRevisionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `editedByAccountId` | Trường `EditedByAccountId` của `ArticleRevisionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `content` | Trường `Content` của `ArticleRevisionView` | `ArticleResponse` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `content.articleId` | Trường `ArticleId` của `ArticleRevisionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `content.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `content.title` | Trường `Title` của `ArticleRevisionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content.summary` | Trường `Summary` của `ArticleRevisionView` | `string` | Cho phép null | Xem Validation | `null` |
| `content.body` | Trường `Body` của `ArticleRevisionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `ARCHIVED` | `"PUBLISHED"` |
| `content.visibility` | Trường `Visibility` của `ArticleRevisionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `content.media` | Trường `Media` của `ArticleRevisionView` | `array<MediaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `content.media[].articleMediaId` | Trường `ArticleMediaId` của `ArticleRevisionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `content.media[].mediaType` | Trường `MediaType` của `ArticleRevisionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `IMAGE`, `FILE`, `VIDEO_LINK` | `"IMAGE"` |
| `content.media[].fileName` | Tên file | `string` | Cho phép null | Xem Validation | `null` |
| `content.media[].objectKey` | Trường `ObjectKey` của `ArticleRevisionView` | `string` | Cho phép null | Xem Validation | `null` |
| `content.media[].externalUrl` | Trường `ExternalUrl` của `ArticleRevisionView` | `string` | Cho phép null | Xem Validation | `null` |
| `content.media[].sortOrder` | Trường `SortOrder` của `ArticleRevisionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `content.authorAccountId` | Trường `AuthorAccountId` của `ArticleRevisionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `content.publishedAt` | Trường `PublishedAt` của `ArticleRevisionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `content.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `content.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `content.version` | Trường `Version` của `ArticleRevisionView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `content.bodyFormat` | Trường `BodyFormat` của `ArticleRevisionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content.coverObjectKey` | Trường `CoverObjectKey` của `ArticleRevisionView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticleWorkspaceController-Revision-d857689f66aa-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.Revision"]
    N1 --> N2
    N3["GetArticleRevisionQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ReadArticleQueryHandler.Handle"]
    N4 --> N5
    N6["ContentStore.FindArticleAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/ArticleWorkspaceController-Revision-d857689f66aa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `Revision` |
| GetArticleRevisionQueryHandler | `Handle` |
| ReadArticleQueryHandler | `Handle` |
| ContentStore | `FindArticleAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as GetArticleRevisionQueryHandler
    participant P3 as ReadArticleQueryHandler
    participant P4 as ContentStore
    participant P5 as PostgreSQL
    P0->>P1: GET Revision
    P1->>P2: Handle
    P2->>P3: Handle
    P3->>P4: FindArticleAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. GET /api/tenants/{tenantId}/articles/{articleId}/statistics

Action: `Statistics`.

### Overview

Đọc/tra cứu thao tác `Statistics` của `ArticleWorkspaceController`. Luồng được xử lý bởi `GetArticleStatisticsQuery`.

Trả số tài khoản đã mở bài và lần đọc gần nhất. Lượt đọc chỉ được ghi nhận khi doanh nghiệp mở bài trên ứng dụng di động (`POST /content/feed/{articleId}/read`); Web không ghi nhận. Mỗi tài khoản tính một lần. Không có tỷ lệ theo số hội viên: người đọc là mọi tài khoản được phép mở bài, không cùng nhóm với số chủ doanh nghiệp hội viên hiện tại.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/statistics` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/statistics` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/statistics` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/statistics HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/statistics` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/statistics` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ArticleStatistics` (ví dụ):
```json
{
  "uniqueReaders": 1,
  "lastReadAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `uniqueReaders` | Trường `UniqueReaders` của `ArticleStatistics` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastReadAt` | Trường `LastReadAt` của `ArticleStatistics` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ArticleWorkspaceController-Statistics-ad00f356ad5e-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.Statistics"]
    N1 --> N2
    N3["GetArticleStatisticsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ReadArticleQueryHandler.Handle"]
    N4 --> N5
    N6["ContentStore.FindArticleAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/ArticleWorkspaceController-Statistics-ad00f356ad5e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `Statistics` |
| GetArticleStatisticsQueryHandler | `Handle` |
| ReadArticleQueryHandler | `Handle` |
| ContentStore | `FindArticleAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as GetArticleStatisticsQueryHandler
    participant P3 as ReadArticleQueryHandler
    participant P4 as ContentStore
    participant P5 as PostgreSQL
    P0->>P1: GET Statistics
    P1->>P2: Handle
    P2->>P3: Handle
    P3->>P4: FindArticleAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. GET /api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}/files/{fileId}

Action: `RevisionFile`.

### Overview

Tải ảnh hoặc tệp mà một phiên bản lịch sử của bài liệt kê, kể cả tệp đã bị gỡ ở lần sửa sau. Web dùng API này khi mở một phiên bản trong popup Lịch sử chỉnh sửa để hiện ảnh bìa, ảnh trong bài và tệp đính kèm của phiên bản đó.

Cùng quyền với đọc phiên bản (mục 7): người quản lý/đọc tin tức của đúng hiệp hội. Chỉ phục vụ tệp `IMAGE`/`FILE` có trong `media` của phiên bản (so khớp mã tệp không phân biệt hoa thường); tệp khác trả 404. Tệp còn được giữ chừng nào còn phiên bản lịch sử liệt kê nó (tiến trình dọn tệp không xóa).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}/files/{fileId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}/files/{fileId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/articles/{articleId}/revisions/{revisionId}/files/{fileId}` |
| Xác thực / permission | Bearer token của người dùng; quyền kiểm tra trong handler (bảng dưới). |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_CONTENT_READ` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/articles/11111111-1111-4111-8111-111111111111/revisions/11111111-1111-4111-8111-111111111111/files/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}/files/{fileId:guid}` |
| `articleId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}/files/{fileId:guid}` |
| `revisionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}/files/{fileId:guid}` |
| `fileId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/articles/{articleId:guid}/revisions/{revisionId:guid}/files/{fileId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ArticleFileDownload` (ví dụ):
```json
{
  "fileName": "quy-che-2025.pdf",
  "contentType": "application/pdf",
  "content": "JVBERi0="
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `fileName` | Tên tệp khi tải xuống (header `Content-Disposition`) | `string` | Không nullable theo kiểu | Tối đa 200 ký tự | `"quy-che-2025.pdf"` |
| `contentType` | Kiểu nội dung của tệp (header `Content-Type`) | `string` | Không nullable theo kiểu | Ảnh PNG/JPEG/WebP hoặc tài liệu PDF/DOCX/XLSX | `"application/pdf"` |
| `content` | Nội dung tệp | `binary` | Không nullable theo kiểu | Tối đa 10 MiB | `"JVBERi0="` |

Thực tế API trả nội dung tệp nhị phân (không phải JSON) với `Content-Type` của tệp, `Content-Disposition` chứa tên tệp và `X-Content-Type-Options: nosniff`; bảng trên mô tả DTO nội bộ. Response không được cache.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | `UnauthenticatedException` | Chưa đăng nhập. |
| 403 | `ForbiddenException` | Không có quyền đọc tin tức của hiệp hội. |
| 404 | `NotFoundException` | Không có bài viết, không có phiên bản này của bài, phiên bản không liệt kê tệp, hoặc tệp không còn trong kho. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Not Found"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ArticleWorkspaceController-RevisionFile-7768d8e7b3da-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["ArticleWorkspaceController.RevisionFile"]
    N1 --> N2
    N3["GetArticleRevisionFileQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["ReadArticleQuery (quyền quản lý)"]
    N4 --> N5
    N6["ArticleWorkspaceStore.RevisionAsync"]
    N5 --> N6
    N7["Kiểm tra tệp có trong media của phiên bản"]
    N6 --> N7
    N8["ArticleWorkspaceStore.FileAsync + kho tệp riêng"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/ArticleWorkspaceController-RevisionFile-7768d8e7b3da-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ArticleWorkspaceController | `RevisionFile` |
| GetArticleRevisionFileQueryHandler | `Handle` |
| ArticleWorkspaceStore | `RevisionAsync` |
| ArticleWorkspaceStore | `FileAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ArticleWorkspaceController
    participant P2 as GetArticleRevisionFileQueryHandler
    participant P3 as ArticleWorkspaceStore
    participant P4 as PostgreSQL
    participant P5 as PrivateFileStorage
    P0->>P1: GET RevisionFile
    P1->>P2: Handle
    P2->>P3: RevisionAsync
    P3->>P4: Đọc snapshot phiên bản
    P3-->>P2: Phiên bản và media
    P2->>P3: FileAsync
    P3->>P5: ReadAsync (kiểm checksum)
    P5-->>P3: Nội dung tệp
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200 (tệp)
```

</details>
