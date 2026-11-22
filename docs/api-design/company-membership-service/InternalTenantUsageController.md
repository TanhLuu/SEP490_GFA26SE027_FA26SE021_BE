# InternalTenantUsageController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `InternalTenantUsageController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/tenant-usage/{tenantId}` | `Read` | [Chi tiết](#1-get-apiinternaltenant-usagetenantid) |

## 1. GET /api/internal/tenant-usage/{tenantId}

Action: `Read`.

### Overview

Đọc/tra cứu thao tác `Read` của `InternalTenantUsageController`. Luồng được xử lý bởi `GetTenantUsageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/tenant-usage/{tenantId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/tenant-usage/{tenantId}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `PlatformService` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/tenant-usage/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/tenant-usage/{tenantId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "activeMembers": 1,
  "reservedMembers": 1,
  "chatQuestionsUsed": 1,
  "periodStart": "2026-11-22T09:00:00+07:00",
  "periodEnd": "2026-11-22T09:00:00+07:00",
  "observedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `activeMembers` | Trường `ActiveMembers` của `` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `reservedMembers` | Trường `ReservedMembers` của `` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `chatQuestionsUsed` | Trường `ChatQuestionsUsed` của `` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `periodStart` | Trường `PeriodStart` của `` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `periodEnd` | Trường `PeriodEnd` của `` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `observedAt` | Trường `ObservedAt` của `` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `TENANT_SCOPE_MISMATCH` | Hiệp hội trong yêu cầu không khớp phạm vi được xác thực. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "TENANT_SCOPE_MISMATCH",
  "code": "TENANT_SCOPE_MISMATCH",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InternalTenantUsageController-Read-87c87ef7779e-activity.svg)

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
    N3["InternalTenantUsageController.Read"]
    N2 --> N3
    N4["GetTenantUsageQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MonthlyQuestionUsage.ReadAsync"]
    N5 --> N6
    N7["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/InternalTenantUsageController-Read-87c87ef7779e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalTenantUsageController | `Read` |
| GetTenantUsageQueryHandler | `Handle` |
| MonthlyQuestionUsage | `ReadAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalTenantUsageController
    participant P2 as GetTenantUsageQueryHandler
    participant P3 as MonthlyQuestionUsage
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Read
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
