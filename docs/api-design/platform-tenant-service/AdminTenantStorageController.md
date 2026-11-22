# AdminTenantStorageController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminTenantStorageController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/tenants/{tenantId}/storage` | `Get` | [Chi tiết](#1-get-apiadmintenantstenantidstorage) |
| 2 | `POST` | `/api/admin/tenants/{tenantId}/storage/ensure` | `Ensure` | [Chi tiết](#2-post-apiadmintenantstenantidstorageensure) |

## 1. GET /api/admin/tenants/{tenantId}/storage

Action: `Get`.

### Overview

Mục đích: Reads each service's state; nothing is created.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/storage` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/storage` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/storage` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111/storage HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/storage` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantStorageResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "ready": false,
  "services": [
    {
      "service": "Ví dụ",
      "status": "ACTIVE",
      "failureCode": null
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `ready` | Trường `Ready` của `TenantStorageResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `services` | Trường `Services` của `TenantStorageResponse` | `array<TenantStorageServiceStatus>` | Không nullable theo kiểu | Xem Validation | `[{"service":"Ví dụ","status":"ACTIVE","failureCode":null}]` |
| `services[].service` | Trường `Service` của `TenantStorageResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `services[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `services[].failureCode` | Trường `FailureCode` của `TenantStorageResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantStorageController-Get-fd2eada6eb05-activity.svg)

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
    N3["AdminTenantStorageController.Get"]
    N2 --> N3
    N4["GetTenantStorageStatusQueryHandler.Handle"]
    N3 --> N4
    N5["ServiceTenantStorage.StatusAsync"]
    N4 --> N5
    N6["Trả HTTP 200"]
    N5 --> N6
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N6 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminTenantStorageController-Get-fd2eada6eb05-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantStorageController | `Get` |
| GetTenantStorageStatusQueryHandler | `Handle` |
| ServiceTenantStorage | `StatusAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantStorageController
    participant P2 as GetTenantStorageStatusQueryHandler
    participant P3 as ServiceTenantStorage
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: StatusAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/admin/tenants/{tenantId}/storage/ensure

Action: `Ensure`.

### Overview

Mục đích: Retries making the storage ready in every enabled service (idempotent), then reports each state. An association whose payment is verified is activated by the integration worker once every service is ready.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/storage/ensure` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/storage/ensure` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/storage/ensure` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants/11111111-1111-4111-8111-111111111111/storage/ensure HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/storage/ensure` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantStorageResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "ready": false,
  "services": [
    {
      "service": "Ví dụ",
      "status": "ACTIVE",
      "failureCode": null
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `ready` | Trường `Ready` của `TenantStorageResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `services` | Trường `Services` của `TenantStorageResponse` | `array<TenantStorageServiceStatus>` | Không nullable theo kiểu | Xem Validation | `[{"service":"Ví dụ","status":"ACTIVE","failureCode":null}]` |
| `services[].service` | Trường `Service` của `TenantStorageResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `services[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `services[].failureCode` | Trường `FailureCode` của `TenantStorageResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantStorageController-Ensure-91363498c46d-activity.svg)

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
    N3["AdminTenantStorageController.Ensure"]
    N2 --> N3
    N4["EnsureTenantStorageCommandHandler.Handle"]
    N3 --> N4
    N5["ServiceTenantStorage.EnsureReadyAsync"]
    N4 --> N5
    N6["Trả HTTP 200"]
    N5 --> N6
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N6 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminTenantStorageController-Ensure-91363498c46d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantStorageController | `Ensure` |
| EnsureTenantStorageCommandHandler | `Handle` |
| ServiceTenantStorage | `EnsureReadyAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantStorageController
    participant P2 as EnsureTenantStorageCommandHandler
    participant P3 as ServiceTenantStorage
    P0->>P1: POST Ensure
    P1->>P2: Handle
    P2->>P3: EnsureReadyAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
