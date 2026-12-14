# AdminCompaniesController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `AdminCompaniesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/companies` | `List` | [Chi tiết](#1-get-apiadmincompanies) |
| 2 | `GET` | `/api/admin/companies/names` | `Names` | [Chi tiết](#2-get-apiadmincompaniesnames) |
| 3 | `GET` | `/api/admin/companies/{companyId}` | `Get` | [Chi tiết](#3-get-apiadmincompaniescompanyid) |
| 4 | `POST` | `/api/admin/companies/{companyId}/suspend` | `Suspend` | [Chi tiết](#4-post-apiadmincompaniescompanyidsuspend) |
| 5 | `POST` | `/api/admin/companies/{companyId}/restore` | `Restore` | [Chi tiết](#5-post-apiadmincompaniescompanyidrestore) |
| 6 | `GET` | `/api/admin/companies/tax-registry/{taxId}` | `TaxRegistry` | [Chi tiết](#6-get-apiadmincompaniestax-registrytaxid) |

## 1. GET /api/admin/companies

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `AdminCompaniesController`. Luồng được xử lý bởi `ListVerifiedCompaniesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/companies` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `INVALID_PAGINATION` |

### Request sample

```http
GET /api/admin/companies?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` |
| `search` | query | `string` | Default: `null` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AdminCompanyPage` (ví dụ):
```json
{
  "items": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "taxId": "Ví dụ",
      "legalName": "Ví dụ",
      "displayName": "Ví dụ",
      "status": "ACTIVE",
      "verifiedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "activeMemberships": 1
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AdminCompanyItem>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].taxId` | Trường `TaxId` của `AdminCompanyPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].legalName` | Trường `LegalName` của `AdminCompanyPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `items[].verifiedAt` | Trường `VerifiedAt` của `AdminCompanyPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].activeMemberships` | Trường `ActiveMemberships` của `AdminCompanyPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `AdminCompanyPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SEARCH` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_STATUS` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PAGINATION",
  "code": "INVALID_PAGINATION",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminCompaniesController-List-2224dc8e9f23-activity.svg)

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
    N3["AdminCompaniesController.List"]
    N2 --> N3
    N4["ListVerifiedCompaniesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyDirectoryStore.VerifiedCompaniesAsync"]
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

![Sequence Diagram](diagrams/AdminCompaniesController-List-2224dc8e9f23-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminCompaniesController | `List` |
| ListVerifiedCompaniesQueryHandler | `Handle` |
| CompanyDirectoryStore | `VerifiedCompaniesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminCompaniesController
    participant P2 as ListVerifiedCompaniesQueryHandler
    participant P3 as CompanyDirectoryStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: VerifiedCompaniesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/companies/names

Action: `Names`.

### Overview

Mục đích: Read-only, bounded name lookup; never loads company profiles or association memberships.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/companies/names` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies/names` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies/names` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/companies/names?companyIds=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyIds` | query | `array<string (GUID)>` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<CompanyName>` (ví dụ):
```json
[
  {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "displayName": "Ví dụ"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY_IDS` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_COMPANY_IDS",
  "code": "INVALID_COMPANY_IDS",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminCompaniesController-Names-bfab4ebf8cce-activity.svg)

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
    N3["AdminCompaniesController.Names"]
    N2 --> N3
    N4["GetCompanyNamesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyDirectoryStore.VerifiedCompanyNamesAsync"]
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

![Sequence Diagram](diagrams/AdminCompaniesController-Names-bfab4ebf8cce-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminCompaniesController | `Names` |
| GetCompanyNamesQueryHandler | `Handle` |
| CompanyDirectoryStore | `VerifiedCompanyNamesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminCompaniesController
    participant P2 as GetCompanyNamesQueryHandler
    participant P3 as CompanyDirectoryStore
    participant P4 as PostgreSQL
    P0->>P1: GET Names
    P1->>P2: Handle
    P2->>P3: VerifiedCompanyNamesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/admin/companies/{companyId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminCompaniesController`. Luồng được xử lý bởi `GetVerifiedCompanyQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/companies/{companyId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies/{companyId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies/{companyId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/companies/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/companies/{companyId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AdminCompanyDetail` (ví dụ):
```json
{
  "profile": {
    "company": {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "taxId": "Ví dụ",
      "legalName": "Ví dụ",
      "displayName": "Ví dụ",
      "email": null,
      "phone": null,
      "address": null,
      "status": "ACTIVE",
      "foundedDate": null,
      "description": null,
      "logoObjectKey": null,
      "publicShowDescription": false,
      "publicShowFoundedDate": false,
      "publicShowEmail": false,
      "publicShowPhone": false,
      "publicShowAddress": false,
      "publicShowRepresentative": false,
      "verifiedAt": null,
      "statusReason": null,
      "statusChangedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "industries": [
      {
        "industryId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ"
      }
    ],
    "registrationId": null
  },
  "registrationId": null,
  "memberships": [
    {
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "status": "ACTIVE",
      "startsAt": null,
      "endsAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "statusChangedByAccountId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `profile` | Trường `Profile` của `AdminCompanyDetail` | `OwnerProfile` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `profile.company` | Trường `Company` của `AdminCompanyDetail` | `Company` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `profile.company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `profile.company.taxId` | Trường `TaxId` của `AdminCompanyDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `profile.company.legalName` | Trường `LegalName` của `AdminCompanyDetail` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `profile.company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `profile.company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `profile.company.phone` | Trường `Phone` của `AdminCompanyDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.company.address` | Trường `Address` của `AdminCompanyDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `profile.company.foundedDate` | Trường `FoundedDate` của `AdminCompanyDetail` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `profile.company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `profile.company.logoObjectKey` | Trường `LogoObjectKey` của `AdminCompanyDetail` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.company.publicShowDescription` | Trường `PublicShowDescription` của `AdminCompanyDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `profile.company.publicShowFoundedDate` | Trường `PublicShowFoundedDate` của `AdminCompanyDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `profile.company.publicShowEmail` | Trường `PublicShowEmail` của `AdminCompanyDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `profile.company.publicShowPhone` | Trường `PublicShowPhone` của `AdminCompanyDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `profile.company.publicShowAddress` | Trường `PublicShowAddress` của `AdminCompanyDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `profile.company.publicShowRepresentative` | Trường `PublicShowRepresentative` của `AdminCompanyDetail` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `profile.company.verifiedAt` | Trường `VerifiedAt` của `AdminCompanyDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `profile.company.statusReason` | Trường `StatusReason` của `AdminCompanyDetail`. Reason the platform gave for the current status (suspension or restoration), when and by whom. | `string` | Cho phép null | Xem Validation | `null` |
| `profile.company.statusChangedAt` | Trường `StatusChangedAt` của `AdminCompanyDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `profile.company.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `profile.company.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `profile.company.version` | Trường `Version` của `AdminCompanyDetail` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `profile.industries` | Trường `Industries` của `AdminCompanyDetail` | `array<IndustryView>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ"}]` |
| `profile.industries[].industryId` | Trường `IndustryId` của `AdminCompanyDetail` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `profile.industries[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `profile.industries[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `profile.registrationId` | Trường `RegistrationId` của `AdminCompanyDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `registrationId` | Trường `RegistrationId` của `AdminCompanyDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `memberships` | Trường `Memberships` của `AdminCompanyDetail` | `array<AdminCompanyMembership>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `memberships[].membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `memberships[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `memberships[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_FEE`, `ACTIVE`, `SUSPENDED`, `EXPIRED`, `CANCELLED` | `"ACTIVE"` |
| `memberships[].startsAt` | Trường `StartsAt` của `AdminCompanyDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `memberships[].endsAt` | Trường `EndsAt` của `AdminCompanyDetail` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `memberships[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `statusChangedByAccountId` | Trường `StatusChangedByAccountId` của `AdminCompanyDetail` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "UNAUTHORIZED",
  "code": "UNAUTHORIZED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminCompaniesController-Get-d9fd5062cb4e-activity.svg)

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
    N3["AdminCompaniesController.Get"]
    N2 --> N3
    N4["GetVerifiedCompanyQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyProfileActions.IndustryViewsAsync"]
    N5 --> N6
    N7["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/AdminCompaniesController-Get-d9fd5062cb4e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminCompaniesController | `Get` |
| GetVerifiedCompanyQueryHandler | `Handle` |
| CompanyProfileActions | `IndustryViewsAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminCompaniesController
    participant P2 as GetVerifiedCompanyQueryHandler
    participant P3 as CompanyProfileActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: IndustryViewsAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/admin/companies/{companyId}/suspend

Action: `Suspend`.

### Overview

Mục đích: Stops the company's business activity; the owner can still sign in and read the reason.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/companies/{companyId:guid}/suspend` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies/{companyId}/suspend` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies/{companyId}/suspend` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/admin/companies/11111111-1111-4111-8111-111111111111/suspend HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/companies/{companyId:guid}/suspend` |

Body `input` — `CompanyStatusInput`:
```json
{
  "reason": "Ví dụ",
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `CompanyStatusInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 500 ký tự/phần tử | `"Ví dụ"` |
| `version` | Trường `Version` của `CompanyStatusInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

### Response sample

Schema `CompanyView` (ví dụ):
```json
{
  "companyId": "11111111-1111-4111-8111-111111111111",
  "taxId": "Ví dụ",
  "legalName": "Ví dụ",
  "displayName": "Ví dụ",
  "email": null,
  "phone": null,
  "address": null,
  "status": "ACTIVE",
  "foundedDate": null,
  "description": null,
  "logoObjectKey": null,
  "publicShowDescription": false,
  "publicShowFoundedDate": false,
  "publicShowEmail": false,
  "publicShowPhone": false,
  "publicShowAddress": false,
  "publicShowRepresentative": false,
  "verifiedAt": null,
  "statusReason": null,
  "statusChangedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `taxId` | Trường `TaxId` của `CompanyView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `legalName` | Trường `LegalName` của `CompanyView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `phone` | Trường `Phone` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `address` | Trường `Address` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `foundedDate` | Trường `FoundedDate` của `CompanyView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `logoObjectKey` | Trường `LogoObjectKey` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `publicShowDescription` | Trường `PublicShowDescription` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowFoundedDate` | Trường `PublicShowFoundedDate` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowEmail` | Trường `PublicShowEmail` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowPhone` | Trường `PublicShowPhone` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowAddress` | Trường `PublicShowAddress` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowRepresentative` | Trường `PublicShowRepresentative` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `verifiedAt` | Trường `VerifiedAt` của `CompanyView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `statusReason` | Trường `StatusReason` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `statusChangedAt` | Trường `StatusChangedAt` của `CompanyView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `CompanyView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_STATUS_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_COMPANY_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_COMPANY_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminCompaniesController-Suspend-30096a566646-activity.svg)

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
    N3["AdminCompaniesController.Suspend"]
    N2 --> N3
    N4["ChangeCompanyStatusCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanySuspensionActions.CompanyRestoreLoadedAsync"]
    N5 --> N6
    N7["BillingInvoiceStatusHandlerActions.ActivateAsync"]
    N6 --> N7
    N8["MembershipPackageTransitions.ApplyNowAsync"]
    N7 --> N8
    N9["CompanyStore.ListAsync"]
    N8 --> N9
    N10["PostgreSQL"]
    N9 --> N10
    N11["Trả HTTP 200"]
    N10 --> N11
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N11 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminCompaniesController-Suspend-30096a566646-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminCompaniesController | `Suspend` |
| ChangeCompanyStatusCommandHandler | `HandleCoreAsync` |
| CompanySuspensionActions | `CompanyRestoreLoadedAsync` |
| BillingInvoiceStatusHandlerActions | `ActivateAsync` |
| MembershipPackageTransitions | `ApplyNowAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminCompaniesController
    participant P2 as ChangeCompanyStatusCommandHandler
    participant P3 as CompanySuspensionActions
    participant P4 as BillingInvoiceStatusHandlerActions
    participant P5 as MembershipPackageTransitions
    participant P6 as CompanyStore
    participant P7 as PostgreSQL
    P0->>P1: POST Suspend
    P1->>P2: HandleCoreAsync
    P2->>P3: CompanyRestoreLoadedAsync
    P3->>P4: ActivateAsync
    P4->>P5: ApplyNowAsync
    P5->>P6: ListAsync
    P6->>P7: Truy vấn / lưu theo method source
    P6-->>P5: Trả kết quả / lỗi
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/admin/companies/{companyId}/restore

Action: `Restore`.

### Overview

Mục đích: Resumes activity and starts packages paid during the suspension; accounts and memberships are untouched. Khôi phục cũng thu hồi quyền tự khôi phục của hồ sơ xác minh, và yêu cầu bổ sung giấy tờ đang quá hạn được cấp hạn mới 14 ngày để doanh nghiệp không bị tạm ngưng lại ngay.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/companies/{companyId:guid}/restore` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies/{companyId}/restore` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies/{companyId}/restore` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |

### Request sample

```http
POST /api/admin/companies/11111111-1111-4111-8111-111111111111/restore HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/companies/{companyId:guid}/restore` |

Body `input` — `CompanyStatusInput`:
```json
{
  "reason": "Ví dụ",
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `CompanyStatusInput` | `string` | Bắt buộc | Bắt buộc; Tối đa 500 ký tự/phần tử | `"Ví dụ"` |
| `version` | Trường `Version` của `CompanyStatusInput` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

### Response sample

Schema `CompanyView` (ví dụ):
```json
{
  "companyId": "11111111-1111-4111-8111-111111111111",
  "taxId": "Ví dụ",
  "legalName": "Ví dụ",
  "displayName": "Ví dụ",
  "email": null,
  "phone": null,
  "address": null,
  "status": "ACTIVE",
  "foundedDate": null,
  "description": null,
  "logoObjectKey": null,
  "publicShowDescription": false,
  "publicShowFoundedDate": false,
  "publicShowEmail": false,
  "publicShowPhone": false,
  "publicShowAddress": false,
  "publicShowRepresentative": false,
  "verifiedAt": null,
  "statusReason": null,
  "statusChangedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `taxId` | Trường `TaxId` của `CompanyView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `legalName` | Trường `LegalName` của `CompanyView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `phone` | Trường `Phone` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `address` | Trường `Address` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `foundedDate` | Trường `FoundedDate` của `CompanyView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `logoObjectKey` | Trường `LogoObjectKey` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `publicShowDescription` | Trường `PublicShowDescription` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowFoundedDate` | Trường `PublicShowFoundedDate` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowEmail` | Trường `PublicShowEmail` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowPhone` | Trường `PublicShowPhone` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowAddress` | Trường `PublicShowAddress` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `publicShowRepresentative` | Trường `PublicShowRepresentative` của `CompanyView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `verifiedAt` | Trường `VerifiedAt` của `CompanyView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `statusReason` | Trường `StatusReason` của `CompanyView` | `string` | Cho phép null | Xem Validation | `null` |
| `statusChangedAt` | Trường `StatusChangedAt` của `CompanyView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `CompanyView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_STATUS_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_COMPANY_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_COMPANY_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminCompaniesController-Restore-71ed58d34b20-activity.svg)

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
    N3["AdminCompaniesController.Restore"]
    N2 --> N3
    N4["ChangeCompanyStatusCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanySuspensionActions.CompanyRestoreLoadedAsync"]
    N5 --> N6
    N7["BillingInvoiceStatusHandlerActions.ActivateAsync"]
    N6 --> N7
    N8["MembershipPackageTransitions.ApplyNowAsync"]
    N7 --> N8
    N9["CompanyStore.ListAsync"]
    N8 --> N9
    N10["PostgreSQL"]
    N9 --> N10
    N11["Trả HTTP 200"]
    N10 --> N11
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N11 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminCompaniesController-Restore-71ed58d34b20-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminCompaniesController | `Restore` |
| ChangeCompanyStatusCommandHandler | `HandleCoreAsync` |
| CompanySuspensionActions | `CompanyRestoreLoadedAsync` |
| BillingInvoiceStatusHandlerActions | `ActivateAsync` |
| MembershipPackageTransitions | `ApplyNowAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminCompaniesController
    participant P2 as ChangeCompanyStatusCommandHandler
    participant P3 as CompanySuspensionActions
    participant P4 as BillingInvoiceStatusHandlerActions
    participant P5 as MembershipPackageTransitions
    participant P6 as CompanyStore
    participant P7 as PostgreSQL
    P0->>P1: POST Restore
    P1->>P2: HandleCoreAsync
    P2->>P3: CompanyRestoreLoadedAsync
    P3->>P4: ActivateAsync
    P4->>P5: ApplyNowAsync
    P5->>P6: ListAsync
    P6->>P7: Truy vấn / lưu theo method source
    P6-->>P5: Trả kết quả / lỗi
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. GET /api/admin/companies/tax-registry/{taxId}

Action: `TaxRegistry`.

### Overview

Super Admin tra cứu thông tin người nộp thuế mà cơ quan thuế công bố cho một mã số thuế, để đối chiếu với tên pháp lý và địa chỉ doanh nghiệp đã khai. Luồng được xử lý bởi `LookupTaxRegistryQuery`.

Nguồn dữ liệu là API tra cứu doanh nghiệp công khai của VietQR (`GET https://api.vietqr.io/v2/business/{taxId}`), vốn tổng hợp từ trang thông tin của Cục Thuế; Cục Thuế không cung cấp API chính thức. Chỉ mã số thuế được gửi ra ngoài. Kết quả tìm thấy được lưu đệm 24 giờ, kết quả không tìm thấy 1 giờ. Kết quả chỉ để đối chiếu: duyệt đăng ký và yêu cầu thay đổi không phụ thuộc vào thao tác này. Mã số thuế đã lưu trước khi áp dụng chữ số kiểm tra vẫn tra cứu được (chỉ kiểm tra định dạng).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/companies/tax-registry/{taxId}` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/companies/tax-registry/{taxId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/companies/tax-registry/{taxId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/companies/tax-registry/0101248141 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `taxId` | route | `string` | Default: Không khai báo | 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc (có hoặc không có dấu `-`, ví dụ `0101248141-001`) |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TaxRegistryLookup` (ví dụ):
```json
{
  "taxId": "0101248141",
  "found": true,
  "record": {
    "taxId": "0101248141",
    "name": "CÔNG TY CỔ PHẦN FPT",
    "internationalName": "FPT CORPORATION",
    "shortName": "FPT CORP",
    "address": "Số 10 phố Phạm Văn Bạch, Phường Cầu Giấy, TP Hà Nội",
    "status": "NNT đang hoạt động",
    "updatedAt": "2026-11-26T11:19:35+00:00"
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `taxId` | Mã số thuế đã chuẩn hóa (13 chữ số luôn có dấu `-`) | `string` | Không nullable theo kiểu | Xem Validation | `"0101248141"` |
| `found` | Cơ quan thuế có người nộp thuế mang mã này hay không | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `record` | Thông tin người nộp thuế; `null` khi không tìm thấy | `TaxRegistryRecord` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `record.taxId` | Mã số thuế | `string` | Không nullable theo kiểu | Xem Validation | `"0101248141"` |
| `record.name` | Tên người nộp thuế theo cơ quan thuế | `string` | Không nullable theo kiểu | Tối đa 1000 ký tự | `"CÔNG TY CỔ PHẦN FPT"` |
| `record.internationalName` | Tên quốc tế | `string` | Cho phép null | Tối đa 1000 ký tự | `"FPT CORPORATION"` |
| `record.shortName` | Tên viết tắt | `string` | Cho phép null | Tối đa 1000 ký tự | `"FPT CORP"` |
| `record.address` | Địa chỉ đăng ký thuế | `string` | Cho phép null | Tối đa 1000 ký tự | `"Số 10 phố Phạm Văn Bạch, Phường Cầu Giấy, TP Hà Nội"` |
| `record.status` | Tình trạng người nộp thuế | `string` | Cho phép null | Tối đa 1000 ký tự | `"NNT đang hoạt động"` |
| `record.updatedAt` | Thời điểm nguồn đồng bộ dữ liệu từ Cục Thuế | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2026-11-26T11:19:35+00:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `COMPANY_TAX_ID_INVALID` | Mã số thuế không đúng định dạng 10 hoặc 13 chữ số; không gọi ra nguồn ngoài. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 503 | `TAX_REGISTRY_UNAVAILABLE` | Nguồn tra cứu không phản hồi trong 5 giây, trả lỗi hoặc dữ liệu không dùng được; kết quả lỗi không được lưu đệm. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |

### Activity Diagram

![Activity Diagram](diagrams/AdminCompaniesController-TaxRegistry-5cc55222af5d-activity.svg)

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
    N3["AdminCompaniesController.TaxRegistry"]
    N2 --> N3
    N4["LookupTaxRegistryQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["VietQrTaxRegistry.FindAsync"]
    N5 --> N6
    N7["Bộ nhớ đệm hoặc VietQR API (dữ liệu công khai của Cục Thuế)"]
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

![Sequence Diagram](diagrams/AdminCompaniesController-TaxRegistry-5cc55222af5d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminCompaniesController | `TaxRegistry` |
| LookupTaxRegistryQueryHandler | `Handle` |
| VietQrTaxRegistry | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminCompaniesController
    participant P2 as LookupTaxRegistryQueryHandler
    participant P3 as VietQrTaxRegistry
    participant P4 as VietQR API
    P0->>P1: GET TaxRegistry
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: GET v2/business (nếu chưa lưu đệm)
    P4-->>P3: Kết quả tra cứu
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
