# MembershipPackagePurchasesController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `MembershipPackagePurchasesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renewal-preview` | `RenewalPreview` | [Chi tiết](#1-get-apicompaniescompanyidmembershipsmembershipidpackage-subscriptionsrenewal-preview) |
| 2 | `POST` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renew` | `Renew` | [Chi tiết](#2-post-apicompaniescompanyidmembershipsmembershipidpackage-subscriptionsrenew) |
| 3 | `POST` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/change-plan` | `ChangePlan` | [Chi tiết](#3-post-apicompaniescompanyidmembershipsmembershipidpackage-subscriptionschange-plan) |
| 4 | `POST` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/reconcile` | `Reconcile` | [Chi tiết](#4-post-apicompaniescompanyidmembershipsmembershipidpackage-subscriptionssubscriptionidreconcile) |
| 5 | `POST` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel` | `Cancel` | [Chi tiết](#5-post-apicompaniescompanyidmembershipsmembershipidpackage-subscriptionssubscriptionidcancel) |
| 6 | `GET` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions` | `History` | [Chi tiết](#6-get-apicompaniescompanyidmembershipsmembershipidpackage-subscriptions) |
| 7 | `POST` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions` | `Purchase` | [Chi tiết](#7-post-apicompaniescompanyidmembershipsmembershipidpackage-subscriptions) |
| 8 | `POST` | `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/billing-invoice/retry` | `Retry` | [Chi tiết](#8-post-apicompaniescompanyidmembershipsmembershipidpackage-subscriptionssubscriptionidbilling-invoiceretry) |

## 1. GET /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renewal-preview

Action: `RenewalPreview`.

### Overview

Đọc/tra cứu thao tác `RenewalPreview` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackageRenewalPreviewQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/renewal-preview` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renewal-preview` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renewal-preview` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions/renewal-preview HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/renewal-preview` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/renewal-preview` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MembershipRenewalPreview` (ví dụ):
```json
{
  "subscriptionId": "11111111-1111-4111-8111-111111111111",
  "currentConfiguration": {
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "version": 1,
    "name": "Ví dụ",
    "description": null,
    "aiQuestionsPerMonth": null,
    "connectionRequestsPerMonth": null,
    "meetingRequestsPerMonth": null,
    "maxOpenBusinessNeeds": null,
    "price": 100000,
    "billingCycle": "Ví dụ",
    "createdAt": "2026-11-22T09:00:00+07:00"
  },
  "renewalConfiguration": {
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "version": 1,
    "name": "Ví dụ",
    "description": null,
    "aiQuestionsPerMonth": null,
    "connectionRequestsPerMonth": null,
    "meetingRequestsPerMonth": null,
    "maxOpenBusinessNeeds": null,
    "price": 100000,
    "billingCycle": "Ví dụ",
    "createdAt": "2026-11-22T09:00:00+07:00"
  },
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "priceChanged": false,
  "benefitsChanged": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentConfiguration` | Trường `CurrentConfiguration` của `MembershipRenewalPreview` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `currentConfiguration.packageVersionId` | Trường `PackageVersionId` của `MembershipRenewalPreview` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentConfiguration.packageId` | Trường `PackageId` của `MembershipRenewalPreview` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `currentConfiguration.version` | Trường `Version` của `MembershipRenewalPreview` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `currentConfiguration.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `currentConfiguration.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `currentConfiguration.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `currentConfiguration.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `currentConfiguration.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `currentConfiguration.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `currentConfiguration.price` | Trường `Price` của `MembershipRenewalPreview` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `currentConfiguration.billingCycle` | Trường `BillingCycle` của `MembershipRenewalPreview` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `currentConfiguration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `renewalConfiguration` | Trường `RenewalConfiguration` của `MembershipRenewalPreview` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `renewalConfiguration.packageVersionId` | Trường `PackageVersionId` của `MembershipRenewalPreview` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `renewalConfiguration.packageId` | Trường `PackageId` của `MembershipRenewalPreview` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `renewalConfiguration.version` | Trường `Version` của `MembershipRenewalPreview` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `renewalConfiguration.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `renewalConfiguration.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `renewalConfiguration.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `renewalConfiguration.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `renewalConfiguration.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `renewalConfiguration.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `MembershipRenewalPreview` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `renewalConfiguration.price` | Trường `Price` của `MembershipRenewalPreview` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `renewalConfiguration.billingCycle` | Trường `BillingCycle` của `MembershipRenewalPreview` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `renewalConfiguration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `startsAt` | Trường `StartsAt` của `MembershipRenewalPreview` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `MembershipRenewalPreview` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `priceChanged` | Trường `PriceChanged` của `MembershipRenewalPreview` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `benefitsChanged` | Trường `BenefitsChanged` của `MembershipRenewalPreview` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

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
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `MEMBERSHIP_PURCHASE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NO_PAID_PACKAGE_TO_RENEW` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `OVERLAPPING_PACKAGE_TERMS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_RENEWAL_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `PACKAGE_RENEWAL_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `SCHEDULED_PACKAGE_PURCHASE_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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

![Activity Diagram](diagrams/MembershipPackagePurchasesController-RenewalPreview-33011d363aa1-activity.svg)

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
    N3["MembershipPackagePurchasesController.RenewalPreview"]
    N2 --> N3
    N4["PackageRenewalPreviewQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.OwnerAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-RenewalPreview-33011d363aa1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `RenewalPreview` |
| PackageRenewalPreviewQueryHandler | `Handle` |
| MembershipPackageActions | `OwnerAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackageRenewalPreviewQueryHandler
    participant P3 as MembershipPackageActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET RenewalPreview
    P1->>P2: Handle
    P2->>P3: OwnerAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renew

Action: `Renew`.

### Overview

Thực hiện thao tác `Renew` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackageRenewCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/renew` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renew` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/renew` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions/renew HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/renew` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/renew` |

Body `input` — `RenewMembershipPackageInput`:
```json
{
  "expectedPackageVersionId": "11111111-1111-4111-8111-111111111111",
  "expectedSubscriptionId": "11111111-1111-4111-8111-111111111111",
  "clientRequestId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedPackageVersionId` | Trường `ExpectedPackageVersionId` của `RenewMembershipPackageInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `expectedSubscriptionId` | Trường `ExpectedSubscriptionId` của `RenewMembershipPackageInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `PackagePurchaseResult` (ví dụ):
```json
{
  "purchase": {
    "subscription": {
      "subscriptionId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "clientRequestId": "11111111-1111-4111-8111-111111111111",
      "billingInvoiceId": null,
      "status": "PENDING",
      "dueAt": "2026-11-22T09:00:00+07:00",
      "startsAt": null,
      "endsAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "operation": "PURCHASE",
      "replacedAt": null,
      "purchaseKind": null,
      "promotionId": null,
      "promotionName": null,
      "discountAmount": 100000
    },
    "packageVersion": {
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "packageId": "11111111-1111-4111-8111-111111111111",
      "version": 1,
      "name": "Ví dụ",
      "description": null,
      "aiQuestionsPerMonth": null,
      "connectionRequestsPerMonth": null,
      "meetingRequestsPerMonth": null,
      "maxOpenBusinessNeeds": null,
      "price": 100000,
      "billingCycle": "Ví dụ",
      "createdAt": "2026-11-22T09:00:00+07:00"
    }
  },
  "invoiceProvisioningStatus": "ACTIVE",
  "warnings": [
    {
      "fieldName": "Ví dụ",
      "name": "Ví dụ",
      "used": 1,
      "targetLimit": 1
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `purchase` | Trường `Purchase` của `PackagePurchaseResult` | `PackageSubscriptionView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription` | Trường `Subscription` của `PackagePurchaseResult` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PackagePurchaseResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `purchase.subscription.dueAt` | Trường `DueAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.startsAt` | Trường `StartsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.endsAt` | Trường `EndsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.operation` | Trường `Operation` của `PackagePurchaseResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `purchase.subscription.replacedAt` | Trường `ReplacedAt` của `PackagePurchaseResult`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.purchaseKind` | Trường `PurchaseKind` của `PackagePurchaseResult`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `purchase.subscription.promotionId` | Trường `PromotionId` của `PackagePurchaseResult`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.promotionName` | Trường `PromotionName` của `PackagePurchaseResult` | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.discountAmount` | Trường `DiscountAmount` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion` | Trường `PackageVersion` của `PackagePurchaseResult` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.packageVersion.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.packageId` | Trường `PackageId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.version` | Trường `Version` của `PackagePurchaseResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `purchase.packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.price` | Trường `Price` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion.billingCycle` | Trường `BillingCycle` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `invoiceProvisioningStatus` | Trường `InvoiceProvisioningStatus` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `warnings` | Trường `Warnings` của `PackagePurchaseResult` | `array<PackageChangeWarning>` | Cho phép null | Xem Validation | `[{"fieldName":"Ví dụ","name":"Ví dụ","used":1,"targetLimit":1}]` |
| `warnings[].fieldName` | Trường `FieldName` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].used` | Trường `Used` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].targetLimit` | Trường `TargetLimit` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_PACKAGE_PURCHASE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `RENEWAL_PREVIEW_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EXISTING_MEMBERSHIP_INVOICE_REQUIRES_PAYMENT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_PURCHASE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_QUOTA_EXCEEDED` | Vượt giới hạn cho phép của thao tác. |
| 409 | `OVERLAPPING_PACKAGE_TERMS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_CHANGE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_OFFER_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PENDING_PACKAGE_PURCHASE_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PURCHASE_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `RENEWAL_PREVIEW_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `SCHEDULED_PACKAGE_PURCHASE_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `USE_RENEWAL_OR_CHANGE_PLAN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagePurchasesController-Renew-99662cd6d8bc-activity.svg)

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
    N3["MembershipPackagePurchasesController.Renew"]
    N2 --> N3
    N4["PackageRenewCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.PurchaseCoreAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-Renew-99662cd6d8bc-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `Renew` |
| PackageRenewCommandHandler | `Handle` |
| MembershipPackageActions | `PurchaseCoreAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackageRenewCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Renew
    P1->>P2: Handle
    P2->>P3: PurchaseCoreAsync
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

## 3. POST /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/change-plan

Action: `ChangePlan`.

### Overview

Thực hiện thao tác `ChangePlan` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackageChangePlanCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/change-plan` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/change-plan` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/change-plan` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions/change-plan HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/change-plan` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/change-plan` |

Body `input` — `ChangeMembershipPackageInput`:
```json
{
  "packageVersionId": "11111111-1111-4111-8111-111111111111",
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "acceptRemainingTimeLoss": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageVersionId` | Trường `PackageVersionId` của `ChangeMembershipPackageInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `acceptRemainingTimeLoss` | Trường `AcceptRemainingTimeLoss` của `ChangeMembershipPackageInput` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Response sample

Schema `PackagePurchaseResult` (ví dụ):
```json
{
  "purchase": {
    "subscription": {
      "subscriptionId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "clientRequestId": "11111111-1111-4111-8111-111111111111",
      "billingInvoiceId": null,
      "status": "PENDING",
      "dueAt": "2026-11-22T09:00:00+07:00",
      "startsAt": null,
      "endsAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "operation": "PURCHASE",
      "replacedAt": null,
      "purchaseKind": null,
      "promotionId": null,
      "promotionName": null,
      "discountAmount": 100000
    },
    "packageVersion": {
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "packageId": "11111111-1111-4111-8111-111111111111",
      "version": 1,
      "name": "Ví dụ",
      "description": null,
      "aiQuestionsPerMonth": null,
      "connectionRequestsPerMonth": null,
      "meetingRequestsPerMonth": null,
      "maxOpenBusinessNeeds": null,
      "price": 100000,
      "billingCycle": "Ví dụ",
      "createdAt": "2026-11-22T09:00:00+07:00"
    }
  },
  "invoiceProvisioningStatus": "ACTIVE",
  "warnings": [
    {
      "fieldName": "Ví dụ",
      "name": "Ví dụ",
      "used": 1,
      "targetLimit": 1
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `purchase` | Trường `Purchase` của `PackagePurchaseResult` | `PackageSubscriptionView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription` | Trường `Subscription` của `PackagePurchaseResult` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PackagePurchaseResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `purchase.subscription.dueAt` | Trường `DueAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.startsAt` | Trường `StartsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.endsAt` | Trường `EndsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.operation` | Trường `Operation` của `PackagePurchaseResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `purchase.subscription.replacedAt` | Trường `ReplacedAt` của `PackagePurchaseResult`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.purchaseKind` | Trường `PurchaseKind` của `PackagePurchaseResult`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `purchase.subscription.promotionId` | Trường `PromotionId` của `PackagePurchaseResult`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.promotionName` | Trường `PromotionName` của `PackagePurchaseResult` | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.discountAmount` | Trường `DiscountAmount` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion` | Trường `PackageVersion` của `PackagePurchaseResult` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.packageVersion.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.packageId` | Trường `PackageId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.version` | Trường `Version` của `PackagePurchaseResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `purchase.packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.price` | Trường `Price` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion.billingCycle` | Trường `BillingCycle` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `invoiceProvisioningStatus` | Trường `InvoiceProvisioningStatus` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `warnings` | Trường `Warnings` của `PackagePurchaseResult` | `array<PackageChangeWarning>` | Cho phép null | Xem Validation | `[{"fieldName":"Ví dụ","name":"Ví dụ","used":1,"targetLimit":1}]` |
| `warnings[].fieldName` | Trường `FieldName` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].used` | Trường `Used` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].targetLimit` | Trường `TargetLimit` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_PACKAGE_PURCHASE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EXISTING_MEMBERSHIP_INVOICE_REQUIRES_PAYMENT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_PURCHASE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_QUOTA_EXCEEDED` | Vượt giới hạn cho phép của thao tác. |
| 409 | `OVERLAPPING_PACKAGE_TERMS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_CHANGE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_OFFER_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PENDING_PACKAGE_PURCHASE_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PURCHASE_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `RENEWAL_PREVIEW_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `SCHEDULED_PACKAGE_PURCHASE_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `USE_RENEWAL_OR_CHANGE_PLAN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagePurchasesController-ChangePlan-a4279ac7be6c-activity.svg)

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
    N3["MembershipPackagePurchasesController.ChangePlan"]
    N2 --> N3
    N4["PackageChangePlanCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.PurchaseCoreAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-ChangePlan-a4279ac7be6c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `ChangePlan` |
| PackageChangePlanCommandHandler | `Handle` |
| MembershipPackageActions | `PurchaseCoreAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackageChangePlanCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST ChangePlan
    P1->>P2: Handle
    P2->>P3: PurchaseCoreAsync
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

## 4. POST /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/reconcile

Action: `Reconcile`.

### Overview

Thực hiện thao tác `Reconcile` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackageReconcileCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/reconcile` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/reconcile` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/reconcile` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions/11111111-1111-4111-8111-111111111111/reconcile HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/reconcile` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/reconcile` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/reconcile` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PackageSubscriptionView` (ví dụ):
```json
{
  "subscription": {
    "subscriptionId": "11111111-1111-4111-8111-111111111111",
    "membershipId": "11111111-1111-4111-8111-111111111111",
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "clientRequestId": "11111111-1111-4111-8111-111111111111",
    "billingInvoiceId": null,
    "status": "PENDING",
    "dueAt": "2026-11-22T09:00:00+07:00",
    "startsAt": null,
    "endsAt": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "operation": "PURCHASE",
    "replacedAt": null,
    "purchaseKind": null,
    "promotionId": null,
    "promotionName": null,
    "discountAmount": 100000
  },
  "packageVersion": {
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "version": 1,
    "name": "Ví dụ",
    "description": null,
    "aiQuestionsPerMonth": null,
    "connectionRequestsPerMonth": null,
    "meetingRequestsPerMonth": null,
    "maxOpenBusinessNeeds": null,
    "price": 100000,
    "billingCycle": "Ví dụ",
    "createdAt": "2026-11-22T09:00:00+07:00"
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscription` | Trường `Subscription` của `PackageSubscriptionView` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.packageVersionId` | Trường `PackageVersionId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PackageSubscriptionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `subscription.dueAt` | Trường `DueAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.startsAt` | Trường `StartsAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.endsAt` | Trường `EndsAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.operation` | Trường `Operation` của `PackageSubscriptionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `subscription.replacedAt` | Trường `ReplacedAt` của `PackageSubscriptionView`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.purchaseKind` | Trường `PurchaseKind` của `PackageSubscriptionView`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `subscription.promotionId` | Trường `PromotionId` của `PackageSubscriptionView`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.promotionName` | Trường `PromotionName` của `PackageSubscriptionView` | `string` | Cho phép null | Xem Validation | `null` |
| `subscription.discountAmount` | Trường `DiscountAmount` của `PackageSubscriptionView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `packageVersion` | Trường `PackageVersion` của `PackageSubscriptionView` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `packageVersion.packageVersionId` | Trường `PackageVersionId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageVersion.packageId` | Trường `PackageId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageVersion.version` | Trường `Version` của `PackageSubscriptionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.price` | Trường `Price` của `PackageSubscriptionView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `packageVersion.billingCycle` | Trường `BillingCycle` của `PackageSubscriptionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_PACKAGE_CYCLE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_TERM_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagePurchasesController-Reconcile-57b03a57000d-activity.svg)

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
    N3["MembershipPackagePurchasesController.Reconcile"]
    N2 --> N3
    N4["PackageReconcileCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["BillingInvoiceStatusHandlerActions.ActivateAsync"]
    N5 --> N6
    N7["MembershipPackageTransitions.ApplyNowAsync"]
    N6 --> N7
    N8["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-Reconcile-57b03a57000d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `Reconcile` |
| PackageReconcileCommandHandler | `Handle` |
| BillingInvoiceStatusHandlerActions | `ActivateAsync` |
| MembershipPackageTransitions | `ApplyNowAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackageReconcileCommandHandler
    participant P3 as BillingInvoiceStatusHandlerActions
    participant P4 as MembershipPackageTransitions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Reconcile
    P1->>P2: Handle
    P2->>P3: ActivateAsync
    P3->>P4: ApplyNowAsync
    P4->>P5: ListAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackageCancelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PackageSubscriptionView` (ví dụ):
```json
{
  "subscription": {
    "subscriptionId": "11111111-1111-4111-8111-111111111111",
    "membershipId": "11111111-1111-4111-8111-111111111111",
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "clientRequestId": "11111111-1111-4111-8111-111111111111",
    "billingInvoiceId": null,
    "status": "PENDING",
    "dueAt": "2026-11-22T09:00:00+07:00",
    "startsAt": null,
    "endsAt": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "operation": "PURCHASE",
    "replacedAt": null,
    "purchaseKind": null,
    "promotionId": null,
    "promotionName": null,
    "discountAmount": 100000
  },
  "packageVersion": {
    "packageVersionId": "11111111-1111-4111-8111-111111111111",
    "packageId": "11111111-1111-4111-8111-111111111111",
    "version": 1,
    "name": "Ví dụ",
    "description": null,
    "aiQuestionsPerMonth": null,
    "connectionRequestsPerMonth": null,
    "meetingRequestsPerMonth": null,
    "maxOpenBusinessNeeds": null,
    "price": 100000,
    "billingCycle": "Ví dụ",
    "createdAt": "2026-11-22T09:00:00+07:00"
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `subscription` | Trường `Subscription` của `PackageSubscriptionView` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.packageVersionId` | Trường `PackageVersionId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PackageSubscriptionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `subscription.dueAt` | Trường `DueAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.startsAt` | Trường `StartsAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.endsAt` | Trường `EndsAt` của `PackageSubscriptionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `subscription.operation` | Trường `Operation` của `PackageSubscriptionView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `subscription.replacedAt` | Trường `ReplacedAt` của `PackageSubscriptionView`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `subscription.purchaseKind` | Trường `PurchaseKind` của `PackageSubscriptionView`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `subscription.promotionId` | Trường `PromotionId` của `PackageSubscriptionView`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `subscription.promotionName` | Trường `PromotionName` của `PackageSubscriptionView` | `string` | Cho phép null | Xem Validation | `null` |
| `subscription.discountAmount` | Trường `DiscountAmount` của `PackageSubscriptionView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `packageVersion` | Trường `PackageVersion` của `PackageSubscriptionView` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `packageVersion.packageVersionId` | Trường `PackageVersionId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageVersion.packageId` | Trường `PackageId` của `PackageSubscriptionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `packageVersion.version` | Trường `Version` của `PackageSubscriptionView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackageSubscriptionView` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `packageVersion.price` | Trường `Price` của `PackageSubscriptionView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `packageVersion.billingCycle` | Trường `BillingCycle` của `PackageSubscriptionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `CANCELLATION_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PAYMENT_SOURCE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_INVOICE_NOT_READY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_ALREADY_COLLECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PAYMENT_CANCELLATION_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CANCELLATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_INVOICE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagePurchasesController-Cancel-d110b945655f-activity.svg)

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
    N3["MembershipPackagePurchasesController.Cancel"]
    N2 --> N3
    N4["PackageCancelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.ProvisionAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-Cancel-d110b945655f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `Cancel` |
| PackageCancelCommandHandler | `Handle` |
| MembershipPackageActions | `ProvisionAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackageCancelCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: Handle
    P2->>P3: ProvisionAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. GET /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions

Action: `History`.

### Overview

Đọc/tra cứu thao tác `History` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackageHistoryQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<PackageSubscriptionView>` (ví dụ):
```json
[
  {
    "subscription": {
      "subscriptionId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "clientRequestId": "11111111-1111-4111-8111-111111111111",
      "billingInvoiceId": null,
      "status": "PENDING",
      "dueAt": "2026-11-22T09:00:00+07:00",
      "startsAt": null,
      "endsAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "operation": "PURCHASE",
      "replacedAt": null,
      "purchaseKind": null,
      "promotionId": null,
      "promotionName": null,
      "discountAmount": 100000
    },
    "packageVersion": {
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "packageId": "11111111-1111-4111-8111-111111111111",
      "version": 1,
      "name": "Ví dụ",
      "description": null,
      "aiQuestionsPerMonth": null,
      "connectionRequestsPerMonth": null,
      "meetingRequestsPerMonth": null,
      "maxOpenBusinessNeeds": null,
      "price": 100000,
      "billingCycle": "Ví dụ",
      "createdAt": "2026-11-22T09:00:00+07:00"
    }
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].subscription` | Trường `Subscription` của `IReadOnlyList` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].subscription.packageVersionId` | Trường `PackageVersionId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `[].subscription.dueAt` | Trường `DueAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].subscription.startsAt` | Trường `StartsAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].subscription.endsAt` | Trường `EndsAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].subscription.operation` | Trường `Operation` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `[].subscription.replacedAt` | Trường `ReplacedAt` của `IReadOnlyList`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].subscription.purchaseKind` | Trường `PurchaseKind` của `IReadOnlyList`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `[].subscription.promotionId` | Trường `PromotionId` của `IReadOnlyList`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].subscription.promotionName` | Trường `PromotionName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].subscription.discountAmount` | Trường `DiscountAmount` của `IReadOnlyList` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `[].packageVersion` | Trường `PackageVersion` của `IReadOnlyList` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `[].packageVersion.packageVersionId` | Trường `PackageVersionId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].packageVersion.packageId` | Trường `PackageId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].packageVersion.version` | Trường `Version` của `IReadOnlyList` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `[].packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `IReadOnlyList` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `[].packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `IReadOnlyList` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `[].packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `IReadOnlyList` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `[].packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `IReadOnlyList` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `[].packageVersion.price` | Trường `Price` của `IReadOnlyList` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `[].packageVersion.billingCycle` | Trường `BillingCycle` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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
  "status": 401,
  "title": "UNAUTHORIZED",
  "code": "UNAUTHORIZED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagePurchasesController-History-206869bad329-activity.svg)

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
    N3["MembershipPackagePurchasesController.History"]
    N2 --> N3
    N4["PackageHistoryQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.OwnerAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-History-206869bad329-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `History` |
| PackageHistoryQueryHandler | `Handle` |
| MembershipPackageActions | `OwnerAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackageHistoryQueryHandler
    participant P3 as MembershipPackageActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET History
    P1->>P2: Handle
    P2->>P3: OwnerAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions

Action: `Purchase`.

### Overview

Thực hiện thao tác `Purchase` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackagePurchaseCommand`.

Mỗi doanh nghiệp dùng một khuyến mãi tối đa một lần: nếu hội viên đã có giao dịch (không bị hủy) dùng khuyến mãi đó thì lần mua này không được giảm giá. Doanh nghiệp gia nhập lại mua gói như mua mới (BR79, BR80).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions` |

Body `input` — `PackagePurchaseInput`:
```json
{
  "packageVersionId": "11111111-1111-4111-8111-111111111111",
  "clientRequestId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `PackagePurchaseResult` (ví dụ):
```json
{
  "purchase": {
    "subscription": {
      "subscriptionId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "clientRequestId": "11111111-1111-4111-8111-111111111111",
      "billingInvoiceId": null,
      "status": "PENDING",
      "dueAt": "2026-11-22T09:00:00+07:00",
      "startsAt": null,
      "endsAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "operation": "PURCHASE",
      "replacedAt": null,
      "purchaseKind": null,
      "promotionId": null,
      "promotionName": null,
      "discountAmount": 100000
    },
    "packageVersion": {
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "packageId": "11111111-1111-4111-8111-111111111111",
      "version": 1,
      "name": "Ví dụ",
      "description": null,
      "aiQuestionsPerMonth": null,
      "connectionRequestsPerMonth": null,
      "meetingRequestsPerMonth": null,
      "maxOpenBusinessNeeds": null,
      "price": 100000,
      "billingCycle": "Ví dụ",
      "createdAt": "2026-11-22T09:00:00+07:00"
    }
  },
  "invoiceProvisioningStatus": "ACTIVE",
  "warnings": [
    {
      "fieldName": "Ví dụ",
      "name": "Ví dụ",
      "used": 1,
      "targetLimit": 1
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `purchase` | Trường `Purchase` của `PackagePurchaseResult` | `PackageSubscriptionView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription` | Trường `Subscription` của `PackagePurchaseResult` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PackagePurchaseResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `purchase.subscription.dueAt` | Trường `DueAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.startsAt` | Trường `StartsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.endsAt` | Trường `EndsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.operation` | Trường `Operation` của `PackagePurchaseResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `purchase.subscription.replacedAt` | Trường `ReplacedAt` của `PackagePurchaseResult`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.purchaseKind` | Trường `PurchaseKind` của `PackagePurchaseResult`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `purchase.subscription.promotionId` | Trường `PromotionId` của `PackagePurchaseResult`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.promotionName` | Trường `PromotionName` của `PackagePurchaseResult` | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.discountAmount` | Trường `DiscountAmount` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion` | Trường `PackageVersion` của `PackagePurchaseResult` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.packageVersion.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.packageId` | Trường `PackageId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.version` | Trường `Version` của `PackagePurchaseResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `purchase.packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.price` | Trường `Price` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion.billingCycle` | Trường `BillingCycle` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `invoiceProvisioningStatus` | Trường `InvoiceProvisioningStatus` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `warnings` | Trường `Warnings` của `PackagePurchaseResult` | `array<PackageChangeWarning>` | Cho phép null | Xem Validation | `[{"fieldName":"Ví dụ","name":"Ví dụ","used":1,"targetLimit":1}]` |
| `warnings[].fieldName` | Trường `FieldName` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].used` | Trường `Used` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].targetLimit` | Trường `TargetLimit` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_PACKAGE_PURCHASE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `COMPANY_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `EXISTING_MEMBERSHIP_INVOICE_REQUIRES_PAYMENT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_PURCHASE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEMBERSHIP_QUOTA_EXCEEDED` | Vượt giới hạn cho phép của thao tác. |
| 409 | `OVERLAPPING_PACKAGE_TERMS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_CHANGE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_OFFER_NOT_AVAILABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PENDING_PACKAGE_PURCHASE_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PURCHASE_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `RENEWAL_PREVIEW_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `SCHEDULED_PACKAGE_PURCHASE_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `USE_RENEWAL_OR_CHANGE_PLAN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 422 | `PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagePurchasesController-Purchase-3d48ea0251a6-activity.svg)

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
    N3["MembershipPackagePurchasesController.Purchase"]
    N2 --> N3
    N4["PackagePurchaseCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.PurchaseCoreAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-Purchase-3d48ea0251a6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `Purchase` |
| PackagePurchaseCommandHandler | `Handle` |
| MembershipPackageActions | `PurchaseCoreAsync` |
| MembershipPromotionActions | `CountAsync` |
| CompanyStore | `CountAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackagePurchaseCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as MembershipPromotionActions
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: POST Purchase
    P1->>P2: Handle
    P2->>P3: PurchaseCoreAsync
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

## 8. POST /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/billing-invoice/retry

Action: `Retry`.

### Overview

Thực hiện thao tác `Retry` của `MembershipPackagePurchasesController`. Luồng được xử lý bởi `PackageRetryCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/billing-invoice/retry` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/billing-invoice/retry` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/billing-invoice/retry` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/memberships/11111111-1111-4111-8111-111111111111/package-subscriptions/11111111-1111-4111-8111-111111111111/billing-invoice/retry HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/billing-invoice/retry` |
| `membershipId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/billing-invoice/retry` |
| `subscriptionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/billing-invoice/retry` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PackagePurchaseResult` (ví dụ):
```json
{
  "purchase": {
    "subscription": {
      "subscriptionId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "clientRequestId": "11111111-1111-4111-8111-111111111111",
      "billingInvoiceId": null,
      "status": "PENDING",
      "dueAt": "2026-11-22T09:00:00+07:00",
      "startsAt": null,
      "endsAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "operation": "PURCHASE",
      "replacedAt": null,
      "purchaseKind": null,
      "promotionId": null,
      "promotionName": null,
      "discountAmount": 100000
    },
    "packageVersion": {
      "packageVersionId": "11111111-1111-4111-8111-111111111111",
      "packageId": "11111111-1111-4111-8111-111111111111",
      "version": 1,
      "name": "Ví dụ",
      "description": null,
      "aiQuestionsPerMonth": null,
      "connectionRequestsPerMonth": null,
      "meetingRequestsPerMonth": null,
      "maxOpenBusinessNeeds": null,
      "price": 100000,
      "billingCycle": "Ví dụ",
      "createdAt": "2026-11-22T09:00:00+07:00"
    }
  },
  "invoiceProvisioningStatus": "ACTIVE",
  "warnings": [
    {
      "fieldName": "Ví dụ",
      "name": "Ví dụ",
      "used": 1,
      "targetLimit": 1
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `purchase` | Trường `Purchase` của `PackagePurchaseResult` | `PackageSubscriptionView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription` | Trường `Subscription` của `PackagePurchaseResult` | `MembershipPackageSubscription` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.subscription.subscriptionId` | ID đăng ký | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.subscription.billingInvoiceId` | Trường `BillingInvoiceId` của `PackagePurchaseResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PAID`, `VOID` | `"PENDING"` |
| `purchase.subscription.dueAt` | Trường `DueAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.startsAt` | Trường `StartsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.endsAt` | Trường `EndsAt` của `PackagePurchaseResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `purchase.subscription.operation` | Trường `Operation` của `PackagePurchaseResult` | `enum (string)` | Không nullable theo kiểu | Giá trị: `PURCHASE`, `RENEW`, `CHANGE_PLAN` | `"PURCHASE"` |
| `purchase.subscription.replacedAt` | Trường `ReplacedAt` của `PackagePurchaseResult`. Early end accepted by the buyer; the original paid dates and invoice remain unchanged. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.purchaseKind` | Trường `PurchaseKind` của `PackagePurchaseResult`. NEW_PURCHASE or RENEWAL; null on purchases made before promotions existed. | `enum (string)` | Cho phép null | Giá trị: `NEW_PURCHASE`, `RENEWAL` | `null` |
| `purchase.subscription.promotionId` | Trường `PromotionId` của `PackagePurchaseResult`. Promotion applied at purchase, its name and the money taken off the version price (0 when none). | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.promotionName` | Trường `PromotionName` của `PackagePurchaseResult` | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.subscription.discountAmount` | Trường `DiscountAmount` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion` | Trường `PackageVersion` của `PackagePurchaseResult` | `MembershipPackageVersion` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `purchase.packageVersion.packageVersionId` | Trường `PackageVersionId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.packageId` | Trường `PackageId` của `PackagePurchaseResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `purchase.packageVersion.version` | Trường `Version` của `PackagePurchaseResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `purchase.packageVersion.name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.aiQuestionsPerMonth` | Trường `AiQuestionsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.connectionRequestsPerMonth` | Trường `ConnectionRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.meetingRequestsPerMonth` | Trường `MeetingRequestsPerMonth` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.maxOpenBusinessNeeds` | Trường `MaxOpenBusinessNeeds` của `PackagePurchaseResult` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `purchase.packageVersion.price` | Trường `Price` của `PackagePurchaseResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `100000` |
| `purchase.packageVersion.billingCycle` | Trường `BillingCycle` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `purchase.packageVersion.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `invoiceProvisioningStatus` | Trường `InvoiceProvisioningStatus` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `warnings` | Trường `Warnings` của `PackagePurchaseResult` | `array<PackageChangeWarning>` | Cho phép null | Xem Validation | `[{"fieldName":"Ví dụ","name":"Ví dụ","used":1,"targetLimit":1}]` |
| `warnings[].fieldName` | Trường `FieldName` của `PackagePurchaseResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `warnings[].used` | Trường `Used` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `warnings[].targetLimit` | Trường `TargetLimit` của `PackagePurchaseResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `BILLING_REQUEST_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MEMBERSHIP_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PACKAGE_SUBSCRIPTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_CORRELATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BILLING_OBLIGATION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_PURCHASE_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PACKAGE_VERSION_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `BILLING_RULE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_FAILED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_CONTRACT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `BILLING_DEPENDENCY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "BILLING_REQUEST_REJECTED",
  "code": "BILLING_REQUEST_REJECTED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MembershipPackagePurchasesController-Retry-be4ca1b074d6-activity.svg)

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
    N3["MembershipPackagePurchasesController.Retry"]
    N2 --> N3
    N4["PackageRetryCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipPackageActions.OwnerAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/MembershipPackagePurchasesController-Retry-be4ca1b074d6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MembershipPackagePurchasesController | `Retry` |
| PackageRetryCommandHandler | `Handle` |
| MembershipPackageActions | `OwnerAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MembershipPackagePurchasesController
    participant P2 as PackageRetryCommandHandler
    participant P3 as MembershipPackageActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Retry
    P1->>P2: Handle
    P2->>P3: OwnerAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
