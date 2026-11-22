# ProductCategoriesController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `ProductCategoriesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/product-categories` | `Tree` | [Chi tiết](#1-get-apiproduct-categories) |

## 1. GET /api/product-categories

Action: `Tree`.

### Overview

Đọc/tra cứu thao tác `Tree` của `ProductCategoriesController`. Luồng được xử lý bởi `GetProductCategoryTreeQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/product-categories` |
| URL service (Compose Development) | `http://localhost:5501/api/product-categories` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/product-categories` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/product-categories HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<ProductCategoryNode>` (ví dụ):
```json
[
  {
    "productCategoryId": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "sortOrder": null,
    "children": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].productCategoryId` | Trường `ProductCategoryId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].sortOrder` | Trường `SortOrder` của `IReadOnlyList` | `integer` | Cho phép null | Xem Validation | `null` |
| `[].children` | Trường `Children` của `IReadOnlyList` | `array<ProductCategoryNode>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "TRUSTED_ACTOR_REQUIRED",
  "code": "TRUSTED_ACTOR_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ProductCategoriesController-Tree-b506b9411437-activity.svg)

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
    N3["ProductCategoriesController.Tree"]
    N2 --> N3
    N4["GetProductCategoryTreeQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ProductCategoryStore.ActiveTreeAsync"]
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

![Sequence Diagram](diagrams/ProductCategoriesController-Tree-b506b9411437-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ProductCategoriesController | `Tree` |
| GetProductCategoryTreeQueryHandler | `Handle` |
| ProductCategoryStore | `ActiveTreeAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ProductCategoriesController
    participant P2 as GetProductCategoryTreeQueryHandler
    participant P3 as ProductCategoryStore
    participant P4 as PostgreSQL
    P0->>P1: GET Tree
    P1->>P2: Handle
    P2->>P3: ActiveTreeAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
