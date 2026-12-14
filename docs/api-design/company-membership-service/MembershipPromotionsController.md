# MembershipPromotionsController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `MembershipPromotionsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/association/tenants/{tenantId}/membership-promotions` | `List` | [Chi tiết](#1-get-apiassociationtenantstenantidmembership-promotions) |
| 2 | `POST` | `/api/association/tenants/{tenantId}/membership-promotions` | `Create` | [Chi tiết](#2-post-apiassociationtenantstenantidmembership-promotions) |
| 3 | `PUT` | `/api/association/tenants/{tenantId}/membership-promotions/{promotionId}` | `Update` | [Chi tiết](#3-put-apiassociationtenantstenantidmembership-promotionspromotionid) |
| 4 | `POST` | `/api/association/tenants/{tenantId}/membership-promotions/{promotionId}/end` | `End` | [Chi tiết](#4-post-apiassociationtenantstenantidmembership-promotionspromotionidend) |
| 5 | `DELETE` | `/api/association/tenants/{tenantId}/membership-promotions/{promotionId}` | `Delete` | [Chi tiết](#5-delete-apiassociationtenantstenantidmembership-promotionspromotionid) |

## 1. GET /api/association/tenants/{tenantId}/membership-promotions

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `MembershipPromotionsController`. Luồng được xử lý bởi `ListPromotionsQuery`.

Trả về một trang khuyến mãi, mới bắt đầu xếp trước. Lọc theo gói, theo trạng thái (`CURRENT`: chưa kết thúc, gồm đang áp dụng, hết lượt và sắp diễn ra; `ENDED`: đã hết hạn hoặc kết thúc sớm; bỏ trống: tất cả) và tìm theo tên. Lượt dùng chỉ được đếm cho các khuyến mãi của trang trả về.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-promotions` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-promotions` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-promotions` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-promotions?status=CURRENT&page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions` |
| `packageId` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `status` | query | `string` | Default: `null` (tất cả) | `CURRENT` hoặc `ENDED` |
| `search` | query | `string` | Default: `null` | Tối đa 200 ký tự; tìm trong tên, không phân biệt hoa thường |
| `page` | query | `integer` | Default: `1` | 1–100000 |
| `pageSize` | query | `integer` | Default: `20` | 1–100 |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPage<PromotionView>` (ví dụ):
```json
{
  "items": [
    {
      "promotion": {
        "promotionId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "packageId": "11111111-1111-4111-8111-111111111111",
        "name": "Ví dụ",
        "discountType": "PERCENT",
        "discountValue": 1,
        "maxDiscountAmount": null,
        "appliesToNewPurchase": false,
        "appliesToRenewal": false,
        "startsAt": "2026-11-22T09:00:00+07:00",
        "endsAt": "2026-11-22T09:00:00+07:00",
        "redemptionLimit": null,
        "endedAt": null,
        "createdByAccountId": "11111111-1111-4111-8111-111111111111",
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00"
      },
      "state": "RUNNING",
      "redemptions": 1
    }
  ],
  "page": 1,
  "pageSize": 20,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items[].promotion` | Trường `Promotion` của `PromotionView` | `MembershipPackagePromotion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].promotion.promotionId` | Trường `PromotionId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].promotion.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].promotion.packageId` | Trường `PackageId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].promotion.discountType` | Trường `DiscountType` của `PromotionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `items[].promotion.discountValue` | Trường `DiscountValue` của `PromotionView`. Percent off (PERCENT) or money off (AMOUNT). | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `PromotionView`. Optional ceiling of a PERCENT discount. | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].promotion.appliesToNewPurchase` | Trường `AppliesToNewPurchase` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].promotion.appliesToRenewal` | Trường `AppliesToRenewal` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].promotion.startsAt` | Trường `StartsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].promotion.endsAt` | Trường `EndsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].promotion.redemptionLimit` | Trường `RedemptionLimit` của `PromotionView`. How many purchases may use it; null means no limit. | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].promotion.endedAt` | Trường `EndedAt` của `PromotionView`. Set when the association stops it before EndsAt. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].promotion.createdByAccountId` | Trường `CreatedByAccountId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].promotion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].promotion.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].state` | Trạng thái tính tại thời điểm đọc | `string` | Không nullable theo kiểu | `SCHEDULED`, `RUNNING`, `FULL`, `ENDED` | `"RUNNING"` |
| `items[].redemptions` | Trường `Redemptions` của `PromotionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang hiện tại | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số dòng mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `20` |
| `total` | Tổng số khuyến mãi khớp bộ lọc | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_STATUS` | `status` khác `CURRENT`/`ENDED`. |
| 400 | `INVALID_SEARCH` | Chuỗi tìm kiếm quá 200 ký tự. |
| 400 | `INVALID_PAGINATION` | `page` hoặc `pageSize` ngoài giới hạn. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_TENANT_ID",
  "code": "INVALID_TENANT_ID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPromotionsController-List-0b8210e25fb0-activity.svg)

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
    N3["MembershipPromotionsController.List"]
    N2 --> N3
    N4["ListPromotionsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPromotionActions.CountAsync"]
    N5 --> N6
    N7["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPromotionsController-List-0b8210e25fb0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPromotionsController | `List` |
| ListPromotionsQueryHandler | `Handle` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPromotionsController
    participant P2 as ListPromotionsQueryHandler
    participant P3 as MembershipPromotionActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: CountAsync
    P3->>P4: CountAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/association/tenants/{tenantId}/membership-promotions

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `MembershipPromotionsController`. Luồng được xử lý bởi `SavePromotionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-promotions` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-promotions` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-promotions` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-promotions HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions` |

Body `input` — `PromotionInput`:
```json
{
  "packageId": "11111111-1111-4111-8111-111111111111",
  "name": "Ví dụ",
  "discountType": null,
  "discountValue": 1,
  "maxDiscountAmount": null,
  "appliesToNewPurchase": false,
  "appliesToRenewal": false,
  "startsAt": null,
  "endsAt": "2026-11-22T09:00:00+07:00",
  "redemptionLimit": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageId` | Trường `PackageId` của `PromotionInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `name` | Tên | `string` | Bắt buộc | Bắt buộc; Tối đa 150 ký tự/phần tử | `"Ví dụ"` |
| `discountType` | Trường `DiscountType` của `PromotionInput` | `enum (string)` | Bắt buộc | Giá trị: `PERCENT`, `AMOUNT`; Bắt buộc | `null` |
| `discountValue` | Trường `DiscountValue` của `PromotionInput` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `maxDiscountAmount` | Trường `MaxDiscountAmount` của `PromotionInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `appliesToNewPurchase` | Trường `AppliesToNewPurchase` của `PromotionInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `appliesToRenewal` | Trường `AppliesToRenewal` của `PromotionInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `startsAt` | Trường `StartsAt` của `PromotionInput`. Null starts it now. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `endsAt` | Trường `EndsAt` của `PromotionInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `redemptionLimit` | Trường `RedemptionLimit` của `PromotionInput` | `integer` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PromotionView` (ví dụ):
```json
{
  "promotion": {
    "promotionId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "name": "Ví dụ",
    "discountType": "PERCENT",
    "discountValue": 1,
    "maxDiscountAmount": null,
    "appliesToNewPurchase": false,
    "appliesToRenewal": false,
    "startsAt": "2026-11-22T09:00:00+07:00",
    "endsAt": "2026-11-22T09:00:00+07:00",
    "redemptionLimit": null,
    "endedAt": null,
    "createdByAccountId": "11111111-1111-4111-8111-111111111111",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00"
  },
  "state": "ACTIVE",
  "redemptions": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `promotion` | Trường `Promotion` của `PromotionView` | `MembershipPackagePromotion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.packageId` | Trường `PackageId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `PromotionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `PromotionView`. Percent off (PERCENT) or money off (AMOUNT). | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `PromotionView`. Optional ceiling of a PERCENT discount. | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.appliesToNewPurchase` | Trường `AppliesToNewPurchase` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `promotion.appliesToRenewal` | Trường `AppliesToRenewal` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `promotion.startsAt` | Trường `StartsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.endsAt` | Trường `EndsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.redemptionLimit` | Trường `RedemptionLimit` của `PromotionView`. How many purchases may use it; null means no limit. | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.endedAt` | Trường `EndedAt` của `PromotionView`. Set when the association stops it before EndsAt. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `promotion.createdByAccountId` | Trường `CreatedByAccountId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `state` | Trường `State` của `PromotionView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `redemptions` | Trường `Redemptions` của `PromotionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PROMOTION_DISCOUNT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_DISCOUNT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_DISCOUNT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_LIMIT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_LIMIT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_NAME` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PROMOTION_DISCOUNT_EXCEEDS_PRICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PROMOTION_PRICE_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PROMOTION_PURCHASE_KIND_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PROMOTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_LIMIT_BELOW_REDEMPTIONS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_PACKAGE_IMMUTABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_PERIOD_OVERLAP` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_TERMS_LOCKED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PROMOTION_DISCOUNT",
  "code": "INVALID_PROMOTION_DISCOUNT",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPromotionsController-Create-dbdd8470189a-activity.svg)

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
    N3["MembershipPromotionsController.Create"]
    N2 --> N3
    N4["SavePromotionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPromotionActions.CountAsync"]
    N5 --> N6
    N7["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPromotionsController-Create-dbdd8470189a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPromotionsController | `Create` |
| SavePromotionCommandHandler | `Handle` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPromotionsController
    participant P2 as SavePromotionCommandHandler
    participant P3 as MembershipPromotionActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: CountAsync
    P3->>P4: CountAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. PUT /api/association/tenants/{tenantId}/membership-promotions/{promotionId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `MembershipPromotionsController`. Luồng được xử lý bởi `SavePromotionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-promotions/{promotionId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-promotions/{promotionId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
PUT /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-promotions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}` |
| `promotionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}` |

Body `input` — `PromotionInput`:
```json
{
  "packageId": "11111111-1111-4111-8111-111111111111",
  "name": "Ví dụ",
  "discountType": null,
  "discountValue": 1,
  "maxDiscountAmount": null,
  "appliesToNewPurchase": false,
  "appliesToRenewal": false,
  "startsAt": null,
  "endsAt": "2026-11-22T09:00:00+07:00",
  "redemptionLimit": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageId` | Trường `PackageId` của `PromotionInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `name` | Tên | `string` | Bắt buộc | Bắt buộc; Tối đa 150 ký tự/phần tử | `"Ví dụ"` |
| `discountType` | Trường `DiscountType` của `PromotionInput` | `enum (string)` | Bắt buộc | Giá trị: `PERCENT`, `AMOUNT`; Bắt buộc | `null` |
| `discountValue` | Trường `DiscountValue` của `PromotionInput` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `maxDiscountAmount` | Trường `MaxDiscountAmount` của `PromotionInput` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `appliesToNewPurchase` | Trường `AppliesToNewPurchase` của `PromotionInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `appliesToRenewal` | Trường `AppliesToRenewal` của `PromotionInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `startsAt` | Trường `StartsAt` của `PromotionInput`. Null starts it now. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `endsAt` | Trường `EndsAt` của `PromotionInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `redemptionLimit` | Trường `RedemptionLimit` của `PromotionInput` | `integer` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PromotionView` (ví dụ):
```json
{
  "promotion": {
    "promotionId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "name": "Ví dụ",
    "discountType": "PERCENT",
    "discountValue": 1,
    "maxDiscountAmount": null,
    "appliesToNewPurchase": false,
    "appliesToRenewal": false,
    "startsAt": "2026-11-22T09:00:00+07:00",
    "endsAt": "2026-11-22T09:00:00+07:00",
    "redemptionLimit": null,
    "endedAt": null,
    "createdByAccountId": "11111111-1111-4111-8111-111111111111",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00"
  },
  "state": "ACTIVE",
  "redemptions": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `promotion` | Trường `Promotion` của `PromotionView` | `MembershipPackagePromotion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.packageId` | Trường `PackageId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `PromotionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `PromotionView`. Percent off (PERCENT) or money off (AMOUNT). | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `PromotionView`. Optional ceiling of a PERCENT discount. | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.appliesToNewPurchase` | Trường `AppliesToNewPurchase` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `promotion.appliesToRenewal` | Trường `AppliesToRenewal` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `promotion.startsAt` | Trường `StartsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.endsAt` | Trường `EndsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.redemptionLimit` | Trường `RedemptionLimit` của `PromotionView`. How many purchases may use it; null means no limit. | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.endedAt` | Trường `EndedAt` của `PromotionView`. Set when the association stops it before EndsAt. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `promotion.createdByAccountId` | Trường `CreatedByAccountId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `state` | Trường `State` của `PromotionView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `redemptions` | Trường `Redemptions` của `PromotionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PROMOTION_DISCOUNT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_DISCOUNT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_DISCOUNT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_LIMIT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_LIMIT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_NAME` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROMOTION_PERIOD` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PROMOTION_DISCOUNT_EXCEEDS_PRICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PROMOTION_PRICE_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PROMOTION_PURCHASE_KIND_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PROMOTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_LIMIT_BELOW_REDEMPTIONS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_PACKAGE_IMMUTABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_PERIOD_OVERLAP` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_TERMS_LOCKED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PROMOTION_DISCOUNT",
  "code": "INVALID_PROMOTION_DISCOUNT",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPromotionsController-Update-2c74adc5bc7e-activity.svg)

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
    N3["MembershipPromotionsController.Update"]
    N2 --> N3
    N4["SavePromotionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPromotionActions.CountAsync"]
    N5 --> N6
    N7["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPromotionsController-Update-2c74adc5bc7e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPromotionsController | `Update` |
| SavePromotionCommandHandler | `Handle` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPromotionsController
    participant P2 as SavePromotionCommandHandler
    participant P3 as MembershipPromotionActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: Handle
    P2->>P3: CountAsync
    P3->>P4: CountAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/association/tenants/{tenantId}/membership-promotions/{promotionId}/end

Action: `End`.

### Overview

Thực hiện thao tác `End` của `MembershipPromotionsController`. Luồng được xử lý bởi `EndPromotionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}/end` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-promotions/{promotionId}/end` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-promotions/{promotionId}/end` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-promotions/11111111-1111-4111-8111-111111111111/end HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}/end` |
| `promotionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}/end` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PromotionView` (ví dụ):
```json
{
  "promotion": {
    "promotionId": "11111111-1111-4111-8111-111111111111",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "name": "Ví dụ",
    "discountType": "PERCENT",
    "discountValue": 1,
    "maxDiscountAmount": null,
    "appliesToNewPurchase": false,
    "appliesToRenewal": false,
    "startsAt": "2026-11-22T09:00:00+07:00",
    "endsAt": "2026-11-22T09:00:00+07:00",
    "redemptionLimit": null,
    "endedAt": null,
    "createdByAccountId": "11111111-1111-4111-8111-111111111111",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00"
  },
  "state": "ACTIVE",
  "redemptions": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `promotion` | Trường `Promotion` của `PromotionView` | `MembershipPackagePromotion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.packageId` | Trường `PackageId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `PromotionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `PromotionView`. Percent off (PERCENT) or money off (AMOUNT). | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `PromotionView`. Optional ceiling of a PERCENT discount. | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.appliesToNewPurchase` | Trường `AppliesToNewPurchase` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `promotion.appliesToRenewal` | Trường `AppliesToRenewal` của `PromotionView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `promotion.startsAt` | Trường `StartsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.endsAt` | Trường `EndsAt` của `PromotionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.redemptionLimit` | Trường `RedemptionLimit` của `PromotionView`. How many purchases may use it; null means no limit. | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.endedAt` | Trường `EndedAt` của `PromotionView`. Set when the association stops it before EndsAt. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `promotion.createdByAccountId` | Trường `CreatedByAccountId` của `PromotionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `state` | Trường `State` của `PromotionView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `redemptions` | Trường `Redemptions` của `PromotionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PROMOTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_NOT_RUNNING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_REQUEST",
  "code": "INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPromotionsController-End-fe4512f47420-activity.svg)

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
    N3["MembershipPromotionsController.End"]
    N2 --> N3
    N4["EndPromotionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPromotionActions.CountAsync"]
    N5 --> N6
    N7["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPromotionsController-End-fe4512f47420-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPromotionsController | `End` |
| EndPromotionCommandHandler | `Handle` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPromotionsController
    participant P2 as EndPromotionCommandHandler
    participant P3 as MembershipPromotionActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST End
    P1->>P2: Handle
    P2->>P3: CountAsync
    P3->>P4: CountAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. DELETE /api/association/tenants/{tenantId}/membership-promotions/{promotionId}

Action: `Delete`.

### Overview

Xóa/thu hồi thao tác `Delete` của `MembershipPromotionsController`. Luồng được xử lý bởi `DeletePromotionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-promotions/{promotionId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-promotions/{promotionId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
DELETE /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-promotions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}` |
| `promotionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-promotions/{promotionId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PROMOTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_ALREADY_STARTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_REQUEST",
  "code": "INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPromotionsController-Delete-8e84a6ad5655-activity.svg)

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
    N3["MembershipPromotionsController.Delete"]
    N2 --> N3
    N4["DeletePromotionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPromotionActions.CountAsync"]
    N5 --> N6
    N7["CompanyStore.CountAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/MembershipPromotionsController-Delete-8e84a6ad5655-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPromotionsController | `Delete` |
| DeletePromotionCommandHandler | `Handle` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPromotionsController
    participant P2 as DeletePromotionCommandHandler
    participant P3 as MembershipPromotionActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE Delete
    P1->>P2: Handle
    P2->>P3: CountAsync
    P3->>P4: CountAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
