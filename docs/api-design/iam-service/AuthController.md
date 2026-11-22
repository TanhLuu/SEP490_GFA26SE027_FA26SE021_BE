# AuthController

IAM — tài khoản và phân quyền.
Đăng ký tài khoản, xác minh email và khôi phục mật khẩu.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/auth/register` | `Register` | [Chi tiết](#1-post-apiauthregister) |
| 2 | `POST` | `/api/auth/verify-email` | `Verify` | [Chi tiết](#2-post-apiauthverify-email) |
| 3 | `POST` | `/api/auth/resend-verification` | `Resend` | [Chi tiết](#3-post-apiauthresend-verification) |
| 4 | `POST` | `/api/auth/forgot-password` | `Forgot` | [Chi tiết](#4-post-apiauthforgot-password) |
| 5 | `POST` | `/api/auth/reset-password` | `Reset` | [Chi tiết](#5-post-apiauthreset-password) |

## 1. POST /api/auth/register

Action: `Register`.

### Overview

Thực hiện thao tác `Register` của `AuthController`. Luồng được xử lý bởi `RegisterAccountCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/register` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/register` |
| URL Gateway | `http://localhost:5001/iam/api/auth/register` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Rate-limit policy: `iam-public`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/register HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `RegisterRequest`:
```json
{
  "email": "user@example.com",
  "password": "Example#Password2026",
  "displayName": "Ví dụ",
  "phone": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `password` | Mật khẩu | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `phone` | Trường `Phone` của `RegisterRequest` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `RegisteredAccount` (ví dụ):
```json
{
  "accountId": "11111111-1111-4111-8111-111111111111",
  "email": "user@example.com",
  "displayName": "Ví dụ",
  "status": "ACTIVE",
  "onboardingRole": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `onboardingRole` | Trường `OnboardingRole` của `RegisteredAccount` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 429 | Rate limiting | Vượt policy rate limit |
| 400 | `INVALID_DISPLAY_NAME` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_EMAIL` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PHONE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PASSWORD_REQUIRES_DIGIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_LOWERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_NON_ALPHANUMERIC` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_UPPERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_SHORT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_DISPLAY_NAME",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AuthController-Register-5afd1a2fe7f9-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthController.Register"]
    N1 --> N2
    N3["RegisterAccountCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["AccountActions.AddToken"]
    N4 --> N5
    N6["AccountLifecycleStore.AddToken"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/AuthController-Register-5afd1a2fe7f9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthController | `Register` |
| RegisterAccountCommandHandler | `Handle` |
| AccountActions | `AddToken` |
| AccountLifecycleStore | `AddToken` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthController
    participant P2 as RegisterAccountCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Register
    P1->>P2: Handle
    P2->>P3: AddToken
    P3->>P4: AddToken
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 2. POST /api/auth/verify-email

Action: `Verify`.

### Overview

Thực hiện thao tác `Verify` của `AuthController`. Luồng được xử lý bởi `VerifyEmailCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/verify-email` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/verify-email` |
| URL Gateway | `http://localhost:5001/iam/api/auth/verify-email` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Rate-limit policy: `iam-public`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/verify-email HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `VerifyEmailRequest`:
```json
{
  "email": "user@example.com",
  "code": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `code` | Mã. The 6-digit code from the verification email. | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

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
| 400 | `INVALID_VERIFICATION_CODE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_VERIFICATION_CODE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_VERIFICATION_CODE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_VERIFICATION_CODE",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AuthController-Verify-c98e96627590-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthController.Verify"]
    N1 --> N2
    N3["VerifyEmailCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/AuthController-Verify-c98e96627590-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthController | `Verify` |
| VerifyEmailCommandHandler | `Handle` |
| AccountActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthController
    participant P2 as VerifyEmailCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Verify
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

## 3. POST /api/auth/resend-verification

Action: `Resend`.

### Overview

Thực hiện thao tác `Resend` của `AuthController`. Luồng được xử lý bởi `ResendVerificationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/resend-verification` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/resend-verification` |
| URL Gateway | `http://localhost:5001/iam/api/auth/resend-verification` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 202 |
| Response | JSON / DTO |

Rate-limit policy: `iam-public`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/resend-verification HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `EmailRequest`:
```json
{
  "email": "user@example.com"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |

### Response sample

Schema `` (ví dụ):
```json
{
  "message": "If the account is eligible, verification instructions will be sent."
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `message` | Trường `message` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"If the account is eligible, verification instructions will be sent."` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 429 | Rate limiting | Vượt policy rate limit |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "The request could not be completed.",
  "code": "ACCOUNT_CONFLICT",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AuthController-Resend-2a6c5ccd12d1-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthController.Resend"]
    N1 --> N2
    N3["ResendVerificationCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["AccountActions.AddToken"]
    N4 --> N5
    N6["AccountLifecycleStore.AddToken"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 202"]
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

![Sequence Diagram](diagrams/AuthController-Resend-2a6c5ccd12d1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthController | `Resend` |
| ResendVerificationCommandHandler | `Handle` |
| AccountActions | `AddToken` |
| AccountLifecycleStore | `AddToken` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthController
    participant P2 as ResendVerificationCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Resend
    P1->>P2: Handle
    P2->>P3: AddToken
    P3->>P4: AddToken
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 202
```

</details>

## 4. POST /api/auth/forgot-password

Action: `Forgot`.

### Overview

Thực hiện thao tác `Forgot` của `AuthController`. Luồng được xử lý bởi `ForgotPasswordCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/forgot-password` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/forgot-password` |
| URL Gateway | `http://localhost:5001/iam/api/auth/forgot-password` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 202 |
| Response | JSON / DTO |

Rate-limit policy: `iam-public`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/forgot-password HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `EmailRequest`:
```json
{
  "email": "user@example.com"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |

### Response sample

Schema `` (ví dụ):
```json
{
  "message": "If the account is eligible, verification instructions will be sent."
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `message` | Trường `message` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"If the account is eligible, verification instructions will be sent."` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 429 | Rate limiting | Vượt policy rate limit |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "The request could not be completed.",
  "code": "ACCOUNT_CONFLICT",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AuthController-Forgot-be6b5e77b5b9-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthController.Forgot"]
    N1 --> N2
    N3["ForgotPasswordCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["AccountActions.AddToken"]
    N4 --> N5
    N6["AccountLifecycleStore.AddToken"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 202"]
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

![Sequence Diagram](diagrams/AuthController-Forgot-be6b5e77b5b9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthController | `Forgot` |
| ForgotPasswordCommandHandler | `Handle` |
| AccountActions | `AddToken` |
| AccountLifecycleStore | `AddToken` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthController
    participant P2 as ForgotPasswordCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Forgot
    P1->>P2: Handle
    P2->>P3: AddToken
    P3->>P4: AddToken
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 202
```

</details>

## 5. POST /api/auth/reset-password

Action: `Reset`.

### Overview

Thực hiện thao tác `Reset` của `AuthController`. Luồng được xử lý bởi `ResetPasswordCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/reset-password` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/reset-password` |
| URL Gateway | `http://localhost:5001/iam/api/auth/reset-password` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Rate-limit policy: `iam-public`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/reset-password HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `ResetPasswordRequest`:
```json
{
  "email": "user@example.com",
  "code": "EXAMPLE",
  "newPassword": "Example#Password2026"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `code` | Mã. The 6-digit code from the password reset email. | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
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
| 400 | `INVALID_VERIFICATION_CODE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_VERIFICATION_CODE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_VERIFICATION_CODE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_DIGIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_LOWERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_NON_ALPHANUMERIC` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_REQUIRES_UPPERCASE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PASSWORD_TOO_SHORT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/AuthController-Reset-7eb130865587-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["AuthController.Reset"]
    N1 --> N2
    N3["ResetPasswordCommandHandler.Handle"]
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

![Sequence Diagram](diagrams/AuthController-Reset-7eb130865587-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AuthController | `Reset` |
| ResetPasswordCommandHandler | `Handle` |
| AccountActions | `Event` |
| AccountLifecycleStore | `AddEvent` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AuthController
    participant P2 as ResetPasswordCommandHandler
    participant P3 as AccountActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reset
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
