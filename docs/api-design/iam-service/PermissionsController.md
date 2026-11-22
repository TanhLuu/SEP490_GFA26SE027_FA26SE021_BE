# PermissionsController

IAM — tài khoản và phân quyền.
Nhóm API `PermissionsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/permissions` | `List` | [Chi tiết](#1-get-apipermissions) |

## 1. GET /api/permissions

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `PermissionsController`. Luồng được xử lý bởi `ListPermissionsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/permissions` |
| URL service (Compose Development) | `http://localhost:5101/api/permissions` |
| URL Gateway | `http://localhost:5001/iam/api/permissions` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/permissions?scopeType=PLATFORM&scopeId=11111111-1111-4111-8111-111111111111 HTTP/1.1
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

Schema `array<PermissionView>` (ví dụ):
```json
[
  {
    "code": "EXAMPLE",
    "name": "Ví dụ",
    "description": null,
    "serviceName": "Ví dụ",
    "isCustomAssignable": false,
    "allowedScopes": [
      "PLATFORM"
    ],
    "status": "ACTIVE"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `[].serviceName` | Trường `ServiceName` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].isCustomAssignable` | Trường `IsCustomAssignable` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].allowedScopes` | Trường `AllowedScopes` của `IReadOnlyList` | `array<enum (string)>` | Không nullable theo kiểu | Xem Validation | `["PLATFORM"]` |
| `[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_ASSIGNMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 404 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PermissionsController-List-379ee3f187a7-activity.svg)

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
    N3["PermissionsController.List"]
    N2 --> N3
    N4["ListPermissionsQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/PermissionsController-List-379ee3f187a7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PermissionsController | `List` |
| ListPermissionsQueryHandler | `Handle` |
| RoleActions | `RequireAsync` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PermissionsController
    participant P2 as ListPermissionsQueryHandler
    participant P3 as RoleActions
    participant P4 as ScopedAuthorizationService
    participant P5 as AuthorizationStore
    participant P6 as PostgreSQL
    P0->>P1: GET List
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
