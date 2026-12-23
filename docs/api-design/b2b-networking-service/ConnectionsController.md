# ConnectionsController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `ConnectionsController`.

Danh sách và chi tiết trả `upcomingMeetingCount` (số lịch chưa bắt đầu sẽ bị hủy khi kết thúc kết nối hoặc chặn). Chi tiết trả `retryAt` theo giờ máy chủ khi cần chờ để gửi lại lời mời. Danh sách còn trả `unreadCount` (số tin của đối tác tài khoản chưa đọc) và `sourcePostTitle` (bài đăng của lời mời đang chờ, vắng mặt khi không có hoặc không được xem); `keyword` không phân biệt dấu tiếng Việt. Xem [quy tắc kết nối và lịch hẹn](../../../contracts/api/b2b-connections.md).

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/companies/{companyId}/b2b/connections` | `CreateRequest` | [Chi tiết](#1-post-apicompaniescompanyidb2bconnections) |
| 2 | `GET` | `/api/companies/{companyId}/b2b/connections` | `List` | [Chi tiết](#2-get-apicompaniescompanyidb2bconnections) |
| 3 | `GET` | `/api/companies/{companyId}/b2b/connections/{id}` | `Get` | [Chi tiết](#3-get-apicompaniescompanyidb2bconnectionsid) |
| 4 | `POST` | `/api/companies/{companyId}/b2b/connections/{id}/accept` | `Accept` | [Chi tiết](#4-post-apicompaniescompanyidb2bconnectionsidaccept) |
| 5 | `POST` | `/api/companies/{companyId}/b2b/connections/{id}/decline` | `Decline` | [Chi tiết](#5-post-apicompaniescompanyidb2bconnectionsiddecline) |
| 6 | `POST` | `/api/companies/{companyId}/b2b/connections/{id}/close` | `Close` | [Chi tiết](#6-post-apicompaniescompanyidb2bconnectionsidclose) |
| 7 | `POST` | `/api/companies/{companyId}/b2b/connections/{id}/block` | `Block` | [Chi tiết](#7-post-apicompaniescompanyidb2bconnectionsidblock) |
| 8 | `POST` | `/api/companies/{companyId}/b2b/connections/{id}/withdraw` | `Withdraw` | [Chi tiết](#8-post-apicompaniescompanyidb2bconnectionsidwithdraw) |
| 9 | `POST` | `/api/companies/{companyId}/b2b/connections/{id}/unblock` | `Unblock` | [Chi tiết](#9-post-apicompaniescompanyidb2bconnectionsidunblock) |

## 1. POST /api/companies/{companyId}/b2b/connections

Action: `CreateRequest`.

### Overview

Thực hiện thao tác `CreateRequest` của `ConnectionsController`. Luồng được xử lý bởi `RequestConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections` |

Body `input` — `ConnectionRequestInput`:
```json
{
  "targetCompanyId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "sourceType": "Ví dụ",
  "sourceRefId": null,
  "reason": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `targetCompanyId` | Trường `TargetCompanyId` của `ConnectionRequestInput` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `sourceType` | Trường `SourceType` của `ConnectionRequestInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `sourceRefId` | Trường `SourceRefId` của `ConnectionRequestInput` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `reason` | Trường `Reason` của `ConnectionRequestInput` | `string` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ACTIVE_COMPANIES_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `EVENT_CONTEXT_PROOF_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SAME_TENANT_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_CONTEXT_NOT_VISIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `CONNECTION_CONTEXT_NOT_VISIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `INTRODUCTION_CONTEXT_NOT_VISIBLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_PAIR_ALREADY_PENDING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVENT_CONNECTION_CONTEXT_VERIFICATION_DEFERRED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/ConnectionsController-CreateRequest-1fd4a5021250-activity.svg)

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
    N3["ConnectionsController.CreateRequest"]
    N2 --> N3
    N4["RequestConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ConnectionRequestActions.RequestAsync"]
    N5 --> N6
    N7["ConnectionContextValidator.EligibleAsync"]
    N6 --> N7
    N8["BusinessNeedStore.IsCompanyActiveAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-CreateRequest-1fd4a5021250-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `CreateRequest` |
| RequestConnectionCommandHandler | `Handle` |
| ConnectionRequestActions | `RequestAsync` |
| ConnectionContextValidator | `EligibleAsync` |
| BusinessNeedStore | `IsCompanyActiveAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as RequestConnectionCommandHandler
    participant P3 as ConnectionRequestActions
    participant P4 as ConnectionContextValidator
    participant P5 as BusinessNeedStore
    participant P6 as PostgreSQL
    P0->>P1: POST CreateRequest
    P1->>P2: Handle
    P2->>P3: RequestAsync
    P3->>P4: EligibleAsync
    P4->>P5: IsCompanyActiveAsync
    P5->>P6: Truy vấn / lưu theo method source
    P5-->>P4: Trả kết quả / lỗi
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/companies/{companyId}/b2b/connections

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `ConnectionsController`. Luồng được xử lý bởi `GetConnectionsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections?status=ACTIVE&page=1&pageSize=20&messaging=false HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections` |
| `status` | query | `string` | Default: Không khai báo | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `direction` | query | `string` | Default: `null` | Xem Validation |
| `keyword` | query | `string` | Default: `null` | Xem Validation |
| `tenantId` | query | `string (GUID)` | Default: `null` | Xem Validation |
| `messaging` | query | `boolean` | Default: `false` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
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
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<ConnectionView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].connectionId` | Trường `ConnectionId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyAId` | Trường `CompanyAId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].companyBId` | Trường `CompanyBId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].requestedByCompanyId` | Trường `RequestedByCompanyId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].requestedAt` | Trường `RequestedAt` của `PagedResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].connectedAt` | Trường `ConnectedAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].closedAt` | Trường `ClosedAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].version` | Trường `Version` của `PagedResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].blockedByCompanyId` | Trường `BlockedByCompanyId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].companyAName` | Trường `CompanyAName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].companyBName` | Trường `CompanyBName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].partnerIndustries` | Trường `PartnerIndustries` của `PagedResult` | `array<IndustryView>` | Cho phép null | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `items[].partnerIndustries[].industryId` | Trường `IndustryId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].partnerIndustries[].industryName` | Trường `IndustryName` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].tenantIds` | Trường `TenantIds` của `PagedResult` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `items[].requestMessage` | Trường `RequestMessage` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].lastMessageAt` | Trường `LastMessageAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_CONNECTION_DIRECTION` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NETWORKING_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NETWORKING_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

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

![Activity Diagram](diagrams/ConnectionsController-List-d39f61ce4622-activity.svg)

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
    N3["ConnectionsController.List"]
    N2 --> N3
    N4["GetConnectionsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingStore.ListConnectionsAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-List-d39f61ce4622-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `List` |
| GetConnectionsQueryHandler | `Handle` |
| NetworkingStore | `ListConnectionsAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as GetConnectionsQueryHandler
    participant P3 as NetworkingStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: ListConnectionsAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/companies/{companyId}/b2b/connections/{id}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `ConnectionsController`. Luồng được xử lý bởi `GetConnectionQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{id}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{id}` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111?contextPage=1&contextPageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}` |
| `contextPage` | query | `integer` | Default: `1` | Xem Validation |
| `contextPageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ConnectionDetailView` (ví dụ):
```json
{
  "connection": {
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
  },
  "contexts": {
    "items": [
      {
        "connectionContextId": "11111111-1111-4111-8111-111111111111",
        "connectionId": "11111111-1111-4111-8111-111111111111",
        "tenantId": null,
        "sourceType": "Ví dụ",
        "sourceRefId": null,
        "createdAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "page": 1,
    "pageSize": 1,
    "totalCount": 1
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `connection` | Trường `Connection` của `ConnectionDetailView` | `ConnectionView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `connection.connectionId` | Trường `ConnectionId` của `ConnectionDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connection.companyAId` | Trường `CompanyAId` của `ConnectionDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connection.companyBId` | Trường `CompanyBId` của `ConnectionDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connection.requestedByCompanyId` | Trường `RequestedByCompanyId` của `ConnectionDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connection.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `connection.requestedAt` | Trường `RequestedAt` của `ConnectionDetailView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `connection.connectedAt` | Trường `ConnectedAt` của `ConnectionDetailView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `connection.closedAt` | Trường `ClosedAt` của `ConnectionDetailView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `connection.version` | Trường `Version` của `ConnectionDetailView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `connection.blockedByCompanyId` | Trường `BlockedByCompanyId` của `ConnectionDetailView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `connection.companyAName` | Trường `CompanyAName` của `ConnectionDetailView` | `string` | Cho phép null | Xem Validation | `null` |
| `connection.companyBName` | Trường `CompanyBName` của `ConnectionDetailView` | `string` | Cho phép null | Xem Validation | `null` |
| `connection.partnerIndustries` | Trường `PartnerIndustries` của `ConnectionDetailView` | `array<IndustryView>` | Cho phép null | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `connection.partnerIndustries[].industryId` | Trường `IndustryId` của `ConnectionDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connection.partnerIndustries[].industryName` | Trường `IndustryName` của `ConnectionDetailView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `connection.tenantIds` | Trường `TenantIds` của `ConnectionDetailView` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `connection.requestMessage` | Trường `RequestMessage` của `ConnectionDetailView` | `string` | Cho phép null | Xem Validation | `null` |
| `connection.lastMessageAt` | Trường `LastMessageAt` của `ConnectionDetailView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `contexts` | Trường `Contexts` của `ConnectionDetailView` | `PagedResult` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `contexts.items` | Danh sách kết quả | `array<ConnectionContextView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `contexts.items[].connectionContextId` | Trường `ConnectionContextId` của `ConnectionDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `contexts.items[].connectionId` | Trường `ConnectionId` của `ConnectionDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `contexts.items[].tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `contexts.items[].sourceType` | Trường `SourceType` của `ConnectionDetailView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contexts.items[].sourceRefId` | Trường `SourceRefId` của `ConnectionDetailView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `contexts.items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `contexts.page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `contexts.pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `contexts.totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_NETWORKING_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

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

![Activity Diagram](diagrams/ConnectionsController-Get-9381b7b0c737-activity.svg)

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
    N3["ConnectionsController.Get"]
    N2 --> N3
    N4["GetConnectionQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingStore.GetConnectionViewAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-Get-9381b7b0c737-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `Get` |
| GetConnectionQueryHandler | `Handle` |
| NetworkingStore | `GetConnectionViewAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as GetConnectionQueryHandler
    participant P3 as NetworkingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: GetConnectionViewAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/companies/{companyId}/b2b/connections/{id}/accept

Action: `Accept`.

### Overview

Thực hiện thao tác `Accept` của `ConnectionsController`. Luồng được xử lý bởi `AcceptConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/accept` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{id}/accept` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{id}/accept` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/accept HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/accept` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/accept` |

Body `input` — `ConnectionTransitionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ConnectionTransitionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_BLOCKER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REQUESTER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/ConnectionsController-Accept-aaa318c876df-activity.svg)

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
    N3["ConnectionsController.Accept"]
    N2 --> N3
    N4["AcceptConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-Accept-aaa318c876df-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `Accept` |
| AcceptConnectionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as AcceptConnectionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Accept
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/companies/{companyId}/b2b/connections/{id}/decline

Action: `Decline`.

### Overview

Thực hiện thao tác `Decline` của `ConnectionsController`. Luồng được xử lý bởi `DeclineConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/decline` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{id}/decline` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{id}/decline` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/decline HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/decline` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/decline` |

Body `input` — `ConnectionTransitionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ConnectionTransitionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_BLOCKER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REQUESTER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/ConnectionsController-Decline-1a6e3f9196ca-activity.svg)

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
    N3["ConnectionsController.Decline"]
    N2 --> N3
    N4["DeclineConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-Decline-1a6e3f9196ca-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `Decline` |
| DeclineConnectionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as DeclineConnectionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Decline
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/companies/{companyId}/b2b/connections/{id}/close

Action: `Close`.

### Overview

Thực hiện thao tác `Close` của `ConnectionsController`. Luồng được xử lý bởi `CloseConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/close` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{id}/close` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{id}/close` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/close HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/close` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/close` |

Body `input` — `ConnectionTransitionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ConnectionTransitionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_BLOCKER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REQUESTER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/ConnectionsController-Close-6513cd20c4c0-activity.svg)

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
    N3["ConnectionsController.Close"]
    N2 --> N3
    N4["CloseConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-Close-6513cd20c4c0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `Close` |
| CloseConnectionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as CloseConnectionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Close
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/companies/{companyId}/b2b/connections/{id}/block

Action: `Block`.

### Overview

Thực hiện thao tác `Block` của `ConnectionsController`. Luồng được xử lý bởi `BlockConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/block` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{id}/block` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{id}/block` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/block HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/block` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/block` |

Body `input` — `ConnectionTransitionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ConnectionTransitionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_BLOCKER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REQUESTER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/ConnectionsController-Block-bffc0a2fc41e-activity.svg)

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
    N3["ConnectionsController.Block"]
    N2 --> N3
    N4["BlockConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-Block-bffc0a2fc41e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `Block` |
| BlockConnectionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as BlockConnectionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Block
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/companies/{companyId}/b2b/connections/{id}/withdraw

Action: `Withdraw`.

### Overview

Thực hiện thao tác `Withdraw` của `ConnectionsController`. Luồng được xử lý bởi `WithdrawConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/withdraw` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{id}/withdraw` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{id}/withdraw` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/withdraw HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/withdraw` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/withdraw` |

Body `input` — `ConnectionTransitionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ConnectionTransitionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_BLOCKER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REQUESTER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/ConnectionsController-Withdraw-e970aeb4e7a1-activity.svg)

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
    N3["ConnectionsController.Withdraw"]
    N2 --> N3
    N4["WithdrawConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-Withdraw-e970aeb4e7a1-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `Withdraw` |
| WithdrawConnectionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as WithdrawConnectionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Withdraw
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. POST /api/companies/{companyId}/b2b/connections/{id}/unblock

Action: `Unblock`.

### Overview

Thực hiện thao tác `Unblock` của `ConnectionsController`. Luồng được xử lý bởi `UnblockConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/unblock` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{id}/unblock` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{id}/unblock` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/unblock HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/unblock` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{id:guid}/unblock` |

Body `input` — `ConnectionTransitionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `ConnectionTransitionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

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
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONNECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `NETWORKING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_BLOCKER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_REQUESTER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_STATE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_CONNECTION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_NETWORKING_TEXT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/ConnectionsController-Unblock-ed3ea07e12fb-activity.svg)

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
    N3["ConnectionsController.Unblock"]
    N2 --> N3
    N4["UnblockConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["NetworkingActions.EventAsync"]
    N5 --> N6
    N7["OutboxStore.AddAsync"]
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

![Sequence Diagram](diagrams/ConnectionsController-Unblock-ed3ea07e12fb-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| ConnectionsController | `Unblock` |
| UnblockConnectionCommandHandler | `Handle` |
| NetworkingActions | `EventAsync` |
| OutboxStore | `AddAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as ConnectionsController
    participant P2 as UnblockConnectionCommandHandler
    participant P3 as NetworkingActions
    participant P4 as OutboxStore
    participant P5 as PostgreSQL
    P0->>P1: POST Unblock
    P1->>P2: Handle
    P2->>P3: EventAsync
    P3->>P4: AddAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
