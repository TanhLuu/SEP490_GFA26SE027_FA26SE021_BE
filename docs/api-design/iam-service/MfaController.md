# MfaController

IAM — tài khoản và phân quyền.
Nhóm API `MfaController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/auth/mfa/verify` | `Verify` | [Chi tiết](#1-post-apiauthmfaverify) |
| 2 | `POST` | `/api/auth/mfa/recovery` | `Recovery` | [Chi tiết](#2-post-apiauthmfarecovery) |
| 3 | `POST` | `/api/auth/mfa/enroll/totp/setup` | `Setup` | [Chi tiết](#3-post-apiauthmfaenrolltotpsetup) |
| 4 | `POST` | `/api/auth/mfa/enroll/totp/confirm` | `Confirm` | [Chi tiết](#4-post-apiauthmfaenrolltotpconfirm) |

## 1. POST /api/auth/mfa/verify

Action: `Verify`.

### Overview

Thực hiện thao tác `Verify` của `MfaController`. Luồng được xử lý bởi `VerifyMfaLoginCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/mfa/verify` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/mfa/verify` |
| URL Gateway | `http://localhost:5001/iam/api/auth/mfa/verify` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/mfa/verify HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `MfaChallengeRequest`:
```json
{
  "challengeToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "code": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `challengeToken` | Trường `ChallengeToken` của `MfaChallengeRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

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
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_ALREADY_COMPLETED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REPLAYED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_INVALID_CODE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_RECOVERY_CODE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MfaController-Verify-ef927bac49e7-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["MfaController.Verify"]
    N1 --> N2
    N3["VerifyMfaLoginCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["MfaActions.Promote"]
    N4 --> N5
    N6["SessionTokenIssuer.Issue"]
    N5 --> N6
    N7["AuthenticationStore.Add"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MfaController-Verify-ef927bac49e7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MfaController | `Verify` |
| VerifyMfaLoginCommandHandler | `Handle` |
| MfaActions | `Promote` |
| SessionTokenIssuer | `Issue` |
| AuthenticationStore | `Add` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MfaController
    participant P2 as VerifyMfaLoginCommandHandler
    participant P3 as MfaActions
    participant P4 as SessionTokenIssuer
    participant P5 as AuthenticationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Verify
    P1->>P2: Handle
    P2->>P3: Promote
    P3->>P4: Issue
    P4->>P5: Add
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/auth/mfa/recovery

Action: `Recovery`.

### Overview

Thực hiện thao tác `Recovery` của `MfaController`. Luồng được xử lý bởi `VerifyMfaRecoveryCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/mfa/recovery` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/mfa/recovery` |
| URL Gateway | `http://localhost:5001/iam/api/auth/mfa/recovery` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/mfa/recovery HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `MfaRecoveryRequest`:
```json
{
  "challengeToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "recoveryCode": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `challengeToken` | Trường `ChallengeToken` của `MfaRecoveryRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `recoveryCode` | Trường `RecoveryCode` của `MfaRecoveryRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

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
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_ALREADY_COMPLETED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REPLAYED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_INVALID_CODE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_NOT_ENABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_RECOVERY_CODE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MfaController-Recovery-530eab16bd09-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["MfaController.Recovery"]
    N1 --> N2
    N3["VerifyMfaRecoveryCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["MfaActions.Promote"]
    N4 --> N5
    N6["SessionTokenIssuer.Issue"]
    N5 --> N6
    N7["AuthenticationStore.Add"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MfaController-Recovery-530eab16bd09-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MfaController | `Recovery` |
| VerifyMfaRecoveryCommandHandler | `Handle` |
| MfaActions | `Promote` |
| SessionTokenIssuer | `Issue` |
| AuthenticationStore | `Add` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MfaController
    participant P2 as VerifyMfaRecoveryCommandHandler
    participant P3 as MfaActions
    participant P4 as SessionTokenIssuer
    participant P5 as AuthenticationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Recovery
    P1->>P2: Handle
    P2->>P3: Promote
    P3->>P4: Issue
    P4->>P5: Add
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/auth/mfa/enroll/totp/setup

Action: `Setup`.

### Overview

Thực hiện thao tác `Setup` của `MfaController`. Luồng được xử lý bởi `SetupMfaEnrollmentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/mfa/enroll/totp/setup` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/mfa/enroll/totp/setup` |
| URL Gateway | `http://localhost:5001/iam/api/auth/mfa/enroll/totp/setup` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/mfa/enroll/totp/setup HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `MfaEnrollRequest`:
```json
{
  "challengeToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `challengeToken` | Trường `ChallengeToken` của `MfaEnrollRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |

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
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MfaController-Setup-6bd48fa58a6e-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["MfaController.Setup"]
    N1 --> N2
    N3["SetupMfaEnrollmentCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["MfaActions.Run"]
    N4 --> N5
    N6["AccountLifecycleStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/MfaController-Setup-6bd48fa58a6e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MfaController | `Setup` |
| SetupMfaEnrollmentCommandHandler | `Handle` |
| MfaActions | `Run` |
| AccountLifecycleStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MfaController
    participant P2 as SetupMfaEnrollmentCommandHandler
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

## 4. POST /api/auth/mfa/enroll/totp/confirm

Action: `Confirm`.

### Overview

Thực hiện thao tác `Confirm` của `MfaController`. Luồng được xử lý bởi `ConfirmMfaEnrollmentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/auth/mfa/enroll/totp/confirm` |
| URL service (Compose Development) | `http://localhost:5101/api/auth/mfa/enroll/totp/confirm` |
| URL Gateway | `http://localhost:5001/iam/api/auth/mfa/enroll/totp/confirm` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `iam-mfa`.
Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/auth/mfa/enroll/totp/confirm HTTP/1.1
Host: localhost:5101
Accept: application/json
Content-Type: application/json
```

Body `request` — `MfaEnrollConfirmRequest`:
```json
{
  "challengeToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
  "factorId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `challengeToken` | Trường `ChallengeToken` của `MfaEnrollConfirmRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `factorId` | Trường `FactorId` của `MfaEnrollConfirmRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Response sample

Schema `MfaEnrollmentResult` (ví dụ):
```json
{
  "tokens": {
    "accessToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
    "refreshToken": "EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE",
    "tokenType": "Bearer",
    "accessTokenExpiresAt": "2026-11-22T09:00:00+07:00",
    "refreshTokenExpiresAt": "2026-11-22T09:00:00+07:00",
    "sessionId": "11111111-1111-4111-8111-111111111111"
  },
  "recoveryCodes": [
    "EXAMPLE"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tokens` | Trường `Tokens` của `MfaEnrollmentResult` | `TokenPair` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `tokens.accessToken` | Access token | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `tokens.refreshToken` | Refresh token | `string` | Bắt buộc | Xem Validation | `"EXAMPLE_TOKEN_REPLACE_WITH_RUNTIME_VALUE"` |
| `tokens.tokenType` | Loại token | `string` | Không nullable theo kiểu | Xem Validation | `"Bearer"` |
| `tokens.accessTokenExpiresAt` | Hạn access token | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `tokens.refreshTokenExpiresAt` | Hạn refresh token | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `tokens.sessionId` | ID phiên truy cập | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `recoveryCodes` | Trường `RecoveryCodes` của `MfaEnrollmentResult` | `array<string>` | Bắt buộc | Xem Validation | `["EXAMPLE"]` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 429 | Rate limiting | Vượt policy rate limit |
| 401 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_ALREADY_COMPLETED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CHALLENGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_CODE_REPLAYED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `MFA_INVALID_CODE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `MFA_SETUP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/MfaController-Confirm-cc9f797fd026-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["MfaController.Confirm"]
    N1 --> N2
    N3["ConfirmMfaEnrollmentCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["MfaActions.Promote"]
    N4 --> N5
    N6["SessionTokenIssuer.Issue"]
    N5 --> N6
    N7["AuthenticationStore.Add"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MfaController-Confirm-cc9f797fd026-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MfaController | `Confirm` |
| ConfirmMfaEnrollmentCommandHandler | `Handle` |
| MfaActions | `Promote` |
| SessionTokenIssuer | `Issue` |
| AuthenticationStore | `Add` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MfaController
    participant P2 as ConfirmMfaEnrollmentCommandHandler
    participant P3 as MfaActions
    participant P4 as SessionTokenIssuer
    participant P5 as AuthenticationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Confirm
    P1->>P2: Handle
    P2->>P3: Promote
    P3->>P4: Issue
    P4->>P5: Add
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
