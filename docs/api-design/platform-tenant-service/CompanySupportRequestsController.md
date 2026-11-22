# CompanySupportRequestsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `CompanySupportRequestsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/support-requests` | `List` | [Chi tiết](#1-get-apicompaniescompanyidsupport-requests) |
| 2 | `GET` | `/api/companies/{companyId}/support-requests/recipients` | `Recipients` | [Chi tiết](#2-get-apicompaniescompanyidsupport-requestsrecipients) |
| 3 | `POST` | `/api/companies/{companyId}/support-requests` | `Create` | [Chi tiết](#3-post-apicompaniescompanyidsupport-requests) |
| 4 | `POST` | `/api/companies/{companyId}/support-requests/with-files` | `CreateWithFiles` | [Chi tiết](#4-post-apicompaniescompanyidsupport-requestswith-files) |
| 5 | `GET` | `/api/companies/{companyId}/support-requests/{requestId}` | `GetById` | [Chi tiết](#5-get-apicompaniescompanyidsupport-requestsrequestid) |
| 6 | `GET` | `/api/companies/{companyId}/support-requests/{requestId}/messages` | `Messages` | [Chi tiết](#6-get-apicompaniescompanyidsupport-requestsrequestidmessages) |
| 7 | `POST` | `/api/companies/{companyId}/support-requests/{requestId}/messages` | `Reply` | [Chi tiết](#7-post-apicompaniescompanyidsupport-requestsrequestidmessages) |
| 8 | `POST` | `/api/companies/{companyId}/support-requests/{requestId}/attachments` | `Upload` | [Chi tiết](#8-post-apicompaniescompanyidsupport-requestsrequestidattachments) |
| 9 | `GET` | `/api/companies/{companyId}/support-requests/{requestId}/attachments/{attachmentId}/download` | `Download` | [Chi tiết](#9-get-apicompaniescompanyidsupport-requestsrequestidattachmentsattachmentiddownload) |

## 1. GET /api/companies/{companyId}/support-requests

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `CompanySupportRequestsController`. Luồng được xử lý bởi `GetCompanySupportRequestsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/support-requests?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResponse` (ví dụ):
```json
{
  "items": [
    {
      "supportRequestId": "11111111-1111-4111-8111-111111111111",
      "tenantId": null,
      "subject": "Ví dụ",
      "status": "OPEN",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "resolvedAt": null,
      "requesterCompanyId": null,
      "recipientTenantId": null,
      "recipientName": null,
      "channel": "AA_TO_SA"
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SupportRequestListItemResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].supportRequestId` | Trường `SupportRequestId` của `PagedResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].subject` | Trường `Subject` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `OPEN`, `IN_PROGRESS`, `RESOLVED` | `"OPEN"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].resolvedAt` | Trường `ResolvedAt` của `PagedResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].requesterCompanyId` | Trường `RequesterCompanyId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].recipientTenantId` | Trường `RecipientTenantId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].recipientName` | Trường `RecipientName` của `PagedResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` | `"AA_TO_SA"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalPages` | Trường `TotalPages` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Page >= 1 and pageSize between 1 and 100 are required. |
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/companies/{companyId}/support-requests",
  "detail": "Page >= 1 and pageSize between 1 and 100 are required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-List-70ef4fdf04ef-activity.svg)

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
    N3["CompanySupportRequestsController.List"]
    N2 --> N3
    N4["GetCompanySupportRequestsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformListStore.GetCompanySupportRequestsAsync"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-List-70ef4fdf04ef-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `List` |
| GetCompanySupportRequestsQueryHandler | `Handle` |
| PlatformListStore | `GetCompanySupportRequestsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as GetCompanySupportRequestsQueryHandler
    participant P3 as PlatformListStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: GetCompanySupportRequestsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/companies/{companyId}/support-requests/recipients

Action: `Recipients`.

### Overview

Đọc/tra cứu thao tác `Recipients` của `CompanySupportRequestsController`. Luồng được xử lý bởi `GetCompanySupportRecipientsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests/recipients` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests/recipients` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests/recipients` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/support-requests/recipients HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/recipients` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<SupportRecipient>` (ví dụ):
```json
[
  {
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "displayName": "Ví dụ"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 403 | `ForbiddenException` | An authenticated company owner is required. |
| 503 | `ServiceUnavailableException` | Company support lookup is not configured. |
| 503 | `ServiceUnavailableException` | Company support lookup exceeded its bounded page limit. |
| 503 | `ServiceUnavailableException` | Company support lookup is unavailable. |
| 503 | `ServiceUnavailableException` | Company support lookup is unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/companies/{companyId}/support-requests/recipients",
  "detail": "The company owner is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-Recipients-2cef966e14c0-activity.svg)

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
    N3["CompanySupportRequestsController.Recipients"]
    N2 --> N3
    N4["GetCompanySupportRecipientsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationSupportStore.RecipientsAsync"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-Recipients-2cef966e14c0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `Recipients` |
| GetCompanySupportRecipientsQueryHandler | `Handle` |
| AssociationSupportStore | `RecipientsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as GetCompanySupportRecipientsQueryHandler
    participant P3 as AssociationSupportStore
    participant P4 as PostgreSQL
    P0->>P1: GET Recipients
    P1->>P2: Handle
    P2->>P3: RecipientsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/companies/{companyId}/support-requests

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `CompanySupportRequestsController`. Luồng được xử lý bởi `CreateCompanySupportRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/support-requests HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests` |

Body `request` — `CreateSupportRequest`:
```json
{
  "subject": "Ví dụ",
  "description": "Ví dụ",
  "recipientTenantId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subject` | Trường `Subject` của `CreateSupportRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `recipientTenantId` | Trường `RecipientTenantId` của `CreateSupportRequest` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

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
| 400 | `ApplicationValidationException` | Each request accepts at most 3 files. |
| 400 | `ApplicationValidationException` | Association requests are sent to BizConnect. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Invalid support recipient. |
| 403 | `ForbiddenException` | The company has no support relationship with this association. |
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 403 | `ForbiddenException` | An authenticated company owner is required. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `ConflictException` | Association support is not available in this status. |
| 503 | `ServiceUnavailableException` | Company support lookup is not configured. |
| 503 | `ServiceUnavailableException` | Company support lookup exceeded its bounded page limit. |
| 503 | `ServiceUnavailableException` | Company support lookup is unavailable. |
| 503 | `ServiceUnavailableException` | Company support lookup is unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/companies/{companyId}/support-requests",
  "detail": "Each request accepts at most 3 files."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-Create-74ebffee0d60-activity.svg)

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
    N3["CompanySupportRequestsController.Create"]
    N2 --> N3
    N4["CreateCompanySupportRequestCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.CreateSupportTicketAsync"]
    N5 --> N6
    N7["SupportRequestStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-Create-74ebffee0d60-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `Create` |
| CreateCompanySupportRequestCommandHandler | `Handle` |
| SupportRequestsActions | `CreateSupportTicketAsync` |
| SupportRequestStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as CreateCompanySupportRequestCommandHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: CreateSupportTicketAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 4. POST /api/companies/{companyId}/support-requests/with-files

Action: `CreateWithFiles`.

### Overview

Thực hiện thao tác `CreateWithFiles` của `CompanySupportRequestsController`. Luồng được xử lý bởi `CreateCompanySupportRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests/with-files` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests/with-files` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests/with-files` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | multipart/form-data |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 7340032 bytes.

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/support-requests/with-files HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/with-files` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subject` | Trường `Subject` của `SupportCreateForm` | `string` | Bắt buộc | Bắt buộc; Tối đa 200 ký tự/phần tử | `"Ví dụ"` |
| `description` | Mô tả | `string` | Bắt buộc | Bắt buộc; Tối đa 8000 ký tự/phần tử | `"Ví dụ"` |
| `recipientTenantId` | Trường `RecipientTenantId` của `SupportCreateForm` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `files` | Trường `Files` của `SupportCreateForm` | `array<file>` | Không nullable theo kiểu | Xem Validation | `["example.png"]` |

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
| 400 | `ApplicationValidationException` | Each request accepts at most 3 files. |
| 400 | `ApplicationValidationException` | File must be at most 2 MB. |
| 400 | `ApplicationValidationException` | Each request accepts at most 3 files. |
| 400 | `ApplicationValidationException` | File must be at most 2 MB and have a valid name. |
| 400 | `ApplicationValidationException` | File name is required. |
| 400 | `ApplicationValidationException` | Only PNG, JPEG and WebP images up to 2 MB are accepted. |
| 400 | `ApplicationValidationException` | Association requests are sent to BizConnect. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Invalid support recipient. |
| 403 | `ForbiddenException` | The company has no support relationship with this association. |
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 403 | `ForbiddenException` | An authenticated company owner is required. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `ConflictException` | Association support is not available in this status. |
| 503 | `ServiceUnavailableException` | Company support lookup is not configured. |
| 503 | `ServiceUnavailableException` | Company support lookup exceeded its bounded page limit. |
| 503 | `ServiceUnavailableException` | Company support lookup is unavailable. |
| 503 | `ServiceUnavailableException` | Company support lookup is unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/companies/{companyId}/support-requests/with-files",
  "detail": "Each request accepts at most 3 files."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-CreateWithFiles-41dd11876239-activity.svg)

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
    N3["CompanySupportRequestsController.CreateWithFiles"]
    N2 --> N3
    N4["CreateCompanySupportRequestCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestsActions.CreateSupportTicketAsync"]
    N5 --> N6
    N7["SupportRequestStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-CreateWithFiles-41dd11876239-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `CreateWithFiles` |
| CreateCompanySupportRequestCommandHandler | `Handle` |
| SupportRequestsActions | `CreateSupportTicketAsync` |
| SupportRequestStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as CreateCompanySupportRequestCommandHandler
    participant P3 as SupportRequestsActions
    participant P4 as SupportRequestStore
    participant P5 as PostgreSQL
    P0->>P1: POST CreateWithFiles
    P1->>P2: Handle
    P2->>P3: CreateSupportTicketAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 5. GET /api/companies/{companyId}/support-requests/{requestId}

Action: `GetById`.

### Overview

Đọc/tra cứu thao tác `GetById` của `CompanySupportRequestsController`. Luồng được xử lý bởi `GetCompanySupportRequestQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests/{requestId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests/{requestId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests/{requestId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/support-requests/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}` |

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
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/companies/{companyId}/support-requests/{requestId}",
  "detail": "The company owner is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-GetById-a6542279a0a6-activity.svg)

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
    N3["CompanySupportRequestsController.GetById"]
    N2 --> N3
    N4["GetCompanySupportRequestQueryHandler.OwnedAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestStore.GetCompanyRequestAsync"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-GetById-a6542279a0a6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `GetById` |
| GetCompanySupportRequestQueryHandler | `OwnedAsync` |
| SupportRequestStore | `GetCompanyRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as GetCompanySupportRequestQueryHandler
    participant P3 as SupportRequestStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetById
    P1->>P2: OwnedAsync
    P2->>P3: GetCompanyRequestAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. GET /api/companies/{companyId}/support-requests/{requestId}/messages

Action: `Messages`.

### Overview

Đọc/tra cứu thao tác `Messages` của `CompanySupportRequestsController`. Luồng được xử lý bởi `GetCompanySupportMessagesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/messages` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests/{requestId}/messages` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests/{requestId}/messages` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/support-requests/11111111-1111-4111-8111-111111111111/messages?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/messages` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/messages` |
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
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/companies/{companyId}/support-requests/{requestId}/messages",
  "detail": "Invalid message pagination."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-Messages-a37457d16ba2-activity.svg)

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
    N3["CompanySupportRequestsController.Messages"]
    N2 --> N3
    N4["GetCompanySupportMessagesQueryHandler.OwnedAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestStore.GetCompanyRequestAsync"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-Messages-a37457d16ba2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `Messages` |
| GetCompanySupportMessagesQueryHandler | `OwnedAsync` |
| SupportRequestStore | `GetCompanyRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as GetCompanySupportMessagesQueryHandler
    participant P3 as SupportRequestStore
    participant P4 as PostgreSQL
    P0->>P1: GET Messages
    P1->>P2: OwnedAsync
    P2->>P3: GetCompanyRequestAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/companies/{companyId}/support-requests/{requestId}/messages

Action: `Reply`.

### Overview

Thực hiện thao tác `Reply` của `CompanySupportRequestsController`. Luồng được xử lý bởi `ApplyCompanySupportActionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/messages` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests/{requestId}/messages` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests/{requestId}/messages` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/support-requests/11111111-1111-4111-8111-111111111111/messages HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/messages` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/messages` |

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
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Support request was not found. |
| 409 | `ConflictException` | This reply key belongs to different content. |
| 409 | `ConflictException` | Support request changed. Reload before replying. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/companies/{companyId}/support-requests/{requestId}/messages",
  "detail": "Invalid support reply."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-Reply-e58c78a2db3f-activity.svg)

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
    N3["CompanySupportRequestsController.Reply"]
    N2 --> N3
    N4["ApplyCompanySupportActionCommandHandler.OwnedAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestStore.GetCompanyRequestAsync"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-Reply-e58c78a2db3f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `Reply` |
| ApplyCompanySupportActionCommandHandler | `OwnedAsync` |
| SupportRequestStore | `GetCompanyRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as ApplyCompanySupportActionCommandHandler
    participant P3 as SupportRequestStore
    participant P4 as PostgreSQL
    P0->>P1: POST Reply
    P1->>P2: OwnedAsync
    P2->>P3: GetCompanyRequestAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/companies/{companyId}/support-requests/{requestId}/attachments

Action: `Upload`.

### Overview

Thực hiện thao tác `Upload` của `CompanySupportRequestsController`. Luồng được xử lý bởi `UploadCompanySupportAttachmentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/attachments` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests/{requestId}/attachments` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests/{requestId}/attachments` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 2200000 bytes.

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/support-requests/11111111-1111-4111-8111-111111111111/attachments HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/attachments` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/attachments` |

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
| 400 | `ApplicationValidationException` | File must be at most 2 MB. |
| 400 | `ApplicationValidationException` | File must be at most 2 MB and have a valid name. |
| 400 | `ApplicationValidationException` | File name is required. |
| 400 | `ApplicationValidationException` | Only PNG, JPEG and WebP images up to 2 MB are accepted. |
| 400 | `ApplicationValidationException` | Too many pending images. Send the existing images first. |
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Support request was not found. |
| 409 | `ConflictException` | This request cannot receive files. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/companies/{companyId}/support-requests/{requestId}/attachments",
  "detail": "File must be at most 2 MB."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-Upload-43c7065216b7-activity.svg)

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
    N3["CompanySupportRequestsController.Upload"]
    N2 --> N3
    N4["UploadCompanySupportAttachmentCommandHandler.OwnedAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestStore.GetCompanyRequestAsync"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-Upload-43c7065216b7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `Upload` |
| UploadCompanySupportAttachmentCommandHandler | `OwnedAsync` |
| SupportRequestStore | `GetCompanyRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as UploadCompanySupportAttachmentCommandHandler
    participant P3 as SupportRequestStore
    participant P4 as PostgreSQL
    P0->>P1: POST Upload
    P1->>P2: OwnedAsync
    P2->>P3: GetCompanyRequestAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. GET /api/companies/{companyId}/support-requests/{requestId}/attachments/{attachmentId}/download

Action: `Download`.

### Overview

Đọc/tra cứu thao tác `Download` của `CompanySupportRequestsController`. Luồng được xử lý bởi `DownloadCompanySupportAttachmentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/attachments/{attachmentId:guid}/download` |
| URL service (Compose Development) | `http://localhost:5201/api/companies/{companyId}/support-requests/{requestId}/attachments/{attachmentId}/download` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/companies/{companyId}/support-requests/{requestId}/attachments/{attachmentId}/download` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | File nhị phân; Content-Type và filename từ source |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/support-requests/11111111-1111-4111-8111-111111111111/attachments/11111111-1111-4111-8111-111111111111/download HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/attachments/{attachmentId:guid}/download` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/attachments/{attachmentId:guid}/download` |
| `attachmentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/support-requests/{requestId:guid}/attachments/{attachmentId:guid}/download` |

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
| 403 | `ForbiddenException` | The company owner is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Support image was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/companies/{companyId}/support-requests/{requestId}/attachments/{attachmentId}/download",
  "detail": "The company owner is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanySupportRequestsController-Download-3b42ffcf27a0-activity.svg)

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
    N3["CompanySupportRequestsController.Download"]
    N2 --> N3
    N4["DownloadCompanySupportAttachmentQueryHandler.OwnedAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SupportRequestStore.GetCompanyRequestAsync"]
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

![Sequence Diagram](diagrams/CompanySupportRequestsController-Download-3b42ffcf27a0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanySupportRequestsController | `Download` |
| DownloadCompanySupportAttachmentQueryHandler | `OwnedAsync` |
| SupportRequestStore | `GetCompanyRequestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanySupportRequestsController
    participant P2 as DownloadCompanySupportAttachmentQueryHandler
    participant P3 as SupportRequestStore
    participant P4 as PostgreSQL
    P0->>P1: GET Download
    P1->>P2: OwnedAsync
    P2->>P3: GetCompanyRequestAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
