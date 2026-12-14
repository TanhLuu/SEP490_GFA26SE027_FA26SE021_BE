# CompaniesController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `CompaniesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

Danh bạ loại quan hệ bị chặn trước khi phân trang. Khi truy cập trực tiếp hồ sơ, bên chặn thấy `BLOCKED`, bên còn lại thấy `UNAVAILABLE`. Thông tin kết nối bổ sung `version` và thời điểm sớm nhất được mời lại `retryAt` khi còn phải chờ.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/b2b/companies` | `Search` | [Chi tiết](#1-get-apitenantstenantidb2bcompanies) |
| 2 | `GET` | `/api/tenants/{tenantId}/b2b/companies/{companyId}` | `Get` | [Chi tiết](#2-get-apitenantstenantidb2bcompaniescompanyid) |

## 1. GET /api/tenants/{tenantId}/b2b/companies

Action: `Search`.

### Overview

Mục đích: Search active companies within an eligible association membership.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/b2b/companies` |
| URL service (Compose Development) | `http://localhost:5501/api/tenants/{tenantId}/b2b/companies` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/tenants/{tenantId}/b2b/companies` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/b2b/companies?keyword=V%C3%AD+d%E1%BB%A5&industryId=11111111-1111-4111-8111-111111111111&page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/b2b/companies` |
| `keyword` | query | `string` | Default: Không khai báo | Xem Validation |
| `industryId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "displayName": "Ví dụ",
      "description": null,
      "logoObjectKey": null,
      "industries": [
        {
          "industryId": "11111111-1111-4111-8111-111111111111",
          "industryName": "Ví dụ"
        }
      ],
      "connection": {
        "connectionId": "11111111-1111-4111-8111-111111111111",
        "status": "ACTIVE",
        "isIncoming": false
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
| `items` | Danh sách kết quả | `array<CompanyView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `items[].logoObjectKey` | Trường `LogoObjectKey` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].industries` | Trường `Industries` của `PagedResult` | `array<IndustryView>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `items[].industries[].industryId` | Trường `IndustryId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].industries[].industryName` | Trường `IndustryName` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].connection` | Trường `Connection` của `PagedResult` | `CompanyConnectionView` | Cho phép null | Xem Validation | `{"connectionId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","isIncoming":false}` |
| `items[].connection.connectionId` | Trường `ConnectionId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].connection.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].connection.isIncoming` | Trường `IsIncoming` của `PagedResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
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
| 400 | Khai báo response | Theo ProducesResponseType |
| 401 | Khai báo response | Theo ProducesResponseType |
| 403 | Khai báo response | Theo ProducesResponseType |
| 400 | `INVALID_SEARCH_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `B2B_PERMISSION_CATALOG_DEPENDENCY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_SEARCH_FILTER",
  "code": "INVALID_SEARCH_FILTER",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompaniesController-Search-c1fae2a5d8b2-activity.svg)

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
    N3["CompaniesController.Search"]
    N2 --> N3
    N4["SearchCompaniesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["DirectoryAuthorization.AuthorizeAsync"]
    N5 --> N6
    N7["CompanyDirectoryStore.HasEligibleMembershipAsync"]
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

![Sequence Diagram](diagrams/CompaniesController-Search-c1fae2a5d8b2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompaniesController | `Search` |
| SearchCompaniesQueryHandler | `Handle` |
| DirectoryAuthorization | `AuthorizeAsync` |
| CompanyDirectoryStore | `HasEligibleMembershipAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompaniesController
    participant P2 as SearchCompaniesQueryHandler
    participant P3 as DirectoryAuthorization
    participant P4 as CompanyDirectoryStore
    participant P5 as PostgreSQL
    P0->>P1: GET Search
    P1->>P2: Handle
    P2->>P3: AuthorizeAsync
    P3->>P4: HasEligibleMembershipAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/tenants/{tenantId}/b2b/companies/{companyId}

Action: `Get`.

### Overview

Mục đích: Read a company directory profile permitted by the current tenant visibility rules.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/b2b/companies/{companyId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/tenants/{tenantId}/b2b/companies/{companyId}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/tenants/{tenantId}/b2b/companies/{companyId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/b2b/companies/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/b2b/companies/{companyId:guid}` |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/b2b/companies/{companyId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `CompanyView` (ví dụ):
```json
{
  "companyId": "11111111-1111-4111-8111-111111111111",
  "displayName": "Ví dụ",
  "description": null,
  "logoObjectKey": null,
  "industries": [
    {
      "industryId": "11111111-1111-4111-8111-111111111111",
      "industryName": "Ví dụ"
    }
  ],
  "connection": {
    "connectionId": "11111111-1111-4111-8111-111111111111",
    "status": "ACTIVE",
    "isIncoming": false
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `logoObjectKey` | Trường `LogoObjectKey` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `industries` | Trường `Industries` của `CompanyView` | `array<IndustryView>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `industries[].industryId` | Trường `IndustryId` của `CompanyView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `industries[].industryName` | Trường `IndustryName` của `CompanyView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `connection` | Trường `Connection` của `CompanyView` | `CompanyConnectionView` | Cho phép null | Xem Validation | `{"connectionId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","isIncoming":false}` |
| `connection.connectionId` | Trường `ConnectionId` của `CompanyView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connection.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `connection.isIncoming` | Trường `IsIncoming` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | Khai báo response | Theo ProducesResponseType |
| 403 | Khai báo response | Theo ProducesResponseType |
| 404 | Khai báo response | Theo ProducesResponseType |
| 400 | `INVALID_TENANT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `B2B_PERMISSION_CATALOG_DEPENDENCY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_TENANT",
  "code": "INVALID_TENANT",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompaniesController-Get-f91f04b0c005-activity.svg)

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
    N3["CompaniesController.Get"]
    N2 --> N3
    N4["GetCompanyDirectoryProfileQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["DirectoryAuthorization.AuthorizeAsync"]
    N5 --> N6
    N7["CompanyDirectoryStore.HasEligibleMembershipAsync"]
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

![Sequence Diagram](diagrams/CompaniesController-Get-f91f04b0c005-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompaniesController | `Get` |
| GetCompanyDirectoryProfileQueryHandler | `Handle` |
| DirectoryAuthorization | `AuthorizeAsync` |
| CompanyDirectoryStore | `HasEligibleMembershipAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompaniesController
    participant P2 as GetCompanyDirectoryProfileQueryHandler
    participant P3 as DirectoryAuthorization
    participant P4 as CompanyDirectoryStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: AuthorizeAsync
    P3->>P4: HasEligibleMembershipAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
