# AssociationCompanyLookupController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `AssociationCompanyLookupController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/association/tenants/{tenantId}/company-lookup` | `Lookup` | [Chi tiết](#1-get-apiassociationtenantstenantidcompany-lookup) |

## 1. GET /api/association/tenants/{tenantId}/company-lookup

Action: `Lookup`.

### Overview

Đọc/tra cứu thao tác `Lookup` của `AssociationCompanyLookupController`. Luồng được xử lý bởi `LookupCompaniesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/company-lookup` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/company-lookup` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/company-lookup` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |
| `INVALID_PAGINATION` |

### Request sample

```http
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/company-lookup?page=1&pageSize=10 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/company-lookup` |
| `search` | query | `string` | Default: `null` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `10` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPage` (ví dụ):
```json
{
  "items": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "displayName": "Ví dụ",
      "ownerEmail": null,
      "relationship": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<CompanyLookupItem>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].ownerEmail` | Trường `OwnerEmail` của `MembershipPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].relationship` | Quan hệ với hiệp hội; khác null thì không mời được | `string` | Cho phép null | Giá trị: `MEMBER` (kể cả hết hạn gói), `APPLIED` (hồ sơ đang chờ duyệt), `INVITED` (lời mời đang chờ) | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `MembershipPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_OWNER_LOOKUP` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SEARCH` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 503 | `BUSINESS_LOOKUP_CAPACITY_EXCEEDED` | Vượt giới hạn cho phép của thao tác. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_COMPANY_TRUST_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_DESTINATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_OWNER_LOOKUP_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_OWNER_LOOKUP",
  "code": "INVALID_OWNER_LOOKUP",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AssociationCompanyLookupController-Lookup-4760f34e1705-activity.svg)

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
    N3["AssociationCompanyLookupController.Lookup"]
    N2 --> N3
    N4["LookupCompaniesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyStore.PageAsync"]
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

![Sequence Diagram](diagrams/AssociationCompanyLookupController-Lookup-4760f34e1705-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationCompanyLookupController | `Lookup` |
| LookupCompaniesQueryHandler | `Handle` |
| CompanyStore | `PageAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationCompanyLookupController
    participant P2 as LookupCompaniesQueryHandler
    participant P3 as CompanyStore
    participant P4 as PostgreSQL
    P0->>P1: GET Lookup
    P1->>P2: Handle
    P2->>P3: PageAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
