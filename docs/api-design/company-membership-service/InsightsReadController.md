# InsightsReadController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `InsightsReadController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/insights/engagement-signals/{companyId}` | `EngagementSignals` | [Chi tiết](#1-get-apiinternalinsightsengagement-signalscompanyid) |
| 2 | `GET` | `/api/internal/insights/engagement-renewal-outcomes` | `RenewalOutcomes` | [Chi tiết](#2-get-apiinternalinsightsengagement-renewal-outcomes) |
| 3 | `GET` | `/api/internal/insights/engagement-members` | `EngagementMembers` | [Chi tiết](#3-get-apiinternalinsightsengagement-members) |

## 1. GET /api/internal/insights/engagement-signals/{companyId}

Action: `EngagementSignals`.

### Overview

Đọc/tra cứu thao tác `EngagementSignals` của `InsightsReadController`. Luồng được xử lý bởi `ReadEngagementSignalsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/insights/engagement-signals/{companyId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/insights/engagement-signals/{companyId}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `InsightsRead` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/insights/engagement-signals/11111111-1111-4111-8111-111111111111?tenantId=11111111-1111-4111-8111-111111111111&start=2026-11-22T09%3A00%3A00%2B07%3A00&end=2026-11-22T09%3A00%3A00%2B07%3A00&expiringWithinDays=30 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/insights/engagement-signals/{companyId:guid}` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `start` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |
| `end` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |
| `expiringWithinDays` | query | `integer` | Default: `30` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementSignals` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "windowStart": "2026-11-22T09:00:00+07:00",
  "windowEnd": "2026-11-22T09:00:00+07:00",
  "capturedAt": "2026-11-22T09:00:00+07:00",
  "signals": {
    "example": 1
  },
  "membershipId": null,
  "availability": {
    "example": false
  },
  "renewal": {
    "status": "ACTIVE",
    "endsAt": null,
    "renewed": false
  },
  "membershipPeriods": [
    {
      "start": "2026-11-22T09:00:00+07:00",
      "end": "2026-11-22T09:00:00+07:00",
      "packageId": "11111111-1111-4111-8111-111111111111"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `windowStart` | Trường `WindowStart` của `EngagementSignals` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `windowEnd` | Trường `WindowEnd` của `EngagementSignals` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `capturedAt` | Trường `CapturedAt` của `EngagementSignals` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `signals` | Trường `Signals` của `EngagementSignals` | `object<string, number (decimal)>` | Không nullable theo kiểu | Xem Validation | `{"example":1}` |
| `membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `availability` | Trường `Availability` của `EngagementSignals` | `object<string, boolean>` | Cho phép null | Xem Validation | `{"example":false}` |
| `renewal` | Trường `Renewal` của `EngagementSignals` | `MembershipRenewal` | Cho phép null | Xem Validation | `{"status":"ACTIVE","endsAt":null,"renewed":false}` |
| `renewal.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `renewal.endsAt` | Trường `EndsAt` của `EngagementSignals` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `renewal.renewed` | Trường `Renewed` của `EngagementSignals` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `membershipPeriods` | Trường `MembershipPeriods` của `EngagementSignals` | `array<EngagementMembershipPeriod>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `membershipPeriods[].start` | Trường `Start` của `EngagementSignals` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `membershipPeriods[].end` | Trường `End` của `EngagementSignals` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `membershipPeriods[].packageId` | Trường `PackageId` của `EngagementSignals` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 503 | `ENGAGEMENT_MEMBERSHIP_PERIOD_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ArgumentOutOfRangeException` | horizonDays |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 503,
  "title": "ENGAGEMENT_MEMBERSHIP_PERIOD_LIMIT",
  "code": "ENGAGEMENT_MEMBERSHIP_PERIOD_LIMIT",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InsightsReadController-EngagementSignals-3561e83e2417-activity.svg)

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
    N3["InsightsReadController.EngagementSignals"]
    N2 --> N3
    N4["ReadEngagementSignalsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementSignalStore.ReadAsync"]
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

![Sequence Diagram](diagrams/InsightsReadController-EngagementSignals-3561e83e2417-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InsightsReadController | `EngagementSignals` |
| ReadEngagementSignalsQueryHandler | `Handle` |
| EngagementSignalStore | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InsightsReadController
    participant P2 as ReadEngagementSignalsQueryHandler
    participant P3 as EngagementSignalStore
    participant P4 as PostgreSQL
    P0->>P1: GET EngagementSignals
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/internal/insights/engagement-renewal-outcomes

Action: `RenewalOutcomes`.

### Overview

Đọc/tra cứu thao tác `RenewalOutcomes` của `InsightsReadController`. Luồng được xử lý bởi `ReadEngagementRenewalOutcomesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/insights/engagement-renewal-outcomes` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/insights/engagement-renewal-outcomes` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `InsightsRead` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/insights/engagement-renewal-outcomes?tenantId=11111111-1111-4111-8111-111111111111&since=2026-11-22T09%3A00%3A00%2B07%3A00&asOf=2026-11-22T09%3A00%3A00%2B07%3A00&size=200 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `since` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |
| `asOf` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |
| `after` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `size` | query | `integer` | Default: `200` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementRenewalOutcomePage` (ví dụ):
```json
{
  "items": [
    {
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "subscriptionId": "11111111-1111-4111-8111-111111111111",
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "nonRenewal": 1
    }
  ],
  "next": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<EngagementRenewalOutcome>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].startsAt` | Trường `StartsAt` của `EngagementRenewalOutcomePage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].endsAt` | Trường `EndsAt` của `EngagementRenewalOutcomePage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].nonRenewal` | Trường `NonRenewal` của `EngagementRenewalOutcomePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `next` | Trường `Next` của `EngagementRenewalOutcomePage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/InsightsReadController-RenewalOutcomes-1bc8096db26b-activity.svg)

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
    N3["InsightsReadController.RenewalOutcomes"]
    N2 --> N3
    N4["ReadEngagementRenewalOutcomesQueryHandler.Handle"]
    N3 --> N4
    N5["EngagementRenewalStore.ReadAsync"]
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

![Sequence Diagram](diagrams/InsightsReadController-RenewalOutcomes-1bc8096db26b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InsightsReadController | `RenewalOutcomes` |
| ReadEngagementRenewalOutcomesQueryHandler | `Handle` |
| EngagementRenewalStore | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InsightsReadController
    participant P2 as ReadEngagementRenewalOutcomesQueryHandler
    participant P3 as EngagementRenewalStore
    participant P4 as PostgreSQL
    P0->>P1: GET RenewalOutcomes
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/internal/insights/engagement-members

Action: `EngagementMembers`.

### Overview

Mục đích: // tenantId omitted = every association; only a PLATFORM-scoped Insights token may ask for that.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/insights/engagement-members` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/insights/engagement-members` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `InsightsRead` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/insights/engagement-members?tenantId=11111111-1111-4111-8111-111111111111&size=200 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `after` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `size` | query | `integer` | Default: `200` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementMemberPage` (ví dụ):
```json
{
  "items": [
    {
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "companyName": "Công ty An Việt"
    }
  ],
  "next": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<EngagementMember>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyName` | Tên hiển thị hiện tại của doanh nghiệp, dùng tên pháp lý nếu thiếu tên hiển thị | `string` | Cho phép null | Chỉ trả tên khi truy vấn theo hiệp hội | `"Công ty An Việt"` |
| `next` | Trường `Next` của `EngagementMemberPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/InsightsReadController-EngagementMembers-42014d32d90f-activity.svg)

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
    N3["InsightsReadController.EngagementMembers"]
    N2 --> N3
    N4["ReadEngagementMembersQueryHandler.Handle"]
    N3 --> N4
    N5["EngagementSignalStore.ActiveAsync"]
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

![Sequence Diagram](diagrams/InsightsReadController-EngagementMembers-42014d32d90f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InsightsReadController | `EngagementMembers` |
| ReadEngagementMembersQueryHandler | `Handle` |
| EngagementSignalStore | `ActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InsightsReadController
    participant P2 as ReadEngagementMembersQueryHandler
    participant P3 as EngagementSignalStore
    participant P4 as PostgreSQL
    P0->>P1: GET EngagementMembers
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
