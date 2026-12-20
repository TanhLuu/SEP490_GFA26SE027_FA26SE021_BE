# PlatformSupportRecipientsController

IAM — tài khoản và phân quyền.
Nhóm API `PlatformSupportRecipientsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/platform-tenant/support-recipients` | `Get` | [Chi tiết](#1-get-apiinternalplatform-tenantsupport-recipients) |

## 1. GET /api/internal/platform-tenant/support-recipients

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PlatformSupportRecipientsController`. Luồng được xử lý bởi `GetSupportRecipientsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/platform-tenant/support-recipients` |
| URL service (Compose Development) | `http://localhost:5101/api/internal/platform-tenant/support-recipients` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `PlatformSupportRecipients` (scope `iam.support-recipients.read`) |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/platform-tenant/support-recipients?side=V%C3%AD+d%E1%BB%A5 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `side` | query | `string` | Default: Không khai báo | Xem Validation |
| `tenantId` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `companyId` | query | `string (GUID)` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<string (GUID)>` (ví dụ):
```json
[
  "11111111-1111-4111-8111-111111111111"
]
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/PlatformSupportRecipientsController-Get-62911692d893-activity.svg)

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
    N3["PlatformSupportRecipientsController.Get"]
    N2 --> N3
    N4["GetSupportRecipientsQueryHandler.Handle"]
    N3 --> N4
    N5["RoleHolderReader.ActiveHoldersAsync"]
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

![Sequence Diagram](diagrams/PlatformSupportRecipientsController-Get-62911692d893-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PlatformSupportRecipientsController | `Get` |
| GetSupportRecipientsQueryHandler | `Handle` |
| RoleHolderReader | `ActiveHoldersAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PlatformSupportRecipientsController
    participant P2 as GetSupportRecipientsQueryHandler
    participant P3 as RoleHolderReader
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ActiveHoldersAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
