# AdminPlatformCatalogController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminPlatformCatalogController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/platform/catalog-capabilities` | `Capabilities` | [Chi tiết](#1-get-apiadminplatformcatalog-capabilities) |
| 2 | `GET` | `/api/admin/platform/plans/{planId}` | `Plan` | [Chi tiết](#2-get-apiadminplatformplansplanid) |
| 3 | `DELETE` | `/api/admin/platform/features/{featureId}` | `DeleteFeature` | [Chi tiết](#3-delete-apiadminplatformfeaturesfeatureid) |
| 4 | `DELETE` | `/api/admin/platform/quotas/{quotaId}` | `DeleteQuota` | [Chi tiết](#4-delete-apiadminplatformquotasquotaid) |
| 5 | `GET` | `/api/admin/platform/plans` | `GetPlans` | [Chi tiết](#5-get-apiadminplatformplans) |
| 6 | `POST` | `/api/admin/platform/plans` | `CreatePlan` | [Chi tiết](#6-post-apiadminplatformplans) |
| 7 | `PUT` | `/api/admin/platform/plans/{planId}` | `UpdatePlan` | [Chi tiết](#7-put-apiadminplatformplansplanid) |
| 8 | `GET` | `/api/admin/platform/features` | `GetFeatures` | [Chi tiết](#8-get-apiadminplatformfeatures) |
| 9 | `POST` | `/api/admin/platform/features` | `CreateFeature` | [Chi tiết](#9-post-apiadminplatformfeatures) |
| 10 | `PUT` | `/api/admin/platform/features/{featureId}` | `UpdateFeature` | [Chi tiết](#10-put-apiadminplatformfeaturesfeatureid) |
| 11 | `GET` | `/api/admin/platform/quotas` | `GetQuotas` | [Chi tiết](#11-get-apiadminplatformquotas) |
| 12 | `POST` | `/api/admin/platform/quotas` | `CreateQuota` | [Chi tiết](#12-post-apiadminplatformquotas) |
| 13 | `PUT` | `/api/admin/platform/quotas/{quotaId}` | `UpdateQuota` | [Chi tiết](#13-put-apiadminplatformquotasquotaid) |

## 1. GET /api/admin/platform/catalog-capabilities

Action: `Capabilities`.

### Overview

Đọc/tra cứu thao tác `Capabilities` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `GetImplementedCatalogQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/catalog-capabilities` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/catalog-capabilities` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/catalog-capabilities` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/catalog-capabilities HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ImplementedCatalogResponse` (ví dụ):
```json
{
  "features": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": "Ví dụ",
      "unit": null,
      "consumer": "Ví dụ",
      "featureCode": null,
      "isCore": false,
      "required": false,
      "groupTitle": null,
      "inputLabel": null,
      "requiresAiModels": false
    }
  ],
  "quotas": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": "Ví dụ",
      "unit": null,
      "consumer": "Ví dụ",
      "featureCode": null,
      "isCore": false,
      "required": false,
      "groupTitle": null,
      "inputLabel": null,
      "requiresAiModels": false
    }
  ],
  "billingPeriods": [
    {
      "code": "MONTHLY",
      "name": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `features` | Trường `Features` của `ImplementedCatalogResponse` | `array<CatalogCapability>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `features[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `features[].unit` | Trường `Unit` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `features[].consumer` | Trường `Consumer` của `ImplementedCatalogResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `features[].featureCode` | Trường `FeatureCode` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `features[].isCore` | Trường `IsCore` của `ImplementedCatalogResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `features[].required` | Trường `Required` của `ImplementedCatalogResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `features[].groupTitle` | Trường `GroupTitle` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `features[].inputLabel` | Trường `InputLabel` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `features[].requiresAiModels` | Trường `RequiresAiModels` của `ImplementedCatalogResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `quotas` | Trường `Quotas` của `ImplementedCatalogResponse` | `array<CatalogCapability>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `quotas[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `quotas[].unit` | Trường `Unit` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `quotas[].consumer` | Trường `Consumer` của `ImplementedCatalogResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `quotas[].featureCode` | Trường `FeatureCode` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `quotas[].isCore` | Trường `IsCore` của `ImplementedCatalogResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `quotas[].required` | Trường `Required` của `ImplementedCatalogResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `quotas[].groupTitle` | Trường `GroupTitle` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `quotas[].inputLabel` | Trường `InputLabel` của `ImplementedCatalogResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `quotas[].requiresAiModels` | Trường `RequiresAiModels` của `ImplementedCatalogResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `billingPeriods` | Trường `BillingPeriods` của `ImplementedCatalogResponse` | `array<BillingPeriodOption>` | Không nullable theo kiểu | Xem Validation | `[{"code":"MONTHLY","name":"Ví dụ"}]` |
| `billingPeriods[].code` | Mã | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `billingPeriods[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-Capabilities-bc1e1d48e8a5-activity.svg)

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
    N3["AdminPlatformCatalogController.Capabilities"]
    N2 --> N3
    N4["GetImplementedCatalogQueryHandler.Handle"]
    N3 --> N4
    N5["Trả HTTP 200"]
    N4 --> N5
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N5 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminPlatformCatalogController-Capabilities-bc1e1d48e8a5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `Capabilities` |
| GetImplementedCatalogQueryHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as GetImplementedCatalogQueryHandler
    P0->>P1: GET Capabilities
    P1->>P2: Handle
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/platform/plans/{planId}

Action: `Plan`.

### Overview

Đọc/tra cứu thao tác `Plan` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `GetAdminPlanDetailQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/plans/{planId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/plans/{planId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/plans/{planId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/plans/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `planId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/plans/{planId:guid}` |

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
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/admin/platform/plans/{planId}",
  "detail": "Nhánh lỗi tại GetAdminPlanDetailQueryHandler.Handle"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-Plan-ad709a2d281e-activity.svg)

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
    N3["AdminPlatformCatalogController.Plan"]
    N2 --> N3
    N4["GetAdminPlanDetailQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.GetPlanWithVersionsAsync"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-Plan-ad709a2d281e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `Plan` |
| GetAdminPlanDetailQueryHandler | `Handle` |
| PlatformCatalogStore | `GetPlanWithVersionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as GetAdminPlanDetailQueryHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: GET Plan
    P1->>P2: Handle
    P2->>P3: GetPlanWithVersionsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. DELETE /api/admin/platform/features/{featureId}

Action: `DeleteFeature`.

### Overview

Xóa/thu hồi thao tác `DeleteFeature` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `DeleteCatalogDefinitionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/admin/platform/features/{featureId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/features/{featureId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/features/{featureId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

### Request sample

```http
DELETE /api/admin/platform/features/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `featureId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/features/{featureId:guid}` |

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
| 400 | `ApplicationValidationException` | Basic membership access cannot be deleted. Configure its quota instead. |
| 404 | `NotFoundException` | Feature definition was not found. |
| 404 | `NotFoundException` | Quota definition was not found. |
| 409 | `ConflictException` | A referenced feature must be retained for subscription history; mark it INACTIVE instead. |
| 409 | `ConflictException` | A referenced quota must be retained for subscription and usage history. |
| 409 | `ConflictException` | The definition was referenced concurrently and cannot be deleted. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/features/{featureId}",
  "detail": "Basic membership access cannot be deleted. Configure its quota instead."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-DeleteFeature-d488dce1e937-activity.svg)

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
    N3["AdminPlatformCatalogController.DeleteFeature"]
    N2 --> N3
    N4["DeleteCatalogDefinitionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.GetFeatureForUpdateAsync"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-DeleteFeature-d488dce1e937-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `DeleteFeature` |
| DeleteCatalogDefinitionCommandHandler | `Handle` |
| PlatformCatalogStore | `GetFeatureForUpdateAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as DeleteCatalogDefinitionCommandHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: DELETE DeleteFeature
    P1->>P2: Handle
    P2->>P3: GetFeatureForUpdateAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 4. DELETE /api/admin/platform/quotas/{quotaId}

Action: `DeleteQuota`.

### Overview

Xóa/thu hồi thao tác `DeleteQuota` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `DeleteCatalogDefinitionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/admin/platform/quotas/{quotaId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/quotas/{quotaId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/quotas/{quotaId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

### Request sample

```http
DELETE /api/admin/platform/quotas/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `quotaId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/quotas/{quotaId:guid}` |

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
| 400 | `ApplicationValidationException` | Basic membership access cannot be deleted. Configure its quota instead. |
| 404 | `NotFoundException` | Feature definition was not found. |
| 404 | `NotFoundException` | Quota definition was not found. |
| 409 | `ConflictException` | A referenced feature must be retained for subscription history; mark it INACTIVE instead. |
| 409 | `ConflictException` | A referenced quota must be retained for subscription and usage history. |
| 409 | `ConflictException` | The definition was referenced concurrently and cannot be deleted. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/quotas/{quotaId}",
  "detail": "Basic membership access cannot be deleted. Configure its quota instead."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-DeleteQuota-4b4af16ef0bf-activity.svg)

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
    N3["AdminPlatformCatalogController.DeleteQuota"]
    N2 --> N3
    N4["DeleteCatalogDefinitionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.GetFeatureForUpdateAsync"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-DeleteQuota-4b4af16ef0bf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `DeleteQuota` |
| DeleteCatalogDefinitionCommandHandler | `Handle` |
| PlatformCatalogStore | `GetFeatureForUpdateAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as DeleteCatalogDefinitionCommandHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: DELETE DeleteQuota
    P1->>P2: Handle
    P2->>P3: GetFeatureForUpdateAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 5. GET /api/admin/platform/plans

Action: `GetPlans`.

### Overview

Đọc/tra cứu thao tác `GetPlans` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `GetPlansQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/plans` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/plans` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/plans` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/plans?status=ACTIVE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `status` | query | `enum (string)` | Default: Không khai báo | Giá trị: `ACTIVE`, `INACTIVE` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<PlatformPlanResponse>` (ví dụ):
```json
[
  {
    "planId": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "description": null,
    "status": "ACTIVE",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "configuration": {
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
| `[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].configuration` | Trường `Configuration` của `IReadOnlyList` | `PlanVersionResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `[].configuration.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].configuration.planId` | Trường `PlanId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].configuration.versionNo` | Trường `VersionNo` của `IReadOnlyList` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].configuration.priceAmount` | Trường `PriceAmount` của `IReadOnlyList` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `[].configuration.billingPeriod` | Trường `BillingPeriod` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `[].configuration.effectiveFrom` | Trường `EffectiveFrom` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].configuration.effectiveTo` | Trường `EffectiveTo` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].configuration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].configuration.features` | Trường `Features` của `IReadOnlyList` | `array<PlanVersionFeatureResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].configuration.features[].featureId` | Trường `FeatureId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].configuration.features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].configuration.features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].configuration.features[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `[].configuration.quotas` | Trường `Quotas` của `IReadOnlyList` | `array<PlanVersionQuotaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].configuration.quotas[].quotaId` | Trường `QuotaId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].configuration.quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].configuration.quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].configuration.quotas[].unit` | Trường `Unit` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].configuration.quotas[].limitValue` | Trường `LimitValue` của `IReadOnlyList` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].configuration.aiModels` | Trường `AiModels` của `IReadOnlyList` | `array<PlanAiModel>` | Cho phép null | Xem Validation | `[{"providerCode":"EXAMPLE","modelCode":"EXAMPLE"}]` |
| `[].configuration.aiModels[].providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].configuration.aiModels[].modelCode` | Trường `ModelCode` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Status has an unsupported value. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/plans",
  "detail": "Status has an unsupported value."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-GetPlans-9399c64134d6-activity.svg)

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
    N3["AdminPlatformCatalogController.GetPlans"]
    N2 --> N3
    N4["GetPlansQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.GetPlansAsync"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-GetPlans-9399c64134d6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `GetPlans` |
| GetPlansQueryHandler | `Handle` |
| PlatformCatalogStore | `GetPlansAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as GetPlansQueryHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetPlans
    P1->>P2: Handle
    P2->>P3: GetPlansAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/admin/platform/plans

Action: `CreatePlan`.

### Overview

Thực hiện thao tác `CreatePlan` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `CreatePlanCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/platform/plans` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/plans` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/plans` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/platform/plans HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `CreatePlatformPlanRequest`:
```json
{
  "code": null,
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "configuration": {
    "priceAmount": 100000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": null,
    "effectiveTo": null,
    "features": [
      {
        "code": "EXAMPLE",
        "quotas": [
          {
            "code": null,
            "limitValue": null
          }
        ]
      }
    ],
    "expectedPlanVersionId": null,
    "aiModels": [
      {
        "providerCode": "EXAMPLE",
        "modelCode": "EXAMPLE"
      }
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Cho phép null | Xem Validation | `null` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `configuration` | Trường `Configuration` của `CreatePlatformPlanRequest` | `PlanConfigurationRequest` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `configuration.priceAmount` | Trường `PriceAmount` của `CreatePlatformPlanRequest` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `configuration.billingPeriod` | Trường `BillingPeriod` của `CreatePlatformPlanRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `configuration.effectiveFrom` | Trường `EffectiveFrom` của `CreatePlatformPlanRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.effectiveTo` | Trường `EffectiveTo` của `CreatePlatformPlanRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.features` | Trường `Features` của `CreatePlatformPlanRequest` | `array<PlanConfigurationFeatureRequest>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","quotas":[{"code":"EXAMPLE","limitValue":1}]}]` |
| `configuration.features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.features[].quotas` | Trường `Quotas` của `CreatePlatformPlanRequest` | `array<PlanConfigurationQuotaRequest>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","limitValue":1}]` |
| `configuration.features[].quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.features[].quotas[].limitValue` | Trường `LimitValue` của `CreatePlatformPlanRequest` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.expectedPlanVersionId` | Trường `ExpectedPlanVersionId` của `CreatePlatformPlanRequest` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `configuration.aiModels` | Trường `AiModels` của `CreatePlatformPlanRequest` | `array<PlanAiModel>` | Cho phép null | Xem Validation | `[{"providerCode":"EXAMPLE","modelCode":"EXAMPLE"}]` |
| `configuration.aiModels[].providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.aiModels[].modelCode` | Trường `ModelCode` của `CreatePlatformPlanRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Response sample

Schema `PlatformPlanResponse` (ví dụ):
```json
{
  "planId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "configuration": {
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `planId` | Trường `PlanId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration` | Trường `Configuration` của `PlatformPlanResponse` | `PlanVersionResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `configuration.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.planId` | Trường `PlanId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.versionNo` | Trường `VersionNo` của `PlatformPlanResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.priceAmount` | Trường `PriceAmount` của `PlatformPlanResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `configuration.billingPeriod` | Trường `BillingPeriod` của `PlatformPlanResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `configuration.effectiveFrom` | Trường `EffectiveFrom` của `PlatformPlanResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.effectiveTo` | Trường `EffectiveTo` của `PlatformPlanResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.features` | Trường `Features` của `PlatformPlanResponse` | `array<PlanVersionFeatureResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.features[].featureId` | Trường `FeatureId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.features[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `configuration.quotas` | Trường `Quotas` của `PlatformPlanResponse` | `array<PlanVersionQuotaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.quotas[].quotaId` | Trường `QuotaId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.quotas[].unit` | Trường `Unit` của `PlatformPlanResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.quotas[].limitValue` | Trường `LimitValue` của `PlatformPlanResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.aiModels` | Trường `AiModels` của `PlatformPlanResponse` | `array<PlanAiModel>` | Cho phép null | Xem Validation | `[{"providerCode":"EXAMPLE","modelCode":"EXAMPLE"}]` |
| `configuration.aiModels[].providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.aiModels[].modelCode` | Trường `ModelCode` của `PlatformPlanResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Select AI models for the new package configuration. |
| 400 | `ApplicationValidationException` | AI-enabled packages require one to eight distinct CHAT/EMBEDDING models; packages without AI must have no models. |
| 400 | `ApplicationValidationException` | AI-enabled packages require at least one enabled CHAT model. |
| 400 | `ApplicationValidationException` | Giao thương B2B cần model EMBEDDING để matching AI theo nội dung. |
| 400 | `ApplicationValidationException` | Choose enabled CHAT/EMBEDDING models belonging to enabled AI providers. |
| 400 | `ApplicationValidationException` | Features and nested Quotas must be arrays. |
| 400 | `ApplicationValidationException` | Choose a supported billing period and a non-negative price. |
| 400 | `ApplicationValidationException` | EffectiveTo must be later than EffectiveFrom. |
| 400 | `ApplicationValidationException` | Each feature may be selected only once. |
| 400 | `ApplicationValidationException` | Choose an implemented system feature. |
| 400 | `ApplicationValidationException` | Each feature quota may appear only once. |
| 400 | `ApplicationValidationException` | Vui lòng nhập đầy đủ hạn mức bắt buộc của chức năng đã chọn. |
| 400 | `ApplicationValidationException` | Use non-negative whole limits belonging to the selected feature. |
| 400 | `ApplicationValidationException` | Lượt AI phải là số nguyên không âm trong phạm vi hỗ trợ. |
| 400 | `ApplicationValidationException` | The billing period of an established package cannot be changed. Create a separate package for a different period. |
| 400 | `ApplicationValidationException` | An inactive feature cannot be selected for a new configuration. |
| 400 | `ApplicationValidationException` | Select AI models for the new package configuration. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | LimitValue must not be negative. |
| 400 | `DomainValidationException` | VersionNo must be greater than zero. |
| 400 | `DomainValidationException` | PriceAmount must not be negative. |
| 400 | `DomainValidationException` | EffectiveFrom is required. |
| 400 | `DomainValidationException` | EffectiveTo must be later than EffectiveFrom. |
| 400 | `DomainValidationException` | A feature can appear only once in a PlanVersion. |
| 400 | `DomainValidationException` | A quota can appear only once in a PlanVersion. |
| 400 | `DomainValidationException` | Choose up to eight distinct AI model references. |
| 400 | `DomainValidationException` | A successor must start after the existing configuration. |
| 400 | `PLAN_AI_CAPACITY_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PLAN_PRICE_OUT_OF_RANGE` | Giá gói phải là số nguyên từ 1.000 đến 50.000.000 đồng. |
| 404 | `NotFoundException` | Platform plan was not found. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The package configuration has changed. Reload before editing. |
| 409 | `ConflictException` | The new configuration must start after the latest configuration, without overlap. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/plans",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-CreatePlan-b616c0393c14-activity.svg)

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
    N3["AdminPlatformCatalogController.CreatePlan"]
    N2 --> N3
    N4["CreatePlanCommandHandler.ValidateAiModelsAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationClient.SendAsync"]
    N5 --> N6
    N7["Trả HTTP 201"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminPlatformCatalogController-CreatePlan-b616c0393c14-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `CreatePlan` |
| CreatePlanCommandHandler | `ValidateAiModelsAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as CreatePlanCommandHandler
    participant P3 as AiAdministrationClient
    P0->>P1: POST CreatePlan
    P1->>P2: ValidateAiModelsAsync
    P2->>P3: SendAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 7. PUT /api/admin/platform/plans/{planId}

Action: `UpdatePlan`.

### Overview

Cập nhật thao tác `UpdatePlan` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `UpdatePlanCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/platform/plans/{planId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/plans/{planId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/plans/{planId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/platform/plans/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `planId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/plans/{planId:guid}` |

Body `request` — `UpdatePlatformPlanRequest`:
```json
{
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "configuration": {
    "priceAmount": 100000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": null,
    "effectiveTo": null,
    "features": [
      {
        "code": "EXAMPLE",
        "quotas": [
          {
            "code": null,
            "limitValue": null
          }
        ]
      }
    ],
    "expectedPlanVersionId": null,
    "aiModels": [
      {
        "providerCode": "EXAMPLE",
        "modelCode": "EXAMPLE"
      }
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `configuration` | Trường `Configuration` của `UpdatePlatformPlanRequest` | `PlanConfigurationRequest` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `configuration.priceAmount` | Trường `PriceAmount` của `UpdatePlatformPlanRequest` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `configuration.billingPeriod` | Trường `BillingPeriod` của `UpdatePlatformPlanRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `configuration.effectiveFrom` | Trường `EffectiveFrom` của `UpdatePlatformPlanRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.effectiveTo` | Trường `EffectiveTo` của `UpdatePlatformPlanRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.features` | Trường `Features` của `UpdatePlatformPlanRequest` | `array<PlanConfigurationFeatureRequest>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","quotas":[{"code":"EXAMPLE","limitValue":1}]}]` |
| `configuration.features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.features[].quotas` | Trường `Quotas` của `UpdatePlatformPlanRequest` | `array<PlanConfigurationQuotaRequest>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","limitValue":1}]` |
| `configuration.features[].quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.features[].quotas[].limitValue` | Trường `LimitValue` của `UpdatePlatformPlanRequest` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.expectedPlanVersionId` | Trường `ExpectedPlanVersionId` của `UpdatePlatformPlanRequest` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `configuration.aiModels` | Trường `AiModels` của `UpdatePlatformPlanRequest` | `array<PlanAiModel>` | Cho phép null | Xem Validation | `[{"providerCode":"EXAMPLE","modelCode":"EXAMPLE"}]` |
| `configuration.aiModels[].providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.aiModels[].modelCode` | Trường `ModelCode` của `UpdatePlatformPlanRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Response sample

Schema `PlatformPlanResponse` (ví dụ):
```json
{
  "planId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "configuration": {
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
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `planId` | Trường `PlanId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration` | Trường `Configuration` của `PlatformPlanResponse` | `PlanVersionResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `configuration.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.planId` | Trường `PlanId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.versionNo` | Trường `VersionNo` của `PlatformPlanResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.priceAmount` | Trường `PriceAmount` của `PlatformPlanResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `configuration.billingPeriod` | Trường `BillingPeriod` của `PlatformPlanResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `configuration.effectiveFrom` | Trường `EffectiveFrom` của `PlatformPlanResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.effectiveTo` | Trường `EffectiveTo` của `PlatformPlanResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `configuration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `configuration.features` | Trường `Features` của `PlatformPlanResponse` | `array<PlanVersionFeatureResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.features[].featureId` | Trường `FeatureId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.features[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `configuration.quotas` | Trường `Quotas` của `PlatformPlanResponse` | `array<PlanVersionQuotaResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.quotas[].quotaId` | Trường `QuotaId` của `PlatformPlanResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `configuration.quotas[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.quotas[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.quotas[].unit` | Trường `Unit` của `PlatformPlanResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.quotas[].limitValue` | Trường `LimitValue` của `PlatformPlanResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.aiModels` | Trường `AiModels` của `PlatformPlanResponse` | `array<PlanAiModel>` | Cho phép null | Xem Validation | `[{"providerCode":"EXAMPLE","modelCode":"EXAMPLE"}]` |
| `configuration.aiModels[].providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `configuration.aiModels[].modelCode` | Trường `ModelCode` của `PlatformPlanResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Select AI models for the new package configuration. |
| 400 | `ApplicationValidationException` | AI-enabled packages require one to eight distinct CHAT/EMBEDDING models; packages without AI must have no models. |
| 400 | `ApplicationValidationException` | AI-enabled packages require at least one enabled CHAT model. |
| 400 | `ApplicationValidationException` | Giao thương B2B cần model EMBEDDING để matching AI theo nội dung. |
| 400 | `ApplicationValidationException` | Choose enabled CHAT/EMBEDDING models belonging to enabled AI providers. |
| 400 | `ApplicationValidationException` | Features and nested Quotas must be arrays. |
| 400 | `ApplicationValidationException` | Choose a supported billing period and a non-negative price. |
| 400 | `ApplicationValidationException` | EffectiveTo must be later than EffectiveFrom. |
| 400 | `ApplicationValidationException` | Each feature may be selected only once. |
| 400 | `ApplicationValidationException` | Choose an implemented system feature. |
| 400 | `ApplicationValidationException` | Each feature quota may appear only once. |
| 400 | `ApplicationValidationException` | Vui lòng nhập đầy đủ hạn mức bắt buộc của chức năng đã chọn. |
| 400 | `ApplicationValidationException` | Use non-negative whole limits belonging to the selected feature. |
| 400 | `ApplicationValidationException` | Lượt AI phải là số nguyên không âm trong phạm vi hỗ trợ. |
| 400 | `ApplicationValidationException` | The billing period of an established package cannot be changed. Create a separate package for a different period. |
| 400 | `ApplicationValidationException` | An inactive feature cannot be selected for a new configuration. |
| 400 | `ApplicationValidationException` | Select AI models for the new package configuration. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | LimitValue must not be negative. |
| 400 | `DomainValidationException` | VersionNo must be greater than zero. |
| 400 | `DomainValidationException` | PriceAmount must not be negative. |
| 400 | `DomainValidationException` | EffectiveFrom is required. |
| 400 | `DomainValidationException` | EffectiveTo must be later than EffectiveFrom. |
| 400 | `DomainValidationException` | A feature can appear only once in a PlanVersion. |
| 400 | `DomainValidationException` | A quota can appear only once in a PlanVersion. |
| 400 | `DomainValidationException` | Choose up to eight distinct AI model references. |
| 400 | `DomainValidationException` | A successor must start after the existing configuration. |
| 400 | `PLAN_AI_CAPACITY_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PLAN_PRICE_OUT_OF_RANGE` | Giá gói phải là số nguyên từ 1.000 đến 50.000.000 đồng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Platform plan was not found. |
| 409 | `ConflictException` | The package configuration has changed. Reload before editing. |
| 409 | `ConflictException` | The new configuration must start after the latest configuration, without overlap. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/plans/{planId}",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-UpdatePlan-c45ced980757-activity.svg)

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
    N3["AdminPlatformCatalogController.UpdatePlan"]
    N2 --> N3
    N4["UpdatePlanCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminPlatformCatalogController-UpdatePlan-c45ced980757-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `UpdatePlan` |
| UpdatePlanCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as UpdatePlanCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: PUT UpdatePlan
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. GET /api/admin/platform/features

Action: `GetFeatures`.

### Overview

Đọc/tra cứu thao tác `GetFeatures` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `GetFeaturesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/features` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/features` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/features` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/features?status=ACTIVE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `status` | query | `enum (string)` | Default: Không khai báo | Giá trị: `ACTIVE`, `INACTIVE` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<FeatureDefinitionResponse>` (ví dụ):
```json
[
  {
    "featureId": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "description": null,
    "status": "ACTIVE"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].featureId` | Trường `FeatureId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Status has an unsupported value. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/features",
  "detail": "Status has an unsupported value."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-GetFeatures-d95e7aa545ce-activity.svg)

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
    N3["AdminPlatformCatalogController.GetFeatures"]
    N2 --> N3
    N4["GetFeaturesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.GetFeaturesAsync"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-GetFeatures-d95e7aa545ce-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `GetFeatures` |
| GetFeaturesQueryHandler | `Handle` |
| PlatformCatalogStore | `GetFeaturesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as GetFeaturesQueryHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetFeatures
    P1->>P2: Handle
    P2->>P3: GetFeaturesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. POST /api/admin/platform/features

Action: `CreateFeature`.

### Overview

Thực hiện thao tác `CreateFeature` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `CreateFeatureCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/platform/features` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/features` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/features` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/platform/features HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `CreateFeatureDefinitionRequest`:
```json
{
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |

### Response sample

Schema `FeatureDefinitionResponse` (ví dụ):
```json
{
  "featureId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `featureId` | Trường `FeatureId` của `FeatureDefinitionResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Choose an implemented system capability. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/features",
  "detail": "Choose an implemented system capability."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-CreateFeature-e76d58c454b3-activity.svg)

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
    N3["AdminPlatformCatalogController.CreateFeature"]
    N2 --> N3
    N4["CreateFeatureCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.FeatureCodeExistsAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-CreateFeature-e76d58c454b3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `CreateFeature` |
| CreateFeatureCommandHandler | `Handle` |
| PlatformCatalogStore | `FeatureCodeExistsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as CreateFeatureCommandHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: POST CreateFeature
    P1->>P2: Handle
    P2->>P3: FeatureCodeExistsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 10. PUT /api/admin/platform/features/{featureId}

Action: `UpdateFeature`.

### Overview

Cập nhật thao tác `UpdateFeature` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `UpdateFeatureCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/platform/features/{featureId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/features/{featureId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/features/{featureId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/platform/features/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `featureId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/features/{featureId:guid}` |

Body `request` — `UpdateFeatureDefinitionRequest`:
```json
{
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |

### Response sample

Schema `FeatureDefinitionResponse` (ví dụ):
```json
{
  "featureId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "status": "ACTIVE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `featureId` | Trường `FeatureId` của `FeatureDefinitionResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Basic membership access cannot be deactivated. Configure its quota instead. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/features/{featureId}",
  "detail": "Basic membership access cannot be deactivated. Configure its quota instead."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-UpdateFeature-26c0d4f2dae6-activity.svg)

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
    N3["AdminPlatformCatalogController.UpdateFeature"]
    N2 --> N3
    N4["UpdateFeatureCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminPlatformCatalogController-UpdateFeature-26c0d4f2dae6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `UpdateFeature` |
| UpdateFeatureCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as UpdateFeatureCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: PUT UpdateFeature
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 11. GET /api/admin/platform/quotas

Action: `GetQuotas`.

### Overview

Đọc/tra cứu thao tác `GetQuotas` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `GetQuotasQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/quotas` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/quotas` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/quotas` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/quotas HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<QuotaDefinitionResponse>` (ví dụ):
```json
[
  {
    "quotaId": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "unit": "Ví dụ",
    "description": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].quotaId` | Trường `QuotaId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].unit` | Trường `Unit` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-GetQuotas-faabc8bc00ff-activity.svg)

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
    N3["AdminPlatformCatalogController.GetQuotas"]
    N2 --> N3
    N4["GetQuotasQueryHandler.Handle"]
    N3 --> N4
    N5["PlatformCatalogStore.GetQuotasAsync"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-GetQuotas-faabc8bc00ff-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `GetQuotas` |
| GetQuotasQueryHandler | `Handle` |
| PlatformCatalogStore | `GetQuotasAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as GetQuotasQueryHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetQuotas
    P1->>P2: Handle
    P2->>P3: GetQuotasAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 12. POST /api/admin/platform/quotas

Action: `CreateQuota`.

### Overview

Thực hiện thao tác `CreateQuota` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `CreateQuotaCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/platform/quotas` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/quotas` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/quotas` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/platform/quotas HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `CreateQuotaDefinitionRequest`:
```json
{
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "unit": "Ví dụ",
  "description": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `unit` | Trường `Unit` của `CreateQuotaDefinitionRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `QuotaDefinitionResponse` (ví dụ):
```json
{
  "quotaId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "unit": "Ví dụ",
  "description": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `quotaId` | Trường `QuotaId` của `QuotaDefinitionResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `unit` | Trường `Unit` của `QuotaDefinitionResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Choose an implemented system quota. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/quotas",
  "detail": "Choose an implemented system quota."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-CreateQuota-dca68fc234fe-activity.svg)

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
    N3["AdminPlatformCatalogController.CreateQuota"]
    N2 --> N3
    N4["CreateQuotaCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformCatalogStore.QuotaCodeExistsAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/AdminPlatformCatalogController-CreateQuota-dca68fc234fe-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `CreateQuota` |
| CreateQuotaCommandHandler | `Handle` |
| PlatformCatalogStore | `QuotaCodeExistsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as CreateQuotaCommandHandler
    participant P3 as PlatformCatalogStore
    participant P4 as PostgreSQL
    P0->>P1: POST CreateQuota
    P1->>P2: Handle
    P2->>P3: QuotaCodeExistsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 13. PUT /api/admin/platform/quotas/{quotaId}

Action: `UpdateQuota`.

### Overview

Cập nhật thao tác `UpdateQuota` của `AdminPlatformCatalogController`. Luồng được xử lý bởi `UpdateQuotaCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/platform/quotas/{quotaId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/quotas/{quotaId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/quotas/{quotaId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/platform/quotas/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `quotaId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/quotas/{quotaId:guid}` |

Body `request` — `UpdateQuotaDefinitionRequest`:
```json
{
  "name": "Ví dụ",
  "unit": "Ví dụ",
  "description": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `unit` | Trường `Unit` của `UpdateQuotaDefinitionRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `QuotaDefinitionResponse` (ví dụ):
```json
{
  "quotaId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "unit": "Ví dụ",
  "description": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `quotaId` | Trường `QuotaId` của `QuotaDefinitionResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `unit` | Trường `Unit` của `QuotaDefinitionResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/quotas/{quotaId}",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminPlatformCatalogController-UpdateQuota-0420353d6c17-activity.svg)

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
    N3["AdminPlatformCatalogController.UpdateQuota"]
    N2 --> N3
    N4["UpdateQuotaCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminPlatformCatalogController-UpdateQuota-0420353d6c17-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminPlatformCatalogController | `UpdateQuota` |
| UpdateQuotaCommandHandler | `Handle` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminPlatformCatalogController
    participant P2 as UpdateQuotaCommandHandler
    participant P3 as PostgreSQL
    P0->>P1: PUT UpdateQuota
    P1->>P2: Handle
    P2->>P3: Truy vấn / lưu theo method source
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
