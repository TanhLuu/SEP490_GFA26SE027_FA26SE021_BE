# StaffAccountsController

IAM — tài khoản và phân quyền.
Nhóm API `StaffAccountsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/staff-accounts` | `Create` | [Chi tiết](#1-post-apistaff-accounts) |
| 2 | `GET` | `/api/staff-accounts` | `List` | [Chi tiết](#2-get-apistaff-accounts) |
| 3 | `POST` | `/api/staff-accounts/{accountId}/reinstate` | `Reinstate` | [Chi tiết](#3-post-apistaff-accountsaccountidreinstate) |
| 4 | `GET` | `/api/staff-accounts/{accountId}` | `Get` | [Chi tiết](#4-get-apistaff-accountsaccountid) |
| 5 | `POST` | `/api/staff-accounts/{accountId}/temporary-password` | `Reissue` | [Chi tiết](#5-post-apistaff-accountsaccountidtemporary-password) |
| 6 | `PUT` | `/api/staff-accounts/{accountId}/role` | `ChangeRole` | [Chi tiết](#6-put-apistaff-accountsaccountidrole) |
| 7 | `PUT` | `/api/staff-accounts/{accountId}/email` | `UpdateEmail` | [Chi tiết](#7-put-apistaff-accountsaccountidemail) |
| 8 | `POST` | `/api/staff-accounts/{accountId}/mfa/reset` | `ResetMfa` | [Chi tiết](#8-post-apistaff-accountsaccountidmfareset) |

## 1. POST /api/staff-accounts

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `StaffAccountsController`. Luồng được xử lý bởi `CreateStaffAccountCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/staff-accounts` |
| URL service (Compose Development) | `http://localhost:5101/api/staff-accounts` |
| URL Gateway | `http://localhost:5001/iam/api/staff-accounts` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/staff-accounts HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `CreateStaffAccountRequest`:
```json
{
  "email": "user@example.com",
  "displayName": "Ví dụ",
  "phone": null,
  "roleId": "11111111-1111-4111-8111-111111111111",
  "targetScopeType": "PLATFORM",
  "targetScopeId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `phone` | Trường `Phone` của `CreateStaffAccountRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `roleId` | Trường `RoleId` của `CreateStaffAccountRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `targetScopeType` | Trường `TargetScopeType` của `CreateStaffAccountRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `targetScopeId` | Trường `TargetScopeId` của `CreateStaffAccountRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `StaffAccountResult` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "assignmentId": "11111111-1111-4111-8111-111111111111",
  "emailSent": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `assignmentId` | Trường `AssignmentId` của `StaffAccountResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `emailSent` | Trường `EmailSent` của `StaffAccountResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_DATES` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DISPLAY_NAME` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_EMAIL` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PHONE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PASSWORD_REQUIRES_DIGIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_LOWERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_NON_ALPHANUMERIC` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_UPPERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_LONG` | Mật khẩu mới dài hơn 16 ký tự (quy tắc 8–16 ký tự). |
| 400 | `PASSWORD_TOO_SHORT` | Mật khẩu mới ngắn hơn 8 ký tự (quy tắc 8–16 ký tự). |
| 400 | `STAFF_ROLE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `STAFF_ROLE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PERMISSION_NOT_ASSIGNABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `STAFF_ROLE_EMPTY` | Vai trò chưa có quyền. Hãy thêm quyền hoặc chọn vai trò khác. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_ASSIGNMENT_DATES",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/StaffAccountsController-Create-4810f603eb19-activity.svg)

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
    N3["StaffAccountsController.Create"]
    N2 --> N3
    N4["CreateStaffAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["StaffDelegationValidator.RequireAsync"]
    N5 --> N6
    N7["ScopedAuthorizationService.EvaluateAsync"]
    N6 --> N7
    N8["AuthorizationStore.SubjectAsync"]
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

![Sequence Diagram](diagrams/StaffAccountsController-Create-4810f603eb19-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| StaffAccountsController | `Create` |
| CreateStaffAccountCommandHandler | `Handle` |
| StaffDelegationValidator | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as StaffAccountsController
    participant P2 as CreateStaffAccountCommandHandler
    participant P3 as StaffDelegationValidator
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: RequireAsync
    P3->>P4: EvaluateAsync
    P4->>P5: SubjectAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 2. GET /api/staff-accounts

Action: `List`.

### Overview

Mục đích: mỗi nhân sự một dòng (vai trò mới nhất trong hiệp hội), người đang giữ vai trò đứng trước. `search` tìm theo tên hoặc email; `roleId` lọc theo vai trò mới nhất đó.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/staff-accounts` |
| URL service (Compose Development) | `http://localhost:5101/api/staff-accounts` |
| URL Gateway | `http://localhost:5001/iam/api/staff-accounts` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/staff-accounts?targetScopeType=PLATFORM&targetScopeId=11111111-1111-4111-8111-111111111111&page=1&pageSize=20 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `targetScopeType` | query | `enum (string)` | Theo kiểu dữ liệu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` |
| `targetScopeId` | query | `string (GUID)` | Theo kiểu dữ liệu | Xem Validation |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `ACTIVE`, `REVOKED`, `EXPIRED` |
| `roleId` | query | `string (GUID)` | Default: `null` | Vai trò mới nhất của nhân sự |
| `search` | query | `string` | Default: `null` | Tối đa 320 ký tự; chứa trong tên hoặc email, không phân biệt hoa thường |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `Page` (ví dụ):
```json
{
  "items": [
    {
      "assignmentId": "11111111-1111-4111-8111-111111111111",
      "accountId": "11111111-1111-4111-8111-111111111111",
      "roleId": "11111111-1111-4111-8111-111111111111",
      "targetScopeType": "PLATFORM",
      "targetScopeId": null,
      "status": "ACTIVE",
      "effectiveFrom": "2026-11-22T09:00:00+07:00",
      "expiresAt": null,
      "revokedAt": null,
      "revokedByAccountId": null,
      "revokeReason": null,
      "grantSourceType": "Ví dụ",
      "version": 1,
      "accountName": null,
      "roleName": null,
      "revokedByAccountName": null
    }
  ],
  "pageNumber": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AssignmentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].assignmentId` | Trường `AssignmentId` của `Page` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].roleId` | Trường `RoleId` của `Page` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].targetScopeType` | Trường `TargetScopeType` của `Page` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `items[].targetScopeId` | Trường `TargetScopeId` của `Page` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].effectiveFrom` | Trường `EffectiveFrom` của `Page` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].expiresAt` | Trường `ExpiresAt` của `Page` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].revokedAt` | Trường `RevokedAt` của `Page` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].revokedByAccountId` | Trường `RevokedByAccountId` của `Page` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].revokeReason` | Trường `RevokeReason` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].grantSourceType` | Trường `GrantSourceType` của `Page` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].version` | Trường `Version` của `Page` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].accountName` | Trường `AccountName` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].roleName` | Trường `RoleName` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].revokedByAccountName` | Trường `RevokedByAccountName` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].accountEmail` | Email đăng nhập của nhân sự | `string` | Cho phép null | Xem Validation | `null` |
| `items[].roleType` | `SYSTEM` (Quản trị hiệp hội) hoặc `CUSTOM` (vai trò nhân sự) | `string` | Cho phép null | Xem Validation | `null` |
| `pageNumber` | Trường `PageNumber` của `Page` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `Page` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ACCOUNT_FILTER` | `search` dài quá 320 ký tự. |
| 400 | `INVALID_ASSIGNMENT_STATUS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_ASSIGNMENT_SCOPE",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/StaffAccountsController-List-38e66a403af9-activity.svg)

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
    N3["StaffAccountsController.List"]
    N2 --> N3
    N4["ListStaffAccountsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["StaffActions.RequireReadAsync"]
    N5 --> N6
    N7["ScopedAuthorizationService.EvaluateAsync"]
    N6 --> N7
    N8["AuthorizationStore.SubjectAsync"]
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

![Sequence Diagram](diagrams/StaffAccountsController-List-38e66a403af9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| StaffAccountsController | `List` |
| ListStaffAccountsQueryHandler | `Handle` |
| StaffActions | `RequireReadAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as StaffAccountsController
    participant P2 as ListStaffAccountsQueryHandler
    participant P3 as StaffActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: RequireReadAsync
    P3->>P4: EvaluateAsync
    P4->>P5: SubjectAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/staff-accounts/{accountId}/reinstate

Action: `Reinstate`.

### Overview

Thực hiện thao tác `Reinstate` của `StaffAccountsController`. Luồng được xử lý bởi `ReinstateStaffCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/staff-accounts/{accountId:guid}/reinstate` |
| URL service (Compose Development) | `http://localhost:5101/api/staff-accounts/{accountId}/reinstate` |
| URL Gateway | `http://localhost:5001/iam/api/staff-accounts/{accountId}/reinstate` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/staff-accounts/11111111-1111-4111-8111-111111111111/reinstate HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `accountId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/staff-accounts/{accountId:guid}/reinstate` |

Body `request` — `ReinstateStaffRequest`:
```json
{
  "roleId": "11111111-1111-4111-8111-111111111111",
  "targetScopeType": "PLATFORM",
  "targetScopeId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `roleId` | Trường `RoleId` của `ReinstateStaffRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `targetScopeType` | Trường `TargetScopeType` của `ReinstateStaffRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `targetScopeId` | Trường `TargetScopeId` của `ReinstateStaffRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `AssignmentView` (ví dụ):
```json
{
  "assignmentId": "11111111-1111-4111-8111-111111111111",
  "accountId": "11111111-1111-4111-8111-111111111111",
  "roleId": "11111111-1111-4111-8111-111111111111",
  "targetScopeType": "PLATFORM",
  "targetScopeId": null,
  "status": "ACTIVE",
  "effectiveFrom": "2026-11-22T09:00:00+07:00",
  "expiresAt": null,
  "revokedAt": null,
  "revokedByAccountId": null,
  "revokeReason": null,
  "grantSourceType": "Ví dụ",
  "version": 1,
  "accountName": null,
  "roleName": null,
  "revokedByAccountName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `assignmentId` | Trường `AssignmentId` của `AssignmentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `roleId` | Trường `RoleId` của `AssignmentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `targetScopeType` | Trường `TargetScopeType` của `AssignmentView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `targetScopeId` | Trường `TargetScopeId` của `AssignmentView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `effectiveFrom` | Trường `EffectiveFrom` của `AssignmentView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `expiresAt` | Trường `ExpiresAt` của `AssignmentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `revokedAt` | Trường `RevokedAt` của `AssignmentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `revokedByAccountId` | Trường `RevokedByAccountId` của `AssignmentView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `revokeReason` | Trường `RevokeReason` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |
| `grantSourceType` | Trường `GrantSourceType` của `AssignmentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `version` | Trường `Version` của `AssignmentView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `accountName` | Trường `AccountName` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |
| `roleName` | Trường `RoleName` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |
| `revokedByAccountName` | Trường `RevokedByAccountName` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_ASSIGNMENT_DATES` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `STAFF_ROLE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `STAFF_ROLE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PERMISSION_NOT_ASSIGNABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `STAFF_ROLE_EMPTY` | Vai trò chưa có quyền. Hãy thêm quyền hoặc chọn vai trò khác. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ROLE_ALREADY_ASSIGNED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "ACCOUNT_NOT_ELIGIBLE",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/StaffAccountsController-Reinstate-7391eb1aea79-activity.svg)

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
    N3["StaffAccountsController.Reinstate"]
    N2 --> N3
    N4["ReinstateStaffCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["StaffDelegationValidator.RequireAsync"]
    N5 --> N6
    N7["ScopedAuthorizationService.EvaluateAsync"]
    N6 --> N7
    N8["AuthorizationStore.SubjectAsync"]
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

![Sequence Diagram](diagrams/StaffAccountsController-Reinstate-7391eb1aea79-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| StaffAccountsController | `Reinstate` |
| ReinstateStaffCommandHandler | `Handle` |
| StaffDelegationValidator | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as StaffAccountsController
    participant P2 as ReinstateStaffCommandHandler
    participant P3 as StaffDelegationValidator
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Reinstate
    P1->>P2: Handle
    P2->>P3: RequireAsync
    P3->>P4: EvaluateAsync
    P4->>P5: SubjectAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/staff-accounts/{accountId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `StaffAccountsController`. Luồng được xử lý bởi `GetStaffAccountQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/staff-accounts/{accountId:guid}` |
| URL service (Compose Development) | `http://localhost:5101/api/staff-accounts/{accountId}` |
| URL Gateway | `http://localhost:5001/iam/api/staff-accounts/{accountId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/staff-accounts/11111111-1111-4111-8111-111111111111?targetScopeType=PLATFORM&targetScopeId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `accountId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/staff-accounts/{accountId:guid}` |
| `targetScopeType` | query | `enum (string)` | Theo kiểu dữ liệu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` |
| `targetScopeId` | query | `string (GUID)` | Theo kiểu dữ liệu | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Trong danh sách nhân sự và `assignments` của trang chi tiết, `awaitingFirstPassword` cho biết tài khoản đang dùng mật khẩu tạm, kể cả sau khi đặt lại MFA. Chỉ hiển thị “Sửa email” cho quản trị viên có quyền khi `canUpdateStaffEmail` là `true`. Nhân sự đã từng xác minh MFA vẫn có thể nhận lại mật khẩu tạm nhưng không được sửa email theo luồng kích hoạt lần đầu.

Schema `StaffAccountDetail` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "displayName": "Ví dụ",
  "email": "user@example.com",
  "phone": null,
  "accountStatus": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "createdByName": null,
  "awaitingFirstPassword": false,
  "lastSignInAt": null,
  "assignments": [
    {
      "assignmentId": "11111111-1111-4111-8111-111111111111",
      "accountId": "11111111-1111-4111-8111-111111111111",
      "roleId": "11111111-1111-4111-8111-111111111111",
      "targetScopeType": "PLATFORM",
      "targetScopeId": null,
      "status": "ACTIVE",
      "effectiveFrom": "2026-11-22T09:00:00+07:00",
      "expiresAt": null,
      "revokedAt": null,
      "revokedByAccountId": null,
      "revokeReason": null,
      "grantSourceType": "Ví dụ",
      "version": 1,
      "accountName": null,
      "roleName": null,
      "revokedByAccountName": null,
      "canUpdateStaffEmail": false
    }
  ],
  "permissions": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "serviceName": "Ví dụ",
      "isCustomAssignable": false,
      "allowedScopes": [
        "PLATFORM"
      ],
      "status": "ACTIVE"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `phone` | Trường `Phone` của `StaffAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `accountStatus` | Trường `AccountStatus` của `StaffAccountDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `createdByName` | Trường `CreatedByName` của `StaffAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `awaitingFirstPassword` | Trường `AwaitingFirstPassword` của `StaffAccountDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `lastSignInAt` | Trường `LastSignInAt` của `StaffAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `assignments` | Trường `Assignments` của `StaffAccountDetail` | `array<AssignmentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `assignments[].assignmentId` | Trường `AssignmentId` của `StaffAccountDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `assignments[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `assignments[].roleId` | Trường `RoleId` của `StaffAccountDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `assignments[].targetScopeType` | Trường `TargetScopeType` của `StaffAccountDetail` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `assignments[].targetScopeId` | Trường `TargetScopeId` của `StaffAccountDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `assignments[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `assignments[].effectiveFrom` | Trường `EffectiveFrom` của `StaffAccountDetail` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `assignments[].expiresAt` | Trường `ExpiresAt` của `StaffAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `assignments[].revokedAt` | Trường `RevokedAt` của `StaffAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `assignments[].revokedByAccountId` | Trường `RevokedByAccountId` của `StaffAccountDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `assignments[].revokeReason` | Trường `RevokeReason` của `StaffAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `assignments[].grantSourceType` | Trường `GrantSourceType` của `StaffAccountDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `assignments[].version` | Trường `Version` của `StaffAccountDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `assignments[].accountName` | Trường `AccountName` của `StaffAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `assignments[].roleName` | Trường `RoleName` của `StaffAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `assignments[].revokedByAccountName` | Trường `RevokedByAccountName` của `StaffAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `permissions` | Trường `Permissions` của `StaffAccountDetail` | `array<PermissionView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `permissions[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `permissions[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `permissions[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `permissions[].serviceName` | Trường `ServiceName` của `StaffAccountDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `permissions[].isCustomAssignable` | Trường `IsCustomAssignable` của `StaffAccountDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `permissions[].allowedScopes` | Trường `AllowedScopes` của `StaffAccountDetail` | `array<enum (string)>` | Không nullable theo kiểu | Xem Validation | `["PLATFORM"]` |
| `permissions[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_ASSIGNMENT_SCOPE",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/StaffAccountsController-Get-f4e052438903-activity.svg)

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
    N3["StaffAccountsController.Get"]
    N2 --> N3
    N4["GetStaffAccountQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["StaffActions.RequireReadAsync"]
    N5 --> N6
    N7["ScopedAuthorizationService.EvaluateAsync"]
    N6 --> N7
    N8["AuthorizationStore.SubjectAsync"]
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

![Sequence Diagram](diagrams/StaffAccountsController-Get-f4e052438903-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| StaffAccountsController | `Get` |
| GetStaffAccountQueryHandler | `Handle` |
| StaffActions | `RequireReadAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as StaffAccountsController
    participant P2 as GetStaffAccountQueryHandler
    participant P3 as StaffActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: RequireReadAsync
    P3->>P4: EvaluateAsync
    P4->>P5: SubjectAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/staff-accounts/{accountId}/temporary-password

Action: `Reissue`.

### Overview

Thực hiện thao tác `Reissue` của `StaffAccountsController`. Luồng được xử lý bởi `ReissueTemporaryPasswordCommand`.

Nhân sự chưa từng bật MFA nhận email chào mừng. Nhân sự đang khôi phục sau khi đặt lại MFA nhận email “đặt lại xác thực hai lớp”.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/staff-accounts/{accountId:guid}/temporary-password` |
| URL service (Compose Development) | `http://localhost:5101/api/staff-accounts/{accountId}/temporary-password` |
| URL Gateway | `http://localhost:5001/iam/api/staff-accounts/{accountId}/temporary-password` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/staff-accounts/11111111-1111-4111-8111-111111111111/temporary-password HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `accountId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/staff-accounts/{accountId:guid}/temporary-password` |

Body `request` — `StaffScopeRequest`:
```json
{
  "targetScopeType": "PLATFORM",
  "targetScopeId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `targetScopeType` | Trường `TargetScopeType` của `StaffScopeRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `targetScopeId` | Trường `TargetScopeId` của `StaffScopeRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `StaffAccountResult` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "assignmentId": "11111111-1111-4111-8111-111111111111",
  "emailSent": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `assignmentId` | Trường `AssignmentId` của `StaffAccountResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `emailSent` | Trường `EmailSent` của `StaffAccountResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PASSWORD_REQUIRES_DIGIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_LOWERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_NON_ALPHANUMERIC` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_UPPERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_LONG` | Mật khẩu mới dài hơn 16 ký tự (quy tắc 8–16 ký tự). |
| 400 | `PASSWORD_TOO_SHORT` | Mật khẩu mới ngắn hơn 8 ký tự (quy tắc 8–16 ký tự). |
| 400 | `STAFF_ROLE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `STAFF_ROLE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PERMISSION_NOT_ASSIGNABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `STAFF_ALREADY_ACTIVATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_ASSIGNMENT_SCOPE",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/StaffAccountsController-Reissue-15fce4685eaa-activity.svg)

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
    N3["StaffAccountsController.Reissue"]
    N2 --> N3
    N4["ReissueTemporaryPasswordCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["StaffDelegationValidator.RequireAsync"]
    N5 --> N6
    N7["ScopedAuthorizationService.EvaluateAsync"]
    N6 --> N7
    N8["AuthorizationStore.SubjectAsync"]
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

![Sequence Diagram](diagrams/StaffAccountsController-Reissue-15fce4685eaa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| StaffAccountsController | `Reissue` |
| ReissueTemporaryPasswordCommandHandler | `Handle` |
| StaffDelegationValidator | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as StaffAccountsController
    participant P2 as ReissueTemporaryPasswordCommandHandler
    participant P3 as StaffDelegationValidator
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Reissue
    P1->>P2: Handle
    P2->>P3: RequireAsync
    P3->>P4: EvaluateAsync
    P4->>P5: SubjectAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. PUT /api/staff-accounts/{accountId}/role

Action: `ChangeRole`.

### Overview

Đổi vai trò của nhân sự đang hoạt động sang một vai trò CUSTOM khác của hiệp hội trong một giao dịch. Vai trò mới được kiểm tra như một lần cấp mới (AA, MFA, quyền được ủy) trước khi thay đổi; bản gán cũ chuyển `REVOKED` với lý do "Đổi sang vai trò …" đúng thời điểm bản gán mới bắt đầu. Lỗi ở bất kỳ bước nào thì giữ nguyên vai trò cũ. Luồng được xử lý bởi `ChangeStaffRoleCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/staff-accounts/{accountId:guid}/role` |
| URL service (Compose Development) | `http://localhost:5101/api/staff-accounts/{accountId}/role` |
| URL Gateway | `http://localhost:5001/iam/api/staff-accounts/{accountId}/role` |
| Xác thực / permission | Yêu cầu xác thực; AA của hiệp hội với `iam.role_assignments.manage` và MFA |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
PUT /api/staff-accounts/11111111-1111-4111-8111-111111111111/role HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `accountId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/staff-accounts/{accountId:guid}/role` |

Body `request` — `ChangeStaffRoleRequest`:
```json
{
  "assignmentId": "33333333-3333-4333-8333-333333333333",
  "roleId": "22222222-2222-4222-8222-222222222222",
  "targetScopeType": "TENANT",
  "targetScopeId": "11111111-1111-4111-8111-111111111111",
  "version": 0
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `assignmentId` | Mã phân công đang xem | `string (GUID)` | Bắt buộc | Khớp phân công hiện tại | `"33333333-3333-4333-8333-333333333333"` |
| `roleId` | Vai trò mới | `string (GUID)` | Bắt buộc | Vai trò CUSTOM đang hoạt động của hiệp hội, khác vai trò hiện tại | `"22222222-2222-4222-8222-222222222222"` |
| `targetScopeType` | Loại phạm vi | `enum (string)` | Bắt buộc | Chỉ `TENANT` | `"TENANT"` |
| `targetScopeId` | ID hiệp hội | `string (GUID)` | Bắt buộc | Hiệp hội của AA | `"11111111-1111-4111-8111-111111111111"` |
| `version` | Phiên bản bản gán hiện tại | `integer (int64)` | Bắt buộc | Khớp phiên bản đang lưu | `0` |

### Response sample

Schema `AssignmentView` (bản gán mới, ví dụ):
```json
{
  "assignmentId": "33333333-3333-4333-8333-333333333333",
  "accountId": "11111111-1111-4111-8111-111111111111",
  "roleId": "22222222-2222-4222-8222-222222222222",
  "targetScopeType": "TENANT",
  "targetScopeId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "effectiveFrom": "2026-12-13T08:00:00+00:00",
  "expiresAt": null,
  "revokedAt": null,
  "revokedByAccountId": null,
  "revokeReason": null,
  "grantSourceType": "MANUAL",
  "version": 0,
  "accountName": "Nguyễn Thị Lan",
  "roleName": "Nhân sự sự kiện"
}
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Phạm vi không phải một hiệp hội hợp lệ. |
| 400 | `STAFF_ROLE_INVALID` | Vai trò không phải vai trò CUSTOM đang hoạt động của hiệp hội. |
| 401 | `UNAUTHORIZED` | Chưa đăng nhập hoặc phiên không hợp lệ. |
| 403 | `FORBIDDEN` / `MFA_REQUIRED` | Người gọi không phải AA của hiệp hội, thiếu quyền `iam.role_assignments.manage` hoặc chưa xác thực MFA. |
| 403 | `PERMISSION_NOT_ASSIGNABLE` | Vai trò chứa quyền không được ủy cho nhân sự. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không có nhân sự đang hoạt động trong hiệp hội (tài khoản khác hiệp hội, AA, hoặc đã bị thu hồi). |
| 400 | `VERSION_REQUIRED` | Thiếu `version`. |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Tài khoản nhân sự đang bị khóa hoặc ngừng hoạt động. |
| 409 | `STAFF_ROLE_EMPTY` | Vai trò chưa có quyền. Hãy thêm quyền hoặc chọn vai trò khác. |
| 409 | `STAFF_ROLE_UNCHANGED` | Nhân sự đang giữ đúng vai trò được chọn. |
| 409 | `CONCURRENCY_CONFLICT` | Bản gán đã thay đổi từ khi tải trang. |
| 409 | `ROLE_ALREADY_ASSIGNED` | Tài khoản vẫn còn một vai trò hiệu lực khác (không xảy ra khi bản gán cũ đã kết thúc trong cùng giao dịch). |

### Activity Diagram

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N1["Xác thực, model binding"]
    N2["StaffDelegationValidator: AA, MFA, vai trò mới được ủy"]
    N3["Tìm bản gán đang hiệu lực trong hiệp hội (vai trò CUSTOM)"]
    N4["Kiểm tra assignmentId và version, vai trò khác vai trò cũ, tài khoản ACTIVE"]
    N5["Kết thúc bản gán cũ, flush, tạo bản gán mới cùng thời điểm"]
    N6["Ghi sự kiện RoleAssignmentRevoked + RoleAssignmentGranted, commit"]
    N7["Trả HTTP 200"]
    Failure["Rollback: giữ vai trò cũ, trả lỗi theo Validation"]
    Start --> N1 --> N2 --> N3 --> N4 --> N5 --> N6 --> N7
    N2 -->|Lỗi| Failure
    N3 -->|Không tìm thấy| Failure
    N4 -->|Không thỏa| Failure
```

</details>

### Sequence Diagram

| Thành phần | Method |
| --- | --- |
| StaffAccountsController | `ChangeRole` |
| ChangeStaffRoleCommandHandler | `Handle` |
| StaffDelegationValidator | `ValidateAsync` |
| AuthorizationStore | `ActiveAssignmentAsync`, `AssignmentAsync`, `FlushAsync`, `Add` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as StaffAccountsController
    participant P2 as ChangeStaffRoleCommandHandler
    participant P3 as StaffDelegationValidator
    participant P4 as AuthorizationStore
    participant P5 as PostgreSQL
    P0->>P1: PUT ChangeRole
    P1->>P2: Handle
    P2->>P3: ValidateAsync (vai trò mới)
    P2->>P4: ActiveAssignmentAsync / AssignmentAsync
    P2->>P4: FlushAsync (kết thúc bản gán cũ)
    P2->>P4: Add (bản gán mới)
    P4->>P5: Commit trong một giao dịch
    P2-->>P1: AssignmentView
    P1-->>P0: HTTP 200
```

</details>

## 7. PUT /api/staff-accounts/{accountId}/email

Action: `UpdateEmail`.

### Overview

Sửa email của nhân sự khi tài khoản còn dùng mật khẩu tạm lần đầu. Mật khẩu tạm cũ, phiên đăng nhập và security stamp được thay mới; mật khẩu tạm mới được gửi tới email mới sau khi commit. Luồng được xử lý bởi `UpdateStaffEmailCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/staff-accounts/{accountId:guid}/email` |
| URL service (Compose Development) | `http://localhost:5101/api/staff-accounts/{accountId}/email` |
| URL Gateway | `http://localhost:5001/iam/api/staff-accounts/{accountId}/email` |
| Xác thực / permission | Yêu cầu xác thực; AA của hiệp hội với `iam.role_assignments.manage` và MFA |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
PUT /api/staff-accounts/11111111-1111-4111-8111-111111111111/email HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `accountId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/staff-accounts/{accountId:guid}/email` |

Body `request` — `UpdateStaffEmailRequest`:
```json
{
  "email": "lan@hiephoi.vn",
  "targetScopeType": "TENANT",
  "targetScopeId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Email mới | `string` | Bắt buộc | Email hợp lệ, tối đa 320 ký tự, chưa có tài khoản | `"lan@hiephoi.vn"` |
| `targetScopeType` | Loại phạm vi | `enum (string)` | Bắt buộc | Chỉ `TENANT` | `"TENANT"` |
| `targetScopeId` | ID hiệp hội | `string (GUID)` | Bắt buộc | Hiệp hội của AA | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `StaffAccountResult` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "assignmentId": "11111111-1111-4111-8111-111111111111",
  "emailSent": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `assignmentId` | Bản gán hiện tại | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `emailSent` | Mật khẩu tạm mới đã được nhà cung cấp email nhận gửi | `boolean` | Không nullable theo kiểu | `false`: email đã đổi, dùng "Gửi lại mật khẩu tạm" | `true` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Phạm vi không phải một hiệp hội hợp lệ. |
| 400 | `STAFF_ROLE_INVALID` | Vai trò không phải vai trò CUSTOM đang hoạt động của hiệp hội. |
| 401 | `UNAUTHORIZED` | Chưa đăng nhập hoặc phiên không hợp lệ. |
| 403 | `FORBIDDEN` / `MFA_REQUIRED` | Người gọi không phải AA của hiệp hội, thiếu quyền `iam.role_assignments.manage` hoặc chưa xác thực MFA. |
| 403 | `PERMISSION_NOT_ASSIGNABLE` | Vai trò chứa quyền không được ủy cho nhân sự. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không có nhân sự đang hoạt động trong hiệp hội (tài khoản khác hiệp hội, AA, hoặc đã bị thu hồi). |
| 400 | `INVALID_EMAIL` | Email không hợp lệ. |
| 409 | `STAFF_ALREADY_ACTIVATED` | Nhân sự đã tự đặt mật khẩu; AA không đổi email được nữa. |
| 409 | `STAFF_EMAIL_UNCHANGED` | Email mới trùng email hiện tại. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email mới đã có tài khoản BizConnect. |

### Activity Diagram

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N1["Kiểm tra email, tạo mật khẩu tạm mới"]
    N2["Bản gán đang hiệu lực trong hiệp hội + StaffDelegationValidator"]
    N3["Khóa tài khoản; còn MustChangePassword?"]
    N4["Email khác email cũ và chưa có tài khoản"]
    N5["Đổi email, thay mật khẩu tạm, tăng CredentialVersion, đổi SecurityStamp, thu hồi phiên"]
    N6["Commit, gửi mật khẩu tạm tới email mới"]
    N7["Trả HTTP 200"]
    Failure["Rollback, trả lỗi theo Validation"]
    Start --> N1 --> N2 --> N3 --> N4 --> N5 --> N6 --> N7
    N2 -->|Không đạt| Failure
    N3 -->|Đã kích hoạt| Failure
    N4 -->|Trùng| Failure
```

</details>

### Sequence Diagram

| Thành phần | Method |
| --- | --- |
| StaffAccountsController | `UpdateEmail` |
| UpdateStaffEmailCommandHandler | `Handle` |
| StaffDelegationValidator | `ValidateAsync` |
| AccountLifecycleStore | `LockAccountAsync`, `FindByEmailAsync`, `RevokeSessionsAsync` |
| StaffActions | `DeliverAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as StaffAccountsController
    participant P2 as UpdateStaffEmailCommandHandler
    participant P3 as StaffDelegationValidator
    participant P4 as AccountLifecycleStore
    participant P5 as StaffActions
    P0->>P1: PUT UpdateEmail
    P1->>P2: Handle
    P2->>P3: ValidateAsync
    P2->>P4: LockAccountAsync / FindByEmailAsync
    P2->>P4: Lưu email, mật khẩu tạm mới, thu hồi phiên
    P2->>P5: DeliverAsync (sau commit)
    P2-->>P1: StaffAccountResult
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/staff-accounts/{accountId}/mfa/reset

Action: `ResetMfa`. Quản trị hiệp hội đặt lại MFA cho nhân sự của chính hiệp hội mình.

Quyền: là quản trị hiệp hội và có `iam.role_assignments.manage` trong hiệp hội đó. URL Gateway: `/iam/api/staff-accounts/{accountId}/mfa/reset`.

Kết quả khi thành công: gỡ MFA và mã khôi phục cũ, đăng xuất mọi thiết bị, bỏ khóa tạm do đăng nhập sai, thay mật khẩu bằng mật khẩu tạm và gửi tới **email hiện có** của tài khoản. API không nhận email mới và không trả mật khẩu. Người dùng đăng nhập bằng mật khẩu tạm, đổi mật khẩu, rồi thiết lập MFA mới nếu vai trò bắt buộc. Ghi sự kiện `MfaResetByAdministrator` kèm lý do.

Body `ResetStaffMfaRequest`:
```json
{ "targetScopeType": "TENANT", "targetScopeId": "11111111-1111-4111-8111-111111111111", "reason": "Nhân sự mất điện thoại" }
```

Response 200 `StaffAccountResult`: `accountId`, `assignmentId`, `emailSent`. `emailSent=false` thì gọi API 5 để gửi lại mật khẩu tạm.

Sau khi đặt lại, API 7 (sửa email) vẫn từ chối với `STAFF_ALREADY_ACTIVATED`, vì tài khoản đã thuộc về người dùng.

| Status code | Code | Khi nào |
| --- | --- | --- |
| 400 | `ADMIN_REASON_REQUIRED` | Thiếu lý do. |
| 403 | `ASSOCIATION_ADMIN_REQUIRED` | Người gọi không phải quản trị của hiệp hội này. |
| 404 | `STAFF_ACCOUNT_NOT_FOUND` | Không phải nhân sự đang hoạt động của hiệp hội. |
| 409 | `MFA_NOT_ENABLED` | Nhân sự chưa bật MFA. |
| 409 | `ACCOUNT_NOT_ELIGIBLE` | Tài khoản không hoạt động hoặc chưa xác minh email. |
