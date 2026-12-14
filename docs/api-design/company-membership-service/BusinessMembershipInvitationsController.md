# BusinessMembershipInvitationsController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `BusinessMembershipInvitationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/membership-invitations` | `List` | [Chi tiết](#1-get-apicompaniescompanyidmembership-invitations) |
| 2 | `POST` | `/api/companies/{companyId}/membership-invitations/{invitationId}/accept` | `Accept` | [Chi tiết](#2-post-apicompaniescompanyidmembership-invitationsinvitationidaccept) |
| 3 | `POST` | `/api/companies/{companyId}/membership-invitations/{invitationId}/decline` | `Decline` | [Chi tiết](#3-post-apicompaniescompanyidmembership-invitationsinvitationiddecline) |

## 1. GET /api/companies/{companyId}/membership-invitations

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `BusinessMembershipInvitationsController`. Luồng được xử lý bởi `ListCompanyInvitationsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/membership-invitations` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/membership-invitations` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/membership-invitations` |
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
| `INVALID_PAGINATION` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/membership-invitations?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/membership-invitations` |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPage` (ví dụ):
```json
{
  "items": [
    {
      "invitation": {
        "invitationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "companyId": "11111111-1111-4111-8111-111111111111",
        "invitedByAccountId": "11111111-1111-4111-8111-111111111111",
        "status": "PENDING",
        "expiresAt": "2027-01-11T16:59:59Z",
        "respondedByAccountId": null,
        "respondedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00"
      },
      "effectiveStatus": "PENDING",
      "companyName": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MembershipInvitationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].invitation` | Trường `Invitation` của `MembershipPage` | `MembershipInvitation` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].invitation.invitationId` | Trường `InvitationId` của `MembershipPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].invitation.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].invitation.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].invitation.invitedByAccountId` | Trường `InvitedByAccountId` của `MembershipPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].invitation.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` | `"PENDING"` |
| `items[].invitation.expiresAt` | Trường `ExpiresAt` của `MembershipPage` | `string (ISO-8601)` | Bắt buộc trong phản hồi | Xem Validation | `"2027-01-11T16:59:59Z"` |
| `items[].invitation.respondedByAccountId` | Trường `RespondedByAccountId` của `MembershipPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].invitation.respondedAt` | Trường `RespondedAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].invitation.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].effectiveStatus` | Trường `EffectiveStatus` của `MembershipPage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` | `"PENDING"` |
| `items[].companyName` | Trường `CompanyName` của `MembershipPage` | `string` | Cho phép null | Xem Validation | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `MembershipPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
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
  "title": "INVALID_PAGINATION",
  "code": "INVALID_PAGINATION",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/BusinessMembershipInvitationsController-List-b280c78df828-activity.svg)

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
    N3["BusinessMembershipInvitationsController.List"]
    N2 --> N3
    N4["ListCompanyInvitationsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipDisplayReaderActions.NamesAsync"]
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

![Sequence Diagram](diagrams/BusinessMembershipInvitationsController-List-b280c78df828-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessMembershipInvitationsController | `List` |
| ListCompanyInvitationsQueryHandler | `Handle` |
| MembershipDisplayReaderActions | `NamesAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessMembershipInvitationsController
    participant P2 as ListCompanyInvitationsQueryHandler
    participant P3 as MembershipDisplayReaderActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: NamesAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/companies/{companyId}/membership-invitations/{invitationId}/accept

Action: `Accept`.

### Overview

Thực hiện thao tác `Accept` của `BusinessMembershipInvitationsController`. Luồng được xử lý bởi `AcceptInvitationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/membership-invitations/{invitationId:guid}/accept` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/membership-invitations/{invitationId}/accept` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/membership-invitations/{invitationId}/accept` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/membership-invitations/11111111-1111-4111-8111-111111111111/accept HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/membership-invitations/{invitationId:guid}/accept` |
| `invitationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/membership-invitations/{invitationId:guid}/accept` |

Body `input` — `InvitationCommand`:
```json
{}
```

Payload JSON được kiểm tra theo các quy tắc tại phần Validation.

### Response sample

Schema `InvitationAcceptanceView` (ví dụ):
```json
{
  "invitation": {
    "invitation": {
      "invitationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "invitedByAccountId": "11111111-1111-4111-8111-111111111111",
      "status": "PENDING",
      "expiresAt": "2027-01-11T16:59:59Z",
      "respondedByAccountId": null,
      "respondedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00"
    },
    "effectiveStatus": "PENDING",
    "companyName": null
  },
  "application": {
    "application": {
      "applicationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "invitationId": null,
      "status": "APPROVED",
      "submittedByAccountId": "11111111-1111-4111-8111-111111111111",
      "submittedAt": null,
      "expiresAt": "2027-01-12T23:59:59.999+07:00",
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invitation` | Trường `Invitation` của `InvitationAcceptanceView` | `MembershipInvitationView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invitation.invitation` | Trường `Invitation` của `InvitationAcceptanceView` | `MembershipInvitation` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invitation.invitation.invitationId` | Trường `InvitationId` của `InvitationAcceptanceView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.invitation.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.invitation.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.invitation.invitedByAccountId` | Trường `InvitedByAccountId` của `InvitationAcceptanceView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.invitation.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` | `"PENDING"` |
| `invitation.invitation.expiresAt` | Trường `ExpiresAt` của `InvitationAcceptanceView` | `string (ISO-8601)` | Bắt buộc trong phản hồi | Xem Validation | `"2027-01-11T16:59:59Z"` |
| `invitation.invitation.respondedByAccountId` | Trường `RespondedByAccountId` của `InvitationAcceptanceView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invitation.invitation.respondedAt` | Trường `RespondedAt` của `InvitationAcceptanceView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invitation.invitation.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `invitation.effectiveStatus` | Trường `EffectiveStatus` của `InvitationAcceptanceView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` | `"PENDING"` |
| `invitation.companyName` | Trường `CompanyName` của `InvitationAcceptanceView` | `string` | Cho phép null | Xem Validation | `null` |
| `application` | Trường `Application` của `InvitationAcceptanceView` | `MembershipApplicationView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.application` | Trường `Application` của `InvitationAcceptanceView` | `MembershipApplication` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.application.applicationId` | Trường `ApplicationId` của `InvitationAcceptanceView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.application.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.application.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.application.invitationId` | Trường `InvitationId` của `InvitationAcceptanceView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.application.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN`, `EXPIRED` | `"APPROVED"` |
| `application.application.submittedByAccountId` | Trường `SubmittedByAccountId` của `InvitationAcceptanceView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.application.submittedAt` | Trường `SubmittedAt` của `InvitationAcceptanceView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.application.expiresAt` | Hạn xét duyệt: hết ngày thứ 30 sau khi gửi (giờ Việt Nam); quá hạn mà hiệp hội chưa xét thì trạng thái đọc là `EXPIRED` | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2027-01-12T23:59:59.999+07:00"` |
| `application.application.reviewedByAccountId` | Trường `ReviewedByAccountId` của `InvitationAcceptanceView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.application.reviewedAt` | Trường `ReviewedAt` của `InvitationAcceptanceView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.application.decisionReason` | Trường `DecisionReason` của `InvitationAcceptanceView` | `string` | Cho phép null | Xem Validation | `null` |
| `application.application.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.application.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.application.version` | Trường `Version` của `InvitationAcceptanceView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `application.company` | Trường `Company` của `InvitationAcceptanceView` | `ReviewCompany` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.company.taxId` | Trường `TaxId` của `InvitationAcceptanceView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `application.company.legalName` | Trường `LegalName` của `InvitationAcceptanceView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `application.company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `application.company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `application.company.foundedDate` | Trường `FoundedDate` của `InvitationAcceptanceView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `application.company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `application.company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `application.company.phone` | Trường `Phone` của `InvitationAcceptanceView` | `string` | Cho phép null | Xem Validation | `null` |
| `application.company.address` | Trường `Address` của `InvitationAcceptanceView` | `string` | Cho phép null | Xem Validation | `null` |
| `application.approvedBusinessRegistration` | Trường `ApprovedBusinessRegistration` của `InvitationAcceptanceView` | `ApprovedBusinessRegistration` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `application.approvedBusinessRegistration.registrationId` | Trường `RegistrationId` của `InvitationAcceptanceView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.approvedBusinessRegistration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED` | `"APPROVED"` |
| `application.approvedBusinessRegistration.reviewedAt` | Trường `ReviewedAt` của `InvitationAcceptanceView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.approvedBusinessRegistration.documents` | Trường `Documents` của `InvitationAcceptanceView` | `array<RegistrationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.approvedBusinessRegistration.documents[].documentId` | Trường `DocumentId` của `InvitationAcceptanceView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.approvedBusinessRegistration.documents[].documentType` | Trường `DocumentType` của `InvitationAcceptanceView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `application.approvedBusinessRegistration.documents[].documentTypeName` | Trường `DocumentTypeName` của `InvitationAcceptanceView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `application.approvedBusinessRegistration.documents[].isRequired` | Trường `IsRequired` của `InvitationAcceptanceView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `application.approvedBusinessRegistration.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `application.approvedBusinessRegistration.documents[].contentType` | Trường `ContentType` của `InvitationAcceptanceView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `application.approvedBusinessRegistration.documents[].uploadedAt` | Trường `UploadedAt` của `InvitationAcceptanceView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVITATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVITATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_INVITATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVITATION_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/BusinessMembershipInvitationsController-Accept-5380decfed63-activity.svg)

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
    N3["BusinessMembershipInvitationsController.Accept"]
    N2 --> N3
    N4["AcceptInvitationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipInvitationActions.RespondAsync"]
    N5 --> N6
    N7["MembershipApplicationActions.ViewAsync"]
    N6 --> N7
    N8["ApprovedBusinessProfile.FindAsync"]
    N7 --> N8
    N9["CompanyStore.ListAsync"]
    N8 --> N9
    N10["PostgreSQL"]
    N9 --> N10
    N11["Trả HTTP 200"]
    N10 --> N11
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N11 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessMembershipInvitationsController-Accept-5380decfed63-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessMembershipInvitationsController | `Accept` |
| AcceptInvitationCommandHandler | `Handle` |
| MembershipInvitationActions | `RespondAsync` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessMembershipInvitationsController
    participant P2 as AcceptInvitationCommandHandler
    participant P3 as MembershipInvitationActions
    participant P4 as MembershipApplicationActions
    participant P5 as ApprovedBusinessProfile
    participant P6 as CompanyStore
    participant P7 as PostgreSQL
    P0->>P1: POST Accept
    P1->>P2: Handle
    P2->>P3: RespondAsync
    P3->>P4: ViewAsync
    P4->>P5: FindAsync
    P5->>P6: ListAsync
    P6->>P7: Truy vấn / lưu theo method source
    P6-->>P5: Trả kết quả / lỗi
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/companies/{companyId}/membership-invitations/{invitationId}/decline

Action: `Decline`.

### Overview

Thực hiện thao tác `Decline` của `BusinessMembershipInvitationsController`. Luồng được xử lý bởi `DeclineInvitationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/membership-invitations/{invitationId:guid}/decline` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/membership-invitations/{invitationId}/decline` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/membership-invitations/{invitationId}/decline` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/membership-invitations/11111111-1111-4111-8111-111111111111/decline HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/membership-invitations/{invitationId:guid}/decline` |
| `invitationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/membership-invitations/{invitationId:guid}/decline` |

Body `input` — `InvitationCommand`:
```json
{}
```

Payload JSON được kiểm tra theo các quy tắc tại phần Validation.

### Response sample

Schema `MembershipInvitationView` (ví dụ):
```json
{
  "invitation": {
    "invitationId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "invitedByAccountId": "11111111-1111-4111-8111-111111111111",
    "status": "PENDING",
    "expiresAt": "2027-01-11T16:59:59Z",
    "respondedByAccountId": null,
    "respondedAt": null,
    "createdAt": "2026-11-22T09:00:00+07:00"
  },
  "effectiveStatus": "PENDING",
  "companyName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `invitation` | Trường `Invitation` của `MembershipInvitationView` | `MembershipInvitation` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `invitation.invitationId` | Trường `InvitationId` của `MembershipInvitationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.invitedByAccountId` | Trường `InvitedByAccountId` của `MembershipInvitationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invitation.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` | `"PENDING"` |
| `invitation.expiresAt` | Trường `ExpiresAt` của `MembershipInvitationView` | `string (ISO-8601)` | Bắt buộc trong phản hồi | Xem Validation | `"2027-01-11T16:59:59Z"` |
| `invitation.respondedByAccountId` | Trường `RespondedByAccountId` của `MembershipInvitationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `invitation.respondedAt` | Trường `RespondedAt` của `MembershipInvitationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `invitation.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `effectiveStatus` | Trường `EffectiveStatus` của `MembershipInvitationView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` | `"PENDING"` |
| `companyName` | Trường `CompanyName` của `MembershipInvitationView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVITATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INVITATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_INVITATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVITATION_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/BusinessMembershipInvitationsController-Decline-09ef13adcedc-activity.svg)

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
    N3["BusinessMembershipInvitationsController.Decline"]
    N2 --> N3
    N4["DeclineInvitationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipInvitationActions.RespondAsync"]
    N5 --> N6
    N7["MembershipApplicationActions.ViewAsync"]
    N6 --> N7
    N8["ApprovedBusinessProfile.FindAsync"]
    N7 --> N8
    N9["CompanyStore.ListAsync"]
    N8 --> N9
    N10["PostgreSQL"]
    N9 --> N10
    N11["Trả HTTP 200"]
    N10 --> N11
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N11 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessMembershipInvitationsController-Decline-09ef13adcedc-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessMembershipInvitationsController | `Decline` |
| DeclineInvitationCommandHandler | `Handle` |
| MembershipInvitationActions | `RespondAsync` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessMembershipInvitationsController
    participant P2 as DeclineInvitationCommandHandler
    participant P3 as MembershipInvitationActions
    participant P4 as MembershipApplicationActions
    participant P5 as ApprovedBusinessProfile
    participant P6 as CompanyStore
    participant P7 as PostgreSQL
    P0->>P1: POST Decline
    P1->>P2: Handle
    P2->>P3: RespondAsync
    P3->>P4: ViewAsync
    P4->>P5: FindAsync
    P5->>P6: ListAsync
    P6->>P7: Truy vấn / lưu theo method source
    P6-->>P5: Trả kết quả / lỗi
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
