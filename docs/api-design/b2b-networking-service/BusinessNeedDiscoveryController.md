# BusinessNeedDiscoveryController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `BusinessNeedDiscoveryController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

Hai doanh nghiệp đã chặn nhau theo một trong hai chiều sẽ không thấy bài của nhau khi tìm kiếm hoặc mở chi tiết. Bộ lọc chạy trước khi phân trang. Chi tiết bài có thể trả thêm `connection` với `connectionId`, `status`, `isIncoming`, `version` và `retryAt` nếu đang trong thời gian chờ gửi lại. Mobile giữ `tenantId` của nguồn khi mở bài và hồ sơ.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/b2b/needs` | `Search` | [Chi tiết](#1-get-apitenantstenantidb2bneeds) |
| 2 | `GET` | `/api/tenants/{tenantId}/b2b/needs/{businessNeedId}` | `Get` | [Chi tiết](#2-get-apitenantstenantidb2bneedsbusinessneedid) |

## 1. GET /api/tenants/{tenantId}/b2b/needs

Action: `Search`.

### Overview

Đọc/tra cứu thao tác `Search` của `BusinessNeedDiscoveryController`. Luồng được xử lý bởi `SearchBusinessNeedsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/b2b/needs` |
| URL service (Compose Development) | `http://localhost:5501/api/tenants/{tenantId}/b2b/needs` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/tenants/{tenantId}/b2b/needs` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/b2b/needs?keyword=V%C3%AD+d%E1%BB%A5&needType=V%C3%AD+d%E1%BB%A5&companyId=11111111-1111-4111-8111-111111111111&page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/b2b/needs` |
| `keyword` | query | `string` | Default: Không khai báo | Xem Validation |
| `needType` | query | `string` | Default: Không khai báo | Xem Validation |
| `companyId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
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
      "createdByAccountId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": "Ví dụ",
      "needType": "Ví dụ",
      "status": "ACTIVE",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1,
      "associationScopeTenantIds": [
        "11111111-1111-4111-8111-111111111111"
      ],
      "trade": {
        "price": null,
        "priceBasis": "Ví dụ",
        "quantity": null,
        "unitId": null,
        "location": null,
        "requiredFrom": null,
        "requiredUntil": null,
        "specification": null,
        "minOrderQuantity": null,
        "packContentQuantity": null,
        "packContentUnitId": null
      },
      "companyName": "Ví dụ",
      "unitName": null,
      "expiresAt": null,
      "packContentUnitName": null,
      "productCategory": {
        "id": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "parentName": null
      }
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<BusinessNeedView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].businessNeedId` | Trường `BusinessNeedId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].createdByAccountId` | Trường `CreatedByAccountId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].needType` | Trường `NeedType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].version` | Trường `Version` của `PagedResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].associationScopeTenantIds` | Trường `AssociationScopeTenantIds` của `PagedResult` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `items[].trade` | Trường `Trade` của `PagedResult` | `BusinessNeedTradeDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].trade.price` | Trường `Price` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].trade.priceBasis` | Trường `PriceBasis` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].trade.quantity` | Trường `Quantity` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].trade.unitId` | Trường `UnitId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].trade.location` | Trường `Location` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].trade.requiredFrom` | Trường `RequiredFrom` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].trade.requiredUntil` | Trường `RequiredUntil` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].trade.specification` | Trường `Specification` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].trade.minOrderQuantity` | Trường `MinOrderQuantity` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].trade.packContentQuantity` | Trường `PackContentQuantity` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].trade.packContentUnitId` | Trường `PackContentUnitId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].unitName` | Trường `UnitName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].companyName` | Tên doanh nghiệp đăng bài | `string` | Bỏ qua khi không có | Xem Validation | `"Ví dụ"` |
| `items[].expiresAt` | Trường `ExpiresAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].packContentUnitName` | Trường `PackContentUnitName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].productCategory` | Trường `ProductCategory` của `PagedResult` | `ProductCategorySummary` | Cho phép null | Xem Validation | `{"id":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ","parentName":null}` |
| `items[].productCategory.id` | Trường `Id` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].productCategory.code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].productCategory.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].productCategory.parentName` | Trường `ParentName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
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
| 400 | `INVALID_NEED_SEARCH_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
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

![Activity Diagram](diagrams/BusinessNeedDiscoveryController-Search-f6c183dea97a-activity.svg)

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
    N3["BusinessNeedDiscoveryController.Search"]
    N2 --> N3
    N4["SearchBusinessNeedsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedAuthorization.RequireActiveCompanyAsync"]
    N5 --> N6
    N7["BusinessNeedStore.IsCompanyActiveAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessNeedDiscoveryController-Search-f6c183dea97a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedDiscoveryController | `Search` |
| SearchBusinessNeedsQueryHandler | `Handle` |
| BusinessNeedAuthorization | `RequireActiveCompanyAsync` |
| BusinessNeedStore | `IsCompanyActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedDiscoveryController
    participant P2 as SearchBusinessNeedsQueryHandler
    participant P3 as BusinessNeedAuthorization
    participant P4 as BusinessNeedStore
    participant P5 as PostgreSQL
    P0->>P1: GET Search
    P1->>P2: Handle
    P2->>P3: RequireActiveCompanyAsync
    P3->>P4: IsCompanyActiveAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/tenants/{tenantId}/b2b/needs/{businessNeedId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `BusinessNeedDiscoveryController`. Luồng được xử lý bởi `GetBusinessNeedQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/b2b/needs/{businessNeedId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/tenants/{tenantId}/b2b/needs/{businessNeedId}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/tenants/{tenantId}/b2b/needs/{businessNeedId}` |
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
GET /api/tenants/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/b2b/needs/{businessNeedId:guid}` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/b2b/needs/{businessNeedId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `BusinessNeedView` (ví dụ):
```json
{
  "businessNeedId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": "Ví dụ",
  "needType": "Ví dụ",
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "associationScopeTenantIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "trade": {
    "price": null,
    "priceBasis": "Ví dụ",
    "quantity": null,
    "unitId": null,
    "location": null,
    "requiredFrom": null,
    "requiredUntil": null,
    "specification": null,
    "minOrderQuantity": null,
    "packContentQuantity": null,
    "packContentUnitId": null
  },
  "companyName": "Ví dụ",
  "unitName": null,
  "expiresAt": null,
  "packContentUnitName": null,
  "productCategory": {
    "id": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "parentName": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `businessNeedId` | Trường `BusinessNeedId` của `BusinessNeedView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `BusinessNeedView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `BusinessNeedView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `needType` | Trường `NeedType` của `BusinessNeedView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `BusinessNeedView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `associationScopeTenantIds` | Trường `AssociationScopeTenantIds` của `BusinessNeedView` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `trade` | Trường `Trade` của `BusinessNeedView` | `BusinessNeedTradeDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `trade.price` | Trường `Price` của `BusinessNeedView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.priceBasis` | Trường `PriceBasis` của `BusinessNeedView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `trade.quantity` | Trường `Quantity` của `BusinessNeedView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.unitId` | Trường `UnitId` của `BusinessNeedView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `trade.location` | Trường `Location` của `BusinessNeedView` | `string` | Cho phép null | Xem Validation | `null` |
| `trade.requiredFrom` | Trường `RequiredFrom` của `BusinessNeedView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `trade.requiredUntil` | Trường `RequiredUntil` của `BusinessNeedView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `trade.specification` | Trường `Specification` của `BusinessNeedView` | `string` | Cho phép null | Xem Validation | `null` |
| `trade.minOrderQuantity` | Trường `MinOrderQuantity` của `BusinessNeedView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.packContentQuantity` | Trường `PackContentQuantity` của `BusinessNeedView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.packContentUnitId` | Trường `PackContentUnitId` của `BusinessNeedView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `unitName` | Trường `UnitName` của `BusinessNeedView` | `string` | Cho phép null | Xem Validation | `null` |
| `companyName` | Tên doanh nghiệp đăng bài | `string` | Bỏ qua khi không có | Xem Validation | `"Ví dụ"` |
| `expiresAt` | Trường `ExpiresAt` của `BusinessNeedView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `packContentUnitName` | Trường `PackContentUnitName` của `BusinessNeedView` | `string` | Cho phép null | Xem Validation | `null` |
| `productCategory` | Trường `ProductCategory` của `BusinessNeedView` | `ProductCategorySummary` | Cho phép null | Xem Validation | `{"id":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ","parentName":null}` |
| `productCategory.id` | Trường `Id` của `BusinessNeedView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `productCategory.code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `productCategory.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `productCategory.parentName` | Trường `ParentName` của `BusinessNeedView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NEED_QUERY_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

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

![Activity Diagram](diagrams/BusinessNeedDiscoveryController-Get-9f80c2b6ef84-activity.svg)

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
    N3["BusinessNeedDiscoveryController.Get"]
    N2 --> N3
    N4["GetBusinessNeedQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedAuthorization.RequireActiveCompanyAsync"]
    N5 --> N6
    N7["BusinessNeedStore.IsCompanyActiveAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessNeedDiscoveryController-Get-9f80c2b6ef84-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedDiscoveryController | `Get` |
| GetBusinessNeedQueryHandler | `Handle` |
| BusinessNeedAuthorization | `RequireActiveCompanyAsync` |
| BusinessNeedStore | `IsCompanyActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedDiscoveryController
    participant P2 as GetBusinessNeedQueryHandler
    participant P3 as BusinessNeedAuthorization
    participant P4 as BusinessNeedStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: RequireActiveCompanyAsync
    P3->>P4: IsCompanyActiveAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
