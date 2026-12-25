# AdminAccountsController

IAM — tài khoản và phân quyền.
Nhóm API `AdminAccountsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/accounts` | `List` | [Chi tiết](#1-get-apiadminaccounts) |
| 2 | `GET` | `/api/admin/accounts/{id}` | `Get` | [Chi tiết](#2-get-apiadminaccountsid) |
| 3 | `GET` | `/api/admin/accounts/{id}/status-history` | `StatusHistory` | [Chi tiết](#3-get-apiadminaccountsidstatus-history) |
| 4 | `POST` | `/api/admin/accounts/{id}/suspend` | `Suspend` | [Chi tiết](#4-post-apiadminaccountsidsuspend) |
| 5 | `POST` | `/api/admin/accounts/{id}/reactivate` | `Reactivate` | [Chi tiết](#5-post-apiadminaccountsidreactivate) |
| 6 | `POST` | `/api/admin/accounts/{id}/handover` | `HandOver` | [Chi tiết](#6-post-apiadminaccountsidhandover) |
| 7 | `POST` | `/api/admin/accounts/{id}/sessions/revoke` | `Revoke` | [Chi tiết](#7-post-apiadminaccountsidsessionsrevoke) |
| 8 | `POST` | `/api/admin/accounts/{id}/mfa/reset` | `ResetMfa` | [Chi tiết](#8-post-apiadminaccountsidmfareset) |

## 1. GET /api/admin/accounts

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `AdminAccountsController`. Luồng được xử lý bởi `ListAdminAccountsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/accounts` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/accounts` |
| URL Gateway | `http://localhost:5001/iam/api/admin/accounts` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/admin/accounts?page=1&pageSize=20 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `search` | query | `string` | Default: `null` | Xem Validation |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED` |
| `creationSource` | query | `enum (string)` | Default: `null` | Giá trị: `SELF_REGISTRATION`, `INVITATION`, `BOOTSTRAP` |
| `emailVerified` | query | `boolean` | Default: `null` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `Page` (ví dụ):
```json
{
  "items": [
    {
      "accountId": "11111111-1111-4111-8111-111111111111",
      "email": "user@example.com",
      "displayName": "Ví dụ",
      "phone": null,
      "status": "ACTIVE",
      "emailVerified": false,
      "creationSource": "Ví dụ",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1,
      "lastSuccessfulLoginAt": null,
      "mfaEnabled": false,
      "activeSessionCount": 1,
      "statusReason": null,
      "statusChangedAt": null,
      "statusChangedByName": null
    }
  ],
  "pageNumber": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AdminAccountView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].phone` | Trường `Phone` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].emailVerified` | Trường `EmailVerified` của `Page` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].creationSource` | Trường `CreationSource` của `Page` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].version` | Trường `Version` của `Page` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].lastSuccessfulLoginAt` | Trường `LastSuccessfulLoginAt` của `Page` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].mfaEnabled` | Trường `MfaEnabled` của `Page` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].activeSessionCount` | Trường `ActiveSessionCount` của `Page` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].statusReason` | Trường `StatusReason` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].statusChangedAt` | Trường `StatusChangedAt` của `Page` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].statusChangedByName` | Trường `StatusChangedByName` của `Page` | `string` | Cho phép null | Xem Validation | `null` |
| `pageNumber` | Trường `PageNumber` của `Page` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `Page` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ACCOUNT_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_ACCOUNT_FILTER",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAccountsController-List-cdf9f1990beb-activity.svg)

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
    N3["AdminAccountsController.List"]
    N2 --> N3
    N4["ListAdminAccountsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AdminAccountActions.RequireAsync"]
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

![Sequence Diagram](diagrams/AdminAccountsController-List-cdf9f1990beb-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAccountsController | `List` |
| ListAdminAccountsQueryHandler | `Handle` |
| AdminAccountActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAccountsController
    participant P2 as ListAdminAccountsQueryHandler
    participant P3 as AdminAccountActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: GET List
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

## 2. GET /api/admin/accounts/{id}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminAccountsController`. Luồng được xử lý bởi `GetAdminAccountQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/accounts/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/accounts/{id}` |
| URL Gateway | `http://localhost:5001/iam/api/admin/accounts/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/admin/accounts/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/accounts/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AdminAccountDetail` (ví dụ):
```json
{
  "account": {
    "accountId": "11111111-1111-4111-8111-111111111111",
    "email": "user@example.com",
    "displayName": "Ví dụ",
    "phone": null,
    "status": "ACTIVE",
    "emailVerified": false,
    "creationSource": "Ví dụ",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1,
    "lastSuccessfulLoginAt": null,
    "mfaEnabled": false,
    "activeSessionCount": 1,
    "statusReason": null,
    "statusChangedAt": null,
    "statusChangedByName": null
  },
  "failedLoginCount": 1,
  "lockedUntil": null,
  "lastFailedLoginAt": null,
  "lastMfaFailureAt": null,
  "effectiveSystemRoles": [
    "Ví dụ"
  ],
  "soleAdministratorOfTenants": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "isStaff": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `account` | Trường `Account` của `AdminAccountDetail` | `AdminAccountView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `account.accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `account.email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `account.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `account.phone` | Trường `Phone` của `AdminAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `account.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `account.emailVerified` | Trường `EmailVerified` của `AdminAccountDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `account.creationSource` | Trường `CreationSource` của `AdminAccountDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `account.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `account.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `account.version` | Trường `Version` của `AdminAccountDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `account.lastSuccessfulLoginAt` | Trường `LastSuccessfulLoginAt` của `AdminAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `account.mfaEnabled` | Trường `MfaEnabled` của `AdminAccountDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `account.activeSessionCount` | Trường `ActiveSessionCount` của `AdminAccountDetail` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `account.statusReason` | Trường `StatusReason` của `AdminAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `account.statusChangedAt` | Trường `StatusChangedAt` của `AdminAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `account.statusChangedByName` | Trường `StatusChangedByName` của `AdminAccountDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `failedLoginCount` | Trường `FailedLoginCount` của `AdminAccountDetail` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `lockedUntil` | Trường `LockedUntil` của `AdminAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `lastFailedLoginAt` | Trường `LastFailedLoginAt` của `AdminAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `lastMfaFailureAt` | Trường `LastMfaFailureAt` của `AdminAccountDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `effectiveSystemRoles` | Trường `EffectiveSystemRoles` của `AdminAccountDetail` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `soleAdministratorOfTenants` | Trường `SoleAdministratorOfTenants` của `AdminAccountDetail` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `isStaff` | Vai trò gần nhất là vai trò nhân sự của hiệp hội; không bàn giao được | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "The request could not be completed.",
  "code": "IamException",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAccountsController-Get-9fa960e94692-activity.svg)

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
    N3["AdminAccountsController.Get"]
    N2 --> N3
    N4["GetAdminAccountQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AdminAccountActions.RequireAsync"]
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

![Sequence Diagram](diagrams/AdminAccountsController-Get-9fa960e94692-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAccountsController | `Get` |
| GetAdminAccountQueryHandler | `Handle` |
| AdminAccountActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAccountsController
    participant P2 as GetAdminAccountQueryHandler
    participant P3 as AdminAccountActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: GET Get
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

## 3. GET /api/admin/accounts/{id}/status-history

Action: `StatusHistory`.

### Overview

Đọc/tra cứu thao tác `StatusHistory` của `AdminAccountsController`. Luồng được xử lý bởi `GetAccountStatusHistoryQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/accounts/{id:guid}/status-history` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/accounts/{id}/status-history` |
| URL Gateway | `http://localhost:5001/iam/api/admin/accounts/{id}/status-history` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/admin/accounts/11111111-1111-4111-8111-111111111111/status-history HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/accounts/{id:guid}/status-history` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AccountStatusHistoryEntry>` (ví dụ):
```json
[
  {
    "eventId": "11111111-1111-4111-8111-111111111111",
    "action": "Ví dụ",
    "occurredAt": "2026-11-22T09:00:00+07:00",
    "actorAccountId": null,
    "actorName": null,
    "reason": null,
    "previousStatus": null,
    "status": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].action` | Trường `Action` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].occurredAt` | Trường `OccurredAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].actorAccountId` | Trường `ActorAccountId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].actorName` | Trường `ActorName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].reason` | Trường `Reason` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].previousStatus` | Trường `PreviousStatus` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].status` | Trạng thái | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "The request could not be completed.",
  "code": "IamException",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAccountsController-StatusHistory-d386ff84b118-activity.svg)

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
    N3["AdminAccountsController.StatusHistory"]
    N2 --> N3
    N4["GetAccountStatusHistoryQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AdminAccountActions.RequireAsync"]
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

![Sequence Diagram](diagrams/AdminAccountsController-StatusHistory-d386ff84b118-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAccountsController | `StatusHistory` |
| GetAccountStatusHistoryQueryHandler | `Handle` |
| AdminAccountActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAccountsController
    participant P2 as GetAccountStatusHistoryQueryHandler
    participant P3 as AdminAccountActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: GET StatusHistory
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

## 4. POST /api/admin/accounts/{id}/suspend

Action: `Suspend`.

### Overview

Thực hiện thao tác `Suspend` của `AdminAccountsController`. Luồng được xử lý bởi `ChangeAccountStateCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/accounts/{id:guid}/suspend` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/accounts/{id}/suspend` |
| URL Gateway | `http://localhost:5001/iam/api/admin/accounts/{id}/suspend` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/admin/accounts/11111111-1111-4111-8111-111111111111/suspend HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/accounts/{id:guid}/suspend` |

Body `request` — `AdminActionRequest`:
```json
{
  "reason": "Ví dụ",
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `AdminActionRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `version` | Trường `Version` của `AdminActionRequest` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AdminAccountView` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "email": "user@example.com",
  "displayName": "Ví dụ",
  "phone": null,
  "status": "ACTIVE",
  "emailVerified": false,
  "creationSource": "Ví dụ",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "lastSuccessfulLoginAt": null,
  "mfaEnabled": false,
  "activeSessionCount": 1,
  "statusReason": null,
  "statusChangedAt": null,
  "statusChangedByName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `phone` | Trường `Phone` của `AdminAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `emailVerified` | Trường `EmailVerified` của `AdminAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `creationSource` | Trường `CreationSource` của `AdminAccountView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `AdminAccountView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastSuccessfulLoginAt` | Trường `LastSuccessfulLoginAt` của `AdminAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `mfaEnabled` | Trường `MfaEnabled` của `AdminAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `activeSessionCount` | Trường `ActiveSessionCount` của `AdminAccountView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `statusReason` | Trường `StatusReason` của `AdminAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `statusChangedAt` | Trường `StatusChangedAt` của `AdminAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `statusChangedByName` | Trường `StatusChangedByName` của `AdminAccountView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ADMIN_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REVOKE_REASON` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CANNOT_CHANGE_OWN_ADMIN_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_ACCOUNT_STATE_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `LAST_SUPER_ADMIN_PROTECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/AdminAccountsController-Suspend-d28a1da7cf44-activity.svg)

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
    N3["AdminAccountsController.Suspend"]
    N2 --> N3
    N4["ChangeAccountStateCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AdminAccountActions.RequireAsync"]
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

![Sequence Diagram](diagrams/AdminAccountsController-Suspend-d28a1da7cf44-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAccountsController | `Suspend` |
| ChangeAccountStateCommandHandler | `Handle` |
| AdminAccountActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAccountsController
    participant P2 as ChangeAccountStateCommandHandler
    participant P3 as AdminAccountActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Suspend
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

## 5. POST /api/admin/accounts/{id}/reactivate

Action: `Reactivate`.

### Overview

Thực hiện thao tác `Reactivate` của `AdminAccountsController`. Luồng được xử lý bởi `ChangeAccountStateCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/accounts/{id:guid}/reactivate` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/accounts/{id}/reactivate` |
| URL Gateway | `http://localhost:5001/iam/api/admin/accounts/{id}/reactivate` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/admin/accounts/11111111-1111-4111-8111-111111111111/reactivate HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/accounts/{id:guid}/reactivate` |

Body `request` — `AdminActionRequest`:
```json
{
  "reason": "Ví dụ",
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `AdminActionRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `version` | Trường `Version` của `AdminActionRequest` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AdminAccountView` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "email": "user@example.com",
  "displayName": "Ví dụ",
  "phone": null,
  "status": "ACTIVE",
  "emailVerified": false,
  "creationSource": "Ví dụ",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "lastSuccessfulLoginAt": null,
  "mfaEnabled": false,
  "activeSessionCount": 1,
  "statusReason": null,
  "statusChangedAt": null,
  "statusChangedByName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `phone` | Trường `Phone` của `AdminAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `emailVerified` | Trường `EmailVerified` của `AdminAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `creationSource` | Trường `CreationSource` của `AdminAccountView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `AdminAccountView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastSuccessfulLoginAt` | Trường `LastSuccessfulLoginAt` của `AdminAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `mfaEnabled` | Trường `MfaEnabled` của `AdminAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `activeSessionCount` | Trường `ActiveSessionCount` của `AdminAccountView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `statusReason` | Trường `StatusReason` của `AdminAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `statusChangedAt` | Trường `StatusChangedAt` của `AdminAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `statusChangedByName` | Trường `StatusChangedByName` của `AdminAccountView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ADMIN_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REVOKE_REASON` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CANNOT_CHANGE_OWN_ADMIN_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_ACCOUNT_STATE_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `LAST_SUPER_ADMIN_PROTECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/AdminAccountsController-Reactivate-3ae3b2f1eb3a-activity.svg)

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
    N3["AdminAccountsController.Reactivate"]
    N2 --> N3
    N4["ChangeAccountStateCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AdminAccountActions.RequireAsync"]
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

![Sequence Diagram](diagrams/AdminAccountsController-Reactivate-3ae3b2f1eb3a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAccountsController | `Reactivate` |
| ChangeAccountStateCommandHandler | `Handle` |
| AdminAccountActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAccountsController
    participant P2 as ChangeAccountStateCommandHandler
    participant P3 as AdminAccountActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Reactivate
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

## 6. POST /api/admin/accounts/{id}/handover

Action: `HandOver`.

### Overview

Mục đích: Gives the account to a new person (new email, temporary password); what it administers stays bound to it.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/accounts/{id:guid}/handover` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/accounts/{id}/handover` |
| URL Gateway | `http://localhost:5001/iam/api/admin/accounts/{id}/handover` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/admin/accounts/11111111-1111-4111-8111-111111111111/handover HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/accounts/{id:guid}/handover` |

Body `request` — `AccountHandoverRequest`:
```json
{
  "reason": "Ví dụ",
  "email": "user@example.com",
  "displayName": "Ví dụ",
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `AccountHandoverRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `version` | Trường `Version` của `AccountHandoverRequest` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AccountHandoverResult` (ví dụ):
```json
{
  "account": {
    "accountId": "11111111-1111-4111-8111-111111111111",
    "email": "user@example.com",
    "displayName": "Ví dụ",
    "phone": null,
    "status": "ACTIVE",
    "emailVerified": false,
    "creationSource": "Ví dụ",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1,
    "lastSuccessfulLoginAt": null,
    "mfaEnabled": false,
    "activeSessionCount": 1,
    "statusReason": null,
    "statusChangedAt": null,
    "statusChangedByName": null
  },
  "emailAccepted": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `account` | Trường `Account` của `AccountHandoverResult` | `AdminAccountView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `account.accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `account.email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `account.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `account.phone` | Trường `Phone` của `AccountHandoverResult` | `string` | Cho phép null | Xem Validation | `null` |
| `account.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `account.emailVerified` | Trường `EmailVerified` của `AccountHandoverResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `account.creationSource` | Trường `CreationSource` của `AccountHandoverResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `account.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `account.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `account.version` | Trường `Version` của `AccountHandoverResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `account.lastSuccessfulLoginAt` | Trường `LastSuccessfulLoginAt` của `AccountHandoverResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `account.mfaEnabled` | Trường `MfaEnabled` của `AccountHandoverResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `account.activeSessionCount` | Trường `ActiveSessionCount` của `AccountHandoverResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `account.statusReason` | Trường `StatusReason` của `AccountHandoverResult` | `string` | Cho phép null | Xem Validation | `null` |
| `account.statusChangedAt` | Trường `StatusChangedAt` của `AccountHandoverResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `account.statusChangedByName` | Trường `StatusChangedByName` của `AccountHandoverResult` | `string` | Cho phép null | Xem Validation | `null` |
| `emailAccepted` | Trường `EmailAccepted` của `AccountHandoverResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ADMIN_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_DISPLAY_NAME` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PHONE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REVOKE_REASON` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PASSWORD_REQUIRES_DIGIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_LOWERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_NON_ALPHANUMERIC` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_UPPERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_LONG` | Mật khẩu mới dài hơn 16 ký tự (quy tắc 8–16 ký tự). |
| 400 | `PASSWORD_TOO_SHORT` | Mật khẩu mới ngắn hơn 8 ký tự (quy tắc 8–16 ký tự). |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CANNOT_CHANGE_OWN_ADMIN_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `STAFF_HANDOVER_FORBIDDEN` | Tài khoản là nhân sự hiệp hội; hiệp hội tự thu hồi quyền và thêm người mới. |
| 409 | `SUPER_ADMIN_HANDOVER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/AdminAccountsController-HandOver-a94ebb593955-activity.svg)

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
    N3["AdminAccountsController.HandOver"]
    N2 --> N3
    N4["HandOverAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ScopedAuthorizationService.EvaluateAsync"]
    N5 --> N6
    N7["AuthorizationStore.SubjectAsync"]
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

![Sequence Diagram](diagrams/AdminAccountsController-HandOver-a94ebb593955-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAccountsController | `HandOver` |
| HandOverAccountCommandHandler | `Handle` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAccountsController
    participant P2 as HandOverAccountCommandHandler
    participant P3 as ScopedAuthorizationService
    participant P4 as AuthorizationStore
    participant P5 as PostgreSQL
    P0->>P1: POST HandOver
    P1->>P2: Handle
    P2->>P3: EvaluateAsync
    P3->>P4: SubjectAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/admin/accounts/{id}/sessions/revoke

Action: `Revoke`.

### Overview

Thực hiện thao tác `Revoke` của `AdminAccountsController`. Luồng được xử lý bởi `ForceRevokeSessionsCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/accounts/{id:guid}/sessions/revoke` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/accounts/{id}/sessions/revoke` |
| URL Gateway | `http://localhost:5001/iam/api/admin/accounts/{id}/sessions/revoke` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/admin/accounts/11111111-1111-4111-8111-111111111111/sessions/revoke HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/accounts/{id:guid}/sessions/revoke` |

Body `request` — `AdminActionRequest`:
```json
{
  "reason": "Ví dụ",
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `AdminActionRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `version` | Trường `Version` của `AdminActionRequest` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `ForceRevokeResult` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "revokedSessionCount": 1,
  "occurredAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `revokedSessionCount` | Trường `RevokedSessionCount` của `ForceRevokeResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `occurredAt` | Trường `OccurredAt` của `ForceRevokeResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ADMIN_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REVOKE_REASON` | Thông tin yêu cầu không hợp lệ. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "ADMIN_REASON_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAccountsController-Revoke-84e566b222c5-activity.svg)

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
    N3["AdminAccountsController.Revoke"]
    N2 --> N3
    N4["ForceRevokeSessionsCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AdminAccountActions.RequireAsync"]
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

![Sequence Diagram](diagrams/AdminAccountsController-Revoke-84e566b222c5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAccountsController | `Revoke` |
| ForceRevokeSessionsCommandHandler | `Handle` |
| AdminAccountActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAccountsController
    participant P2 as ForceRevokeSessionsCommandHandler
    participant P3 as AdminAccountActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Revoke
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

## 8. POST /api/admin/accounts/{id}/mfa/reset

Action: `ResetMfa`. Dành cho quản trị hiệp hội hoặc chủ doanh nghiệp đã mất cả ứng dụng xác thực và mã khôi phục.

Quyền: `iam.accounts.manage` ở phạm vi `PLATFORM`. URL Gateway: `/iam/api/admin/accounts/{id}/mfa/reset`.

Kết quả khi thành công: gỡ MFA và mã khôi phục cũ, đăng xuất mọi thiết bị, bỏ khóa tạm do đăng nhập sai, thay mật khẩu bằng mật khẩu tạm và gửi tới **email hiện có** của tài khoản. API không nhận email mới và không trả mật khẩu. Người dùng đăng nhập bằng mật khẩu tạm, đổi mật khẩu, rồi thiết lập MFA mới nếu vai trò bắt buộc. Ghi sự kiện `MfaResetByAdministrator` kèm lý do.

Body `AdminActionRequest`:
```json
{ "reason": "Đã gọi điện xác nhận, chủ tài khoản mất điện thoại", "version": 3 }
```

Response 200 `MfaResetResult`: `account` (như API 2) và `emailAccepted`. `emailAccepted=false` nghĩa là đã đặt lại nhưng chưa gửi được email; chủ tài khoản dùng "Quên mật khẩu".

| Status code | Code | Khi nào |
| --- | --- | --- |
| 400 | `ADMIN_REASON_REQUIRED` | Thiếu lý do. |
| 403 | `FORBIDDEN` | Không có quyền. |
| 404 | `ACCOUNT_NOT_FOUND` | Không có tài khoản. |
| 409 | `MFA_NOT_ENABLED` | Tài khoản chưa bật MFA. |
| 409 | `ACCOUNT_NOT_ELIGIBLE` | Tài khoản không hoạt động hoặc chưa xác minh email. |
| 409 | `CANNOT_CHANGE_OWN_ADMIN_STATE` | Tự đặt lại cho mình. |
| 409 | `SUPER_ADMIN_MFA_RESET_FORBIDDEN` | Tài khoản Super Admin; dùng lệnh trên máy chủ. |
| 409 | `STAFF_MFA_RESET_FORBIDDEN` | Nhân sự hiệp hội; quản trị hiệp hội tự đặt lại. |
| 409 | `CONCURRENCY_CONFLICT` | Dữ liệu đã thay đổi. |
