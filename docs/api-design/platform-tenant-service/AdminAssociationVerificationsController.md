# AdminAssociationVerificationsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminAssociationVerificationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/association-verifications` | `Queue` | [Chi tiết](#1-get-apiadminassociation-verifications) |
| 2 | `GET` | `/api/admin/tenants/{tenantId}/legal-verification` | `Get` | [Chi tiết](#2-get-apiadmintenantstenantidlegal-verification) |
| 3 | `GET` | `/api/admin/tenants/{tenantId}/legal-verification/documents/{documentId}/view` | `View` | [Chi tiết](#3-get-apiadmintenantstenantidlegal-verificationdocumentsdocumentidview) |
| 4 | `POST` | `/api/admin/tenants/{tenantId}/legal-verification/reverification` | `Reverify` | [Chi tiết](#4-post-apiadmintenantstenantidlegal-verificationreverification) |
| 5 | `POST` | `/api/admin/association-verifications/{verificationId}/approve` | `Approve` | [Chi tiết](#5-post-apiadminassociation-verificationsverificationidapprove) |
| 6 | `POST` | `/api/admin/association-verifications/{verificationId}/reject` | `Reject` | [Chi tiết](#6-post-apiadminassociation-verificationsverificationidreject) |
| 7 | `POST` | `/api/admin/association-verifications/{verificationId}/request-more-info` | `MoreInfo` | [Chi tiết](#7-post-apiadminassociation-verificationsverificationidrequest-more-info) |
| 8 | `POST` | `/api/admin/association-verifications/{verificationId}/cancel` | `Cancel` | [Chi tiết](#8-post-apiadminassociation-verificationsverificationidcancel) |
| 9 | `POST` | `/api/admin/association-verifications/{verificationId}/suspend` | `Suspend` | [Chi tiết](#9-post-apiadminassociation-verificationsverificationidsuspend) |

`GET` hồ sơ trả thêm `selfSubmitted` và, khi hồ sơ đang mở, `consequences`: hậu quả của từng thao tác, mỗi mục `{standing, next, code}`. Lệnh quyết định nhận thêm `consequence` (`code` SA đã đọc, không bắt buộc, tối đa 80 ký tự); hậu quả đã đổi thì trả 409 `LEGAL_CONSEQUENCE_CHANGED` và không lưu gì. Hồ sơ `selfSubmitted = true` không hủy được (`LEGAL_VERIFICATION_SELF_SUBMITTED`). Bảng giá trị: [hậu quả của thao tác SA](../../../contracts/api/required-document-enforcement.md#hậu-quả-của-thao-tác-sa).

## 1. GET /api/admin/association-verifications

Action: `Queue`.

### Overview

Đọc/tra cứu thao tác `Queue` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `ListAssociationLegalQueueQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/association-verifications` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/association-verifications` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/association-verifications` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/association-verifications?status=ALL&page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `status` | query | string | SUBMITTED | ALL, OPEN hoặc một trạng thái hồ sơ. OPEN gồm DRAFT, SUBMITTED, NEED_MORE_INFO. |
| `page` | query | integer | 1 | Từ 1 |
| `pageSize` | query | integer | 20 | 1–100 |
| `dueBy` | query | ISO-8601 | tùy chọn | Chỉ lấy hồ sơ có hạn nộp không muộn hơn mốc này, kể cả đã quá hạn. |
| `reviewOverdue` | query | boolean | false | `true`: chỉ hồ sơ `SUBMITTED` đã chờ duyệt quá 7 ngày kể từ lần nộp gần nhất. |

Lọc trước khi phân trang. Hồ sơ chờ duyệt đứng trước, chờ lâu nhất ở trên cùng; các hồ sơ còn lại xếp theo lần cập nhật mới nhất. Khi trùng thời điểm, xếp theo mã hồ sơ tăng dần. Tổng số bản ghi và số trang tính trên toàn bộ kết quả đã lọc.

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResponse<AssociationVerificationQueueItem>` (ví dụ):
```json
{
  "items": [
    {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "tenantName": "Ví dụ",
      "tenantStatus": "ACTIVE",
      "kind": "INITIAL",
      "status": "APPROVED",
      "submittedAt": null,
      "dueAt": null,
      "overdue": false,
      "documentCount": 1,
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "severity": null,
      "decidedAt": null
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items[].verificationId` | Trường `VerificationId` của `AssociationVerificationQueueItem` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantName` | Trường `TenantName` của `AssociationVerificationQueueItem` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].tenantStatus` | Trường `TenantStatus` của `AssociationVerificationQueueItem` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].kind` | Trường `Kind` của `AssociationVerificationQueueItem` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `items[].submittedAt` | Trường `SubmittedAt` của `AssociationVerificationQueueItem` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].dueAt` | Trường `DueAt` của `AssociationVerificationQueueItem` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].overdue` | Trường `Overdue` của `AssociationVerificationQueueItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].documentCount` | Trường `DocumentCount` của `AssociationVerificationQueueItem` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].severity` | Nhóm giấy tờ của yêu cầu | `enum (string)` | Cho phép null | `SUSPEND` (bắt buộc), `NOTICE` (không bắt buộc) | `null` |
| `items[].decidedAt` | Thời điểm duyệt, từ chối hoặc đóng | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGE` | Trang hoặc số dòng không hợp lệ. |
| 400 | `INVALID_STATUS` | Unknown status. |
| 403 | `ForbiddenException` | Super Admin is required. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/association-verifications",
  "detail": "Unknown status.",
  "code": "INVALID_STATUS"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-Queue-1c1adcabead8-activity.svg)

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
    N3["AdminAssociationVerificationsController.Queue"]
    N2 --> N3
    N4["ListAssociationLegalQueueQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationStore.QueueAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-Queue-1c1adcabead8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `Queue` |
| ListAssociationLegalQueueQueryHandler | `Handle` |
| AssociationVerificationStore | `QueueAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as ListAssociationLegalQueueQueryHandler
    participant P3 as AssociationVerificationStore
    participant P4 as PostgreSQL
    P0->>P1: GET Queue
    P1->>P2: Handle
    P2->>P3: QueueAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/tenants/{tenantId}/legal-verification

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `GetAdminAssociationLegalQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/legal-verification` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/legal-verification` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/legal-verification` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111/legal-verification HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/legal-verification` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Association was not found. |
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
  "instance": "/api/admin/tenants/{tenantId}/legal-verification",
  "detail": "Super Admin is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-Get-ce96f3d9db30-activity.svg)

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
    N3["AdminAssociationVerificationsController.Get"]
    N2 --> N3
    N4["GetAdminAssociationLegalQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-Get-ce96f3d9db30-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `Get` |
| GetAdminAssociationLegalQueryHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as GetAdminAssociationLegalQueryHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/admin/tenants/{tenantId}/legal-verification/documents/{documentId}/view

Action: `View`.

### Overview

Đọc/tra cứu thao tác `View` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `ReadAdminAssociationLegalDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/legal-verification/documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/legal-verification/documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111/legal-verification/documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationVerificationFile` (ví dụ):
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
| `contentType` | Trường `ContentType` của `AssociationVerificationFile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `AssociationVerificationFile` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Super Admin is required. |
| 404 | `NotFoundException` | Document was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/admin/tenants/{tenantId}/legal-verification/documents/{documentId}/view",
  "detail": "Super Admin is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-View-7865a629f017-activity.svg)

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
    N3["AdminAssociationVerificationsController.View"]
    N2 --> N3
    N4["ReadAdminAssociationLegalDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ReadLegalFileAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.FindAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-View-7865a629f017-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `View` |
| ReadAdminAssociationLegalDocumentQueryHandler | `Handle` |
| AssociationVerificationContext | `ReadLegalFileAsync` |
| AssociationVerificationStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as ReadAdminAssociationLegalDocumentQueryHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: GET View
    P1->>P2: Handle
    P2->>P3: ReadLegalFileAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/admin/tenants/{tenantId}/legal-verification/reverification

Action: `Reverify`.

### Overview

Thực hiện thao tác `Reverify` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `OpenAssociationReverificationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/legal-verification/reverification` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/legal-verification/reverification` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/legal-verification/reverification` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants/11111111-1111-4111-8111-111111111111/legal-verification/reverification HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/legal-verification/reverification` |

Body `input` — `AssociationReverificationRequest`:
```json
{
  "documentTypes": [
    "Ví dụ"
  ],
  "reason": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `documentTypes` | Trường `DocumentTypes` của `AssociationReverificationRequest` | `array<string>` | Bắt buộc | Bắt buộc; Tối thiểu 1 ký tự/phần tử; Tối đa 10 ký tự/phần tử | `["Ví dụ"]` |
| `reason` | Trường `Reason` của `AssociationReverificationRequest` | `string` | Bắt buộc | Bắt buộc; Tối đa 1000 ký tự/phần tử; Tối thiểu 5 ký tự | `"Ví dụ"` |

Hạn nộp luôn là 14 ngày. `documentTypes` phải toàn loại bắt buộc hoặc toàn loại không bắt buộc; response trả `severity` tương ứng là `SUSPEND` hoặc `NOTICE`. Xem `contracts/api/required-document-enforcement.md`.

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `LEGAL_DOCUMENT_GROUPS_MIXED` | Choose only required or only optional document types. |
| 400 | `LEGAL_DOCUMENT_TYPES_INVALID` | Choose 1 to 10 different document types. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `DOCUMENT_TYPE_NOT_ACTIVE` | A requested document type is not shown to associations. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `LEGAL_VERIFICATION_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/legal-verification/reverification",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-Reverify-9c8a11163255-activity.svg)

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
    N3["AdminAssociationVerificationsController.Reverify"]
    N2 --> N3
    N4["OpenAssociationReverificationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.WriteAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.InLockAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-Reverify-9c8a11163255-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `Reverify` |
| OpenAssociationReverificationCommandHandler | `Handle` |
| AssociationVerificationContext | `WriteAsync` |
| AssociationVerificationStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as OpenAssociationReverificationCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reverify
    P1->>P2: Handle
    P2->>P3: WriteAsync
    P3->>P4: InLockAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/admin/association-verifications/{verificationId}/approve

Action: `Approve`.

### Overview

Thực hiện thao tác `Approve` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `ApproveAssociationLegalCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/association-verifications/{verificationId:guid}/approve` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/association-verifications/{verificationId}/approve` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/association-verifications/{verificationId}/approve` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/association-verifications/11111111-1111-4111-8111-111111111111/approve HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `verificationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/association-verifications/{verificationId:guid}/approve` |

Body `input` — `AssociationVerificationDecision`:
```json
{
  "version": 1,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `AssociationVerificationDecision` | `integer (int64)` | Không nullable theo kiểu | Từ 1 đến 9.223372036854776E+18 | `1` |
| `reason` | Trường `Reason` của `AssociationVerificationDecision` | `string` | Cho phép null | Tối đa 1000 ký tự/phần tử | `null` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Reason contains invalid characters. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Legal dossier was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `INVALID_LEGAL_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/association-verifications/{verificationId}/approve",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-Approve-3257173a19e1-activity.svg)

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
    N3["AdminAssociationVerificationsController.Approve"]
    N2 --> N3
    N4["ApproveAssociationLegalCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-Approve-3257173a19e1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `Approve` |
| ApproveAssociationLegalCommandHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as ApproveAssociationLegalCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Approve
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/admin/association-verifications/{verificationId}/reject

Action: `Reject`.

### Overview

Thực hiện thao tác `Reject` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `RejectAssociationLegalCommand`.

**Hậu quả:** hồ sơ xác minh lại ở mức `SUSPEND` bị từ chối thì hiệp hội đang hoạt động bị tạm đình chỉ ngay và, trong cùng khóa, hệ thống mở đúng một yêu cầu mới cho cùng giấy tờ (DRAFT, hạn 14 ngày) nắm quyền gỡ tạm đình chỉ (BR76). Mức `NOTICE` hoặc hồ sơ lần đầu chỉ đóng lại. Response trả hồ sơ pháp lý sau quyết định, với `current` là yêu cầu mới nếu có.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/association-verifications/{verificationId:guid}/reject` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/association-verifications/{verificationId}/reject` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/association-verifications/{verificationId}/reject` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/association-verifications/11111111-1111-4111-8111-111111111111/reject HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `verificationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/association-verifications/{verificationId:guid}/reject` |

Body `input` — `AssociationVerificationDecision`:
```json
{
  "version": 1,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `AssociationVerificationDecision` | `integer (int64)` | Không nullable theo kiểu | Từ 1 đến 9.223372036854776E+18 | `1` |
| `reason` | Trường `Reason` của `AssociationVerificationDecision` | `string` | Cho phép null | Tối đa 1000 ký tự/phần tử | `null` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Legal dossier was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `INVALID_LEGAL_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/association-verifications/{verificationId}/reject",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-Reject-ab5aa4356be0-activity.svg)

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
    N3["AdminAssociationVerificationsController.Reject"]
    N2 --> N3
    N4["RejectAssociationLegalCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-Reject-ab5aa4356be0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `Reject` |
| RejectAssociationLegalCommandHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as RejectAssociationLegalCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reject
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/admin/association-verifications/{verificationId}/request-more-info

Action: `MoreInfo`.

### Overview

Thực hiện thao tác `MoreInfo` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `RequestAssociationLegalInformationCommand`.

**Hạn nộp:** hồ sơ xác minh lại được trả về có hạn mới 14 ngày tính từ lúc trả (BR65).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/association-verifications/{verificationId:guid}/request-more-info` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/association-verifications/{verificationId}/request-more-info` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/association-verifications/{verificationId}/request-more-info` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/association-verifications/11111111-1111-4111-8111-111111111111/request-more-info HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `verificationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/association-verifications/{verificationId:guid}/request-more-info` |

Body `input` — `AssociationVerificationDecision`:
```json
{
  "version": 1,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `AssociationVerificationDecision` | `integer (int64)` | Không nullable theo kiểu | Từ 1 đến 9.223372036854776E+18 | `1` |
| `reason` | Trường `Reason` của `AssociationVerificationDecision` | `string` | Cho phép null | Tối đa 1000 ký tự/phần tử | `null` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Legal dossier was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `INVALID_LEGAL_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/association-verifications/{verificationId}/request-more-info",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-MoreInfo-0f67cf5c0c78-activity.svg)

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
    N3["AdminAssociationVerificationsController.MoreInfo"]
    N2 --> N3
    N4["RequestAssociationLegalInformationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-MoreInfo-0f67cf5c0c78-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `MoreInfo` |
| RequestAssociationLegalInformationCommandHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as RequestAssociationLegalInformationCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST MoreInfo
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/admin/association-verifications/{verificationId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `CancelAssociationLegalCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/association-verifications/{verificationId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/association-verifications/{verificationId}/cancel` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/association-verifications/{verificationId}/cancel` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/association-verifications/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `verificationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/association-verifications/{verificationId:guid}/cancel` |

Body `input` — `AssociationVerificationDecision`:
```json
{
  "version": 1,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `AssociationVerificationDecision` | `integer (int64)` | Không nullable theo kiểu | Từ 1 đến 9.223372036854776E+18 | `1` |
| `reason` | Trường `Reason` của `AssociationVerificationDecision` | `string` | Cho phép null | Tối đa 1000 ký tự/phần tử | `null` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Reason contains invalid characters. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Legal dossier was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `INVALID_LEGAL_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/association-verifications/{verificationId}/cancel",
  "detail": "Invalid text."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-Cancel-01cf5bb32610-activity.svg)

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
    N3["AdminAssociationVerificationsController.Cancel"]
    N2 --> N3
    N4["CancelAssociationLegalCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-Cancel-01cf5bb32610-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `Cancel` |
| CancelAssociationLegalCommandHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as CancelAssociationLegalCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. POST /api/admin/association-verifications/{verificationId}/suspend

Action: `Suspend`.

### Overview

Thực hiện thao tác `Suspend` của `AdminAssociationVerificationsController`. Luồng được xử lý bởi `SuspendOverdueAssociationLegalCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/association-verifications/{verificationId:guid}/suspend` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/association-verifications/{verificationId}/suspend` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/association-verifications/{verificationId}/suspend` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/association-verifications/11111111-1111-4111-8111-111111111111/suspend HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `verificationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/association-verifications/{verificationId:guid}/suspend` |

Body `input` — `AssociationVerificationVersion`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `AssociationVerificationVersion` | `integer (int64)` | Không nullable theo kiểu | Từ 1 đến 9.223372036854776E+18 | `1` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Reason contains invalid characters. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Legal dossier was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `LEGAL_VERIFICATION_NOT_OVERDUE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/association-verifications/{verificationId}/suspend",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAssociationVerificationsController-Suspend-b4e0064d7a2a-activity.svg)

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
    N3["AdminAssociationVerificationsController.Suspend"]
    N2 --> N3
    N4["SuspendOverdueAssociationLegalCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/AdminAssociationVerificationsController-Suspend-b4e0064d7a2a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAssociationVerificationsController | `Suspend` |
| SuspendOverdueAssociationLegalCommandHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAssociationVerificationsController
    participant P2 as SuspendOverdueAssociationLegalCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Suspend
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
