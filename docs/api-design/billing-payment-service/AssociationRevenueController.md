# AssociationRevenueController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `AssociationRevenueController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/billing/association-revenue` | `Get` | [Chi tiết](#1-get-apiadminbillingassociation-revenue) |

## 1. GET /api/admin/billing/association-revenue

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AssociationRevenueController`. Luồng được xử lý bởi `AssociationRevenueQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/billing/association-revenue` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/association-revenue` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/association-revenue` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `REVENUE_REPORT_FORBIDDEN` |
| `INVALID_REVENUE_QUERY` |
| `INVALID_REVENUE_PERIOD` |

### Request sample

```http
GET /api/admin/billing/association-revenue?page=1&pageSize=1 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `fromDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation |
| `toDate` | query | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation |
| `tenantId` | query | `string (GUID)` | Cho phép null | Xem Validation |
| `page` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |
| `pageSize` | query | `integer` | Theo kiểu dữ liệu | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationRevenueReport` (ví dụ):
```json
{
  "fromDate": "2026-11-22",
  "toDate": "2026-11-22",
  "totals": {
    "membershipRevenue": 1,
    "eventRevenue": 1,
    "invoiceCount": 1,
    "totalRevenue": 1
  },
  "associations": {
    "items": [
      {
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "membershipRevenue": 1,
        "eventRevenue": 1,
        "invoiceCount": 1,
        "lastPaidAt": null,
        "totalRevenue": 1
      }
    ],
    "pageNumber": 1,
    "pageSize": 1,
    "total": 1
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `fromDate` | Trường `FromDate` của `AssociationRevenueReport` | `string (yyyy-MM-dd)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22"` |
| `toDate` | Trường `ToDate` của `AssociationRevenueReport` | `string (yyyy-MM-dd)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22"` |
| `totals` | Trường `Totals` của `AssociationRevenueReport` | `RevenueTotals` | Không nullable theo kiểu | Xem Validation | `{"membershipRevenue":1,"eventRevenue":1,"invoiceCount":1,"totalRevenue":1}` |
| `totals.membershipRevenue` | Trường `MembershipRevenue` của `AssociationRevenueReport` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `totals.eventRevenue` | Trường `EventRevenue` của `AssociationRevenueReport` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `totals.invoiceCount` | Trường `InvoiceCount` của `AssociationRevenueReport` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totals.totalRevenue` | Trường `TotalRevenue` của `AssociationRevenueReport` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations` | Trường `Associations` của `AssociationRevenueReport` | `Page` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `associations.items` | Danh sách kết quả | `array<AssociationRevenueRow>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `associations.items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `associations.items[].membershipRevenue` | Trường `MembershipRevenue` của `AssociationRevenueReport` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations.items[].eventRevenue` | Trường `EventRevenue` của `AssociationRevenueReport` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations.items[].invoiceCount` | Trường `InvoiceCount` của `AssociationRevenueReport` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations.items[].lastPaidAt` | Trường `LastPaidAt` của `AssociationRevenueReport` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `associations.items[].totalRevenue` | Trường `TotalRevenue` của `AssociationRevenueReport` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations.pageNumber` | Trường `PageNumber` của `AssociationRevenueReport` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations.pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `associations.total` | Trường `Total` của `AssociationRevenueReport` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REVENUE_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REVENUE_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REVENUE_QUERY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REVENUE_REPORT_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_REVENUE_PERIOD",
  "code": "INVALID_REVENUE_PERIOD",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AssociationRevenueController-Get-6ad50bd0743c-activity.svg)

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
    N3["AssociationRevenueController.Get"]
    N2 --> N3
    N4["AssociationRevenueQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationRevenueStore.ReadAsync"]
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

![Sequence Diagram](diagrams/AssociationRevenueController-Get-6ad50bd0743c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AssociationRevenueController | `Get` |
| AssociationRevenueQueryHandler | `Handle` |
| AssociationRevenueStore | `ReadAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AssociationRevenueController
    participant P2 as AssociationRevenueQueryHandler
    participant P3 as AssociationRevenueStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ReadAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
