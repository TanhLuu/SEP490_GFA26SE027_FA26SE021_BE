# AdminEngagementTrainingController

Insights-Audit — báo cáo và phân tích.
Nhóm API `AdminEngagementTrainingController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/insights/engagement-training-data` | `Get` | [Chi tiết](#1-get-apiadmininsightsengagement-training-data) |

## 1. GET /api/admin/insights/engagement-training-data

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminEngagementTrainingController`. Luồng được xử lý bởi `GetEngagementTrainingDataQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/insights/engagement-training-data` |
| URL service (Compose Development) | `http://localhost:5801/api/admin/insights/engagement-training-data` |
| URL Gateway | `http://localhost:5001/insights-audit/api/admin/insights/engagement-training-data` |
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
GET /api/admin/insights/engagement-training-data HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Tên | Vị trí | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `countsOnly` | query | `boolean` | Không | Mặc định `false`; `true` chỉ trả số liệu, không trả `csv` |

Không có body.

### Response sample

Schema `EngagementTrainingDataView` (ví dụ):
```json
{
  "rows": 1,
  "companies": 1,
  "nonRenewals": 1,
  "associations": 1,
  "csv": "Ví dụ",
  "excludedDemoObservations": 1,
  "pendingObservations": 1,
  "outcomeSource": "Ví dụ",
  "observationDates": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `rows` | Trường `Rows` của `EngagementTrainingDataView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `companies` | Trường `Companies` của `EngagementTrainingDataView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `nonRenewals` | Trường `NonRenewals` của `EngagementTrainingDataView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations` | Trường `Associations` của `EngagementTrainingDataView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `csv` | Dữ liệu huấn luyện; null khi gọi với `countsOnly=true` | `string` | Cho phép null | Xem Validation | `"Ví dụ"` |
| `excludedDemoObservations` | Trường `ExcludedDemoObservations` của `EngagementTrainingDataView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pendingObservations` | Trường `PendingObservations` của `EngagementTrainingDataView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `outcomeSource` | Trường `OutcomeSource` của `EngagementTrainingDataView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `observationDates` | Trường `ObservationDates` của `EngagementTrainingDataView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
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

![Activity Diagram](diagrams/AdminEngagementTrainingController-Get-df177add17da-activity.svg)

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
    N3["AdminEngagementTrainingController.Get"]
    N2 --> N3
    N4["GetEngagementTrainingDataQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementTenantSettingsStore.SharingTenantsAsync"]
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

![Sequence Diagram](diagrams/AdminEngagementTrainingController-Get-df177add17da-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminEngagementTrainingController | `Get` |
| GetEngagementTrainingDataQueryHandler | `Handle` |
| EngagementTenantSettingsStore | `SharingTenantsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminEngagementTrainingController
    participant P2 as GetEngagementTrainingDataQueryHandler
    participant P3 as EngagementTenantSettingsStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: SharingTenantsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
