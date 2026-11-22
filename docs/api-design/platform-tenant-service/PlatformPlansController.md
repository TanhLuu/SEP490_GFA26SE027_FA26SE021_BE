# PlatformPlansController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `PlatformPlansController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/platform/plans` | `Get` | [Chi tiết](#1-get-apiplatformplans) |
| 2 | `GET` | `/api/platform/plans/{planId}` | `GetById` | [Chi tiết](#2-get-apiplatformplansplanid) |

## 1. GET /api/platform/plans

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PlatformPlansController`. Luồng được xử lý bởi `GetAvailablePlansQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/platform/plans` |
| URL service (Compose Development) | `http://localhost:5201/api/platform/plans` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/platform/plans` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/platform/plans HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<PlatformPlanListItemResponse>` (ví dụ):
```json
[
  {
    "planId": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "description": null,
    "status": "ACTIVE",
    "versions": [
      {
        "planVersionId": "11111111-1111-4111-8111-111111111111",
        "versionNo": 1,
        "priceAmount": 100000,
        "billingPeriod": "MONTHLY",
        "effectiveFrom": "2026-11-22T09:00:00+07:00",
        "effectiveTo": null
      }
    ]
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].planId` | Trường `PlanId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `[].versions` | Trường `Versions` của `IReadOnlyList` | `array<PlanVersionSummaryResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].versions[].planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].versions[].versionNo` | Trường `VersionNo` của `IReadOnlyList` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].versions[].priceAmount` | Trường `PriceAmount` của `IReadOnlyList` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `[].versions[].billingPeriod` | Trường `BillingPeriod` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `[].versions[].effectiveFrom` | Trường `EffectiveFrom` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].versions[].effectiveTo` | Trường `EffectiveTo` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | Khai báo response | Theo ProducesResponseType |

### Activity Diagram

![Activity Diagram](diagrams/PlatformPlansController-Get-966aa7595c3d-activity.svg)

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
    N3["PlatformPlansController.Get"]
    N2 --> N3
    N4["GetAvailablePlansQueryHandler.ApplicantPlansSource"]
    N3 --> N4
    N5["PlatformCatalogStore.GetActivePlansWithVersionsAsync"]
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

![Sequence Diagram](diagrams/PlatformPlansController-Get-966aa7595c3d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformPlansController | `Get` |
| GetAvailablePlansQueryHandler | `ApplicantPlansSource` |
| PlatformCatalogStore | `GetActivePlansWithVersionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformPlansController
    participant P2 as GetAvailablePlansQueryHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: ApplicantPlansSource
    P2->>P3: GetActivePlansWithVersionsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/platform/plans/{planId}

Action: `GetById`.

### Overview

Đọc/tra cứu thao tác `GetById` của `PlatformPlansController`. Luồng được xử lý bởi `GetAvailablePlanQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/platform/plans/{planId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/platform/plans/{planId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/platform/plans/{planId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/platform/plans/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `planId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/platform/plans/{planId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PlatformPlanDetailResponse` (ví dụ):
```json
{
  "planId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "versions": [
    {
      "planVersionId": "11111111-1111-4111-8111-111111111111",
      "planId": "11111111-1111-4111-8111-111111111111",
      "versionNo": 1,
      "priceAmount": 100000,
      "billingPeriod": "MONTHLY",
      "effectiveFrom": "2026-11-22T09:00:00+07:00",
      "effectiveTo": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "features": [
        {
          "featureId": "11111111-1111-4111-8111-111111111111",
          "code": "EXAMPLE",
          "name": "Ví dụ",
          "status": "ACTIVE"
        }
      ],
      "quotas": [
        {
          "quotaId": "11111111-1111-4111-8111-111111111111",
          "code": "EXAMPLE",
          "name": "Ví dụ",
          "unit": "Ví dụ",
          "limitValue": 1
        }
      ],
      "aiModels": [
        {
          "providerCode": "EXAMPLE",
          "modelCode": "EXAMPLE"
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `planId` | Trường `PlanId` của `PlatformPlanDetailResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `versions` | Trường `Versions` của `PlatformPlanDetailResponse` | `array<PlanVersionResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `versions[].planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `versions[].planId` | Trường `PlanId` của `PlatformPlanDetailResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `versions[].versionNo` | Trường `VersionNo` của `PlatformPlanDetailResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `versions[].priceAmount` | Trường `PriceAmount` của `PlatformPlanDetailResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `versions[].billingPeriod` | Trường `BillingPeriod` của `PlatformPlanDetailResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `versions[].effectiveFrom` | Trường `EffectiveFrom` của `PlatformPlanDetailResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `versions[].effectiveTo` | Trường `EffectiveTo` của `PlatformPlanDetailResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `versions[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `versions[].features` | Trường `Features` của `PlatformPlanDetailResponse` | `array<PlanVersionFeatureResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `versions[].features[].featureId` | Trường `FeatureId` của `PlatformPlanDetailResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `versions[].features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `versions[].features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `versions[].features[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `versions[].quotas` | Trường `Quotas` của `PlatformPlanDetailResponse` | `array<PlanVersionQuotaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `versions[].quotas[].quotaId` | Trường `QuotaId` của `PlatformPlanDetailResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `versions[].quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `versions[].quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `versions[].quotas[].unit` | Trường `Unit` của `PlatformPlanDetailResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `versions[].quotas[].limitValue` | Trường `LimitValue` của `PlatformPlanDetailResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `versions[].aiModels` | Trường `AiModels` của `PlatformPlanDetailResponse` | `array<PlanAiModel>` | Cho phép null | Xem Validation | `[{"providerCode":"EXAMPLE","modelCode":"EXAMPLE"}]` |
| `versions[].aiModels[].providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `versions[].aiModels[].modelCode` | Trường `ModelCode` của `PlatformPlanDetailResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | Khai báo response | Theo ProducesResponseType |
| 404 | Khai báo response | Theo ProducesResponseType |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/platform/plans/{planId}",
  "detail": "Nhánh lỗi tại GetAvailablePlanQueryHandler.Handle"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PlatformPlansController-GetById-5b5deb67cc27-activity.svg)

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
    N3["PlatformPlansController.GetById"]
    N2 --> N3
    N4["GetAvailablePlanQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.GetActivePlanWithVersionsAsync"]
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

![Sequence Diagram](diagrams/PlatformPlansController-GetById-5b5deb67cc27-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformPlansController | `GetById` |
| GetAvailablePlanQueryHandler | `Handle` |
| PlatformCatalogStore | `GetActivePlanWithVersionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformPlansController
    participant P2 as GetAvailablePlanQueryHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetById
    P1->>P2: Handle
    P2->>P3: GetActivePlanWithVersionsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
