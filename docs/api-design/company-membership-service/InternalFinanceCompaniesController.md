# InternalFinanceCompaniesController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `InternalFinanceCompaniesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/billing/company-search` | `Search` | [Chi tiết](#1-get-apiinternalbillingcompany-search) |

## 1. GET /api/internal/billing/company-search

Action: `Search`.

### Overview

Billing hỏi những doanh nghiệp đã xác minh có tên khớp từ khóa (bỏ qua hoa thường và dấu) để lọc danh sách hóa đơn của hiệp hội. Chỉ trả mã doanh nghiệp. Luồng được xử lý bởi `SearchFinanceCompaniesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/billing/company-search` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/billing/company-search` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `BillingActivity` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/internal/billing/company-search?search=V%C3%AD+d%E1%BB%A5 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `search` | query | `string` | Default: Không khai báo | Xem Validation |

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
| 400 | `INVALID_COMPANY_SEARCH` | Từ khóa phải có 1–100 ký tự in được. |
| 400 | `COMPANY_SEARCH_TOO_BROAD` | Hơn 10.000 doanh nghiệp khớp từ khóa. |

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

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
    N3["InternalFinanceCompaniesController.Search"]
    N2 --> N3
    N4["SearchFinanceCompaniesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyDirectoryStore.SearchVerifiedCompanyIdsAsync"]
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

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalFinanceCompaniesController | `Search` |
| SearchFinanceCompaniesQueryHandler | `Handle` |
| CompanyDirectoryStore | `SearchVerifiedCompanyIdsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalFinanceCompaniesController
    participant P2 as SearchFinanceCompaniesQueryHandler
    participant P3 as CompanyDirectoryStore
    participant P4 as PostgreSQL
    P0->>P1: GET Search
    P1->>P2: Handle
    P2->>P3: SearchVerifiedCompanyIdsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
