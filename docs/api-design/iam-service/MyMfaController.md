# MyMfaController

IAM — tài khoản và phân quyền.
Nhóm API `MyMfaController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/accounts/me/mfa` | `Status` | [Chi tiết](#1-get-apiaccountsmemfa) |
| 2 | `POST` | `/api/accounts/me/mfa/totp/setup` | `Setup` | [Chi tiết](#2-post-apiaccountsmemfatotpsetup) |
| 3 | `POST` | `/api/accounts/me/mfa/totp/confirm` | `Confirm` | [Chi tiết](#3-post-apiaccountsmemfatotpconfirm) |
| 4 | `POST` | `/api/accounts/me/mfa/totp/reset` | `Reset` | [Chi tiết](#4-post-apiaccountsmemfatotpreset) |
| 5 | `POST` | `/api/accounts/me/mfa/totp/reset/confirm` | `ConfirmReset` | [Chi tiết](#5-post-apiaccountsmemfatotpresetconfirm) |
| 6 | `POST` | `/api/accounts/me/mfa/recovery-codes/regenerate` | `Regenerate` | [Chi tiết](#6-post-apiaccountsmemfarecovery-codesregenerate) |
| 7 | `POST` | `/api/accounts/me/step-up` | `StepUp` | [Chi tiết](#7-post-apiaccountsmestep-up) |
| 8 | `POST` | `/api/accounts/me/mfa/reverify` | `Reverify` | [Chi tiết](#8-post-apiaccountsmemfareverify) |
| 9 | `DELETE` | `/api/accounts/me/mfa/totp` | `Disable` | [Chi tiết](#9-delete-apiaccountsmemfatotp) |

## 1. GET /api/accounts/me/mfa

Action: `Status`.

### Overview

Đọc/tra cứu thao tác `Status` của `MyMfaController`. Luồng được xử lý bởi `GetMfaStatusQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/accounts/me/mfa` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
GET /api/accounts/me/mfa HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MfaStatus` (ví dụ):
```json
{
  "enabled": true,
  "factorType": null,
  "verifiedAt": null,
  "recoveryCodesRemaining": 1,
  "requiredByPolicy": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `enabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `factorType` | Trường `FactorType` của `MfaStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `verifiedAt` | Trường `VerifiedAt` của `MfaStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `recoveryCodesRemaining` | Trường `RecoveryCodesRemaining` của `MfaStatus` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `requiredByPolicy` | Trường `RequiredByPolicy` của `MfaStatus` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "IamException",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-Status-3e1576cdd6cf-activity.svg)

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
    N3["MyMfaController.Status"]
    N2 --> N3
    N4["GetMfaStatusQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-Status-3e1576cdd6cf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `Status` |
| GetMfaStatusQueryHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as GetMfaStatusQueryHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: GET Status
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/accounts/me/mfa/totp/setup

Action: `Setup`.

### Overview

Thực hiện thao tác `Setup` của `MyMfaController`. Luồng được xử lý bởi `SetupTotpCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/mfa/totp/setup` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa/totp/setup` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa/totp/setup` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/mfa/totp/setup HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `MfaPasswordRequest`:
```json
{
  "currentPassword": "Example#Password2026"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `currentPassword` | Trường `CurrentPassword` của `MfaPasswordRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |

### Response sample

Schema `MfaSetupResult` (ví dụ):
```json
{
  "factorId": "11111111-1111-4111-8111-111111111111",
  "manualKey": "Ví dụ",
  "otpauthUri": "https://example.com",
  "issuer": "Ví dụ",
  "accountName": "Ví dụ",
  "digits": 1,
  "period": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `factorId` | Trường `FactorId` của `MfaSetupResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `manualKey` | Trường `ManualKey` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"Ví dụ"` |
| `otpauthUri` | Trường `OtpauthUri` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"https://example.com"` |
| `issuer` | Trường `Issuer` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"Ví dụ"` |
| `accountName` | Trường `AccountName` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"Ví dụ"` |
| `digits` | Trường `Digits` của `MfaSetupResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `period` | Trường `Period` của `MfaSetupResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_REAUTHENTICATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `MFA_ALREADY_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "CURRENT_PASSWORD_INVALID",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-Setup-dabb7123eada-activity.svg)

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
    N3["MyMfaController.Setup"]
    N2 --> N3
    N4["SetupTotpCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-Setup-dabb7123eada-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `Setup` |
| SetupTotpCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as SetupTotpCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Setup
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/accounts/me/mfa/totp/confirm

Action: `Confirm`.

### Overview

Thực hiện thao tác `Confirm` của `MyMfaController`. Luồng được xử lý bởi `ConfirmTotpCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/mfa/totp/confirm` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa/totp/confirm` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa/totp/confirm` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/mfa/totp/confirm HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `MfaConfirmRequest`:
```json
{
  "factorId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `factorId` | Trường `FactorId` của `MfaConfirmRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Response sample

Schema `MfaRecoveryResult` (ví dụ):
```json
{
  "recoveryCodes": [
    "EXAMPLE"
  ],
  "requiresReauthentication": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `recoveryCodes` | Trường `RecoveryCodes` của `MfaRecoveryResult` | `array<string>` | Bắt buộc | Xem Validation | `["EXAMPLE"]` |
| `requiresReauthentication` | Trường `RequiresReauthentication` của `MfaRecoveryResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REPLAYED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_INVALID_CODE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_REAUTHENTICATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `MFA_SETUP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `MFA_ALREADY_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | MFA secret could not be decrypted. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "IamException",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-Confirm-e79ce1232aaa-activity.svg)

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
    N3["MyMfaController.Confirm"]
    N2 --> N3
    N4["ConfirmTotpCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-Confirm-e79ce1232aaa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `Confirm` |
| ConfirmTotpCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as ConfirmTotpCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Confirm
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/accounts/me/mfa/totp/reset

Action: `Reset`.

### Overview

Thực hiện thao tác `Reset` của `MyMfaController`. Luồng được xử lý bởi `SetupTotpCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/mfa/totp/reset` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa/totp/reset` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa/totp/reset` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/mfa/totp/reset HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `MfaPasswordRequest`:
```json
{
  "currentPassword": "Example#Password2026"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `currentPassword` | Trường `CurrentPassword` của `MfaPasswordRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |

### Response sample

Schema `MfaSetupResult` (ví dụ):
```json
{
  "factorId": "11111111-1111-4111-8111-111111111111",
  "manualKey": "Ví dụ",
  "otpauthUri": "https://example.com",
  "issuer": "Ví dụ",
  "accountName": "Ví dụ",
  "digits": 1,
  "period": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `factorId` | Trường `FactorId` của `MfaSetupResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `manualKey` | Trường `ManualKey` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"Ví dụ"` |
| `otpauthUri` | Trường `OtpauthUri` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"https://example.com"` |
| `issuer` | Trường `Issuer` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"Ví dụ"` |
| `accountName` | Trường `AccountName` của `MfaSetupResult` | `string` | Bắt buộc | Xem Validation | `"Ví dụ"` |
| `digits` | Trường `Digits` của `MfaSetupResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `period` | Trường `Period` của `MfaSetupResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_REAUTHENTICATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `MFA_ALREADY_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "CURRENT_PASSWORD_INVALID",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-Reset-1878afed08a0-activity.svg)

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
    N3["MyMfaController.Reset"]
    N2 --> N3
    N4["SetupTotpCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-Reset-1878afed08a0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `Reset` |
| SetupTotpCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as SetupTotpCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reset
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/accounts/me/mfa/totp/reset/confirm

Action: `ConfirmReset`.

### Overview

Thực hiện thao tác `ConfirmReset` của `MyMfaController`. Luồng được xử lý bởi `ConfirmTotpCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/mfa/totp/reset/confirm` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa/totp/reset/confirm` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa/totp/reset/confirm` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/mfa/totp/reset/confirm HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `MfaConfirmRequest`:
```json
{
  "factorId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `factorId` | Trường `FactorId` của `MfaConfirmRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Response sample

Schema `MfaRecoveryResult` (ví dụ):
```json
{
  "recoveryCodes": [
    "EXAMPLE"
  ],
  "requiresReauthentication": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `recoveryCodes` | Trường `RecoveryCodes` của `MfaRecoveryResult` | `array<string>` | Bắt buộc | Xem Validation | `["EXAMPLE"]` |
| `requiresReauthentication` | Trường `RequiresReauthentication` của `MfaRecoveryResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REPLAYED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_INVALID_CODE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_REAUTHENTICATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `MFA_SETUP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| 409 | `MFA_ALREADY_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | MFA secret could not be decrypted. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "IamException",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-ConfirmReset-347d6f88663e-activity.svg)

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
    N3["MyMfaController.ConfirmReset"]
    N2 --> N3
    N4["ConfirmTotpCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-ConfirmReset-347d6f88663e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `ConfirmReset` |
| ConfirmTotpCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as ConfirmTotpCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST ConfirmReset
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/accounts/me/mfa/recovery-codes/regenerate

Action: `Regenerate`.

### Overview

Thực hiện thao tác `Regenerate` của `MyMfaController`. Luồng được xử lý bởi `RegenerateRecoveryCodesCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/mfa/recovery-codes/regenerate` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa/recovery-codes/regenerate` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa/recovery-codes/regenerate` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/mfa/recovery-codes/regenerate HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `MfaPasswordRequest`:
```json
{
  "currentPassword": "Example#Password2026"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `currentPassword` | Trường `CurrentPassword` của `MfaPasswordRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |

### Response sample

Schema `MfaRecoveryResult` (ví dụ):
```json
{
  "recoveryCodes": [
    "EXAMPLE"
  ],
  "requiresReauthentication": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `recoveryCodes` | Trường `RecoveryCodes` của `MfaRecoveryResult` | `array<string>` | Bắt buộc | Xem Validation | `["EXAMPLE"]` |
| `requiresReauthentication` | Trường `RequiresReauthentication` của `MfaRecoveryResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_REAUTHENTICATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "CURRENT_PASSWORD_INVALID",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-Regenerate-f408e518499a-activity.svg)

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
    N3["MyMfaController.Regenerate"]
    N2 --> N3
    N4["RegenerateRecoveryCodesCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-Regenerate-f408e518499a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `Regenerate` |
| RegenerateRecoveryCodesCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as RegenerateRecoveryCodesCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Regenerate
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/accounts/me/step-up

Action: `StepUp`.

### Overview

Mục đích: Proof for another service that the caller just re-entered the password (and MFA code); valid 5 minutes, one purpose.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/step-up` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/step-up` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/step-up` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/step-up HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `StepUpRequest`:
```json
{
  "purpose": "Ví dụ",
  "currentPassword": "Example#Password2026",
  "code": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `purpose` | Trường `Purpose` của `StepUpRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `currentPassword` | Trường `CurrentPassword` của `StepUpRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |
| `code` | Mã | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `StepUpResult` (ví dụ):
```json
{
  "token": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "expiresAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `token` | Trường `Token` của `StepUpResult` | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `expiresAt` | Trường `ExpiresAt` của `StepUpResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 400 | `STEP_UP_PURPOSE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REPLAYED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `MFA_INVALID_CODE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| Theo middleware | `CryptographicException` | MFA secret could not be decrypted. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "STEP_UP_PURPOSE_INVALID",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-StepUp-9dcb1146486c-activity.svg)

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
    N3["MyMfaController.StepUp"]
    N2 --> N3
    N4["IssueStepUpCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-StepUp-9dcb1146486c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `StepUp` |
| IssueStepUpCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as IssueStepUpCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST StepUp
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/accounts/me/mfa/reverify

Action: `Reverify`.

### Overview

Thực hiện thao tác `Reverify` của `MyMfaController`. Luồng được xử lý bởi `ReverifyMfaCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/accounts/me/mfa/reverify` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa/reverify` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa/reverify` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/accounts/me/mfa/reverify HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `MfaCodeRequest`:
```json
{
  "code": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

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
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REPLAYED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_INVALID_CODE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |
| Theo middleware | `CryptographicException` | MFA secret could not be decrypted. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "IamException",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-Reverify-cf739e374359-activity.svg)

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
    N3["MyMfaController.Reverify"]
    N2 --> N3
    N4["ReverifyMfaCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-Reverify-cf739e374359-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `Reverify` |
| ReverifyMfaCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as ReverifyMfaCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reverify
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 9. DELETE /api/accounts/me/mfa/totp

Action: `Disable`.

### Overview

Xóa/thu hồi thao tác `Disable` của `MyMfaController`. Luồng được xử lý bởi `DisableTotpCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/accounts/me/mfa/totp` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/mfa/totp` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/mfa/totp` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
DELETE /api/accounts/me/mfa/totp HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `MfaPasswordRequest`:
```json
{
  "currentPassword": "Example#Password2026"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `currentPassword` | Trường `CurrentPassword` của `MfaPasswordRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Example#Password2026"` |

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
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `CURRENT_PASSWORD_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_REAUTHENTICATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MFA_REQUIRED_BY_POLICY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EMAIL_ALREADY_REGISTERED` | Email đã được đăng ký. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "The request could not be completed.",
  "code": "CURRENT_PASSWORD_INVALID",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MyMfaController-Disable-a017766393a4-activity.svg)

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
    N3["MyMfaController.Disable"]
    N2 --> N3
    N4["DisableTotpCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MfaActions.Run"]
    N5 --> N6
    N7["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MyMfaController-Disable-a017766393a4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MyMfaController | `Disable` |
| DisableTotpCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MyMfaController
    participant P2 as DisableTotpCommandHandler
    participant P3 as MfaActions
    participant P4 as AccountLifecycleStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE Disable
    P1->>P2: Handle
    P2->>P3: Run
    P3->>P4: TransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
