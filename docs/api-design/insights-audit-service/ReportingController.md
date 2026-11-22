# ReportingController

Insights-Audit — báo cáo và phân tích.
Báo cáo, audit và các job xuất dữ liệu của hiệp hội.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/insights/tenants/{tenantId}/audit` | `Audit` | [Chi tiết](#1-get-apiinsightstenantstenantidaudit) |
| 2 | `GET` | `/api/insights/tenants/{tenantId}/audit/actors` | `AuditActors` | [Chi tiết](#2-get-apiinsightstenantstenantidauditactors) |
| 3 | `GET` | `/api/insights/tenants/{tenantId}/reports/{code}` | `Report` | [Chi tiết](#3-get-apiinsightstenantstenantidreportscode) |
| 4 | `POST` | `/api/insights/tenants/{tenantId}/report-exports` | `Export` | [Chi tiết](#4-post-apiinsightstenantstenantidreport-exports) |
| 5 | `POST` | `/api/insights/tenants/{tenantId}/audit-exports` | `AuditExport` | [Chi tiết](#5-post-apiinsightstenantstenantidaudit-exports) |
| 6 | `GET` | `/api/insights/tenants/{tenantId}/exports` | `Exports` | [Chi tiết](#6-get-apiinsightstenantstenantidexports) |
| 7 | `GET` | `/api/insights/tenants/{tenantId}/report-exports/{id}` | `Status` | [Chi tiết](#7-get-apiinsightstenantstenantidreport-exportsid) |
| 8 | `GET` | `/api/insights/tenants/{tenantId}/audit-exports/{id}` | `AuditStatus` | [Chi tiết](#8-get-apiinsightstenantstenantidaudit-exportsid) |
| 9 | `GET` | `/api/insights/tenants/{tenantId}/report-exports/{id}/download` | `Download` | [Chi tiết](#9-get-apiinsightstenantstenantidreport-exportsiddownload) |
| 10 | `GET` | `/api/insights/tenants/{tenantId}/audit-exports/{id}/download` | `AuditDownload` | [Chi tiết](#10-get-apiinsightstenantstenantidaudit-exportsiddownload) |

## 1. GET /api/insights/tenants/{tenantId}/audit

Action: `Audit`.

### Overview

Đọc/tra cứu thao tác `Audit` của `ReportingController`. Luồng được xử lý bởi `SearchAuditQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/audit` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/audit` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/audit` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_AUDIT_READ` |
| `INVALID_EVIDENCE` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/audit?start=2026-11-22T09%3A00%3A00%2B07%3A00&end=2026-11-22T09%3A00%3A00%2B07%3A00&page=1&size=1 HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/audit` |
| `start` | query | `string (ISO-8601)` | Theo kiểu dữ liệu | Xem Validation |
| `end` | query | `string (ISO-8601)` | Theo kiểu dữ liệu | Xem Validation |
| `category` | query | `string` | Cho phép null | Xem Validation |
| `action` | query | `string` | Cho phép null | Xem Validation |
| `resourceType` | query | `string` | Cho phép null | Xem Validation |
| `resourceId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `actorId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `result` | query | `string` | Cho phép null | Xem Validation |
| `correlationId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `page` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `size` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `search` | query | `string` | Cho phép null | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "auditEventId": "11111111-1111-4111-8111-111111111111",
      "tenantId": null,
      "category": "SECURITY",
      "action": "Ví dụ",
      "actorType": "ACCOUNT",
      "actorId": null,
      "resourceType": "Ví dụ",
      "resourceId": null,
      "result": "Ví dụ",
      "ipAddress": null,
      "correlationId": null,
      "occurredAt": "2026-11-22T09:00:00+07:00",
      "ingestedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "page": 1,
  "size": 1,
  "total": 1,
  "synchronization": {
    "status": "ACTIVE",
    "lastSynchronizedAt": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AuditEvent>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].auditEventId` | Trường `AuditEventId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].category` | Trường `Category` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SECURITY`, `BUSINESS`, `ADMIN`, `PAYMENT`, `PRIVILEGED_ACCESS` | `"SECURITY"` |
| `items[].action` | Trường `Action` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].actorType` | Trường `ActorType` của `PageResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACCOUNT`, `SYSTEM`, `PROVIDER` | `"ACCOUNT"` |
| `items[].actorId` | Trường `ActorId` của `PageResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].resourceType` | Trường `ResourceType` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].resourceId` | Trường `ResourceId` của `PageResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].result` | Trường `Result` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].ipAddress` | Trường `IpAddress` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].correlationId` | ID tương quan | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].occurredAt` | Trường `OccurredAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].ingestedAt` | Trường `IngestedAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `synchronization` | Trường `Synchronization` của `PageResult` | `AuditSynchronization` | Cho phép null | Xem Validation | `{"status":"ACTIVE","lastSynchronizedAt":null}` |
| `synchronization.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `synchronization.lastSynchronizedAt` | Trường `LastSynchronizedAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `GRPC_AUTHORITY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `SOURCE_SIGNING_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "GRPC_AUTHORITY_REJECTED",
  "code": "GRPC_AUTHORITY_REJECTED"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-Audit-5181f6b1858c-activity.svg)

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
    N3["ReportingController.Audit"]
    N2 --> N3
    N4["SearchAuditQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AuditRefresh.RefreshAsync"]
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

![Sequence Diagram](diagrams/ReportingController-Audit-5181f6b1858c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `Audit` |
| SearchAuditQueryHandler | `Handle` |
| AuditRefresh | `RefreshAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as SearchAuditQueryHandler
    participant P3 as AuditRefresh
    participant P4 as PostgreSQL
    P0->>P1: GET Audit
    P1->>P2: Handle
    P2->>P3: RefreshAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/insights/tenants/{tenantId}/audit/actors

Action: `AuditActors`.

### Overview

Đọc/tra cứu thao tác `AuditActors` của `ReportingController`. Luồng được xử lý bởi `GetAuditActorsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/audit/actors` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/audit/actors` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/audit/actors` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_AUDIT_READ` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/audit/actors?ids=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/audit/actors` |
| `ids` | query | `array<string (GUID)>` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AuditActorLabel>` (ví dụ):
```json
[
  {
    "accountId": "11111111-1111-4111-8111-111111111111",
    "kind": "Ví dụ",
    "displayName": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].kind` | Trường `Kind` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].displayName` | Tên hiển thị | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 503 | `SOURCE_CONTRACT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `SOURCE_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `SOURCE_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `SOURCE_SIGNING_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 503,
  "title": "SOURCE_CONTRACT_INVALID",
  "code": "SOURCE_CONTRACT_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-AuditActors-3657079c41bc-activity.svg)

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
    N3["ReportingController.AuditActors"]
    N2 --> N3
    N4["GetAuditActorsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AuditActorNameClient.ReadAsync"]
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

![Sequence Diagram](diagrams/ReportingController-AuditActors-3657079c41bc-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `AuditActors` |
| GetAuditActorsQueryHandler | `Handle` |
| AuditActorNameClient | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as GetAuditActorsQueryHandler
    participant P3 as AuditActorNameClient
    participant P4 as PostgreSQL
    P0->>P1: GET AuditActors
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/insights/tenants/{tenantId}/reports/{code}

Action: `Report`.

### Overview

Đọc/tra cứu thao tác `Report` của `ReportingController`. Luồng được xử lý bởi `GetReportQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/reports/{code}` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/reports/{code}` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/reports/{code}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/reports/EXAMPLE?start=2026-11-22T09%3A00%3A00%2B07%3A00&end=2026-11-22T09%3A00%3A00%2B07%3A00 HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/reports/{code}` |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/reports/{code}` |
| `start` | query | `string (ISO-8601)` | Theo kiểu dữ liệu | Xem Validation |
| `end` | query | `string (ISO-8601)` | Theo kiểu dữ liệu | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ReportResult` (ví dụ):
```json
{
  "code": "EXAMPLE",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "period": {
    "start": "2026-11-22T09:00:00+07:00",
    "end": "2026-11-22T09:00:00+07:00"
  },
  "current": [
    {
      "code": "EXAMPLE",
      "unit": "Ví dụ",
      "semantics": "Ví dụ",
      "dimensionType": "NONE",
      "dimensionId": null,
      "dimensionLabel": null,
      "value": 1,
      "start": "2026-11-22T09:00:00+07:00",
      "end": "2026-11-22T09:00:00+07:00",
      "capturedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "previous": [
    {
      "code": "EXAMPLE",
      "unit": "Ví dụ",
      "semantics": "Ví dụ",
      "dimensionType": "NONE",
      "dimensionId": null,
      "dimensionLabel": null,
      "value": 1,
      "start": "2026-11-22T09:00:00+07:00",
      "end": "2026-11-22T09:00:00+07:00",
      "capturedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "availability": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `period` | Trường `Period` của `ReportResult` | `PeriodFilter` | Không nullable theo kiểu | Xem Validation | `{"start":"2026-11-22T09:00:00+07:00","end":"2026-11-22T09:00:00+07:00"}` |
| `period.start` | Trường `Start` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `period.end` | Trường `End` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current` | Trường `Current` của `ReportResult` | `array<MetricRow>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current[].unit` | Trường `Unit` của `ReportResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current[].semantics` | Trường `Semantics` của `ReportResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current[].dimensionType` | Trường `DimensionType` của `ReportResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `PACKAGE`, `INDUSTRY` | `"NONE"` |
| `current[].dimensionId` | Trường `DimensionId` của `ReportResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current[].dimensionLabel` | Trường `DimensionLabel` của `ReportResult` | `string` | Cho phép null | Xem Validation | `null` |
| `current[].value` | Trường `Value` của `ReportResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current[].start` | Trường `Start` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current[].end` | Trường `End` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current[].capturedAt` | Trường `CapturedAt` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous` | Trường `Previous` của `ReportResult` | `array<MetricRow>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].unit` | Trường `Unit` của `ReportResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].semantics` | Trường `Semantics` của `ReportResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].dimensionType` | Trường `DimensionType` của `ReportResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NONE`, `PACKAGE`, `INDUSTRY` | `"NONE"` |
| `previous[].dimensionId` | Trường `DimensionId` của `ReportResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `previous[].dimensionLabel` | Trường `DimensionLabel` của `ReportResult` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].value` | Trường `Value` của `ReportResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].start` | Trường `Start` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].end` | Trường `End` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].capturedAt` | Trường `CapturedAt` của `ReportResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `availability` | Trường `Availability` của `ReportResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-Report-8215a1531ad8-activity.svg)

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
    N3["ReportingController.Report"]
    N2 --> N3
    N4["GetReportQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ReportStore.ReportAsync"]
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

![Sequence Diagram](diagrams/ReportingController-Report-8215a1531ad8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `Report` |
| GetReportQueryHandler | `Handle` |
| ReportStore | `ReportAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as GetReportQueryHandler
    participant P3 as ReportStore
    participant P4 as PostgreSQL
    P0->>P1: GET Report
    P1->>P2: Handle
    P2->>P3: ReportAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/insights/tenants/{tenantId}/report-exports

Action: `Export`.

### Overview

Thực hiện thao tác `Export` của `ReportingController`. Luồng được xử lý bởi `QueueExportCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/report-exports` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/report-exports` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/report-exports` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 202 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_EXPORT` |
| `INSIGHTS_AUDIT_READ` |
| `INVALID_EVIDENCE` |

### Request sample

```http
POST /api/insights/tenants/11111111-1111-4111-8111-111111111111/report-exports HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/report-exports` |

Body `input` — `ExportInput`:
```json
{
  "reportCode": "EXAMPLE",
  "format": "Ví dụ",
  "period": {
    "start": "2026-11-22T09:00:00+07:00",
    "end": "2026-11-22T09:00:00+07:00"
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reportCode` | Trường `ReportCode` của `ExportInput` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `format` | Trường `Format` của `ExportInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `period` | Trường `Period` của `ExportInput` | `PeriodFilter` | Không nullable theo kiểu | Xem Validation | `{"start":"2026-11-22T09:00:00+07:00","end":"2026-11-22T09:00:00+07:00"}` |
| `period.start` | Trường `Start` của `ExportInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `period.end` | Trường `End` của `ExportInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Response sample

Schema `ExportStatus` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "kind": "Ví dụ",
  "status": "QUEUED",
  "format": null,
  "requestedAt": "2026-11-22T09:00:00+07:00",
  "completedAt": null,
  "expiresAt": null,
  "checksum": null,
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `ExportStatus` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `kind` | Trường `Kind` của `ExportStatus` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `QUEUED`, `PROCESSING`, `READY`, `FAILED`, `EXPIRED` | `"QUEUED"` |
| `format` | Trường `Format` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `requestedAt` | Trường `RequestedAt` của `ExportStatus` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `completedAt` | Trường `CompletedAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `checksum` | Trường `Checksum` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `TENANT_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "TENANT_SCOPE_REQUIRED",
  "code": "TENANT_SCOPE_REQUIRED"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-Export-abddd9b4e955-activity.svg)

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
    N3["ReportingController.Export"]
    N2 --> N3
    N4["QueueExportCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ReportStore.ReportAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 202"]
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

![Sequence Diagram](diagrams/ReportingController-Export-abddd9b4e955-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `Export` |
| QueueExportCommandHandler | `Handle` |
| ReportStore | `ReportAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as QueueExportCommandHandler
    participant P3 as ReportStore
    participant P4 as PostgreSQL
    P0->>P1: POST Export
    P1->>P2: Handle
    P2->>P3: ReportAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 202
```

</details>

## 5. POST /api/insights/tenants/{tenantId}/audit-exports

Action: `AuditExport`.

### Overview

Thực hiện thao tác `AuditExport` của `ReportingController`. Luồng được xử lý bởi `QueueExportCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/audit-exports` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/audit-exports` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/audit-exports` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 202 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_EXPORT` |
| `INSIGHTS_AUDIT_READ` |
| `INVALID_EVIDENCE` |

### Request sample

```http
POST /api/insights/tenants/11111111-1111-4111-8111-111111111111/audit-exports HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/audit-exports` |

Body `input` — `AuditFilter`:
```json
{
  "start": "2026-11-22T09:00:00+07:00",
  "end": "2026-11-22T09:00:00+07:00",
  "category": null,
  "action": null,
  "resourceType": null,
  "resourceId": null,
  "actorId": null,
  "result": null,
  "correlationId": null,
  "page": 1,
  "size": 1,
  "search": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `start` | Trường `Start` của `AuditFilter` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `end` | Trường `End` của `AuditFilter` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `category` | Trường `Category` của `AuditFilter` | `string` | Cho phép null | Xem Validation | `null` |
| `action` | Trường `Action` của `AuditFilter` | `string` | Cho phép null | Xem Validation | `null` |
| `resourceType` | Trường `ResourceType` của `AuditFilter` | `string` | Cho phép null | Xem Validation | `null` |
| `resourceId` | Trường `ResourceId` của `AuditFilter` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `actorId` | Trường `ActorId` của `AuditFilter` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `result` | Trường `Result` của `AuditFilter` | `string` | Cho phép null | Xem Validation | `null` |
| `correlationId` | ID tương quan | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `search` | Trường `Search` của `AuditFilter` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `ExportStatus` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "kind": "Ví dụ",
  "status": "QUEUED",
  "format": null,
  "requestedAt": "2026-11-22T09:00:00+07:00",
  "completedAt": null,
  "expiresAt": null,
  "checksum": null,
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `ExportStatus` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `kind` | Trường `Kind` của `ExportStatus` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `QUEUED`, `PROCESSING`, `READY`, `FAILED`, `EXPIRED` | `"QUEUED"` |
| `format` | Trường `Format` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `requestedAt` | Trường `RequestedAt` của `ExportStatus` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `completedAt` | Trường `CompletedAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `checksum` | Trường `Checksum` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `TENANT_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "TENANT_SCOPE_REQUIRED",
  "code": "TENANT_SCOPE_REQUIRED"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-AuditExport-4f4080dbd86d-activity.svg)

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
    N3["ReportingController.AuditExport"]
    N2 --> N3
    N4["QueueExportCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ReportStore.ReportAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 202"]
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

![Sequence Diagram](diagrams/ReportingController-AuditExport-4f4080dbd86d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `AuditExport` |
| QueueExportCommandHandler | `Handle` |
| ReportStore | `ReportAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as QueueExportCommandHandler
    participant P3 as ReportStore
    participant P4 as PostgreSQL
    P0->>P1: POST AuditExport
    P1->>P2: Handle
    P2->>P3: ReportAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 202
```

</details>

## 6. GET /api/insights/tenants/{tenantId}/exports

Action: `Exports`.

### Overview

Đọc/tra cứu thao tác `Exports` của `ReportingController`. Luồng được xử lý bởi `GetExportsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/exports` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/exports` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/exports` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_EXPORT` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/exports HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/exports` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<ExportStatus>` (ví dụ):
```json
[
  {
    "id": "11111111-1111-4111-8111-111111111111",
    "kind": "Ví dụ",
    "status": "QUEUED",
    "format": null,
    "requestedAt": "2026-11-22T09:00:00+07:00",
    "completedAt": null,
    "expiresAt": null,
    "checksum": null,
    "fileName": "Ví dụ"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].id` | Trường `Id` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].kind` | Trường `Kind` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `QUEUED`, `PROCESSING`, `READY`, `FAILED`, `EXPIRED` | `"QUEUED"` |
| `[].format` | Trường `Format` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].requestedAt` | Trường `RequestedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].completedAt` | Trường `CompletedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].expiresAt` | Trường `ExpiresAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].checksum` | Trường `Checksum` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-Exports-2a59630baaa1-activity.svg)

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
    N3["ReportingController.Exports"]
    N2 --> N3
    N4["GetExportsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ExportStore.ListAsync"]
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

![Sequence Diagram](diagrams/ReportingController-Exports-2a59630baaa1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `Exports` |
| GetExportsQueryHandler | `Handle` |
| ExportStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as GetExportsQueryHandler
    participant P3 as ExportStore
    participant P4 as PostgreSQL
    P0->>P1: GET Exports
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. GET /api/insights/tenants/{tenantId}/report-exports/{id}

Action: `Status`.

### Overview

Đọc/tra cứu thao tác `Status` của `ReportingController`. Luồng được xử lý bởi `GetExportQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/report-exports/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/report-exports/{id}` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/report-exports/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_EXPORT` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/report-exports/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/report-exports/{id:guid}` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/report-exports/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ExportStatus` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "kind": "Ví dụ",
  "status": "QUEUED",
  "format": null,
  "requestedAt": "2026-11-22T09:00:00+07:00",
  "completedAt": null,
  "expiresAt": null,
  "checksum": null,
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `ExportStatus` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `kind` | Trường `Kind` của `ExportStatus` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `QUEUED`, `PROCESSING`, `READY`, `FAILED`, `EXPIRED` | `"QUEUED"` |
| `format` | Trường `Format` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `requestedAt` | Trường `RequestedAt` của `ExportStatus` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `completedAt` | Trường `CompletedAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `checksum` | Trường `Checksum` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `EXPORT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "EXPORT_NOT_FOUND",
  "code": "EXPORT_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-Status-7e2a3763f4ac-activity.svg)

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
    N3["ReportingController.Status"]
    N2 --> N3
    N4["GetExportQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ExportStore.StatusAsync"]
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

![Sequence Diagram](diagrams/ReportingController-Status-7e2a3763f4ac-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `Status` |
| GetExportQueryHandler | `Handle` |
| ExportStore | `StatusAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as GetExportQueryHandler
    participant P3 as ExportStore
    participant P4 as PostgreSQL
    P0->>P1: GET Status
    P1->>P2: Handle
    P2->>P3: StatusAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. GET /api/insights/tenants/{tenantId}/audit-exports/{id}

Action: `AuditStatus`.

### Overview

Đọc/tra cứu thao tác `AuditStatus` của `ReportingController`. Luồng được xử lý bởi `GetExportQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/audit-exports/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/audit-exports/{id}` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/audit-exports/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_EXPORT` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/audit-exports/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/audit-exports/{id:guid}` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/audit-exports/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ExportStatus` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "kind": "Ví dụ",
  "status": "QUEUED",
  "format": null,
  "requestedAt": "2026-11-22T09:00:00+07:00",
  "completedAt": null,
  "expiresAt": null,
  "checksum": null,
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `ExportStatus` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `kind` | Trường `Kind` của `ExportStatus` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `QUEUED`, `PROCESSING`, `READY`, `FAILED`, `EXPIRED` | `"QUEUED"` |
| `format` | Trường `Format` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `requestedAt` | Trường `RequestedAt` của `ExportStatus` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `completedAt` | Trường `CompletedAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `ExportStatus` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `checksum` | Trường `Checksum` của `ExportStatus` | `string` | Cho phép null | Xem Validation | `null` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `EXPORT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "EXPORT_NOT_FOUND",
  "code": "EXPORT_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-AuditStatus-cbd2f6ef2c61-activity.svg)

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
    N3["ReportingController.AuditStatus"]
    N2 --> N3
    N4["GetExportQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ExportStore.StatusAsync"]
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

![Sequence Diagram](diagrams/ReportingController-AuditStatus-cbd2f6ef2c61-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `AuditStatus` |
| GetExportQueryHandler | `Handle` |
| ExportStore | `StatusAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as GetExportQueryHandler
    participant P3 as ExportStore
    participant P4 as PostgreSQL
    P0->>P1: GET AuditStatus
    P1->>P2: Handle
    P2->>P3: StatusAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. GET /api/insights/tenants/{tenantId}/report-exports/{id}/download

Action: `Download`.

### Overview

Đọc/tra cứu thao tác `Download` của `ReportingController`. Luồng được xử lý bởi controller và thành phần được gọi trực tiếp.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/report-exports/{id:guid}/download` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/report-exports/{id}/download` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/report-exports/{id}/download` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | File nhị phân; Content-Type và filename từ source |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_EXPORT` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/report-exports/11111111-1111-4111-8111-111111111111/download HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/report-exports/{id:guid}/download` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/report-exports/{id:guid}/download` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 200 OK
Content-Type: <content-type>
Content-Disposition: attachment; filename="<file-name>"

<binary file content>
```

Nội dung trả về là file, không serialize DTO file thành JSON. Header bổ sung phụ thuộc loại file được trả về.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `EXPORT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `EXPORT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "EXPORT_NOT_FOUND",
  "code": "EXPORT_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-Download-6a898b304646-activity.svg)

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
    N3["ReportingController.Download"]
    N2 --> N3
    N4["ExportFiles.ExportFileAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["DownloadExportQueryHandler.Handle"]
    N5 --> N6
    N7["ExportStore.StatusAsync"]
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

![Sequence Diagram](diagrams/ReportingController-Download-6a898b304646-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `Download` |
| ExportFiles | `ExportFileAsync` |
| DownloadExportQueryHandler | `Handle` |
| ExportStore | `StatusAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as ExportFiles
    participant P3 as DownloadExportQueryHandler
    participant P4 as ExportStore
    participant P5 as PostgreSQL
    P0->>P1: GET Download
    P1->>P2: ExportFileAsync
    P2->>P3: Handle
    P3->>P4: StatusAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. GET /api/insights/tenants/{tenantId}/audit-exports/{id}/download

Action: `AuditDownload`.

### Overview

Đọc/tra cứu thao tác `AuditDownload` của `ReportingController`. Luồng được xử lý bởi controller và thành phần được gọi trực tiếp.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/audit-exports/{id:guid}/download` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/audit-exports/{id}/download` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/audit-exports/{id}/download` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | File nhị phân; Content-Type và filename từ source |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_EXPORT` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/audit-exports/11111111-1111-4111-8111-111111111111/download HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/audit-exports/{id:guid}/download` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/audit-exports/{id:guid}/download` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 200 OK
Content-Type: <content-type>
Content-Disposition: attachment; filename="<file-name>"

<binary file content>
```

Nội dung trả về là file, không serialize DTO file thành JSON. Header bổ sung phụ thuộc loại file được trả về.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `EXPORT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `EXPORT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "EXPORT_NOT_FOUND",
  "code": "EXPORT_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ReportingController-AuditDownload-b5cf3ffc8e9e-activity.svg)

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
    N3["ReportingController.AuditDownload"]
    N2 --> N3
    N4["ExportFiles.ExportFileAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["DownloadExportQueryHandler.Handle"]
    N5 --> N6
    N7["ExportStore.StatusAsync"]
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

![Sequence Diagram](diagrams/ReportingController-AuditDownload-b5cf3ffc8e9e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ReportingController | `AuditDownload` |
| ExportFiles | `ExportFileAsync` |
| DownloadExportQueryHandler | `Handle` |
| ExportStore | `StatusAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ReportingController
    participant P2 as ExportFiles
    participant P3 as DownloadExportQueryHandler
    participant P4 as ExportStore
    participant P5 as PostgreSQL
    P0->>P1: GET AuditDownload
    P1->>P2: ExportFileAsync
    P2->>P3: Handle
    P3->>P4: StatusAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
