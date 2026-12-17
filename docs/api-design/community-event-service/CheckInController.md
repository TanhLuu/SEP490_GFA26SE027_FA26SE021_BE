# CheckInController

Community-Event — nội dung và sự kiện.
Nhóm API `CheckInController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/check-in/venue-code` | `VenueCode` | [Chi tiết](#1-get-apitenantstenantideventseventidcheck-invenue-code) |
| 2 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/check-in/venue` | `Venue` | [Chi tiết](#2-post-apitenantstenantideventseventidcheck-invenue) |
| 3 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/check-in/manual` | `Manual` | [Chi tiết](#3-post-apitenantstenantideventseventidregistrationsregistrationidcheck-inmanual) |
| 4 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/attendance` | `List` | [Chi tiết](#4-get-apitenantstenantideventseventidattendance) |
| 5 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/registrations/me/attendance` | `Mine` | [Chi tiết](#5-get-apitenantstenantideventseventidregistrationsmeattendance) |
| 6 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/attendance/registrations` | `Registrations` | [Chi tiết](#6-get-apitenantstenantideventseventidattendanceregistrations) |
| 7 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/check-in/manual/{attendanceId}/revoke` | `RevokeManual` | [Chi tiết](#7-hủy-điểm-danh-thủ-công) |

## 1. GET /api/tenants/{tenantId}/events/{eventId}/check-in/venue-code

Action: `VenueCode`.

### Overview

Mục đích: Staff display: the rotating venue QR of the event (re-read every window).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/check-in/venue-code` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/check-in/venue-code` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/check-in/venue-code` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/check-in/venue-code HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/check-in/venue-code` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/check-in/venue-code` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VenueCodeDto` (ví dụ):
```json
{
  "code": "EXAMPLE",
  "expiresAt": "2026-11-22T09:00:00+07:00",
  "refreshAfterSeconds": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `expiresAt` | Trường `ExpiresAt` của `VenueCodeDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `refreshAfterSeconds` | Trường `RefreshAfterSeconds` của `VenueCodeDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Venue check-in is not configured. |
| Theo middleware | `EventStateException` | Check-in is unavailable. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CheckInController-VenueCode-396183c394ac-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["CheckInController.VenueCode"]
    N1 --> N2
    N3["GetVenueCodeQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/CheckInController-VenueCode-396183c394ac-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CheckInController | `VenueCode` |
| GetVenueCodeQueryHandler | `Handle` |
| EventStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CheckInController
    participant P2 as GetVenueCodeQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET VenueCode
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/tenants/{tenantId}/events/{eventId}/check-in/venue

Action: `Venue`.

### Overview

Mục đích: The registered participant scans the venue QR: checks in the caller's own registration.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/check-in/venue` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/check-in/venue` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/check-in/venue` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/check-in/venue HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/check-in/venue` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/check-in/venue` |

Body `request` — `VenueCheckInRequest`:
```json
{
  "code": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Response sample

Schema `CheckInReceipt` (ví dụ):
```json
{
  "accepted": true,
  "checkedInAt": "2026-11-22T09:00:00+07:00",
  "duplicate": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accepted` | Trường `Accepted` của `CheckInReceipt` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `checkedInAt` | Trường `CheckedInAt` của `CheckInReceipt` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `duplicate` | Trường `Duplicate` của `CheckInReceipt` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Venue check-in is not configured. |
| Theo middleware | `EventStateException` | Check-in is unavailable. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Registration is closed. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CheckInController-Venue-f01c16c55265-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["CheckInController.Venue"]
    N1 --> N2
    N3["VenueCheckInCommandHandler.WithEventLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["PromoteEventWaitlistCommandHandler.Handle"]
    N4 --> N5
    N6["EventStore.OccupiedAsync"]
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

![Sequence Diagram](diagrams/CheckInController-Venue-f01c16c55265-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CheckInController | `Venue` |
| VenueCheckInCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CheckInController
    participant P2 as VenueCheckInCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: POST Venue
    P1->>P2: WithEventLockAsync
    P2->>P3: Handle
    P3->>P4: OccupiedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/check-in/manual

Action: `Manual`.

### Overview

Thực hiện thao tác `Manual` của `CheckInController`. Luồng được xử lý bởi `ManualCheckInCommand`.

Lần điểm danh thủ công đầu tiên gửi thông báo `EVENT_REGISTRATION_UPDATED` cho tài khoản của đăng ký ("Hiệp hội đã điểm danh doanh nghiệp lúc …"); điểm danh lặp lại không gửi thêm.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/check-in/manual` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/check-in/manual` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/check-in/manual` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations/11111111-1111-4111-8111-111111111111/check-in/manual HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/check-in/manual` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/check-in/manual` |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/check-in/manual` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `CheckInReceipt` (ví dụ):
```json
{
  "accepted": true,
  "checkedInAt": "2026-11-22T09:00:00+07:00",
  "duplicate": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accepted` | Trường `Accepted` của `CheckInReceipt` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `checkedInAt` | Trường `CheckedInAt` của `CheckInReceipt` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `duplicate` | Trường `Duplicate` của `CheckInReceipt` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Check-in is unavailable. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Registration is closed. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CheckInController-Manual-662c4682404c-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["CheckInController.Manual"]
    N1 --> N2
    N3["ManualCheckInCommandHandler.WithEventLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["PromoteEventWaitlistCommandHandler.Handle"]
    N4 --> N5
    N6["EventStore.OccupiedAsync"]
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

![Sequence Diagram](diagrams/CheckInController-Manual-662c4682404c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CheckInController | `Manual` |
| ManualCheckInCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CheckInController
    participant P2 as ManualCheckInCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: POST Manual
    P1->>P2: WithEventLockAsync
    P2->>P3: Handle
    P3->>P4: OccupiedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/tenants/{tenantId}/events/{eventId}/attendance

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `CheckInController`. Luồng được xử lý bởi `GetEventAttendanceQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/attendance` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/attendance` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/attendance` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/attendance?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/attendance` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/attendance` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `method` | query | `string` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "attendanceId": "11111111-1111-4111-8111-111111111111",
      "eventId": "11111111-1111-4111-8111-111111111111",
      "registrationId": "11111111-1111-4111-8111-111111111111",
      "checkedInAt": "2026-11-22T09:00:00+07:00",
      "method": "QR",
      "checkedInByAccountId": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AttendanceDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].attendanceId` | Trường `AttendanceId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].registrationId` | Trường `RegistrationId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].checkedInAt` | Trường `CheckedInAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].method` | Trường `Method` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `QR`, `MANUAL`, `OFFLINE_SYNC` | `"QR"` |
| `items[].checkedInByAccountId` | Trường `CheckedInByAccountId` của `PageResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CheckInController-List-cd8d7e77d320-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["CheckInController.List"]
    N1 --> N2
    N3["GetEventAttendanceQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/CheckInController-List-cd8d7e77d320-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CheckInController | `List` |
| GetEventAttendanceQueryHandler | `Handle` |
| EventStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CheckInController
    participant P2 as GetEventAttendanceQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/tenants/{tenantId}/events/{eventId}/registrations/me/attendance

Action: `Mine`.

### Overview

Đọc/tra cứu thao tác `Mine` của `CheckInController`. Luồng được xử lý bởi `GetMyAttendanceQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me/attendance` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations/me/attendance` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations/me/attendance` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations/me/attendance HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me/attendance` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me/attendance` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AttendanceDto` (ví dụ):
```json
{
  "attendanceId": "11111111-1111-4111-8111-111111111111",
  "eventId": "11111111-1111-4111-8111-111111111111",
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "checkedInAt": "2026-11-22T09:00:00+07:00",
  "method": "QR",
  "checkedInByAccountId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `attendanceId` | Trường `AttendanceId` của `AttendanceDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registrationId` | Trường `RegistrationId` của `AttendanceDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `checkedInAt` | Trường `CheckedInAt` của `AttendanceDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `method` | Trường `Method` của `AttendanceDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `QR`, `MANUAL`, `OFFLINE_SYNC` | `"QR"` |
| `checkedInByAccountId` | Trường `CheckedInByAccountId` của `AttendanceDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CheckInController-Mine-5bcfc4452ea9-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["CheckInController.Mine"]
    N1 --> N2
    N3["GetMyAttendanceQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/CheckInController-Mine-5bcfc4452ea9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CheckInController | `Mine` |
| GetMyAttendanceQueryHandler | `Handle` |
| EventStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CheckInController
    participant P2 as GetMyAttendanceQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET Mine
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. GET /api/tenants/{tenantId}/events/{eventId}/attendance/registrations

Action: `Registrations`.

### Overview

Đọc/tra cứu thao tác `Registrations` của `CheckInController`. Luồng được xử lý bởi `GetCheckInRegistrationsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/attendance/registrations` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/attendance/registrations` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/attendance/registrations` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/attendance/registrations?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/attendance/registrations` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/attendance/registrations` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `status` | query | `string` | Default: `null` | Xem Validation |
| `checkedIn` | query | `boolean` | Default: `null` | Xem Validation |
| `accountId` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `companyId` | query | `string (GUID)` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "registrationId": "11111111-1111-4111-8111-111111111111",
      "accountId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "registrationStatus": "PENDING_PAYMENT",
      "checkedIn": false,
      "checkedInAt": null,
      "method": null,
      "companyName": null,
      "accountName": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<RegistrationCheckInDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].registrationId` | Trường `RegistrationId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].registrationStatus` | Trường `RegistrationStatus` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `"PENDING_PAYMENT"` |
| `items[].checkedIn` | Trường `CheckedIn` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].checkedInAt` | Trường `CheckedInAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].method` | Trường `Method` của `PageResult` | `enum (string)` | Cho phép null | Giá trị: `QR`, `MANUAL`, `OFFLINE_SYNC` | `null` |
| `items[].companyName` | Trường `CompanyName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].accountName` | Trường `AccountName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CheckInController-Registrations-56b1656fe010-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["CheckInController.Registrations"]
    N1 --> N2
    N3["GetCheckInRegistrationsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/CheckInController-Registrations-56b1656fe010-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CheckInController | `Registrations` |
| GetCheckInRegistrationsQueryHandler | `Handle` |
| EventStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CheckInController
    participant P2 as GetCheckInRegistrationsQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET Registrations
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. Hủy điểm danh thủ công

Danh sách đăng ký ở mục 6 trả thêm `attendanceId` của lượt còn hiệu lực. Riêng quản trị hiệp hội nhận thêm `revocations` gồm thời điểm điểm danh, thời điểm hủy và lý do từng lần hủy.

`POST /api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/check-in/manual/{attendanceId}/revoke`

```json
{ "reason": "Điểm danh nhầm doanh nghiệp" }
```

Chỉ quản trị hiệp hội có quyền điểm danh được hủy lượt thủ công đang có hiệu lực trong thời gian sự kiện diễn ra. Đăng ký phải còn được xác nhận. Lý do bắt buộc, tối đa 500 ký tự.

- HTTP 204 khi hủy thành công. Hệ thống giữ lịch sử, gửi thông báo cho người đăng ký và cho phép điểm danh lại khi đủ điều kiện.
- HTTP 400 nếu lý do không hợp lệ, 403 nếu thiếu quyền, 404 nếu không có sự kiện hoặc đăng ký.
- HTTP 409 nếu lượt không còn khớp, phương thức khác thủ công hoặc đã ngoài thời gian cho phép. Tải lại danh sách trước khi thao tác tiếp.
