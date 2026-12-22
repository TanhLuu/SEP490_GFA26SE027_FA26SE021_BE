# AdminTenantsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminTenantsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/tenants/names` | `Names` | [Chi tiết](#1-get-apiadmintenantsnames) |
| 2 | `POST` | `/api/admin/tenants` | `Create` | [Chi tiết](#2-post-apiadmintenants) |
| 3 | `GET` | `/api/admin/tenants` | `GetPage` | [Chi tiết](#3-get-apiadmintenants) |
| 4 | `GET` | `/api/admin/tenants/{tenantId}` | `GetById` | [Chi tiết](#4-get-apiadmintenantstenantid) |
| 5 | `POST` | `/api/admin/tenants/{tenantId}/complete-provisioning` | `CompleteProvisioning` | [Chi tiết](#5-post-apiadmintenantstenantidcomplete-provisioning) |

## 1. GET /api/admin/tenants/names

Action: `Names`.

### Overview

Đọc/tra cứu thao tác `Names` của `AdminTenantsController`. Luồng được xử lý bởi `GetTenantNamesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/names` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/names` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/names` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenants/names?tenantIds=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantIds` | query | `array<string (GUID)>` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<TenantNameResponse>` (ví dụ):
```json
[
  {
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "displayName": "Ví dụ"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Supply between 1 and 100 valid tenant IDs. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/names",
  "detail": "Supply between 1 and 100 valid tenant IDs."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantsController-Names-f80773d5568c-activity.svg)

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
    N3["AdminTenantsController.Names"]
    N2 --> N3
    N4["GetTenantNamesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantStore.GetNamesAsync"]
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

![Sequence Diagram](diagrams/AdminTenantsController-Names-f80773d5568c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantsController | `Names` |
| GetTenantNamesQueryHandler | `Handle` |
| TenantStore | `GetNamesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantsController
    participant P2 as GetTenantNamesQueryHandler
    participant P3 as TenantStore
    participant P4 as PostgreSQL
    P0->>P1: GET Names
    P1->>P2: Handle
    P2->>P3: GetNamesAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/admin/tenants

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `AdminTenantsController`. Luồng được xử lý bởi `CreateManagedTenantCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `request` — `CreateManagedTenantRequest`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "legalName": "Ví dụ",
  "shortName": null,
  "contactEmail": "user@example.com",
  "contactPhone": null,
  "addressText": null,
  "administratorEmail": "user@example.com",
  "administratorName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `legalName` | Trường `LegalName` của `CreateManagedTenantRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `shortName` | Trường `ShortName` của `CreateManagedTenantRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `contactEmail` | Trường `ContactEmail` của `CreateManagedTenantRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `contactPhone` | Trường `ContactPhone` của `CreateManagedTenantRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `CreateManagedTenantRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `administratorEmail` | Trường `AdministratorEmail` của `CreateManagedTenantRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `administratorName` | Trường `AdministratorName` của `CreateManagedTenantRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Response sample

Schema `ManagedTenantCreated` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "administratorAccountId": "11111111-1111-4111-8111-111111111111",
  "emailAccepted": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registrationId` | Trường `RegistrationId` của `ManagedTenantCreated` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `administratorAccountId` | Trường `AdministratorAccountId` của `ManagedTenantCreated` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `emailAccepted` | Trường `EmailAccepted` của `ManagedTenantCreated` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | ClientRequestId is required. |
| 400 | `ApplicationValidationException` | A valid email is required. |
| 400 | `DomainValidationException` | The administrator must select the plan after association creation. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | ContactEmail is invalid. |
| 400 | `DomainValidationException` | ContactPhone is invalid. |
| 403 | `ForbiddenException` | Only Super Admin may create an association. |
| 409 | `ConflictException` | ClientRequestId was already used with different association details. |
| 409 | `ConflictException` | The administrator email or request identity is already in use. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants",
  "detail": "ClientRequestId is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantsController-Create-34031f7fa103-activity.svg)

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
    N3["AdminTenantsController.Create"]
    N2 --> N3
    N4["CreateManagedTenantCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ManagedTenantStore.RegistrationByTenantAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/AdminTenantsController-Create-34031f7fa103-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantsController | `Create` |
| CreateManagedTenantCommandHandler | `Handle` |
| ManagedTenantStore | `RegistrationByTenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantsController
    participant P2 as CreateManagedTenantCommandHandler
    participant P3 as ManagedTenantStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: RegistrationByTenantAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 3. GET /api/admin/tenants

Action: `GetPage`.

### Overview

Đọc/tra cứu thao tác `GetPage` của `AdminTenantsController`. Luồng được xử lý bởi `GetTenantsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenants?status=ACTIVE&page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `status` | query | `array<enum (string)>` | Default: Không khai báo (mọi trạng thái) | Lặp lại để lọc nhiều trạng thái, ví dụ `status=PENDING&status=PROVISIONING`. Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` |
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
      "tenantCode": "EXAMPLE",
      "legalName": "Ví dụ",
      "status": "ACTIVE",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1,
      "currentSubscription": {
        "subscriptionId": "11111111-1111-4111-8111-111111111111",
        "planVersionId": "11111111-1111-4111-8111-111111111111",
        "status": "ACTIVE",
        "startsAt": "2026-11-22T09:00:00+07:00",
        "endsAt": "2026-11-22T09:00:00+07:00",
        "billingInvoiceId": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "activatedAt": "2026-11-22T09:00:00+07:00",
      "onboarding": null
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
| `items` | Danh sách kết quả | `array<TenantSummaryResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantCode` | Trường `TenantCode` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].legalName` | Trường `LegalName` của `PagedResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].version` | Trường `Version` của `PagedResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].currentSubscription` | Trường `CurrentSubscription` của `PagedResponse` | `TenantSubscriptionResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].currentSubscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].currentSubscription.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].currentSubscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `"ACTIVE"` |
| `items[].currentSubscription.startsAt` | Trường `StartsAt` của `PagedResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].currentSubscription.endsAt` | Trường `EndsAt` của `PagedResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].currentSubscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PagedResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].currentSubscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].currentSubscription.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].currentSubscription.version` | Trường `Version` của `PagedResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].activatedAt` | Thời điểm hoạt động lần đầu; hiệp hội `CLOSED` mà trường này null là đã hủy khởi tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].onboarding` | Bước khởi tạo hiện tại, máy chủ tính khi đọc; null khi hiệp hội đã hoạt động, bị đình chỉ hoặc đã đóng | `OnboardingProgress` | Cho phép null | Chỉ để hiển thị | `Xem JSON mẫu` |
| `items[].onboarding.step` | Bước hiện tại | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_DOCUMENTS`, `AWAITING_REVIEW`, `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED`, `AWAITING_PLAN`, `AWAITING_PAYMENT`, `ACTIVATING`, `ACTIVATION_DELAYED` | `"NEEDS_SUPPLEMENT"` |
| `items[].onboarding.reason` | Lý do nền tảng yêu cầu bổ sung hoặc từ chối hồ sơ | `string` | Cho phép null | Chỉ có ở `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED` | `"Giấy phép bị mờ"` |
| `items[].onboarding.paidAt` | Thời điểm xác nhận thanh toán kỳ đầu | `string (ISO-8601)` | Cho phép null | Chỉ có ở `ACTIVATING`, `ACTIVATION_DELAYED` | `null` |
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
| 400 | Khai báo response | Theo ProducesResponseType |
| 401 | Khai báo response | Theo ProducesResponseType |
| 403 | Khai báo response | Theo ProducesResponseType |
| 400 | `ApplicationValidationException` | Status has an unsupported value. |
| 400 | `ApplicationValidationException` | Page must be at least 1 and pageSize must be between 1 and 100. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants",
  "detail": "Status has an unsupported value."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantsController-GetPage-1e193f4ea508-activity.svg)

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
    N3["AdminTenantsController.GetPage"]
    N2 --> N3
    N4["GetTenantsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantStore.GetPageAsync"]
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

![Sequence Diagram](diagrams/AdminTenantsController-GetPage-1e193f4ea508-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantsController | `GetPage` |
| GetTenantsQueryHandler | `Handle` |
| TenantStore | `GetPageAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantsController
    participant P2 as GetTenantsQueryHandler
    participant P3 as TenantStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetPage
    P1->>P2: Handle
    P2->>P3: GetPageAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/admin/tenants/{tenantId}

Action: `GetById`.

### Overview

Đọc/tra cứu thao tác `GetById` của `AdminTenantsController`. Luồng được xử lý bởi `GetTenantQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/tenants/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantDetailResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantCode": "EXAMPLE",
  "legalName": "Ví dụ",
  "status": "ACTIVE",
  "provisionedAt": null,
  "activatedAt": null,
  "closedAt": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "profile": {
    "displayName": "Ví dụ",
    "shortName": null,
    "description": null,
    "contactEmail": null,
    "contactPhone": null,
    "addressText": null,
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "subdomain": null,
    "legalName": null,
    "taxId": null
  },
  "branding": {
    "logoObjectKey": null,
    "faviconObjectKey": null,
    "primaryColor": null,
    "secondaryColor": null,
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "logoUrl": null,
    "faviconUrl": null
  },
  "currentSubscription": {
    "subscriptionId": "11111111-1111-4111-8111-111111111111",
    "planVersionId": "11111111-1111-4111-8111-111111111111",
    "status": "ACTIVE",
    "startsAt": "2026-11-22T09:00:00+07:00",
    "endsAt": "2026-11-22T09:00:00+07:00",
    "billingInvoiceId": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "sourceAssociationRegistrationId": null,
  "taxId": "0101248141",
  "onboarding": null,
  "statusHistory": [
    {
      "historyId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "ACTIVE",
      "changedByAccountId": null,
      "changedAt": "2026-11-22T09:00:00+07:00",
      "reason": null
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantCode` | Trường `TenantCode` của `TenantDetailResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `legalName` | Trường `LegalName` của `TenantDetailResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `taxId` | Mã số thuế của hiệp hội; null với hiệp hội tạo trước khi thu thập mã số thuế | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `provisionedAt` | Trường `ProvisionedAt` của `TenantDetailResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `activatedAt` | Trường `ActivatedAt` của `TenantDetailResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `TenantDetailResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `TenantDetailResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `profile` | Trường `Profile` của `TenantDetailResponse` | `TenantProfileResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `profile.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `profile.shortName` | Trường `ShortName` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `profile.contactEmail` | Trường `ContactEmail` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.contactPhone` | Trường `ContactPhone` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.addressText` | Trường `AddressText` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `profile.subdomain` | Trường `Subdomain` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.legalName` | Trường `LegalName` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `profile.taxId` | Mã số thuế của hiệp hội (chỉ đọc) | `string` | Cho phép null | Xem Validation | `null` |
| `branding` | Trường `Branding` của `TenantDetailResponse` | `TenantBrandingResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `branding.logoObjectKey` | Trường `LogoObjectKey` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `branding.faviconObjectKey` | Trường `FaviconObjectKey` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `branding.primaryColor` | Trường `PrimaryColor` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `branding.secondaryColor` | Trường `SecondaryColor` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `branding.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `branding.logoUrl` | Trường `LogoUrl` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `branding.faviconUrl` | Trường `FaviconUrl` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `currentSubscription` | Trường `CurrentSubscription` của `TenantDetailResponse` | `TenantSubscriptionResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `currentSubscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentSubscription.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentSubscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `"ACTIVE"` |
| `currentSubscription.startsAt` | Trường `StartsAt` của `TenantDetailResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `currentSubscription.endsAt` | Trường `EndsAt` của `TenantDetailResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `currentSubscription.billingInvoiceId` | Trường `BillingInvoiceId` của `TenantDetailResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `currentSubscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `currentSubscription.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `currentSubscription.version` | Trường `Version` của `TenantDetailResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `sourceAssociationRegistrationId` | Trường `SourceAssociationRegistrationId` của `TenantDetailResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `onboarding` | Bước khởi tạo hiện tại, máy chủ tính khi đọc; null khi hiệp hội đã hoạt động, bị đình chỉ hoặc đã đóng | `OnboardingProgress` | Cho phép null | Chỉ để hiển thị | `Xem JSON mẫu` |
| `onboarding.step` | Bước hiện tại | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_DOCUMENTS`, `AWAITING_REVIEW`, `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED`, `AWAITING_PLAN`, `AWAITING_PAYMENT`, `ACTIVATING`, `ACTIVATION_DELAYED` | `"NEEDS_SUPPLEMENT"` |
| `onboarding.reason` | Lý do nền tảng yêu cầu bổ sung hoặc từ chối hồ sơ | `string` | Cho phép null | Chỉ có ở `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED` | `"Giấy phép bị mờ"` |
| `onboarding.paidAt` | Thời điểm xác nhận thanh toán kỳ đầu | `string (ISO-8601)` | Cho phép null | Chỉ có ở `ACTIVATING`, `ACTIVATION_DELAYED` | `null` |
| `statusHistory` | Trường `StatusHistory` của `TenantDetailResponse` | `array<TenantStatusHistoryResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `statusHistory[].historyId` | Trường `HistoryId` của `TenantDetailResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `statusHistory[].fromStatus` | Trường `FromStatus` của `TenantDetailResponse` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `null` |
| `statusHistory[].toStatus` | Trường `ToStatus` của `TenantDetailResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `statusHistory[].changedByAccountId` | Trường `ChangedByAccountId` của `TenantDetailResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `statusHistory[].changedAt` | Trường `ChangedAt` của `TenantDetailResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `statusHistory[].reason` | Trường `Reason` của `TenantDetailResponse` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | Khai báo response | Theo ProducesResponseType |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "Resource not found",
  "instance": "/api/admin/tenants/{tenantId}",
  "detail": "Nhánh lỗi tại GetTenantQueryHandler.Handle"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantsController-GetById-47872991b605-activity.svg)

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
    N3["AdminTenantsController.GetById"]
    N2 --> N3
    N4["GetTenantQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantStore.GetDetailsAsync"]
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

![Sequence Diagram](diagrams/AdminTenantsController-GetById-47872991b605-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantsController | `GetById` |
| GetTenantQueryHandler | `Handle` |
| TenantStore | `GetDetailsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantsController
    participant P2 as GetTenantQueryHandler
    participant P3 as TenantStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetById
    P1->>P2: Handle
    P2->>P3: GetDetailsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/admin/tenants/{tenantId}/complete-provisioning

Action: `CompleteProvisioning`.

### Overview

Thực hiện thao tác `CompleteProvisioning` của `AdminTenantsController`. Luồng được xử lý bởi `CompleteTenantProvisioningCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/complete-provisioning` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/complete-provisioning` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/complete-provisioning` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants/11111111-1111-4111-8111-111111111111/complete-provisioning HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/complete-provisioning` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `TenantActivationResult` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "subscriptionId": "11111111-1111-4111-8111-111111111111",
  "tenantStatus": "ACTIVE",
  "subscriptionStatus": "ACTIVE",
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "provisionedAt": null,
  "activatedAt": null,
  "wasAlreadyActive": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantStatus` | Trường `TenantStatus` của `TenantActivationResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `subscriptionStatus` | Trường `SubscriptionStatus` của `TenantActivationResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `startsAt` | Trường `StartsAt` của `TenantActivationResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `TenantActivationResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `provisionedAt` | Trường `ProvisionedAt` của `TenantActivationResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `activatedAt` | Trường `ActivatedAt` của `TenantActivationResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `wasAlreadyActive` | Trường `WasAlreadyActive` của `TenantActivationResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | Khai báo response | Theo ProducesResponseType |
| 409 | Khai báo response | Theo ProducesResponseType |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | BillingPeriod has an unsupported value. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant has no subscription to activate. |
| 409 | `ConflictException` | Tenant activation state is inconsistent with its subscription. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | TenantProfile is required before activation. |
| 409 | `ConflictException` | A verified pending subscription is required before activation. |
| 409 | `ConflictException` | Association administrator access preparation has not completed. |
| 409 | `ConflictException` | The approved registration and administrator candidate could not be resolved. |
| 409 | `ConflictException` | Tenant activation conflicts with current data. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `LEGAL_VERIFICATION_REQUIRED` | The association's legal dossier must be approved before activation. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/complete-provisioning",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantsController-CompleteProvisioning-292abd2e41ef-activity.svg)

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
    N3["AdminTenantsController.CompleteProvisioning"]
    N2 --> N3
    N4["CompleteTenantProvisioningCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantProvisioningActions.CompleteTenantProvisioningAsync"]
    N5 --> N6
    N7["TenantActivationStore.InTransactionAsync"]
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

![Sequence Diagram](diagrams/AdminTenantsController-CompleteProvisioning-292abd2e41ef-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantsController | `CompleteProvisioning` |
| CompleteTenantProvisioningCommandHandler | `Handle` |
| TenantProvisioningActions | `CompleteTenantProvisioningAsync` |
| TenantActivationStore | `InTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantsController
    participant P2 as CompleteTenantProvisioningCommandHandler
    participant P3 as TenantProvisioningActions
    participant P4 as TenantActivationStore
    participant P5 as PostgreSQL
    P0->>P1: POST CompleteProvisioning
    P1->>P2: Handle
    P2->>P3: CompleteTenantProvisioningAsync
    P3->>P4: InTransactionAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
