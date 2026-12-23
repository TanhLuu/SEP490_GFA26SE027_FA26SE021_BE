# CompanyMembershipIntakeController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `CompanyMembershipIntakeController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/membership-applications` | `Applications` | [Chi tiết](#1-get-apicompaniescompanyidmembership-applications) |
| 2 | `GET` | `/api/companies/{companyId}/association-relationships` | `Relationships` | [Chi tiết](#2-get-apicompaniescompanyidassociation-relationships) |
| 3 | `GET` | `/api/companies/{companyId}/associations/{tenantId}/membership-options` | `Options` | [Chi tiết](#3-get-apicompaniescompanyidassociationstenantidmembership-options) |
| 4 | `POST` | `/api/companies/{companyId}/membership-applications` | `Create` | [Chi tiết](#4-post-apicompaniescompanyidmembership-applications) |

## 1. GET /api/companies/{companyId}/membership-applications

Action: `Applications`.

### Overview

Mục đích: The company's own join applications (all associations), newest first.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/membership-applications` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/membership-applications` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/membership-applications` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/membership-applications?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/membership-applications` |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `SUBMITTED`, `APPROVED`, `REJECTED`, `WITHDRAWN`, `EXPIRED` |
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

![Activity Diagram](diagrams/CompanyMembershipIntakeController-Applications-3faf318b2d88-activity.svg)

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
    N3["CompanyMembershipIntakeController.Applications"]
    N2 --> N3
    N4["ListCompanyApplicationsQueryHandler.HandleCoreAsync"]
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

![Sequence Diagram](diagrams/CompanyMembershipIntakeController-Applications-3faf318b2d88-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyMembershipIntakeController | `Applications` |
| ListCompanyApplicationsQueryHandler | `HandleCoreAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyMembershipIntakeController
    participant P2 as ListCompanyApplicationsQueryHandler
    participant P3 as CompanyStore
    participant P4 as PostgreSQL
    P0->>P1: GET Applications
    P1->>P2: HandleCoreAsync
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/companies/{companyId}/association-relationships

Action: `Relationships`.

### Overview

Đọc/tra cứu thao tác `Relationships` của `CompanyMembershipIntakeController`. Luồng được xử lý bởi `ApplicationRelationshipsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/association-relationships` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/association-relationships` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/association-relationships` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/association-relationships HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/association-relationships` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AssociationRelationship>` (ví dụ):
```json
[
  {
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "membershipId": null,
    "membershipStatus": null,
    "applicationId": null,
    "applicationStatus": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].membershipStatus` | Trường `MembershipStatus` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].applicationId` | Trường `ApplicationId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].applicationStatus` | Trường `ApplicationStatus` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |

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

![Activity Diagram](diagrams/CompanyMembershipIntakeController-Relationships-46faee3dcb96-activity.svg)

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
    N3["CompanyMembershipIntakeController.Relationships"]
    N2 --> N3
    N4["ApplicationRelationshipsQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyMembershipIntakeController-Relationships-46faee3dcb96-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyMembershipIntakeController | `Relationships` |
| ApplicationRelationshipsQueryHandler | `Handle` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyMembershipIntakeController
    participant P2 as ApplicationRelationshipsQueryHandler
    participant P3 as CompanyStore
    participant P4 as PostgreSQL
    P0->>P1: GET Relationships
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/companies/{companyId}/associations/{tenantId}/membership-options

Action: `Options`.

### Overview

Đọc/tra cứu thao tác `Options` của `CompanyMembershipIntakeController`. Luồng được xử lý bởi `GetMembershipOptionsQuery`.

Khuyến mãi mà doanh nghiệp đã dùng (kể cả trước khi rời hội rồi gia nhập lại) không còn được trả trong `promotion` của gói (BR80).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/associations/{tenantId:guid}/membership-options` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/associations/{tenantId}/membership-options` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/associations/{tenantId}/membership-options` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/associations/11111111-1111-4111-8111-111111111111/membership-options HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/associations/{tenantId:guid}/membership-options` |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/associations/{tenantId:guid}/membership-options` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipOptions` (ví dụ). Mỗi gói trả thêm `effectiveAiQuestionsPerMonth`, giống API danh sách/chi tiết gói: số câu thực nhận bằng giá trị nhỏ hơn giữa hạn mức gói hội viên và gói nền tảng; null khi không đọc được Platform.
```json
{
  "packages": [
    {
      "packageId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "price": null,
      "billingCycle": null,
      "currentVersion": 1,
      "currentVersionId": null,
      "aiQuestionsPerMonth": null,
      "connectionRequestsPerMonth": null,
      "meetingRequestsPerMonth": null,
      "maxOpenBusinessNeeds": null,
      "promotion": {
        "promotionId": "11111111-1111-4111-8111-111111111111",
        "name": "Ví dụ",
        "discountType": "PERCENT",
        "discountValue": 1,
        "maxDiscountAmount": null,
        "endsAt": "2026-11-22T09:00:00+07:00",
        "remainingRedemptions": null,
        "newPurchaseDiscount": null,
        "renewalDiscount": null
      },
      "status": "ACTIVE",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "authoritativeFeeStatus": "ACTIVE",
  "tenantValidationStatus": "ACTIVE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packages` | Trường `Packages` của `MembershipOptions` | `array<MembershipPackageView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `packages[].packageId` | Trường `PackageId` của `MembershipOptions` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packages[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packages[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `packages[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `packages[].price` | Trường `Price` của `MembershipOptions` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `packages[].billingCycle` | Trường `BillingCycle` của `MembershipOptions` | `string` | Cho phép null | Xem Validation | `null` |
| `packages[].currentVersion` | Trường `CurrentVersion` của `MembershipOptions` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `packages[].currentVersionId` | Trường `CurrentVersionId` của `MembershipOptions` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `packages[].aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipOptions` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packages[].effectiveAiQuestionsPerMonth` | Số câu AI thực nhận theo hạn mức gói nền tảng; giá trị gói để trống thì dùng hạn mức nền tảng | `integer (int64)` | Null khi không đọc được Platform | Không thay đổi hạn mức đã lưu của gói | `30` |
| `packages[].connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipOptions` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packages[].meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipOptions` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packages[].maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipOptions` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packages[].promotion` | Trường `Promotion` của `MembershipOptions`. Promotion running now on this package (listings only). | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `packages[].promotion.promotionId` | Trường `PromotionId` của `MembershipOptions` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packages[].promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].promotion.discountType` | Trường `DiscountType` của `MembershipOptions` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `packages[].promotion.discountValue` | Trường `DiscountValue` của `MembershipOptions` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `packages[].promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `MembershipOptions` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `packages[].promotion.endsAt` | Trường `EndsAt` của `MembershipOptions` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `packages[].promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `MembershipOptions` | `integer` | Cho phép null | Xem Validation | `null` |
| `packages[].promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `MembershipOptions` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `packages[].promotion.renewalDiscount` | Trường `RenewalDiscount` của `MembershipOptions` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `packages[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `packages[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `packages[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `authoritativeFeeStatus` | Trường `AuthoritativeFeeStatus` của `MembershipOptions` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `tenantValidationStatus` | Trường `TenantValidationStatus` của `MembershipOptions` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |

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
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/CompanyMembershipIntakeController-Options-812e2b02419f-activity.svg)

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
    N3["CompanyMembershipIntakeController.Options"]
    N2 --> N3
    N4["GetMembershipOptionsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipCatalogActions.HydrateAsync"]
    N5 --> N6
    N7["MembershipPromotionActions.CountAsync"]
    N6 --> N7
    N8["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/CompanyMembershipIntakeController-Options-812e2b02419f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyMembershipIntakeController | `Options` |
| GetMembershipOptionsQueryHandler | `Handle` |
| MembershipCatalogActions | `HydrateAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyMembershipIntakeController
    participant P2 as GetMembershipOptionsQueryHandler
    participant P3 as MembershipCatalogActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: GET Options
    P1->>P2: Handle
    P2->>P3: HydrateAsync
    P3->>P4: CountAsync
    P4->>P5: CountAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/companies/{companyId}/membership-applications

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `CompanyMembershipIntakeController`. Luồng được xử lý bởi `CreateApplicationCommand`.

Nếu hiệp hội đang có lời mời còn hạn (`PENDING`) cho doanh nghiệp, lời mời đó chuyển `ACCEPTED` trong cùng transaction và yêu cầu mang `invitationId` của nó, giống như doanh nghiệp bấm chấp nhận lời mời. Lời mời đã hủy, từ chối hoặc hết hạn không được tính. Nếu gửi yêu cầu bị từ chối thì lời mời giữ nguyên.

Yêu cầu được gửi ngay khi tạo (trạng thái `SUBMITTED`, không có bản nháp). Hiệp hội có 30 ngày để xét duyệt: `expiresAt` là hết ngày thứ 30 theo giờ Việt Nam; quá hạn mà chưa được xét thì yêu cầu đọc là `EXPIRED` và doanh nghiệp có thể gửi yêu cầu mới.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/membership-applications` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/membership-applications` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/membership-applications` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/membership-applications HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/membership-applications` |

Body `input` — `ApplicationCreateInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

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
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/CompanyMembershipIntakeController-Create-7131572e32c2-activity.svg)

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
    N3["CompanyMembershipIntakeController.Create"]
    N2 --> N3
    N4["CreateApplicationCommandHandler.Handle"]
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
    N10["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/CompanyMembershipIntakeController-Create-7131572e32c2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyMembershipIntakeController | `Create` |
| CreateApplicationCommandHandler | `Handle` |
| MembershipApplicationActions | `ViewAsync` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyMembershipIntakeController
    participant P2 as CreateApplicationCommandHandler
    participant P3 as MembershipApplicationActions
    participant P4 as ApprovedBusinessProfile
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: FindAsync
    P4->>P5: ListAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>
