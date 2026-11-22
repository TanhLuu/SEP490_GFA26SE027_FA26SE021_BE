# MeasurementUnitsAdminController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `MeasurementUnitsAdminController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/measurement-units` | `List` | [Chi tiết](#1-get-apiadminmeasurement-units) |
| 2 | `POST` | `/api/admin/measurement-units` | `Create` | [Chi tiết](#2-post-apiadminmeasurement-units) |
| 3 | `PUT` | `/api/admin/measurement-units/{id}` | `Update` | [Chi tiết](#3-put-apiadminmeasurement-unitsid) |
| 4 | `DELETE` | `/api/admin/measurement-units/{id}` | `Delete` | [Chi tiết](#4-delete-apiadminmeasurement-unitsid) |

## 1. GET /api/admin/measurement-units

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `MeasurementUnitsAdminController`. Luồng được xử lý bởi `ListMeasurementUnitsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/measurement-units` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/measurement-units` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/measurement-units` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/measurement-units?page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `search` | query | `string` | Default: `null` | Xem Validation |
| `active` | query | `boolean` | Default: `null` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "measurementUnitId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "isActive": true,
      "version": 1,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "baseUnitId": null,
      "baseUnitName": null,
      "factorToBase": null,
      "isStandard": false
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MeasurementUnitItem>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].measurementUnitId` | Trường `MeasurementUnitId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].isActive` | Trường `IsActive` của `PagedResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `items[].version` | Trường `Version` của `PagedResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].baseUnitId` | Trường `BaseUnitId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].baseUnitName` | Trường `BaseUnitName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].factorToBase` | Trường `FactorToBase` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].isStandard` | Trường `IsStandard` của `PagedResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_SEARCH` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEASUREMENT_UNIT_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_SEARCH",
  "code": "INVALID_SEARCH",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeasurementUnitsAdminController-List-26537e5496b1-activity.svg)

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
    N3["MeasurementUnitsAdminController.List"]
    N2 --> N3
    N4["ListMeasurementUnitsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeasurementUnitStore.ListAsync"]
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

![Sequence Diagram](diagrams/MeasurementUnitsAdminController-List-26537e5496b1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeasurementUnitsAdminController | `List` |
| ListMeasurementUnitsQueryHandler | `Handle` |
| MeasurementUnitStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeasurementUnitsAdminController
    participant P2 as ListMeasurementUnitsQueryHandler
    participant P3 as MeasurementUnitStore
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

## 2. POST /api/admin/measurement-units

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `MeasurementUnitsAdminController`. Luồng được xử lý bởi `SaveMeasurementUnitCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/measurement-units` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/measurement-units` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/measurement-units` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/measurement-units HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `MeasurementUnitInput`:
```json
{
  "name": "Ví dụ",
  "isActive": true,
  "expectedVersion": null,
  "baseUnitId": null,
  "factorToBase": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `isActive` | Trường `IsActive` của `MeasurementUnitInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `expectedVersion` | Trường `ExpectedVersion` của `MeasurementUnitInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `baseUnitId` | Trường `BaseUnitId` của `MeasurementUnitInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `factorToBase` | Trường `FactorToBase` của `MeasurementUnitInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MeasurementUnitItem` (ví dụ):
```json
{
  "measurementUnitId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "isActive": true,
  "version": 1,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "baseUnitId": null,
  "baseUnitName": null,
  "factorToBase": null,
  "isStandard": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `measurementUnitId` | Trường `MeasurementUnitId` của `MeasurementUnitItem` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `isActive` | Trường `IsActive` của `MeasurementUnitItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `version` | Trường `Version` của `MeasurementUnitItem` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `baseUnitId` | Trường `BaseUnitId` của `MeasurementUnitItem` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `baseUnitName` | Trường `BaseUnitName` của `MeasurementUnitItem` | `string` | Cho phép null | Xem Validation | `null` |
| `factorToBase` | Trường `FactorToBase` của `MeasurementUnitItem` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `isStandard` | Trường `IsStandard` của `MeasurementUnitItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_MEASUREMENT_UNIT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MEASUREMENT_UNIT_CONVERSION` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEASUREMENT_UNIT_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MEASUREMENT_UNIT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEASUREMENT_UNIT_CONVERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MEASUREMENT_UNIT_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_MEASUREMENT_UNIT",
  "code": "INVALID_MEASUREMENT_UNIT",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeasurementUnitsAdminController-Create-83dffc1eda57-activity.svg)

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
    N3["MeasurementUnitsAdminController.Create"]
    N2 --> N3
    N4["SaveMeasurementUnitCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeasurementUnitStore.SaveAsync"]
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

![Sequence Diagram](diagrams/MeasurementUnitsAdminController-Create-83dffc1eda57-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeasurementUnitsAdminController | `Create` |
| SaveMeasurementUnitCommandHandler | `Handle` |
| MeasurementUnitStore | `SaveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeasurementUnitsAdminController
    participant P2 as SaveMeasurementUnitCommandHandler
    participant P3 as MeasurementUnitStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: SaveAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. PUT /api/admin/measurement-units/{id}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `MeasurementUnitsAdminController`. Luồng được xử lý bởi `SaveMeasurementUnitCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/measurement-units/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/measurement-units/{id}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/measurement-units/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/measurement-units/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/measurement-units/{id:guid}` |

Body `input` — `MeasurementUnitInput`:
```json
{
  "name": "Ví dụ",
  "isActive": true,
  "expectedVersion": null,
  "baseUnitId": null,
  "factorToBase": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `isActive` | Trường `IsActive` của `MeasurementUnitInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `expectedVersion` | Trường `ExpectedVersion` của `MeasurementUnitInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `baseUnitId` | Trường `BaseUnitId` của `MeasurementUnitInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `factorToBase` | Trường `FactorToBase` của `MeasurementUnitInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MeasurementUnitItem` (ví dụ):
```json
{
  "measurementUnitId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "isActive": true,
  "version": 1,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "baseUnitId": null,
  "baseUnitName": null,
  "factorToBase": null,
  "isStandard": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `measurementUnitId` | Trường `MeasurementUnitId` của `MeasurementUnitItem` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `isActive` | Trường `IsActive` của `MeasurementUnitItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `version` | Trường `Version` của `MeasurementUnitItem` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `baseUnitId` | Trường `BaseUnitId` của `MeasurementUnitItem` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `baseUnitName` | Trường `BaseUnitName` của `MeasurementUnitItem` | `string` | Cho phép null | Xem Validation | `null` |
| `factorToBase` | Trường `FactorToBase` của `MeasurementUnitItem` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `isStandard` | Trường `IsStandard` của `MeasurementUnitItem` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_MEASUREMENT_UNIT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MEASUREMENT_UNIT_CONVERSION` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEASUREMENT_UNIT_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MEASUREMENT_UNIT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEASUREMENT_UNIT_CONVERSION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MEASUREMENT_UNIT_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_MEASUREMENT_UNIT",
  "code": "INVALID_MEASUREMENT_UNIT",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeasurementUnitsAdminController-Update-b91610f0d844-activity.svg)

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
    N3["MeasurementUnitsAdminController.Update"]
    N2 --> N3
    N4["SaveMeasurementUnitCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeasurementUnitStore.SaveAsync"]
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

![Sequence Diagram](diagrams/MeasurementUnitsAdminController-Update-b91610f0d844-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeasurementUnitsAdminController | `Update` |
| SaveMeasurementUnitCommandHandler | `Handle` |
| MeasurementUnitStore | `SaveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeasurementUnitsAdminController
    participant P2 as SaveMeasurementUnitCommandHandler
    participant P3 as MeasurementUnitStore
    participant P4 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: Handle
    P2->>P3: SaveAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. DELETE /api/admin/measurement-units/{id}

Action: `Delete`.

### Overview

Xóa/thu hồi thao tác `Delete` của `MeasurementUnitsAdminController`. Luồng được xử lý bởi `DeleteMeasurementUnitCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/admin/measurement-units/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/admin/measurement-units/{id}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/admin/measurement-units/{id}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

### Request sample

```http
DELETE /api/admin/measurement-units/11111111-1111-4111-8111-111111111111?expectedVersion=1 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/measurement-units/{id:guid}` |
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
| 400 | `INVALID_MEASUREMENT_UNIT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MEASUREMENT_UNIT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEASUREMENT_UNIT_ADMIN_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEASUREMENT_UNIT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEASUREMENT_UNIT_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_IN_USE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_SAVE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEASUREMENT_UNIT_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_MEASUREMENT_UNIT",
  "code": "INVALID_MEASUREMENT_UNIT",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MeasurementUnitsAdminController-Delete-68a4b1ff7b8e-activity.svg)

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
    N3["MeasurementUnitsAdminController.Delete"]
    N2 --> N3
    N4["DeleteMeasurementUnitCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeasurementUnitStore.DeleteAsync"]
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

![Sequence Diagram](diagrams/MeasurementUnitsAdminController-Delete-68a4b1ff7b8e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeasurementUnitsAdminController | `Delete` |
| DeleteMeasurementUnitCommandHandler | `Handle` |
| MeasurementUnitStore | `DeleteAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeasurementUnitsAdminController
    participant P2 as DeleteMeasurementUnitCommandHandler
    participant P3 as MeasurementUnitStore
    participant P4 as PostgreSQL
    P0->>P1: DELETE Delete
    P1->>P2: Handle
    P2->>P3: DeleteAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
