# BusinessCardQrController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `BusinessCardQrController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/b2b/business-cards/resolve` | `Resolve` | [Chi tiết](#1-post-apib2bbusiness-cardsresolve) |

## 1. POST /api/b2b/business-cards/resolve

Action: `Resolve`.

### Overview

Thực hiện thao tác `Resolve` của `BusinessCardQrController`. Luồng được xử lý bởi `ResolveBusinessCardQrQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/b2b/business-cards/resolve` |
| URL service (Compose Development) | `http://localhost:5501/api/b2b/business-cards/resolve` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/b2b/business-cards/resolve` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
POST /api/b2b/business-cards/resolve HTTP/1.1
Host: localhost:5501
Accept: application/json
Content-Type: application/json
```

Body `input` — `ResolveBusinessCardInput`:
```json
{
  "qrData": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `qrData` | Trường `QrData` của `ResolveBusinessCardInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Response sample

Schema `BusinessCardDetails` (ví dụ):
```json
{
  "companyId": "11111111-1111-4111-8111-111111111111",
  "companyDisplayName": "Ví dụ",
  "representativeName": null,
  "legalName": null,
  "taxId": null,
  "description": null,
  "email": null,
  "phone": null,
  "address": null,
  "foundedDate": null,
  "verified": false,
  "industries": [
    {
      "industryId": "11111111-1111-4111-8111-111111111111",
      "name": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyDisplayName` | Trường `CompanyDisplayName` của `BusinessCardDetails` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `representativeName` | Trường `RepresentativeName` của `BusinessCardDetails` | `string` | Cho phép null | Xem Validation | `null` |
| `legalName` | Trường `LegalName` của `BusinessCardDetails` | `string` | Cho phép null | Xem Validation | `null` |
| `taxId` | Trường `TaxId` của `BusinessCardDetails` | `string` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `phone` | Trường `Phone` của `BusinessCardDetails` | `string` | Cho phép null | Xem Validation | `null` |
| `address` | Trường `Address` của `BusinessCardDetails` | `string` | Cho phép null | Xem Validation | `null` |
| `foundedDate` | Trường `FoundedDate` của `BusinessCardDetails` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `verified` | Trường `Verified` của `BusinessCardDetails` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `industries` | Trường `Industries` của `BusinessCardDetails` | `array<BusinessCardIndustry>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","name":"Ví dụ"}]` |
| `industries[].industryId` | Trường `IndustryId` của `BusinessCardDetails` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `industries[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `B2B_PACKAGE_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ELIGIBLE_TARGET_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `BUSINESS_CARD_QR_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_CARD_QR_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_CARD_QR_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `INTEGRATION_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `PROJECTION_CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROJECTION_CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROJECTION_EVENT_ID_COLLISION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `COMPANY_INVALID_SNAPSHOT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `COMPANY_INVALID_SNAPSHOT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_AUTHORITY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 401,
  "title": "UNAUTHENTICATED",
  "code": "UNAUTHENTICATED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/BusinessCardQrController-Resolve-bd9621bc7793-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["BusinessCardQrController.Resolve"]
    N1 --> N2
    N3["ResolveBusinessCardQrQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["BusinessCardResolver.ResolveAsync"]
    N4 --> N5
    N6["B2BPackageAccess.RequireCompanyAsync"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessCardQrController-Resolve-bd9621bc7793-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessCardQrController | `Resolve` |
| ResolveBusinessCardQrQueryHandler | `Handle` |
| BusinessCardResolver | `ResolveAsync` |
| B2BPackageAccess | `RequireCompanyAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessCardQrController
    participant P2 as ResolveBusinessCardQrQueryHandler
    participant P3 as BusinessCardResolver
    participant P4 as B2BPackageAccess
    P0->>P1: POST Resolve
    P1->>P2: Handle
    P2->>P3: ResolveAsync
    P3->>P4: RequireCompanyAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
