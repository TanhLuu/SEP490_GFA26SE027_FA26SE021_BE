# AdminEngagementScheduleController

Insights-Audit — báo cáo và phân tích.
Nhóm API `AdminEngagementScheduleController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/insights/engagement-schedule` | `Get` | [Chi tiết](#1-get-apiadmininsightsengagement-schedule) |
| 2 | `PUT` | `/api/admin/insights/engagement-schedule` | `Update` | [Chi tiết](#2-put-apiadmininsightsengagement-schedule) |

## 1. GET /api/admin/insights/engagement-schedule

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminEngagementScheduleController`. Luồng được xử lý bởi `GetEngagementScheduleQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/insights/engagement-schedule` |
| URL service (Compose Development) | `http://localhost:5801/api/admin/insights/engagement-schedule` |
| URL Gateway | `http://localhost:5001/insights-audit/api/admin/insights/engagement-schedule` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |

### Request sample

```http
GET /api/admin/insights/engagement-schedule HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementScheduleView` (ví dụ):
```json
{
  "enabled": true,
  "intervalHours": 1,
  "runAtHour": 1,
  "lastRunAt": null,
  "nextRunAt": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "updatedByAccountId": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `enabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `intervalHours` | Trường `IntervalHours` của `EngagementScheduleView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `runAtHour` | Trường `RunAtHour` của `EngagementScheduleView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastRunAt` | Trường `LastRunAt` của `EngagementScheduleView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `nextRunAt` | Trường `NextRunAt` của `EngagementScheduleView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedByAccountId` | Trường `UpdatedByAccountId` của `EngagementScheduleView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EngagementScheduleView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 503 | `SCHEDULE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 503,
  "title": "SCHEDULE_NOT_CONFIGURED",
  "code": "SCHEDULE_NOT_CONFIGURED"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminEngagementScheduleController-Get-bbf165b8b6bf-activity.svg)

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
    N3["AdminEngagementScheduleController.Get"]
    N2 --> N3
    N4["GetEngagementScheduleQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementScheduleStore.GetAsync"]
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

![Sequence Diagram](diagrams/AdminEngagementScheduleController-Get-bbf165b8b6bf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminEngagementScheduleController | `Get` |
| GetEngagementScheduleQueryHandler | `Handle` |
| EngagementScheduleStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminEngagementScheduleController
    participant P2 as GetEngagementScheduleQueryHandler
    participant P3 as EngagementScheduleStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: GetAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. PUT /api/admin/insights/engagement-schedule

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `AdminEngagementScheduleController`. Luồng được xử lý bởi `UpdateEngagementScheduleCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/insights/engagement-schedule` |
| URL service (Compose Development) | `http://localhost:5801/api/admin/insights/engagement-schedule` |
| URL Gateway | `http://localhost:5001/insights-audit/api/admin/insights/engagement-schedule` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |

### Request sample

```http
PUT /api/admin/insights/engagement-schedule HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `change` — `EngagementScheduleChange`:
```json
{
  "enabled": true,
  "intervalHours": 1,
  "runAtHour": 1,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `enabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `intervalHours` | Trường `IntervalHours` của `EngagementScheduleChange` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `runAtHour` | Trường `RunAtHour` của `EngagementScheduleChange` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `version` | Trường `Version` của `EngagementScheduleChange` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `EngagementScheduleView` (ví dụ):
```json
{
  "enabled": true,
  "intervalHours": 1,
  "runAtHour": 1,
  "lastRunAt": null,
  "nextRunAt": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "updatedByAccountId": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `enabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `intervalHours` | Trường `IntervalHours` của `EngagementScheduleView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `runAtHour` | Trường `RunAtHour` của `EngagementScheduleView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `lastRunAt` | Trường `LastRunAt` của `EngagementScheduleView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `nextRunAt` | Trường `NextRunAt` của `EngagementScheduleView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedByAccountId` | Trường `UpdatedByAccountId` của `EngagementScheduleView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EngagementScheduleView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 409 | `SCHEDULE_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `SCHEDULE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "SCHEDULE_VERSION_CONFLICT",
  "code": "SCHEDULE_VERSION_CONFLICT"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminEngagementScheduleController-Update-d4d43b9aecff-activity.svg)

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
    N3["AdminEngagementScheduleController.Update"]
    N2 --> N3
    N4["UpdateEngagementScheduleCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementScheduleStore.GetAsync"]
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

![Sequence Diagram](diagrams/AdminEngagementScheduleController-Update-d4d43b9aecff-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminEngagementScheduleController | `Update` |
| UpdateEngagementScheduleCommandHandler | `Handle` |
| EngagementScheduleStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminEngagementScheduleController
    participant P2 as UpdateEngagementScheduleCommandHandler
    participant P3 as EngagementScheduleStore
    participant P4 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: Handle
    P2->>P3: GetAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
