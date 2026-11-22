# EmailTemplatesController

Notification — email, thông báo và push.
Nhóm API `EmailTemplatesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/email-templates` | `List` | [Chi tiết](#1-get-apiadminemail-templates) |
| 2 | `GET` | `/api/admin/email-templates/{templateId}` | `Detail` | [Chi tiết](#2-get-apiadminemail-templatestemplateid) |
| 3 | `POST` | `/api/admin/email-templates/{templateId}/versions` | `Create` | [Chi tiết](#3-post-apiadminemail-templatestemplateidversions) |
| 4 | `POST` | `/api/admin/email-templates/{templateId}/versions/{versionId}/activate` | `Activate` | [Chi tiết](#4-post-apiadminemail-templatestemplateidversionsversionidactivate) |

## 1. GET /api/admin/email-templates

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `EmailTemplatesController`. Luồng được xử lý bởi `GetTemplatesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/email-templates` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-templates` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-templates` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/email-templates HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<TemplateView>` (ví dụ):
```json
[
  {
    "notificationTemplateId": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "status": "ACTIVE",
    "allowedPlaceholders": [
      "Ví dụ"
    ],
    "requiredPlaceholders": [
      "Ví dụ"
    ],
    "versions": [
      {
        "templateVersionId": "11111111-1111-4111-8111-111111111111",
        "versionNo": 1,
        "channel": "IN_APP",
        "subjectTemplate": null,
        "bodyTemplate": "Ví dụ",
        "isActive": true,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "activatedAt": null
      }
    ]
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].notificationTemplateId` | Trường `NotificationTemplateId` của `` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `[].allowedPlaceholders` | Trường `AllowedPlaceholders` của `` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `[].requiredPlaceholders` | Trường `RequiredPlaceholders` của `` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `[].versions` | Trường `Versions` của `` | `array<TemplateVersionView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].versions[].templateVersionId` | Trường `TemplateVersionId` của `` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].versions[].versionNo` | Trường `VersionNo` của `` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].versions[].channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `IN_APP`, `EMAIL`, `PUSH` | `"IN_APP"` |
| `[].versions[].subjectTemplate` | Trường `SubjectTemplate` của `` | `string` | Cho phép null | Xem Validation | `null` |
| `[].versions[].bodyTemplate` | Trường `BodyTemplate` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].versions[].isActive` | Trường `IsActive` của `` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `[].versions[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].versions[].activatedAt` | Trường `ActivatedAt` của `` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/EmailTemplatesController-List-f1254a9ff018-activity.svg)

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
    N3["EmailTemplatesController.List"]
    N2 --> N3
    N4["GetTemplatesQueryHandler.Handle"]
    N3 --> N4
    N5["EmailTemplateStore.ListAsync"]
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

![Sequence Diagram](diagrams/EmailTemplatesController-List-f1254a9ff018-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailTemplatesController | `List` |
| GetTemplatesQueryHandler | `Handle` |
| EmailTemplateStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailTemplatesController
    participant P2 as GetTemplatesQueryHandler
    participant P3 as EmailTemplateStore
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

## 2. GET /api/admin/email-templates/{templateId}

Action: `Detail`.

### Overview

Đọc/tra cứu thao tác `Detail` của `EmailTemplatesController`. Luồng được xử lý bởi `GetTemplateQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/email-templates/{templateId:guid}` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-templates/{templateId}` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-templates/{templateId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/email-templates/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `templateId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/email-templates/{templateId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TemplateView` (ví dụ):
```json
{
  "notificationTemplateId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "status": "ACTIVE",
  "allowedPlaceholders": [
    "Ví dụ"
  ],
  "requiredPlaceholders": [
    "Ví dụ"
  ],
  "versions": [
    {
      "templateVersionId": "11111111-1111-4111-8111-111111111111",
      "versionNo": 1,
      "channel": "IN_APP",
      "subjectTemplate": null,
      "bodyTemplate": "Ví dụ",
      "isActive": true,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "activatedAt": null
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `notificationTemplateId` | Trường `NotificationTemplateId` của `TemplateView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `allowedPlaceholders` | Trường `AllowedPlaceholders` của `TemplateView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `requiredPlaceholders` | Trường `RequiredPlaceholders` của `TemplateView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `versions` | Trường `Versions` của `TemplateView` | `array<TemplateVersionView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `versions[].templateVersionId` | Trường `TemplateVersionId` của `TemplateView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `versions[].versionNo` | Trường `VersionNo` của `TemplateView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `versions[].channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `IN_APP`, `EMAIL`, `PUSH` | `"IN_APP"` |
| `versions[].subjectTemplate` | Trường `SubjectTemplate` của `TemplateView` | `string` | Cho phép null | Xem Validation | `null` |
| `versions[].bodyTemplate` | Trường `BodyTemplate` của `TemplateView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `versions[].isActive` | Trường `IsActive` của `TemplateView` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `versions[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `versions[].activatedAt` | Trường `ActivatedAt` của `TemplateView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `EMAIL_TEMPLATE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "EMAIL_TEMPLATE_NOT_FOUND",
  "code": "EMAIL_TEMPLATE_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EmailTemplatesController-Detail-435641784540-activity.svg)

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
    N3["EmailTemplatesController.Detail"]
    N2 --> N3
    N4["GetTemplateQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EmailTemplateStore.FindAsync"]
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

![Sequence Diagram](diagrams/EmailTemplatesController-Detail-435641784540-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailTemplatesController | `Detail` |
| GetTemplateQueryHandler | `Handle` |
| EmailTemplateStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailTemplatesController
    participant P2 as GetTemplateQueryHandler
    participant P3 as EmailTemplateStore
    participant P4 as PostgreSQL
    P0->>P1: GET Detail
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/admin/email-templates/{templateId}/versions

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `EmailTemplatesController`. Luồng được xử lý bởi `CreateTemplateVersionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/email-templates/{templateId:guid}/versions` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-templates/{templateId}/versions` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-templates/{templateId}/versions` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/email-templates/11111111-1111-4111-8111-111111111111/versions HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `templateId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/email-templates/{templateId:guid}/versions` |

Body `request` — `NewTemplateVersion`:
```json
{
  "subjectTemplate": "Ví dụ",
  "bodyTemplate": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subjectTemplate` | Trường `SubjectTemplate` của `NewTemplateVersion` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `bodyTemplate` | Trường `BodyTemplate` của `NewTemplateVersion` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Response sample

Schema `TemplateVersionView` (ví dụ):
```json
{
  "templateVersionId": "11111111-1111-4111-8111-111111111111",
  "versionNo": 1,
  "channel": "IN_APP",
  "subjectTemplate": null,
  "bodyTemplate": "Ví dụ",
  "isActive": true,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "activatedAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `templateVersionId` | Trường `TemplateVersionId` của `TemplateVersionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `versionNo` | Trường `VersionNo` của `TemplateVersionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `IN_APP`, `EMAIL`, `PUSH` | `"IN_APP"` |
| `subjectTemplate` | Trường `SubjectTemplate` của `TemplateVersionView` | `string` | Cho phép null | Xem Validation | `null` |
| `bodyTemplate` | Trường `BodyTemplate` của `TemplateVersionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `isActive` | Trường `IsActive` của `TemplateVersionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `activatedAt` | Trường `ActivatedAt` của `TemplateVersionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `TEMPLATE_PLACEHOLDER_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `EMAIL_TEMPLATE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "EMAIL_TEMPLATE_INVALID",
  "code": "EMAIL_TEMPLATE_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EmailTemplatesController-Create-0ae8d9eb8917-activity.svg)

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
    N3["EmailTemplatesController.Create"]
    N2 --> N3
    N4["CreateTemplateVersionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EmailTemplateStore.InLockAsync"]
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

![Sequence Diagram](diagrams/EmailTemplatesController-Create-0ae8d9eb8917-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailTemplatesController | `Create` |
| CreateTemplateVersionCommandHandler | `Handle` |
| EmailTemplateStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailTemplatesController
    participant P2 as CreateTemplateVersionCommandHandler
    participant P3 as EmailTemplateStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: InLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/admin/email-templates/{templateId}/versions/{versionId}/activate

Action: `Activate`.

### Overview

Thực hiện thao tác `Activate` của `EmailTemplatesController`. Luồng được xử lý bởi `SetTemplateVersionActiveCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/email-templates/{templateId:guid}/versions/{versionId:guid}/activate` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-templates/{templateId}/versions/{versionId}/activate` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-templates/{templateId}/versions/{versionId}/activate` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/email-templates/11111111-1111-4111-8111-111111111111/versions/11111111-1111-4111-8111-111111111111/activate HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `templateId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/email-templates/{templateId:guid}/versions/{versionId:guid}/activate` |
| `versionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/email-templates/{templateId:guid}/versions/{versionId:guid}/activate` |

Body `request` — `ActivateTemplateVersion`:
```json
{
  "expectedActiveVersionId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedActiveVersionId` | Trường `ExpectedActiveVersionId` của `ActivateTemplateVersion` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `TemplateVersionView` (ví dụ):
```json
{
  "templateVersionId": "11111111-1111-4111-8111-111111111111",
  "versionNo": 1,
  "channel": "IN_APP",
  "subjectTemplate": null,
  "bodyTemplate": "Ví dụ",
  "isActive": true,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "activatedAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `templateVersionId` | Trường `TemplateVersionId` của `TemplateVersionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `versionNo` | Trường `VersionNo` của `TemplateVersionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `IN_APP`, `EMAIL`, `PUSH` | `"IN_APP"` |
| `subjectTemplate` | Trường `SubjectTemplate` của `TemplateVersionView` | `string` | Cho phép null | Xem Validation | `null` |
| `bodyTemplate` | Trường `BodyTemplate` của `TemplateVersionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `isActive` | Trường `IsActive` của `TemplateVersionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `activatedAt` | Trường `ActivatedAt` của `TemplateVersionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_TEMPLATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `TEMPLATE_PLACEHOLDER_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `EMAIL_TEMPLATE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `EMAIL_TEMPLATE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "EMAIL_TEMPLATE_INVALID",
  "code": "EMAIL_TEMPLATE_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EmailTemplatesController-Activate-d7d2efe9f8a0-activity.svg)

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
    N3["EmailTemplatesController.Activate"]
    N2 --> N3
    N4["SetTemplateVersionActiveCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EmailTemplateStore.InLockAsync"]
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

![Sequence Diagram](diagrams/EmailTemplatesController-Activate-d7d2efe9f8a0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailTemplatesController | `Activate` |
| SetTemplateVersionActiveCommandHandler | `Handle` |
| EmailTemplateStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailTemplatesController
    participant P2 as SetTemplateVersionActiveCommandHandler
    participant P3 as EmailTemplateStore
    participant P4 as PostgreSQL
    P0->>P1: POST Activate
    P1->>P2: Handle
    P2->>P3: InLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
