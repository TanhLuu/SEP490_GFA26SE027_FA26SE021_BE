# PublicLandingController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `PublicLandingController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/public/tenants/{tenantId}/landing` | `Get` | [Chi tiết](#1-get-apipublictenantstenantidlanding) |

## 1. GET /api/public/tenants/{tenantId}/landing

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `PublicLandingController`. Luồng được xử lý bởi `GetPublicLandingQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/public/tenants/{tenantId:guid}/landing` |
| URL service (Compose Development) | `http://localhost:5301/api/public/tenants/{tenantId}/landing` |
| URL Gateway | `http://localhost:5001/company-membership/api/public/tenants/{tenantId}/landing` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/public/tenants/11111111-1111-4111-8111-111111111111/landing?featuredLimit=0 HTTP/1.1
Host: localhost:5301
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/public/tenants/{tenantId:guid}/landing` |
| `featuredLimit` | query | `integer` | Default: `0` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PublicLandingView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "packages": [
    {
      "packageId": "11111111-1111-4111-8111-111111111111",
      "name": "Ví dụ",
      "description": null,
      "price": null,
      "billingCycle": null,
      "limits": [
        {
          "fieldName": "Ví dụ",
          "name": "Ví dụ",
          "unit": "Ví dụ",
          "limit": null,
          "periodLabel": "Ví dụ"
        }
      ],
      "promotion": {
        "promotionId": "11111111-1111-4111-8111-111111111111",
        "name": "Ví dụ",
        "discountType": "PERCENT",
        "discountValue": 1,
        "maxDiscountAmount": null,
        "endsAt": "2026-11-22T09:00:00+07:00",
        "remainingRedemptions": null,
        "newPurchaseDiscount": null,
        "renewalDiscount": null
      }
    }
  ],
  "activeMemberCount": 1,
  "featuredMembers": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "displayName": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packages` | Trường `Packages` của `PublicLandingView` | `array<PublicPackage>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `packages[].packageId` | Trường `PackageId` của `PublicLandingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packages[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `packages[].price` | Trường `Price` của `PublicLandingView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `packages[].billingCycle` | Trường `BillingCycle` của `PublicLandingView` | `string` | Cho phép null | Xem Validation | `null` |
| `packages[].limits` | Trường `Limits` của `PublicLandingView` | `array<PublicPackageLimit>` | Không nullable theo kiểu | Xem Validation | `[{"fieldName":"Ví dụ","name":"Ví dụ","unit":"Ví dụ","limit":null,"periodLabel":"Ví dụ"}]` |
| `packages[].limits[].fieldName` | Trường `FieldName` của `PublicLandingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].limits[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].limits[].unit` | Trường `Unit` của `PublicLandingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].limits[].limit` | Trường `Limit` của `PublicLandingView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packages[].limits[].periodLabel` | Trường `PeriodLabel` của `PublicLandingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].promotion` | Trường `Promotion` của `PublicLandingView` | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `packages[].promotion.promotionId` | Trường `PromotionId` của `PublicLandingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packages[].promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packages[].promotion.discountType` | Trường `DiscountType` của `PublicLandingView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `packages[].promotion.discountValue` | Trường `DiscountValue` của `PublicLandingView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `packages[].promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `PublicLandingView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `packages[].promotion.endsAt` | Trường `EndsAt` của `PublicLandingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `packages[].promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `PublicLandingView` | `integer` | Cho phép null | Xem Validation | `null` |
| `packages[].promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `PublicLandingView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `packages[].promotion.renewalDiscount` | Trường `RenewalDiscount` của `PublicLandingView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `activeMemberCount` | Trường `ActiveMemberCount` của `PublicLandingView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `featuredMembers` | Trường `FeaturedMembers` của `PublicLandingView` | `array<PublicMember>` | Không nullable theo kiểu | Xem Validation | `[{"companyId":"11111111-1111-4111-8111-111111111111","displayName":"Ví dụ"}]` |
| `featuredMembers[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `featuredMembers[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |

### Activity Diagram

![Activity Diagram](diagrams/PublicLandingController-Get-aa5b50717ff5-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PublicLandingController.Get"]
    N1 --> N2
    N3["GetPublicLandingQueryHandler.ReadAsync"]
    N2 --> N3
    N4["MembershipPromotionActions.CountAsync"]
    N3 --> N4
    N5["CompanyStore.CountAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PublicLandingController-Get-aa5b50717ff5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PublicLandingController | `Get` |
| GetPublicLandingQueryHandler | `ReadAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PublicLandingController
    participant P2 as GetPublicLandingQueryHandler
    participant P3 as MembershipPromotionActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: ReadAsync
    P2->>P3: CountAsync
    P3->>P4: CountAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
