# AdminBusinessRegistrationsController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `AdminBusinessRegistrationsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/business-registrations` | `List` | [Chi tiết](#1-get-apiadminbusiness-registrations) |
| 2 | `GET` | `/api/admin/business-registrations/{registrationId}` | `Get` | [Chi tiết](#2-get-apiadminbusiness-registrationsregistrationid) |
| 3 | `GET` | `/api/admin/business-registrations/{registrationId}/history` | `History` | [Chi tiết](#3-get-apiadminbusiness-registrationsregistrationidhistory) |
| 4 | `GET` | `/api/admin/business-registrations/{registrationId}/documents` | `Documents` | [Chi tiết](#4-get-apiadminbusiness-registrationsregistrationiddocuments) |
| 5 | `POST` | `/api/admin/business-registrations/{registrationId}/request-more-info` | `MoreInfo` | [Chi tiết](#5-post-apiadminbusiness-registrationsregistrationidrequest-more-info) |
| 6 | `POST` | `/api/admin/business-registrations/{registrationId}/approve` | `Approve` | [Chi tiết](#6-post-apiadminbusiness-registrationsregistrationidapprove) |
| 7 | `POST` | `/api/admin/business-registrations/{registrationId}/cancel` | `Cancel` | [Chi tiết](#7-post-apiadminbusiness-registrationsregistrationidcancel) |

Luồng tổng thể: [Vòng đời hồ sơ doanh nghiệp](../../nghiep-vu/VONG-DOI-HO-SO-DOANH-NGHIEP.md).

## 1. GET /api/admin/business-registrations

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `AdminBusinessRegistrationsController`. Luồng được xử lý bởi `ListRegistrationsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/business-registrations` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/business-registrations` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |
| `INVALID_PAGINATION` |

### Request sample

```http
GET /api/admin/business-registrations?page=1&pageSize=20 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `status` | query | `enum (string)` | Default: `null` | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `CANCELLED` |
| `search` | query | `string` | Default: `null` | Đúng mã số thuế, hoặc một phần tên doanh nghiệp. Có `search` mà không có `status` thì tìm ở mọi trạng thái, kể cả bản nháp; không có cả hai thì chỉ trả hồ sơ đang chờ xử lý |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `reviewOverdue` | query | `boolean` | Default: `false` | `true`: chỉ hồ sơ `SUBMITTED` đã chờ duyệt quá 7 ngày kể từ lần nộp gần nhất |

Hồ sơ chờ duyệt đứng trước, chờ lâu nhất ở trên cùng.

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `RegistrationPage` (ví dụ):
```json
{
  "items": [
    {
      "registrationId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "legalName": "Ví dụ",
      "displayName": "Ví dụ",
      "taxId": "0100109106",
      "status": "APPROVED",
      "submittedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "lastSubmittedAt": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "total": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<RegistrationItem>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].registrationId` | Trường `RegistrationId` của `RegistrationPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].legalName` | Trường `LegalName` của `RegistrationPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].taxId` | Mã số thuế | `string` | Không nullable theo kiểu | Xem Validation | `"0100109106"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `CANCELLED` | `"APPROVED"` |
| `items[].submittedAt` | Lần nộp đầu tiên | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].lastSubmittedAt` | Lần nộp gần nhất; mốc tính 7 ngày chờ duyệt | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `RegistrationPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_PAGINATION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SEARCH` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_STATUS` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/AdminBusinessRegistrationsController-List-076e5e73b6b2-activity.svg)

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
    N3["AdminBusinessRegistrationsController.List"]
    N2 --> N3
    N4["ListRegistrationsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationStore.RegistrationsAsync"]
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

![Sequence Diagram](diagrams/AdminBusinessRegistrationsController-List-076e5e73b6b2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminBusinessRegistrationsController | `List` |
| ListRegistrationsQueryHandler | `Handle` |
| RegistrationStore | `RegistrationsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminBusinessRegistrationsController
    participant P2 as ListRegistrationsQueryHandler
    participant P3 as RegistrationStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: RegistrationsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/admin/business-registrations/{registrationId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `AdminBusinessRegistrationsController`. Luồng được xử lý bởi `GetRegistrationQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/business-registrations/{registrationId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/business-registrations/{registrationId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations/{registrationId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/business-registrations/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/business-registrations/{registrationId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `RegistrationView` (ví dụ):
```json
{
  "registration": {
    "registrationId": "11111111-1111-4111-8111-111111111111",
    "applicantAccountId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "submittedAt": null,
    "reviewedByAccountId": null,
    "reviewedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "company": {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "taxId": "Ví dụ",
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "email": null,
    "phone": null,
    "address": null,
    "status": "ACTIVE",
    "foundedDate": null,
    "description": null,
    "logoObjectKey": null,
    "publicShowDescription": false,
    "publicShowFoundedDate": false,
    "publicShowEmail": false,
    "publicShowPhone": false,
    "publicShowAddress": false,
    "publicShowRepresentative": false,
    "verifiedAt": null,
    "statusReason": null,
    "statusChangedAt": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "industries": [
    {
      "industryId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ],
  "documentChecklist": {
    "types": [
      {
        "documentTypeId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "description": null,
        "status": "ACTIVE",
        "isRequired": false,
        "forBusiness": false,
        "forAssociation": false,
        "requiredForAssociation": false,
        "version": 1
      }
    ],
    "missingTypes": [
      {
        "code": "EXAMPLE",
        "name": "Ví dụ"
      }
    ],
    "isComplete": false
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registration` | Trường `Registration` của `RegistrationView` | `BusinessRegistration` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `registration.registrationId` | Trường `RegistrationId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.applicantAccountId` | Trường `ApplicantAccountId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `CANCELLED` | `"APPROVED"` |
| `registration.submittedAt` | Trường `SubmittedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registration.reviewedByAccountId` | Trường `ReviewedByAccountId` của `RegistrationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `registration.reviewedAt` | Trường `ReviewedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registration.decisionReason` | Trường `DecisionReason` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `registration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `registration.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `registration.version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `company` | Trường `Company` của `RegistrationView` | `Company` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.taxId` | Trường `TaxId` của `RegistrationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.legalName` | Trường `LegalName` của `RegistrationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `company.phone` | Trường `Phone` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.address` | Trường `Address` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `company.foundedDate` | Trường `FoundedDate` của `RegistrationView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `company.logoObjectKey` | Trường `LogoObjectKey` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.publicShowDescription` | Trường `PublicShowDescription` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowFoundedDate` | Trường `PublicShowFoundedDate` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowEmail` | Trường `PublicShowEmail` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowPhone` | Trường `PublicShowPhone` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowAddress` | Trường `PublicShowAddress` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowRepresentative` | Trường `PublicShowRepresentative` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.verifiedAt` | Trường `VerifiedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `company.statusReason` | Trường `StatusReason` của `RegistrationView`. Reason the platform gave for the current status (suspension or restoration), when and by whom. | `string` | Cho phép null | Xem Validation | `null` |
| `company.statusChangedAt` | Trường `StatusChangedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `company.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `company.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `company.version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `industries` | Trường `Industries` của `RegistrationView` | `array<IndustryView>` | Cho phép null | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ"}]` |
| `industries[].industryId` | Trường `IndustryId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `industries[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `industries[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist` | Trường `DocumentChecklist` của `RegistrationView` | `RegistrationDocumentChecklist` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `documentChecklist.types` | Trường `Types` của `RegistrationView` | `array<RegistrationDocumentType>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `documentChecklist.types[].documentTypeId` | Trường `DocumentTypeId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documentChecklist.types[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `documentChecklist.types[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist.types[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `documentChecklist.types[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `documentChecklist.types[].isRequired` | Trường `IsRequired` của `RegistrationView`. Required in the business registration (only meaningful while the type is shown to businesses). | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].forBusiness` | Trường `ForBusiness` của `RegistrationView`. Shown in the business registration and verification flows. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].forAssociation` | Trường `ForAssociation` của `RegistrationView`. Shown in the association legal dossier and change requests (read by Platform & Tenant). | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].requiredForAssociation` | Trường `RequiredForAssociation` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `documentChecklist.missingTypes` | Trường `MissingTypes` của `RegistrationView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `documentChecklist.missingTypes[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `documentChecklist.missingTypes[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist.isComplete` | Trường `IsComplete` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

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
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/AdminBusinessRegistrationsController-Get-b7434af9316b-activity.svg)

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
    N3["AdminBusinessRegistrationsController.Get"]
    N2 --> N3
    N4["GetRegistrationQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.ViewAsync"]
    N5 --> N6
    N7["DocumentEvidence.ChecklistAsync"]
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

![Sequence Diagram](diagrams/AdminBusinessRegistrationsController-Get-b7434af9316b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminBusinessRegistrationsController | `Get` |
| GetRegistrationQueryHandler | `Handle` |
| RegistrationActions | `ViewAsync` |
| DocumentEvidence | `ChecklistAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminBusinessRegistrationsController
    participant P2 as GetRegistrationQueryHandler
    participant P3 as RegistrationActions
    participant P4 as DocumentEvidence
    participant P5 as CompanyStore
    participant P6 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: ChecklistAsync
    P4->>P5: ListAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/admin/business-registrations/{registrationId}/history

Action: `History`.

### Overview

Đọc/tra cứu thao tác `History` của `AdminBusinessRegistrationsController`. Luồng được xử lý bởi `GetRegistrationHistoryQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/business-registrations/{registrationId:guid}/history` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/business-registrations/{registrationId}/history` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations/{registrationId}/history` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/business-registrations/11111111-1111-4111-8111-111111111111/history HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/business-registrations/{registrationId:guid}/history` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<BusinessRegistrationHistoryView>` (ví dụ):
```json
[
  {
    "historyId": "11111111-1111-4111-8111-111111111111",
    "registrationId": "11111111-1111-4111-8111-111111111111",
    "fromStatus": null,
    "toStatus": "APPROVED",
    "reason": null,
    "changedByAccountId": null,
    "changedAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].historyId` | Trường `HistoryId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].registrationId` | Trường `RegistrationId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].fromStatus` | Trường `FromStatus` của `IReadOnlyList` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `CANCELLED` | `null` |
| `[].toStatus` | Trường `ToStatus` của `IReadOnlyList` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `CANCELLED` | `"APPROVED"` |
| `[].reason` | Trường `Reason` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].changedByAccountId` | Trường `ChangedByAccountId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].changedAt` | Trường `ChangedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/AdminBusinessRegistrationsController-History-4b15db8ec227-activity.svg)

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
    N3["AdminBusinessRegistrationsController.History"]
    N2 --> N3
    N4["GetRegistrationHistoryQueryHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.LoadAsync"]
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

![Sequence Diagram](diagrams/AdminBusinessRegistrationsController-History-4b15db8ec227-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminBusinessRegistrationsController | `History` |
| GetRegistrationHistoryQueryHandler | `HandleCoreAsync` |
| RegistrationActions | `LoadAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminBusinessRegistrationsController
    participant P2 as GetRegistrationHistoryQueryHandler
    participant P3 as RegistrationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET History
    P1->>P2: HandleCoreAsync
    P2->>P3: LoadAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/admin/business-registrations/{registrationId}/documents

Action: `Documents`.

### Overview

Đọc/tra cứu thao tác `Documents` của `AdminBusinessRegistrationsController`. Luồng được xử lý bởi `GetRegistrationDocumentsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/business-registrations/{registrationId:guid}/documents` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/business-registrations/{registrationId}/documents` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations/{registrationId}/documents` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/business-registrations/11111111-1111-4111-8111-111111111111/documents HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/business-registrations/{registrationId:guid}/documents` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<RegistrationDocumentView>` (ví dụ):
```json
[
  {
    "documentId": "11111111-1111-4111-8111-111111111111",
    "documentType": "Ví dụ",
    "documentTypeName": "Ví dụ",
    "isRequired": false,
    "fileName": "Ví dụ",
    "contentType": "Ví dụ",
    "uploadedAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].documentId` | Trường `DocumentId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].documentType` | Trường `DocumentType` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].documentTypeName` | Trường `DocumentTypeName` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].isRequired` | Trường `IsRequired` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].contentType` | Trường `ContentType` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].uploadedAt` | Trường `UploadedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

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
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `DOCUMENT_TYPE_CATALOG_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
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

![Activity Diagram](diagrams/AdminBusinessRegistrationsController-Documents-9affb5933d69-activity.svg)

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
    N3["AdminBusinessRegistrationsController.Documents"]
    N2 --> N3
    N4["GetRegistrationDocumentsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.LoadAsync"]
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

![Sequence Diagram](diagrams/AdminBusinessRegistrationsController-Documents-9affb5933d69-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminBusinessRegistrationsController | `Documents` |
| GetRegistrationDocumentsQueryHandler | `Handle` |
| RegistrationActions | `LoadAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminBusinessRegistrationsController
    participant P2 as GetRegistrationDocumentsQueryHandler
    participant P3 as RegistrationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Documents
    P1->>P2: Handle
    P2->>P3: LoadAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/admin/business-registrations/{registrationId}/request-more-info

Action: `MoreInfo`.

### Overview

Thực hiện thao tác `MoreInfo` của `AdminBusinessRegistrationsController`. Luồng được xử lý bởi `TransitionRegistrationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/business-registrations/{registrationId:guid}/request-more-info` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/business-registrations/{registrationId}/request-more-info` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations/{registrationId}/request-more-info` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
POST /api/admin/business-registrations/11111111-1111-4111-8111-111111111111/request-more-info HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/business-registrations/{registrationId:guid}/request-more-info` |

Body `input` — `ReviewCommand`:
```json
{
  "reason": null,
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Trường `Reason` của `ReviewCommand` | `string` | Cho phép null | Tối đa 2000 ký tự/phần tử | `null` |
| `version` | Trường `Version` của `ReviewCommand` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

### Response sample

Schema `RegistrationView` (ví dụ):
```json
{
  "registration": {
    "registrationId": "11111111-1111-4111-8111-111111111111",
    "applicantAccountId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "submittedAt": null,
    "reviewedByAccountId": null,
    "reviewedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "company": {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "taxId": "Ví dụ",
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "email": null,
    "phone": null,
    "address": null,
    "status": "ACTIVE",
    "foundedDate": null,
    "description": null,
    "logoObjectKey": null,
    "publicShowDescription": false,
    "publicShowFoundedDate": false,
    "publicShowEmail": false,
    "publicShowPhone": false,
    "publicShowAddress": false,
    "publicShowRepresentative": false,
    "verifiedAt": null,
    "statusReason": null,
    "statusChangedAt": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "industries": [
    {
      "industryId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ],
  "documentChecklist": {
    "types": [
      {
        "documentTypeId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "description": null,
        "status": "ACTIVE",
        "isRequired": false,
        "forBusiness": false,
        "forAssociation": false,
        "requiredForAssociation": false,
        "version": 1
      }
    ],
    "missingTypes": [
      {
        "code": "EXAMPLE",
        "name": "Ví dụ"
      }
    ],
    "isComplete": false
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registration` | Trường `Registration` của `RegistrationView` | `BusinessRegistration` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `registration.registrationId` | Trường `RegistrationId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.applicantAccountId` | Trường `ApplicantAccountId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `CANCELLED` | `"APPROVED"` |
| `registration.submittedAt` | Trường `SubmittedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registration.reviewedByAccountId` | Trường `ReviewedByAccountId` của `RegistrationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `registration.reviewedAt` | Trường `ReviewedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registration.decisionReason` | Trường `DecisionReason` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `registration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `registration.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `registration.version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `company` | Trường `Company` của `RegistrationView` | `Company` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.taxId` | Trường `TaxId` của `RegistrationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.legalName` | Trường `LegalName` của `RegistrationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `company.phone` | Trường `Phone` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.address` | Trường `Address` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `company.foundedDate` | Trường `FoundedDate` của `RegistrationView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `company.logoObjectKey` | Trường `LogoObjectKey` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.publicShowDescription` | Trường `PublicShowDescription` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowFoundedDate` | Trường `PublicShowFoundedDate` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowEmail` | Trường `PublicShowEmail` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowPhone` | Trường `PublicShowPhone` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowAddress` | Trường `PublicShowAddress` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowRepresentative` | Trường `PublicShowRepresentative` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.verifiedAt` | Trường `VerifiedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `company.statusReason` | Trường `StatusReason` của `RegistrationView`. Reason the platform gave for the current status (suspension or restoration), when and by whom. | `string` | Cho phép null | Xem Validation | `null` |
| `company.statusChangedAt` | Trường `StatusChangedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `company.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `company.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `company.version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `industries` | Trường `Industries` của `RegistrationView` | `array<IndustryView>` | Cho phép null | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ"}]` |
| `industries[].industryId` | Trường `IndustryId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `industries[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `industries[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist` | Trường `DocumentChecklist` của `RegistrationView` | `RegistrationDocumentChecklist` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `documentChecklist.types` | Trường `Types` của `RegistrationView` | `array<RegistrationDocumentType>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `documentChecklist.types[].documentTypeId` | Trường `DocumentTypeId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documentChecklist.types[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `documentChecklist.types[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist.types[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `documentChecklist.types[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `documentChecklist.types[].isRequired` | Trường `IsRequired` của `RegistrationView`. Required in the business registration (only meaningful while the type is shown to businesses). | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].forBusiness` | Trường `ForBusiness` của `RegistrationView`. Shown in the business registration and verification flows. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].forAssociation` | Trường `ForAssociation` của `RegistrationView`. Shown in the association legal dossier and change requests (read by Platform & Tenant). | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].requiredForAssociation` | Trường `RequiredForAssociation` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `documentChecklist.missingTypes` | Trường `MissingTypes` của `RegistrationView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `documentChecklist.missingTypes[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `documentChecklist.missingTypes[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist.isComplete` | Trường `IsComplete` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `COMPANY_EMAIL_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `COMPANY_LOGO_REFERENCE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_PHONE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `REGISTRATION_DOCUMENTS_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `REGISTRATION_SUPPLEMENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_COMPANY_STATE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_REGISTRATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_REGISTRATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "COMPANY_EMAIL_INVALID",
  "code": "COMPANY_EMAIL_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminBusinessRegistrationsController-MoreInfo-6cb92ae7b95c-activity.svg)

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
    N3["AdminBusinessRegistrationsController.MoreInfo"]
    N2 --> N3
    N4["TransitionRegistrationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["DocumentEvidence.ChecklistAsync"]
    N5 --> N6
    N7["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/AdminBusinessRegistrationsController-MoreInfo-6cb92ae7b95c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminBusinessRegistrationsController | `MoreInfo` |
| TransitionRegistrationCommandHandler | `Handle` |
| DocumentEvidence | `ChecklistAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminBusinessRegistrationsController
    participant P2 as TransitionRegistrationCommandHandler
    participant P3 as DocumentEvidence
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST MoreInfo
    P1->>P2: Handle
    P2->>P3: ChecklistAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/admin/business-registrations/{registrationId}/approve

Action: `Approve`.

### Overview

Thực hiện thao tác `Approve` của `AdminBusinessRegistrationsController`. Luồng được xử lý bởi `TransitionRegistrationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/business-registrations/{registrationId:guid}/approve` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/business-registrations/{registrationId}/approve` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations/{registrationId}/approve` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 65536 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
POST /api/admin/business-registrations/11111111-1111-4111-8111-111111111111/approve HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `registrationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/business-registrations/{registrationId:guid}/approve` |

Body `input` — `VersionCommand`:
```json
{
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `VersionCommand` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

### Response sample

Schema `RegistrationView` (ví dụ):
```json
{
  "registration": {
    "registrationId": "11111111-1111-4111-8111-111111111111",
    "applicantAccountId": "11111111-1111-4111-8111-111111111111",
    "companyId": "11111111-1111-4111-8111-111111111111",
    "status": "APPROVED",
    "submittedAt": null,
    "reviewedByAccountId": null,
    "reviewedAt": null,
    "decisionReason": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "company": {
    "companyId": "11111111-1111-4111-8111-111111111111",
    "taxId": "Ví dụ",
    "legalName": "Ví dụ",
    "displayName": "Ví dụ",
    "email": null,
    "phone": null,
    "address": null,
    "status": "ACTIVE",
    "foundedDate": null,
    "description": null,
    "logoObjectKey": null,
    "publicShowDescription": false,
    "publicShowFoundedDate": false,
    "publicShowEmail": false,
    "publicShowPhone": false,
    "publicShowAddress": false,
    "publicShowRepresentative": false,
    "verifiedAt": null,
    "statusReason": null,
    "statusChangedAt": null,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "industries": [
    {
      "industryId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ"
    }
  ],
  "documentChecklist": {
    "types": [
      {
        "documentTypeId": "11111111-1111-4111-8111-111111111111",
        "code": "EXAMPLE",
        "name": "Ví dụ",
        "description": null,
        "status": "ACTIVE",
        "isRequired": false,
        "forBusiness": false,
        "forAssociation": false,
        "requiredForAssociation": false,
        "version": 1
      }
    ],
    "missingTypes": [
      {
        "code": "EXAMPLE",
        "name": "Ví dụ"
      }
    ],
    "isComplete": false
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `registration` | Trường `Registration` của `RegistrationView` | `BusinessRegistration` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `registration.registrationId` | Trường `RegistrationId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.applicantAccountId` | Trường `ApplicantAccountId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registration.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `CANCELLED` | `"APPROVED"` |
| `registration.submittedAt` | Trường `SubmittedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registration.reviewedByAccountId` | Trường `ReviewedByAccountId` của `RegistrationView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `registration.reviewedAt` | Trường `ReviewedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `registration.decisionReason` | Trường `DecisionReason` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `registration.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `registration.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `registration.version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `company` | Trường `Company` của `RegistrationView` | `Company` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `company.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `company.taxId` | Trường `TaxId` của `RegistrationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.legalName` | Trường `LegalName` của `RegistrationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `company.email` | Địa chỉ email | `string` | Cho phép null | Xem Validation | `null` |
| `company.phone` | Trường `Phone` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.address` | Trường `Address` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DEACTIVATED` | `"ACTIVE"` |
| `company.foundedDate` | Trường `FoundedDate` của `RegistrationView` | `string (yyyy-MM-dd)` | Cho phép null | Xem Validation | `null` |
| `company.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `company.logoObjectKey` | Trường `LogoObjectKey` của `RegistrationView` | `string` | Cho phép null | Xem Validation | `null` |
| `company.publicShowDescription` | Trường `PublicShowDescription` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowFoundedDate` | Trường `PublicShowFoundedDate` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowEmail` | Trường `PublicShowEmail` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowPhone` | Trường `PublicShowPhone` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowAddress` | Trường `PublicShowAddress` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.publicShowRepresentative` | Trường `PublicShowRepresentative` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `company.verifiedAt` | Trường `VerifiedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `company.statusReason` | Trường `StatusReason` của `RegistrationView`. Reason the platform gave for the current status (suspension or restoration), when and by whom. | `string` | Cho phép null | Xem Validation | `null` |
| `company.statusChangedAt` | Trường `StatusChangedAt` của `RegistrationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `company.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `company.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `company.version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `industries` | Trường `Industries` của `RegistrationView` | `array<IndustryView>` | Cho phép null | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","code":"EXAMPLE","name":"Ví dụ"}]` |
| `industries[].industryId` | Trường `IndustryId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `industries[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `industries[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist` | Trường `DocumentChecklist` của `RegistrationView` | `RegistrationDocumentChecklist` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `documentChecklist.types` | Trường `Types` của `RegistrationView` | `array<RegistrationDocumentType>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `documentChecklist.types[].documentTypeId` | Trường `DocumentTypeId` của `RegistrationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documentChecklist.types[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `documentChecklist.types[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist.types[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `documentChecklist.types[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `ACTIVE`, `INACTIVE` | `"ACTIVE"` |
| `documentChecklist.types[].isRequired` | Trường `IsRequired` của `RegistrationView`. Required in the business registration (only meaningful while the type is shown to businesses). | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].forBusiness` | Trường `ForBusiness` của `RegistrationView`. Shown in the business registration and verification flows. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].forAssociation` | Trường `ForAssociation` của `RegistrationView`. Shown in the association legal dossier and change requests (read by Platform & Tenant). | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].requiredForAssociation` | Trường `RequiredForAssociation` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `documentChecklist.types[].version` | Trường `Version` của `RegistrationView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `documentChecklist.missingTypes` | Trường `MissingTypes` của `RegistrationView` | `array<DocumentTypeRequirement>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ"}]` |
| `documentChecklist.missingTypes[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `documentChecklist.missingTypes[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `documentChecklist.isComplete` | Trường `IsComplete` của `RegistrationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `COMPANY_EMAIL_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_FOUNDED_DATE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `COMPANY_LOGO_REFERENCE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_PHONE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `COMPANY_TAX_ID_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `REGISTRATION_DOCUMENTS_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `REGISTRATION_SUPPLEMENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_COMPANY_STATE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_REGISTRATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `INVALID_REGISTRATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ACCOUNT_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "COMPANY_EMAIL_INVALID",
  "code": "COMPANY_EMAIL_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminBusinessRegistrationsController-Approve-cab92b30cba1-activity.svg)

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
    N3["AdminBusinessRegistrationsController.Approve"]
    N2 --> N3
    N4["TransitionRegistrationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["DocumentEvidence.ChecklistAsync"]
    N5 --> N6
    N7["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/AdminBusinessRegistrationsController-Approve-cab92b30cba1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminBusinessRegistrationsController | `Approve` |
| TransitionRegistrationCommandHandler | `Handle` |
| DocumentEvidence | `ChecklistAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminBusinessRegistrationsController
    participant P2 as TransitionRegistrationCommandHandler
    participant P3 as DocumentEvidence
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Approve
    P1->>P2: Handle
    P2->>P3: ChecklistAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/admin/business-registrations/{registrationId}/cancel

Action: `Cancel`.

### Overview

Super Admin hủy hồ sơ chưa duyệt khi đã xác minh hồ sơ giả mạo hoặc chiếm mã số thuế. Hồ sơ thiếu giấy tờ dùng `request-more-info`. Hệ thống lưu người hủy và thời điểm, rồi gửi email kèm lý do cho người nộp. Luồng được xử lý bởi `CancelRegistrationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/business-registrations/{registrationId:guid}/cancel` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations/{registrationId}/cancel` |
| Xác thực / permission | `SUPER_ADMIN` tại `PLATFORM` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | `RegistrationView`, như `GET /api/admin/business-registrations/{registrationId}`; `registration.status` là `CANCELLED`, `documentChecklist` là `null` |

### Request sample

```json
{
  "version": 3,
  "reason": "Mã số thuế thuộc doanh nghiệp khác"
}
```

`version` lấy từ chi tiết hồ sơ. `reason` bắt buộc, tối đa 2000 ký tự; người nộp đọc được lý do này.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `REASON_REQUIRED` | Chưa nhập lý do |
| 409 | `CONCURRENCY_CONFLICT` | Hồ sơ đã đổi (ví dụ vừa được duyệt); tải lại rồi xem lại |
| 409 | `INVALID_REGISTRATION_TRANSITION` | Hồ sơ đã duyệt hoặc đã hủy |
