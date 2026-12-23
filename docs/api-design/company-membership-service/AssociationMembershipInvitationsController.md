# AssociationMembershipInvitationsController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `AssociationMembershipInvitationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/association/tenants/{tenantId}/membership-invitations` | `Create` | [Chi tiết](#1-post-apiassociationtenantstenantidmembership-invitations) |
| 2 | `GET` | `/api/association/tenants/{tenantId}/membership-invitations` | `List` | [Chi tiết](#2-get-apiassociationtenantstenantidmembership-invitations) |
| 3 | `POST` | `/api/association/tenants/{tenantId}/membership-invitations/{invitationId}/cancel` | `Cancel` | [Chi tiết](#3-post-apiassociationtenantstenantidmembership-invitationsinvitationidcancel) |

## 1. POST /api/association/tenants/{tenantId}/membership-invitations

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `AssociationMembershipInvitationsController`. Luồng được xử lý bởi `CreateInvitationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-invitations` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-invitations` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-invitations` |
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

### Request sample

```http
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-invitations HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-invitations` |

Body `input` — `InvitationCreateInput`:
```json
{
  "clientRequestId": null,
  "companyId": "11111111-1111-4111-8111-111111111111",
  "expiresAt": "2027-01-11T16:59:59Z"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `expiresAt` | Trường `ExpiresAt` của `InvitationCreateInput` | `string (ISO-8601)` | Tùy chọn | Từ ngày mai đến tối đa cuối ngày thứ 30 (giờ Việt Nam); bỏ trống = mốc tối đa này; vượt trả `INVITATION_EXPIRY_TOO_LONG` (400) | `"2027-01-11T16:59:59Z"` |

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
| 400 | `INVALID_CLIENT_REQUEST_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_INVITATION_NOTICE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_INVITATION_NOTICE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_INVITATION_EXPIRY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVITATION_EXPIRY_TOO_LONG` | Hạn phản hồi quá 30 ngày (sau cuối ngày thứ 30, giờ Việt Nam). |
| 400 | `INVALID_OWNER_LOOKUP` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEMBERSHIP_ALREADY_EXISTS` | Doanh nghiệp đang là hội viên của hiệp hội (kể cả hội viên đã hết hạn gói). |
| 409 | `MEMBERSHIP_APPLICATION_ALREADY_EXISTS` | Doanh nghiệp đã gửi hồ sơ gia nhập và đang chờ duyệt. |
| 409 | `INVITATION_ALREADY_PENDING` | Doanh nghiệp đang có lời mời chưa phản hồi của hiệp hội. |
| 409 | `BUSINESS_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVITATION_REQUEST_ID_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BUSINESS_OWNER_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_COMPANY_TRUST_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_DESTINATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_EMAIL_DELIVERY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEMBERSHIP_EMAIL_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEMBERSHIP_EMAIL_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEMBERSHIP_EMAIL_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NOTIFICATION_BROKER_INVALID_MESSAGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NOTIFICATION_BROKER_INVALID_MESSAGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NOTIFICATION_BROKER_TENANT_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| Theo middleware | `NotificationBrokerUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_CLIENT_REQUEST_ID",
  "code": "INVALID_CLIENT_REQUEST_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AssociationMembershipInvitationsController-Create-59b4883ec10d-activity.svg)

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
    N3["AssociationMembershipInvitationsController.Create"]
    N2 --> N3
    N4["CreateInvitationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipInvitationActions.CompanyAsync"]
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

![Sequence Diagram](diagrams/AssociationMembershipInvitationsController-Create-59b4883ec10d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationMembershipInvitationsController | `Create` |
| CreateInvitationCommandHandler | `Handle` |
| MembershipInvitationActions | `CompanyAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationMembershipInvitationsController
    participant P2 as CreateInvitationCommandHandler
    participant P3 as MembershipInvitationActions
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

## 2. GET /api/association/tenants/{tenantId}/membership-invitations

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `AssociationMembershipInvitationsController`. Luồng được xử lý bởi `ListTenantInvitationsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-invitations` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-invitations` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-invitations` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-invitations?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-invitations` |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `PENDING`, `ACCEPTED`, `DECLINED`, `CANCELLED`, `EXPIRED` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `search` | query | `string` | Default: `null` | Tên doanh nghiệp, không phân biệt hoa/thường và dấu; tối đa 255 ký tự (`400 INVALID_SEARCH`) |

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

![Activity Diagram](diagrams/AssociationMembershipInvitationsController-List-bfef1f84ba64-activity.svg)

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
    N3["AssociationMembershipInvitationsController.List"]
    N2 --> N3
    N4["ListTenantInvitationsQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/AssociationMembershipInvitationsController-List-bfef1f84ba64-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationMembershipInvitationsController | `List` |
| ListTenantInvitationsQueryHandler | `Handle` |
| MembershipDisplayReaderActions | `NamesAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationMembershipInvitationsController
    participant P2 as ListTenantInvitationsQueryHandler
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

## 3. POST /api/association/tenants/{tenantId}/membership-invitations/{invitationId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `AssociationMembershipInvitationsController`. Luồng được xử lý bởi `CancelInvitationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-invitations/{invitationId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-invitations/{invitationId}/cancel` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-invitations/{invitationId}/cancel` |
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

### Request sample

```http
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-invitations/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-invitations/{invitationId:guid}/cancel` |
| `invitationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-invitations/{invitationId:guid}/cancel` |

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
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `INVITATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_INVITATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVITATION_EXPIRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/AssociationMembershipInvitationsController-Cancel-a89251bf4da2-activity.svg)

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
    N3["AssociationMembershipInvitationsController.Cancel"]
    N2 --> N3
    N4["CancelInvitationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipInvitationActions.NormalizeExpiredAsync"]
    N5 --> N6
    N7["CompanyStore.SaveAsync"]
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

![Sequence Diagram](diagrams/AssociationMembershipInvitationsController-Cancel-a89251bf4da2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationMembershipInvitationsController | `Cancel` |
| CancelInvitationCommandHandler | `Handle` |
| MembershipInvitationActions | `NormalizeExpiredAsync` |
| CompanyStore | `SaveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationMembershipInvitationsController
    participant P2 as CancelInvitationCommandHandler
    participant P3 as MembershipInvitationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: Handle
    P2->>P3: NormalizeExpiredAsync
    P3->>P4: SaveAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
