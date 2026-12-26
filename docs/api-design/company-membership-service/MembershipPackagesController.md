# MembershipPackagesController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `MembershipPackagesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/association/tenants/{tenantId}/membership-packages` | `List` | [Chi tiết](#1-get-apiassociationtenantstenantidmembership-packages) |
| 2 | `GET` | `/api/association/tenants/{tenantId}/membership-packages/{packageId}` | `Get` | [Chi tiết](#2-get-apiassociationtenantstenantidmembership-packagespackageid) |
| 3 | `POST` | `/api/association/tenants/{tenantId}/membership-packages` | `Create` | [Chi tiết](#3-post-apiassociationtenantstenantidmembership-packages) |
| 4 | `PUT` | `/api/association/tenants/{tenantId}/membership-packages/{packageId}` | `Update` | [Chi tiết](#4-put-apiassociationtenantstenantidmembership-packagespackageid) |
| 5 | `POST` | `/api/association/tenants/{tenantId}/membership-packages/{packageId}/activate` | `Activate` | [Chi tiết](#5-post-apiassociationtenantstenantidmembership-packagespackageidactivate) |
| 6 | `POST` | `/api/association/tenants/{tenantId}/membership-packages/{packageId}/deactivate` | `Deactivate` | [Chi tiết](#6-post-apiassociationtenantstenantidmembership-packagespackageiddeactivate) |

## 1. GET /api/association/tenants/{tenantId}/membership-packages

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `MembershipPackagesController`. Luồng được xử lý bởi `ListPackagesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-packages` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-packages` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-packages` |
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
| `INVALID_PAGINATION` |

### Request sample

```http
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-packages?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages` |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `ACTIVE`, `INACTIVE` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPage` (ví dụ):
```json
{
  "items": [
    {
      "packageId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "price": null,
      "billingCycle": null,
      "currentVersion": 1,
      "currentVersionId": null,
      "aiQuestionsPerMonth": null,
      "effectiveAiQuestionsPerMonth": 100,
      "connectionRequestsPerMonth": null,
      "meetingRequestsPerMonth": null,
      "maxOpenBusinessNeeds": null,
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
      },
      "status": "ACTIVE",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MembershipPackageView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].packageId` | Trường `PackageId` của `MembershipPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `items[].price` | Trường `Price` của `MembershipPage` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].billingCycle` | Trường `BillingCycle` của `MembershipPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].currentVersion` | Trường `CurrentVersion` của `MembershipPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].currentVersionId` | Trường `CurrentVersionId` của `MembershipPage` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipPage` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `items[].effectiveAiQuestionsPerMonth` | Số câu hỏi AI hội viên thực nhận: min(giá trị gói, hạn mức gói nền tảng của hiệp hội); giá trị gói để trống thì bằng hạn mức nền tảng; null khi không đọc được Platform | `integer (int64)` | Cho phép null | Xem Validation | `100` |
| `items[].connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipPage` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `items[].meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipPage` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `items[].maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipPage` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `items[].promotion` | Trường `Promotion` của `MembershipPage` | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].promotion.promotionId` | Trường `PromotionId` của `MembershipPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].promotion.discountType` | Trường `DiscountType` của `MembershipPage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `items[].promotion.discountValue` | Trường `DiscountValue` của `MembershipPage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `MembershipPage` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].promotion.endsAt` | Trường `EndsAt` của `MembershipPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `MembershipPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `MembershipPage` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].promotion.renewalDiscount` | Trường `RenewalDiscount` của `MembershipPage` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `MembershipPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_STATUS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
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
  "title": "INVALID_PAGINATION",
  "code": "INVALID_PAGINATION",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagesController-List-a89760811bc0-activity.svg)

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
    N3["MembershipPackagesController.List"]
    N2 --> N3
    N4["ListPackagesQueryHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipCatalogActions.HydrateAsync"]
    N5 --> N6
    N7["MembershipPromotionActions.CountAsync"]
    N6 --> N7
    N8["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagesController-List-a89760811bc0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagesController | `List` |
| ListPackagesQueryHandler | `HandleCoreAsync` |
| MembershipCatalogActions | `HydrateAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagesController
    participant P2 as ListPackagesQueryHandler
    participant P3 as MembershipCatalogActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: HandleCoreAsync
    P2->>P3: HydrateAsync
    P3->>P4: CountAsync
    P4->>P5: CountAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/association/tenants/{tenantId}/membership-packages/{packageId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `MembershipPackagesController`. Luồng được xử lý bởi `GetPackageQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-packages/{packageId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-packages/{packageId}` |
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
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-packages/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}` |
| `packageId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPackageView` (ví dụ):
```json
{
  "packageId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "price": null,
  "billingCycle": null,
  "currentVersion": 1,
  "currentVersionId": null,
  "aiQuestionsPerMonth": null,
  "effectiveAiQuestionsPerMonth": 100,
  "connectionRequestsPerMonth": null,
  "meetingRequestsPerMonth": null,
  "maxOpenBusinessNeeds": null,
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
  },
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageId` | Trường `PackageId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `price` | Trường `Price` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `billingCycle` | Trường `BillingCycle` của `MembershipPackageView` | `string` | Cho phép null | Xem Validation | `null` |
| `currentVersion` | Trường `CurrentVersion` của `MembershipPackageView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `currentVersionId` | Trường `CurrentVersionId` của `MembershipPackageView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `effectiveAiQuestionsPerMonth` | Số câu hỏi AI hội viên thực nhận: min(giá trị gói, hạn mức gói nền tảng của hiệp hội); giá trị gói để trống thì bằng hạn mức nền tảng; null khi không đọc được Platform | `integer (int64)` | Cho phép null | Xem Validation | `100` |
| `connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `promotion` | Trường `Promotion` của `MembershipPackageView` | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `MembershipPackageView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `MembershipPackageView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.endsAt` | Trường `EndsAt` của `MembershipPackageView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `MembershipPackageView` | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.renewalDiscount` | Trường `RenewalDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/MembershipPackagesController-Get-f269b96941b4-activity.svg)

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
    N3["MembershipPackagesController.Get"]
    N2 --> N3
    N4["GetPackageQueryHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipCatalogActions.HydrateAsync"]
    N5 --> N6
    N7["MembershipPromotionActions.CountAsync"]
    N6 --> N7
    N8["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagesController-Get-f269b96941b4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagesController | `Get` |
| GetPackageQueryHandler | `HandleCoreAsync` |
| MembershipCatalogActions | `HydrateAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagesController
    participant P2 as GetPackageQueryHandler
    participant P3 as MembershipCatalogActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: HandleCoreAsync
    P2->>P3: HydrateAsync
    P3->>P4: CountAsync
    P4->>P5: CountAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/association/tenants/{tenantId}/membership-packages

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `MembershipPackagesController`. Luồng được xử lý bởi `SavePackageCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-packages` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-packages` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-packages` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |

### Request sample

```http
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-packages HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages` |

Body `input` — `PackageInput`:
```json
{
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "price": 100000,
  "billingCycle": "Ví dụ",
  "aiQuestionsPerMonth": null,
  "connectionRequestsPerMonth": null,
  "meetingRequestsPerMonth": null,
  "maxOpenBusinessNeeds": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Bắt buộc | Bắt buộc; Tối đa 80 ký tự/phần tử | `"EXAMPLE"` |
| `name` | Tên | `string` | Bắt buộc | Bắt buộc; Tối đa 150 ký tự/phần tử | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Tối đa 4000 ký tự/phần tử | `null` |
| `price` | Trường `Price` của `PackageInput` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `billingCycle` | Trường `BillingCycle` của `PackageInput` | `string` | Bắt buộc | Bắt buộc | `"Ví dụ"` |
| `aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MembershipPackageView` (ví dụ):
```json
{
  "packageId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "price": null,
  "billingCycle": null,
  "currentVersion": 1,
  "currentVersionId": null,
  "aiQuestionsPerMonth": null,
  "connectionRequestsPerMonth": null,
  "meetingRequestsPerMonth": null,
  "maxOpenBusinessNeeds": null,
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
  },
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageId` | Trường `PackageId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `price` | Trường `Price` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `billingCycle` | Trường `BillingCycle` của `MembershipPackageView` | `string` | Cho phép null | Xem Validation | `null` |
| `currentVersion` | Trường `CurrentVersion` của `MembershipPackageView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `currentVersionId` | Trường `CurrentVersionId` của `MembershipPackageView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `promotion` | Trường `Promotion` của `MembershipPackageView` | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `MembershipPackageView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `MembershipPackageView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.endsAt` | Trường `EndsAt` của `MembershipPackageView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `MembershipPackageView` | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.renewalDiscount` | Trường `RenewalDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_PRICE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PACKAGE_PRICE_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PROMOTION_PRICE_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_CODE_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_CYCLE_IMMUTABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_DISCOUNT_EXCEEDS_PRICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `AI_ASSISTANT_NOT_INCLUDED` | Gói nền tảng của hiệp hội không có Trợ lý AI; đặt số câu hỏi AI bằng 0. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PACKAGE_ALLOWANCE",
  "code": "INVALID_PACKAGE_ALLOWANCE",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagesController-Create-a2cab675096b-activity.svg)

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
    N3["MembershipPackagesController.Create"]
    N2 --> N3
    N4["SavePackageCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipCatalogActions.HydrateAsync"]
    N5 --> N6
    N7["MembershipPromotionActions.CountAsync"]
    N6 --> N7
    N8["CompanyStore.CountAsync"]
    N7 --> N8
    N9["PostgreSQL"]
    N8 --> N9
    N10["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/MembershipPackagesController-Create-a2cab675096b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagesController | `Create` |
| SavePackageCommandHandler | `HandleCoreAsync` |
| MembershipCatalogActions | `HydrateAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagesController
    participant P2 as SavePackageCommandHandler
    participant P3 as MembershipCatalogActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: HandleCoreAsync
    P2->>P3: HydrateAsync
    P3->>P4: CountAsync
    P4->>P5: CountAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 4. PUT /api/association/tenants/{tenantId}/membership-packages/{packageId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `MembershipPackagesController`. Luồng được xử lý bởi `SavePackageCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-packages/{packageId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-packages/{packageId}` |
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
PUT /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-packages/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}` |
| `packageId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}` |

Body `input` — `PackageInput`:
```json
{
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "price": 100000,
  "billingCycle": "Ví dụ",
  "aiQuestionsPerMonth": null,
  "connectionRequestsPerMonth": null,
  "meetingRequestsPerMonth": null,
  "maxOpenBusinessNeeds": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `code` | Mã | `string` | Bắt buộc | Bắt buộc; Tối đa 80 ký tự/phần tử | `"EXAMPLE"` |
| `name` | Tên | `string` | Bắt buộc | Bắt buộc; Tối đa 150 ký tự/phần tử | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Tối đa 4000 ký tự/phần tử | `null` |
| `price` | Trường `Price` của `PackageInput` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `billingCycle` | Trường `BillingCycle` của `PackageInput` | `string` | Bắt buộc | Bắt buộc | `"Ví dụ"` |
| `aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackageInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MembershipPackageView` (ví dụ):
```json
{
  "packageId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "price": null,
  "billingCycle": null,
  "currentVersion": 1,
  "currentVersionId": null,
  "aiQuestionsPerMonth": null,
  "connectionRequestsPerMonth": null,
  "meetingRequestsPerMonth": null,
  "maxOpenBusinessNeeds": null,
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
  },
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageId` | Trường `PackageId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `price` | Trường `Price` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `billingCycle` | Trường `BillingCycle` của `MembershipPackageView` | `string` | Cho phép null | Xem Validation | `null` |
| `currentVersion` | Trường `CurrentVersion` của `MembershipPackageView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `currentVersionId` | Trường `CurrentVersionId` của `MembershipPackageView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `promotion` | Trường `Promotion` của `MembershipPackageView` | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `MembershipPackageView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `MembershipPackageView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.endsAt` | Trường `EndsAt` của `MembershipPackageView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `MembershipPackageView` | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.renewalDiscount` | Trường `RenewalDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_DETAILS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_PRICE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `PACKAGE_PRICE_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `PROMOTION_PRICE_OUT_OF_RANGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_CODE_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_CYCLE_IMMUTABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROMOTION_DISCOUNT_EXCEEDS_PRICE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `AI_ASSISTANT_NOT_INCLUDED` | Gói nền tảng của hiệp hội không có Trợ lý AI; đặt số câu hỏi AI bằng 0. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_PACKAGE_ALLOWANCE",
  "code": "INVALID_PACKAGE_ALLOWANCE",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagesController-Update-b8162c539651-activity.svg)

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
    N3["MembershipPackagesController.Update"]
    N2 --> N3
    N4["SavePackageCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipCatalogActions.HydrateAsync"]
    N5 --> N6
    N7["MembershipPromotionActions.CountAsync"]
    N6 --> N7
    N8["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagesController-Update-b8162c539651-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagesController | `Update` |
| SavePackageCommandHandler | `HandleCoreAsync` |
| MembershipCatalogActions | `HydrateAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagesController
    participant P2 as SavePackageCommandHandler
    participant P3 as MembershipCatalogActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: HandleCoreAsync
    P2->>P3: HydrateAsync
    P3->>P4: CountAsync
    P4->>P5: CountAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/association/tenants/{tenantId}/membership-packages/{packageId}/activate

Action: `Activate`.

### Overview

Thực hiện thao tác `Activate` của `MembershipPackagesController`. Luồng được xử lý bởi `SetPackageActiveCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}/activate` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-packages/{packageId}/activate` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-packages/{packageId}/activate` |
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
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-packages/11111111-1111-4111-8111-111111111111/activate HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}/activate` |
| `packageId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}/activate` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPackageView` (ví dụ):
```json
{
  "packageId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "price": null,
  "billingCycle": null,
  "currentVersion": 1,
  "currentVersionId": null,
  "aiQuestionsPerMonth": null,
  "connectionRequestsPerMonth": null,
  "meetingRequestsPerMonth": null,
  "maxOpenBusinessNeeds": null,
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
  },
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageId` | Trường `PackageId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `price` | Trường `Price` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `billingCycle` | Trường `BillingCycle` của `MembershipPackageView` | `string` | Cho phép null | Xem Validation | `null` |
| `currentVersion` | Trường `CurrentVersion` của `MembershipPackageView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `currentVersionId` | Trường `CurrentVersionId` của `MembershipPackageView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `promotion` | Trường `Promotion` của `MembershipPackageView` | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `MembershipPackageView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `MembershipPackageView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.endsAt` | Trường `EndsAt` của `MembershipPackageView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `MembershipPackageView` | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.renewalDiscount` | Trường `RenewalDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipPackagesController-Activate-00c50f7edc78-activity.svg)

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
    N3["MembershipPackagesController.Activate"]
    N2 --> N3
    N4["SetPackageActiveCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipCatalogActions.HydrateAsync"]
    N5 --> N6
    N7["MembershipPromotionActions.CountAsync"]
    N6 --> N7
    N8["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagesController-Activate-00c50f7edc78-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagesController | `Activate` |
| SetPackageActiveCommandHandler | `HandleCoreAsync` |
| MembershipCatalogActions | `HydrateAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagesController
    participant P2 as SetPackageActiveCommandHandler
    participant P3 as MembershipCatalogActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Activate
    P1->>P2: HandleCoreAsync
    P2->>P3: HydrateAsync
    P3->>P4: CountAsync
    P4->>P5: CountAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/association/tenants/{tenantId}/membership-packages/{packageId}/deactivate

Action: `Deactivate`.

### Overview

Thực hiện thao tác `Deactivate` của `MembershipPackagesController`. Luồng được xử lý bởi `SetPackageActiveCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}/deactivate` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-packages/{packageId}/deactivate` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-packages/{packageId}/deactivate` |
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
POST /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-packages/11111111-1111-4111-8111-111111111111/deactivate HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}/deactivate` |
| `packageId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-packages/{packageId:guid}/deactivate` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipPackageView` (ví dụ):
```json
{
  "packageId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "name": "Ví dụ",
  "description": null,
  "price": null,
  "billingCycle": null,
  "currentVersion": 1,
  "currentVersionId": null,
  "aiQuestionsPerMonth": null,
  "connectionRequestsPerMonth": null,
  "meetingRequestsPerMonth": null,
  "maxOpenBusinessNeeds": null,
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
  },
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageId` | Trường `PackageId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `price` | Trường `Price` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `billingCycle` | Trường `BillingCycle` của `MembershipPackageView` | `string` | Cho phép null | Xem Validation | `null` |
| `currentVersion` | Trường `CurrentVersion` của `MembershipPackageView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `currentVersionId` | Trường `CurrentVersionId` của `MembershipPackageView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipPackageView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `promotion` | Trường `Promotion` của `MembershipPackageView` | `PackagePromotionOffer` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `promotion.promotionId` | Trường `PromotionId` của `MembershipPackageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `promotion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `promotion.discountType` | Trường `DiscountType` của `MembershipPackageView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PERCENT`, `AMOUNT` | `"PERCENT"` |
| `promotion.discountValue` | Trường `DiscountValue` của `MembershipPackageView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `promotion.maxDiscountAmount` | Trường `MaxDiscountAmount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.endsAt` | Trường `EndsAt` của `MembershipPackageView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `promotion.remainingRedemptions` | Trường `RemainingRedemptions` của `MembershipPackageView` | `integer` | Cho phép null | Xem Validation | `null` |
| `promotion.newPurchaseDiscount` | Trường `NewPurchaseDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `promotion.renewalDiscount` | Trường `RenewalDiscount` của `MembershipPackageView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MembershipPackagesController-Deactivate-d6c21d40ff80-activity.svg)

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
    N3["MembershipPackagesController.Deactivate"]
    N2 --> N3
    N4["SetPackageActiveCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipCatalogActions.HydrateAsync"]
    N5 --> N6
    N7["MembershipPromotionActions.CountAsync"]
    N6 --> N7
    N8["CompanyStore.CountAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagesController-Deactivate-d6c21d40ff80-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagesController | `Deactivate` |
| SetPackageActiveCommandHandler | `HandleCoreAsync` |
| MembershipCatalogActions | `HydrateAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagesController
    participant P2 as SetPackageActiveCommandHandler
    participant P3 as MembershipCatalogActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Deactivate
    P1->>P2: HandleCoreAsync
    P2->>P3: HydrateAsync
    P3->>P4: CountAsync
    P4->>P5: CountAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
