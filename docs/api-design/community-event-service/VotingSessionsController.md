# VotingSessionsController

Community-Event — nội dung và sự kiện.
Nhóm API `VotingSessionsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/tenants/{tenantId}/voting-sessions` | `Create` | [Chi tiết](#1-post-apitenantstenantidvoting-sessions) |
| 2 | `GET` | `/api/tenants/{tenantId}/voting-sessions` | `List` | [Chi tiết](#2-get-apitenantstenantidvoting-sessions) |
| 3 | `GET` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}` | `Get` | [Chi tiết](#3-get-apitenantstenantidvoting-sessionssessionid) |
| 4 | `PUT` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}` | `Update` | [Chi tiết](#4-put-apitenantstenantidvoting-sessionssessionid) |
| 5 | `POST` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/open` | `Open` | [Chi tiết](#5-post-apitenantstenantidvoting-sessionssessionidopen) |
| 6 | `POST` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/close` | `Close` | [Chi tiết](#6-post-apitenantstenantidvoting-sessionssessionidclose) |
| 7 | `POST` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/cancel` | `Cancel` | [Chi tiết](#7-post-apitenantstenantidvoting-sessionssessionidcancel) |
| 8 | `POST` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/voter-list` | `TakeVoterList` | [Chi tiết](#8-post-apitenantstenantidvoting-sessionssessionidvoter-list) |
| 9 | `GET` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/results` | `Results` | [Chi tiết](#9-get-apitenantstenantidvoting-sessionssessionidresults) |
| 10 | `GET` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/participants` | `Participants` | [Chi tiết](#10-get-apitenantstenantidvoting-sessionssessionidparticipants) |
| 11 | `GET` | `/api/tenants/{tenantId}/voting-sessions/available` | `Available` | [Chi tiết](#11-get-apitenantstenantidvoting-sessionsavailable) |
| 12 | `GET` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/participation` | `Participation` | [Chi tiết](#12-get-apitenantstenantidvoting-sessionssessionidparticipation) |
| 13 | `POST` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/votes` | `Cast` | [Chi tiết](#13-post-apitenantstenantidvoting-sessionssessionidvotes) |
| 14 | `GET` | `/api/tenants/{tenantId}/voting-sessions/{sessionId}/published-results` | `Published` | [Chi tiết](#14-get-apitenantstenantidvoting-sessionssessionidpublished-results) |

## 1. POST /api/tenants/{tenantId}/voting-sessions

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `VotingSessionsController`. Luồng được xử lý bởi `CreateVotingSessionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |
| `VOTING_OPTIONS_DUPLICATE` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions` |

Body `request` — `VotingWriteRequest`:
```json
{
  "title": "Ví dụ",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "description": null,
  "options": [
    {
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `VotingWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `opensAt` | Trường `OpensAt` của `VotingWriteRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingWriteRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingWriteRequest` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `options` | Trường `Options` của `VotingWriteRequest` | `array<VotingOptionInput>` | Cho phép null | Xem Validation | `[{"optionText":"Ví dụ","sortOrder":1}]` |
| `options[].optionText` | Trường `OptionText` của `VotingWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingWriteRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingWriteRequest` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `VotingDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "DRAFT",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "eligibilitySnapshottedAt": null,
  "closedAt": null,
  "publishedAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null,
  "phase": "DRAFT",
  "eligibilitySnapshotFailures": 0,
  "eligibilitySnapshotFailedAt": null,
  "eligibilitySnapshotError": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"DRAFT"` |
| `opensAt` | Trường `OpensAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `eligibilitySnapshottedAt` | Trường `EligibilitySnapshottedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `publishedAt` | Trường `PublishedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `options` | Trường `Options` của `VotingDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SCHEDULED`, `PREPARING`, `VOTING`, `CLOSED`, `CANCELLED`; không xét `closesAt` | `"DRAFT"` |
| `eligibilitySnapshotFailures` | Số lần chốt danh sách cử tri thất bại | `integer` | Không nullable theo kiểu | Từ 0; không tăng sau khi đã chốt | `0` |
| `eligibilitySnapshotFailedAt` | Thời điểm lần chốt thất bại gần nhất | `string (ISO-8601)` | Cho phép null | Null khi chưa thất bại lần nào | `null` |
| `eligibilitySnapshotError` | Mã lỗi của lần chốt thất bại gần nhất | `string` | Cho phép null | `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `COMMUNITY_TEXT_INVALID` | title |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `VOTING_DECISION_INVALID` | decisionRule |
| Theo middleware | `VOTING_OPTION_INVALID` | options |
| Theo middleware | `VOTING_THRESHOLD_INVALID` | thresholdPercent |
| Theo middleware | `VOTING_TIME_INVALID` | closesAt |
| Theo middleware | `VOTING_TURNOUT_INVALID` | minimumTurnoutPercent |
| Theo middleware | `VOTING_VISIBILITY_INVALID` | resultVisibility |
| Theo middleware | `VotingStateException` | Voting configuration is frozen. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Create-3068b8a52509-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Create"]
    N1 --> N2
    N3["CreateVotingSessionCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.CreateAsync"]
    N4 --> N5
    N6["PostgreSQL"]
    N5 --> N6
    N7["Trả HTTP 201"]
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

![Sequence Diagram](diagrams/VotingSessionsController-Create-3068b8a52509-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Create` |
| CreateVotingSessionCommandHandler | `Handle` |
| VotingStore | `CreateAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as CreateVotingSessionCommandHandler
    participant P3 as VotingStore
    participant P4 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: CreateAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 201
```

</details>

## 2. GET /api/tenants/{tenantId}/voting-sessions

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `VotingSessionsController`. Luồng được xử lý bởi `GetVotingSessionsQuery`.

Truy vấn đọc của người quản lý không yêu cầu tính năng `VOTING` của gói, để xem lại phiên cũ sau khi gói thay đổi.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_READ` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `status` | query | `string` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "votingSessionId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "status": "CLOSED",
      "opensAt": "2026-11-22T09:00:00+07:00",
      "closesAt": "2026-11-22T17:00:00+07:00",
      "closedAt": "2026-11-22T15:00:00+07:00",
      "hasVoted": false,
      "phase": "CLOSED"
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<VotingSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].votingSessionId` | Trường `VotingSessionId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"CLOSED"` |
| `items[].opensAt` | Trường `OpensAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].closesAt` | Hạn nhận phiếu theo lịch | `string (ISO-8601)` | Không nullable theo kiểu | Sau `opensAt` | `"2026-11-22T17:00:00+07:00"` |
| `items[].closedAt` | Thời điểm máy chủ ghi nhận đóng phiên | `string (ISO-8601)` | Cho phép null | Có thể khác `closesAt` | `"2026-11-22T15:00:00+07:00"` |
| `items[].hasVoted` | Trường `HasVoted` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Cho phép null | Giá trị như `VotingDto.phase` | `"CLOSED"` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-List-fd58c62d5534-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.List"]
    N1 --> N2
    N3["GetVotingSessionsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.ListAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/VotingSessionsController-List-fd58c62d5534-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `List` |
| GetVotingSessionsQueryHandler | `Handle` |
| VotingStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as GetVotingSessionsQueryHandler
    participant P3 as VotingStore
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

## 3. GET /api/tenants/{tenantId}/voting-sessions/{sessionId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `VotingSessionsController`. Luồng được xử lý bởi `GetVotingSessionQuery`.

Truy vấn đọc của người quản lý không yêu cầu tính năng `VOTING` của gói, để xem lại phiên cũ sau khi gói thay đổi.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_READ` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VotingDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "DRAFT",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "eligibilitySnapshottedAt": null,
  "closedAt": null,
  "publishedAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null,
  "phase": "DRAFT",
  "eligibilitySnapshotFailures": 0,
  "eligibilitySnapshotFailedAt": null,
  "eligibilitySnapshotError": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"DRAFT"` |
| `opensAt` | Trường `OpensAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `eligibilitySnapshottedAt` | Trường `EligibilitySnapshottedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `publishedAt` | Trường `PublishedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `options` | Trường `Options` của `VotingDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SCHEDULED`, `PREPARING`, `VOTING`, `CLOSED`, `CANCELLED`; không xét `closesAt` | `"DRAFT"` |
| `eligibilitySnapshotFailures` | Số lần chốt danh sách cử tri thất bại | `integer` | Không nullable theo kiểu | Từ 0; không tăng sau khi đã chốt | `0` |
| `eligibilitySnapshotFailedAt` | Thời điểm lần chốt thất bại gần nhất | `string (ISO-8601)` | Cho phép null | Null khi chưa thất bại lần nào | `null` |
| `eligibilitySnapshotError` | Mã lỗi của lần chốt thất bại gần nhất | `string` | Cho phép null | `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Get-8c3eb5bf2456-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Get"]
    N1 --> N2
    N3["GetVotingSessionQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/VotingSessionsController-Get-8c3eb5bf2456-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Get` |
| GetVotingSessionQueryHandler | `Handle` |
| VotingStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as GetVotingSessionQueryHandler
    participant P3 as VotingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. PUT /api/tenants/{tenantId}/voting-sessions/{sessionId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `VotingSessionsController`. Luồng được xử lý bởi `UpdateVotingSessionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |
| `VOTING_OPTIONS_DUPLICATE` |
| `COMMUNITY_TEXT_INVALID` |

### Request sample

```http
PUT /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}` |

Body `request` — `VotingWriteRequest`:
```json
{
  "title": "Ví dụ",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "description": null,
  "options": [
    {
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `VotingWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `opensAt` | Trường `OpensAt` của `VotingWriteRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingWriteRequest` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingWriteRequest` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `options` | Trường `Options` của `VotingWriteRequest` | `array<VotingOptionInput>` | Cho phép null | Xem Validation | `[{"optionText":"Ví dụ","sortOrder":1}]` |
| `options[].optionText` | Trường `OptionText` của `VotingWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingWriteRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingWriteRequest` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `VotingDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "DRAFT",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "eligibilitySnapshottedAt": null,
  "closedAt": null,
  "publishedAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null,
  "phase": "DRAFT",
  "eligibilitySnapshotFailures": 0,
  "eligibilitySnapshotFailedAt": null,
  "eligibilitySnapshotError": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"DRAFT"` |
| `opensAt` | Trường `OpensAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `eligibilitySnapshottedAt` | Trường `EligibilitySnapshottedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `publishedAt` | Trường `PublishedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `options` | Trường `Options` của `VotingDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SCHEDULED`, `PREPARING`, `VOTING`, `CLOSED`, `CANCELLED`; không xét `closesAt` | `"DRAFT"` |
| `eligibilitySnapshotFailures` | Số lần chốt danh sách cử tri thất bại | `integer` | Không nullable theo kiểu | Từ 0; không tăng sau khi đã chốt | `0` |
| `eligibilitySnapshotFailedAt` | Thời điểm lần chốt thất bại gần nhất | `string (ISO-8601)` | Cho phép null | Null khi chưa thất bại lần nào | `null` |
| `eligibilitySnapshotError` | Mã lỗi của lần chốt thất bại gần nhất | `string` | Cho phép null | `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `COMMUNITY_TEXT_INVALID` | title |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `VOTING_DECISION_INVALID` | decisionRule |
| Theo middleware | `VOTING_OPTION_INVALID` | options |
| Theo middleware | `VOTING_THRESHOLD_INVALID` | thresholdPercent |
| Theo middleware | `VOTING_TIME_INVALID` | closesAt |
| Theo middleware | `VOTING_TURNOUT_INVALID` | minimumTurnoutPercent |
| Theo middleware | `VOTING_VISIBILITY_INVALID` | resultVisibility |
| Theo middleware | `VotingStateException` | Voting configuration is frozen. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Update-1077937cc52a-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Update"]
    N1 --> N2
    N3["UpdateVotingSessionCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingAccess.WithLockAsync"]
    N4 --> N5
    N6["VotingStore.WithLockedAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/VotingSessionsController-Update-1077937cc52a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Update` |
| UpdateVotingSessionCommandHandler | `Handle` |
| VotingAccess | `WithLockAsync` |
| VotingStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as UpdateVotingSessionCommandHandler
    participant P3 as VotingAccess
    participant P4 as VotingStore
    participant P5 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: Handle
    P2->>P3: WithLockAsync
    P3->>P4: WithLockedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/tenants/{tenantId}/voting-sessions/{sessionId}/open

Action: `Open`.

### Overview

Thực hiện thao tác `Open` của `VotingSessionsController`. Luồng được xử lý bởi `OpenVotingSessionCommand`.

Mở phiên khóa cấu hình. Danh sách bỏ phiếu được chốt tại thời điểm bắt đầu (`opensAt`): nếu đã qua giờ bắt đầu thì chốt ngay, nếu chưa thì tiến trình nền chốt đúng lúc bắt đầu từ các hội viên còn hiệu lực khi đó; `eligibilitySnapshottedAt` là null cho đến lúc chốt. Thông báo mời bỏ phiếu (`VOTING_OPENED`) gửi khi chốt danh sách. Bản nháp đã quá thời điểm đóng không mở được (`COMMUNITY_TIME_EXPIRED`). Một ngày trước khi đóng, doanh nghiệp chưa bỏ phiếu nhận nhắc nhở (`VOTING_UPDATED`) nếu phiên kéo dài hơn một ngày.

Mở trước `opensAt` chỉ khóa cấu hình (`phase = SCHEDULED`). Lúc `opensAt`, worker kiểm tra gói còn tính năng `VOTING` rồi chốt danh sách bằng token dịch vụ (không cần người đăng nhập) và gửi `VOTING_OPENED`. Gói đã tắt biểu quyết thì không chốt, không mời hội viên và ghi `VOTING_DISABLED` lên phiên. Chốt thất bại thì phiên ở `PREPARING`, lỗi được ghi lên phiên và người quản lý có thể chốt ngay qua mục 8; đến `closesAt` vẫn chưa chốt thì phiên tự hủy.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/open` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/open` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/open` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |
| `VOTING_OPTIONS_DUPLICATE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/open HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/open` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/open` |

Body `request` — `VotingEligibilityRequest`:
```json
{}
```

Payload JSON được kiểm tra theo các quy tắc tại phần Validation.

### Response sample

Schema `VotingDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "DRAFT",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "eligibilitySnapshottedAt": null,
  "closedAt": null,
  "publishedAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null,
  "phase": "DRAFT",
  "eligibilitySnapshotFailures": 0,
  "eligibilitySnapshotFailedAt": null,
  "eligibilitySnapshotError": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"DRAFT"` |
| `opensAt` | Trường `OpensAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `eligibilitySnapshottedAt` | Trường `EligibilitySnapshottedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `publishedAt` | Trường `PublishedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `options` | Trường `Options` của `VotingDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SCHEDULED`, `PREPARING`, `VOTING`, `CLOSED`, `CANCELLED`; không xét `closesAt` | `"DRAFT"` |
| `eligibilitySnapshotFailures` | Số lần chốt danh sách cử tri thất bại | `integer` | Không nullable theo kiểu | Từ 0; không tăng sau khi đã chốt | `0` |
| `eligibilitySnapshotFailedAt` | Thời điểm lần chốt thất bại gần nhất | `string (ISO-8601)` | Cho phép null | Null khi chưa thất bại lần nào | `null` |
| `eligibilitySnapshotError` | Mã lỗi của lần chốt thất bại gần nhất | `string` | Cho phép null | `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 400 | `COMMUNITY_TIME_EXPIRED` | Đã quá thời gian – cần sửa lại thời gian đóng trước khi mở. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `VotingStateException` | Voting configuration is frozen. |
| Theo middleware | `VotingStateException` | At least two options are required. |
| Theo middleware | `VotingStateException` | Voting window has ended. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Open-bb566af713e4-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Open"]
    N1 --> N2
    N3["OpenVotingSessionCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingAccess.WithLockAsync"]
    N4 --> N5
    N6["VotingStore.WithLockedAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/VotingSessionsController-Open-bb566af713e4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Open` |
| OpenVotingSessionCommandHandler | `Handle` |
| VotingAccess | `WithLockAsync` |
| VotingStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as OpenVotingSessionCommandHandler
    participant P3 as VotingAccess
    participant P4 as VotingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Open
    P1->>P2: Handle
    P2->>P3: WithLockAsync
    P3->>P4: WithLockedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/tenants/{tenantId}/voting-sessions/{sessionId}/close

Action: `Close`.

### Overview

Đóng phiên đang mở. Với `PUBLISHED_AFTER_CLOSE`, kết quả tổng hợp được công bố trong cùng giao dịch và `publishedAt` bằng `closedAt`. Với `INTERNAL_ONLY`, `publishedAt` là null. Worker áp dụng cùng quy tắc khi phiên hết giờ. Đóng trước `closesAt` (đóng sớm) phải có lý do: lý do lưu ở `closeReason` và gửi kèm thông báo `VOTING_UPDATED` cho hội viên đủ điều kiện. Phiên chưa đến giờ bắt đầu không đóng được, chỉ hủy.

Không yêu cầu tính năng `VOTING` của gói: phiên đang mở vẫn kết thúc được khi gói thay đổi.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/close` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/close` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/close` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json (tùy chọn) |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/close HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/close` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/close` |

Body `request` — `LifecycleReasonRequest` (tùy chọn, có thể bỏ trống body):
```json
{
  "reason": "Đã đủ số phiếu"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Lý do; gửi kèm thông báo cho người liên quan | `string` | Bắt buộc khi đóng trước `closesAt` | Tối đa 500 ký tự, không chứa ký tự điều khiển | `"Đã đủ số phiếu"` |

### Response sample

Schema `VotingDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "DRAFT",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "eligibilitySnapshottedAt": null,
  "closedAt": null,
  "publishedAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null,
  "phase": "DRAFT",
  "eligibilitySnapshotFailures": 0,
  "eligibilitySnapshotFailedAt": null,
  "eligibilitySnapshotError": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"DRAFT"` |
| `opensAt` | Trường `OpensAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `eligibilitySnapshottedAt` | Trường `EligibilitySnapshottedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `publishedAt` | Trường `PublishedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `options` | Trường `Options` của `VotingDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SCHEDULED`, `PREPARING`, `VOTING`, `CLOSED`, `CANCELLED`; không xét `closesAt` | `"DRAFT"` |
| `eligibilitySnapshotFailures` | Số lần chốt danh sách cử tri thất bại | `integer` | Không nullable theo kiểu | Từ 0; không tăng sau khi đã chốt | `0` |
| `eligibilitySnapshotFailedAt` | Thời điểm lần chốt thất bại gần nhất | `string (ISO-8601)` | Cho phép null | Null khi chưa thất bại lần nào | `null` |
| `eligibilitySnapshotError` | Mã lỗi của lần chốt thất bại gần nhất | `string` | Cho phép null | `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `COMMUNITY_TEXT_INVALID` | Thiếu lý do khi đóng sớm, hoặc lý do quá 500 ký tự. |
| 409 | `VotingStateException` | Phiên chưa mở hoặc chưa đến giờ bắt đầu. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `VotingStateException` | Only OPEN sessions may close. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Close-377a573f82a5-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Close"]
    N1 --> N2
    N3["CloseVotingSessionCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingAccess.WithLockAsync"]
    N4 --> N5
    N6["VotingStore.WithLockedAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/VotingSessionsController-Close-377a573f82a5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Close` |
| CloseVotingSessionCommandHandler | `Handle` |
| VotingAccess | `WithLockAsync` |
| VotingStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as CloseVotingSessionCommandHandler
    participant P3 as VotingAccess
    participant P4 as VotingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Close
    P1->>P2: Handle
    P2->>P3: WithLockAsync
    P3->>P4: WithLockedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/tenants/{tenantId}/voting-sessions/{sessionId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `VotingSessionsController`. Luồng được xử lý bởi `CancelVotingSessionCommand`.

Hủy bản nháp không cần lý do. Hủy phiên đang mở phải có lý do (`cancellationReason`): phiếu đã bỏ được giữ để đối chiếu nhưng kết quả không bao giờ được công bố; hội viên đủ điều kiện nhận thông báo `VOTING_UPDATED` kèm lý do.

Không yêu cầu tính năng `VOTING` của gói: phiên đang mở vẫn kết thúc được khi gói thay đổi.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/cancel` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/cancel` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json (tùy chọn) |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_MANAGE` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/cancel` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/cancel` |

Body `request` — `LifecycleReasonRequest` (tùy chọn, có thể bỏ trống body):
```json
{
  "reason": "Sai nội dung phương án"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Lý do; gửi kèm thông báo cho người liên quan | `string` | Bắt buộc khi phiên đang mở | Tối đa 500 ký tự, không chứa ký tự điều khiển | `"Sai nội dung phương án"` |

### Response sample

Schema `VotingDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "DRAFT",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "eligibilitySnapshottedAt": null,
  "closedAt": null,
  "publishedAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null,
  "phase": "DRAFT",
  "eligibilitySnapshotFailures": 0,
  "eligibilitySnapshotFailedAt": null,
  "eligibilitySnapshotError": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"DRAFT"` |
| `opensAt` | Trường `OpensAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `eligibilitySnapshottedAt` | Trường `EligibilitySnapshottedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `publishedAt` | Trường `PublishedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `options` | Trường `Options` của `VotingDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SCHEDULED`, `PREPARING`, `VOTING`, `CLOSED`, `CANCELLED`; không xét `closesAt` | `"DRAFT"` |
| `eligibilitySnapshotFailures` | Số lần chốt danh sách cử tri thất bại | `integer` | Không nullable theo kiểu | Từ 0; không tăng sau khi đã chốt | `0` |
| `eligibilitySnapshotFailedAt` | Thời điểm lần chốt thất bại gần nhất | `string (ISO-8601)` | Cho phép null | Null khi chưa thất bại lần nào | `null` |
| `eligibilitySnapshotError` | Mã lỗi của lần chốt thất bại gần nhất | `string` | Cho phép null | `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `COMMUNITY_TEXT_INVALID` | Thiếu lý do khi hủy phiên đang mở, hoặc lý do quá 500 ký tự. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `VotingStateException` | Session cannot be cancelled. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Cancel-826adad963e4-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Cancel"]
    N1 --> N2
    N3["CancelVotingSessionCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingAccess.WithLockAsync"]
    N4 --> N5
    N6["VotingStore.WithLockedAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/VotingSessionsController-Cancel-826adad963e4-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Cancel` |
| CancelVotingSessionCommandHandler | `Handle` |
| VotingAccess | `WithLockAsync` |
| VotingStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as CancelVotingSessionCommandHandler
    participant P3 as VotingAccess
    participant P4 as VotingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: Handle
    P2->>P3: WithLockAsync
    P3->>P4: WithLockedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/tenants/{tenantId}/voting-sessions/{sessionId}/voter-list

Action: `TakeVoterList`.

### Overview

Chốt danh sách cử tri ngay cho phiên đang mở đã đến `opensAt` nhưng chưa có danh sách (`phase = PREPARING`), ví dụ khi dịch vụ hội viên tạm lỗi lúc bắt đầu. Bình thường worker tự chốt lúc `opensAt` và thử lại khoảng 15 giây một lần; endpoint này cho người quản lý thử ngay thay vì chờ.

Danh sách gồm mọi hội viên còn hiệu lực tại thời điểm chốt (tối đa 10.000). Chốt thành công gửi `VOTING_OPENED` cho đúng danh sách đã chốt. Endpoint dùng chung khóa phiên với worker: lần đến sau thấy danh sách đã có và trả phiên như hiện tại, không chốt lại và không gửi thông báo lần hai. Khi tra cứu hội viên thất bại, lỗi được ghi lên phiên (`eligibilitySnapshotFailures`, `eligibilitySnapshotFailedAt`, `eligibilitySnapshotError`) rồi trả về cho người gọi.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/voter-list` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/voter-list` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/voter-list` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_MANAGE` |
| `Tính năng VOTING của gói nền tảng` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/voter-list HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/voter-list` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/voter-list` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VotingDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "DRAFT",
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T09:00:00+07:00",
  "resultVisibility": "INTERNAL_ONLY",
  "decisionRule": "Ví dụ",
  "thresholdPercent": null,
  "eligibilitySnapshottedAt": null,
  "closedAt": null,
  "publishedAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "minimumTurnoutPercent": null,
  "phase": "DRAFT",
  "eligibilitySnapshotFailures": 0,
  "eligibilitySnapshotFailedAt": null,
  "eligibilitySnapshotError": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"DRAFT"` |
| `opensAt` | Trường `OpensAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Trường `ClosesAt` của `VotingDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `resultVisibility` | Trường `ResultVisibility` của `VotingDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INTERNAL_ONLY`, `PUBLISHED_AFTER_CLOSE` | `"INTERNAL_ONLY"` |
| `decisionRule` | Trường `DecisionRule` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `eligibilitySnapshottedAt` | Trường `EligibilitySnapshottedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closedAt` | Trường `ClosedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `publishedAt` | Trường `PublishedAt` của `VotingDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `options` | Trường `Options` của `VotingDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SCHEDULED`, `PREPARING`, `VOTING`, `CLOSED`, `CANCELLED`; không xét `closesAt` | `"DRAFT"` |
| `eligibilitySnapshotFailures` | Số lần chốt danh sách cử tri thất bại | `integer` | Không nullable theo kiểu | Từ 0; không tăng sau khi đã chốt | `0` |
| `eligibilitySnapshotFailedAt` | Thời điểm lần chốt thất bại gần nhất | `string (ISO-8601)` | Cho phép null | Null khi chưa thất bại lần nào | `null` |
| `eligibilitySnapshotError` | Mã lỗi của lần chốt thất bại gần nhất | `string` | Cho phép null | `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED` | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | `UnauthenticatedException` | Chưa đăng nhập. |
| 403 | `ForbiddenException` | Thiếu `COMMUNITY_VOTING_MANAGE` hoặc sai hiệp hội. |
| 403 | `VOTING_DISABLED` | Gói của hiệp hội hiện không có tính năng biểu quyết. |
| 404 | `NotFoundException` | Không tìm thấy phiên trong hiệp hội. |
| 409 | `VOTING_VOTER_LIST_NOT_DUE` | Phiên không đang mở, chưa đến `opensAt` hoặc đã qua `closesAt`. |
| 503 | `ExternalDependencyUnavailableException` | Dịch vụ hội viên không phản hồi; ghi `MEMBERSHIP_DIRECTORY_UNAVAILABLE` lên phiên. |
| 503 | `COMMUNITY_LOOKUP_TOO_LARGE` | Hiệp hội vượt 10.000 hội viên của một phiên; ghi cùng mã lên phiên. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "Conflict",
  "code": "VOTING_VOTER_LIST_NOT_DUE"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-TakeVoterList-9edc2b8562a7-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.TakeVoterList"]
    N1 --> N2
    N3["TakeVoterListCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingAccess.WithLockAsync"]
    N4 --> N5
    N6["VotingStore.WithLockedAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/VotingSessionsController-TakeVoterList-9edc2b8562a7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `TakeVoterList` |
| TakeVoterListCommandHandler | `Handle` |
| VotingAccess | `WithLockAsync` |
| VotingStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as TakeVoterListCommandHandler
    participant P3 as VotingAccess
    participant P4 as VotingStore
    participant P5 as PostgreSQL
    P0->>P1: POST TakeVoterList
    P1->>P2: Handle
    P2->>P3: WithLockAsync
    P3->>P4: WithLockedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. GET /api/tenants/{tenantId}/voting-sessions/{sessionId}/results

Action: `Results`.

### Overview

Đọc/tra cứu thao tác `Results` của `VotingSessionsController`. Luồng được xử lý bởi `GetVotingResultsQuery`.

Truy vấn đọc của người quản lý không yêu cầu tính năng `VOTING` của gói, để xem lại phiên cũ sau khi gói thay đổi.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/results` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/results` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/results` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_READ` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/results HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/results` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/results` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VotingResults` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "totalEligible": 1,
  "totalVotesCast": 1,
  "turnoutPercentage": 1,
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "count": 1,
      "percentage": 1
    }
  ],
  "decision": {
    "rule": "Ví dụ",
    "qualifyingOptionIds": [
      "11111111-1111-4111-8111-111111111111"
    ],
    "isTie": false
  },
  "minimumTurnoutPercent": null,
  "requiredVotes": 1,
  "quorumReached": false,
  "recognized": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingResults` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `totalEligible` | Trường `TotalEligible` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalVotesCast` | Trường `TotalVotesCast` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `turnoutPercentage` | Trường `TurnoutPercentage` của `VotingResults` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `options` | Trường `Options` của `VotingResults` | `array<VotingOptionResult>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingResults` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingResults` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].count` | Trường `Count` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `options[].percentage` | Trường `Percentage` của `VotingResults` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `decision` | Trường `Decision` của `VotingResults` | `VotingDecision` | Cho phép null | Xem Validation | `{"rule":"Ví dụ","qualifyingOptionIds":["11111111-1111-4111-8111-111111111111"],"isTie":false}` |
| `decision.rule` | Trường `Rule` của `VotingResults` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `decision.qualifyingOptionIds` | Trường `QualifyingOptionIds` của `VotingResults` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `decision.isTie` | Trường `IsTie` của `VotingResults` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingResults` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `requiredVotes` | Trường `RequiredVotes` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `quorumReached` | Trường `QuorumReached` của `VotingResults` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `recognized` | Trường `Recognized` của `VotingResults` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Results-265dd3353c04-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Results"]
    N1 --> N2
    N3["GetVotingResultsQueryHandler.WithVotingReadLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.WithReadLockAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/VotingSessionsController-Results-265dd3353c04-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Results` |
| GetVotingResultsQueryHandler | `WithVotingReadLockAsync` |
| VotingStore | `WithReadLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as GetVotingResultsQueryHandler
    participant P3 as VotingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Results
    P1->>P2: WithVotingReadLockAsync
    P2->>P3: WithReadLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. GET /api/tenants/{tenantId}/voting-sessions/{sessionId}/participants

Action: `Participants`.

### Overview

Đọc/tra cứu thao tác `Participants` của `VotingSessionsController`. Luồng được xử lý bởi `GetVotingParticipantsQuery`.

Truy vấn đọc của người quản lý không yêu cầu tính năng `VOTING` của gói, để xem lại phiên cũ sau khi gói thay đổi.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/participants` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/participants` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/participants` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_VOTING_READ` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/participants?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/participants` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/participants` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `hasVoted` | query | `boolean` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "hasVoted": false,
      "companyName": "Ví dụ"
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<VotingParticipantView>` | Không nullable theo kiểu | Xem Validation | `[{"membershipId":"11111111-1111-4111-8111-111111111111","hasVoted":false,"companyName":"Ví dụ"}]` |
| `items[].membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].hasVoted` | Trường `HasVoted` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].companyName` | Trường `CompanyName` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Participants-ef73c7829947-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Participants"]
    N1 --> N2
    N3["GetVotingParticipantsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/VotingSessionsController-Participants-ef73c7829947-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Participants` |
| GetVotingParticipantsQueryHandler | `Handle` |
| VotingStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as GetVotingParticipantsQueryHandler
    participant P3 as VotingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Participants
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 11. GET /api/tenants/{tenantId}/voting-sessions/available

Action: `Available`.

### Overview

Đọc/tra cứu thao tác `Available` của `VotingSessionsController`. Luồng được xử lý bởi `GetAvailableVotingSessionsQuery`.

Chỉ `BUSINESS_OWNER` có công ty. 403 có `code`: `VOTING_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `VOTING_MEMBERSHIP_REQUIRED` (không có hội viên còn hiệu lực), `VOTING_DISABLED` (danh sách chờ bỏ phiếu khi gói không có biểu quyết). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/available` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/available` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/available` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/available?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/available` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `view` | query | `string` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "votingSessionId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "status": "CLOSED",
      "opensAt": "2026-11-22T09:00:00+07:00",
      "closesAt": "2026-11-22T17:00:00+07:00",
      "closedAt": "2026-11-22T15:00:00+07:00",
      "hasVoted": false,
      "phase": "CLOSED"
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<VotingSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].votingSessionId` | Trường `VotingSessionId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"CLOSED"` |
| `items[].opensAt` | Trường `OpensAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].closesAt` | Hạn nhận phiếu theo lịch | `string (ISO-8601)` | Không nullable theo kiểu | Sau `opensAt` | `"2026-11-22T17:00:00+07:00"` |
| `items[].closedAt` | Thời điểm máy chủ ghi nhận đóng phiên | `string (ISO-8601)` | Cho phép null | Có thể khác `closesAt` | `"2026-11-22T15:00:00+07:00"` |
| `items[].hasVoted` | Trường `HasVoted` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Cho phép null | Giá trị như `VotingDto.phase` | `"CLOSED"` |
| `totalCount` | Tổng số phần tử | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Available-97f14794cdd8-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Available"]
    N1 --> N2
    N3["GetAvailableVotingSessionsQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.ListAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/VotingSessionsController-Available-97f14794cdd8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Available` |
| GetAvailableVotingSessionsQueryHandler | `Handle` |
| VotingStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as GetAvailableVotingSessionsQueryHandler
    participant P3 as VotingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Available
    P1->>P2: Handle
    P2->>P3: ListAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 12. GET /api/tenants/{tenantId}/voting-sessions/{sessionId}/participation

Action: `Participation`.

### Overview

Đọc/tra cứu thao tác `Participation` của `VotingSessionsController`. Luồng được xử lý bởi `GetVotingParticipationQuery`.

Chỉ `BUSINESS_OWNER` có công ty. 403 có `code`: `VOTING_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `VOTING_MEMBERSHIP_REQUIRED` (không có hội viên còn hiệu lực), `VOTING_NOT_ELIGIBLE` (doanh nghiệp không có trong danh sách đã chốt). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/participation` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/participation` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/participation` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/participation HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/participation` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/participation` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VotingParticipationDto` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "status": "CLOSED",
  "eligible": true,
  "hasVoted": false,
  "opensAt": "2026-11-22T09:00:00+07:00",
  "closesAt": "2026-11-22T17:00:00+07:00",
  "closedAt": "2026-11-22T15:00:00+07:00",
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "sortOrder": 1
    }
  ],
  "description": null,
  "decisionRule": null,
  "thresholdPercent": null,
  "minimumTurnoutPercent": null,
  "cancellationReason": null,
  "closeReason": "Đại hội kết thúc sớm.",
  "resultVisibility": "PUBLISHED_AFTER_CLOSE",
  "publishedAt": "2026-11-22T15:00:00+07:00",
  "phase": "CLOSED"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingParticipationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `VotingParticipationDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED` | `"CLOSED"` |
| `eligible` | Trường `Eligible` của `VotingParticipationDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `hasVoted` | Trường `HasVoted` của `VotingParticipationDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `VotingParticipationDto` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `closesAt` | Hạn nhận phiếu theo lịch | `string (ISO-8601)` | Không nullable theo kiểu | Sau `opensAt` | `"2026-11-22T17:00:00+07:00"` |
| `closedAt` | Thời điểm máy chủ ghi nhận đóng phiên | `string (ISO-8601)` | Cho phép null | Có thể khác `closesAt` | `"2026-11-22T15:00:00+07:00"` |
| `options` | Trường `Options` của `VotingParticipationDto` | `array<VotingOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"votingOptionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingParticipationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingParticipationDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].sortOrder` | Trường `SortOrder` của `VotingParticipationDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `decisionRule` | Trường `DecisionRule` của `VotingParticipationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `thresholdPercent` | Trường `ThresholdPercent` của `VotingParticipationDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingParticipationDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `cancellationReason` | Lý do hủy phiên | `string` | Cho phép null | Phiên đã hủy | `null` |
| `closeReason` | Lý do đóng sớm | `string` | Cho phép null | Đóng trước `closesAt` | `"Đại hội kết thúc sớm."` |
| `resultVisibility` | Phạm vi xem kết quả | `enum (string)` | Cho phép null | `INTERNAL_ONLY` hoặc `PUBLISHED_AFTER_CLOSE` | `"PUBLISHED_AFTER_CLOSE"` |
| `publishedAt` | Thời điểm công bố cho hội viên | `string (ISO-8601)` | Cho phép null | Để trống khi chưa công bố hoặc chỉ dùng nội bộ | `"2026-11-22T15:00:00+07:00"` |
| `phase` | Giai đoạn do Backend tính tại thời điểm đọc | `enum (string)` | Cho phép null | Giá trị như `VotingDto.phase` | `"CLOSED"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Participation-4dfc0df78377-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Participation"]
    N1 --> N2
    N3["GetVotingParticipationQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.FindAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/VotingSessionsController-Participation-4dfc0df78377-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Participation` |
| GetVotingParticipationQueryHandler | `Handle` |
| VotingStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as GetVotingParticipationQueryHandler
    participant P3 as VotingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Participation
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 13. POST /api/tenants/{tenantId}/voting-sessions/{sessionId}/votes

Action: `Cast`.

### Overview

Thực hiện thao tác `Cast` của `VotingSessionsController`. Luồng được xử lý bởi `CastVoteCommand`.

Chỉ `BUSINESS_OWNER` có công ty. 403 có `code`: `VOTING_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `VOTING_MEMBERSHIP_REQUIRED` (không có hội viên còn hiệu lực), `VOTING_DISABLED`, `VOTING_NOT_ELIGIBLE`. Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/votes` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/votes` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/votes` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/votes HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/votes` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/votes` |

Body `request` — `CastVoteRequest`:
```json
{
  "votingOptionId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingOptionId` | Trường `VotingOptionId` của `CastVoteRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `VoteReceipt` (ví dụ):
```json
{
  "accepted": true,
  "votedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `accepted` | Trường `Accepted` của `VoteReceipt` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `votedAt` | Trường `VotedAt` của `VoteReceipt` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `VotingStateException` | Voting is not open at this time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Cast-cde30bfb44f6-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Cast"]
    N1 --> N2
    N3["CastVoteCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingAccess.WithLockAsync"]
    N4 --> N5
    N6["VotingStore.WithLockedAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200"]
    N7 --> N8
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N4 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N8 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/VotingSessionsController-Cast-cde30bfb44f6-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Cast` |
| CastVoteCommandHandler | `Handle` |
| VotingAccess | `WithLockAsync` |
| VotingStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as CastVoteCommandHandler
    participant P3 as VotingAccess
    participant P4 as VotingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Cast
    P1->>P2: Handle
    P2->>P3: WithLockAsync
    P3->>P4: WithLockedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 14. GET /api/tenants/{tenantId}/voting-sessions/{sessionId}/published-results

Action: `Published`.

### Overview

Đọc/tra cứu thao tác `Published` của `VotingSessionsController`. Luồng được xử lý bởi `GetPublishedVotingResultsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/published-results` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/voting-sessions/{sessionId}/published-results` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/voting-sessions/{sessionId}/published-results` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/voting-sessions/11111111-1111-4111-8111-111111111111/published-results HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/published-results` |
| `sessionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/voting-sessions/{sessionId:guid}/published-results` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `VotingResults` (ví dụ):
```json
{
  "votingSessionId": "11111111-1111-4111-8111-111111111111",
  "totalEligible": 1,
  "totalVotesCast": 1,
  "turnoutPercentage": 1,
  "options": [
    {
      "votingOptionId": "11111111-1111-4111-8111-111111111111",
      "optionText": "Ví dụ",
      "count": 1,
      "percentage": 1
    }
  ],
  "decision": {
    "rule": "Ví dụ",
    "qualifyingOptionIds": [
      "11111111-1111-4111-8111-111111111111"
    ],
    "isTie": false
  },
  "minimumTurnoutPercent": null,
  "requiredVotes": 1,
  "quorumReached": false,
  "recognized": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `votingSessionId` | Trường `VotingSessionId` của `VotingResults` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `totalEligible` | Trường `TotalEligible` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalVotesCast` | Trường `TotalVotesCast` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `turnoutPercentage` | Trường `TurnoutPercentage` của `VotingResults` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `options` | Trường `Options` của `VotingResults` | `array<VotingOptionResult>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `options[].votingOptionId` | Trường `VotingOptionId` của `VotingResults` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `options[].optionText` | Trường `OptionText` của `VotingResults` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `options[].count` | Trường `Count` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `options[].percentage` | Trường `Percentage` của `VotingResults` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `decision` | Trường `Decision` của `VotingResults` | `VotingDecision` | Cho phép null | Xem Validation | `{"rule":"Ví dụ","qualifyingOptionIds":["11111111-1111-4111-8111-111111111111"],"isTie":false}` |
| `decision.rule` | Trường `Rule` của `VotingResults` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `decision.qualifyingOptionIds` | Trường `QualifyingOptionIds` của `VotingResults` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `decision.isTie` | Trường `IsTie` của `VotingResults` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `minimumTurnoutPercent` | Trường `MinimumTurnoutPercent` của `VotingResults` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `requiredVotes` | Trường `RequiredVotes` của `VotingResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `quorumReached` | Trường `QuorumReached` của `VotingResults` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `recognized` | Trường `Recognized` của `VotingResults` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `UnauthenticatedException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/VotingSessionsController-Published-20551731e00e-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["VotingSessionsController.Published"]
    N1 --> N2
    N3["GetPublishedVotingResultsQueryHandler.WithVotingReadLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["VotingStore.WithReadLockAsync"]
    N4 --> N5
    N6["PostgreSQL"]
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

![Sequence Diagram](diagrams/VotingSessionsController-Published-20551731e00e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| VotingSessionsController | `Published` |
| GetPublishedVotingResultsQueryHandler | `WithVotingReadLockAsync` |
| VotingStore | `WithReadLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as VotingSessionsController
    participant P2 as GetPublishedVotingResultsQueryHandler
    participant P3 as VotingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Published
    P1->>P2: WithVotingReadLockAsync
    P2->>P3: WithReadLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
