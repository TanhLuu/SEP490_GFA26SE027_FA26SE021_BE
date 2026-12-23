# RecommendedPostsController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `RecommendedPostsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

Chỉ trả gợi ý có căn cứ từ các phiên bản bài hiện hành, còn hiệu lực, ngược chiều mua bán và cùng phạm vi hiệp hội. Ẩn đối tác trên một bài của tôi áp dụng cho bài đó ở mọi hiệp hội, không ẩn gợi ý ở chiều ngược lại.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/b2b/recommended-posts` | `List` | [Chi tiết](#1-get-apicompaniescompanyidb2brecommended-posts) |

## 1. GET /api/companies/{companyId}/b2b/recommended-posts

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `RecommendedPostsController`. Luồng được xử lý bởi `GetRecommendedPostsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/recommended-posts` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/recommended-posts` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/recommended-posts` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/recommended-posts?tenantId=11111111-1111-4111-8111-111111111111&page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/recommended-posts` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `productCategoryId` | query | `string (GUID)` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "businessNeedId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "companyName": "Ví dụ",
      "title": "Ví dụ",
      "description": "Ví dụ",
      "needType": "Ví dụ",
      "recommendedAt": null,
      "productCategory": {
        "id": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "parentName": null
      },
      "matchedPostTitle": "Ví dụ",
      "trade": { "price": null, "priceBasis": "TOTAL", "quantity": null, "unitId": null },
      "unitName": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<RecommendedPostView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].businessNeedId` | Trường `BusinessNeedId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyName` | Trường `CompanyName` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].title` | Trường `Title` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].needType` | Trường `NeedType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendedAt` | Trường `RecommendedAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].productCategory` | Trường `ProductCategory` của `PagedResult` | `ProductCategorySummary` | Cho phép null | Xem Validation | `{"id":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ","parentName":null}` |
| `items[].productCategory.id` | Trường `Id` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].productCategory.code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].productCategory.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].productCategory.parentName` | Trường `ParentName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].matchedPostTitle` | Tiêu đề bài của doanh nghiệp mình được ghép với bài này | `string` | Cho phép null | Xem Validation | `"Ví dụ"` |
| `items[].trade` | Giá, số lượng và điều kiện của bài (cùng cấu trúc `trade` của bài đăng) | `BusinessNeedTradeDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].unitName` | Tên đơn vị tính | `string` | Cho phép null | Xem Validation | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NEED_SEARCH_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_COMPANY",
  "code": "INVALID_COMPANY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/RecommendedPostsController-List-a07b1be0af0b-activity.svg)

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
    N3["RecommendedPostsController.List"]
    N2 --> N3
    N4["GetRecommendedPostsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendedPostStore.ListAsync"]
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

![Sequence Diagram](diagrams/RecommendedPostsController-List-a07b1be0af0b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| RecommendedPostsController | `List` |
| GetRecommendedPostsQueryHandler | `Handle` |
| RecommendedPostStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as RecommendedPostsController
    participant P2 as GetRecommendedPostsQueryHandler
    participant P3 as RecommendedPostStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
