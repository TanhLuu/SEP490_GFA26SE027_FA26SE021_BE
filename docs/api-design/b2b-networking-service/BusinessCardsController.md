# BusinessCardsController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `BusinessCardsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/b2b/business-cards/personal` | `Personal` | [Chi tiết](#1-get-apicompaniescompanyidb2bbusiness-cardspersonal) |
| 2 | `POST` | `/api/companies/{companyId}/b2b/business-cards/connection-requests` | `CreateRequest` | [Chi tiết](#2-post-apicompaniescompanyidb2bbusiness-cardsconnection-requests) |

## 1. GET /api/companies/{companyId}/b2b/business-cards/personal

Action: `Personal`.

### Overview

Đọc/tra cứu thao tác `Personal` của `BusinessCardsController`. Luồng được xử lý bởi `GetPersonalBusinessCardQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/business-cards/personal` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/business-cards/personal` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/business-cards/personal` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/business-cards/personal HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/business-cards/personal` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PersonalBusinessCardView` (ví dụ):
```json
{
  "details": {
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
  },
  "qrData": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `details` | Trường `Details` của `PersonalBusinessCardView` | `BusinessCardDetails` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `details.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `details.companyDisplayName` | Trường `CompanyDisplayName` của `PersonalBusinessCardView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `details.representativeName` | Trường `RepresentativeName` của `PersonalBusinessCardView` | `string` | Cho phép null | Xem Validation | `null` |
| `details.legalName` | Trường `LegalName` của `PersonalBusinessCardView` | `string` | Cho phép null | Xem Validation | `null` |
| `details.taxId` | Trường `TaxId` của `PersonalBusinessCardView` | `string` | Cho phép null | Xem Validation | `null` |
| `details.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `details.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `details.phone` | Trường `Phone` của `PersonalBusinessCardView` | `string` | Cho phép null | Xem Validation | `null` |
| `details.address` | Trường `Address` của `PersonalBusinessCardView` | `string` | Cho phép null | Xem Validation | `null` |
| `details.foundedDate` | Trường `FoundedDate` của `PersonalBusinessCardView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `details.verified` | Trường `Verified` của `PersonalBusinessCardView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `details.industries` | Trường `Industries` của `PersonalBusinessCardView` | `array<BusinessCardIndustry>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","name":"Ví dụ"}]` |
| `details.industries[].industryId` | Trường `IndustryId` của `PersonalBusinessCardView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `details.industries[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `qrData` | Trường `QrData` của `PersonalBusinessCardView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `BUSINESS_CARD_QR_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `INTEGRATION_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `PROJECTION_CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROJECTION_CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROJECTION_EVENT_ID_COLLISION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `COMPANY_INVALID_SNAPSHOT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `COMPANY_INVALID_SNAPSHOT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_AUTHORITY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_AUTHORITY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_REPRESENTATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_COMPANY",
  "code": "INVALID_COMPANY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/BusinessCardsController-Personal-b9143ea104ae-activity.svg)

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
    N3["BusinessCardsController.Personal"]
    N2 --> N3
    N4["GetPersonalBusinessCardQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["CompanyAuthority.RefreshAsync"]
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

![Sequence Diagram](diagrams/BusinessCardsController-Personal-b9143ea104ae-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessCardsController | `Personal` |
| GetPersonalBusinessCardQueryHandler | `Handle` |
| CompanyAuthority | `RefreshAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessCardsController
    participant P2 as GetPersonalBusinessCardQueryHandler
    participant P3 as CompanyAuthority
    participant P4 as PostgreSQL
    P0->>P1: GET Personal
    P1->>P2: Handle
    P2->>P3: RefreshAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/companies/{companyId}/b2b/business-cards/connection-requests

Action: `CreateRequest`.

### Overview

Thực hiện thao tác `CreateRequest` của `BusinessCardsController`. Luồng được xử lý bởi `RequestConnectionFromBusinessCardCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/business-cards/connection-requests` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/business-cards/connection-requests` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/business-cards/connection-requests` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/business-cards/connection-requests HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/business-cards/connection-requests` |

Body `input` — `RequestBusinessCardConnectionInput`:
```json
{
  "qrData": "Ví dụ",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `qrData` | Trường `QrData` của `RequestBusinessCardConnectionInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `reason` | Trường `Reason` của `RequestBusinessCardConnectionInput` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `ConnectionView` (ví dụ):
```json
{
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "companyAId": "11111111-1111-4111-8111-111111111111",
  "companyBId": "11111111-1111-4111-8111-111111111111",
  "requestedByCompanyId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "requestedAt": "2026-11-22T09:00:00+07:00",
  "connectedAt": null,
  "closedAt": null,
  "version": 1,
  "blockedByCompanyId": null,
  "companyAName": null,
  "companyBName": null,
  "partnerIndustries": [
    {
      "industryId": "11111111-1111-4111-8111-111111111111",
      "industryName": "Ví dụ"
    }
  ],
  "tenantIds": [
    "11111111-1111-4111-8111-111111111111"
  ],
  "requestMessage": null,
  "lastMessageAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `connectionId` | Trường `ConnectionId` của `ConnectionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyAId` | Trường `CompanyAId` của `ConnectionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyBId` | Trường `CompanyBId` của `ConnectionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `requestedByCompanyId` | Trường `RequestedByCompanyId` của `ConnectionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `requestedAt` | Trường `RequestedAt` của `ConnectionView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `connectedAt` | Trường `ConnectedAt` của `ConnectionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `ConnectionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `ConnectionView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `blockedByCompanyId` | Trường `BlockedByCompanyId` của `ConnectionView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `companyAName` | Trường `CompanyAName` của `ConnectionView` | `string` | Cho phép null | Xem Validation | `null` |
| `companyBName` | Trường `CompanyBName` của `ConnectionView` | `string` | Cho phép null | Xem Validation | `null` |
| `partnerIndustries` | Trường `PartnerIndustries` của `ConnectionView` | `array<IndustryView>` | Cho phép null | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `partnerIndustries[].industryId` | Trường `IndustryId` của `ConnectionView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `partnerIndustries[].industryName` | Trường `IndustryName` của `ConnectionView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantIds` | Trường `TenantIds` của `ConnectionView` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `requestMessage` | Trường `RequestMessage` của `ConnectionView` | `string` | Cho phép null | Xem Validation | `null` |
| `lastMessageAt` | Trường `LastMessageAt` của `ConnectionView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANIES_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `B2B_PACKAGE_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ELIGIBLE_TARGET_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `EVENT_CONTEXT_PROOF_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SAME_TENANT_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `BUSINESS_CARD_QR_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_CARD_QR_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `BUSINESS_CARD_QR_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_CONTEXT_NOT_VISIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `CONNECTION_CONTEXT_NOT_VISIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INTRODUCTION_CONTEXT_NOT_VISIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_PAIR_ALREADY_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INTEGRATION_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `PROJECTION_CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROJECTION_CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PROJECTION_EVENT_ID_COLLISION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BUSINESS_CARD_PROFILE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `COMPANY_INVALID_SNAPSHOT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `COMPANY_INVALID_SNAPSHOT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVENT_CONNECTION_CONTEXT_VERIFICATION_DEFERRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_AUTHORITY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REOPEN_POLICY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REOPEN_POLICY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_RETRY_COOLDOWN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_CONTEXT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_CONTEXT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_PAIR` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_COMPANY",
  "code": "INVALID_COMPANY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/BusinessCardsController-CreateRequest-0d75d872dae3-activity.svg)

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
    N3["BusinessCardsController.CreateRequest"]
    N2 --> N3
    N4["RequestConnectionFromBusinessCardCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RequestConnectionCommandHandler.Handle"]
    N5 --> N6
    N7["ConnectionRequestActions.RequestAsync"]
    N6 --> N7
    N8["ConnectionContextValidator.EligibleAsync"]
    N7 --> N8
    N9["BusinessNeedStore.IsCompanyActiveAsync"]
    N8 --> N9
    N10["PostgreSQL"]
    N9 --> N10
    N11["Trả HTTP 200"]
    N10 --> N11
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N11 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/BusinessCardsController-CreateRequest-0d75d872dae3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| BusinessCardsController | `CreateRequest` |
| RequestConnectionFromBusinessCardCommandHandler | `Handle` |
| RequestConnectionCommandHandler | `Handle` |
| ConnectionRequestActions | `RequestAsync` |
| ConnectionContextValidator | `EligibleAsync` |
| BusinessNeedStore | `IsCompanyActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as BusinessCardsController
    participant P2 as RequestConnectionFromBusinessCardCommandHandler
    participant P3 as RequestConnectionCommandHandler
    participant P4 as ConnectionRequestActions
    participant P5 as ConnectionContextValidator
    participant P6 as BusinessNeedStore
    participant P7 as PostgreSQL
    P0->>P1: POST CreateRequest
    P1->>P2: Handle
    P2->>P3: Handle
    P3->>P4: RequestAsync
    P4->>P5: EligibleAsync
    P5->>P6: IsCompanyActiveAsync
    P6->>P7: Truy vấn / lưu theo method source
    P6-->>P5: Trả kết quả / lỗi
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
