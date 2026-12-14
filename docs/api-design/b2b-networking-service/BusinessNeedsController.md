# BusinessNeedsController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `BusinessNeedsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

Khi đồng bộ việc rời hội hoặc chấm dứt tư cách, hệ thống gỡ phạm vi hiệp hội tương ứng khỏi bài chưa đóng và gửi yêu cầu trả hạn mức của bài đang hoạt động qua outbox. Bài đang hoạt động mất phạm vi cuối cùng chuyển sang PAUSED. Gia nhập lại không tự khôi phục phạm vi cũ. Việc tạm ngưng hội viên không xóa phạm vi.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/companies/{companyId}/b2b/needs` | `Create` | [Chi tiết](#1-post-apicompaniescompanyidb2bneeds) |
| 2 | `PUT` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}` | `Update` | [Chi tiết](#2-put-apicompaniescompanyidb2bneedsbusinessneedid) |
| 3 | `PUT` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/display-expiry` | `ChangeExpiry` | [Chi tiết](#3-put-apicompaniescompanyidb2bneedsbusinessneediddisplay-expiry) |
| 4 | `POST` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/activate` | `Activate` | [Chi tiết](#4-post-apicompaniescompanyidb2bneedsbusinessneedidactivate) |
| 5 | `POST` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/pause` | `Pause` | [Chi tiết](#5-post-apicompaniescompanyidb2bneedsbusinessneedidpause) |
| 6 | `POST` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/close` | `Close` | [Chi tiết](#6-post-apicompaniescompanyidb2bneedsbusinessneedidclose) |
| 7 | `DELETE` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}` | `Delete` | [Chi tiết](#7-delete-apicompaniescompanyidb2bneedsbusinessneedid) |
| 8 | `GET` | `/api/companies/{companyId}/b2b/needs` | `GetMine` | [Chi tiết](#8-get-apicompaniescompanyidb2bneeds) |
| 9 | `GET` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}` | `Get` | [Chi tiết](#9-get-apicompaniescompanyidb2bneedsbusinessneedid) |

## 1. POST /api/companies/{companyId}/b2b/needs

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `BusinessNeedsController`. Luồng được xử lý bởi `CreateBusinessNeedCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs` |

Body `input` — `BusinessNeedInput`:
```json
{
  "title": "Ví dụ",
  "description": "Ví dụ",
  "needType": "Ví dụ",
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
  "expiresAt": null,
  "productCategoryId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `BusinessNeedInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `needType` | Trường `NeedType` của `BusinessNeedInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `associationScopeTenantIds` | Trường `AssociationScopeTenantIds` của `BusinessNeedInput` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `trade` | Trường `Trade` của `BusinessNeedInput` | `BusinessNeedTradeInput` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `trade.price` | Trường `Price` của `BusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.priceBasis` | Trường `PriceBasis` của `BusinessNeedInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `trade.quantity` | Trường `Quantity` của `BusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.unitId` | Trường `UnitId` của `BusinessNeedInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `trade.location` | Trường `Location` của `BusinessNeedInput` | `string` | Cho phép null | Xem Validation | `null` |
| `trade.requiredFrom` | Trường `RequiredFrom` của `BusinessNeedInput` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `trade.requiredUntil` | Trường `RequiredUntil` của `BusinessNeedInput` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `trade.specification` | Trường `Specification` của `BusinessNeedInput` | `string` | Cho phép null | Xem Validation | `null` |
| `trade.minOrderQuantity` | Trường `MinOrderQuantity` của `BusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.packContentQuantity` | Trường `PackContentQuantity` của `BusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.packContentUnitId` | Trường `PackContentUnitId` của `BusinessNeedInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `BusinessNeedInput` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `productCategoryId` | Trường `ProductCategoryId` của `BusinessNeedInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NEED_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEASUREMENT_UNIT_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_DELIVERY_WINDOW` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_EXPIRY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_OWNER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PACKAGING` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PRICE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_QUANTITY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SCOPES` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SPECIFICATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRADE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `PRODUCT_CATEGORY_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_NOT_LEAF` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessNeedsController-Create-5932be2b1755-activity.svg)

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
    N3["BusinessNeedsController.Create"]
    N2 --> N3
    N4["CreateBusinessNeedCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedAuthorization.RequireActiveCompanyAsync"]
    N5 --> N6
    N7["BusinessNeedStore.IsCompanyActiveAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/BusinessNeedsController-Create-5932be2b1755-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `Create` |
| CreateBusinessNeedCommandHandler | `Handle` |
| BusinessNeedAuthorization | `RequireActiveCompanyAsync` |
| BusinessNeedStore | `IsCompanyActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as CreateBusinessNeedCommandHandler
    participant P3 as BusinessNeedAuthorization
    participant P4 as BusinessNeedStore
    participant P5 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: RequireActiveCompanyAsync
    P3->>P4: IsCompanyActiveAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 2. PUT /api/companies/{companyId}/b2b/needs/{businessNeedId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `BusinessNeedsController`. Luồng được xử lý bởi `UpdateBusinessNeedCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
PUT /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |

Body `input` — `UpdateBusinessNeedInput`:
```json
{
  "title": "Ví dụ",
  "description": "Ví dụ",
  "needType": "Ví dụ",
  "expectedVersion": null,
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
  "productCategoryId": null,
  "expiresAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `UpdateBusinessNeedInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `needType` | Trường `NeedType` của `UpdateBusinessNeedInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `expectedVersion` | Trường `ExpectedVersion` của `UpdateBusinessNeedInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `associationScopeTenantIds` | Trường `AssociationScopeTenantIds` của `UpdateBusinessNeedInput` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `trade` | Trường `Trade` của `UpdateBusinessNeedInput` | `BusinessNeedTradeInput` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `trade.price` | Trường `Price` của `UpdateBusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.priceBasis` | Trường `PriceBasis` của `UpdateBusinessNeedInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `trade.quantity` | Trường `Quantity` của `UpdateBusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.unitId` | Trường `UnitId` của `UpdateBusinessNeedInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `trade.location` | Trường `Location` của `UpdateBusinessNeedInput` | `string` | Cho phép null | Xem Validation | `null` |
| `trade.requiredFrom` | Trường `RequiredFrom` của `UpdateBusinessNeedInput` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `trade.requiredUntil` | Trường `RequiredUntil` của `UpdateBusinessNeedInput` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `trade.specification` | Trường `Specification` của `UpdateBusinessNeedInput` | `string` | Cho phép null | Xem Validation | `null` |
| `trade.minOrderQuantity` | Trường `MinOrderQuantity` của `UpdateBusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.packContentQuantity` | Trường `PackContentQuantity` của `UpdateBusinessNeedInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `trade.packContentUnitId` | Trường `PackContentUnitId` của `UpdateBusinessNeedInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `productCategoryId` | Trường `ProductCategoryId` của `UpdateBusinessNeedInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `UpdateBusinessNeedInput` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NEED_ACTION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEMBERSHIP_BENEFIT_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NEED_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEASUREMENT_UNIT_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_SOURCE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_EXPECTED_VERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_DELIVERY_WINDOW` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_EXPIRY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PACKAGING` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PRICE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_QUANTITY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SCOPES` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SPECIFICATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRADE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `NEED_DELIVERY_WINDOW_ELAPSED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_EXTENSION_NOT_NEEDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_TERMINAL_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_EXHAUSTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_NOT_LEAF` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessNeedsController-Update-040b3e396d92-activity.svg)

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
    N3["BusinessNeedsController.Update"]
    N2 --> N3
    N4["UpdateBusinessNeedCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedActions.ChangeAsync"]
    N5 --> N6
    N7["MemberBenefitGate.ReleaseEventuallyAsync"]
    N6 --> N7
    N8["MemberBenefitReleaseQueue.EnqueueAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessNeedsController-Update-040b3e396d92-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `Update` |
| UpdateBusinessNeedCommandHandler | `Handle` |
| BusinessNeedActions | `ChangeAsync` |
| MemberBenefitGate | `ReleaseEventuallyAsync` |
| MemberBenefitReleaseQueue | `EnqueueAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as UpdateBusinessNeedCommandHandler
    participant P3 as BusinessNeedActions
    participant P4 as MemberBenefitGate
    participant P5 as MemberBenefitReleaseQueue
    participant P6 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: Handle
    P2->>P3: ChangeAsync
    P3->>P4: ReleaseEventuallyAsync
    P4->>P5: EnqueueAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. PUT /api/companies/{companyId}/b2b/needs/{businessNeedId}/display-expiry

Action: `ChangeExpiry`.

### Overview

Cập nhật thao tác `ChangeExpiry` của `BusinessNeedsController`. Luồng được xử lý bởi `ChangeBusinessNeedExpiryCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/display-expiry` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/display-expiry` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/display-expiry` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
PUT /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/display-expiry HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/display-expiry` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/display-expiry` |

Body `input` — `BusinessNeedExpiryInput`:
```json
{
  "expectedVersion": null,
  "expiresAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `BusinessNeedExpiryInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `expiresAt` | Trường `ExpiresAt` của `BusinessNeedExpiryInput` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NEED_ACTION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEMBERSHIP_BENEFIT_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NEED_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEASUREMENT_UNIT_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_SOURCE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_EXPECTED_VERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_DELIVERY_WINDOW` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_EXPIRY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PACKAGING` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PRICE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_QUANTITY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SCOPES` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SPECIFICATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRADE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `NEED_DELIVERY_WINDOW_ELAPSED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_EXTENSION_NOT_NEEDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_TERMINAL_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_EXHAUSTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_NOT_LEAF` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessNeedsController-ChangeExpiry-7e888d6189e8-activity.svg)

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
    N3["BusinessNeedsController.ChangeExpiry"]
    N2 --> N3
    N4["ChangeBusinessNeedExpiryCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedActions.ChangeAsync"]
    N5 --> N6
    N7["MemberBenefitGate.ReleaseEventuallyAsync"]
    N6 --> N7
    N8["MemberBenefitReleaseQueue.EnqueueAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessNeedsController-ChangeExpiry-7e888d6189e8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `ChangeExpiry` |
| ChangeBusinessNeedExpiryCommandHandler | `Handle` |
| BusinessNeedActions | `ChangeAsync` |
| MemberBenefitGate | `ReleaseEventuallyAsync` |
| MemberBenefitReleaseQueue | `EnqueueAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as ChangeBusinessNeedExpiryCommandHandler
    participant P3 as BusinessNeedActions
    participant P4 as MemberBenefitGate
    participant P5 as MemberBenefitReleaseQueue
    participant P6 as PostgreSQL
    P0->>P1: PUT ChangeExpiry
    P1->>P2: Handle
    P2->>P3: ChangeAsync
    P3->>P4: ReleaseEventuallyAsync
    P4->>P5: EnqueueAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/companies/{companyId}/b2b/needs/{businessNeedId}/activate

Action: `Activate`.

### Overview

Thực hiện thao tác `Activate` của `BusinessNeedsController`. Luồng được xử lý bởi `ActivateBusinessNeedCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/activate` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/activate` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/activate` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/activate HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/activate` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/activate` |

Body `input` — `BusinessNeedVersionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `BusinessNeedVersionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NEED_ACTION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEMBERSHIP_BENEFIT_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NEED_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEASUREMENT_UNIT_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_SOURCE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_EXPECTED_VERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_DELIVERY_WINDOW` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_EXPIRY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PACKAGING` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PRICE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_QUANTITY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SCOPES` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SPECIFICATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRADE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `NEED_DELIVERY_WINDOW_ELAPSED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_EXTENSION_NOT_NEEDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_TERMINAL_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_EXHAUSTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_NOT_LEAF` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessNeedsController-Activate-e102fa58ab33-activity.svg)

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
    N3["BusinessNeedsController.Activate"]
    N2 --> N3
    N4["ActivateBusinessNeedCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedActions.ChangeAsync"]
    N5 --> N6
    N7["MemberBenefitGate.ReleaseEventuallyAsync"]
    N6 --> N7
    N8["MemberBenefitReleaseQueue.EnqueueAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessNeedsController-Activate-e102fa58ab33-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `Activate` |
| ActivateBusinessNeedCommandHandler | `Handle` |
| BusinessNeedActions | `ChangeAsync` |
| MemberBenefitGate | `ReleaseEventuallyAsync` |
| MemberBenefitReleaseQueue | `EnqueueAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as ActivateBusinessNeedCommandHandler
    participant P3 as BusinessNeedActions
    participant P4 as MemberBenefitGate
    participant P5 as MemberBenefitReleaseQueue
    participant P6 as PostgreSQL
    P0->>P1: POST Activate
    P1->>P2: Handle
    P2->>P3: ChangeAsync
    P3->>P4: ReleaseEventuallyAsync
    P4->>P5: EnqueueAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/companies/{companyId}/b2b/needs/{businessNeedId}/pause

Action: `Pause`.

### Overview

Thực hiện thao tác `Pause` của `BusinessNeedsController`. Luồng được xử lý bởi `PauseBusinessNeedCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/pause` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/pause` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/pause` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/pause HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/pause` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/pause` |

Body `input` — `BusinessNeedVersionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `BusinessNeedVersionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NEED_ACTION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEMBERSHIP_BENEFIT_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NEED_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEASUREMENT_UNIT_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_SOURCE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_EXPECTED_VERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_DELIVERY_WINDOW` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_EXPIRY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PACKAGING` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PRICE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_QUANTITY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SCOPES` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SPECIFICATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRADE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `NEED_DELIVERY_WINDOW_ELAPSED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_EXTENSION_NOT_NEEDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_TERMINAL_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_EXHAUSTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_NOT_LEAF` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessNeedsController-Pause-921c7641105f-activity.svg)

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
    N3["BusinessNeedsController.Pause"]
    N2 --> N3
    N4["PauseBusinessNeedCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedActions.ChangeAsync"]
    N5 --> N6
    N7["MemberBenefitGate.ReleaseEventuallyAsync"]
    N6 --> N7
    N8["MemberBenefitReleaseQueue.EnqueueAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessNeedsController-Pause-921c7641105f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `Pause` |
| PauseBusinessNeedCommandHandler | `Handle` |
| BusinessNeedActions | `ChangeAsync` |
| MemberBenefitGate | `ReleaseEventuallyAsync` |
| MemberBenefitReleaseQueue | `EnqueueAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as PauseBusinessNeedCommandHandler
    participant P3 as BusinessNeedActions
    participant P4 as MemberBenefitGate
    participant P5 as MemberBenefitReleaseQueue
    participant P6 as PostgreSQL
    P0->>P1: POST Pause
    P1->>P2: Handle
    P2->>P3: ChangeAsync
    P3->>P4: ReleaseEventuallyAsync
    P4->>P5: EnqueueAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/companies/{companyId}/b2b/needs/{businessNeedId}/close

Action: `Close`.

### Overview

Thực hiện thao tác `Close` của `BusinessNeedsController`. Luồng được xử lý bởi `CloseBusinessNeedCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/close` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/close` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/close` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/close HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/close` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/close` |

Body `input` — `BusinessNeedVersionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `BusinessNeedVersionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NEED_ACTION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 400 | `MEMBERSHIP_BENEFIT_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_PROJECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PRODUCT_CATEGORY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NEED_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEASUREMENT_UNIT_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_SOURCE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEMBERSHIP_BENEFIT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_BUSINESS_NEED` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_EXPECTED_VERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_DELIVERY_WINDOW` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_EXPIRY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_MIN_ORDER` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PACKAGING` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_PRICE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_QUANTITY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SCOPES` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_SPECIFICATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRADE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `NEED_DELIVERY_WINDOW_ELAPSED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_DISPLAY_EXTENSION_NOT_NEEDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_TERMINAL_STATE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_EXHAUSTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_INACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_NOT_LEAF` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `PRODUCT_CATEGORY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessNeedsController-Close-022829d5568b-activity.svg)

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
    N3["BusinessNeedsController.Close"]
    N2 --> N3
    N4["CloseBusinessNeedCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedActions.ChangeAsync"]
    N5 --> N6
    N7["MemberBenefitGate.ReleaseEventuallyAsync"]
    N6 --> N7
    N8["MemberBenefitReleaseQueue.EnqueueAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessNeedsController-Close-022829d5568b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `Close` |
| CloseBusinessNeedCommandHandler | `Handle` |
| BusinessNeedActions | `ChangeAsync` |
| MemberBenefitGate | `ReleaseEventuallyAsync` |
| MemberBenefitReleaseQueue | `EnqueueAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as CloseBusinessNeedCommandHandler
    participant P3 as BusinessNeedActions
    participant P4 as MemberBenefitGate
    participant P5 as MemberBenefitReleaseQueue
    participant P6 as PostgreSQL
    P0->>P1: POST Close
    P1->>P2: Handle
    P2->>P3: ChangeAsync
    P3->>P4: ReleaseEventuallyAsync
    P4->>P5: EnqueueAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. DELETE /api/companies/{companyId}/b2b/needs/{businessNeedId}

Action: `Delete`.

### Overview

Mục đích: Deletes a draft; a published post is closed instead.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
DELETE /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111?expectedVersion=1 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |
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
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `BUSINESS_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NEED_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_EXPECTED_VERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NEED_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `NEED_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NEED_VERSION_EXHAUSTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessNeedsController-Delete-a7ff08d03b32-activity.svg)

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
    N3["BusinessNeedsController.Delete"]
    N2 --> N3
    N4["DeleteBusinessNeedCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedUnitOfWork.ExecuteAsync"]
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

![Sequence Diagram](diagrams/BusinessNeedsController-Delete-a7ff08d03b32-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `Delete` |
| DeleteBusinessNeedCommandHandler | `Handle` |
| BusinessNeedUnitOfWork | `ExecuteAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as DeleteBusinessNeedCommandHandler
    participant P3 as BusinessNeedUnitOfWork
    participant P4 as PostgreSQL
    P0->>P1: DELETE Delete
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 8. GET /api/companies/{companyId}/b2b/needs

Action: `GetMine`.

### Overview

Đọc/tra cứu thao tác `GetMine` của `BusinessNeedsController`. Luồng được xử lý bởi `GetMyBusinessNeedsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs?status=ACTIVE&needType=V%C3%AD+d%E1%BB%A5&keyword=V%C3%AD+d%E1%BB%A5&page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs` |
| `status` | query | `string` | Default: Không khai báo | Xem Validation |
| `needType` | query | `string` | Default: Không khai báo | Xem Validation |
| `keyword` | query | `string` | Default: Không khai báo | Xem Validation |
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

![Activity Diagram](diagrams/BusinessNeedsController-GetMine-40cc1f362bdb-activity.svg)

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
    N3["BusinessNeedsController.GetMine"]
    N2 --> N3
    N4["GetMyBusinessNeedsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BusinessNeedStore.GetMineAsync"]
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

![Sequence Diagram](diagrams/BusinessNeedsController-GetMine-40cc1f362bdb-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `GetMine` |
| GetMyBusinessNeedsQueryHandler | `Handle` |
| BusinessNeedStore | `GetMineAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
    participant P2 as GetMyBusinessNeedsQueryHandler
    participant P3 as BusinessNeedStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetMine
    P1->>P2: Handle
    P2->>P3: GetMineAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. GET /api/companies/{companyId}/b2b/needs/{businessNeedId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `BusinessNeedsController`. Luồng được xử lý bởi `GetBusinessNeedQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}` |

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

![Activity Diagram](diagrams/BusinessNeedsController-Get-593200ff13e6-activity.svg)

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
    N3["BusinessNeedsController.Get"]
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

![Sequence Diagram](diagrams/BusinessNeedsController-Get-593200ff13e6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessNeedsController | `Get` |
| GetBusinessNeedQueryHandler | `Handle` |
| BusinessNeedAuthorization | `RequireActiveCompanyAsync` |
| BusinessNeedStore | `IsCompanyActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessNeedsController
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
