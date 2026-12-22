# AdminTenantOperationsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `AdminTenantOperationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/admin/tenants/{tenantId}/suspend` | `Suspend` | [Chi tiết](#1-post-apiadmintenantstenantidsuspend) |
| 2 | `POST` | `/api/admin/tenants/{tenantId}/restore` | `Restore` | [Chi tiết](#2-post-apiadmintenantstenantidrestore) |
| 3 | `POST` | `/api/admin/tenants/{tenantId}/reactivate` | `Reactivate` | [Chi tiết](#3-post-apiadmintenantstenantidreactivate) |
| 4 | `POST` | `/api/admin/tenants/{tenantId}/close` | `Close` | [Chi tiết](#4-post-apiadmintenantstenantidclose) |
| 5 | `GET` | `/api/admin/tenants/{tenantId}/lifecycle` | `Lifecycle` | [Chi tiết](#5-các-api-vòng-đời-bổ-sung) |
| 6 | `POST` | `/api/admin/tenants/{tenantId}/cancel-setup` | `CancelSetup` | [Chi tiết](#5-các-api-vòng-đời-bổ-sung) |
| 7 | `POST` | `/api/admin/tenants/{tenantId}/hold` | `Hold` | [Chi tiết](#5-các-api-vòng-đời-bổ-sung) |
| 8 | `POST` | `/api/admin/tenants/{tenantId}/resend-access` | `ResendAccess` | [Chi tiết](#5-các-api-vòng-đời-bổ-sung) |
| 9 | `POST` | `/api/admin/tenants/{tenantId}/unapplied-payments/{eventId}/apply` | `ApplyPayment` | [Chi tiết](#5-các-api-vòng-đời-bổ-sung) |
| 10 | `POST` | `/api/admin/tenants/{tenantId}/unapplied-payments/{eventId}/settle` | `SettlePayment` | [Chi tiết](#5-các-api-vòng-đời-bổ-sung) |

Luồng tổng thể và sơ đồ: [Vòng đời hiệp hội](../../VONG-DOI-HIEP-HOI.md).

## Quy tắc chung

- Mọi lệnh đổi trạng thái nhận body `{version, reason}`: `version` lấy từ chi tiết hoặc `GET lifecycle`; `reason` bắt buộc, tối đa 500 ký tự. Dữ liệu đã đổi trả 409 `CONCURRENCY_CONFLICT`.
- `close` chỉ chạy từ `SUSPENDED` (hoặc `CLOSING` của luồng cũ). Còn việc chưa xử lý trả 409 `TENANT_CLOSING_BLOCKED`; không hỏi được Community hoặc Billing trả 503.
- `reactivate` đưa `CLOSED` về `SUSPENDED`, không về `ACTIVE`; SA dùng `restore` ở bước riêng. Hiệp hội đã hủy khởi tạo không mở lại được. Tài khoản quản trị phải đăng nhập được (`ADMIN_ACCOUNT_NOT_ELIGIBLE`, `ADMIN_ACCOUNT_MISSING`).
- `restore` cần quản trị viên đang có quyền (`ADMIN_ACCESS_NOT_GRANTED`).

## 1. POST /api/admin/tenants/{tenantId}/suspend

Action: `Suspend`.

### Overview

Thực hiện thao tác `Suspend` của `AdminTenantOperationsController`. Luồng được xử lý bởi `ChangeTenantSuspensionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/suspend` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/suspend` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/suspend` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants/11111111-1111-4111-8111-111111111111/suspend HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/suspend` |

Body `request` — `TenantSuspensionRequest`:
```json
{
  "version": null,
  "reason": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantSuspensionRequest` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |
| `reason` | Trường `Reason` của `TenantSuspensionRequest` | `string` | Bắt buộc | Bắt buộc; Tối đa 500 ký tự/phần tử | `"Ví dụ"` |

### Response sample

Schema `TenantLifecycleResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "wasAlreadyApplied": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `activatedAt` | Trường `ActivatedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `TenantLifecycleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `wasAlreadyApplied` | Trường `WasAlreadyApplied` của `TenantLifecycleResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Reason contains invalid characters. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | The authenticated principal has no valid account ID. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Tenant was updated. Reload before trying again. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/suspend",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantOperationsController-Suspend-792f55335c68-activity.svg)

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
    N3["AdminTenantOperationsController.Suspend"]
    N2 --> N3
    N4["ChangeTenantSuspensionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationsStore.InLockAsync"]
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

![Sequence Diagram](diagrams/AdminTenantOperationsController-Suspend-792f55335c68-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantOperationsController | `Suspend` |
| ChangeTenantSuspensionCommandHandler | `Handle` |
| TenantOperationsStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantOperationsController
    participant P2 as ChangeTenantSuspensionCommandHandler
    participant P3 as TenantOperationsStore
    participant P4 as PostgreSQL
    P0->>P1: POST Suspend
    P1->>P2: Handle
    P2->>P3: InLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/admin/tenants/{tenantId}/restore

Action: `Restore`.

### Overview

Thực hiện thao tác `Restore` của `AdminTenantOperationsController`. Luồng được xử lý bởi `ChangeTenantSuspensionCommand`.

Khôi phục hiệp hội thu hồi quyền tự khôi phục của hồ sơ pháp lý, và yêu cầu xác minh lại đang quá hạn được cấp hạn mới 14 ngày để hiệp hội không bị tạm ngưng lại ngay ở lượt quét kế tiếp.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/restore` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/restore` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/restore` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants/11111111-1111-4111-8111-111111111111/restore HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/restore` |

Body `request` — `TenantSuspensionRequest`:
```json
{
  "version": null,
  "reason": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `TenantSuspensionRequest` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |
| `reason` | Trường `Reason` của `TenantSuspensionRequest` | `string` | Bắt buộc | Bắt buộc; Tối đa 500 ký tự/phần tử | `"Ví dụ"` |

### Response sample

Schema `TenantLifecycleResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "wasAlreadyApplied": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `activatedAt` | Trường `ActivatedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `TenantLifecycleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `wasAlreadyApplied` | Trường `WasAlreadyApplied` của `TenantLifecycleResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Reason contains invalid characters. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | The authenticated principal has no valid account ID. |
| 404 | `NotFoundException` | Tenant was not found. |
| 409 | `ConflictException` | Tenant was updated. Reload before trying again. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/restore",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantOperationsController-Restore-61119e1b598e-activity.svg)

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
    N3["AdminTenantOperationsController.Restore"]
    N2 --> N3
    N4["ChangeTenantSuspensionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationsStore.InLockAsync"]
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

![Sequence Diagram](diagrams/AdminTenantOperationsController-Restore-61119e1b598e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantOperationsController | `Restore` |
| ChangeTenantSuspensionCommandHandler | `Handle` |
| TenantOperationsStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantOperationsController
    participant P2 as ChangeTenantSuspensionCommandHandler
    participant P3 as TenantOperationsStore
    participant P4 as PostgreSQL
    P0->>P1: POST Restore
    P1->>P2: Handle
    P2->>P3: InLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/admin/tenants/{tenantId}/reactivate

Action: `Reactivate`.

### Overview

Thực hiện thao tác `Reactivate` của `AdminTenantOperationsController`. Luồng được xử lý bởi `ReactivateTenantCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/reactivate` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/reactivate` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/reactivate` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants/11111111-1111-4111-8111-111111111111/reactivate HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/reactivate` |

Body `request` — `TenantSuspensionRequest`:
```json
{
  "version": 7,
  "reason": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Phiên bản hiệp hội đang xem | `integer (int64)` | Bắt buộc | Từ 0 | `7` |
| `reason` | Lý do, lưu vào lịch sử trạng thái | `string` | Bắt buộc | Tối đa 500 ký tự | `"Ví dụ"` |

### Response sample

Schema `TenantLifecycleResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "SUSPENDED",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "wasAlreadyApplied": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `activatedAt` | Trường `ActivatedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `TenantLifecycleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `wasAlreadyApplied` | Trường `WasAlreadyApplied` của `TenantLifecycleResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | The authenticated principal has no valid account ID. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/reactivate",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantOperationsController-Reactivate-55ecc689cea0-activity.svg)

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
    N3["AdminTenantOperationsController.Reactivate"]
    N2 --> N3
    N4["ReactivateTenantCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationsContext.ChangeLifecycleAsync"]
    N5 --> N6
    N7["TenantOperationsStore.InLockAsync"]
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

![Sequence Diagram](diagrams/AdminTenantOperationsController-Reactivate-55ecc689cea0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantOperationsController | `Reactivate` |
| ReactivateTenantCommandHandler | `Handle` |
| TenantOperationsContext | `ChangeLifecycleAsync` |
| TenantOperationsStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantOperationsController
    participant P2 as ReactivateTenantCommandHandler
    participant P3 as TenantOperationsContext
    participant P4 as TenantOperationsStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reactivate
    P1->>P2: Handle
    P2->>P3: ChangeLifecycleAsync
    P3->>P4: InLockAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/admin/tenants/{tenantId}/close

Action: `Close`.

### Overview

Thực hiện thao tác `Close` của `AdminTenantOperationsController`. Luồng được xử lý bởi `CloseTenantCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/tenants/{tenantId:guid}/close` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/tenants/{tenantId}/close` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/tenants/{tenantId}/close` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/tenants/11111111-1111-4111-8111-111111111111/close HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/tenants/{tenantId:guid}/close` |

Body `request` — `TenantSuspensionRequest`:
```json
{
  "version": 7,
  "reason": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Phiên bản hiệp hội đang xem | `integer (int64)` | Bắt buộc | Từ 0 | `7` |
| `reason` | Lý do, lưu vào lịch sử trạng thái | `string` | Bắt buộc | Tối đa 500 ký tự | `"Ví dụ"` |

### Response sample

Schema `TenantLifecycleResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "CLOSED",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-11-22T09:00:00+07:00",
  "version": 1,
  "wasAlreadyApplied": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `activatedAt` | Trường `ActivatedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `TenantLifecycleResponse` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `TenantLifecycleResponse` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `wasAlreadyApplied` | Trường `WasAlreadyApplied` của `TenantLifecycleResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | The authenticated principal has no valid account ID. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/tenants/{tenantId}/close",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminTenantOperationsController-Close-61a70a09d73c-activity.svg)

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
    N3["AdminTenantOperationsController.Close"]
    N2 --> N3
    N4["CloseTenantCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationsContext.ChangeLifecycleAsync"]
    N5 --> N6
    N7["TenantOperationsStore.InLockAsync"]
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

![Sequence Diagram](diagrams/AdminTenantOperationsController-Close-61a70a09d73c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminTenantOperationsController | `Close` |
| CloseTenantCommandHandler | `Handle` |
| TenantOperationsContext | `ChangeLifecycleAsync` |
| TenantOperationsStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminTenantOperationsController
    participant P2 as CloseTenantCommandHandler
    participant P3 as TenantOperationsContext
    participant P4 as TenantOperationsStore
    participant P5 as PostgreSQL
    P0->>P1: POST Close
    P1->>P2: Handle
    P2->>P3: ChangeLifecycleAsync
    P3->>P4: InLockAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. Các API vòng đời bổ sung

Cùng policy `SuperAdminOnly`, cùng tiền tố `/platform-tenant/api/admin/tenants/{tenantId}` khi đi qua Gateway.

| API | Body | Trả về | Dùng khi |
| --- | --- | --- | --- |
| `GET lifecycle` | Không | `TenantLifecycleView` | Mở trang vòng đời: việc cản trở đóng, cảnh báo, khoản tiền chưa ghi vào gói |
| `POST cancel-setup` | `{version, reason}` | `TenantLifecycleResponse` | Hủy khởi tạo khi còn `PENDING`. Hủy luôn yêu cầu mua gói chưa trả tiền và hồ sơ đang mở, giải phóng tài khoản AA |
| `POST hold` | `{version, reason}` | `TenantLifecycleResponse` | Đổi đình chỉ do hồ sơ pháp lý thành đình chỉ thủ công, để duyệt hồ sơ không tự khôi phục |
| `POST resend-access` | `{version, reason}` | `TenantLifecycleResponse` | Quản trị viên chưa có quyền sau khi kích hoạt hoặc mở lại |
| `POST unapplied-payments/{eventId}/apply` | Không | `UnappliedPayment[]` còn lại | Ghi khoản đã nhận vào kỳ gói; hiệp hội không được đang đóng |
| `POST unapplied-payments/{eventId}/settle` | `{note}` 5–500 ký tự | `UnappliedPayment[]` còn lại | Đánh dấu khoản tiền đã được xử lý bên ngoài |

`TenantLifecycleView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "SUSPENDED",
  "version": 7,
  "suspendedByDossier": false,
  "suspendedAt": "2026-11-22T09:00:00+07:00",
  "setupCancelled": false,
  "administrator": { "accountId": "11111111-1111-4111-8111-111111111111", "exists": true, "canSignIn": true, "granted": true },
  "blockers": [{ "code": "PENDING_INVOICES", "count": 2, "message": "2 hóa đơn còn chờ thanh toán; hóa đơn của hội viên tự hủy khi quá hạn." }],
  "warnings": [{ "code": "ACTIVE_MEMBERS", "count": 12, "message": "12 doanh nghiệp hội viên đang hoạt động." }],
  "unappliedPayments": [],
  "unavailable": []
}
```

- `blockers`: `RUNNING_EVENTS`, `AWAITING_OUTCOME_EVENTS`, `UNSETTLED_PAID_EVENTS`, `UNRECORDED_REFUNDS`, `PENDING_INVOICES`, `UNRECONCILED_PAYMENTS`, `UNPAID_SUBSCRIPTION`, `UNAPPLIED_SUBSCRIPTION_PAYMENTS`.
- `warnings`: `ACTIVE_MEMBERS`, `OPEN_VOTES`, `UPCOMING_EVENTS`, `REMAINING_SUBSCRIPTION`, `OPEN_DOSSIER`. Cảnh báo không chặn thao tác.
- `unavailable`: service không trả lời (`IAM`, `COMMUNITY`, `BILLING`, `COMPANY`); phần dữ liệu của service đó thiếu trong kết quả.

| Status code | Code | Description |
| --- | --- | --- |
| 409 | `TENANT_SETUP_NOT_PENDING` | Hủy khởi tạo khi hiệp hội không còn `PENDING` |
| 409 | `SUBSCRIPTION_INVOICE_NOT_CANCELLABLE` | Hủy khởi tạo khi hóa đơn đã thu tiền hoặc chưa đóng được giao dịch |
| 409 | `SUSPENSION_ALREADY_MANUAL` | Gọi `hold` khi đã đình chỉ thủ công |
| 409 | `ADMIN_ACCESS_ALREADY_GRANTED` | Gửi lại quyền khi quản trị viên đã có quyền |
| 409 | `TENANT_CLOSED` | Ghi khoản tiền vào gói khi hiệp hội đang đóng |
| 400 | `SETTLEMENT_NOTE_INVALID` | Ghi chú xử lý không đủ 5–500 ký tự |
