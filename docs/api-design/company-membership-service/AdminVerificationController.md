# AdminVerificationController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `AdminVerificationController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/verification-cases` | `List` | [Chi tiết](#1-get-apiadminverification-cases) |
| 2 | `GET` | `/api/admin/verification-cases/{caseId}` | `Get` | [Chi tiết](#2-get-apiadminverification-casescaseid) |
| 3 | `POST` | `/api/admin/verification-cases/{caseId}/{decision}` | `Review` | [Chi tiết](#3-post-apiadminverification-casescaseiddecision) |
| 4 | `POST` | `/api/admin/verification-cases/{caseId}/request-more-info` | `MoreInfo` | [Chi tiết](#4-post-apiadminverification-casescaseidrequest-more-info) |
| 5 | `GET` | `/api/admin/verification-cases/{caseId}/documents/{documentId}/view` | `View` | [Chi tiết](#5-get-apiadminverification-casescaseiddocumentsdocumentidview) |
| 6 | `POST` | `/api/admin/companies/{companyId}/reverification` | `Reverify` | [Chi tiết](#6-post-apiadmincompaniescompanyidreverification) |
| 7 | `GET` | `/api/admin/companies/{companyId}/profile-changes` | `ProfileChanges` | [Chi tiết](#7-get-apiadmincompaniescompanyidprofile-changes) |

`GET` hồ sơ trả thêm `selfSubmitted` và, khi hồ sơ đang mở, `consequences`: hậu quả của từng thao tác, mỗi mục `{standing, next, code}`. Lệnh quyết định nhận thêm `consequence` (`code` SA đã đọc, không bắt buộc, tối đa 80 ký tự); hậu quả đã đổi thì trả 409 `VERIFICATION_CONSEQUENCE_CHANGED` và không lưu gì. Hồ sơ `selfSubmitted = true` không rút được (`VERIFICATION_CASE_SELF_SUBMITTED`). Bảng giá trị: [hậu quả của thao tác SA](../../../contracts/api/required-document-enforcement.md#hậu-quả-của-thao-tác-sa).

## 1. GET /api/admin/verification-cases

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `AdminVerificationController`. Luồng được xử lý bởi `ListVerificationCasesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/verification-cases` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/verification-cases` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/verification-cases` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `INVALID_PAGINATION` |

### Request sample

```http
GET /api/admin/verification-cases?overdue=false&page=1&pageSize=20&review=false HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `kind` | query | `enum (string)` | Default: `null` | Giá trị: `CHANGE_REQUEST`, `REVERIFICATION` |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` |
| `overdue` | query | `boolean` | Default: `false` | Xem Validation |
| `search` | query | `string` | Default: `null` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `companyId` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `review` | query | `boolean` | Default: `false` | Xem Validation |
| `reviewOverdue` | query | `boolean` | Default: `false` | `true`: chỉ hồ sơ `SUBMITTED` đã chờ duyệt quá 7 ngày kể từ lần nộp gần nhất |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VerificationCasePage` (ví dụ):
```json
{
  "items": [
    {
      "caseId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "companyDisplayName": "Ví dụ",
      "companyLegalName": "Ví dụ",
      "kind": "CHANGE_REQUEST",
      "status": "APPROVED",
      "severity": null,
      "dueAt": null,
      "overdue": false,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "proposedFields": [
        "Ví dụ"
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
| `items` | Danh sách kết quả | `array<VerificationCaseItem>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].caseId` | Trường `CaseId` của `VerificationCasePage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyDisplayName` | Trường `CompanyDisplayName` của `VerificationCasePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].companyLegalName` | Trường `CompanyLegalName` của `VerificationCasePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].kind` | Trường `Kind` của `VerificationCasePage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `CHANGE_REQUEST`, `REVERIFICATION` | `"CHANGE_REQUEST"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `items[].severity` | Trường `Severity` của `VerificationCasePage` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `items[].dueAt` | Trường `DueAt` của `VerificationCasePage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].overdue` | Trường `Overdue` của `VerificationCasePage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].submittedAt` | Lần nộp gần nhất | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].decidedAt` | Thời điểm duyệt, từ chối hoặc đóng | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].proposedFields` | Trường `ProposedFields` của `VerificationCasePage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `VerificationCasePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_KIND` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SEARCH` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_STATUS` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_COMPANY_ID",
  "code": "INVALID_COMPANY_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminVerificationController-List-f47d4fff17ae-activity.svg)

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
    N3["AdminVerificationController.List"]
    N2 --> N3
    N4["ListVerificationCasesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["VerificationStore.VerificationCasesAsync"]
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

![Sequence Diagram](diagrams/AdminVerificationController-List-f47d4fff17ae-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminVerificationController | `List` |
| ListVerificationCasesQueryHandler | `Handle` |
| VerificationStore | `VerificationCasesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminVerificationController
    participant P2 as ListVerificationCasesQueryHandler
    participant P3 as VerificationStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: VerificationCasesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/verification-cases/{caseId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminVerificationController`. Luồng được xử lý bởi `GetVerificationCaseQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/verification-cases/{caseId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/verification-cases/{caseId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/verification-cases/{caseId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/verification-cases/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/verification-cases/{caseId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VerificationCaseView` (ví dụ):
```json
{
  "case": {
    "caseId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "kind": "CHANGE_REQUEST",
    "status": "APPROVED",
    "severity": null,
    "reason": "Ví dụ",
    "requestedDocumentTypes": [
      "Ví dụ"
    ],
    "dueAt": null,
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedEmail": null,
    "proposedPhone": null,
    "proposedAddress": null,
    "proposedFoundedDate": null,
    "suspendedByCase": false,
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "taxId": "Ví dụ",
    "displayName": "Ví dụ",
    "email": null,
    "phone": null,
    "address": null,
    "foundedDate": null,
    "status": "ACTIVE"
  },
  "overdue": false,
  "documents": [
    {
      "documentId": "11111111-1111-4111-8111-111111111111",
      "documentType": "Ví dụ",
      "documentTypeName": "Ví dụ",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "uploadedAt": "2026-11-22T09:00:00+07:00",
      "submitted": false
    }
  ],
  "history": [
    {
      "historyId": "11111111-1111-4111-8111-111111111111",
      "caseId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "APPROVED",
      "reason": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "requestedDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ],
  "uploadableDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `case` | Trường `Case` của `VerificationCaseView` | `CompanyVerificationCase` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `case.caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.kind` | Trường `Kind` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `CHANGE_REQUEST`, `REVERIFICATION` | `"CHANGE_REQUEST"` |
| `case.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `case.severity` | Trường `Severity` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `case.reason` | Trường `Reason` của `VerificationCaseView`. The owner's reason for a change request; the platform's reason for a reverification. | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `case.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `VerificationCaseView`. Document type codes the platform asked for (reverification). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `case.dueAt` | Trường `DueAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.proposedLegalName` | Trường `ProposedLegalName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedTaxId` | Trường `ProposedTaxId` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedDisplayName` | Trường `ProposedDisplayName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedEmail` | Trường `ProposedEmail` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedPhone` | Trường `ProposedPhone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedAddress` | Trường `ProposedAddress` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedFoundedDate` | Trường `ProposedFoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `case.suspendedByCase` | Trường `SuspendedByCase` của `VerificationCaseView`. The company was suspended because of this case, so approving or withdrawing it restores the company. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `case.submittedAt` | Trường `SubmittedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decidedAt` | Trường `DecidedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decisionReason` | Trường `DecisionReason` của `VerificationCaseView`. The platform's latest message to the owner: what to supplement, or why the case was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `case.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.version` | Trường `Version` của `VerificationCaseView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `VerificationCaseView` | `VerifiedValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.taxId` | Trường `TaxId` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `current.phone` | Trường `Phone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.address` | Trường `Address` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.foundedDate` | Trường `FoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `overdue` | Trường `Overdue` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documents` | Trường `Documents` của `VerificationCaseView` | `array<VerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `documents[].documentId` | Trường `DocumentId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documents[].documentType` | Trường `DocumentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].documentTypeName` | Trường `DocumentTypeName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].contentType` | Trường `ContentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].uploadedAt` | Trường `UploadedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `documents[].submitted` | Trường `Submitted` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `history` | Trường `History` của `VerificationCaseView` | `array<CompanyVerificationHistory>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].historyId` | Trường `HistoryId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `history[].reason` | Trường `Reason` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `requestedDocuments` | Trường `RequestedDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `requestedDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `requestedDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments` | Trường `UploadableDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `uploadableDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `uploadableDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments[].description` | Hướng dẫn nộp của loại giấy tờ | `string` | Có | Tùy chọn | `"Chụp đủ 2 mặt"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "UNAUTHORIZED",
  "code": "UNAUTHORIZED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminVerificationController-Get-c49e1f2b4317-activity.svg)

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
    N3["AdminVerificationController.Get"]
    N2 --> N3
    N4["GetVerificationCaseQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyVerificationActions.ViewAsync"]
    N5 --> N6
    N7["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/AdminVerificationController-Get-c49e1f2b4317-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminVerificationController | `Get` |
| GetVerificationCaseQueryHandler | `Handle` |
| CompanyVerificationActions | `ViewAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminVerificationController
    participant P2 as GetVerificationCaseQueryHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/admin/verification-cases/{caseId}/{decision}

Action: `Review`.

### Overview

Mục đích: // "action" is a reserved route value in ASP.NET Core; the decision segment uses its own name.

**Từ chối (`reject`):** nếu hồ sơ là xác minh lại ở mức `SUSPEND`, doanh nghiệp đang hoạt động bị tạm đình chỉ ngay và trong cùng giao dịch hệ thống mở một yêu cầu mới cho cùng giấy tờ (hạn 14 ngày) nắm quyền gỡ tạm đình chỉ (BR76). Ở mức `NOTICE` hồ sơ chỉ đóng lại. Tạm đình chỉ do SA tự đặt không bị yêu cầu mới nhận lại.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/verification-cases/{caseId:guid}/{decision:regex(^(approve\|reject\|withdraw)$)}` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/verification-cases/{caseId}/{decision}` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/verification-cases/{caseId}/{decision}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/admin/verification-cases/11111111-1111-4111-8111-111111111111/Ví dụ HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/verification-cases/{caseId:guid}/{decision:regex(^(approve\|reject\|withdraw)$)}` |
| `decision` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/verification-cases/{caseId:guid}/{decision:regex(^(approve\|reject\|withdraw)$)}` |

Body `input` — `VerificationDecisionInput`:
```json
{
  "reason": null,
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `VerificationDecisionInput` | `string` | Cho phép null | Tối đa 2000 ký tự/phần tử | `null` |
| `version` | Trường `Version` của `VerificationDecisionInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

### Response sample

Schema `VerificationCaseView` (ví dụ):
```json
{
  "case": {
    "caseId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "kind": "CHANGE_REQUEST",
    "status": "APPROVED",
    "severity": null,
    "reason": "Ví dụ",
    "requestedDocumentTypes": [
      "Ví dụ"
    ],
    "dueAt": null,
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedEmail": null,
    "proposedPhone": null,
    "proposedAddress": null,
    "proposedFoundedDate": null,
    "suspendedByCase": false,
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "taxId": "Ví dụ",
    "displayName": "Ví dụ",
    "email": null,
    "phone": null,
    "address": null,
    "foundedDate": null,
    "status": "ACTIVE"
  },
  "overdue": false,
  "documents": [
    {
      "documentId": "11111111-1111-4111-8111-111111111111",
      "documentType": "Ví dụ",
      "documentTypeName": "Ví dụ",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "uploadedAt": "2026-11-22T09:00:00+07:00",
      "submitted": false
    }
  ],
  "history": [
    {
      "historyId": "11111111-1111-4111-8111-111111111111",
      "caseId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "APPROVED",
      "reason": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "requestedDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ],
  "uploadableDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `case` | Trường `Case` của `VerificationCaseView` | `CompanyVerificationCase` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `case.caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.kind` | Trường `Kind` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `CHANGE_REQUEST`, `REVERIFICATION` | `"CHANGE_REQUEST"` |
| `case.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `case.severity` | Trường `Severity` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `case.reason` | Trường `Reason` của `VerificationCaseView`. The owner's reason for a change request; the platform's reason for a reverification. | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `case.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `VerificationCaseView`. Document type codes the platform asked for (reverification). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `case.dueAt` | Trường `DueAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.proposedLegalName` | Trường `ProposedLegalName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedTaxId` | Trường `ProposedTaxId` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedDisplayName` | Trường `ProposedDisplayName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedEmail` | Trường `ProposedEmail` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedPhone` | Trường `ProposedPhone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedAddress` | Trường `ProposedAddress` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedFoundedDate` | Trường `ProposedFoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `case.suspendedByCase` | Trường `SuspendedByCase` của `VerificationCaseView`. The company was suspended because of this case, so approving or withdrawing it restores the company. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `case.submittedAt` | Trường `SubmittedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decidedAt` | Trường `DecidedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decisionReason` | Trường `DecisionReason` của `VerificationCaseView`. The platform's latest message to the owner: what to supplement, or why the case was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `case.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.version` | Trường `Version` của `VerificationCaseView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `VerificationCaseView` | `VerifiedValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.taxId` | Trường `TaxId` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `current.phone` | Trường `Phone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.address` | Trường `Address` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.foundedDate` | Trường `FoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `overdue` | Trường `Overdue` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documents` | Trường `Documents` của `VerificationCaseView` | `array<VerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `documents[].documentId` | Trường `DocumentId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documents[].documentType` | Trường `DocumentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].documentTypeName` | Trường `DocumentTypeName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].contentType` | Trường `ContentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].uploadedAt` | Trường `UploadedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `documents[].submitted` | Trường `Submitted` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `history` | Trường `History` của `VerificationCaseView` | `array<CompanyVerificationHistory>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].historyId` | Trường `HistoryId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `history[].reason` | Trường `Reason` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `requestedDocuments` | Trường `RequestedDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `requestedDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `requestedDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments` | Trường `UploadableDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `uploadableDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `uploadableDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments[].description` | Hướng dẫn nộp của loại giấy tờ | `string` | Có | Tùy chọn | `"Chụp đủ 2 mặt"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_EMAIL_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `COMPANY_PHONE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `NOT_FOUND` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_TAX_ID_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_COMPANY_STATE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_COMPANY_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_COMPANY_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminVerificationController-Review-5ac8df0273c4-activity.svg)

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
    N3["AdminVerificationController.Review"]
    N2 --> N3
    N4["ReviewVerificationCaseCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyVerificationActions.VerificationApproveAsync"]
    N5 --> N6
    N7["CompanySuspensionActions.CompanyRestoreLoadedAsync"]
    N6 --> N7
    N8["BillingInvoiceStatusHandlerActions.ActivateAsync"]
    N7 --> N8
    N9["MembershipPackageTransitions.ApplyNowAsync"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminVerificationController-Review-5ac8df0273c4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminVerificationController | `Review` |
| ReviewVerificationCaseCommandHandler | `Handle` |
| CompanyVerificationActions | `VerificationApproveAsync` |
| CompanySuspensionActions | `CompanyRestoreLoadedAsync` |
| BillingInvoiceStatusHandlerActions | `ActivateAsync` |
| MembershipPackageTransitions | `ApplyNowAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminVerificationController
    participant P2 as ReviewVerificationCaseCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanySuspensionActions
    participant P5 as BillingInvoiceStatusHandlerActions
    participant P6 as MembershipPackageTransitions
    P0->>P1: POST Review
    P1->>P2: Handle
    P2->>P3: VerificationApproveAsync
    P3->>P4: CompanyRestoreLoadedAsync
    P4->>P5: ActivateAsync
    P5->>P6: ApplyNowAsync
    P6-->>P5: Trả kết quả / lỗi
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/admin/verification-cases/{caseId}/request-more-info

Action: `MoreInfo`.

### Overview

Thực hiện thao tác `MoreInfo` của `AdminVerificationController`. Luồng được xử lý bởi `RequestVerificationInfoCommand`.

**Hạn nộp:** hồ sơ xác minh lại được trả về luôn có hạn mới 14 ngày tính từ lúc trả (BR65); request không còn trường `dueDays`.

**Giấy tờ:** `documentTypes` là toàn bộ danh sách mong muốn, không phải phần thêm; để trống thì giữ nguyên. Các loại bắt buộc đang có trong yêu cầu luôn được giữ, tổng tối đa 10 loại; vượt thì 400 `VERIFICATION_DOCUMENT_TYPES_LIMIT`. Kết quả phải cùng một nhóm, nếu không trả 400 `VERIFICATION_DOCUMENT_GROUPS_MIXED`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/verification-cases/{caseId:guid}/request-more-info` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/verification-cases/{caseId}/request-more-info` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/verification-cases/{caseId}/request-more-info` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/admin/verification-cases/11111111-1111-4111-8111-111111111111/request-more-info HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/verification-cases/{caseId:guid}/request-more-info` |

Body `input` — `VerificationMoreInfoInput`:
```json
{
  "reason": "Ví dụ",
  "documentTypes": [
    "Ví dụ"
  ],
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `VerificationMoreInfoInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 2000 ký tự/phần tử; Tối thiểu 5 ký tự | `"Ví dụ"` |
| `documentTypes` | Trường `DocumentTypes` của `VerificationMoreInfoInput`. Reverification only: asked together with the mandatory types already in the request (10 in all); the request becomes the Super Admin's. | `array<string>` | Cho phép null | Tối đa 10 phần tử | `["Ví dụ"]` |
| `version` | Trường `Version` của `VerificationMoreInfoInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `1` |

### Response sample

Schema `VerificationCaseView` (ví dụ):
```json
{
  "case": {
    "caseId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "kind": "CHANGE_REQUEST",
    "status": "APPROVED",
    "severity": null,
    "reason": "Ví dụ",
    "requestedDocumentTypes": [
      "Ví dụ"
    ],
    "dueAt": null,
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedEmail": null,
    "proposedPhone": null,
    "proposedAddress": null,
    "proposedFoundedDate": null,
    "suspendedByCase": false,
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "taxId": "Ví dụ",
    "displayName": "Ví dụ",
    "email": null,
    "phone": null,
    "address": null,
    "foundedDate": null,
    "status": "ACTIVE"
  },
  "overdue": false,
  "documents": [
    {
      "documentId": "11111111-1111-4111-8111-111111111111",
      "documentType": "Ví dụ",
      "documentTypeName": "Ví dụ",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "uploadedAt": "2026-11-22T09:00:00+07:00",
      "submitted": false
    }
  ],
  "history": [
    {
      "historyId": "11111111-1111-4111-8111-111111111111",
      "caseId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "APPROVED",
      "reason": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "requestedDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ],
  "uploadableDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `case` | Trường `Case` của `VerificationCaseView` | `CompanyVerificationCase` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `case.caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.kind` | Trường `Kind` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `CHANGE_REQUEST`, `REVERIFICATION` | `"CHANGE_REQUEST"` |
| `case.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `case.severity` | Trường `Severity` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `case.reason` | Trường `Reason` của `VerificationCaseView`. The owner's reason for a change request; the platform's reason for a reverification. | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `case.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `VerificationCaseView`. Document type codes the platform asked for (reverification). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `case.dueAt` | Trường `DueAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.proposedLegalName` | Trường `ProposedLegalName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedTaxId` | Trường `ProposedTaxId` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedDisplayName` | Trường `ProposedDisplayName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedEmail` | Trường `ProposedEmail` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedPhone` | Trường `ProposedPhone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedAddress` | Trường `ProposedAddress` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedFoundedDate` | Trường `ProposedFoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `case.suspendedByCase` | Trường `SuspendedByCase` của `VerificationCaseView`. The company was suspended because of this case, so approving or withdrawing it restores the company. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `case.submittedAt` | Trường `SubmittedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decidedAt` | Trường `DecidedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decisionReason` | Trường `DecisionReason` của `VerificationCaseView`. The platform's latest message to the owner: what to supplement, or why the case was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `case.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.version` | Trường `Version` của `VerificationCaseView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `VerificationCaseView` | `VerifiedValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.taxId` | Trường `TaxId` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `current.phone` | Trường `Phone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.address` | Trường `Address` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.foundedDate` | Trường `FoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `overdue` | Trường `Overdue` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documents` | Trường `Documents` của `VerificationCaseView` | `array<VerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `documents[].documentId` | Trường `DocumentId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documents[].documentType` | Trường `DocumentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].documentTypeName` | Trường `DocumentTypeName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].contentType` | Trường `ContentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].uploadedAt` | Trường `UploadedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `documents[].submitted` | Trường `Submitted` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `history` | Trường `History` của `VerificationCaseView` | `array<CompanyVerificationHistory>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].historyId` | Trường `HistoryId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `history[].reason` | Trường `Reason` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `requestedDocuments` | Trường `RequestedDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `requestedDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `requestedDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments` | Trường `UploadableDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `uploadableDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `uploadableDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments[].description` | Hướng dẫn nộp của loại giấy tờ | `string` | Có | Tùy chọn | `"Chụp đủ 2 mặt"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERIFICATION_DOCUMENT_TYPES_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_TYPE_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_REQUEST",
  "code": "INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminVerificationController-MoreInfo-af667763a1ae-activity.svg)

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
    N3["AdminVerificationController.MoreInfo"]
    N2 --> N3
    N4["RequestVerificationInfoCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyVerificationActions.CompanyAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/AdminVerificationController-MoreInfo-af667763a1ae-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminVerificationController | `MoreInfo` |
| RequestVerificationInfoCommandHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminVerificationController
    participant P2 as RequestVerificationInfoCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST MoreInfo
    P1->>P2: Handle
    P2->>P3: CompanyAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/admin/verification-cases/{caseId}/documents/{documentId}/view

Action: `View`.

### Overview

Đọc/tra cứu thao tác `View` của `AdminVerificationController`. Luồng được xử lý bởi `DownloadVerificationDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/verification-cases/{caseId:guid}/documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/verification-cases/{caseId}/documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/verification-cases/{caseId}/documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/verification-cases/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/verification-cases/{caseId:guid}/documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/verification-cases/{caseId:guid}/documents/{documentId:guid}/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `DocumentDownload` (ví dụ):
```json
{
  "bytes": "AQID",
  "contentType": "Ví dụ",
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `bytes` | Trường `Bytes` của `DocumentDownload` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `DocumentDownload` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "DOCUMENT_CONTENT_INVALID",
  "code": "DOCUMENT_CONTENT_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminVerificationController-View-5a5c49ed47c2-activity.svg)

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
    N3["AdminVerificationController.View"]
    N2 --> N3
    N4["DownloadVerificationDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/AdminVerificationController-View-5a5c49ed47c2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminVerificationController | `View` |
| DownloadVerificationDocumentQueryHandler | `Handle` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminVerificationController
    participant P2 as DownloadVerificationDocumentQueryHandler
    participant P3 as CompanyStore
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

## 6. POST /api/admin/companies/{companyId}/reverification

Action: `Reverify`.

### Overview

Thực hiện thao tác `Reverify` của `AdminVerificationController`. Luồng được xử lý bởi `OpenReverificationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/companies/{companyId:guid}/reverification` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies/{companyId}/reverification` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies/{companyId}/reverification` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
POST /api/admin/companies/11111111-1111-4111-8111-111111111111/reverification HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/companies/{companyId:guid}/reverification` |

Body `input` — `ReverificationInput`:
```json
{
  "reason": "Ví dụ",
  "documentTypes": [
    "Ví dụ"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `ReverificationInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 2000 ký tự/phần tử; Tối thiểu 10 ký tự | `"Ví dụ"` |
| `documentTypes` | Trường `DocumentTypes` của `ReverificationInput` | `array<string>` | Bắt buộc | Bắt buộc; Tối thiểu 1 ký tự/phần tử; Tối đa 10 ký tự/phần tử | `["Ví dụ"]` |

Hạn nộp luôn là 14 ngày. `documentTypes` phải toàn loại bắt buộc hoặc toàn loại không bắt buộc; response trả `severity` tương ứng là `SUSPEND` hoặc `NOTICE`. Mở yêu cầu không tạm đình chỉ ngay. Xem `contracts/api/required-document-enforcement.md`.

### Response sample

Schema `VerificationCaseView` (ví dụ):
```json
{
  "case": {
    "caseId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "kind": "CHANGE_REQUEST",
    "status": "APPROVED",
    "severity": null,
    "reason": "Ví dụ",
    "requestedDocumentTypes": [
      "Ví dụ"
    ],
    "dueAt": null,
    "proposedLegalName": null,
    "proposedTaxId": null,
    "proposedDisplayName": null,
    "proposedEmail": null,
    "proposedPhone": null,
    "proposedAddress": null,
    "proposedFoundedDate": null,
    "suspendedByCase": false,
    "submittedAt": null,
    "decidedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "current": {
    "legalName": "Ví dụ",
    "taxId": "Ví dụ",
    "displayName": "Ví dụ",
    "email": null,
    "phone": null,
    "address": null,
    "foundedDate": null,
    "status": "ACTIVE"
  },
  "overdue": false,
  "documents": [
    {
      "documentId": "11111111-1111-4111-8111-111111111111",
      "documentType": "Ví dụ",
      "documentTypeName": "Ví dụ",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "uploadedAt": "2026-11-22T09:00:00+07:00",
      "submitted": false
    }
  ],
  "history": [
    {
      "historyId": "11111111-1111-4111-8111-111111111111",
      "caseId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "APPROVED",
      "reason": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "requestedDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ],
  "uploadableDocuments": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `case` | Trường `Case` của `VerificationCaseView` | `CompanyVerificationCase` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `case.caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `case.kind` | Trường `Kind` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `CHANGE_REQUEST`, `REVERIFICATION` | `"CHANGE_REQUEST"` |
| `case.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `case.severity` | Trường `Severity` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `case.reason` | Trường `Reason` của `VerificationCaseView`. The owner's reason for a change request; the platform's reason for a reverification. | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `case.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `VerificationCaseView`. Document type codes the platform asked for (reverification). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `case.dueAt` | Trường `DueAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.proposedLegalName` | Trường `ProposedLegalName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedTaxId` | Trường `ProposedTaxId` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedDisplayName` | Trường `ProposedDisplayName` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedEmail` | Trường `ProposedEmail` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedPhone` | Trường `ProposedPhone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedAddress` | Trường `ProposedAddress` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `case.proposedFoundedDate` | Trường `ProposedFoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `case.suspendedByCase` | Trường `SuspendedByCase` của `VerificationCaseView`. The company was suspended because of this case, so approving or withdrawing it restores the company. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `case.submittedAt` | Trường `SubmittedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decidedAt` | Trường `DecidedAt` của `VerificationCaseView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `case.decisionReason` | Trường `DecisionReason` của `VerificationCaseView`. The platform's latest message to the owner: what to supplement, or why the case was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `case.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `case.version` | Trường `Version` của `VerificationCaseView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current` | Trường `Current` của `VerificationCaseView` | `VerifiedValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.legalName` | Trường `LegalName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.taxId` | Trường `TaxId` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `current.phone` | Trường `Phone` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.address` | Trường `Address` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.foundedDate` | Trường `FoundedDate` của `VerificationCaseView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `current.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `overdue` | Trường `Overdue` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documents` | Trường `Documents` của `VerificationCaseView` | `array<VerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `documents[].documentId` | Trường `DocumentId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documents[].documentType` | Trường `DocumentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].documentTypeName` | Trường `DocumentTypeName` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].contentType` | Trường `ContentType` của `VerificationCaseView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documents[].uploadedAt` | Trường `UploadedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `documents[].submitted` | Trường `Submitted` của `VerificationCaseView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `history` | Trường `History` của `VerificationCaseView` | `array<CompanyVerificationHistory>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].historyId` | Trường `HistoryId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].caseId` | Trường `CaseId` của `VerificationCaseView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `VerificationCaseView` | `enum (string)` | Cho phép null | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `history[].toStatus` | Trường `ToStatus` của `VerificationCaseView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `history[].reason` | Trường `Reason` của `VerificationCaseView` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `VerificationCaseView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `requestedDocuments` | Trường `RequestedDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `requestedDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `requestedDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments` | Trường `UploadableDocuments` của `VerificationCaseView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `uploadableDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `uploadableDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadableDocuments[].description` | Hướng dẫn nộp của loại giấy tờ | `string` | Có | Tùy chọn | `"Chụp đủ 2 mặt"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERIFICATION_DOCUMENT_TYPES_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `VERIFICATION_DOCUMENT_GROUPS_MIXED` | Trộn giấy tờ bắt buộc và không bắt buộc trong một yêu cầu. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_TYPE_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_COMPANY_STATE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_COMPANY_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_REQUEST",
  "code": "INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminVerificationController-Reverify-f4544d38f557-activity.svg)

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
    N3["AdminVerificationController.Reverify"]
    N2 --> N3
    N4["OpenReverificationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyVerificationActions.DocumentTypesAsync"]
    N5 --> N6
    N7["DocumentTypeCatalogActions.RequireActiveAsync"]
    N6 --> N7
    N8["CompanyStore.FindAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminVerificationController-Reverify-f4544d38f557-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminVerificationController | `Reverify` |
| OpenReverificationCommandHandler | `Handle` |
| CompanyVerificationActions | `DocumentTypesAsync` |
| DocumentTypeCatalogActions | `RequireActiveAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminVerificationController
    participant P2 as OpenReverificationCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as DocumentTypeCatalogActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Reverify
    P1->>P2: Handle
    P2->>P3: DocumentTypesAsync
    P3->>P4: RequireActiveAsync
    P4->>P5: FindAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. GET /api/admin/companies/{companyId}/profile-changes

Action: `ProfileChanges`.

### Overview

Đọc/tra cứu thao tác `ProfileChanges` của `AdminVerificationController`. Luồng được xử lý bởi `ListProfileChangesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/companies/{companyId:guid}/profile-changes` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies/{companyId}/profile-changes` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies/{companyId}/profile-changes` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/admin/companies/11111111-1111-4111-8111-111111111111/profile-changes HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/companies/{companyId:guid}/profile-changes` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<ProfileChangeView>` (ví dụ):
```json
[
  {
    "changeId": "11111111-1111-4111-8111-111111111111",
    "field": "Ví dụ",
    "oldValue": null,
    "newValue": null,
    "source": "OWNER_EDIT",
    "caseId": null,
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
| `[].source` | Trường `Source` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `OWNER_EDIT`, `CASE_APPROVED` | `"OWNER_EDIT"` |
| `[].caseId` | Trường `CaseId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].changedAt` | Trường `ChangedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "UNAUTHORIZED",
  "code": "UNAUTHORIZED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminVerificationController-ProfileChanges-f0568e445d4d-activity.svg)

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
    N3["AdminVerificationController.ProfileChanges"]
    N2 --> N3
    N4["ListProfileChangesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyVerificationActions.CompanyAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/AdminVerificationController-ProfileChanges-f0568e445d4d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminVerificationController | `ProfileChanges` |
| ListProfileChangesQueryHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminVerificationController
    participant P2 as ListProfileChangesQueryHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET ProfileChanges
    P1->>P2: Handle
    P2->>P3: CompanyAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
