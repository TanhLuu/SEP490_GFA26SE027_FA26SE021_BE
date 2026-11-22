# SystemController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `SystemController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/system/info` | `Info` | [Chi tiết](#1-get-apisysteminfo) |

## 1. GET /api/system/info

Action: `Info`.

### Overview

Đọc/tra cứu thao tác `Info` của `SystemController`. Luồng được xử lý bởi controller và thành phần được gọi trực tiếp.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/system/info` |
| URL service (Compose Development) | `http://localhost:5201/api/system/info` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/system/info` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/system/info HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `` (ví dụ):
```json
{
  "service": "PlatformTenant",
  "status": "Running"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `service` | Trường `service` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"PlatformTenant"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"Running"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/SystemController-Info-d7a172ecdd6b-activity.svg)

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
    N3["SystemController.Info"]
    N2 --> N3
    N4["Trả HTTP 200"]
    N3 --> N4
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    End(("End"))
    N4 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/SystemController-Info-d7a172ecdd6b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SystemController | `Info` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SystemController
    P0->>P1: GET Info
    P1-->>P0: HTTP 200
```

</details>
