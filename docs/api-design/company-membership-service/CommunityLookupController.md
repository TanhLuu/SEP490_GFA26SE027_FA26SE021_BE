# CommunityLookupController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `CommunityLookupController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/community/tenants/{tenantId}/companies/{companyId}/membership-context` | `Context` | [Chi tiết](#1-get-apiinternalcommunitytenantstenantidcompaniescompanyidmembership-context) |
| 2 | `POST` | `/api/internal/community/tenants/{tenantId}/participant-names` | `ParticipantNames` | [Chi tiết](#2-post-apiinternalcommunitytenantstenantidparticipant-names) |
| 3 | `GET` | `/api/internal/community/tenants/{tenantId}/member-owner-accounts` | `MemberOwners` | [Chi tiết](#3-get-apiinternalcommunitytenantstenantidmember-owner-accounts) |

## 1. GET /api/internal/community/tenants/{tenantId}/companies/{companyId}/membership-context

Action: `Context`.

### Overview

Đọc/tra cứu thao tác `Context` của `CommunityLookupController`. Luồng được xử lý bởi `GetCommunityMembershipQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/community/tenants/{tenantId:guid}/companies/{companyId:guid}/membership-context` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/community/tenants/{tenantId}/companies/{companyId}/membership-context` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CommunityLookup` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 32768 bytes.

### Request sample

```http
GET /api/internal/community/tenants/11111111-1111-4111-8111-111111111111/companies/11111111-1111-4111-8111-111111111111/membership-context HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/community/tenants/{tenantId:guid}/companies/{companyId:guid}/membership-context` |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/community/tenants/{tenantId:guid}/companies/{companyId:guid}/membership-context` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipContext` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "companyUsable": false,
  "membershipId": null,
  "activeMembership": false,
  "membershipPackageIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyUsable` | Trường `CompanyUsable` của `MembershipContext` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `activeMembership` | Trường `ActiveMembership` của `MembershipContext` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `membershipPackageIds` | Trường `MembershipPackageIds` của `MembershipContext` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/CommunityLookupController-Context-776457217b62-activity.svg)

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
    N3["CommunityLookupController.Context"]
    N2 --> N3
    N4["GetCommunityMembershipQueryHandler.Handle"]
    N3 --> N4
    N5["CommunityLookupStore.ContextAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/CommunityLookupController-Context-776457217b62-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CommunityLookupController | `Context` |
| GetCommunityMembershipQueryHandler | `Handle` |
| CommunityLookupStore | `ContextAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CommunityLookupController
    participant P2 as GetCommunityMembershipQueryHandler
    participant P3 as CommunityLookupStore
    participant P4 as PostgreSQL
    P0->>P1: GET Context
    P1->>P2: Handle
    P2->>P3: ContextAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/internal/community/tenants/{tenantId}/participant-names

Action: `ParticipantNames`.

### Overview

Thực hiện thao tác `ParticipantNames` của `CommunityLookupController`. Luồng được xử lý bởi `CommunityParticipantNamesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/community/tenants/{tenantId:guid}/participant-names` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/community/tenants/{tenantId}/participant-names` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CommunityLookup` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 32768 bytes.

### Request sample

```http
POST /api/internal/community/tenants/11111111-1111-4111-8111-111111111111/participant-names HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/community/tenants/{tenantId:guid}/participant-names` |

Body `request` — `ParticipantDirectoryRequest`:
```json
{
  "membershipIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "companyIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `membershipIds` | Trường `MembershipIds` của `ParticipantDirectoryRequest` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `companyIds` | Trường `CompanyIds` của `ParticipantDirectoryRequest` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

Schema `array<ParticipantName>` (ví dụ):
```json
[
  {
    "membershipId": null,
    "companyId": "11111111-1111-4111-8111-111111111111",
    "companyName": "Ví dụ",
    "accountId": null,
    "accountName": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].companyName` | Trường `CompanyName` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].accountId` | ID tài khoản | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].accountName` | Trường `AccountName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMMUNITY_DIRECTORY_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_OWNER_LOOKUP` | Thông tin yêu cầu không hợp lệ. |
| 503 | `IAM_COMPANY_TRUST_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_DESTINATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_COMMUNITY_DIRECTORY_REQUEST",
  "code": "INVALID_COMMUNITY_DIRECTORY_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CommunityLookupController-ParticipantNames-b9e102800032-activity.svg)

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
    N3["CommunityLookupController.ParticipantNames"]
    N2 --> N3
    N4["CommunityParticipantNamesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CommunityParticipantStore.ReadAsync"]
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

![Sequence Diagram](diagrams/CommunityLookupController-ParticipantNames-b9e102800032-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CommunityLookupController | `ParticipantNames` |
| CommunityParticipantNamesQueryHandler | `Handle` |
| CommunityParticipantStore | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CommunityLookupController
    participant P2 as CommunityParticipantNamesQueryHandler
    participant P3 as CommunityParticipantStore
    participant P4 as PostgreSQL
    P0->>P1: POST ParticipantNames
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/internal/community/tenants/{tenantId}/member-owner-accounts

Action: `MemberOwners`.

### Overview

Mục đích: tài khoản Business Owner của các doanh nghiệp hội viên ACTIVE, 100 doanh nghiệp mỗi trang, sắp theo `companyId`. Trang sau gửi `after` = `nextAfter` của trang trước (phân trang theo id cuối) nên doanh nghiệp vào/ra giữa chừng không làm lệch trang; không có `after` thì đọc theo vị trí `page` (tương thích tin nhắn cũ).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/community/tenants/{tenantId:guid}/member-owner-accounts` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/community/tenants/{tenantId}/member-owner-accounts` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CommunityLookup` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 32768 bytes.

### Request sample

```http
GET /api/internal/community/tenants/11111111-1111-4111-8111-111111111111/member-owner-accounts?page=1 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/community/tenants/{tenantId:guid}/member-owner-accounts` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `packageIds` | query | `array<string (GUID)>` | Default: `null` | Xem Validation |
| `expiringWithinDays` | query | `integer` | Default: `null` | Xem Validation |
| `after` | query | `string (GUID)` | Default: `null` | `nextAfter` của trang trước; khác GUID rỗng |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MemberOwnerAccounts` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "accountIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "page": 1,
  "hasMore": false,
  "companyIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "owners": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "accountId": "11111111-1111-4111-8111-111111111111"
    }
  ],
  "nextAfter": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `accountIds` | Trường `AccountIds` của `MemberOwnerAccounts` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `hasMore` | Trường `HasMore` của `MemberOwnerAccounts` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `companyIds` | Trường `CompanyIds` của `MemberOwnerAccounts` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `owners` | Trường `Owners` của `MemberOwnerAccounts` | `array<MemberOwner>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `owners[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `owners[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `nextAfter` | Doanh nghiệp cuối của trang này, dùng làm `after` cho trang sau; `null` khi `hasMore = false` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMMUNITY_CRITERIA` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | `page` ngoài 1–10000 hoặc `after` là GUID rỗng. |
| 400 | `INVALID_COMMUNITY_CRITERIA` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_COMMUNITY_TARGETS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_OWNER_LOOKUP` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 503 | `IAM_COMPANY_TRUST_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_DESTINATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_COMMUNITY_CRITERIA",
  "code": "INVALID_COMMUNITY_CRITERIA",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CommunityLookupController-MemberOwners-b94e6a3bd8c2-activity.svg)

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
    N3["CommunityLookupController.MemberOwners"]
    N2 --> N3
    N4["GetMemberOwnerAccountsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CommunityLookupStore.ActiveMemberCompaniesAsync"]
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

![Sequence Diagram](diagrams/CommunityLookupController-MemberOwners-b94e6a3bd8c2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CommunityLookupController | `MemberOwners` |
| GetMemberOwnerAccountsQueryHandler | `Handle` |
| CommunityLookupStore | `ActiveMemberCompaniesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CommunityLookupController
    participant P2 as GetMemberOwnerAccountsQueryHandler
    participant P3 as CommunityLookupStore
    participant P4 as PostgreSQL
    P0->>P1: GET MemberOwners
    P1->>P2: Handle
    P2->>P3: ActiveMemberCompaniesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
