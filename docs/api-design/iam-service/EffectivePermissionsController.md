# EffectivePermissionsController

IAM — tài khoản và phân quyền.
Nhóm API `EffectivePermissionsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/accounts/me/permissions` | `Get` | [Chi tiết](#1-get-apiaccountsmepermissions) |

## 1. GET /api/accounts/me/permissions

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `EffectivePermissionsController`. Luồng được xử lý bởi `GetEffectivePermissionsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/accounts/me/permissions` |
| URL service (Compose Development) | `http://localhost:5101/api/accounts/me/permissions` |
| URL Gateway | `http://localhost:5001/iam/api/accounts/me/permissions` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/accounts/me/permissions?scopeType=PLATFORM&scopeId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `scopeType` | query | `enum (string)` | Default: Không khai báo | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` |
| `scopeId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EffectivePermissions` (ví dụ):
```json
{
  "scopeType": "PLATFORM",
  "scopeId": null,
  "roles": [
    {
      "code": "EXAMPLE",
      "type": "Ví dụ"
    }
  ],
  "permissions": [
    "Ví dụ"
  ],
  "mfaVerified": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `scopeType` | Trường `ScopeType` của `EffectivePermissions` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PLATFORM`, `TENANT`, `COMPANY` | `"PLATFORM"` |
| `scopeId` | Trường `ScopeId` của `EffectivePermissions` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `roles` | Trường `Roles` của `EffectivePermissions` | `array<EffectiveRole>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","type":"Ví dụ"}]` |
| `roles[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `roles[].type` | Trường `Type` của `EffectivePermissions` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `permissions` | Trường `Permissions` của `EffectivePermissions` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `mfaVerified` | Trường `MfaVerified` của `EffectivePermissions` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |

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

![Activity Diagram](diagrams/EffectivePermissionsController-Get-b3df4e9e0674-activity.svg)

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
    N3["EffectivePermissionsController.Get"]
    N2 --> N3
    N4["GetEffectivePermissionsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ScopedAuthorizationService.EvaluateAsync"]
    N5 --> N6
    N7["AuthorizationStore.SubjectAsync"]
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

![Sequence Diagram](diagrams/EffectivePermissionsController-Get-b3df4e9e0674-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EffectivePermissionsController | `Get` |
| GetEffectivePermissionsQueryHandler | `Handle` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EffectivePermissionsController
    participant P2 as GetEffectivePermissionsQueryHandler
    participant P3 as ScopedAuthorizationService
    participant P4 as AuthorizationStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: EvaluateAsync
    P3->>P4: SubjectAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
