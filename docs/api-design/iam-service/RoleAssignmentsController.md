# RoleAssignmentsController

IAM — tài khoản và phân quyền.
Nhóm API `RoleAssignmentsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/role-assignments/{id}/revoke` | `Revoke` | [Chi tiết](#1-post-apirole-assignmentsidrevoke) |

## 1. POST /api/role-assignments/{id}/revoke

Action: `Revoke`.

### Overview

Thực hiện thao tác `Revoke` của `RoleAssignmentsController`. Luồng được xử lý bởi `RevokeRoleAssignmentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/role-assignments/{id:guid}/revoke` |
| URL service (Compose Development) | `http://localhost:5101/api/role-assignments/{id}/revoke` |
| URL Gateway | `http://localhost:5001/iam/api/role-assignments/{id}/revoke` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/role-assignments/11111111-1111-4111-8111-111111111111/revoke HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/role-assignments/{id:guid}/revoke` |

Body `request` — `RevokeRoleRequest`:
```json
{
  "reason": null,
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `RevokeRoleRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `RevokeRoleRequest` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AssignmentView` (ví dụ):
```json
{
  "assignmentId": "11111111-1111-4111-8111-111111111111",
  "accountId": "11111111-1111-4111-8111-111111111111",
  "roleId": "11111111-1111-4111-8111-111111111111",
  "targetScopeType": "PLATFORM",
  "targetScopeId": null,
  "status": "ACTIVE",
  "effectiveFrom": "2026-11-22T09:00:00+07:00",
  "expiresAt": null,
  "revokedAt": null,
  "revokedByAccountId": null,
  "revokeReason": null,
  "grantSourceType": "Ví dụ",
  "version": 1,
  "accountName": null,
  "roleName": null,
  "revokedByAccountName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `assignmentId` | Trường `AssignmentId` của `AssignmentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `roleId` | Trường `RoleId` của `AssignmentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `targetScopeType` | Trường `TargetScopeType` của `AssignmentView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `targetScopeId` | Trường `TargetScopeId` của `AssignmentView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `effectiveFrom` | Trường `EffectiveFrom` của `AssignmentView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `expiresAt` | Trường `ExpiresAt` của `AssignmentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `revokedAt` | Trường `RevokedAt` của `AssignmentView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `revokedByAccountId` | Trường `RevokedByAccountId` của `AssignmentView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `revokeReason` | Trường `RevokeReason` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |
| `grantSourceType` | Trường `GrantSourceType` của `AssignmentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `version` | Trường `Version` của `AssignmentView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `accountName` | Trường `AccountName` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |
| `roleName` | Trường `RoleName` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |
| `revokedByAccountName` | Trường `RevokedByAccountName` của `AssignmentView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REVOKE_REASON` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_IMMUTABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RESOURCE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_ASSIGNMENT_SCOPE",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/RoleAssignmentsController-Revoke-9651ca917112-activity.svg)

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
    N3["RoleAssignmentsController.Revoke"]
    N2 --> N3
    N4["RevokeRoleAssignmentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RoleActions.RequireAsync"]
    N5 --> N6
    N7["ScopedAuthorizationService.EvaluateAsync"]
    N6 --> N7
    N8["AuthorizationStore.SubjectAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 200"]
    N9 --> N10
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N10 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/RoleAssignmentsController-Revoke-9651ca917112-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| RoleAssignmentsController | `Revoke` |
| RevokeRoleAssignmentCommandHandler | `Handle` |
| RoleActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as RoleAssignmentsController
    participant P2 as RevokeRoleAssignmentCommandHandler
    participant P3 as RoleActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: POST Revoke
    P1->>P2: Handle
    P2->>P3: RequireAsync
    P3->>P4: EvaluateAsync
    P4->>P5: SubjectAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
