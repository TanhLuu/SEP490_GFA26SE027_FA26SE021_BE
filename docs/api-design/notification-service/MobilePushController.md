# MobilePushController

Notification — email, thông báo và push.
Cấu hình push và đăng ký/thu hồi thiết bị cho tài khoản hiện tại.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/notifications/me/push-configuration` | `Configuration` | [Chi tiết](#1-get-apinotificationsmepush-configuration) |
| 2 | `POST` | `/api/notifications/me/push-devices` | `Register` | [Chi tiết](#2-post-apinotificationsmepush-devices) |
| 3 | `DELETE` | `/api/notifications/me/push-devices/{deviceId}` | `Revoke` | [Chi tiết](#3-delete-apinotificationsmepush-devicesdeviceid) |
| 4 | `DELETE` | `/api/notifications/me/push-devices` | `RevokeAll` | [Chi tiết](#4-delete-apinotificationsmepush-devices) |

## 1. GET /api/notifications/me/push-configuration

Action: `Configuration`.

### Overview

Đọc/tra cứu thao tác `Configuration` của `MobilePushController`. Luồng được xử lý bởi `GetPushConfigurationQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/notifications/me/push-configuration` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/push-configuration` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/push-configuration` |
| Xác thực / permission | Yêu cầu xác thực; policy: `MobileBusinessPush` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
GET /api/notifications/me/push-configuration HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `boolean` (ví dụ):
```json
false
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/MobilePushController-Configuration-6ab5f35ea60d-activity.svg)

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
    N3["MobilePushController.Configuration"]
    N2 --> N3
    N4["GetPushConfigurationQueryHandler.Handle"]
    N3 --> N4
    N5["ServerFcmConfiguration.GetStateAsync"]
    N4 --> N5
    N6["Trả HTTP 200"]
    N5 --> N6
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N6 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/MobilePushController-Configuration-6ab5f35ea60d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MobilePushController | `Configuration` |
| GetPushConfigurationQueryHandler | `Handle` |
| ServerFcmConfiguration | `GetStateAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MobilePushController
    participant P2 as GetPushConfigurationQueryHandler
    participant P3 as ServerFcmConfiguration
    P0->>P1: GET Configuration
    P1->>P2: Handle
    P2->>P3: GetStateAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/notifications/me/push-devices

Action: `Register`.

### Overview

Thực hiện thao tác `Register` của `MobilePushController`. Luồng được xử lý bởi `RegisterPushDeviceCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/notifications/me/push-devices` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/push-devices` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/push-devices` |
| Xác thực / permission | Yêu cầu xác thực; policy: `MobileBusinessPush` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Rate-limit policy: `notification-mobile-device-registration`.
Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
POST /api/notifications/me/push-devices HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `RegisterPushDeviceRequest`:
```json
{
  "installationId": "Ví dụ",
  "previousDeviceId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `installationId` | Trường `InstallationId` của `RegisterPushDeviceRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previousDeviceId` | Trường `PreviousDeviceId` của `RegisterPushDeviceRequest` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PushDeviceRegistration` (ví dụ):
```json
{
  "deviceId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deviceId` | ID thiết bị | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 429 | Rate limiting | Vượt policy rate limit |
| 400 | `INVALID_PUSH_DEVICE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `PUSH_DEVICE_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MOBILE_PUSH_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PUSH_DEVICE",
  "code": "INVALID_PUSH_DEVICE"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MobilePushController-Register-cfac63796a64-activity.svg)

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
    N3["MobilePushController.Register"]
    N2 --> N3
    N4["RegisterPushDeviceCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MobilePushDeviceStore.RegisterAsync"]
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

![Sequence Diagram](diagrams/MobilePushController-Register-cfac63796a64-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MobilePushController | `Register` |
| RegisterPushDeviceCommandHandler | `Handle` |
| MobilePushDeviceStore | `RegisterAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MobilePushController
    participant P2 as RegisterPushDeviceCommandHandler
    participant P3 as MobilePushDeviceStore
    participant P4 as PostgreSQL
    P0->>P1: POST Register
    P1->>P2: Handle
    P2->>P3: RegisterAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. DELETE /api/notifications/me/push-devices/{deviceId}

Action: `Revoke`.

### Overview

Xóa/thu hồi thao tác `Revoke` của `MobilePushController`. Luồng được xử lý bởi `RevokePushDevicesCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/notifications/me/push-devices/{deviceId:guid}` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/push-devices/{deviceId}` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/push-devices/{deviceId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `MobileBusinessPush` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
DELETE /api/notifications/me/push-devices/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5701
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `deviceId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/notifications/me/push-devices/{deviceId:guid}` |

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
| 400 | `INVALID_PUSH_DEVICE` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PUSH_DEVICE",
  "code": "INVALID_PUSH_DEVICE"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MobilePushController-Revoke-c082dbeed8a8-activity.svg)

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
    N3["MobilePushController.Revoke"]
    N2 --> N3
    N4["RevokePushDevicesCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MobilePushDeviceStore.RevokeAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/MobilePushController-Revoke-c082dbeed8a8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MobilePushController | `Revoke` |
| RevokePushDevicesCommandHandler | `Handle` |
| MobilePushDeviceStore | `RevokeAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MobilePushController
    participant P2 as RevokePushDevicesCommandHandler
    participant P3 as MobilePushDeviceStore
    participant P4 as PostgreSQL
    P0->>P1: DELETE Revoke
    P1->>P2: Handle
    P2->>P3: RevokeAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 4. DELETE /api/notifications/me/push-devices

Action: `RevokeAll`.

### Overview

Xóa/thu hồi thao tác `RevokeAll` của `MobilePushController`. Luồng được xử lý bởi `RevokePushDevicesCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/notifications/me/push-devices` |
| URL service (Compose Development) | `http://localhost:5701/api/notifications/me/push-devices` |
| URL Gateway | `http://localhost:5001/notification/api/notifications/me/push-devices` |
| Xác thực / permission | Yêu cầu xác thực; policy: `MobileBusinessPush` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
DELETE /api/notifications/me/push-devices HTTP/1.1
Host: localhost:5701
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
| 400 | `INVALID_PUSH_DEVICE` | Thông tin yêu cầu không hợp lệ. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PUSH_DEVICE",
  "code": "INVALID_PUSH_DEVICE"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MobilePushController-RevokeAll-596908eb71a6-activity.svg)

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
    N3["MobilePushController.RevokeAll"]
    N2 --> N3
    N4["RevokePushDevicesCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MobilePushDeviceStore.RevokeAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/MobilePushController-RevokeAll-596908eb71a6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MobilePushController | `RevokeAll` |
| RevokePushDevicesCommandHandler | `Handle` |
| MobilePushDeviceStore | `RevokeAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MobilePushController
    participant P2 as RevokePushDevicesCommandHandler
    participant P3 as MobilePushDeviceStore
    participant P4 as PostgreSQL
    P0->>P1: DELETE RevokeAll
    P1->>P2: Handle
    P2->>P3: RevokeAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
