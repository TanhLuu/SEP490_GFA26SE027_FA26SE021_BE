# PagedListsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `PagedListsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/association-registrations/mine/page` | `Mine` | [Chi tiết](#1-get-apiassociation-registrationsminepage) |
| 2 | `GET` | `/api/associations` | `Associations` | [Chi tiết](#2-get-apiassociations) |
| 3 | `GET` | `/api/associations/{tenantId}/colors` | `Colors` | [Chi tiết](#3-get-apiassociationstenantidcolors) |
| 4 | `GET` | `/api/tenants/{tenantId}/support-requests/page` | `TenantSupport` | [Chi tiết](#4-get-apitenantstenantidsupport-requestspage) |
| 5 | `GET` | `/api/admin/support-requests/page` | `AllSupport` | [Chi tiết](#5-get-apiadminsupport-requestspage) |

## 1. GET /api/association-registrations/mine/page

Action: `Mine`.

### Overview

Đọc/tra cứu thao tác `Mine` của `PagedListsController`. Luồng được xử lý bởi `GetMySupportRequestsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association-registrations/mine/page` |
| URL service (Compose Development) | `http://localhost:5201/api/association-registrations/mine/page` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/association-registrations/mine/page` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/association-registrations/mine/page?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResponse` (ví dụ):
```json
{
  "items": [
    {
      "associationRegistrationId": "11111111-1111-4111-8111-111111111111",
      "submittedByAccountId": "11111111-1111-4111-8111-111111111111",
      "legalName": "Ví dụ",
      "shortName": null,
      "status": "PENDING_CREATION",
      "requestedPlanVersion": {
        "planVersionId": "11111111-1111-4111-8111-111111111111",
        "planId": "11111111-1111-4111-8111-111111111111",
        "planCode": "EXAMPLE",
        "planName": "Ví dụ",
        "versionNo": 1,
        "priceAmount": 100000,
        "billingPeriod": "MONTHLY",
        "effectiveFrom": "2026-11-22T09:00:00+07:00",
        "effectiveTo": null
      },
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1,
      "activation": {
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "tenantStatus": "ACTIVE",
        "initialSubscriptionStatus": null,
        "taxId": "0101248141",
        "onboarding": null
      }
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AssociationRegistrationListItemResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].associationRegistrationId` | Trường `AssociationRegistrationId` của `PagedResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].submittedByAccountId` | Trường `SubmittedByAccountId` của `PagedResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].legalName` | Trường `LegalName` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].shortName` | Trường `ShortName` của `PagedResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_CREATION`, `ESTABLISHED` | `"PENDING_CREATION"` |
| `items[].requestedPlanVersion` | Trường `RequestedPlanVersion` của `PagedResponse` | `RequestedPlanVersionResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].requestedPlanVersion.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].requestedPlanVersion.planId` | Trường `PlanId` của `PagedResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].requestedPlanVersion.planCode` | Trường `PlanCode` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].requestedPlanVersion.planName` | Trường `PlanName` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].requestedPlanVersion.versionNo` | Trường `VersionNo` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].requestedPlanVersion.priceAmount` | Trường `PriceAmount` của `PagedResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `items[].requestedPlanVersion.billingPeriod` | Trường `BillingPeriod` của `PagedResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `items[].requestedPlanVersion.effectiveFrom` | Trường `EffectiveFrom` của `PagedResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].requestedPlanVersion.effectiveTo` | Trường `EffectiveTo` của `PagedResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].version` | Trường `Version` của `PagedResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].activation` | Trường `Activation` của `PagedResponse` | `AssociationActivationResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].activation.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].activation.tenantStatus` | Trường `TenantStatus` của `PagedResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `items[].activation.initialSubscriptionStatus` | Trường `InitialSubscriptionStatus` của `PagedResponse` | `enum (string)` | Cho phép null | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `null` |
| `items[].activation.taxId` | Mã số thuế của hiệp hội do Super Admin nhập khi tạo (chỉ đọc) | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `items[].activation.onboarding` | Bước khởi tạo hiện tại, máy chủ tính khi đọc; null khi hiệp hội đã hoạt động, bị đình chỉ hoặc đã đóng | `OnboardingProgress` | Cho phép null | Chỉ để hiển thị | `Xem JSON mẫu` |
| `items[].activation.onboarding.step` | Bước hiện tại | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_DOCUMENTS`, `AWAITING_REVIEW`, `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED`, `AWAITING_PLAN`, `AWAITING_PAYMENT`, `ACTIVATING`, `ACTIVATION_DELAYED` | `"NEEDS_SUPPLEMENT"` |
| `items[].activation.onboarding.reason` | Lý do nền tảng yêu cầu bổ sung hoặc từ chối hồ sơ | `string` | Cho phép null | Chỉ có ở `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED` | `"Giấy phép bị mờ"` |
| `items[].activation.onboarding.paidAt` | Thời điểm xác nhận thanh toán kỳ đầu | `string (ISO-8601)` | Cho phép null | Chỉ có ở `ACTIVATING`, `ACTIVATION_DELAYED` | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalPages` | Trường `TotalPages` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Page >= 1 and pageSize between 1 and 100 are required. |
| 403 | `ForbiddenException` | Account ID is required. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/association-registrations/mine/page",
  "detail": "Page >= 1 and pageSize between 1 and 100 are required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PagedListsController-Mine-a98e57c5506a-activity.svg)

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
    N3["PagedListsController.Mine"]
    N2 --> N3
    N4["GetMySupportRequestsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformListStore.GetMyRegistrationsAsync"]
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

![Sequence Diagram](diagrams/PagedListsController-Mine-a98e57c5506a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PagedListsController | `Mine` |
| GetMySupportRequestsQueryHandler | `Handle` |
| PlatformListStore | `GetMyRegistrationsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PagedListsController
    participant P2 as GetMySupportRequestsQueryHandler
    participant P3 as PlatformListStore
    participant P4 as PostgreSQL
    P0->>P1: GET Mine
    P1->>P2: Handle
    P2->>P3: GetMyRegistrationsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/associations

Action: `Associations`.

### Overview

Mục đích: ACTIVE associations open to membership discovery (any signed-in account; public display data only).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/associations` |
| URL service (Compose Development) | `http://localhost:5201/api/associations` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/associations` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/associations?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `search` | query | `string` | Default: `null` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResponse` (ví dụ):
```json
{
  "items": [
    {
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "displayName": "Ví dụ",
      "shortName": null,
      "legalVerifiedAt": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AssociationDirectoryItemResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].shortName` | Trường `ShortName` của `PagedResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].legalVerifiedAt` | Trường `LegalVerifiedAt` của `PagedResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalPages` | Trường `TotalPages` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Page >= 1 and pageSize between 1 and 100 are required. |
| 400 | `ApplicationValidationException` | Search must be at most 200 characters. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/associations",
  "detail": "Page >= 1 and pageSize between 1 and 100 are required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PagedListsController-Associations-fe43fc6c4634-activity.svg)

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
    N3["PagedListsController.Associations"]
    N2 --> N3
    N4["GetAssociationDirectoryQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformListStore.GetAssociationDirectoryAsync"]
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

![Sequence Diagram](diagrams/PagedListsController-Associations-fe43fc6c4634-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PagedListsController | `Associations` |
| GetAssociationDirectoryQueryHandler | `Handle` |
| PlatformListStore | `GetAssociationDirectoryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PagedListsController
    participant P2 as GetAssociationDirectoryQueryHandler
    participant P3 as PlatformListStore
    participant P4 as PostgreSQL
    P0->>P1: GET Associations
    P1->>P2: Handle
    P2->>P3: GetAssociationDirectoryAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/associations/{tenantId}/colors

Action: `Colors`.

### Overview

Mục đích: Public visual colors only; does not grant tenant workspace access.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/associations/{tenantId:guid}/colors` |
| URL service (Compose Development) | `http://localhost:5201/api/associations/{tenantId}/colors` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/associations/{tenantId}/colors` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/associations/11111111-1111-4111-8111-111111111111/colors HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/associations/{tenantId:guid}/colors` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationColorsResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "primaryColor": null,
  "secondaryColor": null,
  "displayName": null,
  "subdomain": null,
  "logoUrl": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `primaryColor` | Trường `PrimaryColor` của `AssociationColorsResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `secondaryColor` | Trường `SecondaryColor` của `AssociationColorsResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `displayName` | Tên hiển thị | `string` | Cho phép null | Xem Validation | `null` |
| `subdomain` | Trường `Subdomain` của `AssociationColorsResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `logoUrl` | Trường `LogoUrl` của `AssociationColorsResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `NotFoundException` | Active association was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/associations/{tenantId}/colors",
  "detail": "Active association was not found."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PagedListsController-Colors-096513473c36-activity.svg)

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
    N3["PagedListsController.Colors"]
    N2 --> N3
    N4["GetAssociationColorsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformListStore.GetAssociationColorsAsync"]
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

![Sequence Diagram](diagrams/PagedListsController-Colors-096513473c36-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PagedListsController | `Colors` |
| GetAssociationColorsQueryHandler | `Handle` |
| PlatformListStore | `GetAssociationColorsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PagedListsController
    participant P2 as GetAssociationColorsQueryHandler
    participant P3 as PlatformListStore
    participant P4 as PostgreSQL
    P0->>P1: GET Colors
    P1->>P2: Handle
    P2->>P3: GetAssociationColorsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/tenants/{tenantId}/support-requests/page

Action: `TenantSupport`.

### Overview

Đọc/tra cứu thao tác `TenantSupport` của `PagedListsController`. Luồng được xử lý bởi `GetTenantSupportRequestsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/support-requests/page` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/support-requests/page` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/support-requests/page` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_SUPPORT_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/support-requests/page?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/support-requests/page` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResponse` (ví dụ):
```json
{
  "items": [
    {
      "supportRequestId": "11111111-1111-4111-8111-111111111111",
      "tenantId": null,
      "subject": "Ví dụ",
      "status": "OPEN",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "resolvedAt": null,
      "requesterCompanyId": null,
      "recipientTenantId": null,
      "recipientName": null,
      "channel": "AA_TO_SA"
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SupportRequestListItemResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].supportRequestId` | Trường `SupportRequestId` của `PagedResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].subject` | Trường `Subject` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `OPEN`, `IN_PROGRESS`, `RESOLVED` | `"OPEN"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].resolvedAt` | Trường `ResolvedAt` của `PagedResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].requesterCompanyId` | Trường `RequesterCompanyId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].recipientTenantId` | Trường `RecipientTenantId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].recipientName` | Trường `RecipientName` của `PagedResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` | `"AA_TO_SA"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalPages` | Trường `TotalPages` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Page >= 1 and pageSize between 1 and 100 are required. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Tenant was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/support-requests/page",
  "detail": "Page >= 1 and pageSize between 1 and 100 are required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PagedListsController-TenantSupport-c7fc28b69b1d-activity.svg)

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
    N3["PagedListsController.TenantSupport"]
    N2 --> N3
    N4["GetTenantSupportRequestsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformListStore.TenantExistsAsync"]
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

![Sequence Diagram](diagrams/PagedListsController-TenantSupport-c7fc28b69b1d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PagedListsController | `TenantSupport` |
| GetTenantSupportRequestsQueryHandler | `Handle` |
| PlatformListStore | `TenantExistsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PagedListsController
    participant P2 as GetTenantSupportRequestsQueryHandler
    participant P3 as PlatformListStore
    participant P4 as PostgreSQL
    P0->>P1: GET TenantSupport
    P1->>P2: Handle
    P2->>P3: TenantExistsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/admin/support-requests/page

Action: `AllSupport`.

### Overview

Đọc/tra cứu thao tác `AllSupport` của `PagedListsController`. Luồng được xử lý bởi `GetAdminSupportRequestsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/support-requests/page` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/support-requests/page` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/support-requests/page` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/support-requests/page?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `search` | query | `string` | Cho phép null | Xem Validation |
| `status` | query | `enum (string)` | Cho phép null | Giá trị: `OPEN`, `IN_PROGRESS`, `RESOLVED` |
| `channel` | query | `enum (string)` | Cho phép null | Giá trị: `AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResponse` (ví dụ):
```json
{
  "items": [
    {
      "supportRequestId": "11111111-1111-4111-8111-111111111111",
      "tenantId": null,
      "subject": "Ví dụ",
      "status": "OPEN",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "resolvedAt": null,
      "requesterCompanyId": null,
      "recipientTenantId": null,
      "recipientName": null,
      "channel": "AA_TO_SA"
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SupportRequestListItemResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].supportRequestId` | Trường `SupportRequestId` của `PagedResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].subject` | Trường `Subject` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `OPEN`, `IN_PROGRESS`, `RESOLVED` | `"OPEN"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].resolvedAt` | Trường `ResolvedAt` của `PagedResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].requesterCompanyId` | Trường `RequesterCompanyId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].recipientTenantId` | Trường `RecipientTenantId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].recipientName` | Trường `RecipientName` của `PagedResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].channel` | Kênh ứng dụng | `enum (string)` | Không nullable theo kiểu | Giá trị: `AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` | `"AA_TO_SA"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalPages` | Trường `TotalPages` của `PagedResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Page >= 1 and pageSize between 1 and 100 are required. |
| 400 | `ApplicationValidationException` | Search must be at most 200 characters. |
| 400 | `ApplicationValidationException` | Invalid support status. |
| 400 | `ApplicationValidationException` | This channel belongs to association support. |
| 404 | `NotFoundException` | Tenant was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/support-requests/page",
  "detail": "Page >= 1 and pageSize between 1 and 100 are required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PagedListsController-AllSupport-9a46f4b6bdf6-activity.svg)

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
    N3["PagedListsController.AllSupport"]
    N2 --> N3
    N4["GetAdminSupportRequestsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PlatformListStore.TenantExistsAsync"]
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

![Sequence Diagram](diagrams/PagedListsController-AllSupport-9a46f4b6bdf6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PagedListsController | `AllSupport` |
| GetAdminSupportRequestsQueryHandler | `Handle` |
| PlatformListStore | `TenantExistsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PagedListsController
    participant P2 as GetAdminSupportRequestsQueryHandler
    participant P3 as PlatformListStore
    participant P4 as PostgreSQL
    P0->>P1: GET AllSupport
    P1->>P2: Handle
    P2->>P3: TenantExistsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
