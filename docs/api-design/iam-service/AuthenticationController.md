# AuthenticationController

IAM — tài khoản và phân quyền.
Đăng nhập, đổi mật khẩu lần đầu và quản lý phiên truy cập.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/auth/login` | `Login` | [Chi tiết](#1-post-apiauthlogin) |
| 2 | `POST` | `/api/auth/initial-password` | `InitialPassword` | [Chi tiết](#2-post-apiauthinitial-password) |
| 3 | `POST` | `/api/auth/refresh` | `Refresh` | [Chi tiết](#3-post-apiauthrefresh) |
| 4 | `POST` | `/api/auth/logout` | `Logout` | [Chi tiết](#4-post-apiauthlogout) |
| 5 | `POST` | `/api/auth/logout-all` | `LogoutAll` | [Chi tiết](#5-post-apiauthlogout-all) |

## 1. POST /api/auth/login

Action: `Login`.

### Overview

Thực hiện thao tác `Login` của `AuthenticationController`. Luồng được xử lý bởi `LoginCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/login` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/login` |
| URL Gateway | `http://localhost:5001/iam/api/auth/login` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-login`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/login HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `LoginRequest`:
```json
{
  "email": "user@example.com",
  "password": "Example#Password2026",
  "device": {
    "identifier": null,
    "name": null,
    "platform": null,
    "browser": null
  },
  "channel": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `password` | Mật khẩu | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |
| `device` | Thông tin thiết bị | `LoginDevice` | Cho phép null | Xem Validation | `{"identifier":null,"name":null,"platform":null,"browser":null}` |
| `device.identifier` | Trường `Identifier` của `LoginRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `device.name` | Tên | `string` | Cho phép null | Xem Validation | `null` |
| `device.platform` | Trường `Platform` của `LoginRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `device.browser` | Trường `Browser` của `LoginRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `channel` | Kênh ứng dụng. "BUSINESS_MOBILE" from the Business app: administration accounts are refused there after the password check, before any MFA step or session (they sign in on the Web). | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Login có response token hoặc challenge. Đọc authenticationStatus khi nhận challenge; chưa coi challenge là access token.
Schema `TokenPair` (ví dụ):
```json
{
  "accessToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "refreshToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "tokenType": "Bearer",
  "accessTokenExpiresAt": "2026-11-22T09:00:00+07:00",
  "refreshTokenExpiresAt": "2026-11-22T09:00:00+07:00",
  "sessionId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accessToken` | Access token | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `refreshToken` | Refresh token | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `tokenType` | Loại token | `string` | Không nullable theo kiểu | Xem Validation | `"Bearer"` |
| `accessTokenExpiresAt` | Hạn access token | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `refreshTokenExpiresAt` | Hạn refresh token | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `sessionId` | ID phiên truy cập | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

Schema `MfaChallengeResult` (ví dụ):
```json
{
  "authenticationStatus": "MFA_REQUIRED",
  "mfaChallengeToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "challengeExpiresAt": "2026-11-22T09:00:00+07:00",
  "availableMethods": [
    "TOTP",
    "RECOVERY_CODE"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `authenticationStatus` | Nhánh xác thực | `string` | Bắt buộc | Xem Validation | `"MFA_REQUIRED"` |
| `mfaChallengeToken` | Token thử thách MFA | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `challengeExpiresAt` | Hạn của thử thách | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `availableMethods` | Phương thức xác thực tiếp theo | `array<string>` | Bắt buộc | Xem Validation | `["TOTP","RECOVERY_CODE"]` |

| Nhánh challenge | authenticationStatus | availableMethods |
| --- | --- | --- |
| Đổi mật khẩu lần đầu | PASSWORD_CHANGE_REQUIRED | PASSWORD_CHANGE |
| Đăng ký MFA | MFA_ENROLLMENT_REQUIRED | TOTP_ENROLLMENT |
| Xác minh MFA | MFA_REQUIRED | TOTP, RECOVERY_CODE |

Đăng nhập có thể trả token hoặc yêu cầu đổi mật khẩu/MFA theo các nhánh được mô tả ở trên.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 429 | Rate limiting | Vượt policy rate limit |
| 400 | `INVALID_DEVICE` | Thông tin thiết bị không hợp lệ. |
| 401 | `INVALID_CREDENTIALS` | Email hoặc mật khẩu không hợp lệ. |
| 403 | `DEVICE_REVOKED` | Thiết bị đã bị thu hồi. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `WEB_ONLY_ACCOUNT` | Tài khoản quản trị cần đăng nhập trên Web. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 423 | `ACCOUNT_TEMPORARILY_LOCKED` | Tài khoản đang bị khóa tạm thời. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_DEVICE",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AuthenticationController-Login-2f1932221088-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthenticationController.Login"]
    N1 --> N2
    N3["LoginCommandHandler.IssueSession"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SessionTokenIssuer.Issue"]
    N4 --> N5
    N6["AuthenticationStore.Add"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AuthenticationController-Login-2f1932221088-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthenticationController | `Login` |
| LoginCommandHandler | `IssueSession` |
| SessionTokenIssuer | `Issue` |
| AuthenticationStore | `Add` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthenticationController
    participant P2 as LoginCommandHandler
    participant P3 as SessionTokenIssuer
    participant P4 as AuthenticationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Login
    P1->>P2: IssueSession
    P2->>P3: Issue
    P3->>P4: Add
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/auth/initial-password

Action: `InitialPassword`.

### Overview

Thực hiện thao tác `InitialPassword` của `AuthenticationController`. Luồng được xử lý bởi `CompleteInitialPasswordCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/initial-password` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/initial-password` |
| URL Gateway | `http://localhost:5001/iam/api/auth/initial-password` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Rate-limit policy: `iam-login`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/initial-password HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `InitialPasswordRequest`:
```json
{
  "challengeToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "newPassword": "Example#Password2026"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `challengeToken` | Trường `ChallengeToken` của `InitialPasswordRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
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
| 429 | Rate limiting | Vượt policy rate limit |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ACCOUNT_NOT_ELIGIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_DIGIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_LOWERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_NON_ALPHANUMERIC` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_UPPERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_SHORT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_UNCHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/AuthenticationController-InitialPassword-32a0c470a96d-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthenticationController.InitialPassword"]
    N1 --> N2
    N3["CompleteInitialPasswordCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["AccountActions.Event"]
    N4 --> N5
    N6["AccountLifecycleStore.AddEvent"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 204"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AuthenticationController-InitialPassword-32a0c470a96d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthenticationController | `InitialPassword` |
| CompleteInitialPasswordCommandHandler | `Handle` |
| AccountActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthenticationController
    participant P2 as CompleteInitialPasswordCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST InitialPassword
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

## 3. POST /api/auth/refresh

Action: `Refresh`.

### Overview

Thực hiện thao tác `Refresh` của `AuthenticationController`. Luồng được xử lý bởi `RefreshSessionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/refresh` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/refresh` |
| URL Gateway | `http://localhost:5001/iam/api/auth/refresh` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-refresh`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/refresh HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `RefreshRequest`:
```json
{
  "refreshToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `refreshToken` | Refresh token | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |

### Response sample

Schema `TokenPair` (ví dụ):
```json
{
  "accessToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "refreshToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "tokenType": "Bearer",
  "accessTokenExpiresAt": "2026-11-22T09:00:00+07:00",
  "refreshTokenExpiresAt": "2026-11-22T09:00:00+07:00",
  "sessionId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accessToken` | Access token | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `refreshToken` | Refresh token | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `tokenType` | Loại token | `string` | Không nullable theo kiểu | Xem Validation | `"Bearer"` |
| `accessTokenExpiresAt` | Hạn access token | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `refreshTokenExpiresAt` | Hạn refresh token | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `sessionId` | ID phiên truy cập | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `INVALID_REFRESH_TOKEN` | Thông tin yêu cầu không hợp lệ. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "INVALID_REFRESH_TOKEN",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AuthenticationController-Refresh-cfb53bfdcb8d-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthenticationController.Refresh"]
    N1 --> N2
    N3["RefreshSessionCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SessionActions.Event"]
    N4 --> N5
    N6["AccountLifecycleStore.AddEvent"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AuthenticationController-Refresh-cfb53bfdcb8d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthenticationController | `Refresh` |
| RefreshSessionCommandHandler | `Handle` |
| SessionActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthenticationController
    participant P2 as RefreshSessionCommandHandler
    participant P3 as SessionActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Refresh
    P1->>P2: Handle
    P2->>P3: Event
    P3->>P4: AddEvent
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/auth/logout

Action: `Logout`.

### Overview

Thực hiện thao tác `Logout` của `AuthenticationController`. Luồng được xử lý bởi `LogoutCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/logout` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/logout` |
| URL Gateway | `http://localhost:5001/iam/api/auth/logout` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/logout HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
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

![Activity Diagram](diagrams/AuthenticationController-Logout-3d027703feec-activity.svg)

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
    N3["AuthenticationController.Logout"]
    N2 --> N3
    N4["LogoutCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/AuthenticationController-Logout-3d027703feec-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthenticationController | `Logout` |
| LogoutCommandHandler | `Handle` |
| SessionActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthenticationController
    participant P2 as LogoutCommandHandler
    participant P3 as SessionActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Logout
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

## 5. POST /api/auth/logout-all

Action: `LogoutAll`.

### Overview

Thực hiện thao tác `LogoutAll` của `AuthenticationController`. Luồng được xử lý bởi `LogoutAllCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/logout-all` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/logout-all` |
| URL Gateway | `http://localhost:5001/iam/api/auth/logout-all` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/logout-all HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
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

![Activity Diagram](diagrams/AuthenticationController-LogoutAll-cad8eebdf45c-activity.svg)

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
    N3["AuthenticationController.LogoutAll"]
    N2 --> N3
    N4["LogoutAllCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/AuthenticationController-LogoutAll-cad8eebdf45c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthenticationController | `LogoutAll` |
| LogoutAllCommandHandler | `Handle` |
| SessionActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthenticationController
    participant P2 as LogoutAllCommandHandler
    participant P3 as SessionActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST LogoutAll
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
