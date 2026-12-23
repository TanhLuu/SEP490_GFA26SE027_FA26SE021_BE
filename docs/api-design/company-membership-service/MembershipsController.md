# MembershipsController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `MembershipsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/association/tenants/{tenantId}/memberships/quota-usage` | `QuotaUsage` | [Chi tiết](#1-get-apiassociationtenantstenantidmembershipsquota-usage) |
| 2 | `GET` | `/api/association/tenants/{tenantId}/memberships` | `List` | [Chi tiết](#2-get-apiassociationtenantstenantidmemberships) |
| 3 | `GET` | `/api/association/tenants/{tenantId}/memberships/{membershipId}` | `Get` | [Chi tiết](#3-get-apiassociationtenantstenantidmembershipsmembershipid) |
| 4 | `GET` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/package-history` | `PackageHistory` | [Chi tiết](#4-get-apiassociationtenantstenantidmembershipsmembershipidpackage-history) |
| 5 | `GET` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/profile` | `Profile` | [Chi tiết](#5-get-apiassociationtenantstenantidmembershipsmembershipidprofile) |
| 6 | `GET` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/documents/{documentId}/view` | `ViewDocument` | [Chi tiết](#6-get-apiassociationtenantstenantidmembershipsmembershipiddocumentsdocumentidview) |
| 7 | `GET` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/history` | `History` | [Chi tiết](#7-get-apiassociationtenantstenantidmembershipsmembershipidhistory) |
| 8 | `POST` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/suspend` | `Suspend` | [Chi tiết](#8-post-apiassociationtenantstenantidmembershipsmembershipidsuspend) |
| 9 | `POST` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/restore` | `Restore` | [Chi tiết](#9-post-apiassociationtenantstenantidmembershipsmembershipidrestore) |
| 10 | `POST` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/cancel` | `Cancel` | [Chi tiết](#10-post-apiassociationtenantstenantidmembershipsmembershipidcancel) |
| 11 | `POST` | `/api/association/tenants/{tenantId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel` | `CancelPurchase` | [Chi tiết](#11-post-apiassociationtenantstenantidmembershipsmembershipidpackage-subscriptionssubscriptionidcancel) |

## 1. GET /api/association/tenants/{tenantId}/memberships/quota-usage

Action: `QuotaUsage`.

### Overview

Đọc/tra cứu thao tác `QuotaUsage` của `MembershipsController`. Luồng được xử lý bởi `GetMembershipQuotaUsageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/quota-usage` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/quota-usage` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/quota-usage` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/quota-usage HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/quota-usage` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipQuotaUsage` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "active": 1,
  "reserved": 1,
  "usageValue": 1,
  "limitValue": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `active` | Trường `Active` của `MembershipQuotaUsage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `reserved` | Trường `Reserved` của `MembershipQuotaUsage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `usageValue` | Trường `UsageValue` của `MembershipQuotaUsage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `limitValue` | Trường `LimitValue` của `MembershipQuotaUsage` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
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
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipsController-QuotaUsage-1f2460668e7e-activity.svg)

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
    N3["MembershipsController.QuotaUsage"]
    N2 --> N3
    N4["GetMembershipQuotaUsageQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MembershipsController-QuotaUsage-1f2460668e7e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `QuotaUsage` |
| GetMembershipQuotaUsageQueryHandler | `Handle` |
| CompanyStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as GetMembershipQuotaUsageQueryHandler
    participant P3 as CompanyStore
    participant P4 as PostgreSQL
    P0->>P1: GET QuotaUsage
    P1->>P2: Handle
    P2->>P3: TransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/association/tenants/{tenantId}/memberships

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `MembershipsController`. Luồng được xử lý bởi `ListTenantMembershipsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships` |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `endsBefore` | query | `string (ISO-8601)` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPage` (ví dụ):
```json
{
  "items": [
    {
      "companyName": null,
      "packageName": null,
      "underReverification": false,
      "currentTermStartsAt": null,
      "currentTermEndsAt": null,
      "companySuspended": false,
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
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MembershipSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyName` | Trường `CompanyName` của `MembershipPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].packageName` | Trường `PackageName` của `MembershipPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].underReverification` | Trường `UnderReverification` của `MembershipPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].currentTermStartsAt` | Trường `CurrentTermStartsAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].currentTermEndsAt` | Trường `CurrentTermEndsAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].companySuspended` | Doanh nghiệp đang bị nền tảng đình chỉ | `boolean` | Không nullable theo kiểu | Không kèm lý do | `false` |
| `items[].membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].packageId` | Trường `PackageId` của `MembershipPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].sourceType` | Trường `SourceType` của `MembershipPage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `APPLICATION`, `INVITATION`, `ADMIN_IMPORT` | `"APPLICATION"` |
| `items[].sourceId` | Trường `SourceId` của `MembershipPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `"ACTIVE"` |
| `items[].startsAt` | Trường `StartsAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].endsAt` | Trường `EndsAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].activatedAt` | Trường `ActivatedAt` của `MembershipPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].billingInvoiceId` | Trường `BillingInvoiceId` của `MembershipPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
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

![Activity Diagram](diagrams/MembershipsController-List-6c8720eca369-activity.svg)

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
    N3["MembershipsController.List"]
    N2 --> N3
    N4["ListTenantMembershipsQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/MembershipsController-List-6c8720eca369-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `List` |
| ListTenantMembershipsQueryHandler | `Handle` |
| MembershipDisplayReaderActions | `NamesAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as ListTenantMembershipsQueryHandler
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

## 3. GET /api/association/tenants/{tenantId}/memberships/{membershipId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `MembershipsController`. Luồng được xử lý bởi `GetTenantMembershipQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipSummary` (ví dụ):
```json
{
  "companyName": null,
  "packageName": null,
  "underReverification": false,
  "currentTermStartsAt": null,
  "currentTermEndsAt": null,
  "companySuspended": false,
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `companyName` | Trường `CompanyName` của `MembershipSummary` | `string` | Cho phép null | Xem Validation | `null` |
| `packageName` | Trường `PackageName` của `MembershipSummary` | `string` | Cho phép null | Xem Validation | `null` |
| `underReverification` | Trường `UnderReverification` của `MembershipSummary` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `currentTermStartsAt` | Trường `CurrentTermStartsAt` của `MembershipSummary` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `currentTermEndsAt` | Trường `CurrentTermEndsAt` của `MembershipSummary` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `companySuspended` | Doanh nghiệp đang bị nền tảng đình chỉ | `boolean` | Không nullable theo kiểu | Không kèm lý do | `false` |
| `membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageId` | Trường `PackageId` của `MembershipSummary` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `sourceType` | Trường `SourceType` của `MembershipSummary` | `enum (string)` | Không nullable theo kiểu | Giá trị: `APPLICATION`, `INVITATION`, `ADMIN_IMPORT` | `"APPLICATION"` |
| `sourceId` | Trường `SourceId` của `MembershipSummary` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `"ACTIVE"` |
| `startsAt` | Trường `StartsAt` của `MembershipSummary` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `endsAt` | Trường `EndsAt` của `MembershipSummary` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `activatedAt` | Trường `ActivatedAt` của `MembershipSummary` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `MembershipSummary` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MembershipSummary` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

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
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/MembershipsController-Get-d4ddc899ad80-activity.svg)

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
    N3["MembershipsController.Get"]
    N2 --> N3
    N4["GetTenantMembershipQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/MembershipsController-Get-d4ddc899ad80-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `Get` |
| GetTenantMembershipQueryHandler | `Handle` |
| MembershipDisplayReaderActions | `NamesAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as GetTenantMembershipQueryHandler
    participant P3 as MembershipDisplayReaderActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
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

## 4. GET /api/association/tenants/{tenantId}/memberships/{membershipId}/package-history

Action: `PackageHistory`.

### Overview

Đọc/tra cứu thao tác `PackageHistory` của `MembershipsController`. Luồng được xử lý bởi `MemberPackageHistoryQuery`.

Mỗi kỳ có thêm `replacedAt`: thời điểm kỳ kết thúc sớm (đổi gói, rời hội hoặc bị chấm dứt). Trang chấm dứt hội viên dùng để báo AA phần đã trả sẽ mất (BR79, MSG136).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/package-history` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/package-history` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/package-history` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-history HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/package-history` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/package-history` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<MemberPackageTerm>` (ví dụ):
```json
[
  {
    "packageName": "Ví dụ",
    "status": "PENDING",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "startsAt": null,
    "endsAt": null,
    "billingInvoiceId": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].packageName` | Trường `PackageName` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].startsAt` | Trường `StartsAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].endsAt` | Trường `EndsAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].billingInvoiceId` | Trường `BillingInvoiceId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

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
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/MembershipsController-PackageHistory-5c3f95799b9c-activity.svg)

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
    N3["MembershipsController.PackageHistory"]
    N2 --> N3
    N4["MemberPackageHistoryQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MemberProfileActions.MemberAsync"]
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

![Sequence Diagram](diagrams/MembershipsController-PackageHistory-5c3f95799b9c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `PackageHistory` |
| MemberPackageHistoryQueryHandler | `Handle` |
| MemberProfileActions | `MemberAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as MemberPackageHistoryQueryHandler
    participant P3 as MemberProfileActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET PackageHistory
    P1->>P2: Handle
    P2->>P3: MemberAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/association/tenants/{tenantId}/memberships/{membershipId}/profile

Action: `Profile`.

### Overview

Đọc/tra cứu thao tác `Profile` của `MembershipsController`. Luồng được xử lý bởi `MemberGetQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/profile` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/profile` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/profile` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/profile HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/profile` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/profile` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MemberProfile` (ví dụ):
```json
{
  "company": {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "displayName": "Ví dụ",
    "legalName": "Ví dụ",
    "taxId": "Ví dụ",
    "description": null,
    "logoObjectKey": null,
    "email": null,
    "phone": null,
    "address": null,
    "industries": [
      {
        "industryId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ"
      }
    ],
    "foundedDate": null,
    "verified": false
  },
  "accounts": [
    {
      "displayName": "Ví dụ",
      "email": "user@example.com",
      "phone": null
    }
  ],
  "registration": {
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
| `company` | Trường `Company` của `MemberProfile` | `MemberCompany` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.legalName` | Trường `LegalName` của `MemberProfile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.taxId` | Trường `TaxId` của `MemberProfile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `company.logoObjectKey` | Trường `LogoObjectKey` của `MemberProfile` | `string` | Cho phép null | Xem Validation | `null` |
| `company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `company.phone` | Trường `Phone` của `MemberProfile` | `string` | Cho phép null | Xem Validation | `null` |
| `company.address` | Trường `Address` của `MemberProfile` | `string` | Cho phép null | Xem Validation | `null` |
| `company.industries` | Trường `Industries` của `MemberProfile` | `array<IndustryView>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ"}]` |
| `company.industries[].industryId` | Trường `IndustryId` của `MemberProfile` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.industries[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `company.industries[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.foundedDate` | Trường `FoundedDate` của `MemberProfile` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `company.verified` | Trường `Verified` của `MemberProfile` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `accounts` | Trường `Accounts` của `MemberProfile` | `array<MemberAccount>` | Không nullable theo kiểu | Xem Validation | `[{"displayName":"Ví dụ","email":"user@example.com","phone":null}]` |
| `accounts[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `accounts[].email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `accounts[].phone` | Trường `Phone` của `MemberProfile` | `string` | Cho phép null | Xem Validation | `null` |
| `registration` | Trường `Registration` của `MemberProfile` | `ApprovedBusinessRegistration` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `registration.registrationId` | Trường `RegistrationId` của `MemberProfile` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED` | `"APPROVED"` |
| `registration.reviewedAt` | Trường `ReviewedAt` của `MemberProfile` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registration.documents` | Trường `Documents` của `MemberProfile` | `array<RegistrationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `registration.documents[].documentId` | Trường `DocumentId` của `MemberProfile` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.documents[].documentType` | Trường `DocumentType` của `MemberProfile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `registration.documents[].documentTypeName` | Trường `DocumentTypeName` của `MemberProfile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `registration.documents[].isRequired` | Trường `IsRequired` của `MemberProfile` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `registration.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `registration.documents[].contentType` | Trường `ContentType` của `MemberProfile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `registration.documents[].uploadedAt` | Trường `UploadedAt` của `MemberProfile` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_OWNER_LOOKUP` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `DOCUMENT_TYPE_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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
  "title": "INVALID_OWNER_LOOKUP",
  "code": "INVALID_OWNER_LOOKUP",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipsController-Profile-e4ce4072c0ec-activity.svg)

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
    N3["MembershipsController.Profile"]
    N2 --> N3
    N4["MemberGetQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/MembershipsController-Profile-e4ce4072c0ec-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `Profile` |
| MemberGetQueryHandler | `Handle` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as MemberGetQueryHandler
    participant P3 as ApprovedBusinessProfile
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Profile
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

## 6. GET /api/association/tenants/{tenantId}/memberships/{membershipId}/documents/{documentId}/view

Action: `ViewDocument`.

### Overview

Đọc/tra cứu thao tác `ViewDocument` của `MembershipsController`. Luồng được xử lý bởi `MemberViewDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | File nhị phân; Content-Type và filename từ source |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/documents/{documentId:guid}/view` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/documents/{documentId:guid}/view` |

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
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 415 | `DOCUMENT_PREVIEW_UNSUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipsController-ViewDocument-e0a62ec78678-activity.svg)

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
    N3["MembershipsController.ViewDocument"]
    N2 --> N3
    N4["MemberViewDocumentQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/MembershipsController-ViewDocument-e0a62ec78678-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `ViewDocument` |
| MemberViewDocumentQueryHandler | `Handle` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as MemberViewDocumentQueryHandler
    participant P3 as ApprovedBusinessProfile
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET ViewDocument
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

## 7. GET /api/association/tenants/{tenantId}/memberships/{membershipId}/history

Action: `History`.

### Overview

Đọc/tra cứu thao tác `History` của `MembershipsController`. Luồng được xử lý bởi `GetMembershipHistoryQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/history` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/history` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/history` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/history HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/history` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/history` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<MembershipHistoryView>` (ví dụ):
```json
[
  {
    "historyId": "11111111-1111-4111-8111-111111111111",
    "membershipId": "11111111-1111-4111-8111-111111111111",
    "eventType": "Ví dụ",
    "fromStatus": null,
    "toStatus": null,
    "toPackageId": null,
    "reason": null,
    "changedByAccountId": null,
    "occurredAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].historyId` | Trường `HistoryId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].eventType` | Trường `EventType` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].fromStatus` | Trường `FromStatus` của `IReadOnlyList` | `enum (string)` | Cho phép null | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `null` |
| `[].toStatus` | Trường `ToStatus` của `IReadOnlyList` | `enum (string)` | Cho phép null | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `null` |
| `[].toPackageId` | Trường `ToPackageId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].reason` | Trường `Reason` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].changedByAccountId` | Trường `ChangedByAccountId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].occurredAt` | Trường `OccurredAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/MembershipsController-History-3f0d6c742858-activity.svg)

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
    N3["MembershipsController.History"]
    N2 --> N3
    N4["GetMembershipHistoryQueryHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipLifecycleActions.FindAsync"]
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

![Sequence Diagram](diagrams/MembershipsController-History-3f0d6c742858-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `History` |
| GetMembershipHistoryQueryHandler | `HandleCoreAsync` |
| MembershipLifecycleActions | `FindAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as GetMembershipHistoryQueryHandler
    participant P3 as MembershipLifecycleActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET History
    P1->>P2: HandleCoreAsync
    P2->>P3: FindAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/association/tenants/{tenantId}/memberships/{membershipId}/suspend

Action: `Suspend`.

### Overview

Thực hiện thao tác `Suspend` của `MembershipsController`. Luồng được xử lý bởi `TransitionMembershipCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/suspend` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/suspend` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/suspend` |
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
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/suspend HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/suspend` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/suspend` |

Body `input` — `MembershipActionInput`:
```json
{
  "reason": "Ví dụ",
  "cancelPendingPurchase": false,
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `MembershipActionInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 2000 ký tự/phần tử | `"Ví dụ"` |
| `cancelPendingPurchase` | Trường `CancelPendingPurchase` của `MembershipActionInput`. Termination only: void the member's unpaid package purchases first (Billing refuses once money arrived), then terminate. Without it an open purchase blocks the change with MEMBERSHIP_PAYMENT_IN_PROGRESS. Ignored when suspending. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `version` | Trường `Version` của `MembershipActionInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

### Response sample

Schema `MembershipView` (ví dụ):
```json
{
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageId` | Trường `PackageId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `sourceType` | Trường `SourceType` của `MembershipView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `APPLICATION`, `INVITATION`, `ADMIN_IMPORT` | `"APPLICATION"` |
| `sourceId` | Trường `SourceId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `"ACTIVE"` |
| `startsAt` | Trường `StartsAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `endsAt` | Trường `EndsAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `activatedAt` | Trường `ActivatedAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MembershipView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `CANCELLATION_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_MEMBERSHIP_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `MEMBERSHIP_PAYMENT_IN_PROGRESS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_INVOICE_NOT_READY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_ALREADY_COLLECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_CANCELLATION_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CANCELLATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipsController-Suspend-ee650d194ca7-activity.svg)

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
    N3["MembershipsController.Suspend"]
    N2 --> N3
    N4["TransitionMembershipCommandHandler.CancelPendingPurchasesAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.ProvisionAsync"]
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

![Sequence Diagram](diagrams/MembershipsController-Suspend-ee650d194ca7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `Suspend` |
| TransitionMembershipCommandHandler | `CancelPendingPurchasesAsync` |
| MembershipPackageActions | `ProvisionAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as TransitionMembershipCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Suspend
    P1->>P2: CancelPendingPurchasesAsync
    P2->>P3: ProvisionAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. POST /api/association/tenants/{tenantId}/memberships/{membershipId}/restore

Action: `Restore`.

### Overview

Thực hiện thao tác `Restore` của `MembershipsController`. Luồng được xử lý bởi `MembershipRestoreCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/restore` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/restore` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/restore` |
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
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/restore HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/restore` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/restore` |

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

Schema `MembershipView` (ví dụ):
```json
{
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageId` | Trường `PackageId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `sourceType` | Trường `SourceType` của `MembershipView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `APPLICATION`, `INVITATION`, `ADMIN_IMPORT` | `"APPLICATION"` |
| `sourceId` | Trường `SourceId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `"ACTIVE"` |
| `startsAt` | Trường `StartsAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `endsAt` | Trường `EndsAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `activatedAt` | Trường `ActivatedAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MembershipView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_MEMBERSHIP_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `MEMBERSHIP_PAYMENT_IN_PROGRESS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_QUOTA_EXCEEDED` | Vượt giới hạn cho phép của thao tác. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAID_MEMBERSHIP_TERM_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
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
| 503 | `PLATFORM_QUOTA_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipsController-Restore-507a64b5fa63-activity.svg)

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
    N3["MembershipsController.Restore"]
    N2 --> N3
    N4["MembershipRestoreCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BillingInvoiceStatusHandlerActions.ActivateAsync"]
    N5 --> N6
    N7["MembershipPackageTransitions.ApplyNowAsync"]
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

![Sequence Diagram](diagrams/MembershipsController-Restore-507a64b5fa63-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `Restore` |
| MembershipRestoreCommandHandler | `HandleCoreAsync` |
| BillingInvoiceStatusHandlerActions | `ActivateAsync` |
| MembershipPackageTransitions | `ApplyNowAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as MembershipRestoreCommandHandler
    participant P3 as BillingInvoiceStatusHandlerActions
    participant P4 as MembershipPackageTransitions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Restore
    P1->>P2: HandleCoreAsync
    P2->>P3: ActivateAsync
    P3->>P4: ApplyNowAsync
    P4->>P5: ListAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. POST /api/association/tenants/{tenantId}/memberships/{membershipId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `MembershipsController`. Luồng được xử lý bởi `TransitionMembershipCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/cancel` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/cancel` |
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
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/cancel` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/cancel` |

Body `input` — `MembershipActionInput`:
```json
{
  "reason": "Ví dụ",
  "cancelPendingPurchase": false,
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `MembershipActionInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 2000 ký tự/phần tử | `"Ví dụ"` |
| `cancelPendingPurchase` | Trường `CancelPendingPurchase` của `MembershipActionInput`. Termination only: void the member's unpaid package purchases first (Billing refuses once money arrived), then terminate. Without it an open purchase blocks the change with MEMBERSHIP_PAYMENT_IN_PROGRESS. Ignored when suspending. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `version` | Trường `Version` của `MembershipActionInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

### Response sample

Schema `MembershipView` (ví dụ):
```json
{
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageId` | Trường `PackageId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `sourceType` | Trường `SourceType` của `MembershipView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `APPLICATION`, `INVITATION`, `ADMIN_IMPORT` | `"APPLICATION"` |
| `sourceId` | Trường `SourceId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `"ACTIVE"` |
| `startsAt` | Trường `StartsAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `endsAt` | Trường `EndsAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `activatedAt` | Trường `ActivatedAt` của `MembershipView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `MembershipView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MembershipView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `CANCELLATION_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_MEMBERSHIP_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `MEMBERSHIP_PAYMENT_IN_PROGRESS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_INVOICE_NOT_READY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_ALREADY_COLLECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_CANCELLATION_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CANCELLATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipsController-Cancel-00725e83863c-activity.svg)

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
    N3["MembershipsController.Cancel"]
    N2 --> N3
    N4["TransitionMembershipCommandHandler.CancelPendingPurchasesAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.ProvisionAsync"]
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

![Sequence Diagram](diagrams/MembershipsController-Cancel-00725e83863c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `Cancel` |
| TransitionMembershipCommandHandler | `CancelPendingPurchasesAsync` |
| MembershipPackageActions | `ProvisionAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as TransitionMembershipCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: CancelPendingPurchasesAsync
    P2->>P3: ProvisionAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 11. POST /api/association/tenants/{tenantId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel

Action: `CancelPurchase`.

### Overview

Thực hiện thao tác `CancelPurchase` của `MembershipsController`. Luồng được xử lý bởi `PackageAssociationCancelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel` |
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
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PackageSubscriptionView` (ví dụ):
```json
{
  "subscription": {
    "subscriptionId": "11111111-1111-4111-8111-111111111111",
    "membershipId": "11111111-1111-4111-8111-111111111111",
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "clientRequestId": "11111111-1111-4111-8111-111111111111",
    "billingInvoiceId": null,
    "status": "PENDING",
    "dueAt": "2026-11-22T09:00:00+07:00",
    "startsAt": null,
    "endsAt": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "operation": "PURCHASE",
    "replacedAt": null,
    "purchaseKind": null,
    "promotionId": null,
    "promotionName": null,
    "discountAmount": 100000
  },
  "packageVersion": {
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "version": 1,
    "name": "Ví dụ",
    "description": null,
    "aiQuestionsPerMonth": null,
    "connectionRequestsPerMonth": null,
    "meetingRequestsPerMonth": null,
    "maxOpenBusinessNeeds": null,
    "price": 100000,
    "billingCycle": "Ví dụ",
    "createdAt": "2026-11-22T09:00:00+07:00"
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscription` | Trường `Subscription` của `PackageSubscriptionView` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.packageVersionId` | Trường `PackageVersionId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PackageSubscriptionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `subscription.dueAt` | Trường `DueAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.startsAt` | Trường `StartsAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.endsAt` | Trường `EndsAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.operation` | Trường `Operation` của `PackageSubscriptionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `subscription.replacedAt` | Trường `ReplacedAt` của `PackageSubscriptionView`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.purchaseKind` | Trường `PurchaseKind` của `PackageSubscriptionView`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `subscription.promotionId` | Trường `PromotionId` của `PackageSubscriptionView`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.promotionName` | Trường `PromotionName` của `PackageSubscriptionView` | `string` | Cho phép null | Xem Validation | `null` |
| `subscription.discountAmount` | Trường `DiscountAmount` của `PackageSubscriptionView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `packageVersion` | Trường `PackageVersion` của `PackageSubscriptionView` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `packageVersion.packageVersionId` | Trường `PackageVersionId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageVersion.packageId` | Trường `PackageId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageVersion.version` | Trường `Version` của `PackageSubscriptionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.price` | Trường `Price` của `PackageSubscriptionView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `packageVersion.billingCycle` | Trường `BillingCycle` của `PackageSubscriptionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `CANCELLATION_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_INVOICE_NOT_READY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_ALREADY_COLLECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_CANCELLATION_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CANCELLATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipsController-CancelPurchase-8d87e5da9a59-activity.svg)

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
    N3["MembershipsController.CancelPurchase"]
    N2 --> N3
    N4["PackageAssociationCancelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.ProvisionAsync"]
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

![Sequence Diagram](diagrams/MembershipsController-CancelPurchase-8d87e5da9a59-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipsController | `CancelPurchase` |
| PackageAssociationCancelCommandHandler | `Handle` |
| MembershipPackageActions | `ProvisionAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipsController
    participant P2 as PackageAssociationCancelCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST CancelPurchase
    P1->>P2: Handle
    P2->>P3: ProvisionAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
