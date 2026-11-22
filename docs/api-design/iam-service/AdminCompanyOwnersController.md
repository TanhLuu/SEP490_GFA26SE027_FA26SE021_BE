# AdminCompanyOwnersController

IAM — tài khoản và phân quyền.
Nhóm API `AdminCompanyOwnersController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/companies/{companyId}/owners` | `List` | [Chi tiết](#1-get-apiadmincompaniescompanyidowners) |

## 1. GET /api/admin/companies/{companyId}/owners

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `AdminCompanyOwnersController`. Luồng được xử lý bởi `ListCompanyOwnersQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/companies/{companyId:guid}/owners` |
| URL service (Compose Development) | `http://localhost:5101/api/admin/companies/{companyId}/owners` |
| URL Gateway | `http://localhost:5001/iam/api/admin/companies/{companyId}/owners` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/companies/11111111-1111-4111-8111-111111111111/owners HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/companies/{companyId:guid}/owners` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<CompanyOwnerContact>` (ví dụ):
```json
[
  {
    "accountId": "11111111-1111-4111-8111-111111111111",
    "displayName": "Ví dụ",
    "email": "user@example.com",
    "phone": null,
    "status": "ACTIVE",
    "statusReason": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `[].phone` | Trường `Phone` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `[].statusReason` | Trường `StatusReason` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IamException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_COMPANY_ID",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminCompanyOwnersController-List-f20b610b5c83-activity.svg)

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
    N3["AdminCompanyOwnersController.List"]
    N2 --> N3
    N4["ListCompanyOwnersQueryHandler.Handle"]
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

![Sequence Diagram](diagrams/AdminCompanyOwnersController-List-f20b610b5c83-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminCompanyOwnersController | `List` |
| ListCompanyOwnersQueryHandler | `Handle` |
| ScopedAuthorizationService | `EvaluateAsync` |
| AuthorizationStore | `SubjectAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminCompanyOwnersController
    participant P2 as ListCompanyOwnersQueryHandler
    participant P3 as ScopedAuthorizationService
    participant P4 as AuthorizationStore
    participant P5 as PostgreSQL
    P0->>P1: GET List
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
