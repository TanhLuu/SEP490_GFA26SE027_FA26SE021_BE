# MembershipApplicationsController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `MembershipApplicationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/membership-applications/{applicationId}` | `Get` | [Chi tiết](#1-get-apimembership-applicationsapplicationid) |
| 2 | `POST` | `/api/membership-applications/{applicationId}/submit` | `Submit` | [Chi tiết](#2-post-apimembership-applicationsapplicationidsubmit) |
| 3 | `POST` | `/api/membership-applications/{applicationId}/withdraw` | `Withdraw` | [Chi tiết](#3-post-apimembership-applicationsapplicationidwithdraw) |

## 1. GET /api/membership-applications/{applicationId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `MembershipApplicationsController`. Luồng được xử lý bởi `GetApplicationQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/membership-applications/{applicationId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/membership-applications/{applicationId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/membership-applications/{applicationId}` |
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

### Request sample

```http
GET /api/membership-applications/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `applicationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/membership-applications/{applicationId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipApplicationView` (ví dụ):
```json
{
  "application": {
    "applicationId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "invitationId": null,
    "status": "APPROVED",
    "submittedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "reviewedByAccountId": null,
    "reviewedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "company": {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "taxId": "Ví dụ",
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "status": "ACTIVE",
    "foundedDate": null,
    "description": null,
    "email": null,
    "phone": null,
    "address": null
  },
  "approvedBusinessRegistration": {
    "registrationId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reviewedAt": null,
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "documentType": "Ví dụ",
        "documentTypeName": "Ví dụ",
        "isRequired": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "uploadedAt": "2026-11-22T09:00:00+07:00"
      }
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `application` | Trường `Application` của `MembershipApplicationView` | `MembershipApplication` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.applicationId` | Trường `ApplicationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.invitationId` | Trường `InvitationId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `"APPROVED"` |
| `application.submittedByAccountId` | Trường `SubmittedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.submittedAt` | Trường `SubmittedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.reviewedByAccountId` | Trường `ReviewedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.reviewedAt` | Trường `ReviewedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.decisionReason` | Trường `DecisionReason` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `application.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.version` | Trường `Version` của `MembershipApplicationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `company` | Trường `Company` của `MembershipApplicationView` | `ReviewCompany` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.taxId` | Trường `TaxId` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.legalName` | Trường `LegalName` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `company.foundedDate` | Trường `FoundedDate` của `MembershipApplicationView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `company.phone` | Trường `Phone` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.address` | Trường `Address` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `approvedBusinessRegistration` | Trường `ApprovedBusinessRegistration` của `MembershipApplicationView` | `ApprovedBusinessRegistration` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `approvedBusinessRegistration.registrationId` | Trường `RegistrationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `approvedBusinessRegistration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED` | `"APPROVED"` |
| `approvedBusinessRegistration.reviewedAt` | Trường `ReviewedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `approvedBusinessRegistration.documents` | Trường `Documents` của `MembershipApplicationView` | `array<RegistrationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `approvedBusinessRegistration.documents[].documentId` | Trường `DocumentId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `approvedBusinessRegistration.documents[].documentType` | Trường `DocumentType` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].documentTypeName` | Trường `DocumentTypeName` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].isRequired` | Trường `IsRequired` của `MembershipApplicationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `approvedBusinessRegistration.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].contentType` | Trường `ContentType` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].uploadedAt` | Trường `UploadedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `DOCUMENT_TYPE_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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

![Activity Diagram](diagrams/MembershipApplicationsController-Get-96c808633e43-activity.svg)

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
    N3["MembershipApplicationsController.Get"]
    N2 --> N3
    N4["GetApplicationQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipApplicationActions.ViewAsync"]
    N5 --> N6
    N7["ApprovedBusinessProfile.FindAsync"]
    N6 --> N7
    N8["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/MembershipApplicationsController-Get-96c808633e43-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipApplicationsController | `Get` |
| GetApplicationQueryHandler | `Handle` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipApplicationsController
    participant P2 as GetApplicationQueryHandler
    participant P3 as MembershipApplicationActions
    participant P4 as ApprovedBusinessProfile
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: FindAsync
    P4->>P5: ListAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/membership-applications/{applicationId}/submit

Action: `Submit`.

### Overview

Thực hiện thao tác `Submit` của `MembershipApplicationsController`. Luồng được xử lý bởi `SubmitApplicationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/membership-applications/{applicationId:guid}/submit` |
| URL service (Compose Development) | `http://localhost:5301/api/membership-applications/{applicationId}/submit` |
| URL Gateway | `http://localhost:5001/company-membership/api/membership-applications/{applicationId}/submit` |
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
POST /api/membership-applications/11111111-1111-4111-8111-111111111111/submit HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `applicationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/membership-applications/{applicationId:guid}/submit` |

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

Schema `MembershipApplicationView` (ví dụ):
```json
{
  "application": {
    "applicationId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "invitationId": null,
    "status": "APPROVED",
    "submittedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "reviewedByAccountId": null,
    "reviewedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "company": {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "taxId": "Ví dụ",
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "status": "ACTIVE",
    "foundedDate": null,
    "description": null,
    "email": null,
    "phone": null,
    "address": null
  },
  "approvedBusinessRegistration": {
    "registrationId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reviewedAt": null,
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "documentType": "Ví dụ",
        "documentTypeName": "Ví dụ",
        "isRequired": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "uploadedAt": "2026-11-22T09:00:00+07:00"
      }
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `application` | Trường `Application` của `MembershipApplicationView` | `MembershipApplication` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.applicationId` | Trường `ApplicationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.invitationId` | Trường `InvitationId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `"APPROVED"` |
| `application.submittedByAccountId` | Trường `SubmittedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.submittedAt` | Trường `SubmittedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.reviewedByAccountId` | Trường `ReviewedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.reviewedAt` | Trường `ReviewedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.decisionReason` | Trường `DecisionReason` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `application.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.version` | Trường `Version` của `MembershipApplicationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `company` | Trường `Company` của `MembershipApplicationView` | `ReviewCompany` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.taxId` | Trường `TaxId` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.legalName` | Trường `LegalName` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `company.foundedDate` | Trường `FoundedDate` của `MembershipApplicationView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `company.phone` | Trường `Phone` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.address` | Trường `Address` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `approvedBusinessRegistration` | Trường `ApprovedBusinessRegistration` của `MembershipApplicationView` | `ApprovedBusinessRegistration` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `approvedBusinessRegistration.registrationId` | Trường `RegistrationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `approvedBusinessRegistration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED` | `"APPROVED"` |
| `approvedBusinessRegistration.reviewedAt` | Trường `ReviewedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `approvedBusinessRegistration.documents` | Trường `Documents` của `MembershipApplicationView` | `array<RegistrationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `approvedBusinessRegistration.documents[].documentId` | Trường `DocumentId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `approvedBusinessRegistration.documents[].documentType` | Trường `DocumentType` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].documentTypeName` | Trường `DocumentTypeName` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].isRequired` | Trường `IsRequired` của `MembershipApplicationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `approvedBusinessRegistration.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].contentType` | Trường `ContentType` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].uploadedAt` | Trường `UploadedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_APPLICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `MEMBERSHIP_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_APPLICATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_TYPE_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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

![Activity Diagram](diagrams/MembershipApplicationsController-Submit-46ad4da2ab04-activity.svg)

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
    N3["MembershipApplicationsController.Submit"]
    N2 --> N3
    N4["SubmitApplicationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipApplicationActions.ViewAsync"]
    N5 --> N6
    N7["ApprovedBusinessProfile.FindAsync"]
    N6 --> N7
    N8["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/MembershipApplicationsController-Submit-46ad4da2ab04-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipApplicationsController | `Submit` |
| SubmitApplicationCommandHandler | `Handle` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipApplicationsController
    participant P2 as SubmitApplicationCommandHandler
    participant P3 as MembershipApplicationActions
    participant P4 as ApprovedBusinessProfile
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Submit
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: FindAsync
    P4->>P5: ListAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/membership-applications/{applicationId}/withdraw

Action: `Withdraw`.

### Overview

Thực hiện thao tác `Withdraw` của `MembershipApplicationsController`. Luồng được xử lý bởi `WithdrawApplicationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/membership-applications/{applicationId:guid}/withdraw` |
| URL service (Compose Development) | `http://localhost:5301/api/membership-applications/{applicationId}/withdraw` |
| URL Gateway | `http://localhost:5001/company-membership/api/membership-applications/{applicationId}/withdraw` |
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
POST /api/membership-applications/11111111-1111-4111-8111-111111111111/withdraw HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `applicationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/membership-applications/{applicationId:guid}/withdraw` |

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

Schema `MembershipApplicationView` (ví dụ):
```json
{
  "application": {
    "applicationId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "invitationId": null,
    "status": "APPROVED",
    "submittedByAccountId": "11111111-1111-4111-8111-111111111111",
    "submittedAt": null,
    "reviewedByAccountId": null,
    "reviewedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "company": {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "taxId": "Ví dụ",
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "status": "ACTIVE",
    "foundedDate": null,
    "description": null,
    "email": null,
    "phone": null,
    "address": null
  },
  "approvedBusinessRegistration": {
    "registrationId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "reviewedAt": null,
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "documentType": "Ví dụ",
        "documentTypeName": "Ví dụ",
        "isRequired": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "uploadedAt": "2026-11-22T09:00:00+07:00"
      }
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `application` | Trường `Application` của `MembershipApplicationView` | `MembershipApplication` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.applicationId` | Trường `ApplicationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.invitationId` | Trường `InvitationId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `"APPROVED"` |
| `application.submittedByAccountId` | Trường `SubmittedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.submittedAt` | Trường `SubmittedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.reviewedByAccountId` | Trường `ReviewedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.reviewedAt` | Trường `ReviewedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.decisionReason` | Trường `DecisionReason` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `application.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.version` | Trường `Version` của `MembershipApplicationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `company` | Trường `Company` của `MembershipApplicationView` | `ReviewCompany` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.taxId` | Trường `TaxId` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.legalName` | Trường `LegalName` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `company.foundedDate` | Trường `FoundedDate` của `MembershipApplicationView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `company.phone` | Trường `Phone` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.address` | Trường `Address` của `MembershipApplicationView` | `string` | Cho phép null | Xem Validation | `null` |
| `approvedBusinessRegistration` | Trường `ApprovedBusinessRegistration` của `MembershipApplicationView` | `ApprovedBusinessRegistration` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `approvedBusinessRegistration.registrationId` | Trường `RegistrationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `approvedBusinessRegistration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED` | `"APPROVED"` |
| `approvedBusinessRegistration.reviewedAt` | Trường `ReviewedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `approvedBusinessRegistration.documents` | Trường `Documents` của `MembershipApplicationView` | `array<RegistrationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `approvedBusinessRegistration.documents[].documentId` | Trường `DocumentId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `approvedBusinessRegistration.documents[].documentType` | Trường `DocumentType` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].documentTypeName` | Trường `DocumentTypeName` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].isRequired` | Trường `IsRequired` của `MembershipApplicationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `approvedBusinessRegistration.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].contentType` | Trường `ContentType` của `MembershipApplicationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `approvedBusinessRegistration.documents[].uploadedAt` | Trường `UploadedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_APPLICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_TYPE_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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

![Activity Diagram](diagrams/MembershipApplicationsController-Withdraw-01b1ef6b9940-activity.svg)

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
    N3["MembershipApplicationsController.Withdraw"]
    N2 --> N3
    N4["WithdrawApplicationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipApplicationActions.ViewAsync"]
    N5 --> N6
    N7["ApprovedBusinessProfile.FindAsync"]
    N6 --> N7
    N8["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/MembershipApplicationsController-Withdraw-01b1ef6b9940-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipApplicationsController | `Withdraw` |
| WithdrawApplicationCommandHandler | `Handle` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipApplicationsController
    participant P2 as WithdrawApplicationCommandHandler
    participant P3 as MembershipApplicationActions
    participant P4 as ApprovedBusinessProfile
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Withdraw
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: FindAsync
    P4->>P5: ListAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
