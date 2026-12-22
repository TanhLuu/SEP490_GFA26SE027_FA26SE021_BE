# AssociationRegistrationsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AssociationRegistrationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/association-registrations/{id}/select-plan` | `SelectInitialPlan` | [Chi tiết](#1-post-apiassociation-registrationsidselect-plan) |
| 2 | `GET` | `/api/association-registrations/{id}` | `GetById` | [Chi tiết](#2-get-apiassociation-registrationsid) |

## 1. POST /api/association-registrations/{id}/select-plan

Action: `SelectInitialPlan`.

### Overview

Thực hiện thao tác `SelectInitialPlan` của `AssociationRegistrationsController`. Luồng được xử lý bởi `SelectInitialSubscriptionPlanCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association-registrations/{id:guid}/select-plan` |
| URL service (Compose Development) | `http://localhost:5201/api/association-registrations/{id}/select-plan` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/association-registrations/{id}/select-plan` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/association-registrations/11111111-1111-4111-8111-111111111111/select-plan HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association-registrations/{id:guid}/select-plan` |

Body `request` — `SelectInitialPlanRequest`:
```json
{
  "planVersionId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `string (GUID)` (ví dụ):
```json
"11111111-1111-4111-8111-111111111111"
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `ApplicationValidationException` | Số tiền gói phải là số nguyên từ 1.000 đến 50.000.000 đồng để thanh toán qua PayOS. |
| 400 | `ApplicationValidationException` | PlanVersionId is required. |
| 400 | `DomainValidationException` | Only the assigned administrator may select the initial plan. |
| 400 | `DomainValidationException` | Association has not been established. |
| 400 | `DomainValidationException` | An initial plan has already been selected. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | EndsAt must be later than StartsAt. |
| 400 | `DomainValidationException` | BillingPeriod has an unsupported value. |
| 403 | `ForbiddenException` | Authentication required. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Plan version was not found. |
| 409 | `ConflictException` | Association must have been created by Super Admin. |
| 409 | `ConflictException` | Initial plan selection requires a pending tenant. |
| 409 | `ConflictException` | Association assignment changed. |
| 409 | `ConflictException` | An initial plan has already been selected. |
| 409 | `ConflictException` | Plan version is not selectable. |
| 409 | `LEGAL_VERIFICATION_REQUIRED` | The association's legal dossier must be approved before choosing a plan. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/association-registrations/{id}/select-plan",
  "detail": "Số tiền gói phải là số nguyên từ 1.000 đến 50.000.000 đồng để thanh toán qua PayOS."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AssociationRegistrationsController-SelectInitialPlan-6f323bd11b36-activity.svg)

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
    N3["AssociationRegistrationsController.SelectInitialPlan"]
    N2 --> N3
    N4["SelectInitialSubscriptionPlanCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ManagedTenantStore.InTransactionAsync"]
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

![Sequence Diagram](diagrams/AssociationRegistrationsController-SelectInitialPlan-6f323bd11b36-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationRegistrationsController | `SelectInitialPlan` |
| SelectInitialSubscriptionPlanCommandHandler | `Handle` |
| ManagedTenantStore | `InTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationRegistrationsController
    participant P2 as SelectInitialSubscriptionPlanCommandHandler
    participant P3 as ManagedTenantStore
    participant P4 as PostgreSQL
    P0->>P1: POST SelectInitialPlan
    P1->>P2: Handle
    P2->>P3: InTransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/association-registrations/{id}

Action: `GetById`.

### Overview

Đọc/tra cứu thao tác `GetById` của `AssociationRegistrationsController`. Luồng được xử lý bởi `GetAssociationRegistrationQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association-registrations/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/association-registrations/{id}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/association-registrations/{id}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `Authenticated` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/association-registrations/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association-registrations/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationRegistrationResponse` (ví dụ):
```json
{
  "associationRegistrationId": "11111111-1111-4111-8111-111111111111",
  "submittedByAccountId": "11111111-1111-4111-8111-111111111111",
  "legalName": "Ví dụ",
  "shortName": null,
  "contactEmail": "user@example.com",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Ví dụ",
  "representativeEmail": "user@example.com",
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
  "status": "PENDING_CREATION",
  "approvedTenantId": null,
  "establishedAt": null,
  "establishedByAccountId": null,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "history": [
    {
      "associationRegistrationHistoryId": "11111111-1111-4111-8111-111111111111",
      "fromStatus": null,
      "toStatus": "ACTIVE",
      "changedByAccountId": null,
      "changedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "activation": {
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "tenantStatus": "ACTIVE",
    "initialSubscriptionStatus": null,
    "taxId": "0101248141",
    "onboarding": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `associationRegistrationId` | Trường `AssociationRegistrationId` của `AssociationRegistrationResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedByAccountId` | Trường `SubmittedByAccountId` của `AssociationRegistrationResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `legalName` | Trường `LegalName` của `AssociationRegistrationResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `shortName` | Trường `ShortName` của `AssociationRegistrationResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `contactEmail` | Trường `ContactEmail` của `AssociationRegistrationResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `contactPhone` | Trường `ContactPhone` của `AssociationRegistrationResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `addressText` | Trường `AddressText` của `AssociationRegistrationResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `representativeName` | Trường `RepresentativeName` của `AssociationRegistrationResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `representativeEmail` | Trường `RepresentativeEmail` của `AssociationRegistrationResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `requestedPlanVersion` | Trường `RequestedPlanVersion` của `AssociationRegistrationResponse` | `RequestedPlanVersionResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `requestedPlanVersion.planVersionId` | ID phiên bản gói | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `requestedPlanVersion.planId` | Trường `PlanId` của `AssociationRegistrationResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `requestedPlanVersion.planCode` | Trường `PlanCode` của `AssociationRegistrationResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `requestedPlanVersion.planName` | Trường `PlanName` của `AssociationRegistrationResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `requestedPlanVersion.versionNo` | Trường `VersionNo` của `AssociationRegistrationResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `requestedPlanVersion.priceAmount` | Trường `PriceAmount` của `AssociationRegistrationResponse` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `requestedPlanVersion.billingPeriod` | Trường `BillingPeriod` của `AssociationRegistrationResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `MONTHLY`, `YEARLY` | `"MONTHLY"` |
| `requestedPlanVersion.effectiveFrom` | Trường `EffectiveFrom` của `AssociationRegistrationResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `requestedPlanVersion.effectiveTo` | Trường `EffectiveTo` của `AssociationRegistrationResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_CREATION`, `ESTABLISHED` | `"PENDING_CREATION"` |
| `approvedTenantId` | Trường `ApprovedTenantId` của `AssociationRegistrationResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `establishedAt` | Trường `EstablishedAt` của `AssociationRegistrationResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `establishedByAccountId` | Trường `EstablishedByAccountId` của `AssociationRegistrationResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `AssociationRegistrationResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `history` | Trường `History` của `AssociationRegistrationResponse` | `array<AssociationRegistrationHistoryResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `history[].associationRegistrationHistoryId` | Trường `AssociationRegistrationHistoryId` của `AssociationRegistrationResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `history[].fromStatus` | Trường `FromStatus` của `AssociationRegistrationResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `history[].toStatus` | Trường `ToStatus` của `AssociationRegistrationResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `history[].changedByAccountId` | Trường `ChangedByAccountId` của `AssociationRegistrationResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `history[].changedAt` | Trường `ChangedAt` của `AssociationRegistrationResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `activation` | Trường `Activation` của `AssociationRegistrationResponse` | `AssociationActivationResponse` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `activation.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `activation.tenantStatus` | Trường `TenantStatus` của `AssociationRegistrationResponse` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `activation.initialSubscriptionStatus` | Trường `InitialSubscriptionStatus` của `AssociationRegistrationResponse` | `enum (string)` | Cho phép null | Giá trị: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED` | `null` |
| `activation.taxId` | Mã số thuế của hiệp hội do Super Admin nhập khi tạo (chỉ đọc) | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `activation.onboarding` | Bước khởi tạo hiện tại, máy chủ tính khi đọc; null khi hiệp hội đã hoạt động, bị đình chỉ hoặc đã đóng | `OnboardingProgress` | Cho phép null | Chỉ để hiển thị | `Xem JSON mẫu` |
| `activation.onboarding.step` | Bước hiện tại | `enum (string)` | Không nullable theo kiểu | Giá trị: `AWAITING_DOCUMENTS`, `AWAITING_REVIEW`, `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED`, `AWAITING_PLAN`, `AWAITING_PAYMENT`, `ACTIVATING`, `ACTIVATION_DELAYED` | `"NEEDS_SUPPLEMENT"` |
| `activation.onboarding.reason` | Lý do nền tảng yêu cầu bổ sung hoặc từ chối hồ sơ | `string` | Cho phép null | Chỉ có ở `NEEDS_SUPPLEMENT`, `DOCUMENTS_REJECTED` | `"Giấy phép bị mờ"` |
| `activation.onboarding.paidAt` | Thời điểm xác nhận thanh toán kỳ đầu | `string (ISO-8601)` | Cho phép null | Chỉ có ở `ACTIVATING`, `ACTIVATION_DELAYED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | Khai báo response | Theo ProducesResponseType |
| 404 | Khai báo response | Theo ProducesResponseType |
| 403 | `ForbiddenException` | A valid authenticated account ID is required. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/association-registrations/{id}",
  "detail": "A valid authenticated account ID is required."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AssociationRegistrationsController-GetById-4404816e50df-activity.svg)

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
    N3["AssociationRegistrationsController.GetById"]
    N2 --> N3
    N4["GetAssociationRegistrationQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationRegistrationStore.GetOwnedDetailsAsync"]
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

![Sequence Diagram](diagrams/AssociationRegistrationsController-GetById-4404816e50df-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationRegistrationsController | `GetById` |
| GetAssociationRegistrationQueryHandler | `Handle` |
| AssociationRegistrationStore | `GetOwnedDetailsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationRegistrationsController
    participant P2 as GetAssociationRegistrationQueryHandler
    participant P3 as AssociationRegistrationStore
    participant P4 as PostgreSQL
    P0->>P1: GET GetById
    P1->>P2: Handle
    P2->>P3: GetOwnedDetailsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
