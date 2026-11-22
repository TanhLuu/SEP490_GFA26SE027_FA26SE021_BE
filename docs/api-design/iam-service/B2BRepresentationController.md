# B2BRepresentationController

IAM — tài khoản và phân quyền.
Nhóm API `B2BRepresentationController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/b2b/companies/{companyId}/representatives` | `Representatives` | [Chi tiết](#1-get-apiinternalb2bcompaniescompanyidrepresentatives) |

## 1. GET /api/internal/b2b/companies/{companyId}/representatives

Action: `Representatives`.

### Overview

Đọc/tra cứu thao tác `Representatives` của `B2BRepresentationController`. Luồng được xử lý bởi `GetB2BRepresentativesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/b2b/companies/{companyId:guid}/representatives` |
| URL service (Compose Development) | `http://localhost:5101/api/internal/b2b/companies/{companyId}/representatives` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `B2BLookup` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/b2b/companies/11111111-1111-4111-8111-111111111111/representatives HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/b2b/companies/{companyId:guid}/representatives` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<CompanyRepresentative>` (ví dụ):
```json
[
  {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "accountId": "11111111-1111-4111-8111-111111111111",
    "displayName": "Ví dụ"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |

### Activity Diagram

![Activity Diagram](diagrams/B2BRepresentationController-Representatives-2c807f2aaf70-activity.svg)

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
    N3["B2BRepresentationController.Representatives"]
    N2 --> N3
    N4["GetB2BRepresentativesQueryHandler.Handle"]
    N3 --> N4
    N5["CompanyOwnerLookup.LookupCompanyAsync"]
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

![Sequence Diagram](diagrams/B2BRepresentationController-Representatives-2c807f2aaf70-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| B2BRepresentationController | `Representatives` |
| GetB2BRepresentativesQueryHandler | `Handle` |
| CompanyOwnerLookup | `LookupCompanyAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as B2BRepresentationController
    participant P2 as GetB2BRepresentativesQueryHandler
    participant P3 as CompanyOwnerLookup
    participant P4 as PostgreSQL
    P0->>P1: GET Representatives
    P1->>P2: Handle
    P2->>P3: LookupCompanyAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
