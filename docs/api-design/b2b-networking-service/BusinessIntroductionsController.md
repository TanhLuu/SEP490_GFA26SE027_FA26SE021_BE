# BusinessIntroductionsController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `BusinessIntroductionsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/companies/{companyId}/b2b/introductions` | `Send` | [Chi tiết](#1-post-apicompaniescompanyidb2bintroductions) |
| 2 | `GET` | `/api/companies/{companyId}/b2b/introductions` | `List` | [Chi tiết](#2-get-apicompaniescompanyidb2bintroductions) |
| 3 | `GET` | `/api/companies/{companyId}/b2b/introductions/{id}` | `Get` | [Chi tiết](#3-get-apicompaniescompanyidb2bintroductionsid) |
| 4 | `POST` | `/api/companies/{companyId}/b2b/introductions/{id}/accept` | `Accept` | [Chi tiết](#4-post-apicompaniescompanyidb2bintroductionsidaccept) |
| 5 | `POST` | `/api/companies/{companyId}/b2b/introductions/{id}/decline` | `Decline` | [Chi tiết](#5-post-apicompaniescompanyidb2bintroductionsiddecline) |

## 1. POST /api/companies/{companyId}/b2b/introductions

Action: `Send`.

### Overview

Thực hiện thao tác `Send` của `BusinessIntroductionsController`. Luồng được xử lý bởi `SendBusinessIntroductionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/introductions` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/introductions` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/introductions` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/introductions HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions` |

Body `input` — `BusinessIntroductionInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "fromCompanyId": "11111111-1111-4111-8111-111111111111",
  "toCompanyId": "11111111-1111-4111-8111-111111111111",
  "businessNeedId": null,
  "message": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `fromCompanyId` | Trường `FromCompanyId` của `BusinessIntroductionInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `toCompanyId` | Trường `ToCompanyId` của `BusinessIntroductionInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `businessNeedId` | Trường `BusinessNeedId` của `BusinessIntroductionInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `message` | Trường `Message` của `BusinessIntroductionInput` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `IntroductionView` (ví dụ):
```json
{
  "introductionId": "11111111-1111-4111-8111-111111111111",
  "introducerType": "Ví dụ",
  "introducerId": null,
  "fromCompanyId": "11111111-1111-4111-8111-111111111111",
  "toCompanyId": "11111111-1111-4111-8111-111111111111",
  "businessNeedId": null,
  "message": null,
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "fromCompanyName": null,
  "toCompanyName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `introductionId` | Trường `IntroductionId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `introducerType` | Trường `IntroducerType` của `IntroductionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `introducerId` | Trường `IntroducerId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `fromCompanyId` | Trường `FromCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `toCompanyId` | Trường `ToCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `businessNeedId` | Trường `BusinessNeedId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `message` | Trường `Message` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `fromCompanyName` | Trường `FromCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `toCompanyName` | Trường `ToCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANIES_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `B2B_PACKAGE_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_INTRODUCER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SAME_TENANT_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `INTRODUCTION_CONTEXT_NOT_VISIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PLATFORM_INVALID_CAPABILITY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_PAIR` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_INTRODUCTION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `SELF_INTRODUCTION_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/BusinessIntroductionsController-Send-92e52e82c5bf-activity.svg)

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
    N3["BusinessIntroductionsController.Send"]
    N2 --> N3
    N4["SendBusinessIntroductionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ConnectionContextValidator.EligibleAsync"]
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

![Sequence Diagram](diagrams/BusinessIntroductionsController-Send-92e52e82c5bf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessIntroductionsController | `Send` |
| SendBusinessIntroductionCommandHandler | `Handle` |
| ConnectionContextValidator | `EligibleAsync` |
| BusinessNeedStore | `IsCompanyActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessIntroductionsController
    participant P2 as SendBusinessIntroductionCommandHandler
    participant P3 as ConnectionContextValidator
    participant P4 as BusinessNeedStore
    participant P5 as PostgreSQL
    P0->>P1: POST Send
    P1->>P2: Handle
    P2->>P3: EligibleAsync
    P3->>P4: IsCompanyActiveAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 2. GET /api/companies/{companyId}/b2b/introductions

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `BusinessIntroductionsController`. Luồng được xử lý bởi `GetIntroductionsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/introductions` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/introductions` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/introductions` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/introductions?status=ACTIVE&page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions` |
| `status` | query | `string` | Default: Không khai báo | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "introductionId": "11111111-1111-4111-8111-111111111111",
      "introducerType": "Ví dụ",
      "introducerId": null,
      "fromCompanyId": "11111111-1111-4111-8111-111111111111",
      "toCompanyId": "11111111-1111-4111-8111-111111111111",
      "businessNeedId": null,
      "message": null,
      "status": "ACTIVE",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "fromCompanyName": null,
      "toCompanyName": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<IntroductionView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].introductionId` | Trường `IntroductionId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].introducerType` | Trường `IntroducerType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].introducerId` | Trường `IntroducerId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].fromCompanyId` | Trường `FromCompanyId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].toCompanyId` | Trường `ToCompanyId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].businessNeedId` | Trường `BusinessNeedId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].message` | Trường `Message` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].fromCompanyName` | Trường `FromCompanyName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].toCompanyName` | Trường `ToCompanyName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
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
| 400 | `INVALID_NETWORKING_FILTER` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/BusinessIntroductionsController-List-385b77b5a3b0-activity.svg)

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
    N3["BusinessIntroductionsController.List"]
    N2 --> N3
    N4["GetIntroductionsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingStore.ListIntroductionsAsync"]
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

![Sequence Diagram](diagrams/BusinessIntroductionsController-List-385b77b5a3b0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessIntroductionsController | `List` |
| GetIntroductionsQueryHandler | `Handle` |
| NetworkingStore | `ListIntroductionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessIntroductionsController
    participant P2 as GetIntroductionsQueryHandler
    participant P3 as NetworkingStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: ListIntroductionsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/companies/{companyId}/b2b/introductions/{id}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `BusinessIntroductionsController`. Luồng được xử lý bởi `GetIntroductionQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/introductions/{id}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/introductions/{id}` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/introductions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `IntroductionView` (ví dụ):
```json
{
  "introductionId": "11111111-1111-4111-8111-111111111111",
  "introducerType": "Ví dụ",
  "introducerId": null,
  "fromCompanyId": "11111111-1111-4111-8111-111111111111",
  "toCompanyId": "11111111-1111-4111-8111-111111111111",
  "businessNeedId": null,
  "message": null,
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "fromCompanyName": null,
  "toCompanyName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `introductionId` | Trường `IntroductionId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `introducerType` | Trường `IntroducerType` của `IntroductionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `introducerId` | Trường `IntroducerId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `fromCompanyId` | Trường `FromCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `toCompanyId` | Trường `ToCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `businessNeedId` | Trường `BusinessNeedId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `message` | Trường `Message` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `fromCompanyName` | Trường `FromCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `toCompanyName` | Trường `ToCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `INTRODUCTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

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

![Activity Diagram](diagrams/BusinessIntroductionsController-Get-d4362f9eca52-activity.svg)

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
    N3["BusinessIntroductionsController.Get"]
    N2 --> N3
    N4["GetIntroductionQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingStore.GetIntroductionViewAsync"]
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

![Sequence Diagram](diagrams/BusinessIntroductionsController-Get-d4362f9eca52-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessIntroductionsController | `Get` |
| GetIntroductionQueryHandler | `Handle` |
| NetworkingStore | `GetIntroductionViewAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessIntroductionsController
    participant P2 as GetIntroductionQueryHandler
    participant P3 as NetworkingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: GetIntroductionViewAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/companies/{companyId}/b2b/introductions/{id}/accept

Action: `Accept`.

### Overview

Thực hiện thao tác `Accept` của `BusinessIntroductionsController`. Luồng được xử lý bởi `AcceptBusinessIntroductionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}/accept` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/introductions/{id}/accept` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/introductions/{id}/accept` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/introductions/11111111-1111-4111-8111-111111111111/accept HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}/accept` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}/accept` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `IntroductionView` (ví dụ):
```json
{
  "introductionId": "11111111-1111-4111-8111-111111111111",
  "introducerType": "Ví dụ",
  "introducerId": null,
  "fromCompanyId": "11111111-1111-4111-8111-111111111111",
  "toCompanyId": "11111111-1111-4111-8111-111111111111",
  "businessNeedId": null,
  "message": null,
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "fromCompanyName": null,
  "toCompanyName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `introductionId` | Trường `IntroductionId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `introducerType` | Trường `IntroducerType` của `IntroductionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `introducerId` | Trường `IntroducerId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `fromCompanyId` | Trường `FromCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `toCompanyId` | Trường `ToCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `businessNeedId` | Trường `BusinessNeedId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `message` | Trường `Message` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `fromCompanyName` | Trường `FromCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `toCompanyName` | Trường `ToCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `INTRODUCTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INTRODUCTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `INTRODUCTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/BusinessIntroductionsController-Accept-c8617e9afae4-activity.svg)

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
    N3["BusinessIntroductionsController.Accept"]
    N2 --> N3
    N4["AcceptBusinessIntroductionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/BusinessIntroductionsController-Accept-c8617e9afae4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessIntroductionsController | `Accept` |
| AcceptBusinessIntroductionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessIntroductionsController
    participant P2 as AcceptBusinessIntroductionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Accept
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/companies/{companyId}/b2b/introductions/{id}/decline

Action: `Decline`.

### Overview

Thực hiện thao tác `Decline` của `BusinessIntroductionsController`. Luồng được xử lý bởi `DeclineBusinessIntroductionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}/decline` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/introductions/{id}/decline` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/introductions/{id}/decline` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/introductions/11111111-1111-4111-8111-111111111111/decline HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}/decline` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/introductions/{id:guid}/decline` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `IntroductionView` (ví dụ):
```json
{
  "introductionId": "11111111-1111-4111-8111-111111111111",
  "introducerType": "Ví dụ",
  "introducerId": null,
  "fromCompanyId": "11111111-1111-4111-8111-111111111111",
  "toCompanyId": "11111111-1111-4111-8111-111111111111",
  "businessNeedId": null,
  "message": null,
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "fromCompanyName": null,
  "toCompanyName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `introductionId` | Trường `IntroductionId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `introducerType` | Trường `IntroducerType` của `IntroductionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `introducerId` | Trường `IntroducerId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `fromCompanyId` | Trường `FromCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `toCompanyId` | Trường `ToCompanyId` của `IntroductionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `businessNeedId` | Trường `BusinessNeedId` của `IntroductionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `message` | Trường `Message` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `fromCompanyName` | Trường `FromCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |
| `toCompanyName` | Trường `ToCompanyName` của `IntroductionView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `INTRODUCTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INTRODUCTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `INTRODUCTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/BusinessIntroductionsController-Decline-f783cd856d3f-activity.svg)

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
    N3["BusinessIntroductionsController.Decline"]
    N2 --> N3
    N4["DeclineBusinessIntroductionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/BusinessIntroductionsController-Decline-f783cd856d3f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessIntroductionsController | `Decline` |
| DeclineBusinessIntroductionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessIntroductionsController
    participant P2 as DeclineBusinessIntroductionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Decline
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
