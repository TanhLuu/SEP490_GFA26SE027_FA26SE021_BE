# AdminSupportRequestsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminSupportRequestsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/support-requests/{requestId}` | `GetById` | [Chi tiết](#1-get-apiadminsupport-requestsrequestid) |
| 2 | `POST` | `/api/admin/support-requests/{requestId}/resolve` | `Resolve` | [Chi tiết](#2-post-apiadminsupport-requestsrequestidresolve) |
| 3 | `POST` | `/api/admin/support-requests/{requestId}/messages` | `Reply` | [Chi tiết](#3-post-apiadminsupport-requestsrequestidmessages) |
| 4 | `GET` | `/api/admin/support-requests/{requestId}/messages` | `Messages` | [Chi tiết](#4-get-apiadminsupport-requestsrequestidmessages) |
| 5 | `POST` | `/api/admin/support-requests/{requestId}/attachments` | `Upload` | [Chi tiết](#5-post-apiadminsupport-requestsrequestidattachments) |
| 6 | `GET` | `/api/admin/support-requests/{requestId}/attachments/{attachmentId}/download` | `Download` | [Chi tiết](#6-get-apiadminsupport-requestsrequestidattachmentsattachmentiddownload) |

## 1. GET /api/admin/support-requests/{requestId}

Action: `GetById`.

### Overview

Đọc/tra cứu thao tác `GetById` của `AdminSupportRequestsController`. Luồng được xử lý bởi `GetAdminSupportRequestQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/support-requests/{requestId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/support-requests/{requestId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/support-requests/{requestId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/support-requests/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/support-requests/{requestId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SupportRequestResponse` (ví dụ):
```json
{
  "supportRequestId": "11111111-1111-4111-8111-111111111111",
  "tenantId": null,
  "requesterAccountId": "11111111-1111-4111-8111-111111111111",
  "subject": "Ví dụ",
  "description": "Ví dụ",
  "status": "OPEN",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "resolvedAt": null,
  "version": 1,
  "resolutionText": null,
  "requesterCompanyId": null,
  "recipientTenantId": null,
  "recipientName": null,
  "channel": "AA_TO_SA"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `supportRequestId` | Trường `SupportRequestId` của `SupportRequestResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `requesterAccountId` | Trường `RequesterAccountId` của `SupportRequestResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subject` | Trường `Subject` của `SupportRequestResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `OPEN`, `IN_PROGRESS`, `RESOLVED` | `"OPEN"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resolvedAt` | Trường `ResolvedAt` của `SupportRequestResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `SupportRequestResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `resolutionText` | Trường `ResolutionText` của `SupportRequestResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `requesterCompanyId` | Trường `RequesterCompanyId` của `SupportRequestResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientTenantId` | Trường `RecipientTenantId` của `SupportRequestResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientName` | Trường `RecipientName` của `SupportRequestResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` | `"AA_TO_SA"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Super Admin is required. |
| 404 | `NotFoundException` | Support request was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/admin/support-requests/{requestId}",
  "detail": "Super Admin is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSupportRequestsController-GetById-6b279e190b81-activity.svg)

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
    N3["AdminSupportRequestsController.GetById"]
    N2 --> N3
    N4["GetAdminSupportRequestQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.GetAdminSupportRequestAsync"]
    N5 --> N6
    N7["SupportRequestStore.GetByIdAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminSupportRequestsController-GetById-6b279e190b81-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSupportRequestsController | `GetById` |
| GetAdminSupportRequestQueryHandler | `Handle` |
| SupportRequestsActions | `GetAdminSupportRequestAsync` |
| SupportRequestStore | `GetByIdAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSupportRequestsController
    participant P2 as GetAdminSupportRequestQueryHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: GET GetById
    P1->>P2: Handle
    P2->>P3: GetAdminSupportRequestAsync
    P3->>P4: GetByIdAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/admin/support-requests/{requestId}/resolve

Action: `Resolve`.

### Overview

Thực hiện thao tác `Resolve` của `AdminSupportRequestsController`. Luồng được xử lý bởi `ApplySupportConversationActionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/support-requests/{requestId:guid}/resolve` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/support-requests/{requestId}/resolve` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/support-requests/{requestId}/resolve` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `TENANT_SUPPORT_READ` |

### Request sample

```http
POST /api/admin/support-requests/11111111-1111-4111-8111-111111111111/resolve HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/support-requests/{requestId:guid}/resolve` |

Body `input` — `SupportReplyInput`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "version": 1,
  "body": "Ví dụ",
  "attachmentIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `version` | Trường `Version` của `SupportReplyInput` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `body` | Trường `Body` của `SupportReplyInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachmentIds` | Trường `AttachmentIds` của `SupportReplyInput` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

Schema `SupportRequestResponse` (ví dụ):
```json
{
  "supportRequestId": "11111111-1111-4111-8111-111111111111",
  "tenantId": null,
  "requesterAccountId": "11111111-1111-4111-8111-111111111111",
  "subject": "Ví dụ",
  "description": "Ví dụ",
  "status": "OPEN",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "resolvedAt": null,
  "version": 1,
  "resolutionText": null,
  "requesterCompanyId": null,
  "recipientTenantId": null,
  "recipientName": null,
  "channel": "AA_TO_SA"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `supportRequestId` | Trường `SupportRequestId` của `SupportRequestResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `requesterAccountId` | Trường `RequesterAccountId` của `SupportRequestResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subject` | Trường `Subject` của `SupportRequestResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `OPEN`, `IN_PROGRESS`, `RESOLVED` | `"OPEN"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resolvedAt` | Trường `ResolvedAt` của `SupportRequestResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `SupportRequestResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `resolutionText` | Trường `ResolutionText` của `SupportRequestResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `requesterCompanyId` | Trường `RequesterCompanyId` của `SupportRequestResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientTenantId` | Trường `RecipientTenantId` của `SupportRequestResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientName` | Trường `RecipientName` của `SupportRequestResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` | `"AA_TO_SA"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Invalid support reply. |
| 400 | `ApplicationValidationException` | Attachments must belong to this request and account. |
| 400 | `ApplicationValidationException` | Unsupported support action. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 403 | `ForbiddenException` | Use the platform support workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |
| 409 | `ConflictException` | This reply key belongs to different content. |
| 409 | `ConflictException` | Support request changed. Reload before replying. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/support-requests/{requestId}/resolve",
  "detail": "Invalid support reply."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSupportRequestsController-Resolve-36e06c2952f1-activity.svg)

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
    N3["AdminSupportRequestsController.Resolve"]
    N2 --> N3
    N4["ApplySupportConversationActionCommandHandler.AuthorizeAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.GetTenantSupportRequestAsync"]
    N5 --> N6
    N7["SupportRequestStore.GetTenantRequestAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminSupportRequestsController-Resolve-36e06c2952f1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSupportRequestsController | `Resolve` |
| ApplySupportConversationActionCommandHandler | `AuthorizeAsync` |
| SupportRequestsActions | `GetTenantSupportRequestAsync` |
| SupportRequestStore | `GetTenantRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSupportRequestsController
    participant P2 as ApplySupportConversationActionCommandHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: POST Resolve
    P1->>P2: AuthorizeAsync
    P2->>P3: GetTenantSupportRequestAsync
    P3->>P4: GetTenantRequestAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/admin/support-requests/{requestId}/messages

Action: `Reply`.

### Overview

Thực hiện thao tác `Reply` của `AdminSupportRequestsController`. Luồng được xử lý bởi `ApplySupportConversationActionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/support-requests/{requestId:guid}/messages` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/support-requests/{requestId}/messages` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/support-requests/{requestId}/messages` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `TENANT_SUPPORT_READ` |

### Request sample

```http
POST /api/admin/support-requests/11111111-1111-4111-8111-111111111111/messages HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/support-requests/{requestId:guid}/messages` |

Body `input` — `SupportReplyInput`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "version": 1,
  "body": "Ví dụ",
  "attachmentIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `version` | Trường `Version` của `SupportReplyInput` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `body` | Trường `Body` của `SupportReplyInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachmentIds` | Trường `AttachmentIds` của `SupportReplyInput` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

Schema `SupportRequestResponse` (ví dụ):
```json
{
  "supportRequestId": "11111111-1111-4111-8111-111111111111",
  "tenantId": null,
  "requesterAccountId": "11111111-1111-4111-8111-111111111111",
  "subject": "Ví dụ",
  "description": "Ví dụ",
  "status": "OPEN",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "resolvedAt": null,
  "version": 1,
  "resolutionText": null,
  "requesterCompanyId": null,
  "recipientTenantId": null,
  "recipientName": null,
  "channel": "AA_TO_SA"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `supportRequestId` | Trường `SupportRequestId` của `SupportRequestResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `requesterAccountId` | Trường `RequesterAccountId` của `SupportRequestResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subject` | Trường `Subject` của `SupportRequestResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `OPEN`, `IN_PROGRESS`, `RESOLVED` | `"OPEN"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resolvedAt` | Trường `ResolvedAt` của `SupportRequestResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `SupportRequestResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `resolutionText` | Trường `ResolutionText` của `SupportRequestResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `requesterCompanyId` | Trường `RequesterCompanyId` của `SupportRequestResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientTenantId` | Trường `RecipientTenantId` của `SupportRequestResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `recipientName` | Trường `RecipientName` của `SupportRequestResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` | `"AA_TO_SA"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Invalid support reply. |
| 400 | `ApplicationValidationException` | Attachments must belong to this request and account. |
| 400 | `ApplicationValidationException` | Unsupported support action. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 403 | `ForbiddenException` | Use the platform support workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |
| 409 | `ConflictException` | This reply key belongs to different content. |
| 409 | `ConflictException` | Support request changed. Reload before replying. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/support-requests/{requestId}/messages",
  "detail": "Invalid support reply."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSupportRequestsController-Reply-69a51c20d008-activity.svg)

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
    N3["AdminSupportRequestsController.Reply"]
    N2 --> N3
    N4["ApplySupportConversationActionCommandHandler.AuthorizeAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.GetTenantSupportRequestAsync"]
    N5 --> N6
    N7["SupportRequestStore.GetTenantRequestAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminSupportRequestsController-Reply-69a51c20d008-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSupportRequestsController | `Reply` |
| ApplySupportConversationActionCommandHandler | `AuthorizeAsync` |
| SupportRequestsActions | `GetTenantSupportRequestAsync` |
| SupportRequestStore | `GetTenantRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSupportRequestsController
    participant P2 as ApplySupportConversationActionCommandHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reply
    P1->>P2: AuthorizeAsync
    P2->>P3: GetTenantSupportRequestAsync
    P3->>P4: GetTenantRequestAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/admin/support-requests/{requestId}/messages

Action: `Messages`.

### Overview

Đọc/tra cứu thao tác `Messages` của `AdminSupportRequestsController`. Luồng được xử lý bởi `GetSupportConversationMessagesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/support-requests/{requestId:guid}/messages` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/support-requests/{requestId}/messages` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/support-requests/{requestId}/messages` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `TENANT_SUPPORT_READ` |

### Request sample

```http
GET /api/admin/support-requests/11111111-1111-4111-8111-111111111111/messages?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/support-requests/{requestId:guid}/messages` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SupportMessagePage` (ví dụ):
```json
{
  "items": [
    {
      "messageId": "11111111-1111-4111-8111-111111111111",
      "authorAccountId": null,
      "authorRole": "Ví dụ",
      "kind": "Ví dụ",
      "body": "Ví dụ",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "attachments": [
        {
          "attachmentId": "11111111-1111-4111-8111-111111111111",
          "fileName": "Ví dụ",
          "contentType": "Ví dụ"
        }
      ]
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SupportMessageView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].messageId` | Trường `MessageId` của `SupportMessagePage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].authorAccountId` | Trường `AuthorAccountId` của `SupportMessagePage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].authorRole` | Trường `AuthorRole` của `SupportMessagePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].kind` | Trường `Kind` của `SupportMessagePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].body` | Trường `Body` của `SupportMessagePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].attachments` | Trường `Attachments` của `SupportMessagePage` | `array<SupportAttachmentView>` | Không nullable theo kiểu | Xem Validation | `[{"attachmentId":"11111111-1111-4111-8111-111111111111","fileName":"Ví dụ","contentType":"Ví dụ"}]` |
| `items[].attachments[].attachmentId` | Trường `AttachmentId` của `SupportMessagePage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].attachments[].contentType` | Trường `ContentType` của `SupportMessagePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `SupportMessagePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Invalid message pagination. |
| 403 | `ForbiddenException` | Use the platform support workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/support-requests/{requestId}/messages",
  "detail": "Invalid message pagination."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSupportRequestsController-Messages-537bd50c3ecf-activity.svg)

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
    N3["AdminSupportRequestsController.Messages"]
    N2 --> N3
    N4["GetSupportConversationMessagesQueryHandler.AuthorizeAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.GetTenantSupportRequestAsync"]
    N5 --> N6
    N7["SupportRequestStore.GetTenantRequestAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminSupportRequestsController-Messages-537bd50c3ecf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSupportRequestsController | `Messages` |
| GetSupportConversationMessagesQueryHandler | `AuthorizeAsync` |
| SupportRequestsActions | `GetTenantSupportRequestAsync` |
| SupportRequestStore | `GetTenantRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSupportRequestsController
    participant P2 as GetSupportConversationMessagesQueryHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: GET Messages
    P1->>P2: AuthorizeAsync
    P2->>P3: GetTenantSupportRequestAsync
    P3->>P4: GetTenantRequestAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/admin/support-requests/{requestId}/attachments

Action: `Upload`.

### Overview

Thực hiện thao tác `Upload` của `AdminSupportRequestsController`. Luồng được xử lý bởi `UploadSupportConversationAttachmentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/support-requests/{requestId:guid}/attachments` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/support-requests/{requestId}/attachments` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/support-requests/{requestId}/attachments` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 2200000 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `TENANT_SUPPORT_READ` |

### Request sample

```http
POST /api/admin/support-requests/11111111-1111-4111-8111-111111111111/attachments HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/support-requests/{requestId:guid}/attachments` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `file` | Field form-data | `file` | Theo binding | Xem Validation | `example.png` |

### Response sample

Schema `SupportAttachmentView` (ví dụ):
```json
{
  "attachmentId": "11111111-1111-4111-8111-111111111111",
  "fileName": "Ví dụ",
  "contentType": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `attachmentId` | Trường `AttachmentId` của `SupportAttachmentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `SupportAttachmentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Image must be at most 2 MB. |
| 400 | `ApplicationValidationException` | File must be at most 2 MB and have a valid name. |
| 400 | `ApplicationValidationException` | File name is required. |
| 400 | `ApplicationValidationException` | Only PNG, JPEG and WebP images up to 2 MB are accepted. |
| 400 | `ApplicationValidationException` | Too many pending images. Send the existing images first. |
| 403 | `ForbiddenException` | Use the platform support workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |
| 409 | `ConflictException` | This request cannot receive files. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/support-requests/{requestId}/attachments",
  "detail": "Image must be at most 2 MB."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSupportRequestsController-Upload-9a15d8f1500c-activity.svg)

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
    N3["AdminSupportRequestsController.Upload"]
    N2 --> N3
    N4["UploadSupportConversationAttachmentCommandHandler.AuthorizeAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.GetTenantSupportRequestAsync"]
    N5 --> N6
    N7["SupportRequestStore.GetTenantRequestAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminSupportRequestsController-Upload-9a15d8f1500c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSupportRequestsController | `Upload` |
| UploadSupportConversationAttachmentCommandHandler | `AuthorizeAsync` |
| SupportRequestsActions | `GetTenantSupportRequestAsync` |
| SupportRequestStore | `GetTenantRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSupportRequestsController
    participant P2 as UploadSupportConversationAttachmentCommandHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: POST Upload
    P1->>P2: AuthorizeAsync
    P2->>P3: GetTenantSupportRequestAsync
    P3->>P4: GetTenantRequestAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. GET /api/admin/support-requests/{requestId}/attachments/{attachmentId}/download

Action: `Download`.

### Overview

Đọc/tra cứu thao tác `Download` của `AdminSupportRequestsController`. Luồng được xử lý bởi `DownloadSupportConversationAttachmentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/support-requests/{requestId:guid}/attachments/{attachmentId:guid}/download` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/support-requests/{requestId}/attachments/{attachmentId}/download` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/support-requests/{requestId}/attachments/{attachmentId}/download` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | File nhị phân; Content-Type và filename từ source |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `TENANT_SUPPORT_READ` |

### Request sample

```http
GET /api/admin/support-requests/11111111-1111-4111-8111-111111111111/attachments/11111111-1111-4111-8111-111111111111/download HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/support-requests/{requestId:guid}/attachments/{attachmentId:guid}/download` |
| `attachmentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/support-requests/{requestId:guid}/attachments/{attachmentId:guid}/download` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 200 OK
Content-Type: <content-type>
Content-Disposition: attachment; filename="<file-name>"

<binary file content>
```

Nội dung trả về là file, không serialize DTO file thành JSON. Header bổ sung phụ thuộc loại file được trả về.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform support workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Support image was not found. |
| 404 | `NotFoundException` | Support request was not found. |
| 404 | `NotFoundException` | Support request was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/admin/support-requests/{requestId}/attachments/{attachmentId}/download",
  "detail": "Use the platform support workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminSupportRequestsController-Download-a3ac9e2688f3-activity.svg)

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
    N3["AdminSupportRequestsController.Download"]
    N2 --> N3
    N4["DownloadSupportConversationAttachmentQueryHandler.AuthorizeAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.GetTenantSupportRequestAsync"]
    N5 --> N6
    N7["SupportRequestStore.GetTenantRequestAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminSupportRequestsController-Download-a3ac9e2688f3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminSupportRequestsController | `Download` |
| DownloadSupportConversationAttachmentQueryHandler | `AuthorizeAsync` |
| SupportRequestsActions | `GetTenantSupportRequestAsync` |
| SupportRequestStore | `GetTenantRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminSupportRequestsController
    participant P2 as DownloadSupportConversationAttachmentQueryHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: GET Download
    P1->>P2: AuthorizeAsync
    P2->>P3: GetTenantSupportRequestAsync
    P3->>P4: GetTenantRequestAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
