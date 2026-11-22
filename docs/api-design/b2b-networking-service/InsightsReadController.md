# InsightsReadController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `InsightsReadController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/insights/engagement-signals/{companyId}` | `EngagementSignals` | [Chi tiết](#1-get-apiinternalinsightsengagement-signalscompanyid) |

## 1. GET /api/internal/insights/engagement-signals/{companyId}

Action: `EngagementSignals`.

### Overview

Đọc/tra cứu thao tác `EngagementSignals` của `InsightsReadController`. Luồng được xử lý bởi `GetEngagementSignalsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/insights/engagement-signals/{companyId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/internal/insights/engagement-signals/{companyId}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `InsightsRead` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/insights/engagement-signals/11111111-1111-4111-8111-111111111111?tenantId=11111111-1111-4111-8111-111111111111&start=2026-11-22T09%3A00%3A00%2B07%3A00&end=2026-11-22T09%3A00%3A00%2B07%3A00 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/insights/engagement-signals/{companyId:guid}` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `start` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |
| `end` | query | `string (ISO-8601)` | Default: Không khai báo | Xem Validation |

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
  "context": {
    "companyName": null,
    "industries": [
      "Ví dụ"
    ],
    "activeSellPosts": 1
  }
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
| `context` | Trường `Context` của `EngagementSignals` | `EngagementCompanyContext` | Cho phép null | Xem Validation | `{"companyName":null,"industries":["Ví dụ"],"activeSellPosts":1}` |
| `context.companyName` | Trường `CompanyName` của `EngagementSignals` | `string` | Cho phép null | Xem Validation | `null` |
| `context.industries` | Trường `Industries` của `EngagementSignals` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `context.activeSellPosts` | Trường `ActiveSellPosts` của `EngagementSignals` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/InsightsReadController-EngagementSignals-e7934a2d4b10-activity.svg)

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
    N4["GetEngagementSignalsQueryHandler.Handle"]
    N3 --> N4
    N5["EngagementSignalReader.ReadAsync"]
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

![Sequence Diagram](diagrams/InsightsReadController-EngagementSignals-e7934a2d4b10-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InsightsReadController | `EngagementSignals` |
| GetEngagementSignalsQueryHandler | `Handle` |
| EngagementSignalReader | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InsightsReadController
    participant P2 as GetEngagementSignalsQueryHandler
    participant P3 as EngagementSignalReader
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
