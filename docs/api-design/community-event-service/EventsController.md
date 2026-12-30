# EventsController

Community-Event — nội dung và sự kiện.
Nhóm API `EventsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/events/quota-usage` | `QuotaUsage` | [Chi tiết](#1-get-apitenantstenantideventsquota-usage) |
| 2 | `POST` | `/api/tenants/{tenantId}/events` | `Create` | [Chi tiết](#2-post-apitenantstenantidevents) |
| 3 | `GET` | `/api/tenants/{tenantId}/events` | `List` | [Chi tiết](#3-get-apitenantstenantidevents) |
| 4 | `GET` | `/api/tenants/{tenantId}/events/{eventId}` | `Get` | [Chi tiết](#4-get-apitenantstenantideventseventid) |
| 5 | `PUT` | `/api/tenants/{tenantId}/events/{eventId}` | `Update` | [Chi tiết](#5-put-apitenantstenantideventseventid) |
| 6 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/publish` | `Publish` | [Chi tiết](#6-post-apitenantstenantideventseventidpublish) |
| 7 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/close` | `Close` | [Chi tiết](#7-post-apitenantstenantideventseventidclose) |
| 8 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/cancel` | `Cancel` | [Chi tiết](#8-post-apitenantstenantideventseventidcancel) |
| 9 | `GET` | `/api/tenants/{tenantId}/events/available` | `Available` | [Chi tiết](#9-get-apitenantstenantideventsavailable) |
| 10 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/registrations` | `Register` | [Chi tiết](#10-post-apitenantstenantideventseventidregistrations) |
| 11 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/registrations/me` | `Mine` | [Chi tiết](#11-get-apitenantstenantideventseventidregistrationsme) |
| 12 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/registrations/me/cancel` | `CancelMine` | [Chi tiết](#12-post-apitenantstenantideventseventidregistrationsmecancel) |
| 13 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/registrations` | `Registrations` | [Chi tiết](#13-get-apitenantstenantideventseventidregistrations) |
| 14 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/fee-refunds` | `FeeRefunds` | [Chi tiết](#14-get-apitenantstenantideventseventidfee-refunds) |
| 15 | `GET` | `/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund-history` | `RefundHistory` | [Chi tiết](#15-get-apitenantstenantideventseventidregistrationsregistrationidrefund-history) |
| 16 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund` | `RecordRefund` | [Chi tiết](#16-post-apitenantstenantideventseventidregistrationsregistrationidrefund) |
| 17 | `POST` | `/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund/revoke` | `RevokeRefund` | [Chi tiết](#17-post-apitenantstenantideventseventidregistrationsregistrationidrefundrevoke) |

## 1. GET /api/tenants/{tenantId}/events/quota-usage

Action: `QuotaUsage`.

### Overview

Đọc/tra cứu thao tác `QuotaUsage` của `EventsController`. Luồng được xử lý bởi `GetEventQuotaUsageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/quota-usage` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/quota-usage` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/quota-usage` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/quota-usage HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/quota-usage` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EventQuotaUsage` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "usageValue": 1,
  "limitValue": null,
  "periodStart": "2026-11-22T09:00:00+07:00",
  "periodEnd": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `usageValue` | Trường `UsageValue` của `EventQuotaUsage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `limitValue` | Trường `LimitValue` của `EventQuotaUsage` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `periodStart` | Trường `PeriodStart` của `EventQuotaUsage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `periodEnd` | Trường `PeriodEnd` của `EventQuotaUsage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-QuotaUsage-f2579a5e8e97-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.QuotaUsage"]
    N1 --> N2
    N3["GetEventQuotaUsageQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.CountCreatedAsync"]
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

![Sequence Diagram](diagrams/EventsController-QuotaUsage-f2579a5e8e97-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `QuotaUsage` |
| GetEventQuotaUsageQueryHandler | `Handle` |
| EventStore | `CountCreatedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetEventQuotaUsageQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET QuotaUsage
    P1->>P2: Handle
    P2->>P3: CountCreatedAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/tenants/{tenantId}/events

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `EventsController`. Luồng được xử lý bởi `CreateEventCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events` |

Body `request` — `EventConfiguration`:
```json
{
  "title": "Ví dụ",
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "visibility": "PUBLIC",
  "paymentRequired": false,
  "capacity": 100,
  "registrationOpensAt": null,
  "registrationClosesAt": null,
  "description": null,
  "venueName": null,
  "addressText": null,
  "onlineUrl": null,
  "schedule": [
    {
      "title": "Ví dụ",
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "sortOrder": 1,
      "description": null
    }
  ],
  "feeAmount": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `EventConfiguration` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `startsAt` | Trường `StartsAt` của `EventConfiguration` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `EventConfiguration` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `visibility` | Trường `Visibility` của `EventConfiguration` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `paymentRequired` | Trường `PaymentRequired` của `EventConfiguration` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `capacity` | Trường `Capacity` của `EventConfiguration` | `integer` | Bắt buộc | Số nguyên dương | `100` |
| `registrationOpensAt` | Trường `RegistrationOpensAt` của `EventConfiguration` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registrationClosesAt` | Trường `RegistrationClosesAt` của `EventConfiguration` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `venueName` | Trường `VenueName` của `EventConfiguration` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `EventConfiguration` | `string` | Cho phép null | Xem Validation | `null` |
| `onlineUrl` | Trường `OnlineUrl` của `EventConfiguration` | `string` | Cho phép null | Xem Validation | `null` |
| `schedule` | Trường `Schedule` của `EventConfiguration` | `array<EventScheduleInput>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `schedule[].title` | Trường `Title` của `EventConfiguration` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `schedule[].startsAt` | Trường `StartsAt` của `EventConfiguration` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].endsAt` | Trường `EndsAt` của `EventConfiguration` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].sortOrder` | Trường `SortOrder` của `EventConfiguration` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `feeAmount` | Trường `FeeAmount` của `EventConfiguration` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `EventDto` (ví dụ):
```json
{
  "eventId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "visibility": "PUBLIC",
  "status": "PUBLISHED",
  "venueName": null,
  "addressText": null,
  "onlineUrl": null,
  "capacity": 100,
  "registrationOpensAt": null,
  "registrationClosesAt": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "paymentRequired": false,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "schedule": [
    {
      "scheduleItemId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "sortOrder": 1
    }
  ],
  "feeAmount": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `visibility` | Trường `Visibility` của `EventDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `venueName` | Trường `VenueName` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `onlineUrl` | Trường `OnlineUrl` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `capacity` | Trường `Capacity` của `EventDto` | `integer` | Cho phép null | Xem Validation | `100` |
| `registrationOpensAt` | Trường `RegistrationOpensAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registrationClosesAt` | Trường `RegistrationClosesAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `paymentRequired` | Trường `PaymentRequired` của `EventDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `EventDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `schedule` | Trường `Schedule` của `EventDto` | `array<EventScheduleDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `schedule[].scheduleItemId` | Trường `ScheduleItemId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `schedule[].title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `schedule[].startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].sortOrder` | Trường `SortOrder` của `EventDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `feeAmount` | Trường `FeeAmount` của `EventDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EVENT_CAPACITY_INVALID` | capacity |
| Theo middleware | `EVENT_SCHEDULE_INVALID` | schedule |
| Theo middleware | `EVENT_SCHEDULE_INVALID` | schedule |
| Theo middleware | `EVENT_TIME_INVALID` | endsAt |
| Theo middleware | `EVENT_URL_INVALID` | onlineUrl |
| Theo middleware | `EVENT_VISIBILITY_INVALID` | visibility |
| Theo middleware | `EventQuotaExceededException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Published configuration is immutable. |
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
| Theo middleware | `INVALID_EVENT_FEE` | feeAmount |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Create-a7245a006040-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Create"]
    N1 --> N2
    N3["CreateEventCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.InTenantLockAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/EventsController-Create-a7245a006040-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Create` |
| CreateEventCommandHandler | `Handle` |
| EventStore | `InTenantLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as CreateEventCommandHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: InTenantLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 3. GET /api/tenants/{tenantId}/events

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `EventsController`. Luồng được xử lý bởi `GetEventsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/events?page=1&pageSize=20&upcoming=false HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `status` | query | `string` | Default: `null` | Xem Validation |
| `upcoming` | query | `boolean` | Default: `false` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "eventId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "visibility": "PUBLIC",
      "status": "PUBLISHED",
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "paymentRequired": false,
      "venueName": null,
      "addressText": null,
      "registrationStatus": null,
      "capacity": 100,
      "registeredCount": 1,
      "feeAmount": null,
      "waitlistedCount": 1
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<EventSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].visibility` | Trường `Visibility` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `items[].startsAt` | Trường `StartsAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].endsAt` | Trường `EndsAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].paymentRequired` | Trường `PaymentRequired` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].venueName` | Trường `VenueName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].addressText` | Trường `AddressText` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].registrationStatus` | Trường `RegistrationStatus` của `PageResult` | `enum (string)` | Cho phép null | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `null` |
| `items[].capacity` | Trường `Capacity` của `PageResult` | `integer` | Cho phép null | Xem Validation | `100` |
| `items[].registeredCount` | Trường `RegisteredCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].feeAmount` | Trường `FeeAmount` của `PageResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].waitlistedCount` | Trường `WaitlistedCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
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

![Activity Diagram](diagrams/EventsController-List-14a0e6ff449f-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.List"]
    N1 --> N2
    N3["GetEventsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.ListAsync"]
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

![Sequence Diagram](diagrams/EventsController-List-14a0e6ff449f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `List` |
| GetEventsQueryHandler | `Handle` |
| EventStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetEventsQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/tenants/{tenantId}/events/{eventId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `EventsController`. Luồng được xử lý bởi `GetEventQuery`.

Với doanh nghiệp, `onlineUrl` chỉ được trả khi đăng ký của doanh nghiệp đã xác nhận (`CONFIRMED`); nếu sự kiện có đường dẫn trực tuyến mà chưa đủ điều kiện thì `onlineUrl = null` và `onlineUrlHidden = true`. Ban tổ chức luôn thấy đường dẫn.

Doanh nghiệp bị từ chối nhận 403 có `code`: `EVENT_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `EVENT_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động), `EVENT_MEMBERS_ONLY` (sự kiện dành cho hội viên). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EventDto` (ví dụ):
```json
{
  "eventId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "visibility": "PUBLIC",
  "status": "PUBLISHED",
  "venueName": null,
  "addressText": null,
  "onlineUrl": null,
  "capacity": 100,
  "registrationOpensAt": null,
  "registrationClosesAt": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "paymentRequired": false,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "schedule": [
    {
      "scheduleItemId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "sortOrder": 1
    }
  ],
  "feeAmount": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `visibility` | Trường `Visibility` của `EventDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `venueName` | Trường `VenueName` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `onlineUrl` | Trường `OnlineUrl` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `capacity` | Trường `Capacity` của `EventDto` | `integer` | Cho phép null | Xem Validation | `100` |
| `registrationOpensAt` | Trường `RegistrationOpensAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registrationClosesAt` | Trường `RegistrationClosesAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `paymentRequired` | Trường `PaymentRequired` của `EventDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `EventDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `schedule` | Trường `Schedule` của `EventDto` | `array<EventScheduleDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `schedule[].scheduleItemId` | Trường `ScheduleItemId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `schedule[].title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `schedule[].startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].sortOrder` | Trường `SortOrder` của `EventDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `feeAmount` | Trường `FeeAmount` của `EventDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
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
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Get-6cbfddff33d1-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Get"]
    N1 --> N2
    N3["GetEventQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/EventsController-Get-6cbfddff33d1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Get` |
| GetEventQueryHandler | `Handle` |
| EventStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetEventQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. PUT /api/tenants/{tenantId}/events/{eventId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `EventsController`. Luồng được xử lý bởi `UpdateEventCommand`.

Bản nháp sửa được mọi cấu hình. Sau khi công bố (`PUBLISHED`, `OPEN`, `CLOSED`), sự kiện vẫn sửa được nội dung, địa điểm, lịch trình và sức chứa (không thấp hơn số chỗ đã có người giữ) cho đến khi kết thúc; thời gian chỉ sửa được trước giờ bắt đầu; phí và đối tượng hiển thị giữ như đã công bố. Khi đổi thời gian hoặc địa điểm, mọi doanh nghiệp đang giữ chỗ hoặc trong danh sách chờ nhận thông báo `EVENT_REGISTRATION_UPDATED`.

Sự kiện `PUBLISHED` đã hẹn giờ mở đăng ký: xóa giờ mở (khi còn trước giờ bắt đầu và hạn đăng ký) sẽ mở đăng ký ngay. Sự kiện `PUBLISHED` cũ chưa từng hẹn giờ mở không tự mở; người quản lý chọn giờ mở đăng ký để worker mở.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
PUT /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}` |

Body `request` — `EventUpdateRequest`:
```json
{
  "version": 1,
  "configuration": {
    "title": "Ví dụ",
    "startsAt": "2026-11-22T09:00:00+07:00",
    "endsAt": "2026-11-22T09:00:00+07:00",
    "visibility": "PUBLIC",
    "paymentRequired": false,
    "capacity": 100,
    "registrationOpensAt": null,
    "registrationClosesAt": null,
    "description": null,
    "venueName": null,
    "addressText": null,
    "onlineUrl": null,
    "schedule": [
      {
        "title": "Ví dụ",
        "startsAt": "2026-11-22T09:00:00+07:00",
        "endsAt": "2026-11-22T09:00:00+07:00",
        "sortOrder": 1,
        "description": null
      }
    ],
    "feeAmount": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `EventUpdateRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration` | Trường `Configuration` của `EventUpdateRequest` | `EventConfiguration` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.title` | Trường `Title` của `EventUpdateRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.startsAt` | Trường `StartsAt` của `EventUpdateRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.endsAt` | Trường `EndsAt` của `EventUpdateRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.visibility` | Trường `Visibility` của `EventUpdateRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `configuration.paymentRequired` | Trường `PaymentRequired` của `EventUpdateRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `configuration.capacity` | Trường `Capacity` của `EventUpdateRequest` | `integer` | Bắt buộc | Số nguyên dương | `100` |
| `configuration.registrationOpensAt` | Trường `RegistrationOpensAt` của `EventUpdateRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.registrationClosesAt` | Trường `RegistrationClosesAt` của `EventUpdateRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `configuration.venueName` | Trường `VenueName` của `EventUpdateRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `configuration.addressText` | Trường `AddressText` của `EventUpdateRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `configuration.onlineUrl` | Trường `OnlineUrl` của `EventUpdateRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `configuration.schedule` | Trường `Schedule` của `EventUpdateRequest` | `array<EventScheduleInput>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `configuration.schedule[].title` | Trường `Title` của `EventUpdateRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.schedule[].startsAt` | Trường `StartsAt` của `EventUpdateRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.schedule[].endsAt` | Trường `EndsAt` của `EventUpdateRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.schedule[].sortOrder` | Trường `SortOrder` của `EventUpdateRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `configuration.feeAmount` | Trường `FeeAmount` của `EventUpdateRequest` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `EventDto` (ví dụ):
```json
{
  "eventId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "visibility": "PUBLIC",
  "status": "PUBLISHED",
  "venueName": null,
  "addressText": null,
  "onlineUrl": null,
  "capacity": 100,
  "registrationOpensAt": null,
  "registrationClosesAt": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "paymentRequired": false,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "schedule": [
    {
      "scheduleItemId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "sortOrder": 1
    }
  ],
  "feeAmount": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `visibility` | Trường `Visibility` của `EventDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `venueName` | Trường `VenueName` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `onlineUrl` | Trường `OnlineUrl` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `capacity` | Trường `Capacity` của `EventDto` | `integer` | Cho phép null | Xem Validation | `100` |
| `registrationOpensAt` | Trường `RegistrationOpensAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registrationClosesAt` | Trường `RegistrationClosesAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `paymentRequired` | Trường `PaymentRequired` của `EventDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `EventDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `schedule` | Trường `Schedule` của `EventDto` | `array<EventScheduleDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `schedule[].scheduleItemId` | Trường `ScheduleItemId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `schedule[].title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `schedule[].startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].sortOrder` | Trường `SortOrder` của `EventDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `feeAmount` | Trường `FeeAmount` của `EventDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 409 | `EVENT_PUBLISHED_TERMS_LOCKED` | Sự kiện đã công bố: không đổi phí hoặc đối tượng hiển thị. |
| 409 | `EVENT_STARTED_TIMES_LOCKED` | Sự kiện đã bắt đầu: không đổi thời gian. |
| 409 | `EVENT_REGISTRATION_TIMES_LOCKED` | Đăng ký đã đóng (`CLOSED`): không đổi giờ mở/đóng đăng ký; các thông tin khác vẫn sửa được. |
| 400 | `EVENT_CAPACITY_BELOW_TAKEN` | Sức chứa thấp hơn số chỗ đã có người giữ. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EVENT_CAPACITY_INVALID` | capacity |
| Theo middleware | `EVENT_SCHEDULE_INVALID` | schedule |
| Theo middleware | `EVENT_SCHEDULE_INVALID` | schedule |
| Theo middleware | `EVENT_TIME_INVALID` | endsAt |
| Theo middleware | `EVENT_URL_INVALID` | onlineUrl |
| Theo middleware | `EVENT_VISIBILITY_INVALID` | visibility |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Stale event version. |
| Theo middleware | `EventStateException` | Published configuration is immutable. |
| Theo middleware | `EventStateException` | Registration is closed. |
| Theo middleware | `INVALID_EVENT_FEE` | feeAmount |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Update-7c75eb52f298-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Update"]
    N1 --> N2
    N3["UpdateEventCommandHandler.WithEventLockAsync"]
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

![Sequence Diagram](diagrams/EventsController-Update-7c75eb52f298-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Update` |
| UpdateEventCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as UpdateEventCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: PUT Update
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

## 6. POST /api/tenants/{tenantId}/events/{eventId}/publish

Action: `Publish`.

### Overview

Thực hiện thao tác `Publish` của `EventsController`. Luồng được xử lý bởi `PublishEventCommand`.

Bản nháp có giờ bắt đầu đã qua không công bố được (`EVENT_TIME_INVALID`); giao diện gắn nhãn "Đã quá thời gian – cần sửa lại thời gian" và ẩn nút Công bố cho đến khi sửa thời gian. Không nhập `registrationOpensAt`: công bố mở đăng ký ngay (`DRAFT → OPEN`). Có `registrationOpensAt`: sự kiện ở `PUBLISHED` và worker tự mở đúng giờ; không có thao tác mở đăng ký thủ công. Hạn đóng đăng ký đã qua thì không công bố được (`EVENT_REGISTRATION_EXPIRED`). Sự kiện chưa mở đăng ký tự chuyển `CLOSED` khi bắt đầu; sự kiện tự `COMPLETED` khi kết thúc (không có thao tác kết thúc thủ công).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/publish` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/publish` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/publish` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `EVENT_TIME_INVALID` |
| `EVENT_LOCATION_REQUIRED` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/publish HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/publish` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/publish` |

Body `request` — `EventVersionRequest`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `EventVersionRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `EventDto` (ví dụ):
```json
{
  "eventId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "visibility": "PUBLIC",
  "status": "PUBLISHED",
  "venueName": null,
  "addressText": null,
  "onlineUrl": null,
  "capacity": 100,
  "registrationOpensAt": null,
  "registrationClosesAt": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "paymentRequired": false,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "schedule": [
    {
      "scheduleItemId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "sortOrder": 1
    }
  ],
  "feeAmount": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `visibility` | Trường `Visibility` của `EventDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `venueName` | Trường `VenueName` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `onlineUrl` | Trường `OnlineUrl` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `capacity` | Trường `Capacity` của `EventDto` | `integer` | Cho phép null | Xem Validation | `100` |
| `registrationOpensAt` | Trường `RegistrationOpensAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registrationClosesAt` | Trường `RegistrationClosesAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `paymentRequired` | Trường `PaymentRequired` của `EventDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `EventDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `schedule` | Trường `Schedule` của `EventDto` | `array<EventScheduleDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `schedule[].scheduleItemId` | Trường `ScheduleItemId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `schedule[].title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `schedule[].startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].sortOrder` | Trường `SortOrder` của `EventDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `feeAmount` | Trường `FeeAmount` của `EventDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `EVENT_REGISTRATION_EXPIRED` | Hạn đóng đăng ký đã qua; sửa giờ đóng đăng ký trước khi công bố. |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Stale event version. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Registration is closed. |
| Theo middleware | `INVALID_EVENT_FEE` | feeAmount |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Publish-bf461c9f7e2e-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Publish"]
    N1 --> N2
    N3["PublishEventCommandHandler.WithEventLockAsync"]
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

![Sequence Diagram](diagrams/EventsController-Publish-bf461c9f7e2e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Publish` |
| PublishEventCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as PublishEventCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: POST Publish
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

## 7. POST /api/tenants/{tenantId}/events/{eventId}/close

Action: `Close`.

### Overview

Thực hiện thao tác `Close` của `EventsController`. Luồng được xử lý bởi `CloseEventCommand`.

Khi đóng đăng ký (thủ công hoặc tự động lúc bắt đầu/hạn đăng ký), các đăng ký trong danh sách chờ kết thúc (`CANCELLED`) và doanh nghiệp nhận thông báo đã hết chỗ.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/close` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/close` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/close` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `EVENT_TIME_INVALID` |
| `EVENT_LOCATION_REQUIRED` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/close HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/close` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/close` |

Body `request` — `EventVersionRequest`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `EventVersionRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `EventDto` (ví dụ):
```json
{
  "eventId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "visibility": "PUBLIC",
  "status": "PUBLISHED",
  "venueName": null,
  "addressText": null,
  "onlineUrl": null,
  "capacity": 100,
  "registrationOpensAt": null,
  "registrationClosesAt": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "paymentRequired": false,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "schedule": [
    {
      "scheduleItemId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "sortOrder": 1
    }
  ],
  "feeAmount": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `visibility` | Trường `Visibility` của `EventDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `venueName` | Trường `VenueName` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `onlineUrl` | Trường `OnlineUrl` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `capacity` | Trường `Capacity` của `EventDto` | `integer` | Cho phép null | Xem Validation | `100` |
| `registrationOpensAt` | Trường `RegistrationOpensAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registrationClosesAt` | Trường `RegistrationClosesAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `paymentRequired` | Trường `PaymentRequired` của `EventDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `EventDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `schedule` | Trường `Schedule` của `EventDto` | `array<EventScheduleDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `schedule[].scheduleItemId` | Trường `ScheduleItemId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `schedule[].title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `schedule[].startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].sortOrder` | Trường `SortOrder` của `EventDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `feeAmount` | Trường `FeeAmount` của `EventDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Stale event version. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Registration is closed. |
| Theo middleware | `INVALID_EVENT_FEE` | feeAmount |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Close-db8afd683870-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Close"]
    N1 --> N2
    N3["CloseEventCommandHandler.WithEventLockAsync"]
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

![Sequence Diagram](diagrams/EventsController-Close-db8afd683870-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Close` |
| CloseEventCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as CloseEventCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: POST Close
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

## 8. POST /api/tenants/{tenantId}/events/{eventId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `EventsController`. Luồng được xử lý bởi `CancelEventCommand`.

Hiệp hội hủy được sự kiện ở trạng thái `DRAFT`, `PUBLISHED`, `OPEN` hoặc `CLOSED`, kể cả khi đã có người thanh toán phí. Với sự kiện có phí: mọi điều kiện hủy (trạng thái, lý do) được kiểm tra trước, sau đó hóa đơn chưa thanh toán mới bị hủy (đóng link PayOS) — lần hủy lỗi không làm thay đổi gì và gọi lại an toàn vì Billing bỏ qua yêu cầu hủy lặp lại của cùng sự kiện; khoản phí đã thanh toán đã vào tài khoản của hiệp hội và giữ nguyên, BizConnect không hoàn tiền. Sự kiện đã công bố phải có lý do hủy (`reason`); lý do được lưu (`cancellationReason`) và gửi kèm thông báo cho người đăng ký. Bản nháp hủy không cần lý do. Sau giờ bắt đầu, sự kiện đã có người điểm danh không hủy được (`EVENT_ALREADY_HELD`) mà chỉ kết thúc. Mọi đăng ký bị hủy và người đăng ký nhận thông báo.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/cancel` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/cancel` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |
| `EVENT_TIME_INVALID` |
| `EVENT_LOCATION_REQUIRED` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/cancel` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/cancel` |

Body `request` — `EventCancelRequest`:
```json
{
  "version": 1,
  "reason": "Diễn giả vắng mặt"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `EventCancelRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `reason` | Lý do hủy, gửi kèm thông báo cho người đăng ký | `string` | Bắt buộc khi sự kiện đã công bố | Tối đa 500 ký tự | `"Diễn giả vắng mặt"` |

### Response sample

Schema `EventDto` (ví dụ):
```json
{
  "eventId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "visibility": "PUBLIC",
  "status": "PUBLISHED",
  "venueName": null,
  "addressText": null,
  "onlineUrl": null,
  "capacity": 100,
  "registrationOpensAt": null,
  "registrationClosesAt": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "paymentRequired": false,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "schedule": [
    {
      "scheduleItemId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "sortOrder": 1
    }
  ],
  "feeAmount": null,
  "cancellationReason": "Diễn giả vắng mặt"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `visibility` | Trường `Visibility` của `EventDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `venueName` | Trường `VenueName` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `onlineUrl` | Trường `OnlineUrl` của `EventDto` | `string` | Cho phép null | Xem Validation | `null` |
| `capacity` | Trường `Capacity` của `EventDto` | `integer` | Cho phép null | Xem Validation | `100` |
| `registrationOpensAt` | Trường `RegistrationOpensAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registrationClosesAt` | Trường `RegistrationClosesAt` của `EventDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `paymentRequired` | Trường `PaymentRequired` của `EventDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `EventDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `schedule` | Trường `Schedule` của `EventDto` | `array<EventScheduleDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `schedule[].scheduleItemId` | Trường `ScheduleItemId` của `EventDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `schedule[].title` | Trường `Title` của `EventDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `schedule[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `schedule[].startsAt` | Trường `StartsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].endsAt` | Trường `EndsAt` của `EventDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `schedule[].sortOrder` | Trường `SortOrder` của `EventDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `feeAmount` | Trường `FeeAmount` của `EventDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `cancellationReason` | Lý do hủy sự kiện | `string` | Cho phép null | Tối đa 500 ký tự | `"Diễn giả vắng mặt"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 400 | `COMMUNITY_TEXT_INVALID` | Thiếu lý do khi hủy sự kiện đã công bố, hoặc lý do quá 500 ký tự. |
| 409 | `EVENT_ALREADY_HELD` | Sự kiện đã bắt đầu và có người điểm danh: không hủy được. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventPaymentConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Stale event version. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Registration is closed. |
| Theo middleware | `EventStateException` | Cancellation is closed. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_EVENT_FEE` | feeAmount |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Cancel-31da579f2f8a-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Cancel"]
    N1 --> N2
    N3["CancelEventCommandHandler.WithEventLockAsync"]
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

![Sequence Diagram](diagrams/EventsController-Cancel-31da579f2f8a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Cancel` |
| CancelEventCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as CancelEventCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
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

## 9. GET /api/tenants/{tenantId}/events/available

Action: `Available`.

### Overview

Đọc/tra cứu thao tác `Available` của `EventsController`. Luồng được xử lý bởi `GetAvailableEventsQuery`.

Danh sách sự kiện cho doanh nghiệp. `view`: `upcoming` = chưa kết thúc, bỏ sự kiện đã hủy hoặc đang hủy (`CANCELLING`); `registered` = sự kiện doanh nghiệp đang đăng ký (chưa hủy) và chưa kết thúc, gồm cả sự kiện đang hủy để theo dõi; `past` = đã kết thúc hoặc đã hủy. `upcoming` và `registered` xếp gần nhất lên đầu, `past` xếp mới nhất lên đầu. Mỗi dòng kèm trạng thái đăng ký và giờ điểm danh của chính doanh nghiệp, số chỗ đã xác nhận, đang giữ chờ thanh toán, danh sách chờ và giờ mở/đóng đăng ký để ứng dụng tự tính tình trạng (sắp mở, đang nhận, hết chỗ, đã đóng, đang diễn ra...).

Doanh nghiệp bị từ chối nhận 403 có `code`: `EVENT_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `EVENT_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/available` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/available` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/available` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/available?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/available` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `view` | query | `string` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "eventId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "visibility": "PUBLIC",
      "status": "PUBLISHED",
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "paymentRequired": false,
      "venueName": null,
      "addressText": null,
      "registrationStatus": null,
      "capacity": 100,
      "registeredCount": 1,
      "feeAmount": null,
      "waitlistedCount": 1,
      "pendingPaymentCount": 0,
      "registrationOpensAt": null,
      "registrationClosesAt": null,
      "checkedInAt": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<EventSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].visibility` | Trường `Visibility` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PUBLIC`, `MEMBERS_ONLY` | `"PUBLIC"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `PUBLISHED`, `OPEN`, `CLOSED`, `CANCELLING`, `CANCELLED`, `COMPLETED` | `"PUBLISHED"` |
| `items[].startsAt` | Trường `StartsAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].endsAt` | Trường `EndsAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].paymentRequired` | Trường `PaymentRequired` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].venueName` | Trường `VenueName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].addressText` | Trường `AddressText` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].registrationStatus` | Trường `RegistrationStatus` của `PageResult` | `enum (string)` | Cho phép null | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `null` |
| `items[].capacity` | Trường `Capacity` của `PageResult` | `integer` | Cho phép null | Xem Validation | `100` |
| `items[].registeredCount` | Trường `RegisteredCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].feeAmount` | Trường `FeeAmount` của `PageResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].waitlistedCount` | Trường `WaitlistedCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].pendingPaymentCount` | Số chỗ đang giữ chờ thanh toán (cũng tính là đã chiếm) | `integer` | Không nullable theo kiểu | Xem Validation | `0` |
| `items[].registrationOpensAt` | Giờ mở đăng ký đã hẹn | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].registrationClosesAt` | Hạn đăng ký | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].checkedInAt` | Giờ doanh nghiệp được điểm danh (chỉ có ở góc nhìn doanh nghiệp) | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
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
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Available-06521c32d1ed-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Available"]
    N1 --> N2
    N3["GetAvailableEventsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.ListAsync"]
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

![Sequence Diagram](diagrams/EventsController-Available-06521c32d1ed-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Available` |
| GetAvailableEventsQueryHandler | `Handle` |
| EventStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetAvailableEventsQueryHandler
    participant P3 as EventStore
    participant P4 as PostgreSQL
    P0->>P1: GET Available
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. POST /api/tenants/{tenantId}/events/{eventId}/registrations

Action: `Register`.

### Overview

Thực hiện thao tác `Register` của `EventsController`. Luồng được xử lý bởi `RegisterForEventCommand`.

Chỉ hội viên đang hoạt động mới đăng ký được, kể cả với sự kiện `PUBLIC`: `visibility` chỉ quyết định ai nhìn thấy sự kiện. Chỗ đã đăng ký trước khi hội viên hết hiệu lực vẫn được giữ.

Doanh nghiệp bị từ chối nhận 403 có `code`: `EVENT_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `EVENT_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động), `EVENT_MEMBERS_ONLY` (sự kiện dành cho hội viên). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EventRegistrationDto` (ví dụ):
```json
{
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "eventId": "11111111-1111-4111-8111-111111111111",
  "accountId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "membershipId": null,
  "status": "PENDING_PAYMENT",
  "registeredAt": "2026-11-22T09:00:00+07:00",
  "cancelledAt": null,
  "billingInvoiceId": null,
  "version": 1,
  "holdExpiresAt": null,
  "companyName": null,
  "accountName": null,
  "payment": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registrationId` | Trường `RegistrationId` của `EventRegistrationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `"PENDING_PAYMENT"` |
| `registeredAt` | Trường `RegisteredAt` của `EventRegistrationDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `cancelledAt` | Trường `CancelledAt` của `EventRegistrationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `EventRegistrationDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EventRegistrationDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `holdExpiresAt` | Trường `HoldExpiresAt` của `EventRegistrationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `companyName` | Trường `CompanyName` của `EventRegistrationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `accountName` | Trường `AccountName` của `EventRegistrationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `payment` | Khoản đã thu và ghi nhận hoàn tiền | `EventFeePayment` | Cho phép null | Chỉ có giá trị ở API `fee-refunds`; ở đây luôn null | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Invoice reference mismatch. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Invoice reference mismatch. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Capacity invariant violated. |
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
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_EVENT_FEE` | feeAmount |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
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

![Activity Diagram](diagrams/EventsController-Register-eb1572eb4b8a-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Register"]
    N1 --> N2
    N3["RegisterForEventCommandHandler.WithEventLockAsync"]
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

![Sequence Diagram](diagrams/EventsController-Register-eb1572eb4b8a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Register` |
| RegisterForEventCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as RegisterForEventCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: POST Register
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

## 11. GET /api/tenants/{tenantId}/events/{eventId}/registrations/me

Action: `Mine`.

### Overview

Đọc/tra cứu thao tác `Mine` của `EventsController`. Luồng được xử lý bởi `GetMyEventRegistrationQuery`.

Doanh nghiệp bị từ chối nhận 403 có `code`: `EVENT_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `EVENT_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations/me` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations/me` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations/me HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EventRegistrationDto` (ví dụ):
```json
{
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "eventId": "11111111-1111-4111-8111-111111111111",
  "accountId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "membershipId": null,
  "status": "PENDING_PAYMENT",
  "registeredAt": "2026-11-22T09:00:00+07:00",
  "cancelledAt": null,
  "billingInvoiceId": null,
  "version": 1,
  "holdExpiresAt": null,
  "companyName": null,
  "accountName": null,
  "payment": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registrationId` | Trường `RegistrationId` của `EventRegistrationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `"PENDING_PAYMENT"` |
| `registeredAt` | Trường `RegisteredAt` của `EventRegistrationDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `cancelledAt` | Trường `CancelledAt` của `EventRegistrationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `EventRegistrationDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EventRegistrationDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `holdExpiresAt` | Trường `HoldExpiresAt` của `EventRegistrationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `companyName` | Trường `CompanyName` của `EventRegistrationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `accountName` | Trường `AccountName` của `EventRegistrationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `payment` | Khoản đã thu và ghi nhận hoàn tiền | `EventFeePayment` | Cho phép null | Chỉ có giá trị ở API `fee-refunds`; ở đây luôn null | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/EventsController-Mine-58a5a481c6e2-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Mine"]
    N1 --> N2
    N3["GetMyEventRegistrationQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/EventsController-Mine-58a5a481c6e2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Mine` |
| GetMyEventRegistrationQueryHandler | `Handle` |
| EventStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetMyEventRegistrationQueryHandler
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

## 12. POST /api/tenants/{tenantId}/events/{eventId}/registrations/me/cancel

Action: `CancelMine`.

### Overview

Thực hiện thao tác `CancelMine` của `EventsController`. Luồng được xử lý bởi `CancelEventRegistrationCommand`.

Doanh nghiệp bị từ chối nhận 403 có `code`: `EVENT_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `EVENT_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me/cancel` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations/me/cancel` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations/me/cancel` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations/me/cancel HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me/cancel` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/me/cancel` |

Body `request` — `EventVersionRequest`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `EventVersionRequest` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `EventRegistrationDto` (ví dụ):
```json
{
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "eventId": "11111111-1111-4111-8111-111111111111",
  "accountId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "membershipId": null,
  "status": "PENDING_PAYMENT",
  "registeredAt": "2026-11-22T09:00:00+07:00",
  "cancelledAt": null,
  "billingInvoiceId": null,
  "version": 1,
  "holdExpiresAt": null,
  "companyName": null,
  "accountName": null,
  "payment": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registrationId` | Trường `RegistrationId` của `EventRegistrationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `"PENDING_PAYMENT"` |
| `registeredAt` | Trường `RegisteredAt` của `EventRegistrationDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `cancelledAt` | Trường `CancelledAt` của `EventRegistrationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `billingInvoiceId` | Trường `BillingInvoiceId` của `EventRegistrationDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EventRegistrationDto` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `holdExpiresAt` | Trường `HoldExpiresAt` của `EventRegistrationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `companyName` | Trường `CompanyName` của `EventRegistrationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `accountName` | Trường `AccountName` của `EventRegistrationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `payment` | Khoản đã thu và ghi nhận hoàn tiền | `EventFeePayment` | Cho phép null | Chỉ có giá trị ở API `fee-refunds`; ở đây luôn null | `null` |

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
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventPaymentConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Stale registration version. |
| Theo middleware | `EventStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `EventStateException` | Registration is closed. |
| Theo middleware | `EventStateException` | Cancellation is closed. |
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

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EventsController-CancelMine-3448ff21c479-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.CancelMine"]
    N1 --> N2
    N3["CancelEventRegistrationCommandHandler.WithEventLockAsync"]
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

![Sequence Diagram](diagrams/EventsController-CancelMine-3448ff21c479-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `CancelMine` |
| CancelEventRegistrationCommandHandler | `WithEventLockAsync` |
| PromoteEventWaitlistCommandHandler | `Handle` |
| EventStore | `OccupiedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as CancelEventRegistrationCommandHandler
    participant P3 as PromoteEventWaitlistCommandHandler
    participant P4 as EventStore
    participant P5 as PostgreSQL
    P0->>P1: POST CancelMine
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

## 13. GET /api/tenants/{tenantId}/events/{eventId}/registrations

Action: `Registrations`.

### Overview

Đọc/tra cứu thao tác `Registrations` của `EventsController`. Luồng được xử lý bởi `GetEventRegistrationsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `status` | query | `string` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "registrationId": "11111111-1111-4111-8111-111111111111",
      "eventId": "11111111-1111-4111-8111-111111111111",
      "accountId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "membershipId": null,
      "status": "PENDING_PAYMENT",
      "registeredAt": "2026-11-22T09:00:00+07:00",
      "cancelledAt": null,
      "billingInvoiceId": null,
      "version": 1,
      "holdExpiresAt": null,
      "companyName": null,
      "accountName": null,
      "payment": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<EventRegistrationDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].registrationId` | Trường `RegistrationId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `"PENDING_PAYMENT"` |
| `items[].registeredAt` | Trường `RegisteredAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].cancelledAt` | Trường `CancelledAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].billingInvoiceId` | Trường `BillingInvoiceId` của `PageResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].version` | Trường `Version` của `PageResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].holdExpiresAt` | Trường `HoldExpiresAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].companyName` | Trường `CompanyName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].accountName` | Trường `AccountName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].payment` | Khoản đã thu và ghi nhận hoàn tiền | `EventFeePayment` | Cho phép null | Chỉ có giá trị ở API `fee-refunds`; ở đây luôn null | `null` |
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

![Activity Diagram](diagrams/EventsController-Registrations-d9186c03ced0-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.Registrations"]
    N1 --> N2
    N3["GetEventRegistrationsQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/EventsController-Registrations-d9186c03ced0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `Registrations` |
| GetEventRegistrationsQueryHandler | `Handle` |
| EventStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetEventRegistrationsQueryHandler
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

## 14. GET /api/tenants/{tenantId}/events/{eventId}/fee-refunds

Action: `FeeRefunds`.

### Overview

Danh sách các khoản phí đã thu của một sự kiện có phí đã bị hủy, kèm ghi nhận hoàn tiền mà hiệp hội đã lập. Dùng cho màn đối soát hoàn phí của quản trị hiệp hội; nhân sự có quyền đọc sự kiện cũng xem được.

Sự kiện chưa hủy hoặc không thu phí trả trang rỗng (`totalCount = 0`), không báo lỗi. Chỉ Billing biết hóa đơn nào đã thanh toán, nên handler đối chiếu mọi đăng ký có hóa đơn của sự kiện (theo lô 500) rồi mới phân trang; `totalCount` là số khoản đã thu (hóa đơn `PAID`, số tiền lớn hơn 0). Mỗi phần tử là `EventRegistrationDto` có thêm `payment`. Handler chỉ tra tên doanh nghiệp nên `accountName` luôn null.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/fee-refunds` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/fee-refunds` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/fee-refunds` |
| Xác thực / permission | Bearer token của người dùng; quyền kiểm tra trong handler (bảng dưới). |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_EVENT_READ` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/fee-refunds?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/fee-refunds` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/fee-refunds` |
| `page` | query | `integer` | Default: `1` | Từ 1 |
| `pageSize` | query | `integer` | Default: `20` | Từ 1 đến 100 |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "registrationId": "11111111-1111-4111-8111-111111111111",
      "eventId": "11111111-1111-4111-8111-111111111111",
      "accountId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "status": "CANCELLED",
      "registeredAt": "2026-11-22T09:00:00+07:00",
      "cancelledAt": "2026-12-10T08:00:00+07:00",
      "billingInvoiceId": "11111111-1111-4111-8111-111111111111",
      "version": 3,
      "holdExpiresAt": null,
      "companyName": "Công ty TNHH Minh An",
      "accountName": null,
      "payment": {
        "registrationId": "11111111-1111-4111-8111-111111111111",
        "invoiceId": "11111111-1111-4111-8111-111111111111",
        "invoiceNumber": "INV-2026-000123",
        "status": "PAID",
        "paidAmount": 500000,
        "refund": {
          "eventFeeRefundId": "11111111-1111-4111-8111-111111111111",
          "amount": 500000,
          "refundedOn": "2026-12-18",
          "note": "FT26352123456",
          "confirmedBy": "11111111-1111-4111-8111-111111111111",
          "confirmedAt": "2026-12-18T10:15:00+07:00"
        }
      }
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 20
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Khoản phí đã thu trong trang | `array<EventRegistrationDto>` | Không nullable theo kiểu | Xem Validation | Xem JSON mẫu |
| `items[].registrationId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].eventId` | ID sự kiện | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].accountId` | ID tài khoản đã đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].status` | Trạng thái đăng ký | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `CONFIRMED`, `CANCELLED`, `WAITLISTED` | `"CANCELLED"` |
| `items[].registeredAt` | Thời điểm đăng ký | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].cancelledAt` | Thời điểm hủy đăng ký | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2026-12-10T08:00:00+07:00"` |
| `items[].billingInvoiceId` | ID hóa đơn | `string (GUID)` | Cho phép null theo kiểu | Luôn có giá trị ở API này | `"11111111-1111-4111-8111-111111111111"` |
| `items[].version` | Phiên bản đăng ký | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `3` |
| `items[].holdExpiresAt` | Hạn giữ chỗ chờ thanh toán | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].companyName` | Tên doanh nghiệp | `string` | Cho phép null | Null khi danh bạ không có | `"Công ty TNHH Minh An"` |
| `items[].accountName` | Tên người đăng ký | `string` | Cho phép null | Luôn null ở API này | `null` |
| `items[].payment` | Khoản đã thu và ghi nhận hoàn tiền | `EventFeePayment` | Cho phép null theo kiểu | Luôn có giá trị ở API này | Xem JSON mẫu |
| `items[].payment.registrationId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payment.invoiceId` | ID hóa đơn phí sự kiện bên Billing | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payment.invoiceNumber` | Số hóa đơn | `string` | Không nullable theo kiểu | Xem Validation | `"INV-2026-000123"` |
| `items[].payment.status` | Trạng thái hóa đơn | `string` | Không nullable theo kiểu | Khoản đã thu luôn là `PAID` | `"PAID"` |
| `items[].payment.paidAmount` | Số tiền đã thu (VND) | `number (decimal)` | Không nullable theo kiểu | Lớn hơn 0 | `500000` |
| `items[].payment.refund` | Ghi nhận hoàn tiền đang có hiệu lực | `EventFeeRefundInfo` | Cho phép null | null khi chưa ghi nhận hoặc đã rút lại | Xem JSON mẫu |
| `items[].payment.refund.eventFeeRefundId` | ID ghi nhận; dùng khi rút lại | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payment.refund.amount` | Số tiền hoàn, bằng toàn bộ số đã thu | `number (decimal)` | Không nullable theo kiểu | Không hoàn một phần | `500000` |
| `items[].payment.refund.refundedOn` | Ngày chuyển tiền hoàn | `string (date)` | Không nullable theo kiểu | Định dạng `yyyy-MM-dd` | `"2026-12-18"` |
| `items[].payment.refund.note` | Mã giao dịch ngân hàng | `string` | Cho phép null theo kiểu | Bắt buộc khi ghi nhận; tối đa 500 ký tự | `"FT26352123456"` |
| `items[].payment.refund.confirmedBy` | Tài khoản quản trị hiệp hội đã ghi nhận | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].payment.refund.confirmedAt` | Thời điểm ghi nhận | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-12-18T10:15:00+07:00"` |
| `totalCount` | Tổng số khoản đã thu | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang hiện tại | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `20` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `ArgumentException` | `page` nhỏ hơn 1 hoặc `pageSize` ngoài 1–100. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | `UnauthenticatedException` | Chưa đăng nhập. |
| 403 | `ForbiddenException` | Thiếu `COMMUNITY_EVENT_READ` hoặc sai hiệp hội. |
| 404 | `NotFoundException` | Không có sự kiện trong hiệp hội. |
| 503 | `ExternalDependencyUnavailableException` | Billing hoặc danh bạ doanh nghiệp không phản hồi. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EventsController-FeeRefunds-abb44edde942-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.FeeRefunds"]
    N1 --> N2
    N3["GetEventFeeRefundsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync"]
    N4 --> N5
    N6["EventStore.LifecycleRegistrationsAsync"]
    N5 --> N6
    N7["BillingEventFeeClient.PaymentsAsync (lô 500)"]
    N6 --> N7
    N8["ParticipantDirectory.ReadAsync"]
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

![Sequence Diagram](diagrams/EventsController-FeeRefunds-abb44edde942-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `FeeRefunds` |
| GetEventFeeRefundsQueryHandler | `Handle` |
| EventStore | `FindAsync` |
| EventStore | `LifecycleRegistrationsAsync` |
| BillingEventFeeClient | `PaymentsAsync` |
| ParticipantDirectory | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetEventFeeRefundsQueryHandler
    participant P3 as EventStore
    participant P4 as BillingEventFeeClient
    participant P5 as Billing-Payment
    P0->>P1: GET FeeRefunds
    P1->>P2: Handle
    P2->>P3: FindAsync / LifecycleRegistrationsAsync
    P3-->>P2: Sự kiện và đăng ký có hóa đơn
    P2->>P4: PaymentsAsync
    P4->>P5: POST /api/internal/billing/event-fees/payments/lookup
    P5-->>P4: Khoản đã thu
    P4-->>P2: Trả kết quả / lỗi
    P2-->>P1: PageResult
    P1-->>P0: HTTP 200
```

</details>

## 15. GET /api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund-history

Action: `RefundHistory`.

### Overview

Toàn bộ ghi nhận hoàn phí của một đăng ký trong sự kiện có phí đã hủy, mới nhất trước. Ghi nhận đã rút lại vẫn nằm trong lịch sử với `status = REVOKED`, người rút, thời điểm và lý do. Nhân sự có quyền đọc sự kiện xem được; chỉ quản trị hiệp hội ghi nhận hoặc rút lại.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund-history` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund-history` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund-history` |
| Xác thực / permission | Bearer token của người dùng; quyền kiểm tra trong handler (bảng dưới). |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_EVENT_READ` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations/11111111-1111-4111-8111-111111111111/refund-history HTTP/1.1
Host: localhost:5401
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund-history` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund-history` |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund-history` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<EventFeeRefundHistoryEntry>` (ví dụ):
```json
[
  {
    "eventFeeRefundId": "11111111-1111-4111-8111-111111111111",
    "amount": 500000,
    "refundedOn": "2026-12-18",
    "note": "FT26352123456",
    "status": "CONFIRMED",
    "confirmedBy": "11111111-1111-4111-8111-111111111111",
    "confirmedAt": "2026-12-18T10:15:00+07:00",
    "revokedBy": null,
    "revokedAt": null,
    "revokeReason": null
  },
  {
    "eventFeeRefundId": "11111111-1111-4111-8111-111111111111",
    "amount": 500000,
    "refundedOn": "2026-12-17",
    "note": "FT26351000001",
    "status": "REVOKED",
    "confirmedBy": "11111111-1111-4111-8111-111111111111",
    "confirmedAt": "2026-12-17T16:00:00+07:00",
    "revokedBy": "11111111-1111-4111-8111-111111111111",
    "revokedAt": "2026-12-18T09:00:00+07:00",
    "revokeReason": "Nhập nhầm mã giao dịch"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].eventFeeRefundId` | ID ghi nhận | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].amount` | Số tiền hoàn (VND) | `number (decimal)` | Không nullable theo kiểu | Bằng số tiền đã thu | `500000` |
| `[].refundedOn` | Ngày chuyển tiền hoàn | `string (date)` | Không nullable theo kiểu | Định dạng `yyyy-MM-dd` | `"2026-12-18"` |
| `[].note` | Mã giao dịch ngân hàng | `string` | Cho phép null theo kiểu | Xem Validation | `"FT26352123456"` |
| `[].status` | Trạng thái ghi nhận | `enum (string)` | Không nullable theo kiểu | Giá trị: `CONFIRMED`, `REVOKED`; mỗi hóa đơn có tối đa một `CONFIRMED` | `"CONFIRMED"` |
| `[].confirmedBy` | Tài khoản đã ghi nhận | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].confirmedAt` | Thời điểm ghi nhận | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-12-18T10:15:00+07:00"` |
| `[].revokedBy` | Tài khoản đã rút lại | `string (GUID)` | Cho phép null | Có giá trị khi `REVOKED` | `null` |
| `[].revokedAt` | Thời điểm rút lại | `string (ISO-8601)` | Cho phép null | Có giá trị khi `REVOKED` | `null` |
| `[].revokeReason` | Lý do rút lại | `string` | Cho phép null | Có giá trị khi `REVOKED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | `UnauthenticatedException` | Chưa đăng nhập. |
| 403 | `ForbiddenException` | Thiếu `COMMUNITY_EVENT_READ` hoặc sai hiệp hội. |
| 404 | `NotFoundException` | Không có sự kiện trong hiệp hội, hoặc đăng ký không thuộc sự kiện/không có hóa đơn. |
| 404 | `NotFoundException` | Billing không tìm thấy hóa đơn của đăng ký. |
| 409 | `EVENT_NOT_CANCELLED_PAID_EVENT` | Sự kiện không ở trạng thái `CANCELLED` hoặc không thu phí. |
| 503 | `ExternalDependencyUnavailableException` | Billing không phản hồi hoặc trả lỗi ngoài các mã nêu trên. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "EVENT_NOT_CANCELLED_PAID_EVENT"
}
```

Lỗi `EventFeeRefundException` do Billing trả về (400/404/409) giữ nguyên mã và đặt mã trong `title` của ProblemDetails, không có trường `code`; Web đọc `code` rồi lùi về `title`. Lỗi đầu vào do Community kiểm tra (`InputValidationException`) có `code` và `field`. Billing trả mã khác hoặc không phản hồi thì trả 503.

### Activity Diagram

![Activity Diagram](diagrams/EventsController-RefundHistory-0b6f864c411b-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.RefundHistory"]
    N1 --> N2
    N3["GetEventFeeRefundHistoryQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync"]
    N4 --> N5
    N6["EventStore.RegistrationByIdAsync"]
    N5 --> N6
    N7["BillingEventFeeClient.HistoryAsync"]
    N6 --> N7
    N8["Billing-Payment: lịch sử ghi nhận"]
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

![Sequence Diagram](diagrams/EventsController-RefundHistory-0b6f864c411b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `RefundHistory` |
| GetEventFeeRefundHistoryQueryHandler | `Handle` |
| EventStore | `FindAsync` |
| EventStore | `RegistrationByIdAsync` |
| BillingEventFeeClient | `HistoryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as GetEventFeeRefundHistoryQueryHandler
    participant P3 as EventStore
    participant P4 as BillingEventFeeClient
    participant P5 as Billing-Payment
    P0->>P1: GET RefundHistory
    P1->>P2: Handle
    P2->>P3: FindAsync / RegistrationByIdAsync
    P3-->>P2: Sự kiện và đăng ký
    P2->>P4: HistoryAsync
    P4->>P5: POST /api/internal/billing/event-fees/refunds/history
    P5-->>P4: Lịch sử ghi nhận
    P4-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 16. POST /api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund

Action: `RecordRefund`.

### Overview

Quản trị hiệp hội ghi nhận đã hoàn phí của một đăng ký trong sự kiện có phí đã hủy. Tiền được chuyển ngoài BizConnect; endpoint chỉ lưu ghi nhận bên Billing cạnh hóa đơn. Số tiền hoàn luôn bằng toàn bộ số đã thu, không hoàn một phần.

Mã giao dịch ngân hàng (`note`) bắt buộc để doanh nghiệp đối chiếu với sao kê. Ngày hoàn không được sau hôm nay (giờ Việt Nam) và không trước ngày thanh toán. Mỗi hóa đơn chỉ có một ghi nhận còn hiệu lực; muốn sửa thì rút lại (mục 17) rồi ghi nhận mới.

Ghi nhận thành công gửi thông báo cho người đăng ký kèm số tiền, ngày và mã giao dịch. Nếu chưa nhận được tiền, doanh nghiệp báo lại hiệp hội từ hóa đơn trong Lịch sử giao dịch.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund` |
| Xác thực / permission | Bearer token của người dùng; quyền kiểm tra trong handler (bảng dưới). |
| Content-Type request | `application/json` |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_EVENT_MANAGE` |
| `Vai trò ASSOCIATION_ADMIN` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations/11111111-1111-4111-8111-111111111111/refund HTTP/1.1
Host: localhost:5401
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund` |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund` |

Body `request` — `EventFeeRefundRequest`:
```json
{
  "refundedOn": "2026-12-18",
  "note": "FT26352123456"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `refundedOn` | Ngày chuyển tiền hoàn | `string (date)` | Bắt buộc | Không sau hôm nay (giờ Việt Nam), không trước ngày thanh toán | `"2026-12-18"` |
| `note` | Mã giao dịch ngân hàng | `string` | Bắt buộc | Không rỗng; tối đa 500 ký tự | `"FT26352123456"` |

### Response sample

Schema `EventFeePayment` (ví dụ):
```json
{
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "invoiceId": "11111111-1111-4111-8111-111111111111",
  "invoiceNumber": "INV-2026-000123",
  "status": "PAID",
  "paidAmount": 500000,
  "refund": {
    "eventFeeRefundId": "11111111-1111-4111-8111-111111111111",
    "amount": 500000,
    "refundedOn": "2026-12-18",
    "note": "FT26352123456",
    "confirmedBy": "11111111-1111-4111-8111-111111111111",
    "confirmedAt": "2026-12-18T10:15:00+07:00"
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registrationId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoiceId` | ID hóa đơn phí sự kiện bên Billing | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoiceNumber` | Số hóa đơn | `string` | Không nullable theo kiểu | Xem Validation | `"INV-2026-000123"` |
| `status` | Trạng thái hóa đơn | `string` | Không nullable theo kiểu | Khoản đã thu luôn là `PAID` | `"PAID"` |
| `paidAmount` | Số tiền đã thu (VND) | `number (decimal)` | Không nullable theo kiểu | Lớn hơn 0 | `500000` |
| `refund` | Ghi nhận hoàn tiền đang có hiệu lực | `EventFeeRefundInfo` | Cho phép null | null khi chưa ghi nhận hoặc đã rút lại | Xem JSON mẫu |
| `refund.eventFeeRefundId` | ID ghi nhận; dùng khi rút lại | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `refund.amount` | Số tiền hoàn, bằng toàn bộ số đã thu | `number (decimal)` | Không nullable theo kiểu | Không hoàn một phần | `500000` |
| `refund.refundedOn` | Ngày chuyển tiền hoàn | `string (date)` | Không nullable theo kiểu | Định dạng `yyyy-MM-dd` | `"2026-12-18"` |
| `refund.note` | Mã giao dịch ngân hàng | `string` | Cho phép null theo kiểu | Bắt buộc khi ghi nhận; tối đa 500 ký tự | `"FT26352123456"` |
| `refund.confirmedBy` | Tài khoản quản trị hiệp hội đã ghi nhận | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `refund.confirmedAt` | Thời điểm ghi nhận | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-12-18T10:15:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `EVENT_FEE_REFUND_REFERENCE_REQUIRED` | Thiếu `note` (field `note`). |
| 400 | `INVALID_EVENT_FEE_REFUND_NOTE` | `note` quá 500 ký tự. |
| 400 | `INVALID_EVENT_FEE_REFUND_DATE` | `refundedOn` sau hôm nay hoặc trước ngày thanh toán (thiếu `refundedOn` cũng rơi vào nhánh này). |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | `UnauthenticatedException` | Chưa đăng nhập. |
| 403 | `ForbiddenException` | Thiếu `COMMUNITY_EVENT_MANAGE` hoặc sai hiệp hội. |
| 403 | `EVENT_FEE_REFUND_ADMIN_ONLY` | Người gọi không phải quản trị hiệp hội. |
| 404 | `NotFoundException` | Không có sự kiện trong hiệp hội, hoặc đăng ký không thuộc sự kiện/không có hóa đơn. |
| 404 | `INVOICE_NOT_FOUND` | Billing không tìm thấy hóa đơn của đăng ký. |
| 409 | `EVENT_NOT_CANCELLED_PAID_EVENT` | Sự kiện không ở trạng thái `CANCELLED` hoặc không thu phí. |
| 409 | `EVENT_FEE_NOT_COLLECTED` | Hóa đơn chưa thanh toán hoặc số đã thu bằng 0. |
| 409 | `EVENT_FEE_REFUND_ALREADY_RECORDED` | Đã có ghi nhận còn hiệu lực cho hóa đơn này. |
| 409 | `EVENT_INVOICE_SOURCE_MISMATCH` | Hóa đơn không phải phí sự kiện doanh nghiệp trả cho hiệp hội này. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Billing có nhiều hóa đơn cho cùng đăng ký (dữ liệu bất thường). |
| 503 | `ExternalDependencyUnavailableException` | Billing không phản hồi hoặc trả lỗi ngoài các mã nêu trên. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "EVENT_FEE_REFUND_ALREADY_RECORDED"
}
```

Lỗi `EventFeeRefundException` do Billing trả về (400/404/409) giữ nguyên mã và đặt mã trong `title` của ProblemDetails, không có trường `code`; Web đọc `code` rồi lùi về `title`. Lỗi đầu vào do Community kiểm tra (`InputValidationException`) có `code` và `field`. Billing trả mã khác hoặc không phản hồi thì trả 503.

### Activity Diagram

![Activity Diagram](diagrams/EventsController-RecordRefund-03f7f24b1f3e-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.RecordRefund"]
    N1 --> N2
    N3["RecordEventFeeRefundCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync / RegistrationByIdAsync"]
    N4 --> N5
    N6["BillingEventFeeClient.RecordAsync"]
    N5 --> N6
    N7["Outbox: thông báo hoàn phí cho người đăng ký"]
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

![Sequence Diagram](diagrams/EventsController-RecordRefund-03f7f24b1f3e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `RecordRefund` |
| RecordEventFeeRefundCommandHandler | `Handle` |
| EventStore | `FindAsync` |
| EventStore | `RegistrationByIdAsync` |
| BillingEventFeeClient | `RecordAsync` |
| OutboxStore | `Append` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as RecordEventFeeRefundCommandHandler
    participant P3 as EventStore
    participant P4 as BillingEventFeeClient
    participant P5 as Billing-Payment
    P0->>P1: POST RecordRefund
    P1->>P2: Handle
    P2->>P3: FindAsync / RegistrationByIdAsync
    P3-->>P2: Sự kiện và đăng ký
    P2->>P4: RecordAsync
    P4->>P5: POST /api/internal/billing/event-fees/refunds
    P5-->>P4: EventFeePayment / mã lỗi
    P4-->>P2: Trả kết quả / lỗi
    P2->>P3: Outbox + SaveChangesAsync
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 17. POST /api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund/revoke

Action: `RevokeRefund`.

### Overview

Quản trị hiệp hội rút lại ghi nhận hoàn phí lập nhầm. Billing giữ ghi nhận cũ trong lịch sử với `status = REVOKED`, người rút, thời điểm và lý do; sau đó có thể ghi nhận lại (mục 16).

`eventFeeRefundId` phải là ghi nhận đang có hiệu lực mà người dùng nhìn thấy. Nếu ghi nhận đã bị rút hoặc được thay bằng ghi nhận khác, API trả 409 `EVENT_FEE_REFUND_CHANGED`; tải lại trước khi thao tác tiếp. Người đăng ký nhận thông báo kèm lý do rút lại.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund/revoke` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund/revoke` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/events/{eventId}/registrations/{registrationId}/refund/revoke` |
| Xác thực / permission | Bearer token của người dùng; quyền kiểm tra trong handler (bảng dưới). |
| Content-Type request | `application/json` |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_EVENT_MANAGE` |
| `Vai trò ASSOCIATION_ADMIN` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/events/11111111-1111-4111-8111-111111111111/registrations/11111111-1111-4111-8111-111111111111/refund/revoke HTTP/1.1
Host: localhost:5401
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund/revoke` |
| `eventId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund/revoke` |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/events/{eventId:guid}/registrations/{registrationId:guid}/refund/revoke` |

Body `request` — `EventFeeRefundRevokeRequest`:
```json
{
  "eventFeeRefundId": "11111111-1111-4111-8111-111111111111",
  "reason": "Nhập nhầm mã giao dịch"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `eventFeeRefundId` | ID ghi nhận đang có hiệu lực | `string (GUID)` | Bắt buộc | Khác GUID rỗng | `"11111111-1111-4111-8111-111111111111"` |
| `reason` | Lý do rút lại, gửi cho người đăng ký | `string` | Bắt buộc | Không rỗng sau khi bỏ khoảng trắng; tối đa 500 ký tự | `"Nhập nhầm mã giao dịch"` |

### Response sample

Schema `EventFeePayment` (ví dụ):
```json
{
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "invoiceId": "11111111-1111-4111-8111-111111111111",
  "invoiceNumber": "INV-2026-000123",
  "status": "PAID",
  "paidAmount": 500000,
  "refund": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registrationId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoiceId` | ID hóa đơn phí sự kiện bên Billing | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `invoiceNumber` | Số hóa đơn | `string` | Không nullable theo kiểu | Xem Validation | `"INV-2026-000123"` |
| `status` | Trạng thái hóa đơn | `string` | Không nullable theo kiểu | Khoản đã thu luôn là `PAID` | `"PAID"` |
| `paidAmount` | Số tiền đã thu (VND) | `number (decimal)` | Không nullable theo kiểu | Lớn hơn 0 | `500000` |
| `refund` | Ghi nhận hoàn tiền đang có hiệu lực | `EventFeeRefundInfo` | Cho phép null | null khi chưa ghi nhận hoặc đã rút lại | `null` |

Sau khi rút lại, `refund` là null.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `INVALID_EVENT_FEE_REFUND_ID` | Thiếu `eventFeeRefundId` (field `eventFeeRefundId`). |
| 400 | `EVENT_FEE_REFUND_REASON_REQUIRED` | Thiếu lý do hoặc lý do quá 500 ký tự (field `reason`). |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | `UnauthenticatedException` | Chưa đăng nhập. |
| 403 | `ForbiddenException` | Thiếu `COMMUNITY_EVENT_MANAGE` hoặc sai hiệp hội. |
| 403 | `EVENT_FEE_REFUND_ADMIN_ONLY` | Người gọi không phải quản trị hiệp hội. |
| 404 | `NotFoundException` | Không có sự kiện trong hiệp hội, hoặc đăng ký không thuộc sự kiện/không có hóa đơn. |
| 404 | `INVOICE_NOT_FOUND` | Billing không tìm thấy hóa đơn của đăng ký. |
| 409 | `EVENT_NOT_CANCELLED_PAID_EVENT` | Sự kiện không ở trạng thái `CANCELLED` hoặc không thu phí. |
| 409 | `EVENT_FEE_REFUND_CHANGED` | Không có ghi nhận còn hiệu lực, hoặc ghi nhận hiện tại khác `eventFeeRefundId`. |
| 409 | `INVOICE_SOURCE_INVARIANT_VIOLATION` | Billing có nhiều hóa đơn cho cùng đăng ký (dữ liệu bất thường). |
| 503 | `ExternalDependencyUnavailableException` | Billing không phản hồi hoặc trả lỗi ngoài các mã nêu trên. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "EVENT_FEE_REFUND_CHANGED"
}
```

Lỗi `EventFeeRefundException` do Billing trả về (400/404/409) giữ nguyên mã và đặt mã trong `title` của ProblemDetails, không có trường `code`; Web đọc `code` rồi lùi về `title`. Lỗi đầu vào do Community kiểm tra (`InputValidationException`) có `code` và `field`. Billing trả mã khác hoặc không phản hồi thì trả 503.

### Activity Diagram

![Activity Diagram](diagrams/EventsController-RevokeRefund-d30c3fb777b3-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["EventsController.RevokeRefund"]
    N1 --> N2
    N3["RevokeEventFeeRefundCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["EventStore.FindAsync / RegistrationByIdAsync"]
    N4 --> N5
    N6["BillingEventFeeClient.RevokeAsync"]
    N5 --> N6
    N7["Outbox: thông báo rút lại cho người đăng ký"]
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

![Sequence Diagram](diagrams/EventsController-RevokeRefund-d30c3fb777b3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EventsController | `RevokeRefund` |
| RevokeEventFeeRefundCommandHandler | `Handle` |
| EventStore | `FindAsync` |
| EventStore | `RegistrationByIdAsync` |
| BillingEventFeeClient | `RevokeAsync` |
| OutboxStore | `Append` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EventsController
    participant P2 as RevokeEventFeeRefundCommandHandler
    participant P3 as EventStore
    participant P4 as BillingEventFeeClient
    participant P5 as Billing-Payment
    P0->>P1: POST RevokeRefund
    P1->>P2: Handle
    P2->>P3: FindAsync / RegistrationByIdAsync
    P3-->>P2: Sự kiện và đăng ký
    P2->>P4: RevokeAsync
    P4->>P5: POST /api/internal/billing/event-fees/refunds/revoke
    P5-->>P4: EventFeePayment / mã lỗi
    P4-->>P2: Trả kết quả / lỗi
    P2->>P3: Outbox + SaveChangesAsync
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
