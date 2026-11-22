# PayoutAccountsController

Billing-Payment — hóa đơn và thanh toán.
Nhóm API `PayoutAccountsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/billing/payout-account` | `Platform` | [Chi tiết](#1-get-apiadminbillingpayout-account) |
| 2 | `PUT` | `/api/admin/billing/payout-account` | `SavePlatform` | [Chi tiết](#2-put-apiadminbillingpayout-account) |
| 3 | `GET` | `/api/admin/billing/payout-account-requests` | `Requests` | [Chi tiết](#3-get-apiadminbillingpayout-account-requests) |
| 4 | `POST` | `/api/admin/billing/payout-account-requests/{id}/approve` | `Approve` | [Chi tiết](#4-post-apiadminbillingpayout-account-requestsidapprove) |
| 5 | `POST` | `/api/admin/billing/payout-account-requests/{id}/reject` | `Reject` | [Chi tiết](#5-post-apiadminbillingpayout-account-requestsidreject) |
| 6 | `POST` | `/api/admin/billing/payout-account-requests/{id}/lock` | `Lock` | [Chi tiết](#6-post-apiadminbillingpayout-account-requestsidlock) |
| 7 | `POST` | `/api/admin/billing/payout-account-requests/{id}/unlock` | `Unlock` | [Chi tiết](#7-post-apiadminbillingpayout-account-requestsidunlock) |
| 8 | `GET` | `/api/billing/payout-account` | `Tenant` | [Chi tiết](#8-get-apibillingpayout-account) |
| 9 | `PUT` | `/api/billing/payout-account` | `SaveTenant` | [Chi tiết](#9-put-apibillingpayout-account) |
| 10 | `POST` | `/api/billing/payout-account/deactivate` | `Deactivate` | [Chi tiết](#10-post-apibillingpayout-accountdeactivate) |
| 11 | `POST` | `/api/billing/payout-account/withdraw` | `Withdraw` | [Chi tiết](#11-post-apibillingpayout-accountwithdraw) |
| 12 | `GET` | `/api/billing/payout-account/availability` | `Availability` | [Chi tiết](#12-get-apibillingpayout-accountavailability) |

## 1. GET /api/admin/billing/payout-account

Action: `Platform`.

### Overview

Đọc/tra cứu thao tác `Platform` của `PayoutAccountsController`. Luồng được xử lý bởi `GetPayoutAccountQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/billing/payout-account` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/payout-account` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/payout-account` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
GET /api/admin/billing/payout-account HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PayoutSetupView` (ví dụ):
```json
{
  "current": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "request": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "version": null,
  "webhookStatus": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `current` | Trường `Current` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `current.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `current.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request` | Trường `Request` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `request.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `request.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `request.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `request.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Platform-7ca631351780-activity.svg)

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
    N3["PayoutAccountsController.Platform"]
    N2 --> N3
    N4["GetPayoutAccountQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.ListAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Platform-7ca631351780-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Platform` |
| GetPayoutAccountQueryHandler | `Handle` |
| PayoutAccountStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as GetPayoutAccountQueryHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: GET Platform
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. PUT /api/admin/billing/payout-account

Action: `SavePlatform`.

### Overview

Cập nhật thao tác `SavePlatform` của `PayoutAccountsController`. Luồng được xử lý bởi `SavePayoutAccountCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/billing/payout-account` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/payout-account` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/payout-account` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `STEP_UP_REQUIRED` |
| `INVALID_MERCHANT_ID` |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_BANK_BIN` |
| `INVALID_BANK_ACCOUNT_NUMBER` |
| `MERCHANT_CREDENTIAL_REQUIRED` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
PUT /api/admin/billing/payout-account HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `input` — `PayoutAccountInput`:
```json
{
  "expectedVersion": null,
  "merchantId": "Ví dụ",
  "apiKey": null,
  "checksumKey": null,
  "bankBin": "Ví dụ",
  "bankName": "Ví dụ",
  "accountNumber": "Ví dụ",
  "accountHolder": "Ví dụ",
  "stepUpToken": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `PayoutAccountInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `merchantId` | Trường `MerchantId` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `apiKey` | Trường `ApiKey` của `PayoutAccountInput` | `string` | Cho phép null | Xem Validation | `null` |
| `checksumKey` | Trường `ChecksumKey` của `PayoutAccountInput` | `string` | Cho phép null | Xem Validation | `null` |
| `bankBin` | Trường `BankBin` của `PayoutAccountInput`. NAPAS BIN of the bank (6 digits), as listed by VietQR. | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `bankName` | Trường `BankName` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `accountNumber` | Trường `AccountNumber` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `accountHolder` | Trường `AccountHolder` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `stepUpToken` | Trường `StepUpToken` của `PayoutAccountInput`. IAM step-up proof for purpose payout-account : whoever saves must have just re-entered the password. | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutSetupView` (ví dụ):
```json
{
  "current": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "request": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "version": null,
  "webhookStatus": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `current` | Trường `Current` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `current.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `current.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request` | Trường `Request` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `request.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `request.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `request.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `request.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_BANK_ACCOUNT_NUMBER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_BANK_BIN` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MERCHANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MERCHANT_CREDENTIAL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `STEP_UP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CALLBACK_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CHECKSUM_KEY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CREDENTIAL_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_DESTINATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_BANK_ACCOUNT_UNKNOWN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PAYOS_ENDPOINT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_BANK_ACCOUNT_NUMBER",
  "code": "INVALID_BANK_ACCOUNT_NUMBER",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PayoutAccountsController-SavePlatform-3b1bb731f514-activity.svg)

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
    N3["PayoutAccountsController.SavePlatform"]
    N2 --> N3
    N4["SavePayoutAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.LatestAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-SavePlatform-3b1bb731f514-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `SavePlatform` |
| SavePayoutAccountCommandHandler | `Handle` |
| PayoutAccountStore | `LatestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as SavePayoutAccountCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: PUT SavePlatform
    P1->>P2: Handle
    P2->>P3: LatestAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/admin/billing/payout-account-requests

Action: `Requests`.

### Overview

Mục đích: Association account requests for the Super Admin: every association, or one with tenantId .

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/billing/payout-account-requests` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/payout-account-requests` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/payout-account-requests` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
GET /api/admin/billing/payout-account-requests?tenantId=11111111-1111-4111-8111-111111111111&status=APPROVED HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `status` | query | `enum (string)` | Default: Không khai báo | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<PayoutAccountView>` (ví dụ):
```json
[
  {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].payoutAccountId` | Trường `PayoutAccountId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].merchantId` | Trường `MerchantId` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].credentialConfigured` | Trường `CredentialConfigured` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `[].version` | Trường `Version` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].webhookStatus` | Trường `WebhookStatus` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].reviewStatus` | Trường `ReviewStatus` của `IReadOnlyList` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `[].bankBin` | Trường `BankBin` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].bankName` | Trường `BankName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].accountNumber` | Trường `AccountNumber` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].accountHolder` | Trường `AccountHolder` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerBankBin` | Trường `ProviderBankBin` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerAccountNumber` | Trường `ProviderAccountNumber` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerAccountName` | Trường `ProviderAccountName` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].providerCheckedAt` | Trường `ProviderCheckedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].holderMatches` | Trường `HolderMatches` của `IReadOnlyList`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `[].bankMatches` | Trường `BankMatches` của `IReadOnlyList`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `[].numberMatches` | Trường `NumberMatches` của `IReadOnlyList` | `boolean` | Cho phép null | Xem Validation | `null` |
| `[].submittedBy` | Trường `SubmittedBy` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].submittedAt` | Trường `SubmittedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].reviewedBy` | Trường `ReviewedBy` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].reviewedAt` | Trường `ReviewedAt` của `IReadOnlyList` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].reviewNote` | Trường `ReviewNote` của `IReadOnlyList` | `string` | Cho phép null | Xem Validation | `null` |
| `[].lockedAt` | Trường `LockedAt` của `IReadOnlyList`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `[].lockedBy` | Trường `LockedBy` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Requests-a3754e4fbbba-activity.svg)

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
    N3["PayoutAccountsController.Requests"]
    N2 --> N3
    N4["GetPayoutReviewsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.ListAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Requests-a3754e4fbbba-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Requests` |
| GetPayoutReviewsQueryHandler | `Handle` |
| PayoutAccountStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as GetPayoutReviewsQueryHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: GET Requests
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/admin/billing/payout-account-requests/{id}/approve

Action: `Approve`.

### Overview

Thực hiện thao tác `Approve` của `PayoutAccountsController`. Luồng được xử lý bởi `ReviewPayoutAccountCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/billing/payout-account-requests/{id:guid}/approve` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/payout-account-requests/{id}/approve` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/payout-account-requests/{id}/approve` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `REVIEW_REASON_REQUIRED` |
| `REVIEW_REASON_INVALID` |
| `PAYOUT_ACCOUNT_NOT_FOUND` |
| `PAYOUT_REQUEST_NOT_PENDING` |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
POST /api/admin/billing/payout-account-requests/11111111-1111-4111-8111-111111111111/approve HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/billing/payout-account-requests/{id:guid}/approve` |

Body `input` — `ReviewInput`:
```json
{
  "expectedVersion": null,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ReviewInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reason` | Trường `Reason` của `ReviewInput` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutAccountView` (ví dụ):
```json
{
  "payoutAccountId": null,
  "merchantId": null,
  "credentialConfigured": false,
  "status": null,
  "version": null,
  "updatedAt": null,
  "webhookStatus": null,
  "tenantId": null,
  "reviewStatus": null,
  "bankBin": null,
  "bankName": null,
  "accountNumber": null,
  "accountHolder": null,
  "providerBankBin": null,
  "providerAccountNumber": null,
  "providerAccountName": null,
  "providerCheckedAt": null,
  "holderMatches": null,
  "bankMatches": null,
  "numberMatches": null,
  "submittedBy": null,
  "submittedAt": null,
  "reviewedBy": null,
  "reviewedAt": null,
  "reviewNote": null,
  "lockedAt": null,
  "lockedBy": null,
  "createdAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `payoutAccountId` | Trường `PayoutAccountId` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `merchantId` | Trường `MerchantId` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `credentialConfigured` | Trường `CredentialConfigured` của `PayoutAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `version` | Trường `Version` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewStatus` | Trường `ReviewStatus` của `PayoutAccountView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `bankBin` | Trường `BankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `bankName` | Trường `BankName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountNumber` | Trường `AccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountHolder` | Trường `AccountHolder` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerBankBin` | Trường `ProviderBankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountName` | Trường `ProviderAccountName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `holderMatches` | Trường `HolderMatches` của `PayoutAccountView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `bankMatches` | Trường `BankMatches` của `PayoutAccountView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `numberMatches` | Trường `NumberMatches` của `PayoutAccountView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `submittedBy` | Trường `SubmittedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `submittedAt` | Trường `SubmittedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewedBy` | Trường `ReviewedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewedAt` | Trường `ReviewedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewNote` | Trường `ReviewNote` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `lockedAt` | Trường `LockedAt` của `PayoutAccountView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `lockedBy` | Trường `LockedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REVIEW_REASON_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `REVIEW_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `PAYOUT_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_REQUEST_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Approve-849c5167dd65-activity.svg)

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
    N3["PayoutAccountsController.Approve"]
    N2 --> N3
    N4["ReviewPayoutAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.FindAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Approve-849c5167dd65-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Approve` |
| ReviewPayoutAccountCommandHandler | `Handle` |
| PayoutAccountStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as ReviewPayoutAccountCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: POST Approve
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/admin/billing/payout-account-requests/{id}/reject

Action: `Reject`.

### Overview

Thực hiện thao tác `Reject` của `PayoutAccountsController`. Luồng được xử lý bởi `ReviewPayoutAccountCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/billing/payout-account-requests/{id:guid}/reject` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/payout-account-requests/{id}/reject` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/payout-account-requests/{id}/reject` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `REVIEW_REASON_REQUIRED` |
| `REVIEW_REASON_INVALID` |
| `PAYOUT_ACCOUNT_NOT_FOUND` |
| `PAYOUT_REQUEST_NOT_PENDING` |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
POST /api/admin/billing/payout-account-requests/11111111-1111-4111-8111-111111111111/reject HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/billing/payout-account-requests/{id:guid}/reject` |

Body `input` — `ReviewInput`:
```json
{
  "expectedVersion": null,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ReviewInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reason` | Trường `Reason` của `ReviewInput` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutAccountView` (ví dụ):
```json
{
  "payoutAccountId": null,
  "merchantId": null,
  "credentialConfigured": false,
  "status": null,
  "version": null,
  "updatedAt": null,
  "webhookStatus": null,
  "tenantId": null,
  "reviewStatus": null,
  "bankBin": null,
  "bankName": null,
  "accountNumber": null,
  "accountHolder": null,
  "providerBankBin": null,
  "providerAccountNumber": null,
  "providerAccountName": null,
  "providerCheckedAt": null,
  "holderMatches": null,
  "bankMatches": null,
  "numberMatches": null,
  "submittedBy": null,
  "submittedAt": null,
  "reviewedBy": null,
  "reviewedAt": null,
  "reviewNote": null,
  "lockedAt": null,
  "lockedBy": null,
  "createdAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `payoutAccountId` | Trường `PayoutAccountId` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `merchantId` | Trường `MerchantId` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `credentialConfigured` | Trường `CredentialConfigured` của `PayoutAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `version` | Trường `Version` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewStatus` | Trường `ReviewStatus` của `PayoutAccountView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `bankBin` | Trường `BankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `bankName` | Trường `BankName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountNumber` | Trường `AccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountHolder` | Trường `AccountHolder` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerBankBin` | Trường `ProviderBankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountName` | Trường `ProviderAccountName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `holderMatches` | Trường `HolderMatches` của `PayoutAccountView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `bankMatches` | Trường `BankMatches` của `PayoutAccountView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `numberMatches` | Trường `NumberMatches` của `PayoutAccountView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `submittedBy` | Trường `SubmittedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `submittedAt` | Trường `SubmittedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewedBy` | Trường `ReviewedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewedAt` | Trường `ReviewedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewNote` | Trường `ReviewNote` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `lockedAt` | Trường `LockedAt` của `PayoutAccountView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `lockedBy` | Trường `LockedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REVIEW_REASON_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `REVIEW_REASON_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `PAYOUT_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_REQUEST_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Reject-b28336867c47-activity.svg)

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
    N3["PayoutAccountsController.Reject"]
    N2 --> N3
    N4["ReviewPayoutAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.FindAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Reject-b28336867c47-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Reject` |
| ReviewPayoutAccountCommandHandler | `Handle` |
| PayoutAccountStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as ReviewPayoutAccountCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: POST Reject
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/admin/billing/payout-account-requests/{id}/lock

Action: `Lock`.

### Overview

Mục đích: Super Admin stops an association's approved account from receiving money (no reason needed), or lets it receive again.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/billing/payout-account-requests/{id:guid}/lock` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/payout-account-requests/{id}/lock` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/payout-account-requests/{id}/lock` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `PAYOUT_ACCOUNT_NOT_FOUND` |
| `PAYOUT_ACCOUNT_NOT_RECEIVING` |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `PAYOUT_ACCOUNT_NOT_LOCKED` |
| `PAYOUT_ACCOUNT_REPLACED` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
POST /api/admin/billing/payout-account-requests/11111111-1111-4111-8111-111111111111/lock HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/billing/payout-account-requests/{id:guid}/lock` |

Body `input` — `DeactivateInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `DeactivateInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutAccountView` (ví dụ):
```json
{
  "payoutAccountId": null,
  "merchantId": null,
  "credentialConfigured": false,
  "status": null,
  "version": null,
  "updatedAt": null,
  "webhookStatus": null,
  "tenantId": null,
  "reviewStatus": null,
  "bankBin": null,
  "bankName": null,
  "accountNumber": null,
  "accountHolder": null,
  "providerBankBin": null,
  "providerAccountNumber": null,
  "providerAccountName": null,
  "providerCheckedAt": null,
  "holderMatches": null,
  "bankMatches": null,
  "numberMatches": null,
  "submittedBy": null,
  "submittedAt": null,
  "reviewedBy": null,
  "reviewedAt": null,
  "reviewNote": null,
  "lockedAt": null,
  "lockedBy": null,
  "createdAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `payoutAccountId` | Trường `PayoutAccountId` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `merchantId` | Trường `MerchantId` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `credentialConfigured` | Trường `CredentialConfigured` của `PayoutAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `version` | Trường `Version` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewStatus` | Trường `ReviewStatus` của `PayoutAccountView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `bankBin` | Trường `BankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `bankName` | Trường `BankName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountNumber` | Trường `AccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountHolder` | Trường `AccountHolder` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerBankBin` | Trường `ProviderBankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountName` | Trường `ProviderAccountName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `holderMatches` | Trường `HolderMatches` của `PayoutAccountView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `bankMatches` | Trường `BankMatches` của `PayoutAccountView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `numberMatches` | Trường `NumberMatches` của `PayoutAccountView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `submittedBy` | Trường `SubmittedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `submittedAt` | Trường `SubmittedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewedBy` | Trường `ReviewedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewedAt` | Trường `ReviewedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewNote` | Trường `ReviewNote` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `lockedAt` | Trường `LockedAt` của `PayoutAccountView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `lockedBy` | Trường `LockedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `PAYOUT_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYOUT_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_ACCOUNT_NOT_LOCKED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_ACCOUNT_NOT_RECEIVING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_ACCOUNT_REPLACED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Lock-41f144e28b03-activity.svg)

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
    N3["PayoutAccountsController.Lock"]
    N2 --> N3
    N4["LockPayoutAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.FindAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Lock-41f144e28b03-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Lock` |
| LockPayoutAccountCommandHandler | `Handle` |
| PayoutAccountStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as LockPayoutAccountCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: POST Lock
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/admin/billing/payout-account-requests/{id}/unlock

Action: `Unlock`.

### Overview

Thực hiện thao tác `Unlock` của `PayoutAccountsController`. Luồng được xử lý bởi `LockPayoutAccountCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/billing/payout-account-requests/{id:guid}/unlock` |
| URL service (Compose Development) | `http://localhost:5601/api/admin/billing/payout-account-requests/{id}/unlock` |
| URL Gateway | `http://localhost:5001/billing-payment/api/admin/billing/payout-account-requests/{id}/unlock` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `PAYOUT_ACCOUNT_NOT_FOUND` |
| `PAYOUT_ACCOUNT_NOT_RECEIVING` |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `PAYOUT_ACCOUNT_NOT_LOCKED` |
| `PAYOUT_ACCOUNT_REPLACED` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
POST /api/admin/billing/payout-account-requests/11111111-1111-4111-8111-111111111111/unlock HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/billing/payout-account-requests/{id:guid}/unlock` |

Body `input` — `DeactivateInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `DeactivateInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutAccountView` (ví dụ):
```json
{
  "payoutAccountId": null,
  "merchantId": null,
  "credentialConfigured": false,
  "status": null,
  "version": null,
  "updatedAt": null,
  "webhookStatus": null,
  "tenantId": null,
  "reviewStatus": null,
  "bankBin": null,
  "bankName": null,
  "accountNumber": null,
  "accountHolder": null,
  "providerBankBin": null,
  "providerAccountNumber": null,
  "providerAccountName": null,
  "providerCheckedAt": null,
  "holderMatches": null,
  "bankMatches": null,
  "numberMatches": null,
  "submittedBy": null,
  "submittedAt": null,
  "reviewedBy": null,
  "reviewedAt": null,
  "reviewNote": null,
  "lockedAt": null,
  "lockedBy": null,
  "createdAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `payoutAccountId` | Trường `PayoutAccountId` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `merchantId` | Trường `MerchantId` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `credentialConfigured` | Trường `CredentialConfigured` của `PayoutAccountView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `version` | Trường `Version` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewStatus` | Trường `ReviewStatus` của `PayoutAccountView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `bankBin` | Trường `BankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `bankName` | Trường `BankName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountNumber` | Trường `AccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `accountHolder` | Trường `AccountHolder` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerBankBin` | Trường `ProviderBankBin` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerAccountName` | Trường `ProviderAccountName` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `holderMatches` | Trường `HolderMatches` của `PayoutAccountView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `bankMatches` | Trường `BankMatches` của `PayoutAccountView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `numberMatches` | Trường `NumberMatches` của `PayoutAccountView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `submittedBy` | Trường `SubmittedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `submittedAt` | Trường `SubmittedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewedBy` | Trường `ReviewedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reviewedAt` | Trường `ReviewedAt` của `PayoutAccountView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `reviewNote` | Trường `ReviewNote` của `PayoutAccountView` | `string` | Cho phép null | Xem Validation | `null` |
| `lockedAt` | Trường `LockedAt` của `PayoutAccountView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `lockedBy` | Trường `LockedBy` của `PayoutAccountView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `PAYOUT_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `PAYOUT_ACCOUNT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_ACCOUNT_NOT_LOCKED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_ACCOUNT_NOT_RECEIVING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_ACCOUNT_REPLACED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Unlock-14f3ab835f8f-activity.svg)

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
    N3["PayoutAccountsController.Unlock"]
    N2 --> N3
    N4["LockPayoutAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.FindAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Unlock-14f3ab835f8f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Unlock` |
| LockPayoutAccountCommandHandler | `Handle` |
| PayoutAccountStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as LockPayoutAccountCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: POST Unlock
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. GET /api/billing/payout-account

Action: `Tenant`.

### Overview

Đọc/tra cứu thao tác `Tenant` của `PayoutAccountsController`. Luồng được xử lý bởi `GetPayoutAccountQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/payout-account` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payout-account` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payout-account` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
GET /api/billing/payout-account?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PayoutSetupView` (ví dụ):
```json
{
  "current": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "request": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "version": null,
  "webhookStatus": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `current` | Trường `Current` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `current.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `current.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request` | Trường `Request` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `request.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `request.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `request.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `request.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Tenant-72d109c348c8-activity.svg)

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
    N3["PayoutAccountsController.Tenant"]
    N2 --> N3
    N4["GetPayoutAccountQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.ListAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Tenant-72d109c348c8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Tenant` |
| GetPayoutAccountQueryHandler | `Handle` |
| PayoutAccountStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as GetPayoutAccountQueryHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: GET Tenant
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. PUT /api/billing/payout-account

Action: `SaveTenant`.

### Overview

Mục đích: Submits the association's account for review; the approved account keeps receiving until then.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/billing/payout-account` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payout-account` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payout-account` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `STEP_UP_REQUIRED` |
| `INVALID_MERCHANT_ID` |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_BANK_BIN` |
| `INVALID_BANK_ACCOUNT_NUMBER` |
| `MERCHANT_CREDENTIAL_REQUIRED` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
PUT /api/billing/payout-account?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `input` — `PayoutAccountInput`:
```json
{
  "expectedVersion": null,
  "merchantId": "Ví dụ",
  "apiKey": null,
  "checksumKey": null,
  "bankBin": "Ví dụ",
  "bankName": "Ví dụ",
  "accountNumber": "Ví dụ",
  "accountHolder": "Ví dụ",
  "stepUpToken": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `PayoutAccountInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `merchantId` | Trường `MerchantId` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `apiKey` | Trường `ApiKey` của `PayoutAccountInput` | `string` | Cho phép null | Xem Validation | `null` |
| `checksumKey` | Trường `ChecksumKey` của `PayoutAccountInput` | `string` | Cho phép null | Xem Validation | `null` |
| `bankBin` | Trường `BankBin` của `PayoutAccountInput`. NAPAS BIN of the bank (6 digits), as listed by VietQR. | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `bankName` | Trường `BankName` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `accountNumber` | Trường `AccountNumber` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `accountHolder` | Trường `AccountHolder` của `PayoutAccountInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `stepUpToken` | Trường `StepUpToken` của `PayoutAccountInput`. IAM step-up proof for purpose payout-account : whoever saves must have just re-entered the password. | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutSetupView` (ví dụ):
```json
{
  "current": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "request": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "version": null,
  "webhookStatus": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `current` | Trường `Current` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `current.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `current.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request` | Trường `Request` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `request.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `request.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `request.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `request.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_BANK_ACCOUNT_NUMBER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_BANK_BIN` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MERCHANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MERCHANT_CREDENTIAL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `STEP_UP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CALLBACK_CONFIGURATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CHECKSUM_KEY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_CREDENTIAL_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `PAYOS_DESTINATION_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `PAYOS_BANK_ACCOUNT_UNKNOWN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BILLING_AUTHENTICATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `BILLING_AUTHENTICATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PAYOS_ENDPOINT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "INVALID_BANK_ACCOUNT_NUMBER",
  "code": "INVALID_BANK_ACCOUNT_NUMBER",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/PayoutAccountsController-SaveTenant-3831eb3a17dd-activity.svg)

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
    N3["PayoutAccountsController.SaveTenant"]
    N2 --> N3
    N4["SavePayoutAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.LatestAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-SaveTenant-3831eb3a17dd-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `SaveTenant` |
| SavePayoutAccountCommandHandler | `Handle` |
| PayoutAccountStore | `LatestAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as SavePayoutAccountCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: PUT SaveTenant
    P1->>P2: Handle
    P2->>P3: LatestAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. POST /api/billing/payout-account/deactivate

Action: `Deactivate`.

### Overview

Thực hiện thao tác `Deactivate` của `PayoutAccountsController`. Luồng được xử lý bởi `DeactivatePayoutAccountCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/billing/payout-account/deactivate` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payout-account/deactivate` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payout-account/deactivate` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
POST /api/billing/payout-account/deactivate?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `input` — `DeactivateInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `DeactivateInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutSetupView` (ví dụ):
```json
{
  "current": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "request": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "version": null,
  "webhookStatus": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `current` | Trường `Current` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `current.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `current.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request` | Trường `Request` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `request.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `request.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `request.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `request.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Deactivate-8ace932b33a6-activity.svg)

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
    N3["PayoutAccountsController.Deactivate"]
    N2 --> N3
    N4["DeactivatePayoutAccountCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.InScopeTransactionAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Deactivate-8ace932b33a6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Deactivate` |
| DeactivatePayoutAccountCommandHandler | `Handle` |
| PayoutAccountStore | `InScopeTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as DeactivatePayoutAccountCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: POST Deactivate
    P1->>P2: Handle
    P2->>P3: InScopeTransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 11. POST /api/billing/payout-account/withdraw

Action: `Withdraw`.

### Overview

Thực hiện thao tác `Withdraw` của `PayoutAccountsController`. Luồng được xử lý bởi `WithdrawPayoutRequestCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/billing/payout-account/withdraw` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payout-account/withdraw` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payout-account/withdraw` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `MERCHANT_CONFIGURATION_CHANGED` |
| `PAYOUT_REQUEST_NOT_PENDING` |
| `UNAUTHENTICATED` |
| `MERCHANT_ADMINISTRATION_FORBIDDEN` |
| `INVALID_TENANT_ID` |
| `TENANT_ADMINISTRATION_FORBIDDEN` |

### Request sample

```http
POST /api/billing/payout-account/withdraw?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5601
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Body `input` — `DeactivateInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `DeactivateInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `PayoutSetupView` (ví dụ):
```json
{
  "current": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "request": {
    "payoutAccountId": null,
    "merchantId": null,
    "credentialConfigured": false,
    "status": null,
    "version": null,
    "updatedAt": null,
    "webhookStatus": null,
    "tenantId": null,
    "reviewStatus": null,
    "bankBin": null,
    "bankName": null,
    "accountNumber": null,
    "accountHolder": null,
    "providerBankBin": null,
    "providerAccountNumber": null,
    "providerAccountName": null,
    "providerCheckedAt": null,
    "holderMatches": null,
    "bankMatches": null,
    "numberMatches": null,
    "submittedBy": null,
    "submittedAt": null,
    "reviewedBy": null,
    "reviewedAt": null,
    "reviewNote": null,
    "lockedAt": null,
    "lockedBy": null,
    "createdAt": null
  },
  "version": null,
  "webhookStatus": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `current` | Trường `Current` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `current.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `current.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `current.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `current.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request` | Trường `Request` của `PayoutSetupView` | `PayoutAccountView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `request.payoutAccountId` | Trường `PayoutAccountId` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.merchantId` | Trường `MerchantId` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.credentialConfigured` | Trường `CredentialConfigured` của `PayoutSetupView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `request.status` | Trạng thái | `enum (string)` | Cho phép null | Giá trị: `ACTIVE`, `INACTIVE` | `null` |
| `request.version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewStatus` | Trường `ReviewStatus` của `PayoutSetupView` | `enum (string)` | Cho phép null | Giá trị: `PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN` | `null` |
| `request.bankBin` | Trường `BankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.bankName` | Trường `BankName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountNumber` | Trường `AccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.accountHolder` | Trường `AccountHolder` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerBankBin` | Trường `ProviderBankBin` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountNumber` | Trường `ProviderAccountNumber` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerAccountName` | Trường `ProviderAccountName` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.providerCheckedAt` | Trường `ProviderCheckedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.holderMatches` | Trường `HolderMatches` của `PayoutSetupView`. Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored). | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.bankMatches` | Trường `BankMatches` của `PayoutSetupView`. Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts. | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.numberMatches` | Trường `NumberMatches` của `PayoutSetupView` | `boolean` | Cho phép null | Xem Validation | `null` |
| `request.submittedBy` | Trường `SubmittedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.submittedAt` | Trường `SubmittedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedBy` | Trường `ReviewedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.reviewedAt` | Trường `ReviewedAt` của `PayoutSetupView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.reviewNote` | Trường `ReviewNote` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |
| `request.lockedAt` | Trường `LockedAt` của `PayoutSetupView`. Set while a Super Admin keeps this account from receiving money. | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `request.lockedBy` | Trường `LockedBy` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `request.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `PayoutSetupView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `webhookStatus` | Trường `WebhookStatus` của `PayoutSetupView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHENTICATED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MERCHANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `TENANT_ADMINISTRATION_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MERCHANT_CONFIGURATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `PAYOUT_REQUEST_NOT_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `BillingException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/PayoutAccountsController-Withdraw-274bd875e23f-activity.svg)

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
    N3["PayoutAccountsController.Withdraw"]
    N2 --> N3
    N4["WithdrawPayoutRequestCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["PayoutAccountStore.InScopeTransactionAsync"]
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

![Sequence Diagram](diagrams/PayoutAccountsController-Withdraw-274bd875e23f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Withdraw` |
| WithdrawPayoutRequestCommandHandler | `Handle` |
| PayoutAccountStore | `InScopeTransactionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as WithdrawPayoutRequestCommandHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: POST Withdraw
    P1->>P2: Handle
    P2->>P3: InScopeTransactionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 12. GET /api/billing/payout-account/availability

Action: `Availability`.

### Overview

Mục đích: // Onboarding needs anonymous availability only, never merchant IDs or encrypted keys.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/billing/payout-account/availability` |
| URL service (Compose Development) | `http://localhost:5601/api/billing/payout-account/availability` |
| URL Gateway | `http://localhost:5001/billing-payment/api/billing/payout-account/availability` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 8192 bytes.

### Request sample

```http
GET /api/billing/payout-account/availability HTTP/1.1
Host: localhost:5601
Accept: application/json
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PayoutAvailability` (ví dụ):
```json
{
  "available": false,
  "providerCode": null,
  "displayName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `available` | Trường `Available` của `PayoutAvailability` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `providerCode` | Mã provider | `string` | Cho phép null | Xem Validation | `null` |
| `displayName` | Tên hiển thị | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| Theo source | Luồng xử lý | Lỗi runtime/boundary được middleware xử lý |

### Activity Diagram

![Activity Diagram](diagrams/PayoutAccountsController-Availability-fe9e74496374-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["PayoutAccountsController.Availability"]
    N1 --> N2
    N3["GetAvailabilityQueryHandler.Handle"]
    N2 --> N3
    N4["PayoutAccountStore.ActiveAsync"]
    N3 --> N4
    N5["PostgreSQL"]
    N4 --> N5
    N6["Trả HTTP 200"]
    N5 --> N6
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    End(("End"))
    N6 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/PayoutAccountsController-Availability-fe9e74496374-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| PayoutAccountsController | `Availability` |
| GetAvailabilityQueryHandler | `Handle` |
| PayoutAccountStore | `ActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as PayoutAccountsController
    participant P2 as GetAvailabilityQueryHandler
    participant P3 as PayoutAccountStore
    participant P4 as PostgreSQL
    P0->>P1: GET Availability
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
