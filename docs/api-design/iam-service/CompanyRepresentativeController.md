# CompanyRepresentativeController

IAM — tài khoản và phân quyền.
Nhóm API `CompanyRepresentativeController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/company/{companyId}/representative` | `Representative` | [Chi tiết](#1-get-apiinternalcompanycompanyidrepresentative) |

## 1. GET /api/internal/company/{companyId}/representative

Action: `Representative`.

### Overview

Đọc/tra cứu thao tác `Representative` của `CompanyRepresentativeController`. Luồng được xử lý bởi `CompanyRepresentativeQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/company/{companyId:guid}/representative` |
| URL service (Compose Development) | `http://localhost:5101/api/internal/company/{companyId}/representative` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CompanyService` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/company/11111111-1111-4111-8111-111111111111/representative HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/internal/company/{companyId:guid}/representative` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `CompanyRepresentativeName` (ví dụ):
```json
{
  "displayName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `displayName` | Tên hiển thị | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 403 | `SERVICE_COMPANY_SCOPE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_COMPANY_ID",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyRepresentativeController-Representative-356159569349-activity.svg)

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
    N3["CompanyRepresentativeController.Representative"]
    N2 --> N3
    N4["CompanyRepresentativeQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyOwnerLookup.LookupCompanyAsync"]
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

![Sequence Diagram](diagrams/CompanyRepresentativeController-Representative-356159569349-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyRepresentativeController | `Representative` |
| CompanyRepresentativeQueryHandler | `Handle` |
| CompanyOwnerLookup | `LookupCompanyAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyRepresentativeController
    participant P2 as CompanyRepresentativeQueryHandler
    participant P3 as CompanyOwnerLookup
    participant P4 as PostgreSQL
    P0->>P1: GET Representative
    P1->>P2: Handle
    P2->>P3: LookupCompanyAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
