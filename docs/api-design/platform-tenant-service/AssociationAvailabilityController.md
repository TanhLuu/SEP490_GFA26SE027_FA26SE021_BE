# AssociationAvailabilityController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AssociationAvailabilityController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/associations/{tenantId}/availability` | `Get` | [Chi tiết](#1-get-apiassociationstenantidavailability) |

## 1. GET /api/associations/{tenantId}/availability

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AssociationAvailabilityController`. Luồng được xử lý bởi `GetAssociationAvailabilityQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/associations/{tenantId:guid}/availability` |
| URL service (Compose Development) | `http://localhost:5201/api/associations/{tenantId}/availability` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/associations/{tenantId}/availability` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/associations/11111111-1111-4111-8111-111111111111/availability HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/associations/{tenantId:guid}/availability` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationAvailabilityView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "reason": null,
  "changedAt": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `reason` | Trường `Reason` của `AssociationAvailabilityView` | `string` | Cho phép null | Xem Validation | `null` |
| `changedAt` | Trường `ChangedAt` của `AssociationAvailabilityView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `AssociationAvailabilityView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/AssociationAvailabilityController-Get-b39583c29194-activity.svg)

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
    N3["AssociationAvailabilityController.Get"]
    N2 --> N3
    N4["GetAssociationAvailabilityQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/AssociationAvailabilityController-Get-b39583c29194-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationAvailabilityController | `Get` |
| GetAssociationAvailabilityQueryHandler | `Handle` |
| TenantAvailabilityStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationAvailabilityController
    participant P2 as GetAssociationAvailabilityQueryHandler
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
