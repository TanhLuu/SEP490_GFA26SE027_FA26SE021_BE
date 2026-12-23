# CompanyVerificationController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `CompanyVerificationController`.

Hồ sơ chứa tối đa 20 tệp, 5 tệp mỗi loại, tính theo tệp đang có trong hồ sơ. Khi hồ sơ chờ doanh nghiệp, mọi tệp đều gỡ được, kể cả tệp đã gửi duyệt: tệp đó chỉ được đánh dấu `removedAt`, không tính vào giới hạn hay điều kiện đủ giấy tờ, và SA vẫn thấy trong màn xem hồ sơ của mình (doanh nghiệp không thấy nữa). SA chủ động tạm ngưng hoặc khôi phục doanh nghiệp sẽ thu hồi quyền tự khôi phục của các hồ sơ xác minh; duyệt hoặc rút hồ sơ cũ không mở lại một lần tạm ngưng do SA quyết định riêng.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/verification-cases` | `List` | [Chi tiết](#1-get-apicompaniescompanyidverification-cases) |
| 2 | `GET` | `/api/companies/{companyId}/verification-cases/{caseId}` | `Get` | [Chi tiết](#2-get-apicompaniescompanyidverification-casescaseid) |
| 3 | `POST` | `/api/companies/{companyId}/change-requests` | `Create` | [Chi tiết](#3-post-apicompaniescompanyidchange-requests) |
| 4 | `PUT` | `/api/companies/{companyId}/change-requests/{caseId}` | `Update` | [Chi tiết](#4-put-apicompaniescompanyidchange-requestscaseid) |
| 5 | `POST` | `/api/companies/{companyId}/verification-cases/{caseId}/submit` | `Submit` | [Chi tiết](#5-post-apicompaniescompanyidverification-casescaseidsubmit) |
| 6 | `POST` | `/api/companies/{companyId}/verification-cases/{caseId}/cancel` | `Cancel` | [Chi tiết](#6-post-apicompaniescompanyidverification-casescaseidcancel) |
| 7 | `POST` | `/api/companies/{companyId}/verification-cases/{caseId}/documents/upload` | `Upload` | [Chi tiết](#7-post-apicompaniescompanyidverification-casescaseiddocumentsupload) |
| 8 | `DELETE` | `/api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}` | `DeleteDocument` | [Chi tiết](#8-delete-apicompaniescompanyidverification-casescaseiddocumentsdocumentid) |
| 9 | `GET` | `/api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}/view` | `View` | [Chi tiết](#9-get-apicompaniescompanyidverification-casescaseiddocumentsdocumentidview) |
| 10 | `GET` | `/api/companies/{companyId}/profile-changes` | `ProfileChanges` | [Chi tiết](#10-get-apicompaniescompanyidprofile-changes) |
| 11 | `GET` | `/api/companies/{companyId}/change-requests/document-types` | `ChangeDocumentTypes` | [Chi tiết](#11-get-apicompaniescompanyidchange-requestsdocument-types) |
| 12 | `GET` | `/api/companies/{companyId}/documents` | `Documents` | [Chi tiết](#12-get-apicompaniescompanyiddocuments) |
| 13 | `POST` | `/api/companies/{companyId}/documents/upload` | `StartSelfSubmission` | [Chi tiết](#13-post-apicompaniescompanyiddocumentsupload) |

Mỗi `VerificationCaseView` có thêm `selfSubmitted` (doanh nghiệp tự bổ sung giấy tờ không bắt buộc). `cancel` nhận yêu cầu thay đổi thông tin và hồ sơ `selfSubmitted = true` của chính chủ doanh nghiệp, trước khi SA quyết định; yêu cầu của SA hoặc hệ thống trả 409 `INVALID_VERIFICATION_TRANSITION`.

## 1. GET /api/companies/{companyId}/verification-cases

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `CompanyVerificationController`. Luồng được xử lý bởi `ListMyVerificationCasesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/verification-cases` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/verification-cases` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/verification-cases` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/verification-cases HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<VerificationCaseView>` (ví dụ):
```json
[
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
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].case` | Trường `Case` của `IReadOnlyList` | `CompanyVerificationCase` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].case.caseId` | Trường `CaseId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].case.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].case.kind` | Trường `Kind` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `CHANGE_REQUEST`, `REVERIFICATION` | `"CHANGE_REQUEST"` |
| `[].case.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `[].case.severity` | Trường `Severity` của `IReadOnlyList` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `[].case.reason` | Trường `Reason` của `IReadOnlyList`. The owner's reason for a change request; the platform's reason for a reverification. | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].case.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `IReadOnlyList`. Document type codes the platform asked for (reverification). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `[].case.dueAt` | Trường `DueAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].case.proposedLegalName` | Trường `ProposedLegalName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].case.proposedTaxId` | Trường `ProposedTaxId` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].case.proposedDisplayName` | Trường `ProposedDisplayName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].case.proposedEmail` | Trường `ProposedEmail` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].case.proposedPhone` | Trường `ProposedPhone` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].case.proposedAddress` | Trường `ProposedAddress` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].case.proposedFoundedDate` | Trường `ProposedFoundedDate` của `IReadOnlyList` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `[].case.suspendedByCase` | Trường `SuspendedByCase` của `IReadOnlyList`. The company was suspended because of this case, so approving or withdrawing it restores the company. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].case.submittedAt` | Trường `SubmittedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].case.decidedAt` | Trường `DecidedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].case.decisionReason` | Trường `DecisionReason` của `IReadOnlyList`. The platform's latest message to the owner: what to supplement, or why the case was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `[].case.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].case.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].case.version` | Trường `Version` của `IReadOnlyList` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].current` | Trường `Current` của `IReadOnlyList` | `VerifiedValues` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].current.legalName` | Trường `LegalName` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].current.taxId` | Trường `TaxId` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].current.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].current.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `[].current.phone` | Trường `Phone` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].current.address` | Trường `Address` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].current.foundedDate` | Trường `FoundedDate` của `IReadOnlyList` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `[].current.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `[].overdue` | Trường `Overdue` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].documents` | Trường `Documents` của `IReadOnlyList` | `array<VerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].documents[].documentId` | Trường `DocumentId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].documents[].documentType` | Trường `DocumentType` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].documents[].documentTypeName` | Trường `DocumentTypeName` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].documents[].contentType` | Trường `ContentType` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].documents[].uploadedAt` | Trường `UploadedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].documents[].submitted` | Trường `Submitted` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].history` | Trường `History` của `IReadOnlyList` | `array<CompanyVerificationHistory>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].history[].historyId` | Trường `HistoryId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].history[].caseId` | Trường `CaseId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].history[].fromStatus` | Trường `FromStatus` của `IReadOnlyList` | `enum (string)` | Cho phép null | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `[].history[].toStatus` | Trường `ToStatus` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_OWNER`, `SUBMITTED`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `[].history[].reason` | Trường `Reason` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].history[].changedAt` | Trường `ChangedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].requestedDocuments` | Trường `RequestedDocuments` của `IReadOnlyList` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `[].requestedDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].requestedDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].uploadableDocuments` | Trường `UploadableDocuments` của `IReadOnlyList` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `[].uploadableDocuments[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].uploadableDocuments[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].uploadableDocuments[].description` | Hướng dẫn nộp của loại giấy tờ | `string` | Có | Tùy chọn | `"Chụp đủ 2 mặt"` |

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

![Activity Diagram](diagrams/CompanyVerificationController-List-f53f72918345-activity.svg)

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
    N3["CompanyVerificationController.List"]
    N2 --> N3
    N4["ListMyVerificationCasesQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-List-f53f72918345-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `List` |
| ListMyVerificationCasesQueryHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as ListMyVerificationCasesQueryHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET List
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

## 2. GET /api/companies/{companyId}/verification-cases/{caseId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `CompanyVerificationController`. Luồng được xử lý bởi `GetMyVerificationCaseQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/verification-cases/{caseId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/verification-cases/{caseId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/verification-cases/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}` |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}` |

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
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "VERSION_REQUIRED",
  "code": "VERSION_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyVerificationController-Get-813a924bdd2b-activity.svg)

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
    N3["CompanyVerificationController.Get"]
    N2 --> N3
    N4["GetMyVerificationCaseQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-Get-813a924bdd2b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `Get` |
| GetMyVerificationCaseQueryHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as GetMyVerificationCaseQueryHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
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

## 3. POST /api/companies/{companyId}/change-requests

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `CompanyVerificationController`. Luồng được xử lý bởi `CreateChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/change-requests` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/change-requests` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/change-requests` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/change-requests HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/change-requests` |

Body `input` — `ChangeRequestInput`:
```json
{
  "reason": "Ví dụ",
  "legalName": null,
  "taxId": null,
  "displayName": null,
  "email": null,
  "phone": null,
  "address": null,
  "foundedDate": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `ChangeRequestInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 2000 ký tự/phần tử; Tối thiểu 10 ký tự | `"Ví dụ"` |
| `legalName` | Trường `LegalName` của `ChangeRequestInput` | `string` | Cho phép null | Tối đa 255 ký tự/phần tử | `null` |
| `taxId` | Trường `TaxId` của `ChangeRequestInput` | `string` | Cho phép null | Tối đa 50 ký tự/phần tử | `null` |
| `displayName` | Tên hiển thị | `string` | Cho phép null | Tối đa 255 ký tự/phần tử | `null` |
| `email` | Địa chỉ email | `string` | Cho phép null | Tối đa 320 ký tự/phần tử | `null` |
| `phone` | Trường `Phone` của `ChangeRequestInput` | `string` | Cho phép null | Tối đa 50 ký tự/phần tử | `null` |
| `address` | Trường `Address` của `ChangeRequestInput` | `string` | Cho phép null | Tối đa 500 ký tự/phần tử | `null` |
| `foundedDate` | Trường `FoundedDate` của `ChangeRequestInput` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |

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
| 400 | `CHANGE_REQUEST_EMPTY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_EMAIL_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `COMPANY_PHONE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_TAX_ID_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "CHANGE_REQUEST_EMPTY",
  "code": "CHANGE_REQUEST_EMPTY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyVerificationController-Create-0f92fed58932-activity.svg)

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
    N3["CompanyVerificationController.Create"]
    N2 --> N3
    N4["CreateChangeRequestCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-Create-0f92fed58932-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `Create` |
| CreateChangeRequestCommandHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as CreateChangeRequestCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Create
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

## 4. PUT /api/companies/{companyId}/change-requests/{caseId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `CompanyVerificationController`. Luồng được xử lý bởi `UpdateChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/companies/{companyId:guid}/change-requests/{caseId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/change-requests/{caseId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/change-requests/{caseId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
PUT /api/companies/11111111-1111-4111-8111-111111111111/change-requests/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/change-requests/{caseId:guid}` |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/change-requests/{caseId:guid}` |

Body `input` — `ChangeRequestUpdateInput`:
```json
{
  "version": null,
  "reason": "Ví dụ",
  "legalName": null,
  "taxId": null,
  "displayName": null,
  "email": null,
  "phone": null,
  "address": null,
  "foundedDate": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `ChangeRequestUpdateInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |
| `reason` | Trường `Reason` của `ChangeRequestUpdateInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 2000 ký tự/phần tử; Tối thiểu 10 ký tự | `"Ví dụ"` |
| `legalName` | Trường `LegalName` của `ChangeRequestUpdateInput` | `string` | Cho phép null | Tối đa 255 ký tự/phần tử | `null` |
| `taxId` | Trường `TaxId` của `ChangeRequestUpdateInput` | `string` | Cho phép null | Tối đa 50 ký tự/phần tử | `null` |
| `displayName` | Tên hiển thị | `string` | Cho phép null | Tối đa 255 ký tự/phần tử | `null` |
| `email` | Địa chỉ email | `string` | Cho phép null | Tối đa 320 ký tự/phần tử | `null` |
| `phone` | Trường `Phone` của `ChangeRequestUpdateInput` | `string` | Cho phép null | Tối đa 50 ký tự/phần tử | `null` |
| `address` | Trường `Address` của `ChangeRequestUpdateInput` | `string` | Cho phép null | Tối đa 500 ký tự/phần tử | `null` |
| `foundedDate` | Trường `FoundedDate` của `ChangeRequestUpdateInput` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |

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
| 400 | `CHANGE_REQUEST_EMPTY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_TAX_ID_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "CHANGE_REQUEST_EMPTY",
  "code": "CHANGE_REQUEST_EMPTY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyVerificationController-Update-bf0124d31bdb-activity.svg)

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
    N3["CompanyVerificationController.Update"]
    N2 --> N3
    N4["UpdateChangeRequestCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-Update-bf0124d31bdb-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `Update` |
| UpdateChangeRequestCommandHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as UpdateChangeRequestCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: PUT Update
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

## 5. POST /api/companies/{companyId}/verification-cases/{caseId}/submit

Action: `Submit`.

### Overview

Thực hiện thao tác `Submit` của `CompanyVerificationController`. Luồng được xử lý bởi `SubmitVerificationCaseCommand`.

Gửi giấy tờ bắt buộc từ `dueAt` trở đi vẫn được nhận, nhưng doanh nghiệp đang hoạt động bị tạm đình chỉ trong cùng giao dịch cho đến khi hồ sơ được duyệt.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/submit` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/verification-cases/{caseId}/submit` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/verification-cases/{caseId}/submit` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/verification-cases/11111111-1111-4111-8111-111111111111/submit HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/submit` |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/submit` |

Body `input` — `VersionCommand`:
```json
{
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `VersionCommand` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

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
| 400 | `CHANGE_REQUEST_EMPTY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_EMAIL_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `COMPANY_PHONE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `LEGAL_CHANGE_DOCUMENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `REQUESTED_DOCUMENTS_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `VERIFICATION_SUPPLEMENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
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
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_TAX_ID_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_REQUEST_EXPIRED` | Yêu cầu giấy tờ không bắt buộc đã quá hạn nên không nộp được nữa. |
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
  "title": "CHANGE_REQUEST_EMPTY",
  "code": "CHANGE_REQUEST_EMPTY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyVerificationController-Submit-98aadb2bcbed-activity.svg)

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
    N3["CompanyVerificationController.Submit"]
    N2 --> N3
    N4["SubmitVerificationCaseCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-Submit-98aadb2bcbed-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `Submit` |
| SubmitVerificationCaseCommandHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as SubmitVerificationCaseCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Submit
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

## 6. POST /api/companies/{companyId}/verification-cases/{caseId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `CompanyVerificationController`. Luồng được xử lý bởi `CancelChangeRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/verification-cases/{caseId}/cancel` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/verification-cases/{caseId}/cancel` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/verification-cases/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/cancel` |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/cancel` |

Body `input` — `VersionCommand`:
```json
{
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `VersionCommand` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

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
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/CompanyVerificationController-Cancel-23c0077388ab-activity.svg)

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
    N3["CompanyVerificationController.Cancel"]
    N2 --> N3
    N4["CancelChangeRequestCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-Cancel-23c0077388ab-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `Cancel` |
| CancelChangeRequestCommandHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as CancelChangeRequestCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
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

## 7. POST /api/companies/{companyId}/verification-cases/{caseId}/documents/upload

Action: `Upload`.

### Overview

Thực hiện thao tác `Upload` của `CompanyVerificationController`. Luồng được xử lý bởi `UploadVerificationDocumentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/upload` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/verification-cases/{caseId}/documents/upload` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/verification-cases/{caseId}/documents/upload` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 10551296 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/verification-cases/11111111-1111-4111-8111-111111111111/documents/upload HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/upload` |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/upload` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `VerificationUploadForm` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |
| `documentType` | Trường `DocumentType` của `VerificationUploadForm` | `string` | Bắt buộc | Bắt buộc; Tối đa 80 ký tự/phần tử | `"Ví dụ"` |
| `file` | File tải lên | `file` | Bắt buộc | Bắt buộc | `"example.png"` |

### Response sample

Schema `CompanyVerificationDocumentView` (ví dụ):
```json
{
  "documentId": "11111111-1111-4111-8111-111111111111",
  "caseId": "11111111-1111-4111-8111-111111111111",
  "documentType": "Ví dụ",
  "fileName": "Ví dụ",
  "objectKey": "Ví dụ",
  "contentType": "Ví dụ",
  "checksumSha256": "Ví dụ",
  "uploadedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `documentId` | Trường `DocumentId` của `CompanyVerificationDocumentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `caseId` | Trường `CaseId` của `CompanyVerificationDocumentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documentType` | Trường `DocumentType` của `CompanyVerificationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `objectKey` | Trường `ObjectKey` của `CompanyVerificationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `CompanyVerificationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checksumSha256` | Trường `ChecksumSha256` của `CompanyVerificationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadedAt` | Trường `UploadedAt` của `CompanyVerificationDocumentView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_METADATA` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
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
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_TYPE_FILE_LIMIT_REACHED` | Loại giấy tờ đã đủ 5 tệp đang có trong hồ sơ. |
| 409 | `DOCUMENT_TYPE_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_TYPE_NOT_REQUESTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_REQUEST_EXPIRED` | Yêu cầu giấy tờ không bắt buộc đã quá hạn nên không nộp được nữa. |
| 409 | `VERIFICATION_CASE_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 413 | `DOCUMENT_TOO_LARGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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

![Activity Diagram](diagrams/CompanyVerificationController-Upload-e19869fdaa7e-activity.svg)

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
    N3["CompanyVerificationController.Upload"]
    N2 --> N3
    N4["UploadVerificationDocumentCommandHandler.HandleCoreAsync"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-Upload-e19869fdaa7e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `Upload` |
| UploadVerificationDocumentCommandHandler | `HandleCoreAsync` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as UploadVerificationDocumentCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Upload
    P1->>P2: HandleCoreAsync
    P2->>P3: CompanyAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. DELETE /api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}

Action: `DeleteDocument`.

### Overview

Xóa/thu hồi thao tác `DeleteDocument` của `CompanyVerificationController`. Luồng được xử lý bởi `DeleteVerificationDocumentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
DELETE /api/companies/11111111-1111-4111-8111-111111111111/verification-cases/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}` |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}` |

Body `input` — `VersionCommand`:
```json
{
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `VersionCommand` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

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
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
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
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `VERIFICATION_CASE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_REQUEST_EXPIRED` | Yêu cầu giấy tờ không bắt buộc đã quá hạn nên không nộp được nữa. |
| 409 | `VERIFICATION_CASE_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_DOCUMENT_OBJECT_KEY",
  "code": "INVALID_DOCUMENT_OBJECT_KEY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyVerificationController-DeleteDocument-bb198f9b8fbb-activity.svg)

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
    N3["CompanyVerificationController.DeleteDocument"]
    N2 --> N3
    N4["DeleteVerificationDocumentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyVerificationActions.CompanyAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-DeleteDocument-bb198f9b8fbb-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `DeleteDocument` |
| DeleteVerificationDocumentCommandHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as DeleteVerificationDocumentCommandHandler
    participant P3 as CompanyVerificationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE DeleteDocument
    P1->>P2: Handle
    P2->>P3: CompanyAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 9. GET /api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}/view

Action: `View`.

### Overview

Đọc/tra cứu thao tác `View` của `CompanyVerificationController`. Luồng được xử lý bởi `DownloadVerificationDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/verification-cases/{caseId}/documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/verification-cases/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}/view` |
| `caseId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/verification-cases/{caseId:guid}/documents/{documentId:guid}/view` |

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

![Activity Diagram](diagrams/CompanyVerificationController-View-7c726d8f4d21-activity.svg)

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
    N3["CompanyVerificationController.View"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-View-7c726d8f4d21-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `View` |
| DownloadVerificationDocumentQueryHandler | `Handle` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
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

## 10. GET /api/companies/{companyId}/profile-changes

Action: `ProfileChanges`.

### Overview

Đọc/tra cứu thao tác `ProfileChanges` của `CompanyVerificationController`. Luồng được xử lý bởi `ListProfileChangesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/profile-changes` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/profile-changes` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/profile-changes` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/profile-changes HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/profile-changes` |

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

![Activity Diagram](diagrams/CompanyVerificationController-ProfileChanges-32d1705b2299-activity.svg)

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
    N3["CompanyVerificationController.ProfileChanges"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-ProfileChanges-32d1705b2299-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `ProfileChanges` |
| ListProfileChangesQueryHandler | `Handle` |
| CompanyVerificationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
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

## 11. GET /api/companies/{companyId}/change-requests/document-types

Action: `ChangeDocumentTypes`.

### Overview

Đọc/tra cứu thao tác `ChangeDocumentTypes` của `CompanyVerificationController`. Luồng được xử lý bởi `ListChangeDocumentTypesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/change-requests/document-types` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/change-requests/document-types` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/change-requests/document-types` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/change-requests/document-types HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/change-requests/document-types` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<DocumentTypeRequirement>` (ví dụ):
```json
[
  {
    "code": "EXAMPLE",
    "name": "Ví dụ"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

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

![Activity Diagram](diagrams/CompanyVerificationController-ChangeDocumentTypes-96ea702af564-activity.svg)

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
    N3["CompanyVerificationController.ChangeDocumentTypes"]
    N2 --> N3
    N4["ListChangeDocumentTypesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/CompanyVerificationController-ChangeDocumentTypes-96ea702af564-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyVerificationController | `ChangeDocumentTypes` |
| ListChangeDocumentTypesQueryHandler | `Handle` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyVerificationController
    participant P2 as ListChangeDocumentTypesQueryHandler
    participant P3 as CompanyStore
    participant P4 as PostgreSQL
    P0->>P1: GET ChangeDocumentTypes
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 12. GET /api/companies/{companyId}/documents

Action: `Documents`.

### Overview

Mọi loại giấy tờ đang hiện cho doanh nghiệp, kèm bản đang có hiệu lực và tiến độ của hồ sơ đang mở. Trạng thái được tính khi đọc. Xử lý bởi `ListCompanyDocumentsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/documents` |
| Quyền | `BUSINESS_OWNER` của đúng doanh nghiệp |
| HTTP thành công | 200 |

### Response sample

```json
{
  "blockedReason": null,
  "openCaseId": null,
  "documents": [
    {
      "code": "ISO_CERTIFICATE",
      "name": "Chứng nhận ISO",
      "description": null,
      "required": false,
      "approvedAt": "2026-12-01T09:00:00+07:00",
      "approvedFiles": [
        {
          "registrationId": null,
          "caseId": "11111111-1111-4111-8111-111111111111",
          "documentId": "22222222-2222-4222-8222-222222222222",
          "fileName": "iso.pdf",
          "contentType": "application/pdf",
          "uploadedAt": "2026-11-30T09:00:00+07:00"
        }
      ],
      "progress": null,
      "canAdd": true
    }
  ]
}
```

| Field | Description |
| --- | --- |
| `blockedReason` | Vì sao chưa tự bổ sung được: `COMPANY_NOT_VERIFIED`, `COMPANY_NOT_ACTIVE`, `SELF_SUBMISSION_OWNER_UNKNOWN`, `MANDATORY_DOCUMENTS_MISSING`, `VERIFICATION_CASE_ALREADY_OPEN`, `VERIFICATION_REQUEST_EXPIRED`; `null` là được |
| `documents[].approvedFiles` | Tệp của bản đang có hiệu lực. Có `registrationId` thì tệp thuộc hồ sơ đăng ký, có `caseId` thì thuộc hồ sơ xác minh |
| `documents[].progress` | `REQUESTED`, `DRAFT`, `NEEDS_MORE`, `IN_REVIEW`, hoặc `null` khi hồ sơ đang mở không có loại này |
| `documents[].canAdd` | Chủ doanh nghiệp tải được tệp loại này ngay bây giờ |

### Validation

| Status code | Code | Description |
| --- | --- | --- |
| 401 | `UNAUTHORIZED` | Chưa đăng nhập |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Không phải chủ của doanh nghiệp này |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy doanh nghiệp |

### Sequence Diagram

```mermaid
sequenceDiagram
    autonumber
    participant C as Mobile
    participant A as CompanyVerificationController
    participant H as ListCompanyDocumentsQueryHandler
    participant D as PostgreSQL
    C->>A: GET documents
    A->>H: Handle
    H->>D: Đọc danh mục, hồ sơ đăng ký, hồ sơ xác minh
    D-->>H: Dữ liệu
    H-->>A: CompanyDocumentsView
    A-->>C: HTTP 200
```

## 13. POST /api/companies/{companyId}/documents/upload

Action: `StartSelfSubmission`.

### Overview

Tệp đầu tiên của hồ sơ doanh nghiệp tự bổ sung. Hồ sơ chỉ được tạo khi tệp lưu thành công, hạn gửi 14 ngày. Các tệp sau dùng API số 7 với `caseId` của hồ sơ; hồ sơ tự bổ sung nhận thêm loại không bắt buộc khác. Xử lý bởi `UploadVerificationDocumentCommand` với `CaseId = null`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/documents/upload` |
| Quyền | `BUSINESS_OWNER` của đúng doanh nghiệp |
| Content-Type request | multipart/form-data: `documentType`, `file` (PDF, PNG, JPEG, tối đa 10 MB) |
| HTTP thành công | 201 |
| Response | `CompanyVerificationDocumentView` |

### Validation

| Status code | Code | Description |
| --- | --- | --- |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Không phải chủ của doanh nghiệp này |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Đang có hồ sơ xác minh khác; hai thiết bị cùng bắt đầu thì chỉ một bên thành công |
| 409 | `COMPANY_NOT_VERIFIED`, `COMPANY_NOT_ACTIVE`, `MANDATORY_DOCUMENTS_MISSING`, `SELF_SUBMISSION_OWNER_UNKNOWN` | Chưa đủ điều kiện tự bổ sung |
| 409 | `DOCUMENT_TYPE_MANDATORY` | Loại này là bắt buộc, phải nộp theo yêu cầu của nền tảng |

### Activity Diagram

```mermaid
flowchart TD
    S((Start)) --> P{Chủ doanh nghiệp?}
    P -->|Không| F[Trả lỗi]
    P -->|Có| Q{Đủ điều kiện và chưa có hồ sơ mở?}
    Q -->|Không| F
    Q -->|Có| U[Lưu tệp]
    U -->|Lỗi| F
    U -->|Xong| K[Trong khóa: kiểm tra lại, tạo hồ sơ và ghi tệp]
    K -->|Có người vừa mở trước| R[Xóa tệp vừa lưu, trả 409]
    K -->|Xong| E((HTTP 201))
```
