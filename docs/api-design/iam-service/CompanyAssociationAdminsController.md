# CompanyAssociationAdminsController

IAM — tài khoản và phân quyền.
Nhóm API `CompanyAssociationAdminsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/company/association-admins` | `Lookup` | [Chi tiết](#1-post-apiinternalcompanyassociation-admins) |

## 1. POST /api/internal/company/association-admins

Action: `Lookup`.

### Overview

Thực hiện thao tác `Lookup` của `CompanyAssociationAdminsController`. Luồng được xử lý bởi `GetAssociationAdminsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/company/association-admins` |
| URL service (Compose Development) | `http://localhost:5101/api/internal/company/association-admins` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CompanyService` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/internal/company/association-admins HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `Input`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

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

![Activity Diagram](diagrams/CompanyAssociationAdminsController-Lookup-723097c1a144-activity.svg)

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
    N3["CompanyAssociationAdminsController.Lookup"]
    N2 --> N3
    N4["GetAssociationAdminsQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/CompanyAssociationAdminsController-Lookup-723097c1a144-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyAssociationAdminsController | `Lookup` |
| GetAssociationAdminsQueryHandler | `Handle` |
| RoleHolderReader | `ActiveHoldersAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyAssociationAdminsController
    participant P2 as GetAssociationAdminsQueryHandler
    participant P3 as RoleHolderReader
    participant P4 as PostgreSQL
    P0->>P1: POST Lookup
    P1->>P2: Handle
    P2->>P3: ActiveHoldersAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
