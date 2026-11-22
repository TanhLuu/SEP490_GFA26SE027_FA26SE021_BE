# PaymentActivityController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `PaymentActivityController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/payments/tenants/{id}/activity` | `Get` | [Chi tiết](#1-get-apiinternalpaymentstenantsidactivity) |

## 1. GET /api/internal/payments/tenants/{id}/activity

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PaymentActivityController`. Luồng được xử lý bởi `GetTenantPaymentActivityQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/payments/tenants/{id:guid}/activity` |
| URL service (Compose Development) | `http://localhost:5201/api/internal/payments/tenants/{id}/activity` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingActivity,IamTenantActivity` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/payments/tenants/11111111-1111-4111-8111-111111111111/activity HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/payments/tenants/{id:guid}/activity` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantPaymentActivityView` (ví dụ):
```json
{
  "resourceId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `resourceId` | Trường `ResourceId` của `TenantPaymentActivityView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `version` | Trường `Version` của `TenantPaymentActivityView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/PaymentActivityController-Get-591244b91df1-activity.svg)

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
    N3["PaymentActivityController.Get"]
    N2 --> N3
    N4["GetTenantPaymentActivityQueryHandler.Handle"]
    N3 --> N4
    N5["TenantAvailabilityStore.TenantAsync"]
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

![Sequence Diagram](diagrams/PaymentActivityController-Get-591244b91df1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PaymentActivityController | `Get` |
| GetTenantPaymentActivityQueryHandler | `Handle` |
| TenantAvailabilityStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PaymentActivityController
    participant P2 as GetTenantPaymentActivityQueryHandler
    participant P3 as TenantAvailabilityStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: TenantAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
