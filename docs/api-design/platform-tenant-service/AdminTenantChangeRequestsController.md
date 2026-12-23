# AdminTenantChangeRequestsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminTenantChangeRequestsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/tenant-change-requests` | `Queue` | [Chi tiết](#1-get-apiadmintenant-change-requests) |
| 2 | `GET` | `/api/admin/tenant-change-requests/{requestId}` | `Get` | [Chi tiết](#2-get-apiadmintenant-change-requestsrequestid) |
| 3 | `POST` | `/api/admin/tenant-change-requests/{requestId}/approve` | `Approve` | [Chi tiết](#3-post-apiadmintenant-change-requestsrequestidapprove) |
| 4 | `POST` | `/api/admin/tenant-change-requests/{requestId}/reject` | `Reject` | [Chi tiết](#4-post-apiadmintenant-change-requestsrequestidreject) |
| 5 | `POST` | `/api/admin/tenant-change-requests/{requestId}/request-more-info` | `MoreInfo` | [Chi tiết](#5-post-apiadmintenant-change-requestsrequestidrequest-more-info) |
| 6 | `GET` | `/api/admin/tenant-change-requests/{requestId}/attachments/{attachmentId}/view` | `View` | [Chi tiết](#6-get-apiadmintenant-change-requestsrequestidattachmentsattachmentidview) |
| 7 | `GET` | `/api/admin/tenants/{tenantId}/profile-changes` | `ProfileChanges` | [Chi tiết](#7-get-apiadmintenantstenantidprofile-changes) |

## 1. GET /api/admin/tenant-change-requests

Action: `Queue`.

### Overview

Đọc/tra cứu thao tác `Queue` của `AdminTenantChangeRequestsController`. Luồng được xử lý bởi `GetTenantChangeRequestQueueQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenant-change-requests` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenant-change-requests` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenant-change-requests` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenant-change-requests?tenantId=11111111-1111-4111-8111-111111111111&status=ACTIVE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `status` | query | `string` | Default: Không khai báo | Xem Validation |
| `reviewOverdue` | query | `boolean` | Default: `false` | `true`: chỉ yêu cầu `SUBMITTED` đã chờ duyệt quá 7 ngày kể từ lần nộp gần nhất |

Yêu cầu chờ duyệt đứng trước, chờ lâu nhất ở trên cùng.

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_STATUS` | Unknown change request status. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenant-change-requests",
  "detail": "Unknown change request status.",
  "code": "INVALID_STATUS"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantChangeRequestsController-Queue-addd9872fa04-activity.svg)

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
    N3["AdminTenantChangeRequestsController.Queue"]
    N2 --> N3
    N4["GetTenantChangeRequestQueueQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantChangeRequestStore.ListAsync"]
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

![Sequence Diagram](diagrams/AdminTenantChangeRequestsController-Queue-addd9872fa04-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantChangeRequestsController | `Queue` |
| GetTenantChangeRequestQueueQueryHandler | `Handle` |
| TenantChangeRequestStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantChangeRequestsController
    participant P2 as GetTenantChangeRequestQueueQueryHandler
    participant P3 as TenantChangeRequestStore
    participant P4 as PostgreSQL
    P0->>P1: GET Queue
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/tenant-change-requests/{requestId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminTenantChangeRequestsController`. Luồng được xử lý bởi `GetTenantChangeRequestQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenant-change-requests/{requestId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenant-change-requests/{requestId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenant-change-requests/{requestId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/admin/tenant-change-requests/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenant-change-requests/{requestId:guid}` |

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
  "instance": "/api/admin/tenant-change-requests/{requestId}",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantChangeRequestsController-Get-591dda230d39-activity.svg)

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
    N3["AdminTenantChangeRequestsController.Get"]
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

![Sequence Diagram](diagrams/AdminTenantChangeRequestsController-Get-591dda230d39-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantChangeRequestsController | `Get` |
| GetTenantChangeRequestQueryHandler | `Handle` |
| TenantChangeRequestStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantChangeRequestsController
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

## 3. POST /api/admin/tenant-change-requests/{requestId}/approve

Action: `Approve`.

### Overview

Khi yêu cầu có mã số thuế mới, mã được áp dụng cho hiệp hội và ghi vào lịch sử hồ sơ (trường `TAX_ID`); mã đã thuộc hiệp hội khác thì không duyệt được.

Thực hiện thao tác `Approve` của `AdminTenantChangeRequestsController`. Luồng được xử lý bởi `ApproveTenantChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenant-change-requests/{requestId:guid}/approve` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenant-change-requests/{requestId}/approve` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenant-change-requests/{requestId}/approve` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_CHANGE_REQUEST_TRANSITION` |

### Request sample

```http
POST /api/admin/tenant-change-requests/11111111-1111-4111-8111-111111111111/approve HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenant-change-requests/{requestId:guid}/approve` |

Body `input` — `TenantChangeDecision`:
```json
{
  "version": 1,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantChangeDecision` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `reason` | Trường `Reason` của `TenantChangeDecision` | `string` | Cho phép null | Xem Validation | `null` |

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
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | ContactEmail is invalid. |
| 400 | `DomainValidationException` | ContactPhone is invalid. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "instance": "/api/admin/tenant-change-requests/{requestId}/approve",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.
| 409 | `TENANT_TAX_ID_IN_USE` | Mã số thuế đã thuộc một hiệp hội khác. |

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantChangeRequestsController-Approve-f976dc3f8ede-activity.svg)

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
    N3["AdminTenantChangeRequestsController.Approve"]
    N2 --> N3
    N4["ApproveTenantChangeRequestCommandHandler.WriteAsync"]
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

![Sequence Diagram](diagrams/AdminTenantChangeRequestsController-Approve-f976dc3f8ede-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantChangeRequestsController | `Approve` |
| ApproveTenantChangeRequestCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantChangeRequestsController
    participant P2 as ApproveTenantChangeRequestCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Approve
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

## 4. POST /api/admin/tenant-change-requests/{requestId}/reject

Action: `Reject`.

### Overview

Thực hiện thao tác `Reject` của `AdminTenantChangeRequestsController`. Luồng được xử lý bởi `RejectTenantChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenant-change-requests/{requestId:guid}/reject` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenant-change-requests/{requestId}/reject` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenant-change-requests/{requestId}/reject` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_CHANGE_REQUEST_TRANSITION` |

### Request sample

```http
POST /api/admin/tenant-change-requests/11111111-1111-4111-8111-111111111111/reject HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenant-change-requests/{requestId:guid}/reject` |

Body `input` — `TenantChangeDecision`:
```json
{
  "version": 1,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantChangeDecision` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `reason` | Trường `Reason` của `TenantChangeDecision` | `string` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "instance": "/api/admin/tenant-change-requests/{requestId}/reject",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantChangeRequestsController-Reject-ac22ba60bc9a-activity.svg)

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
    N3["AdminTenantChangeRequestsController.Reject"]
    N2 --> N3
    N4["RejectTenantChangeRequestCommandHandler.WriteAsync"]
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

![Sequence Diagram](diagrams/AdminTenantChangeRequestsController-Reject-ac22ba60bc9a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantChangeRequestsController | `Reject` |
| RejectTenantChangeRequestCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantChangeRequestsController
    participant P2 as RejectTenantChangeRequestCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reject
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

## 5. POST /api/admin/tenant-change-requests/{requestId}/request-more-info

Action: `MoreInfo`.

### Overview

Thực hiện thao tác `MoreInfo` của `AdminTenantChangeRequestsController`. Luồng được xử lý bởi `RequestTenantChangeInformationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenant-change-requests/{requestId:guid}/request-more-info` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenant-change-requests/{requestId}/request-more-info` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenant-change-requests/{requestId}/request-more-info` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INVALID_CHANGE_REQUEST_TRANSITION` |

### Request sample

```http
POST /api/admin/tenant-change-requests/11111111-1111-4111-8111-111111111111/request-more-info HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenant-change-requests/{requestId:guid}/request-more-info` |

Body `input` — `TenantChangeDecision`:
```json
{
  "version": 1,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantChangeDecision` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `reason` | Trường `Reason` của `TenantChangeDecision` | `string` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | A current effective ACTIVE subscription is required for operational access. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Change request was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Tenant profile was not found. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "instance": "/api/admin/tenant-change-requests/{requestId}/request-more-info",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantChangeRequestsController-MoreInfo-8c9cd5d7f63f-activity.svg)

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
    N3["AdminTenantChangeRequestsController.MoreInfo"]
    N2 --> N3
    N4["RequestTenantChangeInformationCommandHandler.WriteAsync"]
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

![Sequence Diagram](diagrams/AdminTenantChangeRequestsController-MoreInfo-8c9cd5d7f63f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantChangeRequestsController | `MoreInfo` |
| RequestTenantChangeInformationCommandHandler | `WriteAsync` |
| TenantOperationalPolicy | `EnsureAsync` |
| TenantPolicyStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantChangeRequestsController
    participant P2 as RequestTenantChangeInformationCommandHandler
    participant P3 as TenantOperationalPolicy
    participant P4 as TenantPolicyStore
    participant P5 as PostgreSQL
    P0->>P1: POST MoreInfo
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

## 6. GET /api/admin/tenant-change-requests/{requestId}/attachments/{attachmentId}/view

Action: `View`.

### Overview

Đọc/tra cứu thao tác `View` của `AdminTenantChangeRequestsController`. Luồng được xử lý bởi `DownloadTenantChangeAttachmentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenant-change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenant-change-requests/{requestId}/attachments/{attachmentId}/view` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenant-change-requests/{requestId}/attachments/{attachmentId}/view` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/admin/tenant-change-requests/11111111-1111-4111-8111-111111111111/attachments/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `requestId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenant-change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view` |
| `attachmentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenant-change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view` |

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
  "instance": "/api/admin/tenant-change-requests/{requestId}/attachments/{attachmentId}/view",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantChangeRequestsController-View-4224b57d25b8-activity.svg)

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
    N3["AdminTenantChangeRequestsController.View"]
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

![Sequence Diagram](diagrams/AdminTenantChangeRequestsController-View-4224b57d25b8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantChangeRequestsController | `View` |
| DownloadTenantChangeAttachmentQueryHandler | `Handle` |
| TenantChangeRequestStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantChangeRequestsController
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

## 7. GET /api/admin/tenants/{tenantId}/profile-changes

Action: `ProfileChanges`.

### Overview

Đọc/tra cứu thao tác `ProfileChanges` của `AdminTenantChangeRequestsController`. Luồng được xử lý bởi `GetTenantProfileChangesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/profile-changes` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/profile-changes` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/profile-changes` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111/profile-changes HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/profile-changes` |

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
  "instance": "/api/admin/tenants/{tenantId}/profile-changes",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantChangeRequestsController-ProfileChanges-06cfd080c783-activity.svg)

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
    N3["AdminTenantChangeRequestsController.ProfileChanges"]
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

![Sequence Diagram](diagrams/AdminTenantChangeRequestsController-ProfileChanges-06cfd080c783-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantChangeRequestsController | `ProfileChanges` |
| GetTenantProfileChangesQueryHandler | `Handle` |
| TenantChangeRequestStore | `ProfileChangesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantChangeRequestsController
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
