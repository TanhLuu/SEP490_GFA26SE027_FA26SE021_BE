# MeController

IAM — tài khoản và phân quyền.
Nhóm API `MeController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/accounts/me` | `Profile` | [Chi tiết](#1-get-apiaccountsme) |
| 2 | `GET` | `/api/accounts/me/company-access` | `CompanyAccess` | [Chi tiết](#2-get-apiaccountsmecompany-access) |
| 3 | `GET` | `/api/accounts/me/tenant-access` | `TenantAccess` | [Chi tiết](#3-get-apiaccountsmetenant-access) |
| 4 | `PATCH` | `/api/accounts/me` | `Update` | [Chi tiết](#4-patch-apiaccountsme) |
| 5 | `POST` | `/api/accounts/me/change-password` | `ChangePassword` | [Chi tiết](#5-post-apiaccountsmechange-password) |
| 6 | `GET` | `/api/accounts/me/sessions` | `Sessions` | [Chi tiết](#6-get-apiaccountsmesessions) |
| 7 | `DELETE` | `/api/accounts/me/sessions/{id}` | `RevokeSession` | [Chi tiết](#7-delete-apiaccountsmesessionsid) |
| 8 | `GET` | `/api/accounts/me/devices` | `Devices` | [Chi tiết](#8-get-apiaccountsmedevices) |
| 9 | `DELETE` | `/api/accounts/me/devices/{id}` | `RevokeDevice` | [Chi tiết](#9-delete-apiaccountsmedevicesid) |

## 1. GET /api/accounts/me

Action: `Profile`.

### Overview

Đọc/tra cứu thao tác `Profile` của `MeController`. Luồng được xử lý bởi `GetMyProfileQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/accounts/me` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/accounts/me HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AccountProfile` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "email": "user@example.com",
  "displayName": "Ví dụ",
  "phone": null,
  "status": "ACTIVE",
  "emailVerifiedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "onboardingRole": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `phone` | Trường `Phone` của `AccountProfile` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `emailVerifiedAt` | Trường `EmailVerifiedAt` của `AccountProfile` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `onboardingRole` | Trường `OnboardingRole` của `AccountProfile` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "The request could not be completed.",
  "code": "ACCOUNT_NOT_FOUND",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeController-Profile-fc7cf30c5785-activity.svg)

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
    N3["MeController.Profile"]
    N2 --> N3
    N4["GetMyProfileQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AccountActions.ProfileAsync"]
    N5 --> N6
    N7["AccountLifecycleStore.WasProvisionedAsAssociationAdministratorAsync"]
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

![Sequence Diagram](diagrams/MeController-Profile-fc7cf30c5785-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `Profile` |
| GetMyProfileQueryHandler | `Handle` |
| AccountActions | `ProfileAsync` |
| AccountLifecycleStore | `WasProvisionedAsAssociationAdministratorAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as GetMyProfileQueryHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: GET Profile
    P1->>P2: Handle
    P2->>P3: ProfileAsync
    P3->>P4: WasProvisionedAsAssociationAdministratorAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/accounts/me/company-access

Action: `CompanyAccess`.

### Overview

Đọc/tra cứu thao tác `CompanyAccess` của `MeController`. Luồng được xử lý bởi `GetMyCompanyAccessQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/accounts/me/company-access` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/company-access` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/company-access` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 / 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/accounts/me/company-access HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EffectivePermissions` (ví dụ):
```json
{
  "scopeType": "PLATFORM",
  "scopeId": null,
  "roles": [
    {
      "code": "EXAMPLE",
      "type": "Ví dụ"
    }
  ],
  "permissions": [
    "Ví dụ"
  ],
  "mfaVerified": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `scopeType` | Trường `ScopeType` của `EffectivePermissions` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `scopeId` | Trường `ScopeId` của `EffectivePermissions` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `roles` | Trường `Roles` của `EffectivePermissions` | `array<EffectiveRole>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","type":"Ví dụ"}]` |
| `roles[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `roles[].type` | Trường `Type` của `EffectivePermissions` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `permissions` | Trường `Permissions` của `EffectivePermissions` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `mfaVerified` | Trường `MfaVerified` của `EffectivePermissions` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/MeController-CompanyAccess-4d0fb86cab69-activity.svg)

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
    N3["MeController.CompanyAccess"]
    N2 --> N3
    N4["GetMyCompanyAccessQueryHandler.Handle"]
    N3 --> N4
    N5["ScopedAuthorizationService.EvaluateAsync"]
    N4 --> N5
    N6["AuthorizationStore.SubjectAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200/204"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MeController-CompanyAccess-4d0fb86cab69-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `CompanyAccess` |
| GetMyCompanyAccessQueryHandler | `Handle` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as GetMyCompanyAccessQueryHandler
    participant P3 as ScopedAuthorizationService
    participant P4 as AuthorizationStore
    participant P5 as PostgreSQL
    P0->>P1: GET CompanyAccess
    P1->>P2: Handle
    P2->>P3: EvaluateAsync
    P3->>P4: SubjectAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200/204
```

</details>

## 3. GET /api/accounts/me/tenant-access

Action: `TenantAccess`.

### Overview

Đọc/tra cứu thao tác `TenantAccess` của `MeController`. Luồng được xử lý bởi `GetMyTenantAccessQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/accounts/me/tenant-access` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/tenant-access` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/tenant-access` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 / 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/accounts/me/tenant-access HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EffectivePermissions` (ví dụ):
```json
{
  "scopeType": "PLATFORM",
  "scopeId": null,
  "roles": [
    {
      "code": "EXAMPLE",
      "type": "Ví dụ"
    }
  ],
  "permissions": [
    "Ví dụ"
  ],
  "mfaVerified": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `scopeType` | Trường `ScopeType` của `EffectivePermissions` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `scopeId` | Trường `ScopeId` của `EffectivePermissions` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `roles` | Trường `Roles` của `EffectivePermissions` | `array<EffectiveRole>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","type":"Ví dụ"}]` |
| `roles[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `roles[].type` | Trường `Type` của `EffectivePermissions` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `permissions` | Trường `Permissions` của `EffectivePermissions` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `mfaVerified` | Trường `MfaVerified` của `EffectivePermissions` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/MeController-TenantAccess-56947cad05b8-activity.svg)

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
    N3["MeController.TenantAccess"]
    N2 --> N3
    N4["GetMyTenantAccessQueryHandler.Handle"]
    N3 --> N4
    N5["ScopedAuthorizationService.EvaluateAsync"]
    N4 --> N5
    N6["AuthorizationStore.SubjectAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200/204"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MeController-TenantAccess-56947cad05b8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `TenantAccess` |
| GetMyTenantAccessQueryHandler | `Handle` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as GetMyTenantAccessQueryHandler
    participant P3 as ScopedAuthorizationService
    participant P4 as AuthorizationStore
    participant P5 as PostgreSQL
    P0->>P1: GET TenantAccess
    P1->>P2: Handle
    P2->>P3: EvaluateAsync
    P3->>P4: SubjectAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200/204
```

</details>

## 4. PATCH /api/accounts/me

Action: `Update`.

### Overview

Cập nhật một phần thao tác `Update` của `MeController`. Luồng được xử lý bởi `UpdateMyProfileCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PATCH` |
| Route tại service | `/api/accounts/me` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
PATCH /api/accounts/me HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `UpdateProfileRequest`:
```json
{
  "displayName": "Ví dụ",
  "phone": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `phone` | Trường `Phone` của `UpdateProfileRequest` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AccountProfile` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "email": "user@example.com",
  "displayName": "Ví dụ",
  "phone": null,
  "status": "ACTIVE",
  "emailVerifiedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "onboardingRole": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `phone` | Trường `Phone` của `AccountProfile` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `emailVerifiedAt` | Trường `EmailVerifiedAt` của `AccountProfile` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `onboardingRole` | Trường `OnboardingRole` của `AccountProfile` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DISPLAY_NAME` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PHONE` | Thông tin yêu cầu không hợp lệ. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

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

![Activity Diagram](diagrams/MeController-Update-68f056b9b03c-activity.svg)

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
    N3["MeController.Update"]
    N2 --> N3
    N4["UpdateMyProfileCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AccountActions.ProfileAsync"]
    N5 --> N6
    N7["AccountLifecycleStore.WasProvisionedAsAssociationAdministratorAsync"]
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

![Sequence Diagram](diagrams/MeController-Update-68f056b9b03c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `Update` |
| UpdateMyProfileCommandHandler | `Handle` |
| AccountActions | `ProfileAsync` |
| AccountLifecycleStore | `WasProvisionedAsAssociationAdministratorAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as UpdateMyProfileCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: PATCH Update
    P1->>P2: Handle
    P2->>P3: ProfileAsync
    P3->>P4: WasProvisionedAsAssociationAdministratorAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/accounts/me/change-password

Action: `ChangePassword`.

### Overview

Thực hiện thao tác `ChangePassword` của `MeController`. Luồng được xử lý bởi `ChangePasswordCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/change-password` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/change-password` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/change-password` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/change-password HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `ChangePasswordRequest`:
```json
{
  "currentPassword": "Example#Password2026",
  "newPassword": "Example#Password2026"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `currentPassword` | Trường `CurrentPassword` của `ChangePasswordRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |
| `newPassword` | Mật khẩu mới | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_DIGIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_LOWERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_NON_ALPHANUMERIC` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_UPPERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_SHORT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_UNCHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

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

![Activity Diagram](diagrams/MeController-ChangePassword-09069fef4e0a-activity.svg)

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
    N3["MeController.ChangePassword"]
    N2 --> N3
    N4["ChangePasswordCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AccountActions.Event"]
    N5 --> N6
    N7["AccountLifecycleStore.AddEvent"]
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

![Sequence Diagram](diagrams/MeController-ChangePassword-09069fef4e0a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `ChangePassword` |
| ChangePasswordCommandHandler | `Handle` |
| AccountActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as ChangePasswordCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST ChangePassword
    P1->>P2: Handle
    P2->>P3: Event
    P3->>P4: AddEvent
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 6. GET /api/accounts/me/sessions

Action: `Sessions`.

### Overview

Đọc/tra cứu thao tác `Sessions` của `MeController`. Luồng được xử lý bởi `GetMySessionsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/accounts/me/sessions` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/sessions` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/sessions` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/accounts/me/sessions?page=1&pageSize=20 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<SessionView>` (ví dụ):
```json
[
  {
    "sessionId": "11111111-1111-4111-8111-111111111111",
    "deviceId": null,
    "deviceName": null,
    "platform": null,
    "browser": null,
    "ipAddress": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "lastSeenAt": "2026-11-22T09:00:00+07:00",
    "idleExpiresAt": "2026-11-22T09:00:00+07:00",
    "absoluteExpiresAt": "2026-11-22T09:00:00+07:00",
    "mfaVerified": false,
    "revokedAt": null,
    "isCurrent": false
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].sessionId` | ID phiên truy cập | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].deviceId` | ID thiết bị | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].deviceName` | Trường `DeviceName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].platform` | Trường `Platform` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].browser` | Trường `Browser` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].ipAddress` | Trường `IpAddress` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].lastSeenAt` | Trường `LastSeenAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].idleExpiresAt` | Trường `IdleExpiresAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].absoluteExpiresAt` | Trường `AbsoluteExpiresAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].mfaVerified` | Trường `MfaVerified` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].revokedAt` | Trường `RevokedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].isCurrent` | Trường `IsCurrent` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_PAGINATION",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeController-Sessions-44c53c89fdc2-activity.svg)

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
    N3["MeController.Sessions"]
    N2 --> N3
    N4["GetMySessionsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AuthenticationStore.SessionsAsync"]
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

![Sequence Diagram](diagrams/MeController-Sessions-44c53c89fdc2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `Sessions` |
| GetMySessionsQueryHandler | `Handle` |
| AuthenticationStore | `SessionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as GetMySessionsQueryHandler
    participant P3 as AuthenticationStore
    participant P4 as PostgreSQL
    P0->>P1: GET Sessions
    P1->>P2: Handle
    P2->>P3: SessionsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. DELETE /api/accounts/me/sessions/{id}

Action: `RevokeSession`.

### Overview

Xóa/thu hồi thao tác `RevokeSession` của `MeController`. Luồng được xử lý bởi `RevokeMySessionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/accounts/me/sessions/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/sessions/{id}` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/sessions/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
DELETE /api/accounts/me/sessions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/accounts/me/sessions/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "The request could not be completed.",
  "code": "RESOURCE_NOT_FOUND",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeController-RevokeSession-ba4a1a7a4013-activity.svg)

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
    N3["MeController.RevokeSession"]
    N2 --> N3
    N4["RevokeMySessionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SessionActions.Event"]
    N5 --> N6
    N7["AccountLifecycleStore.AddEvent"]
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

![Sequence Diagram](diagrams/MeController-RevokeSession-ba4a1a7a4013-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `RevokeSession` |
| RevokeMySessionCommandHandler | `Handle` |
| SessionActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as RevokeMySessionCommandHandler
    participant P3 as SessionActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE RevokeSession
    P1->>P2: Handle
    P2->>P3: Event
    P3->>P4: AddEvent
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 8. GET /api/accounts/me/devices

Action: `Devices`.

### Overview

Đọc/tra cứu thao tác `Devices` của `MeController`. Luồng được xử lý bởi `GetMyDevicesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/accounts/me/devices` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/devices` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/devices` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/accounts/me/devices?page=1&pageSize=20 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<DeviceView>` (ví dụ):
```json
[
  {
    "deviceId": "11111111-1111-4111-8111-111111111111",
    "deviceName": null,
    "platform": null,
    "browser": null,
    "firstSeenAt": "2026-11-22T09:00:00+07:00",
    "lastSeenAt": "2026-11-22T09:00:00+07:00",
    "revokedAt": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].deviceId` | ID thiết bị | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].deviceName` | Trường `DeviceName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].platform` | Trường `Platform` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].browser` | Trường `Browser` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].firstSeenAt` | Trường `FirstSeenAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].lastSeenAt` | Trường `LastSeenAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].revokedAt` | Trường `RevokedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_PAGINATION",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeController-Devices-a568e3252646-activity.svg)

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
    N3["MeController.Devices"]
    N2 --> N3
    N4["GetMyDevicesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AuthenticationStore.DevicesAsync"]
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

![Sequence Diagram](diagrams/MeController-Devices-a568e3252646-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `Devices` |
| GetMyDevicesQueryHandler | `Handle` |
| AuthenticationStore | `DevicesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as GetMyDevicesQueryHandler
    participant P3 as AuthenticationStore
    participant P4 as PostgreSQL
    P0->>P1: GET Devices
    P1->>P2: Handle
    P2->>P3: DevicesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. DELETE /api/accounts/me/devices/{id}

Action: `RevokeDevice`.

### Overview

Xóa/thu hồi thao tác `RevokeDevice` của `MeController`. Luồng được xử lý bởi `RevokeMyDeviceCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/accounts/me/devices/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/devices/{id}` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/devices/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
DELETE /api/accounts/me/devices/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/accounts/me/devices/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "The request could not be completed.",
  "code": "RESOURCE_NOT_FOUND",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeController-RevokeDevice-bdc0f5b9eaba-activity.svg)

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
    N3["MeController.RevokeDevice"]
    N2 --> N3
    N4["RevokeMyDeviceCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["SessionActions.Event"]
    N5 --> N6
    N7["AccountLifecycleStore.AddEvent"]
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

![Sequence Diagram](diagrams/MeController-RevokeDevice-bdc0f5b9eaba-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeController | `RevokeDevice` |
| RevokeMyDeviceCommandHandler | `Handle` |
| SessionActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeController
    participant P2 as RevokeMyDeviceCommandHandler
    participant P3 as SessionActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE RevokeDevice
    P1->>P2: Handle
    P2->>P3: Event
    P3->>P4: AddEvent
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
