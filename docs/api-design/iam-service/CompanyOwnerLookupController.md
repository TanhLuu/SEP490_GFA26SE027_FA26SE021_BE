# CompanyOwnerLookupController

IAM — tài khoản và phân quyền.
Nhóm API `CompanyOwnerLookupController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/internal/company/owner-lookup` | `Lookup` | [Chi tiết](#1-post-apiinternalcompanyowner-lookup) |

## 1. POST /api/internal/company/owner-lookup

Action: `Lookup`.

### Overview

Thực hiện thao tác `Lookup` của `CompanyOwnerLookupController`. Luồng được xử lý bởi `CompanyOwnerLookupQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/internal/company/owner-lookup` |
| URL service (Compose Development) | `http://localhost:5101/api/internal/company/owner-lookup` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Yêu cầu xác thực; scheme: `CompanyService` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 16384 bytes.

### Request sample

```http
POST /api/internal/company/owner-lookup HTTP/1.1
Host: localhost:5101
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `CompanyOwnerLookupInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "emailSearch": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyIds` | Trường `CompanyIds` của `CompanyOwnerLookupInput` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `emailSearch` | Trường `EmailSearch` của `CompanyOwnerLookupInput` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `array<CompanyOwnerRecipient>` (ví dụ):
```json
[
  {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "accountId": "11111111-1111-4111-8111-111111111111",
    "email": "user@example.com",
    "displayName": "Ví dụ",
    "phone": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].email` | Địa chỉ email | `string` | Không nullable theo kiểu | Xem Validation | `"user@example.com"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].phone` | Trường `Phone` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_OWNER_LOOKUP` | Thông tin yêu cầu không hợp lệ. |
| 403 | `SERVICE_TENANT_SCOPE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "The request could not be completed.",
  "code": "INVALID_OWNER_LOOKUP",
  "traceId": "EXAMPLE_TRACE_ID",
  "correlationId": "EXAMPLE_CORRELATION_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/CompanyOwnerLookupController-Lookup-29c57846ea09-activity.svg)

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
    N3["CompanyOwnerLookupController.Lookup"]
    N2 --> N3
    N4["CompanyOwnerLookupQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyOwnerLookup.LookupAsync"]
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

![Sequence Diagram](diagrams/CompanyOwnerLookupController-Lookup-29c57846ea09-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| CompanyOwnerLookupController | `Lookup` |
| CompanyOwnerLookupQueryHandler | `Handle` |
| CompanyOwnerLookup | `LookupAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as CompanyOwnerLookupController
    participant P2 as CompanyOwnerLookupQueryHandler
    participant P3 as CompanyOwnerLookup
    participant P4 as PostgreSQL
    P0->>P1: POST Lookup
    P1->>P2: Handle
    P2->>P3: LookupAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
