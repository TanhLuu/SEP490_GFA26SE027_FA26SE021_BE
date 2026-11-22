# PublicAssociationLegalBadgeController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `PublicAssociationLegalBadgeController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/public/associations/{tenantId}/legal-badge` | `Get` | [Chi tiết](#1-get-apipublicassociationstenantidlegal-badge) |

## 1. GET /api/public/associations/{tenantId}/legal-badge

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PublicAssociationLegalBadgeController`. Luồng được xử lý bởi `GetAssociationLegalBadgeQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/public/associations/{tenantId:guid}/legal-badge` |
| URL service (Compose Development) | `http://localhost:5201/api/public/associations/{tenantId}/legal-badge` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/public/associations/{tenantId}/legal-badge` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/public/associations/11111111-1111-4111-8111-111111111111/legal-badge HTTP/1.1
Host: localhost:5201
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/public/associations/{tenantId:guid}/legal-badge` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationLegalBadge` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "verified": false,
  "verifiedAt": null,
  "reverificationOverdue": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `verified` | Trường `Verified` của `AssociationLegalBadge` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalBadge` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reverificationOverdue` | Trường `ReverificationOverdue` của `AssociationLegalBadge` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |

### Activity Diagram

![Activity Diagram](diagrams/PublicAssociationLegalBadgeController-Get-6c26b5a00ecd-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PublicAssociationLegalBadgeController.Get"]
    N1 --> N2
    N3["GetAssociationLegalBadgeQueryHandler.Handle"]
    N2 --> N3
    N4["AssociationVerificationContext.OpenAsync"]
    N3 --> N4
    N5["AssociationVerificationStore.OpenAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PublicAssociationLegalBadgeController-Get-6c26b5a00ecd-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PublicAssociationLegalBadgeController | `Get` |
| GetAssociationLegalBadgeQueryHandler | `Handle` |
| AssociationVerificationContext | `OpenAsync` |
| AssociationVerificationStore | `OpenAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PublicAssociationLegalBadgeController
    participant P2 as GetAssociationLegalBadgeQueryHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: OpenAsync
    P3->>P4: OpenAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
