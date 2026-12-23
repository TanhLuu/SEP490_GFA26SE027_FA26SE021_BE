# AssociationMembershipApplicationsController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `AssociationMembershipApplicationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/association/tenants/{tenantId}/membership-applications/{applicationId}/approve` | `Approve` | [Chi tiết](#1-post-apiassociationtenantstenantidmembership-applicationsapplicationidapprove) |
| 2 | `GET` | `/api/association/tenants/{tenantId}/membership-applications` | `List` | [Chi tiết](#2-get-apiassociationtenantstenantidmembership-applications) |
| 3 | `GET` | `/api/association/tenants/{tenantId}/membership-applications/{applicationId}` | `Get` | [Chi tiết](#3-get-apiassociationtenantstenantidmembership-applicationsapplicationid) |
| 4 | `POST` | `/api/association/tenants/{tenantId}/membership-applications/{applicationId}/reject` | `Reject` | [Chi tiết](#4-post-apiassociationtenantstenantidmembership-applicationsapplicationidreject) |

## 1. POST /api/association/tenants/{tenantId}/membership-applications/{applicationId}/approve

Action: `Approve`.

### Overview

Thực hiện thao tác `Approve` của `AssociationMembershipApplicationsController`. Luồng được xử lý bởi `ApproveApplicationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}/approve` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-applications/{applicationId}/approve` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-applications/{applicationId}/approve` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-applications/11111111-1111-4111-8111-111111111111/approve HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}/approve` |
| `applicationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}/approve` |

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

Schema `MembershipApprovalResult` (ví dụ):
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
    "expiresAt": "2027-01-12T23:59:59.999+07:00",
    "reviewedByAccountId": null,
    "reviewedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "membership": {
    "membershipId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "packageId": null,
    "sourceType": "APPLICATION",
    "sourceId": null,
    "status": "ACTIVE",
    "startsAt": null,
    "endsAt": null,
    "activatedAt": null,
    "billingInvoiceId": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "invoiceProvisioningStatus": "ACTIVE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `application` | Trường `Application` của `MembershipApprovalResult` | `MembershipApplication` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.applicationId` | Trường `ApplicationId` của `MembershipApprovalResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.invitationId` | Trường `InvitationId` của `MembershipApprovalResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN`, `EXPIRED` | `"APPROVED"` |
| `application.submittedByAccountId` | Trường `SubmittedByAccountId` của `MembershipApprovalResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.submittedAt` | Trường `SubmittedAt` của `MembershipApprovalResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.expiresAt` | Hạn xét duyệt: hết ngày thứ 30 sau khi gửi (giờ Việt Nam); quá hạn mà hiệp hội chưa xét thì trạng thái đọc là `EXPIRED` | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2027-01-12T23:59:59.999+07:00"` |
| `application.reviewedByAccountId` | Trường `ReviewedByAccountId` của `MembershipApprovalResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.reviewedAt` | Trường `ReviewedAt` của `MembershipApprovalResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.decisionReason` | Trường `DecisionReason` của `MembershipApprovalResult` | `string` | Cho phép null | Xem Validation | `null` |
| `application.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `application.version` | Trường `Version` của `MembershipApprovalResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `membership` | Trường `Membership` của `MembershipApprovalResult` | `Membership` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `membership.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `membership.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `membership.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `membership.packageId` | Trường `PackageId` của `MembershipApprovalResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `membership.sourceType` | Trường `SourceType` của `MembershipApprovalResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `APPLICATION`, `INVITATION`, `ADMIN_IMPORT` | `"APPLICATION"` |
| `membership.sourceId` | Trường `SourceId` của `MembershipApprovalResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `membership.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `"ACTIVE"` |
| `membership.startsAt` | Trường `StartsAt` của `MembershipApprovalResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `membership.endsAt` | Trường `EndsAt` của `MembershipApprovalResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `membership.activatedAt` | Trường `ActivatedAt` của `MembershipApprovalResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `membership.billingInvoiceId` | Trường `BillingInvoiceId` của `MembershipApprovalResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `membership.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `membership.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `membership.version` | Trường `Version` của `MembershipApprovalResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `invoiceProvisioningStatus` | Trường `InvoiceProvisioningStatus` của `MembershipApprovalResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |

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
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_APPLICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `MEMBERSHIP_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_QUOTA_EXCEEDED` | Vượt giới hạn cho phép của thao tác. |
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
| 503 | `PLATFORM_QUOTA_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| 409 | `APPLICATION_EXPIRED` | Yêu cầu đã quá hạn xét duyệt 30 ngày; doanh nghiệp có thể gửi yêu cầu mới. |

### Activity Diagram

![Activity Diagram](diagrams/AssociationMembershipApplicationsController-Approve-287814334303-activity.svg)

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
    N3["AssociationMembershipApplicationsController.Approve"]
    N2 --> N3
    N4["ApproveApplicationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ApprovedBusinessProfile.FindAsync"]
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

![Sequence Diagram](diagrams/AssociationMembershipApplicationsController-Approve-287814334303-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationMembershipApplicationsController | `Approve` |
| ApproveApplicationCommandHandler | `Handle` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationMembershipApplicationsController
    participant P2 as ApproveApplicationCommandHandler
    participant P3 as ApprovedBusinessProfile
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Approve
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/association/tenants/{tenantId}/membership-applications

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `AssociationMembershipApplicationsController`. Luồng được xử lý bởi `ListTenantApplicationsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-applications` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-applications` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-applications` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |
| `INVALID_PAGINATION` |

### Request sample

```http
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-applications?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications` |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN`, `EXPIRED` |
| `search` | query | `string` | Default: `null` | Mã số thuế, hoặc tên doanh nghiệp không phân biệt hoa/thường và dấu |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPage` (ví dụ):
```json
{
  "items": [
    {
      "companyName": null,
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
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MembershipApplicationSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyName` | Trường `CompanyName` của `MembershipPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].applicationId` | Trường `ApplicationId` của `MembershipPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].invitationId` | Trường `InvitationId` của `MembershipPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN`, `EXPIRED` | `"APPROVED"` |
| `items[].submittedByAccountId` | Trường `SubmittedByAccountId` của `MembershipPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].submittedAt` | Trường `SubmittedAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].expiresAt` | Hạn xét duyệt: hết ngày thứ 30 sau khi gửi (giờ Việt Nam); quá hạn mà hiệp hội chưa xét thì trạng thái đọc là `EXPIRED` | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2027-01-12T23:59:59.999+07:00"` |
| `items[].reviewedByAccountId` | Trường `ReviewedByAccountId` của `MembershipPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].reviewedAt` | Trường `ReviewedAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].decisionReason` | Trường `DecisionReason` của `MembershipPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].version` | Trường `Version` của `MembershipPage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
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
| 400 | `INVALID_SEARCH` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_STATUS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/AssociationMembershipApplicationsController-List-4c08071270ef-activity.svg)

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
    N3["AssociationMembershipApplicationsController.List"]
    N2 --> N3
    N4["ListTenantApplicationsQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/AssociationMembershipApplicationsController-List-4c08071270ef-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationMembershipApplicationsController | `List` |
| ListTenantApplicationsQueryHandler | `Handle` |
| MembershipDisplayReaderActions | `NamesAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationMembershipApplicationsController
    participant P2 as ListTenantApplicationsQueryHandler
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

## 3. GET /api/association/tenants/{tenantId}/membership-applications/{applicationId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AssociationMembershipApplicationsController`. Luồng được xử lý bởi `GetTenantApplicationQuery`.

Với hiệp hội, kết quả có thêm `priorMembership` khi doanh nghiệp từng là hội viên rồi rời hội hoặc bị chấm dứt: `ending` (`LEFT`/`TERMINATED`), `endedAt`, `reason`, `joinedAt`, và `suspendedAt`, `suspensionReason` nếu lúc đó đang bị tạm ngưng; lần gia nhập đầu thì `null` (BR79, MSG137).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-applications/{applicationId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-applications/{applicationId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-applications/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}` |
| `applicationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}` |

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
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `application` | Trường `Application` của `MembershipApplicationView` | `MembershipApplication` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.applicationId` | Trường `ApplicationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.invitationId` | Trường `InvitationId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN`, `EXPIRED` | `"APPROVED"` |
| `application.submittedByAccountId` | Trường `SubmittedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.submittedAt` | Trường `SubmittedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.expiresAt` | Hạn xét duyệt: hết ngày thứ 30 sau khi gửi (giờ Việt Nam); quá hạn mà hiệp hội chưa xét thì trạng thái đọc là `EXPIRED` | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2027-01-12T23:59:59.999+07:00"` |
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
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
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
  "status": 400,
  "title": "INVALID_TENANT_ID",
  "code": "INVALID_TENANT_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AssociationMembershipApplicationsController-Get-c7414b1a7a9a-activity.svg)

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
    N3["AssociationMembershipApplicationsController.Get"]
    N2 --> N3
    N4["GetTenantApplicationQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/AssociationMembershipApplicationsController-Get-c7414b1a7a9a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationMembershipApplicationsController | `Get` |
| GetTenantApplicationQueryHandler | `Handle` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationMembershipApplicationsController
    participant P2 as GetTenantApplicationQueryHandler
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

## 4. POST /api/association/tenants/{tenantId}/membership-applications/{applicationId}/reject

Action: `Reject`.

### Overview

Thực hiện thao tác `Reject` của `AssociationMembershipApplicationsController`. Luồng được xử lý bởi `RejectApplicationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}/reject` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-applications/{applicationId}/reject` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-applications/{applicationId}/reject` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-applications/11111111-1111-4111-8111-111111111111/reject HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}/reject` |
| `applicationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{applicationId:guid}/reject` |

Body `input` — `ApplicationRejectionInput`:
```json
{
  "reason": "Ví dụ",
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `ApplicationRejectionInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 2000 ký tự/phần tử | `"Ví dụ"` |
| `version` | Trường `Version` của `ApplicationRejectionInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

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
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `application` | Trường `Application` của `MembershipApplicationView` | `MembershipApplication` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `application.applicationId` | Trường `ApplicationId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.invitationId` | Trường `InvitationId` của `MembershipApplicationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `application.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN`, `EXPIRED` | `"APPROVED"` |
| `application.submittedByAccountId` | Trường `SubmittedByAccountId` của `MembershipApplicationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `application.submittedAt` | Trường `SubmittedAt` của `MembershipApplicationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `application.expiresAt` | Hạn xét duyệt: hết ngày thứ 30 sau khi gửi (giờ Việt Nam); quá hạn mà hiệp hội chưa xét thì trạng thái đọc là `EXPIRED` | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2027-01-12T23:59:59.999+07:00"` |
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
| 400 | `REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| 409 | `APPLICATION_EXPIRED` | Yêu cầu đã quá hạn xét duyệt 30 ngày; doanh nghiệp có thể gửi yêu cầu mới. |

### Activity Diagram

![Activity Diagram](diagrams/AssociationMembershipApplicationsController-Reject-a582bfc24539-activity.svg)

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
    N3["AssociationMembershipApplicationsController.Reject"]
    N2 --> N3
    N4["RejectApplicationCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/AssociationMembershipApplicationsController-Reject-a582bfc24539-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationMembershipApplicationsController | `Reject` |
| RejectApplicationCommandHandler | `Handle` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationMembershipApplicationsController
    participant P2 as RejectApplicationCommandHandler
    participant P3 as MembershipApplicationActions
    participant P4 as ApprovedBusinessProfile
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Reject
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
