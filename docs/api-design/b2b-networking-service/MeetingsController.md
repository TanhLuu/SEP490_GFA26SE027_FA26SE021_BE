# MeetingsController

Xem [quy tắc đặt lịch, xử lý trùng, hủy và hoàn thành](../../../contracts/api/b2b-connections.md).

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `MeetingsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/companies/{companyId}/b2b/connections/{connectionId}/meetings` | `Create` | [Chi tiết](#1-post-apicompaniescompanyidb2bconnectionsconnectionidmeetings) |
| 2 | `GET` | `/api/companies/{companyId}/b2b/meetings` | `List` | [Chi tiết](#2-get-apicompaniescompanyidb2bmeetings) |
| 3 | `GET` | `/api/companies/{companyId}/b2b/meetings/{meetingId}` | `Get` | [Chi tiết](#3-get-apicompaniescompanyidb2bmeetingsmeetingid) |
| 4 | `GET` | `/api/companies/{companyId}/b2b/meetings/{meetingId}/history` | `History` | [Chi tiết](#4-get-apicompaniescompanyidb2bmeetingsmeetingidhistory) |
| 5 | `POST` | `/api/companies/{companyId}/b2b/meetings/{meetingId}/accept` | `Accept` | [Chi tiết](#5-post-apicompaniescompanyidb2bmeetingsmeetingidaccept) |
| 6 | `POST` | `/api/companies/{companyId}/b2b/meetings/{meetingId}/reschedule` | `Reschedule` | [Chi tiết](#6-post-apicompaniescompanyidb2bmeetingsmeetingidreschedule) |
| 7 | `POST` | `/api/companies/{companyId}/b2b/meetings/{meetingId}/cancel` | `Cancel` | [Chi tiết](#7-post-apicompaniescompanyidb2bmeetingsmeetingidcancel) |
| 8 | `POST` | `/api/companies/{companyId}/b2b/meetings/{meetingId}/complete` | `Complete` | [Chi tiết](#8-post-apicompaniescompanyidb2bmeetingsmeetingidcomplete) |

## 1. POST /api/companies/{companyId}/b2b/connections/{connectionId}/meetings

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `MeetingsController`. Luồng được xử lý bởi `CreateMeetingCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/meetings` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{connectionId}/meetings` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{connectionId}/meetings` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/meetings HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/meetings` |
| `connectionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/meetings` |

Body `input` — `CreateMeetingInput`:
```json
{
  "title": "Ví dụ",
  "description": null,
  "meetingType": "Ví dụ",
  "locationText": null,
  "meetingUrl": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "clientRequestId": "837b9a54-b888-4f4e-8d79-4fd7753fd378",
  "tenantId": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `CreateMeetingInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `meetingType` | Trường `MeetingType` của `CreateMeetingInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `locationText` | Trường `LocationText` của `CreateMeetingInput` | `string` | Cho phép null | Xem Validation | `null` |
| `meetingUrl` | Trường `MeetingUrl` của `CreateMeetingInput` | `string` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `CreateMeetingInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `CreateMeetingInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `clientRequestId` | Mã do ứng dụng tạo, giữ nguyên khi thử lại cùng nội dung | `uuid` | Cho phép null với bản cũ | Khác UUID rỗng | `837b9a54-b888-4f4e-8d79-4fd7753fd378` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MeetingView` (ví dụ):
```json
{
  "meetingId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "meetingType": "Ví dụ",
  "locationText": null,
  "meetingUrl": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "status": "ACTIVE",
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `meetingId` | Trường `MeetingId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `meetingType` | Trường `MeetingType` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `locationText` | Trường `LocationText` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `meetingUrl` | Trường `MeetingUrl` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MeetingView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MEETING_PARTICIPANT_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MEETING_PARTICIPANT_ACCOUNT_NOT_VERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `MEMBERSHIP_BENEFIT_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEETING_CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEETING_TENANT_CONTEXT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEMBERSHIP_BENEFIT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEETING_CONNECTED_CONNECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `MEETING_COUNTERPART_REPRESENTATIVE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `MEETING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_AUTHORITY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_REPRESENTATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_REPRESENTATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEETING_CONTEXT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MEETING_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_IDENTITY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_PARTICIPANT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_SCHEDULE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_SCHEDULE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_TEXT` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_TYPE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_URL` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_OFFLINE_MEETING_LOCATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MEETING_LOCATION_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MeetingsController-Create-20b7bd483be2-activity.svg)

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
    N3["MeetingsController.Create"]
    N2 --> N3
    N4["CreateMeetingCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MemberBenefitGate.ReleaseEventuallyAsync"]
    N5 --> N6
    N7["MemberBenefitReleaseQueue.EnqueueAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-Create-20b7bd483be2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `Create` |
| CreateMeetingCommandHandler | `Handle` |
| MemberBenefitGate | `ReleaseEventuallyAsync` |
| MemberBenefitReleaseQueue | `EnqueueAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as CreateMeetingCommandHandler
    participant P3 as MemberBenefitGate
    participant P4 as MemberBenefitReleaseQueue
    participant P5 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: ReleaseEventuallyAsync
    P3->>P4: EnqueueAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. GET /api/companies/{companyId}/b2b/meetings

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `MeetingsController`. Luồng được xử lý bởi `GetMeetingsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/meetings` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/meetings` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/meetings` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/meetings?page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings` |
| `status` | query | `string` | Default: `null` | Xem Validation |
| `view` | query | `string` | `null` | `pending`, `upcoming`, `history` hoặc `overlap`. Với `overlap` phải gửi `from < to`. |
| `from` | query | `string (ISO-8601)` | Default: `null` | Xem Validation |
| `to` | query | `string (ISO-8601)` | Default: `null` | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "meetingId": "11111111-1111-4111-8111-111111111111",
      "connectionId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "description": null,
      "meetingType": "Ví dụ",
      "locationText": null,
      "meetingUrl": null,
      "startsAt": "2026-11-22T09:00:00+07:00",
      "endsAt": "2026-11-22T09:00:00+07:00",
      "status": "ACTIVE",
      "createdByAccountId": "11111111-1111-4111-8111-111111111111",
      "createdAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MeetingView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].meetingId` | Trường `MeetingId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].connectionId` | Trường `ConnectionId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `items[].meetingType` | Trường `MeetingType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].locationText` | Trường `LocationText` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].meetingUrl` | Trường `MeetingUrl` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].startsAt` | Trường `StartsAt` của `PagedResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].endsAt` | Trường `EndsAt` của `PagedResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].createdByAccountId` | Trường `CreatedByAccountId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].partnerName` | Tên doanh nghiệp đối tác | `string` | Có thể null | Theo kết nối | `Minh An` |
| `items[].needsResponse` | Lịch đề xuất còn chờ phản hồi của tài khoản đang xem | `boolean` | Bắt buộc | Theo người tham gia | `true` |
| `items[].version` | Trường `Version` của `PagedResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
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
| 400 | `INVALID_MEETING_FILTER` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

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

![Activity Diagram](diagrams/MeetingsController-List-fa282beed877-activity.svg)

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
    N3["MeetingsController.List"]
    N2 --> N3
    N4["GetMeetingsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeetingStore.ListAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-List-fa282beed877-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `List` |
| GetMeetingsQueryHandler | `Handle` |
| MeetingStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as GetMeetingsQueryHandler
    participant P3 as MeetingStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/companies/{companyId}/b2b/meetings/{meetingId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `MeetingsController`. Luồng được xử lý bởi `GetMeetingQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/meetings/{meetingId}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/meetings/{meetingId}` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/meetings/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}` |
| `meetingId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `MeetingDetailView` (ví dụ):
```json
{
  "meeting": {
    "meetingId": "11111111-1111-4111-8111-111111111111",
    "connectionId": "11111111-1111-4111-8111-111111111111",
    "title": "Ví dụ",
    "description": null,
    "meetingType": "Ví dụ",
    "locationText": null,
    "meetingUrl": null,
    "startsAt": "2026-11-22T09:00:00+07:00",
    "endsAt": "2026-11-22T09:00:00+07:00",
    "status": "ACTIVE",
    "createdByAccountId": "11111111-1111-4111-8111-111111111111",
    "createdAt": "2026-11-22T09:00:00+07:00",
    "version": 1
  },
  "participants": [
    {
      "meetingParticipantId": "11111111-1111-4111-8111-111111111111",
      "meetingId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "accountId": "11111111-1111-4111-8111-111111111111",
      "responseStatus": "ACTIVE",
      "respondedAt": null,
      "accountName": null,
      "companyName": null
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `meeting` | Trường `Meeting` của `MeetingDetailView` | `MeetingView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `meeting.meetingId` | Trường `MeetingId` của `MeetingDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `meeting.connectionId` | Trường `ConnectionId` của `MeetingDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `meeting.title` | Trường `Title` của `MeetingDetailView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `meeting.description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `meeting.meetingType` | Trường `MeetingType` của `MeetingDetailView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `meeting.locationText` | Trường `LocationText` của `MeetingDetailView` | `string` | Cho phép null | Xem Validation | `null` |
| `meeting.meetingUrl` | Trường `MeetingUrl` của `MeetingDetailView` | `string` | Cho phép null | Xem Validation | `null` |
| `meeting.startsAt` | Trường `StartsAt` của `MeetingDetailView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `meeting.endsAt` | Trường `EndsAt` của `MeetingDetailView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `meeting.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `meeting.createdByAccountId` | Trường `CreatedByAccountId` của `MeetingDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `meeting.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `meeting.version` | Trường `Version` của `MeetingDetailView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `participants` | Trường `Participants` của `MeetingDetailView` | `array<MeetingParticipantView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `participants[].meetingParticipantId` | Trường `MeetingParticipantId` của `MeetingDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `participants[].meetingId` | Trường `MeetingId` của `MeetingDetailView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `participants[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `participants[].accountId` | ID tài khoản | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `participants[].responseStatus` | Trường `ResponseStatus` của `MeetingDetailView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `participants[].respondedAt` | Trường `RespondedAt` của `MeetingDetailView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `participants[].accountName` | Trường `AccountName` của `MeetingDetailView` | `string` | Cho phép null | Xem Validation | `null` |
| `participants[].companyName` | Trường `CompanyName` của `MeetingDetailView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEETING_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `IAM_INVALID_REPRESENTATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/MeetingsController-Get-0936ec33e5c7-activity.svg)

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
    N3["MeetingsController.Get"]
    N2 --> N3
    N4["GetMeetingQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeetingStore.DetailAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-Get-0936ec33e5c7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `Get` |
| GetMeetingQueryHandler | `Handle` |
| MeetingStore | `DetailAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as GetMeetingQueryHandler
    participant P3 as MeetingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: DetailAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/companies/{companyId}/b2b/meetings/{meetingId}/history

Action: `History`.

### Overview

Đọc/tra cứu thao tác `History` của `MeetingsController`. Luồng được xử lý bởi `GetMeetingHistoryQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/history` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/meetings/{meetingId}/history` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/meetings/{meetingId}/history` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/meetings/11111111-1111-4111-8111-111111111111/history?page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/history` |
| `meetingId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/history` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "meetingHistoryId": "11111111-1111-4111-8111-111111111111",
      "meetingId": "11111111-1111-4111-8111-111111111111",
      "eventType": "Ví dụ",
      "details": null,
      "changedByAccountId": null,
      "occurredAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MeetingHistoryView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].meetingHistoryId` | Trường `MeetingHistoryId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].meetingId` | Trường `MeetingId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].eventType` | Trường `EventType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].details` | Trường `Details` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].changedByAccountId` | Trường `ChangedByAccountId` của `PagedResult` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].occurredAt` | Trường `OccurredAt` của `PagedResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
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
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEETING_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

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

![Activity Diagram](diagrams/MeetingsController-History-23b622a2f9f7-activity.svg)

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
    N3["MeetingsController.History"]
    N2 --> N3
    N4["GetMeetingHistoryQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeetingStore.HistoryAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-History-23b622a2f9f7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `History` |
| GetMeetingHistoryQueryHandler | `Handle` |
| MeetingStore | `HistoryAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as GetMeetingHistoryQueryHandler
    participant P3 as MeetingStore
    participant P4 as PostgreSQL
    P0->>P1: GET History
    P1->>P2: Handle
    P2->>P3: HistoryAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/companies/{companyId}/b2b/meetings/{meetingId}/accept

Action: `Accept`.

### Overview

Thực hiện thao tác `Accept` của `MeetingsController`. Luồng được xử lý bởi `AcceptMeetingCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/accept` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/meetings/{meetingId}/accept` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/meetings/{meetingId}/accept` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | `application/json` |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/meetings/11111111-1111-4111-8111-111111111111/accept HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json

{"expectedVersion": 1}
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/accept` |
| `meetingId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/accept` |

Gửi `expectedVersion` (int64) của lịch đang xem. Nếu đối tác đã đổi giờ, API trả 409 `MEETING_VERSION_CONFLICT`. Tải lại lịch để người dùng xem giờ mới trước khi quyết định.

### Response sample

Schema `MeetingView` (ví dụ):
```json
{
  "meetingId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "meetingType": "Ví dụ",
  "locationText": null,
  "meetingUrl": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "status": "ACTIVE",
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `meetingId` | Trường `MeetingId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `meetingType` | Trường `MeetingType` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `locationText` | Trường `LocationText` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `meetingUrl` | Trường `MeetingUrl` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MeetingView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEETING_CONNECTION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEETING_OWN_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEETING_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEETING_CONNECTED_CONNECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `MEETING_RESPONSE_WINDOW_ENDED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MEETING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_CONNECTION_PAIR` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MEETING_OWN_RESPONSE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `MEETING_RESPONSE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_TERMINAL` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MeetingsController-Accept-949ac133e28e-activity.svg)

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
    N3["MeetingsController.Accept"]
    N2 --> N3
    N4["AcceptMeetingCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeetingActions.RequireMeetingAsync"]
    N5 --> N6
    N7["MeetingStore.GetAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-Accept-949ac133e28e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `Accept` |
| AcceptMeetingCommandHandler | `Handle` |
| MeetingActions | `RequireMeetingAsync` |
| MeetingStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as AcceptMeetingCommandHandler
    participant P3 as MeetingActions
    participant P4 as MeetingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Accept
    P1->>P2: Handle
    P2->>P3: RequireMeetingAsync
    P3->>P4: GetAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/companies/{companyId}/b2b/meetings/{meetingId}/reschedule

Action: `Reschedule`.

### Overview

Thực hiện thao tác `Reschedule` của `MeetingsController`. Luồng được xử lý bởi `RescheduleMeetingCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/reschedule` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/meetings/{meetingId}/reschedule` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/meetings/{meetingId}/reschedule` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/meetings/11111111-1111-4111-8111-111111111111/reschedule HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/reschedule` |
| `meetingId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/reschedule` |

Body `input` — `RescheduleMeetingInput`:
```json
{
  "expectedVersion": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `RescheduleMeetingInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `RescheduleMeetingInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `RescheduleMeetingInput` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Response sample

Schema `MeetingView` (ví dụ):
```json
{
  "meetingId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "meetingType": "Ví dụ",
  "locationText": null,
  "meetingUrl": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "status": "ACTIVE",
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `meetingId` | Trường `MeetingId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `meetingType` | Trường `MeetingType` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `locationText` | Trường `LocationText` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `meetingUrl` | Trường `MeetingUrl` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MeetingView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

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
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEETING_OWN_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEETING_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEETING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MEETING_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_SCHEDULE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MEETING_URL` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_OFFLINE_MEETING_LOCATION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MEETING_LOCATION_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_OWN_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `MEETING_OWN_RESPONSE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| Theo middleware | `MEETING_RESPONSE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_TERMINAL` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MeetingsController-Reschedule-ade560e03368-activity.svg)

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
    N3["MeetingsController.Reschedule"]
    N2 --> N3
    N4["RescheduleMeetingCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeetingActions.RequireMeetingAsync"]
    N5 --> N6
    N7["MeetingStore.GetAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-Reschedule-ade560e03368-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `Reschedule` |
| RescheduleMeetingCommandHandler | `Handle` |
| MeetingActions | `RequireMeetingAsync` |
| MeetingStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as RescheduleMeetingCommandHandler
    participant P3 as MeetingActions
    participant P4 as MeetingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Reschedule
    P1->>P2: Handle
    P2->>P3: RequireMeetingAsync
    P3->>P4: GetAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/companies/{companyId}/b2b/meetings/{meetingId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `MeetingsController`. Luồng được xử lý bởi `CancelMeetingCommand`.

Chỉ hủy được trước giờ bắt đầu (`409 MEETING_ALREADY_STARTED`). Nếu người gọi là bên được mời và chưa trả lời một lịch đang `PROPOSED`, thao tác được ghi là từ chối: lịch sử ghi `DECLINED`, phát sự kiện `MeetingDeclined.v1` (thông báo "Lời mời lịch hẹn giao thương đã bị từ chối") và trả lại 1 lượt `B2B_MEETING_REQUEST` cho doanh nghiệp đề xuất ở hiệp hội đã dùng khi tạo lịch. Người đề xuất tự rút lịch hoặc hủy sau khi đã đồng ý thì ghi `CANCELLED` và không hoàn lượt.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/meetings/{meetingId}/cancel` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/meetings/{meetingId}/cancel` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/meetings/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/cancel` |
| `meetingId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/cancel` |

Body `input` — `MeetingVersionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `MeetingVersionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MeetingView` (ví dụ):
```json
{
  "meetingId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "meetingType": "Ví dụ",
  "locationText": null,
  "meetingUrl": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "status": "ACTIVE",
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `meetingId` | Trường `MeetingId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `meetingType` | Trường `MeetingType` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `locationText` | Trường `LocationText` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `meetingUrl` | Trường `MeetingUrl` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MeetingView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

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
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEETING_OWN_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEETING_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEETING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MEETING_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MEETING_COMPLETION_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_TERMINAL` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MeetingsController-Cancel-2e3418a1f3ad-activity.svg)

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
    N3["MeetingsController.Cancel"]
    N2 --> N3
    N4["CancelMeetingCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeetingActions.RequireMeetingAsync"]
    N5 --> N6
    N7["MeetingStore.GetAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-Cancel-2e3418a1f3ad-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `Cancel` |
| CancelMeetingCommandHandler | `Handle` |
| MeetingActions | `RequireMeetingAsync` |
| MeetingStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as CancelMeetingCommandHandler
    participant P3 as MeetingActions
    participant P4 as MeetingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: Handle
    P2->>P3: RequireMeetingAsync
    P3->>P4: GetAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/companies/{companyId}/b2b/meetings/{meetingId}/complete

Action: `Complete`.

### Overview

Thực hiện thao tác `Complete` của `MeetingsController`. Luồng được xử lý bởi `CompleteMeetingCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/complete` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/meetings/{meetingId}/complete` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/meetings/{meetingId}/complete` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/meetings/11111111-1111-4111-8111-111111111111/complete HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/complete` |
| `meetingId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/meetings/{meetingId:guid}/complete` |

Body `input` — `MeetingVersionInput`:
```json
{
  "expectedVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `expectedVersion` | Trường `ExpectedVersion` của `MeetingVersionInput` | `integer (int64)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MeetingView` (ví dụ):
```json
{
  "meetingId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "meetingType": "Ví dụ",
  "locationText": null,
  "meetingUrl": null,
  "startsAt": "2026-11-22T09:00:00+07:00",
  "endsAt": "2026-11-22T09:00:00+07:00",
  "status": "ACTIVE",
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `meetingId` | Trường `MeetingId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `meetingType` | Trường `MeetingType` của `MeetingView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `locationText` | Trường `LocationText` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `meetingUrl` | Trường `MeetingUrl` của `MeetingView` | `string` | Cho phép null | Xem Validation | `null` |
| `startsAt` | Trường `StartsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `endsAt` | Trường `EndsAt` của `MeetingView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `MeetingView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `version` | Trường `Version` của `MeetingView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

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
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MEETING_OWN_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MEETING_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MEETING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MEETING_HISTORY` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MEETING_COMPLETION_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_TERMINAL` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `MEETING_VERSION_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MeetingsController-Complete-a309af080a92-activity.svg)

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
    N3["MeetingsController.Complete"]
    N2 --> N3
    N4["CompleteMeetingCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MeetingActions.RequireMeetingAsync"]
    N5 --> N6
    N7["MeetingStore.GetAsync"]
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

![Sequence Diagram](diagrams/MeetingsController-Complete-a309af080a92-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MeetingsController | `Complete` |
| CompleteMeetingCommandHandler | `Handle` |
| MeetingActions | `RequireMeetingAsync` |
| MeetingStore | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MeetingsController
    participant P2 as CompleteMeetingCommandHandler
    participant P3 as MeetingActions
    participant P4 as MeetingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Complete
    P1->>P2: Handle
    P2->>P3: RequireMeetingAsync
    P3->>P4: GetAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
