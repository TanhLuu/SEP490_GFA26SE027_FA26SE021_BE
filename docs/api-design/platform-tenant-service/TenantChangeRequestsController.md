# TenantChangeRequestsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantChangeRequestsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/change-requests` | `List` | [Chi tiết](#1-get-apitenantstenantidchange-requests) |
| 2 | `GET` | `/api/tenants/{tenantId}/change-requests/{requestId}` | `Get` | [Chi tiết](#2-get-apitenantstenantidchange-requestsrequestid) |
| 3 | `POST` | `/api/tenants/{tenantId}/change-requests` | `Create` | [Chi tiết](#3-post-apitenantstenantidchange-requests) |
| 4 | `PUT` | `/api/tenants/{tenantId}/change-requests/{requestId}` | `Update` | [Chi tiết](#4-put-apitenantstenantidchange-requestsrequestid) |
| 5 | `POST` | `/api/tenants/{tenantId}/change-requests/{requestId}/submit` | `Submit` | [Chi tiết](#5-post-apitenantstenantidchange-requestsrequestidsubmit) |
| 6 | `POST` | `/api/tenants/{tenantId}/change-requests/{requestId}/cancel` | `Cancel` | [Chi tiết](#6-post-apitenantstenantidchange-requestsrequestidcancel) |
| 7 | `POST` | `/api/tenants/{tenantId}/change-requests/{requestId}/attachments` | `Upload` | [Chi tiết](#7-post-apitenantstenantidchange-requestsrequestidattachments) |
| 8 | `DELETE` | `/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}` | `DeleteAttachment` | [Chi tiết](#8-delete-apitenantstenantidchange-requestsrequestidattachmentsattachmentid) |
| 9 | `GET` | `/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}/view` | `View` | [Chi tiết](#9-get-apitenantstenantidchange-requestsrequestidattachmentsattachmentidview) |
| 10 | `GET` | `/api/tenants/{tenantId}/profile-changes` | `ProfileChanges` | [Chi tiết](#10-get-apitenantstenantidprofile-changes) |
| 11 | `GET` | `/api/tenants/{tenantId}/change-requests/document-types` | `DocumentTypes` | [Chi tiết](#11-get-apitenantstenantidchange-requestsdocument-types) |

## 1. GET /api/tenants/{tenantId}/change-requests

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `TenantChangeRequestsController`. Luồng được xử lý bởi `GetTenantChangeRequestsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/change-requests HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<TenantChangeRequestView>` (ví dụ):
```json
[
  {
    "request": {
      "requestId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "status": "APPROVED",
      "reason": "Ví dụ",
      "proposedLegalName": null,
      "proposedTaxId": null,
      "proposedDisplayName": null,
      "proposedShortName": null,
      "proposedContactEmail": null,
      "proposedContactPhone": null,
      "proposedAddressText": null,
      "requestedByAccountId": "11111111-1111-4111-8111-111111111111",
      "submittedAt": null,
      "decidedAt": null,
      "decisionReason": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "current": {
      "legalName": "Ví dụ",
      "displayName": "Ví dụ",
      "shortName": null,
      "contactEmail": null,
      "contactPhone": null,
      "addressText": null,
      "status": "ACTIVE",
      "taxId": "0101248141"
    },
    "attachments": [
      {
        "attachmentId": "11111111-1111-4111-8111-111111111111",
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "submitted": false,
        "documentTypeCode": null,
        "documentTypeName": null
      }
    ],
    "tenantName": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].request` | Trường `Request` của `IReadOnlyList` | `TenantChangeRequest` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].request.requestId` | Trường `RequestId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].request.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].request.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_TENANT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `[].request.reason` | Trường `Reason` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].request.proposedLegalName` | Trường `ProposedLegalName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].request.proposedTaxId` | Mã số thuế đề nghị, đã chuẩn hóa (13 chữ số luôn có dấu `-`) | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc; đúng chữ số kiểm tra | `null` |
| `[].request.proposedDisplayName` | Trường `ProposedDisplayName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].request.proposedShortName` | Trường `ProposedShortName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].request.proposedContactEmail` | Trường `ProposedContactEmail` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].request.proposedContactPhone` | Trường `ProposedContactPhone` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].request.proposedAddressText` | Trường `ProposedAddressText` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].request.requestedByAccountId` | Trường `RequestedByAccountId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].request.submittedAt` | Trường `SubmittedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].request.decidedAt` | Trường `DecidedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].request.decisionReason` | Trường `DecisionReason` của `IReadOnlyList`. The platform's latest message: what to supplement or why the request was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `[].request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].request.version` | Trường `Version` của `IReadOnlyList` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].current` | Trường `Current` của `IReadOnlyList` | `TenantCurrentValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].current.legalName` | Trường `LegalName` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].current.shortName` | Trường `ShortName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].current.contactEmail` | Trường `ContactEmail` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].current.contactPhone` | Trường `ContactPhone` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].current.addressText` | Trường `AddressText` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].current.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `[].current.taxId` | Mã số thuế hiện tại của hiệp hội; null với hiệp hội tạo trước khi thu thập mã số thuế | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `[].attachments` | Trường `Attachments` của `IReadOnlyList` | `array<TenantChangeAttachmentInfo>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].attachments[].attachmentId` | Trường `AttachmentId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].attachments[].contentType` | Trường `ContentType` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].attachments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].attachments[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].attachments[].submitted` | Trường `Submitted` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].attachments[].documentTypeCode` | Trường `DocumentTypeCode` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].attachments[].documentTypeName` | Trường `DocumentTypeName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].tenantName` | Trường `TenantName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/change-requests",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-List-6db203df9494-activity.svg)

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
    N3["TenantChangeRequestsController.List"]
    N2 --> N3
    N4["GetTenantChangeRequestsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantChangeRequestStore.CurrentAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-List-6db203df9494-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `List` |
| GetTenantChangeRequestsQueryHandler | `Handle` |
| TenantChangeRequestStore | `CurrentAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as GetTenantChangeRequestsQueryHandler
    participant P3 as TenantChangeRequestStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: CurrentAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/tenants/{tenantId}/change-requests/{requestId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `TenantChangeRequestsController`. Luồng được xử lý bởi `GetTenantChangeRequestQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/{requestId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/{requestId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantChangeRequestView` (ví dụ):
```json
{
  "request": {
    "requestId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reason": "Ví dụ",
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedShortName": null,
    "proposedContactEmail": null,
    "proposedContactPhone": null,
    "proposedAddressText": null,
    "requestedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "shortName": null,
    "contactEmail": null,
    "contactPhone": null,
    "addressText": null,
    "status": "ACTIVE",
    "taxId": "0101248141"
  },
  "attachments": [
    {
      "attachmentId": "11111111-1111-4111-8111-111111111111",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "submitted": false,
      "documentTypeCode": null,
      "documentTypeName": null
    }
  ],
  "tenantName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `request` | Trường `Request` của `TenantChangeRequestView` | `TenantChangeRequest` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `request.requestId` | Trường `RequestId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_TENANT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `request.reason` | Trường `Reason` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `request.proposedLegalName` | Trường `ProposedLegalName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedTaxId` | Mã số thuế đề nghị, đã chuẩn hóa (13 chữ số luôn có dấu `-`) | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc; đúng chữ số kiểm tra | `null` |
| `request.proposedDisplayName` | Trường `ProposedDisplayName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedShortName` | Trường `ProposedShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactEmail` | Trường `ProposedContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactPhone` | Trường `ProposedContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedAddressText` | Trường `ProposedAddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.requestedByAccountId` | Trường `RequestedByAccountId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.submittedAt` | Trường `SubmittedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decidedAt` | Trường `DecidedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decisionReason` | Trường `DecisionReason` của `TenantChangeRequestView`. The platform's latest message: what to supplement or why the request was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.version` | Trường `Version` của `TenantChangeRequestView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `TenantChangeRequestView` | `TenantCurrentValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.shortName` | Trường `ShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactEmail` | Trường `ContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactPhone` | Trường `ContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.addressText` | Trường `AddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `current.taxId` | Mã số thuế hiện tại của hiệp hội; null với hiệp hội tạo trước khi thu thập mã số thuế | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `attachments` | Trường `Attachments` của `TenantChangeRequestView` | `array<TenantChangeAttachmentInfo>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `attachments[].attachmentId` | Trường `AttachmentId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].contentType` | Trường `ContentType` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `attachments[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `attachments[].submitted` | Trường `Submitted` của `TenantChangeRequestView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `attachments[].documentTypeCode` | Trường `DocumentTypeCode` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `attachments[].documentTypeName` | Trường `DocumentTypeName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantName` | Trường `TenantName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/change-requests/{requestId}",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-Get-52caf69dd674-activity.svg)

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
    N3["TenantChangeRequestsController.Get"]
    N2 --> N3
    N4["GetTenantChangeRequestQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantChangeRequestStore.FindAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-Get-52caf69dd674-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `Get` |
| GetTenantChangeRequestQueryHandler | `Handle` |
| TenantChangeRequestStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as GetTenantChangeRequestQueryHandler
    participant P3 as TenantChangeRequestStore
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

## 3. POST /api/tenants/{tenantId}/change-requests

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `TenantChangeRequestsController`. Luồng được xử lý bởi `CreateTenantChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `CHANGE_REQUEST_EMPTY` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/change-requests HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests` |

Body `input` — `TenantChangeRequestInput`:
```json
{
  "reason": "Ví dụ",
  "legalName": null,
  "taxId": null,
  "displayName": null,
  "shortName": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `TenantChangeRequestInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `legalName` | Trường `LegalName` của `TenantChangeRequestInput` | `string` | Cho phép null | Xem Validation | `null` |
| `taxId` | Mã số thuế đề nghị; để trống nếu không đổi. Đổi mã số thuế cần đính kèm giấy tờ chứng minh khi gửi | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số dạng `0123456787-001`; đúng chữ số kiểm tra | `null` |
| `displayName` | Tên hiển thị | `string` | Cho phép null | Xem Validation | `null` |
| `shortName` | Trường `ShortName` của `TenantChangeRequestInput` | `string` | Cho phép null | Xem Validation | `null` |
| `contactEmail` | Trường `ContactEmail` của `TenantChangeRequestInput` | `string` | Cho phép null | Xem Validation | `null` |
| `contactPhone` | Trường `ContactPhone` của `TenantChangeRequestInput` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `TenantChangeRequestInput` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `TenantChangeRequestView` (ví dụ):
```json
{
  "request": {
    "requestId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reason": "Ví dụ",
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedShortName": null,
    "proposedContactEmail": null,
    "proposedContactPhone": null,
    "proposedAddressText": null,
    "requestedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "shortName": null,
    "contactEmail": null,
    "contactPhone": null,
    "addressText": null,
    "status": "ACTIVE",
    "taxId": "0101248141"
  },
  "attachments": [
    {
      "attachmentId": "11111111-1111-4111-8111-111111111111",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "submitted": false,
      "documentTypeCode": null,
      "documentTypeName": null
    }
  ],
  "tenantName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `request` | Trường `Request` của `TenantChangeRequestView` | `TenantChangeRequest` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `request.requestId` | Trường `RequestId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_TENANT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `request.reason` | Trường `Reason` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `request.proposedLegalName` | Trường `ProposedLegalName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedTaxId` | Mã số thuế đề nghị, đã chuẩn hóa (13 chữ số luôn có dấu `-`) | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc; đúng chữ số kiểm tra | `null` |
| `request.proposedDisplayName` | Trường `ProposedDisplayName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedShortName` | Trường `ProposedShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactEmail` | Trường `ProposedContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactPhone` | Trường `ProposedContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedAddressText` | Trường `ProposedAddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.requestedByAccountId` | Trường `RequestedByAccountId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.submittedAt` | Trường `SubmittedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decidedAt` | Trường `DecidedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decisionReason` | Trường `DecisionReason` của `TenantChangeRequestView`. The platform's latest message: what to supplement or why the request was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.version` | Trường `Version` của `TenantChangeRequestView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `TenantChangeRequestView` | `TenantCurrentValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.shortName` | Trường `ShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactEmail` | Trường `ContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactPhone` | Trường `ContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.addressText` | Trường `AddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `current.taxId` | Mã số thuế hiện tại của hiệp hội; null với hiệp hội tạo trước khi thu thập mã số thuế | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `attachments` | Trường `Attachments` của `TenantChangeRequestView` | `array<TenantChangeAttachmentInfo>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `attachments[].attachmentId` | Trường `AttachmentId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].contentType` | Trường `ContentType` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `attachments[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `attachments[].submitted` | Trường `Submitted` của `TenantChangeRequestView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `attachments[].documentTypeCode` | Trường `DocumentTypeCode` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `attachments[].documentTypeName` | Trường `DocumentTypeName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantName` | Trường `TenantName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Invalid text. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | ContactEmail is invalid. |
| 400 | `DomainValidationException` | ContactPhone is invalid. |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `CHANGE_REQUEST_ALREADY_OPEN` | The association already has an open change request. |
| 409 | `CHANGE_REQUEST_ALREADY_OPEN` | The association already has an open change request. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | The change request changed concurrently. |
| 409 | `ConflictException` | The change request conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/change-requests",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.
| 400 | `TENANT_TAX_ID_INVALID` | Mã số thuế không gồm 10 chữ số (hoặc 13 chữ số dạng `0123456787-001` của đơn vị phụ thuộc) hoặc sai chữ số kiểm tra. |
| 409 | `TENANT_TAX_ID_IN_USE` | Mã số thuế đã thuộc một hiệp hội khác. |

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-Create-0e5318926847-activity.svg)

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
    N3["TenantChangeRequestsController.Create"]
    N2 --> N3
    N4["CreateTenantChangeRequestCommandHandler.WriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-Create-0e5318926847-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `Create` |
| CreateTenantChangeRequestCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as CreateTenantChangeRequestCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: WriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. PUT /api/tenants/{tenantId}/change-requests/{requestId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `TenantChangeRequestsController`. Luồng được xử lý bởi `UpdateTenantChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/{requestId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/{requestId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `CHANGE_REQUEST_NOT_EDITABLE` |
| `Quyền truy cập đúng hiệp hội` |
| `CHANGE_REQUEST_EMPTY` |

### Request sample

```http
PUT /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}` |

Body `input` — `TenantChangeRequestUpdate`:
```json
{
  "version": 1,
  "reason": "Ví dụ",
  "legalName": null,
  "taxId": null,
  "displayName": null,
  "shortName": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantChangeRequestUpdate` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `reason` | Trường `Reason` của `TenantChangeRequestUpdate` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `legalName` | Trường `LegalName` của `TenantChangeRequestUpdate` | `string` | Cho phép null | Xem Validation | `null` |
| `taxId` | Mã số thuế đề nghị; để trống nếu không đổi. Đổi mã số thuế cần đính kèm giấy tờ chứng minh khi gửi | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số dạng `0123456787-001`; đúng chữ số kiểm tra | `null` |
| `displayName` | Tên hiển thị | `string` | Cho phép null | Xem Validation | `null` |
| `shortName` | Trường `ShortName` của `TenantChangeRequestUpdate` | `string` | Cho phép null | Xem Validation | `null` |
| `contactEmail` | Trường `ContactEmail` của `TenantChangeRequestUpdate` | `string` | Cho phép null | Xem Validation | `null` |
| `contactPhone` | Trường `ContactPhone` của `TenantChangeRequestUpdate` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `TenantChangeRequestUpdate` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `TenantChangeRequestView` (ví dụ):
```json
{
  "request": {
    "requestId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reason": "Ví dụ",
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedShortName": null,
    "proposedContactEmail": null,
    "proposedContactPhone": null,
    "proposedAddressText": null,
    "requestedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "shortName": null,
    "contactEmail": null,
    "contactPhone": null,
    "addressText": null,
    "status": "ACTIVE",
    "taxId": "0101248141"
  },
  "attachments": [
    {
      "attachmentId": "11111111-1111-4111-8111-111111111111",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "submitted": false,
      "documentTypeCode": null,
      "documentTypeName": null
    }
  ],
  "tenantName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `request` | Trường `Request` của `TenantChangeRequestView` | `TenantChangeRequest` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `request.requestId` | Trường `RequestId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_TENANT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `request.reason` | Trường `Reason` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `request.proposedLegalName` | Trường `ProposedLegalName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedTaxId` | Mã số thuế đề nghị, đã chuẩn hóa (13 chữ số luôn có dấu `-`) | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc; đúng chữ số kiểm tra | `null` |
| `request.proposedDisplayName` | Trường `ProposedDisplayName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedShortName` | Trường `ProposedShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactEmail` | Trường `ProposedContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactPhone` | Trường `ProposedContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedAddressText` | Trường `ProposedAddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.requestedByAccountId` | Trường `RequestedByAccountId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.submittedAt` | Trường `SubmittedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decidedAt` | Trường `DecidedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decisionReason` | Trường `DecisionReason` của `TenantChangeRequestView`. The platform's latest message: what to supplement or why the request was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.version` | Trường `Version` của `TenantChangeRequestView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `TenantChangeRequestView` | `TenantCurrentValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.shortName` | Trường `ShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactEmail` | Trường `ContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactPhone` | Trường `ContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.addressText` | Trường `AddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `current.taxId` | Mã số thuế hiện tại của hiệp hội; null với hiệp hội tạo trước khi thu thập mã số thuế | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `attachments` | Trường `Attachments` của `TenantChangeRequestView` | `array<TenantChangeAttachmentInfo>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `attachments[].attachmentId` | Trường `AttachmentId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].contentType` | Trường `ContentType` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `attachments[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `attachments[].submitted` | Trường `Submitted` của `TenantChangeRequestView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `attachments[].documentTypeCode` | Trường `DocumentTypeCode` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `attachments[].documentTypeName` | Trường `DocumentTypeName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantName` | Trường `TenantName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Invalid text. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | ContactEmail is invalid. |
| 400 | `DomainValidationException` | ContactPhone is invalid. |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `CHANGE_REQUEST_ALREADY_OPEN` | The association already has an open change request. |
| 409 | `CONCURRENCY_CONFLICT` | Change request changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | The change request changed concurrently. |
| 409 | `ConflictException` | The change request conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/change-requests/{requestId}",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.
| 400 | `TENANT_TAX_ID_INVALID` | Mã số thuế không gồm 10 chữ số (hoặc 13 chữ số dạng `0123456787-001` của đơn vị phụ thuộc) hoặc sai chữ số kiểm tra. |
| 409 | `TENANT_TAX_ID_IN_USE` | Mã số thuế đã thuộc một hiệp hội khác. |

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-Update-14d8063ee21a-activity.svg)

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
    N3["TenantChangeRequestsController.Update"]
    N2 --> N3
    N4["UpdateTenantChangeRequestCommandHandler.WriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-Update-14d8063ee21a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `Update` |
| UpdateTenantChangeRequestCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as UpdateTenantChangeRequestCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: WriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/tenants/{tenantId}/change-requests/{requestId}/submit

Action: `Submit`.

### Overview

Thực hiện thao tác `Submit` của `TenantChangeRequestsController`. Luồng được xử lý bởi `SubmitTenantChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/submit` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/{requestId}/submit` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/{requestId}/submit` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_CHANGE_REQUEST_TRANSITION` |
| `CHANGE_REQUEST_EMPTY` |
| `LEGAL_CHANGE_DOCUMENT_REQUIRED` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111/submit HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/submit` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/submit` |

Body `input` — `TenantChangeVersion`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantChangeVersion` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `TenantChangeRequestView` (ví dụ):
```json
{
  "request": {
    "requestId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reason": "Ví dụ",
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedShortName": null,
    "proposedContactEmail": null,
    "proposedContactPhone": null,
    "proposedAddressText": null,
    "requestedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "shortName": null,
    "contactEmail": null,
    "contactPhone": null,
    "addressText": null,
    "status": "ACTIVE",
    "taxId": "0101248141"
  },
  "attachments": [
    {
      "attachmentId": "11111111-1111-4111-8111-111111111111",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "submitted": false,
      "documentTypeCode": null,
      "documentTypeName": null
    }
  ],
  "tenantName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `request` | Trường `Request` của `TenantChangeRequestView` | `TenantChangeRequest` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `request.requestId` | Trường `RequestId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_TENANT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `request.reason` | Trường `Reason` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `request.proposedLegalName` | Trường `ProposedLegalName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedTaxId` | Mã số thuế đề nghị, đã chuẩn hóa (13 chữ số luôn có dấu `-`) | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc; đúng chữ số kiểm tra | `null` |
| `request.proposedDisplayName` | Trường `ProposedDisplayName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedShortName` | Trường `ProposedShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactEmail` | Trường `ProposedContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactPhone` | Trường `ProposedContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedAddressText` | Trường `ProposedAddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.requestedByAccountId` | Trường `RequestedByAccountId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.submittedAt` | Trường `SubmittedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decidedAt` | Trường `DecidedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decisionReason` | Trường `DecisionReason` của `TenantChangeRequestView`. The platform's latest message: what to supplement or why the request was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.version` | Trường `Version` của `TenantChangeRequestView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `TenantChangeRequestView` | `TenantCurrentValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.shortName` | Trường `ShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactEmail` | Trường `ContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactPhone` | Trường `ContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.addressText` | Trường `AddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `current.taxId` | Mã số thuế hiện tại của hiệp hội; null với hiệp hội tạo trước khi thu thập mã số thuế | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `attachments` | Trường `Attachments` của `TenantChangeRequestView` | `array<TenantChangeAttachmentInfo>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `attachments[].attachmentId` | Trường `AttachmentId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].contentType` | Trường `ContentType` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `attachments[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `attachments[].submitted` | Trường `Submitted` của `TenantChangeRequestView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `attachments[].documentTypeCode` | Trường `DocumentTypeCode` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `attachments[].documentTypeName` | Trường `DocumentTypeName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantName` | Trường `TenantName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `CHANGE_REQUEST_ALREADY_OPEN` | The association already has an open change request. |
| 409 | `CONCURRENCY_CONFLICT` | Change request changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | The change request changed concurrently. |
| 409 | `ConflictException` | The change request conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/change-requests/{requestId}/submit",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.
| 409 | `TENANT_TAX_ID_IN_USE` | Mã số thuế đã thuộc một hiệp hội khác. |

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-Submit-2c863cd47f2b-activity.svg)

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
    N3["TenantChangeRequestsController.Submit"]
    N2 --> N3
    N4["SubmitTenantChangeRequestCommandHandler.WriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-Submit-2c863cd47f2b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `Submit` |
| SubmitTenantChangeRequestCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as SubmitTenantChangeRequestCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Submit
    P1->>P2: WriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/tenants/{tenantId}/change-requests/{requestId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `TenantChangeRequestsController`. Luồng được xử lý bởi `CancelTenantChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/{requestId}/cancel` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/{requestId}/cancel` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_CHANGE_REQUEST_TRANSITION` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/cancel` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/cancel` |

Body `input` — `TenantChangeVersion`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantChangeVersion` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `TenantChangeRequestView` (ví dụ):
```json
{
  "request": {
    "requestId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reason": "Ví dụ",
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedShortName": null,
    "proposedContactEmail": null,
    "proposedContactPhone": null,
    "proposedAddressText": null,
    "requestedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "shortName": null,
    "contactEmail": null,
    "contactPhone": null,
    "addressText": null,
    "status": "ACTIVE",
    "taxId": "0101248141"
  },
  "attachments": [
    {
      "attachmentId": "11111111-1111-4111-8111-111111111111",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "submitted": false,
      "documentTypeCode": null,
      "documentTypeName": null
    }
  ],
  "tenantName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `request` | Trường `Request` của `TenantChangeRequestView` | `TenantChangeRequest` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `request.requestId` | Trường `RequestId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_TENANT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `request.reason` | Trường `Reason` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `request.proposedLegalName` | Trường `ProposedLegalName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedTaxId` | Mã số thuế đề nghị, đã chuẩn hóa (13 chữ số luôn có dấu `-`) | `string` | Cho phép null | 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc; đúng chữ số kiểm tra | `null` |
| `request.proposedDisplayName` | Trường `ProposedDisplayName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedShortName` | Trường `ProposedShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactEmail` | Trường `ProposedContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedContactPhone` | Trường `ProposedContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.proposedAddressText` | Trường `ProposedAddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.requestedByAccountId` | Trường `RequestedByAccountId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `request.submittedAt` | Trường `SubmittedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decidedAt` | Trường `DecidedAt` của `TenantChangeRequestView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.decisionReason` | Trường `DecisionReason` của `TenantChangeRequestView`. The platform's latest message: what to supplement or why the request was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `request.version` | Trường `Version` của `TenantChangeRequestView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `TenantChangeRequestView` | `TenantCurrentValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.shortName` | Trường `ShortName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactEmail` | Trường `ContactEmail` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.contactPhone` | Trường `ContactPhone` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.addressText` | Trường `AddressText` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `current.taxId` | Mã số thuế hiện tại của hiệp hội; null với hiệp hội tạo trước khi thu thập mã số thuế | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `attachments` | Trường `Attachments` của `TenantChangeRequestView` | `array<TenantChangeAttachmentInfo>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `attachments[].attachmentId` | Trường `AttachmentId` của `TenantChangeRequestView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].contentType` | Trường `ContentType` của `TenantChangeRequestView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `attachments[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `attachments[].submitted` | Trường `Submitted` của `TenantChangeRequestView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `attachments[].documentTypeCode` | Trường `DocumentTypeCode` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `attachments[].documentTypeName` | Trường `DocumentTypeName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantName` | Trường `TenantName` của `TenantChangeRequestView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `CHANGE_REQUEST_ALREADY_OPEN` | The association already has an open change request. |
| 409 | `CONCURRENCY_CONFLICT` | Change request changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | The change request changed concurrently. |
| 409 | `ConflictException` | The change request conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/change-requests/{requestId}/cancel",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-Cancel-ac05e29ed9e5-activity.svg)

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
    N3["TenantChangeRequestsController.Cancel"]
    N2 --> N3
    N4["CancelTenantChangeRequestCommandHandler.WriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-Cancel-ac05e29ed9e5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `Cancel` |
| CancelTenantChangeRequestCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as CancelTenantChangeRequestCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: WriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/tenants/{tenantId}/change-requests/{requestId}/attachments

Action: `Upload`.

### Overview

Thực hiện thao tác `Upload` của `TenantChangeRequestsController`. Luồng được xử lý bởi `UploadTenantChangeAttachmentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/{requestId}/attachments` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/{requestId}/attachments` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 5400000 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `CHANGE_REQUEST_NOT_EDITABLE` |
| `ATTACHMENT_LIMIT_REACHED` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111/attachments HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Field form-data | `integer (int64)` | Theo binding | Xem Validation | `1` |
| `file` | Field form-data | `file` | Theo binding | Xem Validation | `example.png` |
| `documentType` | Field form-data | `string` | Theo binding | Xem Validation | `None` |

### Response sample

Schema `TenantChangeAttachmentInfo` (ví dụ):
```json
{
  "attachmentId": "11111111-1111-4111-8111-111111111111",
  "fileName": "Ví dụ",
  "contentType": "Ví dụ",
  "size": 1,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "submitted": false,
  "documentTypeCode": null,
  "documentTypeName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `attachmentId` | Trường `AttachmentId` của `TenantChangeAttachmentInfo` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `TenantChangeAttachmentInfo` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `submitted` | Trường `Submitted` của `TenantChangeAttachmentInfo` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentTypeCode` | Trường `DocumentTypeCode` của `TenantChangeAttachmentInfo` | `string` | Cho phép null | Xem Validation | `null` |
| `documentTypeName` | Trường `DocumentTypeName` của `TenantChangeAttachmentInfo` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ATTACHMENT_INVALID` | Attachment must be at most 5 MB. |
| 400 | `ATTACHMENT_INVALID` | Attachment must be a file of at most 5 MB. |
| 400 | `ATTACHMENT_INVALID` | Only PDF, PNG and JPEG files are accepted. |
| 400 | `DOCUMENT_TYPE_REQUIRED` | Choose the document type of this file. |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `CHANGE_REQUEST_ALREADY_OPEN` | The association already has an open change request. |
| 409 | `CONCURRENCY_CONFLICT` | Change request changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | The change request changed concurrently. |
| 409 | `ConflictException` | The change request conflicts with current data. |
| 409 | `DOCUMENT_TYPE_NOT_ACTIVE` | This document type is not accepted for associations. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/change-requests/{requestId}/attachments",
  "detail": "Attachment must be at most 5 MB.",
  "code": "ATTACHMENT_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-Upload-edb3dc3844e5-activity.svg)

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
    N3["TenantChangeRequestsController.Upload"]
    N2 --> N3
    N4["UploadTenantChangeAttachmentCommandHandler.WriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-Upload-edb3dc3844e5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `Upload` |
| UploadTenantChangeAttachmentCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as UploadTenantChangeAttachmentCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Upload
    P1->>P2: WriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. DELETE /api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}

Action: `DeleteAttachment`.

### Overview

Xóa/thu hồi thao tác `DeleteAttachment` của `TenantChangeRequestsController`. Luồng được xử lý bởi `DeleteTenantChangeAttachmentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `CHANGE_REQUEST_NOT_EDITABLE` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
DELETE /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111/attachments/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}` |
| `attachmentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}` |

Body `input` — `TenantChangeVersion`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantChangeVersion` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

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
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Attachment was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `CHANGE_REQUEST_ALREADY_OPEN` | The association already has an open change request. |
| 409 | `CONCURRENCY_CONFLICT` | Change request changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |
| 409 | `ConflictException` | Tenant must be ACTIVE for operational access. |
| 409 | `ConflictException` | The change request changed concurrently. |
| 409 | `ConflictException` | The change request conflicts with current data. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-DeleteAttachment-a5b7302ee2d8-activity.svg)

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
    N3["TenantChangeRequestsController.DeleteAttachment"]
    N2 --> N3
    N4["DeleteTenantChangeAttachmentCommandHandler.WriteAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationalPolicy.EnsureAsync"]
    N5 --> N6
    N7["TenantPolicyStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-DeleteAttachment-a5b7302ee2d8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `DeleteAttachment` |
| DeleteTenantChangeAttachmentCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as DeleteTenantChangeAttachmentCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE DeleteAttachment
    P1->>P2: WriteAsync
    P2->>P3: EnsureAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 9. GET /api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}/view

Action: `View`.

### Overview

Đọc/tra cứu thao tác `View` của `TenantChangeRequestsController`. Luồng được xử lý bởi `DownloadTenantChangeAttachmentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}/view` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}/view` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111/attachments/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view` |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view` |
| `attachmentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantChangeAttachmentFile` (ví dụ):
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
| `contentType` | Trường `ContentType` của `TenantChangeAttachmentFile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `TenantChangeAttachmentFile` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Attachment was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/change-requests/{requestId}/attachments/{attachmentId}/view",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-View-817a01b80528-activity.svg)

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
    N3["TenantChangeRequestsController.View"]
    N2 --> N3
    N4["DownloadTenantChangeAttachmentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantChangeRequestStore.FindAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-View-817a01b80528-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `View` |
| DownloadTenantChangeAttachmentQueryHandler | `Handle` |
| TenantChangeRequestStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as DownloadTenantChangeAttachmentQueryHandler
    participant P3 as TenantChangeRequestStore
    participant P4 as PostgreSQL
    P0->>P1: GET View
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. GET /api/tenants/{tenantId}/profile-changes

Action: `ProfileChanges`.

### Overview

Đọc/tra cứu thao tác `ProfileChanges` của `TenantChangeRequestsController`. Luồng được xử lý bởi `GetTenantProfileChangesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/profile-changes` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/profile-changes` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/profile-changes` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/profile-changes HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/profile-changes` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<TenantProfileChangeView>` (ví dụ):
```json
[
  {
    "changeId": "11111111-1111-4111-8111-111111111111",
    "field": "Ví dụ",
    "oldValue": null,
    "newValue": null,
    "source": "TENANT_EDIT",
    "requestId": null,
    "changedAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].changeId` | Trường `ChangeId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].field` | Trường `Field` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].oldValue` | Trường `OldValue` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].newValue` | Trường `NewValue` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].source` | Trường `Source` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `TENANT_EDIT`, `REQUEST_APPROVED` | `"TENANT_EDIT"` |
| `[].requestId` | Trường `RequestId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].changedAt` | Trường `ChangedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/profile-changes",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-ProfileChanges-4bd7b3e717e7-activity.svg)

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
    N3["TenantChangeRequestsController.ProfileChanges"]
    N2 --> N3
    N4["GetTenantProfileChangesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantChangeRequestStore.ProfileChangesAsync"]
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

![Sequence Diagram](diagrams/TenantChangeRequestsController-ProfileChanges-4bd7b3e717e7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `ProfileChanges` |
| GetTenantProfileChangesQueryHandler | `Handle` |
| TenantChangeRequestStore | `ProfileChangesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as GetTenantProfileChangesQueryHandler
    participant P3 as TenantChangeRequestStore
    participant P4 as PostgreSQL
    P0->>P1: GET ProfileChanges
    P1->>P2: Handle
    P2->>P3: ProfileChangesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 11. GET /api/tenants/{tenantId}/change-requests/document-types

Action: `DocumentTypes`.

### Overview

Đọc/tra cứu thao tác `DocumentTypes` của `TenantChangeRequestsController`. Luồng được xử lý bởi `GetTenantChangeDocumentTypesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/change-requests/document-types` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/change-requests/document-types` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/change-requests/document-types` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/change-requests/document-types HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/change-requests/document-types` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AssociationDocumentType>` (ví dụ):
```json
[
  {
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "description": null,
    "required": false
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `[].required` | Trường `Required` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/change-requests/document-types",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantChangeRequestsController-DocumentTypes-e8ca39eed24a-activity.svg)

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
    N3["TenantChangeRequestsController.DocumentTypes"]
    N2 --> N3
    N4["GetTenantChangeDocumentTypesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationDocumentCatalogClient.ListAsync"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantChangeRequestsController-DocumentTypes-e8ca39eed24a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantChangeRequestsController | `DocumentTypes` |
| GetTenantChangeDocumentTypesQueryHandler | `Handle` |
| AssociationDocumentCatalogClient | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantChangeRequestsController
    participant P2 as GetTenantChangeDocumentTypesQueryHandler
    participant P3 as AssociationDocumentCatalogClient
    P0->>P1: GET DocumentTypes
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
