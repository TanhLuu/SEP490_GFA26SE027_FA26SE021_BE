# EmailConfigurationController

Notification — email, thông báo và push.
Nhóm API `EmailConfigurationController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/email-configuration` | `Get` | [Chi tiết](#1-get-apiadminemail-configuration) |
| 2 | `PUT` | `/api/admin/email-configuration` | `Save` | [Chi tiết](#2-put-apiadminemail-configuration) |
| 3 | `POST` | `/api/admin/email-configuration/activate` | `Activate` | [Chi tiết](#3-post-apiadminemail-configurationactivate) |
| 4 | `POST` | `/api/admin/email-configuration/deactivate` | `Deactivate` | [Chi tiết](#4-post-apiadminemail-configurationdeactivate) |
| 5 | `POST` | `/api/admin/email-configuration/test` | `Test` | [Chi tiết](#5-post-apiadminemail-configurationtest) |

## 1. GET /api/admin/email-configuration

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `EmailConfigurationController`. Luồng được xử lý bởi `GetEmailConfigurationQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/email-configuration` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-configuration` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-configuration` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/email-configuration HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ConfigurationState` (ví dụ):
```json
{
  "configured": false,
  "configuration": {
    "emailConfigurationId": "11111111-1111-4111-8111-111111111111",
    "notificationProviderId": "11111111-1111-4111-8111-111111111111",
    "providerCode": "EXAMPLE",
    "smtpHost": "Ví dụ",
    "smtpPort": 1,
    "securityMode": "NONE",
    "authType": "NONE",
    "username": null,
    "credentialConfigured": false,
    "fromEmail": "user@example.com",
    "fromDisplayName": "Ví dụ",
    "replyToEmail": null,
    "status": "ACTIVE",
    "isDefault": false,
    "version": 1,
    "createdByAccountId": "11111111-1111-4111-8111-111111111111",
    "updatedByAccountId": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00"
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configured` | Trường `Configured` của `ConfigurationState` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `configuration` | Trường `Configuration` của `ConfigurationState` | `EmailConfigurationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `configuration.emailConfigurationId` | Trường `EmailConfigurationId` của `ConfigurationState` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.notificationProviderId` | Trường `NotificationProviderId` của `ConfigurationState` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.smtpHost` | Trường `SmtpHost` của `ConfigurationState` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.smtpPort` | Trường `SmtpPort` của `ConfigurationState` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.securityMode` | Trường `SecurityMode` của `ConfigurationState` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `SSL_TLS`, `STARTTLS` | `"NONE"` |
| `configuration.authType` | Trường `AuthType` của `ConfigurationState` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `USER_PASSWORD`, `APP_PASSWORD`, `OAUTH2` | `"NONE"` |
| `configuration.username` | Trường `Username` của `ConfigurationState` | `string` | Cho phép null | Xem Validation | `null` |
| `configuration.credentialConfigured` | Trường `CredentialConfigured` của `ConfigurationState` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `configuration.fromEmail` | Trường `FromEmail` của `ConfigurationState` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `configuration.fromDisplayName` | Trường `FromDisplayName` của `ConfigurationState` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.replyToEmail` | Trường `ReplyToEmail` của `ConfigurationState` | `string` | Cho phép null | Xem Validation | `null` |
| `configuration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `configuration.isDefault` | Trường `IsDefault` của `ConfigurationState` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `configuration.version` | Trường `Version` của `ConfigurationState` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.createdByAccountId` | Trường `CreatedByAccountId` của `ConfigurationState` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.updatedByAccountId` | Trường `UpdatedByAccountId` của `ConfigurationState` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `configuration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/EmailConfigurationController-Get-6a5c56aa1dab-activity.svg)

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
    N3["EmailConfigurationController.Get"]
    N2 --> N3
    N4["GetEmailConfigurationQueryHandler.Handle"]
    N3 --> N4
    N5["EmailConfigurationStore.CurrentAsync"]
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

![Sequence Diagram](diagrams/EmailConfigurationController-Get-6a5c56aa1dab-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailConfigurationController | `Get` |
| GetEmailConfigurationQueryHandler | `Handle` |
| EmailConfigurationStore | `CurrentAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailConfigurationController
    participant P2 as GetEmailConfigurationQueryHandler
    participant P3 as EmailConfigurationStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: CurrentAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. PUT /api/admin/email-configuration

Action: `Save`.

### Overview

Cập nhật thao tác `Save` của `EmailConfigurationController`. Luồng được xử lý bởi `SaveConfigurationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/email-configuration` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-configuration` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-configuration` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/email-configuration HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `SaveEmailConfiguration`:
```json
{
  "notificationProviderId": null,
  "version": null,
  "smtpHost": "Ví dụ",
  "smtpPort": 1,
  "securityMode": "NONE",
  "authType": "NONE",
  "username": null,
  "credential": null,
  "fromEmail": "user@example.com",
  "fromDisplayName": "Ví dụ",
  "replyToEmail": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `notificationProviderId` | Trường `NotificationProviderId` của `SaveEmailConfiguration` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `SaveEmailConfiguration` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `smtpHost` | Trường `SmtpHost` của `SaveEmailConfiguration` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `smtpPort` | Trường `SmtpPort` của `SaveEmailConfiguration` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `securityMode` | Trường `SecurityMode` của `SaveEmailConfiguration` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `SSL_TLS`, `STARTTLS` | `"NONE"` |
| `authType` | Trường `AuthType` của `SaveEmailConfiguration` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `USER_PASSWORD`, `APP_PASSWORD`, `OAUTH2` | `"NONE"` |
| `username` | Trường `Username` của `SaveEmailConfiguration` | `string` | Cho phép null | Xem Validation | `null` |
| `credential` | Trường `Credential` của `SaveEmailConfiguration` | `string` | Cho phép null | Xem Validation | `null` |
| `fromEmail` | Trường `FromEmail` của `SaveEmailConfiguration` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `fromDisplayName` | Trường `FromDisplayName` của `SaveEmailConfiguration` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `replyToEmail` | Trường `ReplyToEmail` của `SaveEmailConfiguration` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `EmailConfigurationView` (ví dụ):
```json
{
  "emailConfigurationId": "11111111-1111-4111-8111-111111111111",
  "notificationProviderId": "11111111-1111-4111-8111-111111111111",
  "providerCode": "EXAMPLE",
  "smtpHost": "Ví dụ",
  "smtpPort": 1,
  "securityMode": "NONE",
  "authType": "NONE",
  "username": null,
  "credentialConfigured": false,
  "fromEmail": "user@example.com",
  "fromDisplayName": "Ví dụ",
  "replyToEmail": null,
  "status": "ACTIVE",
  "isDefault": false,
  "version": 1,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "updatedByAccountId": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `emailConfigurationId` | Trường `EmailConfigurationId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `notificationProviderId` | Trường `NotificationProviderId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `smtpHost` | Trường `SmtpHost` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `smtpPort` | Trường `SmtpPort` của `EmailConfigurationView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `securityMode` | Trường `SecurityMode` của `EmailConfigurationView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `SSL_TLS`, `STARTTLS` | `"NONE"` |
| `authType` | Trường `AuthType` của `EmailConfigurationView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `USER_PASSWORD`, `APP_PASSWORD`, `OAUTH2` | `"NONE"` |
| `username` | Trường `Username` của `EmailConfigurationView` | `string` | Cho phép null | Xem Validation | `null` |
| `credentialConfigured` | Trường `CredentialConfigured` của `EmailConfigurationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `fromEmail` | Trường `FromEmail` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `fromDisplayName` | Trường `FromDisplayName` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `replyToEmail` | Trường `ReplyToEmail` của `EmailConfigurationView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `isDefault` | Trường `IsDefault` của `EmailConfigurationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `version` | Trường `Version` của `EmailConfigurationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `updatedByAccountId` | Trường `UpdatedByAccountId` của `EmailConfigurationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_CREDENTIAL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `EMAIL_PROVIDER_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `CREDENTIAL_ENCRYPTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "EMAIL_CONFIGURATION_INVALID",
  "code": "EMAIL_CONFIGURATION_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EmailConfigurationController-Save-dc697f0f142d-activity.svg)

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
    N3["EmailConfigurationController.Save"]
    N2 --> N3
    N4["SaveConfigurationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EmailConfigurationStore.InLockAsync"]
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

![Sequence Diagram](diagrams/EmailConfigurationController-Save-dc697f0f142d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailConfigurationController | `Save` |
| SaveConfigurationCommandHandler | `Handle` |
| EmailConfigurationStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailConfigurationController
    participant P2 as SaveConfigurationCommandHandler
    participant P3 as EmailConfigurationStore
    participant P4 as PostgreSQL
    P0->>P1: PUT Save
    P1->>P2: Handle
    P2->>P3: InLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/admin/email-configuration/activate

Action: `Activate`.

### Overview

Thực hiện thao tác `Activate` của `EmailConfigurationController`. Luồng được xử lý bởi `SetConfigurationActiveCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/email-configuration/activate` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-configuration/activate` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-configuration/activate` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/email-configuration/activate HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `ConfigurationVersion`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `ConfigurationVersion` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `EmailConfigurationView` (ví dụ):
```json
{
  "emailConfigurationId": "11111111-1111-4111-8111-111111111111",
  "notificationProviderId": "11111111-1111-4111-8111-111111111111",
  "providerCode": "EXAMPLE",
  "smtpHost": "Ví dụ",
  "smtpPort": 1,
  "securityMode": "NONE",
  "authType": "NONE",
  "username": null,
  "credentialConfigured": false,
  "fromEmail": "user@example.com",
  "fromDisplayName": "Ví dụ",
  "replyToEmail": null,
  "status": "ACTIVE",
  "isDefault": false,
  "version": 1,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "updatedByAccountId": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `emailConfigurationId` | Trường `EmailConfigurationId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `notificationProviderId` | Trường `NotificationProviderId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `smtpHost` | Trường `SmtpHost` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `smtpPort` | Trường `SmtpPort` của `EmailConfigurationView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `securityMode` | Trường `SecurityMode` của `EmailConfigurationView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `SSL_TLS`, `STARTTLS` | `"NONE"` |
| `authType` | Trường `AuthType` của `EmailConfigurationView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `USER_PASSWORD`, `APP_PASSWORD`, `OAUTH2` | `"NONE"` |
| `username` | Trường `Username` của `EmailConfigurationView` | `string` | Cho phép null | Xem Validation | `null` |
| `credentialConfigured` | Trường `CredentialConfigured` của `EmailConfigurationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `fromEmail` | Trường `FromEmail` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `fromDisplayName` | Trường `FromDisplayName` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `replyToEmail` | Trường `ReplyToEmail` của `EmailConfigurationView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `isDefault` | Trường `IsDefault` của `EmailConfigurationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `version` | Trường `Version` của `EmailConfigurationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `updatedByAccountId` | Trường `UpdatedByAccountId` của `EmailConfigurationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_CREDENTIAL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `EMAIL_CONFIGURATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "EMAIL_CONFIGURATION_INVALID",
  "code": "EMAIL_CONFIGURATION_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EmailConfigurationController-Activate-68a491e44741-activity.svg)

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
    N3["EmailConfigurationController.Activate"]
    N2 --> N3
    N4["SetConfigurationActiveCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EmailConfigurationStore.InLockAsync"]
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

![Sequence Diagram](diagrams/EmailConfigurationController-Activate-68a491e44741-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailConfigurationController | `Activate` |
| SetConfigurationActiveCommandHandler | `Handle` |
| EmailConfigurationStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailConfigurationController
    participant P2 as SetConfigurationActiveCommandHandler
    participant P3 as EmailConfigurationStore
    participant P4 as PostgreSQL
    P0->>P1: POST Activate
    P1->>P2: Handle
    P2->>P3: InLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/admin/email-configuration/deactivate

Action: `Deactivate`.

### Overview

Thực hiện thao tác `Deactivate` của `EmailConfigurationController`. Luồng được xử lý bởi `SetConfigurationActiveCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/email-configuration/deactivate` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-configuration/deactivate` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-configuration/deactivate` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/email-configuration/deactivate HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `ConfigurationVersion`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `ConfigurationVersion` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `EmailConfigurationView` (ví dụ):
```json
{
  "emailConfigurationId": "11111111-1111-4111-8111-111111111111",
  "notificationProviderId": "11111111-1111-4111-8111-111111111111",
  "providerCode": "EXAMPLE",
  "smtpHost": "Ví dụ",
  "smtpPort": 1,
  "securityMode": "NONE",
  "authType": "NONE",
  "username": null,
  "credentialConfigured": false,
  "fromEmail": "user@example.com",
  "fromDisplayName": "Ví dụ",
  "replyToEmail": null,
  "status": "ACTIVE",
  "isDefault": false,
  "version": 1,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "updatedByAccountId": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `emailConfigurationId` | Trường `EmailConfigurationId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `notificationProviderId` | Trường `NotificationProviderId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `smtpHost` | Trường `SmtpHost` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `smtpPort` | Trường `SmtpPort` của `EmailConfigurationView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `securityMode` | Trường `SecurityMode` của `EmailConfigurationView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `SSL_TLS`, `STARTTLS` | `"NONE"` |
| `authType` | Trường `AuthType` của `EmailConfigurationView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `USER_PASSWORD`, `APP_PASSWORD`, `OAUTH2` | `"NONE"` |
| `username` | Trường `Username` của `EmailConfigurationView` | `string` | Cho phép null | Xem Validation | `null` |
| `credentialConfigured` | Trường `CredentialConfigured` của `EmailConfigurationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `fromEmail` | Trường `FromEmail` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `fromDisplayName` | Trường `FromDisplayName` của `EmailConfigurationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `replyToEmail` | Trường `ReplyToEmail` của `EmailConfigurationView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `isDefault` | Trường `IsDefault` của `EmailConfigurationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `version` | Trường `Version` của `EmailConfigurationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EmailConfigurationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `updatedByAccountId` | Trường `UpdatedByAccountId` của `EmailConfigurationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `EMAIL_CREDENTIAL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `EMAIL_CONFIGURATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "EMAIL_CONFIGURATION_INVALID",
  "code": "EMAIL_CONFIGURATION_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EmailConfigurationController-Deactivate-b043de9b7f72-activity.svg)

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
    N3["EmailConfigurationController.Deactivate"]
    N2 --> N3
    N4["SetConfigurationActiveCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EmailConfigurationStore.InLockAsync"]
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

![Sequence Diagram](diagrams/EmailConfigurationController-Deactivate-b043de9b7f72-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailConfigurationController | `Deactivate` |
| SetConfigurationActiveCommandHandler | `Handle` |
| EmailConfigurationStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailConfigurationController
    participant P2 as SetConfigurationActiveCommandHandler
    participant P3 as EmailConfigurationStore
    participant P4 as PostgreSQL
    P0->>P1: POST Deactivate
    P1->>P2: Handle
    P2->>P3: InLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/admin/email-configuration/test

Action: `Test`.

### Overview

Thực hiện thao tác `Test` của `EmailConfigurationController`. Luồng được xử lý bởi `TestConfigurationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/email-configuration/test` |
| URL service (Compose Development) | `http://localhost:5701/api/admin/email-configuration/test` |
| URL Gateway | `http://localhost:5001/notification/api/admin/email-configuration/test` |
| Xác thực / permission | Yêu cầu xác thực; policy: `PlatformSuperAdmin` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `notification-smtp-test`.

### Request sample

```http
POST /api/admin/email-configuration/test HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ValidationView` (ví dụ):
```json
{
  "configurationValid": false,
  "connectionVerified": false,
  "status": "ACTIVE",
  "errors": [
    "Ví dụ"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configurationValid` | Trường `ConfigurationValid` của `ValidationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `connectionVerified` | Trường `ConnectionVerified` của `ValidationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `errors` | Trường `Errors` của `ValidationView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 400 | `EMAIL_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `CREDENTIAL_ENCRYPTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `CryptographicException` | Invalid credential envelope. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "EMAIL_CONFIGURATION_INVALID",
  "code": "EMAIL_CONFIGURATION_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EmailConfigurationController-Test-3f82f37866c9-activity.svg)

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
    N3["EmailConfigurationController.Test"]
    N2 --> N3
    N4["TestConfigurationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MailKitEmailTransport.VerifyAsync"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/EmailConfigurationController-Test-3f82f37866c9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EmailConfigurationController | `Test` |
| TestConfigurationCommandHandler | `Handle` |
| MailKitEmailTransport | `VerifyAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EmailConfigurationController
    participant P2 as TestConfigurationCommandHandler
    participant P3 as MailKitEmailTransport
    P0->>P1: POST Test
    P1->>P2: Handle
    P2->>P3: VerifyAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
