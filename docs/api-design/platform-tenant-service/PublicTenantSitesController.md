# PublicTenantSitesController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `PublicTenantSitesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/public/tenant-sites/{subdomain}` | `Get` | [Chi tiết](#1-get-apipublictenant-sitessubdomain) |
| 2 | `GET` | `/api/public/tenant-sites/{subdomain}/logo` | `Logo` | [Chi tiết](#2-get-apipublictenant-sitessubdomainlogo) |
| 3 | `GET` | `/api/public/tenant-sites/{subdomain}/favicon` | `Favicon` | [Chi tiết](#3-get-apipublictenant-sitessubdomainfavicon) |

## 1. GET /api/public/tenant-sites/{subdomain}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PublicTenantSitesController`. Luồng được xử lý bởi `GetTenantSiteQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/public/tenant-sites/{subdomain}` |
| URL service (Compose Development) | `http://localhost:5201/api/public/tenant-sites/{subdomain}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/public/tenant-sites/{subdomain}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/public/tenant-sites/Ví dụ HTTP/1.1
Host: localhost:5201
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `subdomain` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/public/tenant-sites/{subdomain}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantSiteView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "subdomain": "Ví dụ",
  "displayName": "Ví dụ",
  "shortName": null,
  "primaryColor": null,
  "secondaryColor": null,
  "description": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null,
  "landing": {
    "tagline": null,
    "showMemberCount": false,
    "showPackages": false,
    "showEvents": false,
    "showNews": false,
    "showFeaturedMembers": false,
    "version": 1,
    "isDefault": false
  },
  "logoUrl": null,
  "faviconUrl": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subdomain` | Trường `Subdomain` của `TenantSiteView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `shortName` | Trường `ShortName` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `primaryColor` | Trường `PrimaryColor` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `secondaryColor` | Trường `SecondaryColor` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `contactEmail` | Trường `ContactEmail` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `contactPhone` | Trường `ContactPhone` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `landing` | Trường `Landing` của `TenantSiteView` | `LandingSettingsView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `landing.tagline` | Trường `Tagline` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `landing.showMemberCount` | Trường `ShowMemberCount` của `TenantSiteView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `landing.showPackages` | Trường `ShowPackages` của `TenantSiteView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `landing.showEvents` | Trường `ShowEvents` của `TenantSiteView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `landing.showNews` | Trường `ShowNews` của `TenantSiteView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `landing.showFeaturedMembers` | Trường `ShowFeaturedMembers` của `TenantSiteView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `landing.version` | Trường `Version` của `TenantSiteView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `landing.isDefault` | Trường `IsDefault` của `TenantSiteView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `logoUrl` | Trường `LogoUrl` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |
| `faviconUrl` | Trường `FaviconUrl` của `TenantSiteView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 404 | `NotFoundException` | Không tìm thấy cổng hiệp hội. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/public/tenant-sites/{subdomain}",
  "detail": "Không tìm thấy cổng hiệp hội."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PublicTenantSitesController-Get-31700ff4a34f-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PublicTenantSitesController.Get"]
    N1 --> N2
    N3["GetTenantSiteQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["TenantSiteStore.FindActiveAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PublicTenantSitesController-Get-31700ff4a34f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PublicTenantSitesController | `Get` |
| GetTenantSiteQueryHandler | `Handle` |
| TenantSiteStore | `FindActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PublicTenantSitesController
    participant P2 as GetTenantSiteQueryHandler
    participant P3 as TenantSiteStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: FindActiveAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/public/tenant-sites/{subdomain}/logo

Action: `Logo`.

### Overview

Đọc/tra cứu thao tác `Logo` của `PublicTenantSitesController`. Luồng được xử lý bởi `GetPublicTenantBrandingImageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/public/tenant-sites/{subdomain}/logo` |
| URL service (Compose Development) | `http://localhost:5201/api/public/tenant-sites/{subdomain}/logo` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/public/tenant-sites/{subdomain}/logo` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/public/tenant-sites/Ví dụ/logo HTTP/1.1
Host: localhost:5201
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `subdomain` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/public/tenant-sites/{subdomain}/logo` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantBrandingImage` (ví dụ):
```json
{
  "content": "AQID",
  "contentType": "Ví dụ",
  "checksum": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `content` | Trường `Content` của `TenantBrandingImage` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checksum` | Trường `Checksum` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 404 | `NotFoundException` | Hiá»‡p há»™i chÆ°a cÃ³ áº£nh nÃ y hoáº·c khÃ´ng cÃ²n hoáº¡t Ä‘á»™ng. |
| 404 | `NotFoundException` | KhÃ´ng tÃ¬m tháº¥y áº£nh hiá»‡p há»™i. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/public/tenant-sites/{subdomain}/logo",
  "detail": "Hiá»‡p há»™i chÆ°a cÃ³ áº£nh nÃ y hoáº·c khÃ´ng cÃ²n hoáº¡t Ä‘á»™ng."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PublicTenantSitesController-Logo-63856de22914-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PublicTenantSitesController.Logo"]
    N1 --> N2
    N3["GetPublicTenantBrandingImageQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["TenantWorkspaceStore.PublicBrandingAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PublicTenantSitesController-Logo-63856de22914-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PublicTenantSitesController | `Logo` |
| GetPublicTenantBrandingImageQueryHandler | `Handle` |
| TenantWorkspaceStore | `PublicBrandingAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PublicTenantSitesController
    participant P2 as GetPublicTenantBrandingImageQueryHandler
    participant P3 as TenantWorkspaceStore
    participant P4 as PostgreSQL
    P0->>P1: GET Logo
    P1->>P2: Handle
    P2->>P3: PublicBrandingAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/public/tenant-sites/{subdomain}/favicon

Action: `Favicon`.

### Overview

Đọc/tra cứu thao tác `Favicon` của `PublicTenantSitesController`. Luồng được xử lý bởi `GetPublicTenantBrandingImageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/public/tenant-sites/{subdomain}/favicon` |
| URL service (Compose Development) | `http://localhost:5201/api/public/tenant-sites/{subdomain}/favicon` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/public/tenant-sites/{subdomain}/favicon` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/public/tenant-sites/Ví dụ/favicon HTTP/1.1
Host: localhost:5201
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `subdomain` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/public/tenant-sites/{subdomain}/favicon` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantBrandingImage` (ví dụ):
```json
{
  "content": "AQID",
  "contentType": "Ví dụ",
  "checksum": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `content` | Trường `Content` của `TenantBrandingImage` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checksum` | Trường `Checksum` của `TenantBrandingImage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 404 | `NotFoundException` | Hiá»‡p há»™i chÆ°a cÃ³ áº£nh nÃ y hoáº·c khÃ´ng cÃ²n hoáº¡t Ä‘á»™ng. |
| 404 | `NotFoundException` | KhÃ´ng tÃ¬m tháº¥y áº£nh hiá»‡p há»™i. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/public/tenant-sites/{subdomain}/favicon",
  "detail": "Hiá»‡p há»™i chÆ°a cÃ³ áº£nh nÃ y hoáº·c khÃ´ng cÃ²n hoáº¡t Ä‘á»™ng."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PublicTenantSitesController-Favicon-cdbb8b77ea97-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PublicTenantSitesController.Favicon"]
    N1 --> N2
    N3["GetPublicTenantBrandingImageQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["TenantWorkspaceStore.PublicBrandingAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PublicTenantSitesController-Favicon-cdbb8b77ea97-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PublicTenantSitesController | `Favicon` |
| GetPublicTenantBrandingImageQueryHandler | `Handle` |
| TenantWorkspaceStore | `PublicBrandingAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PublicTenantSitesController
    participant P2 as GetPublicTenantBrandingImageQueryHandler
    participant P3 as TenantWorkspaceStore
    participant P4 as PostgreSQL
    P0->>P1: GET Favicon
    P1->>P2: Handle
    P2->>P3: PublicBrandingAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
