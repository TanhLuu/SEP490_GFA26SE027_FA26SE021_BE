# ProductCategoriesAdminController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `ProductCategoriesAdminController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/product-categories` | `List` | [Chi tiết](#1-get-apiadminproduct-categories) |
| 2 | `POST` | `/api/admin/product-categories` | `Create` | [Chi tiết](#2-post-apiadminproduct-categories) |
| 3 | `PUT` | `/api/admin/product-categories/{id}` | `Update` | [Chi tiết](#3-put-apiadminproduct-categoriesid) |
| 4 | `DELETE` | `/api/admin/product-categories/{id}` | `Delete` | [Chi tiết](#4-delete-apiadminproduct-categoriesid) |

## 1. GET /api/admin/product-categories

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `ProductCategoriesAdminController`. Luồng được xử lý bởi `ListProductCategoriesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/product-categories` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/product-categories` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/product-categories` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/product-categories?rootsOnly=false&page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `search` | query | `string` | Default: `null` | Xem Validation |
| `active` | query | `boolean` | Default: `null` | Xem Validation |
| `parentId` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `rootsOnly` | query | `boolean` | Default: `false` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "productCategoryId": "11111111-1111-4111-8111-111111111111",
      "parentId": null,
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "sortOrder": null,
      "isActive": true,
      "version": 1,
      "parentName": null,
      "parentActive": false
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<ProductCategoryItem>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].productCategoryId` | Trường `ProductCategoryId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].parentId` | Trường `ParentId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].sortOrder` | Trường `SortOrder` của `PagedResult` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].isActive` | Trường `IsActive` của `PagedResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `items[].version` | Trường `Version` của `PagedResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].parentName` | Trường `ParentName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].parentActive` | Trường `ParentActive` của `PagedResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRODUCT_CATEGORY_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "PRODUCT_CATEGORY_INVALID",
  "code": "PRODUCT_CATEGORY_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ProductCategoriesAdminController-List-c7dd0f16377e-activity.svg)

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
    N3["ProductCategoriesAdminController.List"]
    N2 --> N3
    N4["ListProductCategoriesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ProductCategoryStore.ListAsync"]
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

![Sequence Diagram](diagrams/ProductCategoriesAdminController-List-c7dd0f16377e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ProductCategoriesAdminController | `List` |
| ListProductCategoriesQueryHandler | `Handle` |
| ProductCategoryStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ProductCategoriesAdminController
    participant P2 as ListProductCategoriesQueryHandler
    participant P3 as ProductCategoryStore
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

## 2. POST /api/admin/product-categories

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `ProductCategoriesAdminController`. Luồng được xử lý bởi `SaveProductCategoryCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/product-categories` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/product-categories` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/product-categories` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/product-categories HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `ProductCategoryInput`:
```json
{
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "parentId": null,
  "sortOrder": null,
  "isActive": true,
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `parentId` | Trường `ParentId` của `ProductCategoryInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `sortOrder` | Trường `SortOrder` của `ProductCategoryInput` | `integer` | Cho phép null | Xem Validation | `null` |
| `isActive` | Trường `IsActive` của `ProductCategoryInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `expectedVersion` | Trường `ExpectedVersion` của `ProductCategoryInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `ProductCategoryItem` (ví dụ):
```json
{
  "productCategoryId": "11111111-1111-4111-8111-111111111111",
  "parentId": null,
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "sortOrder": null,
  "isActive": true,
  "version": 1,
  "parentName": null,
  "parentActive": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `productCategoryId` | Trường `ProductCategoryId` của `ProductCategoryItem` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `parentId` | Trường `ParentId` của `ProductCategoryItem` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sortOrder` | Trường `SortOrder` của `ProductCategoryItem` | `integer` | Cho phép null | Xem Validation | `null` |
| `isActive` | Trường `IsActive` của `ProductCategoryItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `version` | Trường `Version` của `ProductCategoryItem` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `parentName` | Trường `ParentName` của `ProductCategoryItem` | `string` | Cho phép null | Xem Validation | `null` |
| `parentActive` | Trường `ParentActive` của `ProductCategoryItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRODUCT_CATEGORY_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `PRODUCT_CATEGORY_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "PRODUCT_CATEGORY_INVALID",
  "code": "PRODUCT_CATEGORY_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ProductCategoriesAdminController-Create-5db6fdef8cc2-activity.svg)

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
    N3["ProductCategoriesAdminController.Create"]
    N2 --> N3
    N4["SaveProductCategoryCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ProductCategoryStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/ProductCategoriesAdminController-Create-5db6fdef8cc2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ProductCategoriesAdminController | `Create` |
| SaveProductCategoryCommandHandler | `Handle` |
| ProductCategoryStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ProductCategoriesAdminController
    participant P2 as SaveProductCategoryCommandHandler
    participant P3 as ProductCategoryStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: TransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. PUT /api/admin/product-categories/{id}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `ProductCategoriesAdminController`. Luồng được xử lý bởi `SaveProductCategoryCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/product-categories/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/product-categories/{id}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/product-categories/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/product-categories/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/product-categories/{id:guid}` |

Body `input` — `ProductCategoryInput`:
```json
{
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "parentId": null,
  "sortOrder": null,
  "isActive": true,
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `parentId` | Trường `ParentId` của `ProductCategoryInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `sortOrder` | Trường `SortOrder` của `ProductCategoryInput` | `integer` | Cho phép null | Xem Validation | `null` |
| `isActive` | Trường `IsActive` của `ProductCategoryInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `expectedVersion` | Trường `ExpectedVersion` của `ProductCategoryInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `ProductCategoryItem` (ví dụ):
```json
{
  "productCategoryId": "11111111-1111-4111-8111-111111111111",
  "parentId": null,
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "sortOrder": null,
  "isActive": true,
  "version": 1,
  "parentName": null,
  "parentActive": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `productCategoryId` | Trường `ProductCategoryId` của `ProductCategoryItem` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `parentId` | Trường `ParentId` của `ProductCategoryItem` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sortOrder` | Trường `SortOrder` của `ProductCategoryItem` | `integer` | Cho phép null | Xem Validation | `null` |
| `isActive` | Trường `IsActive` của `ProductCategoryItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `version` | Trường `Version` của `ProductCategoryItem` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `parentName` | Trường `ParentName` của `ProductCategoryItem` | `string` | Cho phép null | Xem Validation | `null` |
| `parentActive` | Trường `ParentActive` của `ProductCategoryItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRODUCT_CATEGORY_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `PRODUCT_CATEGORY_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "PRODUCT_CATEGORY_INVALID",
  "code": "PRODUCT_CATEGORY_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ProductCategoriesAdminController-Update-0ec3035e0a2b-activity.svg)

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
    N3["ProductCategoriesAdminController.Update"]
    N2 --> N3
    N4["SaveProductCategoryCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ProductCategoryStore.TransactionAsync"]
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

![Sequence Diagram](diagrams/ProductCategoriesAdminController-Update-0ec3035e0a2b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ProductCategoriesAdminController | `Update` |
| SaveProductCategoryCommandHandler | `Handle` |
| ProductCategoryStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ProductCategoriesAdminController
    participant P2 as SaveProductCategoryCommandHandler
    participant P3 as ProductCategoryStore
    participant P4 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: Handle
    P2->>P3: TransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. DELETE /api/admin/product-categories/{id}

Action: `Delete`.

### Overview

Xóa/thu hồi thao tác `Delete` của `ProductCategoriesAdminController`. Luồng được xử lý bởi `DeleteProductCategoryCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/admin/product-categories/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/product-categories/{id}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/product-categories/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

### Request sample

```http
DELETE /api/admin/product-categories/11111111-1111-4111-8111-111111111111?expectedVersion=1 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/product-categories/{id:guid}` |
| `expectedVersion` | query | `integer (int64)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PRODUCT_CATEGORY_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRODUCT_CATEGORY_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `PRODUCT_CATEGORY_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PRODUCT_CATEGORY_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "PRODUCT_CATEGORY_INVALID",
  "code": "PRODUCT_CATEGORY_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/ProductCategoriesAdminController-Delete-28d9191a593f-activity.svg)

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
    N3["ProductCategoriesAdminController.Delete"]
    N2 --> N3
    N4["DeleteProductCategoryCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ProductCategoryStore.TransactionAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/ProductCategoriesAdminController-Delete-28d9191a593f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ProductCategoriesAdminController | `Delete` |
| DeleteProductCategoryCommandHandler | `Handle` |
| ProductCategoryStore | `TransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ProductCategoriesAdminController
    participant P2 as DeleteProductCategoryCommandHandler
    participant P3 as ProductCategoryStore
    participant P4 as PostgreSQL
    P0->>P1: DELETE Delete
    P1->>P2: Handle
    P2->>P3: TransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
