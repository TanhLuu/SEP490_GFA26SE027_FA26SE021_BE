# InternalMembershipAllowancesController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `InternalMembershipAllowancesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/membership-allowances/consume` | `Consume` | [Chi tiết](#1-post-apiinternalmembership-allowancesconsume) |
| 2 | `POST` | `/api/internal/membership-allowances/release` | `Release` | [Chi tiết](#2-post-apiinternalmembership-allowancesrelease) |
| 3 | `POST` | `/api/internal/membership-allowances/existing-concurrent` | `Existing` | [Chi tiết](#3-post-apiinternalmembership-allowancesexisting-concurrent) |

## 1. POST /api/internal/membership-allowances/consume

Action: `Consume`.

### Overview

Thực hiện thao tác `Consume` của `InternalMembershipAllowancesController`. Luồng được xử lý bởi `AllowanceConsumeCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/membership-allowances/consume` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/membership-allowances/consume` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `MembershipBenefits` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/internal/membership-allowances/consume HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `AllowanceConsumeInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "benefitCode": "EXAMPLE",
  "quantity": 1,
  "idempotencyKey": "Ví dụ",
  "sourceService": "Ví dụ",
  "sourceReference": "Ví dụ",
  "consumptionId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `benefitCode` | Trường `BenefitCode` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `quantity` | Trường `Quantity` của `AllowanceConsumeInput` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `idempotencyKey` | Trường `IdempotencyKey` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sourceService` | Trường `SourceService` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sourceReference` | Trường `SourceReference` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `consumptionId` | Trường `ConsumptionId` của `AllowanceConsumeInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AllowanceDecision` (ví dụ):
```json
{
  "allowed": false,
  "limit": null,
  "used": 1,
  "remaining": null,
  "periodEnd": null,
  "code": null,
  "duplicate": false,
  "consumptionId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `allowed` | Trường `Allowed` của `AllowanceDecision` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `limit` | Trường `Limit` của `AllowanceDecision` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `used` | Trường `Used` của `AllowanceDecision` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `remaining` | Trường `Remaining` của `AllowanceDecision` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `periodEnd` | Trường `PeriodEnd` của `AllowanceDecision` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `code` | Mã | `string` | Cho phép null | Xem Validation | `null` |
| `duplicate` | Trường `Duplicate` của `AllowanceDecision` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `consumptionId` | Trường `ConsumptionId` của `AllowanceDecision` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_BENEFIT_REQUEST",
  "code": "INVALID_BENEFIT_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InternalMembershipAllowancesController-Consume-7206b5a150c2-activity.svg)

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
    N3["InternalMembershipAllowancesController.Consume"]
    N2 --> N3
    N4["AllowanceConsumeCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipAllowanceActions.ActiveAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/InternalMembershipAllowancesController-Consume-7206b5a150c2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalMembershipAllowancesController | `Consume` |
| AllowanceConsumeCommandHandler | `Handle` |
| MembershipAllowanceActions | `ActiveAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalMembershipAllowancesController
    participant P2 as AllowanceConsumeCommandHandler
    participant P3 as MembershipAllowanceActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Consume
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/internal/membership-allowances/release

Action: `Release`.

### Overview

Thực hiện thao tác `Release` của `InternalMembershipAllowancesController`. Luồng được xử lý bởi `AllowanceReleaseCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/membership-allowances/release` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/membership-allowances/release` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `MembershipBenefits` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/internal/membership-allowances/release HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `AllowanceConsumeInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "benefitCode": "EXAMPLE",
  "quantity": 1,
  "idempotencyKey": "Ví dụ",
  "sourceService": "Ví dụ",
  "sourceReference": "Ví dụ",
  "consumptionId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `benefitCode` | Trường `BenefitCode` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `quantity` | Trường `Quantity` của `AllowanceConsumeInput` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `idempotencyKey` | Trường `IdempotencyKey` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sourceService` | Trường `SourceService` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sourceReference` | Trường `SourceReference` của `AllowanceConsumeInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `consumptionId` | Trường `ConsumptionId` của `AllowanceConsumeInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AllowanceDecision` (ví dụ):
```json
{
  "allowed": false,
  "limit": null,
  "used": 1,
  "remaining": null,
  "periodEnd": null,
  "code": null,
  "duplicate": false,
  "consumptionId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `allowed` | Trường `Allowed` của `AllowanceDecision` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `limit` | Trường `Limit` của `AllowanceDecision` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `used` | Trường `Used` của `AllowanceDecision` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `remaining` | Trường `Remaining` của `AllowanceDecision` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `periodEnd` | Trường `PeriodEnd` của `AllowanceDecision` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `code` | Mã | `string` | Cho phép null | Xem Validation | `null` |
| `duplicate` | Trường `Duplicate` của `AllowanceDecision` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `consumptionId` | Trường `ConsumptionId` của `AllowanceDecision` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BENEFIT_RELEASE_QUANTITY_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BENEFIT_RELEASE_QUANTITY_MISMATCH",
  "code": "BENEFIT_RELEASE_QUANTITY_MISMATCH",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InternalMembershipAllowancesController-Release-7f2f83ca9679-activity.svg)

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
    N3["InternalMembershipAllowancesController.Release"]
    N2 --> N3
    N4["AllowanceReleaseCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipAllowanceActions.AllowanceReleaseAsync"]
    N5 --> N6
    N7["CompanyStore.SerializedAsync"]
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

![Sequence Diagram](diagrams/InternalMembershipAllowancesController-Release-7f2f83ca9679-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalMembershipAllowancesController | `Release` |
| AllowanceReleaseCommandHandler | `Handle` |
| MembershipAllowanceActions | `AllowanceReleaseAsync` |
| CompanyStore | `SerializedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalMembershipAllowancesController
    participant P2 as AllowanceReleaseCommandHandler
    participant P3 as MembershipAllowanceActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Release
    P1->>P2: Handle
    P2->>P3: AllowanceReleaseAsync
    P3->>P4: SerializedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/internal/membership-allowances/existing-concurrent

Action: `Existing`.

### Overview

Thực hiện thao tác `Existing` của `InternalMembershipAllowancesController`. Luồng được xử lý bởi `AllowanceRegisterExistingConcurrentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/membership-allowances/existing-concurrent` |
| URL service (Compose Development) | `http://localhost:5301/api/internal/membership-allowances/existing-concurrent` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `MembershipBenefits` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/internal/membership-allowances/existing-concurrent HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `AllowanceBaselineInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "benefitCode": "EXAMPLE",
  "sourceService": "Ví dụ",
  "sourceReferences": [
    "Ví dụ"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `benefitCode` | Trường `BenefitCode` của `AllowanceBaselineInput` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `sourceService` | Trường `SourceService` của `AllowanceBaselineInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sourceReferences` | Trường `SourceReferences` của `AllowanceBaselineInput` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |

### Response sample

Schema `integer` (ví dụ):
```json
1
```

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_BENEFIT_REQUEST",
  "code": "INVALID_BENEFIT_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/InternalMembershipAllowancesController-Existing-9f9ba370db53-activity.svg)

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
    N3["InternalMembershipAllowancesController.Existing"]
    N2 --> N3
    N4["AllowanceRegisterExistingConcurrentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipAllowanceActions.ActiveAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/InternalMembershipAllowancesController-Existing-9f9ba370db53-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| InternalMembershipAllowancesController | `Existing` |
| AllowanceRegisterExistingConcurrentCommandHandler | `Handle` |
| MembershipAllowanceActions | `ActiveAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as InternalMembershipAllowancesController
    participant P2 as AllowanceRegisterExistingConcurrentCommandHandler
    participant P3 as MembershipAllowanceActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Existing
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
