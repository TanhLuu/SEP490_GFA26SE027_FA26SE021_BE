# MessagingController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `MessagingController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/companies/{companyId}/b2b/conversations/{conversationId}/clear-history` | `ClearHistory` | [Chi tiết](#1-post-apicompaniescompanyidb2bconversationsconversationidclear-history) |
| 2 | `POST` | `/api/companies/{companyId}/b2b/connections/{connectionId}/conversation` | `Open` | [Chi tiết](#2-post-apicompaniescompanyidb2bconnectionsconnectionidconversation) |
| 3 | `GET` | `/api/companies/{companyId}/b2b/connections/{connectionId}/conversation` | `ByConnection` | [Chi tiết](#3-get-apicompaniescompanyidb2bconnectionsconnectionidconversation) |
| 4 | `GET` | `/api/companies/{companyId}/b2b/conversations/{conversationId}` | `Get` | [Chi tiết](#4-get-apicompaniescompanyidb2bconversationsconversationid) |
| 5 | `GET` | `/api/companies/{companyId}/b2b/conversations/{conversationId}/messages` | `Messages` | [Chi tiết](#5-get-apicompaniescompanyidb2bconversationsconversationidmessages) |
| 6 | `POST` | `/api/companies/{companyId}/b2b/conversations/{conversationId}/messages` | `Send` | [Chi tiết](#6-post-apicompaniescompanyidb2bconversationsconversationidmessages) |
| 7 | `POST` | `/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/delivered` | `Delivered` | [Chi tiết](#7-post-apicompaniescompanyidb2bconversationsconversationidmessagesmessageiddelivered) |
| 8 | `POST` | `/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/read` | `Read` | [Chi tiết](#8-post-apicompaniescompanyidb2bconversationsconversationidmessagesmessageidread) |
| 9 | `POST` | `/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/files` | `SendFiles` | [Chi tiết](#9-post-apicompaniescompanyidb2bconversationsconversationidmessagesfiles) |
| 10 | `GET` | `/api/companies/{companyId}/b2b/attachments/{attachmentId}/content` | `Attachment` | [Chi tiết](#10-get-apicompaniescompanyidb2battachmentsattachmentidcontent) |

## 1. POST /api/companies/{companyId}/b2b/conversations/{conversationId}/clear-history

Action: `ClearHistory`.

### Overview

Thực hiện thao tác `ClearHistory` của `MessagingController`. Luồng được xử lý bởi `ClearConversationHistoryCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/clear-history` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/conversations/{conversationId}/clear-history` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/conversations/{conversationId}/clear-history` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/11111111-1111-4111-8111-111111111111/clear-history HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/clear-history` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/clear-history` |

Body `input` — `ClearConversationHistoryInput`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `ConversationHistoryClearedView` (ví dụ):
```json
{
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "clearedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversationId` | Trường `ConversationId` của `ConversationHistoryClearedView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `clearedAt` | Trường `ClearedAt` của `ConversationHistoryClearedView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `CLIENT_REQUEST_ID_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONVERSATION_CLEAR_REQUEST_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "CLIENT_REQUEST_ID_REQUIRED",
  "code": "CLIENT_REQUEST_ID_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MessagingController-ClearHistory-262a3b6031c8-activity.svg)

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
    N3["MessagingController.ClearHistory"]
    N2 --> N3
    N4["ClearConversationHistoryCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingUnitOfWork.ExecuteAsync"]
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

![Sequence Diagram](diagrams/MessagingController-ClearHistory-262a3b6031c8-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `ClearHistory` |
| ClearConversationHistoryCommandHandler | `Handle` |
| MessagingUnitOfWork | `ExecuteAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as ClearConversationHistoryCommandHandler
    participant P3 as MessagingUnitOfWork
    participant P4 as PostgreSQL
    P0->>P1: POST ClearHistory
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/companies/{companyId}/b2b/connections/{connectionId}/conversation

Action: `Open`.

### Overview

Thực hiện thao tác `Open` của `MessagingController`. Luồng được xử lý bởi `OpenConversationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/conversation` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{connectionId}/conversation` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{connectionId}/conversation` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/conversation HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/conversation` |
| `connectionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/conversation` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ConversationView` (ví dụ):
```json
{
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "companyAId": "11111111-1111-4111-8111-111111111111",
  "companyBId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversationId` | Trường `ConversationId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyAId` | Trường `CompanyAId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyBId` | Trường `CompanyBId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONNECTION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONNECTION_NOT_CONNECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CONVERSATION_PARTICIPANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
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

![Activity Diagram](diagrams/MessagingController-Open-37174c08fcad-activity.svg)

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
    N3["MessagingController.Open"]
    N2 --> N3
    N4["OpenConversationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingUnitOfWork.ExecuteAsync"]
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

![Sequence Diagram](diagrams/MessagingController-Open-37174c08fcad-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `Open` |
| OpenConversationCommandHandler | `Handle` |
| MessagingUnitOfWork | `ExecuteAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as OpenConversationCommandHandler
    participant P3 as MessagingUnitOfWork
    participant P4 as PostgreSQL
    P0->>P1: POST Open
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/companies/{companyId}/b2b/connections/{connectionId}/conversation

Action: `ByConnection`.

### Overview

Đọc/tra cứu thao tác `ByConnection` của `MessagingController`. Luồng được xử lý bởi `GetConversationByConnectionQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/conversation` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/connections/{connectionId}/conversation` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/connections/{connectionId}/conversation` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/connections/11111111-1111-4111-8111-111111111111/conversation HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/conversation` |
| `connectionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/connections/{connectionId:guid}/conversation` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ConversationView` (ví dụ):
```json
{
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "companyAId": "11111111-1111-4111-8111-111111111111",
  "companyBId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversationId` | Trường `ConversationId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyAId` | Trường `CompanyAId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyBId` | Trường `CompanyBId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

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

![Activity Diagram](diagrams/MessagingController-ByConnection-47bdb1a1a91b-activity.svg)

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
    N3["MessagingController.ByConnection"]
    N2 --> N3
    N4["GetConversationByConnectionQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingStore.FindByConnectionAsync"]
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

![Sequence Diagram](diagrams/MessagingController-ByConnection-47bdb1a1a91b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `ByConnection` |
| GetConversationByConnectionQueryHandler | `Handle` |
| MessagingStore | `FindByConnectionAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as GetConversationByConnectionQueryHandler
    participant P3 as MessagingStore
    participant P4 as PostgreSQL
    P0->>P1: GET ByConnection
    P1->>P2: Handle
    P2->>P3: FindByConnectionAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/companies/{companyId}/b2b/conversations/{conversationId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `MessagingController`. Luồng được xử lý bởi `GetConversationQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/conversations/{conversationId}` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/conversations/{conversationId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ConversationView` (ví dụ):
```json
{
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "connectionId": "11111111-1111-4111-8111-111111111111",
  "companyAId": "11111111-1111-4111-8111-111111111111",
  "companyBId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "createdAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversationId` | Trường `ConversationId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `connectionId` | Trường `ConnectionId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyAId` | Trường `CompanyAId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyBId` | Trường `CompanyBId` của `ConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |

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

![Activity Diagram](diagrams/MessagingController-Get-f77d10770262-activity.svg)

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
    N3["MessagingController.Get"]
    N2 --> N3
    N4["GetConversationQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingStore.GetConversationAsync"]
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

![Sequence Diagram](diagrams/MessagingController-Get-f77d10770262-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `Get` |
| GetConversationQueryHandler | `Handle` |
| MessagingStore | `GetConversationAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as GetConversationQueryHandler
    participant P3 as MessagingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: GetConversationAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/companies/{companyId}/b2b/conversations/{conversationId}/messages

Action: `Messages`.

### Overview

Đọc/tra cứu thao tác `Messages` của `MessagingController`. Luồng được xử lý bởi `GetMessagesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/conversations/{conversationId}/messages` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/conversations/{conversationId}/messages` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/11111111-1111-4111-8111-111111111111/messages?page=1&pageSize=20 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "messageId": "11111111-1111-4111-8111-111111111111",
      "conversationId": "11111111-1111-4111-8111-111111111111",
      "senderAccountId": "11111111-1111-4111-8111-111111111111",
      "senderCompanyId": "11111111-1111-4111-8111-111111111111",
      "messageType": "Ví dụ",
      "content": null,
      "sentAt": "2026-11-22T09:00:00+07:00",
      "attachments": [
        {
          "messageAttachmentId": "11111111-1111-4111-8111-111111111111",
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "fileSizeBytes": 1,
          "checksumSha256": "Ví dụ"
        }
      ],
      "ownReceipt": {
        "deliveredAt": null,
        "readAt": null
      },
      "partnerReceipt": {
        "deliveredAt": null,
        "readAt": null
      },
      "senderName": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<MessageView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].messageId` | Trường `MessageId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].conversationId` | Trường `ConversationId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].senderAccountId` | Trường `SenderAccountId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].senderCompanyId` | Trường `SenderCompanyId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].messageType` | Trường `MessageType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].content` | Trường `Content` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].sentAt` | Trường `SentAt` của `PagedResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].attachments` | Trường `Attachments` của `PagedResult` | `array<AttachmentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].attachments[].messageAttachmentId` | Trường `MessageAttachmentId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].attachments[].contentType` | Trường `ContentType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].attachments[].fileSizeBytes` | Trường `FileSizeBytes` của `PagedResult` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].attachments[].checksumSha256` | Trường `ChecksumSha256` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].ownReceipt` | Trường `OwnReceipt` của `PagedResult` | `ReceiptView` | Cho phép null | Xem Validation | `{"deliveredAt":null,"readAt":null}` |
| `items[].ownReceipt.deliveredAt` | Trường `DeliveredAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].ownReceipt.readAt` | Trường `ReadAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].partnerReceipt` | Trường `PartnerReceipt` của `PagedResult` | `ReceiptView` | Cho phép null | Xem Validation | `{"deliveredAt":null,"readAt":null}` |
| `items[].partnerReceipt.deliveredAt` | Trường `DeliveredAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].partnerReceipt.readAt` | Trường `ReadAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].senderName` | Trường `SenderName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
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
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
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

![Activity Diagram](diagrams/MessagingController-Messages-a427eb5cf13d-activity.svg)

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
    N3["MessagingController.Messages"]
    N2 --> N3
    N4["GetMessagesQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingStore.GetConversationAsync"]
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

![Sequence Diagram](diagrams/MessagingController-Messages-a427eb5cf13d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `Messages` |
| GetMessagesQueryHandler | `Handle` |
| MessagingStore | `GetConversationAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as GetMessagesQueryHandler
    participant P3 as MessagingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Messages
    P1->>P2: Handle
    P2->>P3: GetConversationAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/companies/{companyId}/b2b/conversations/{conversationId}/messages

Action: `Send`.

### Overview

Thực hiện thao tác `Send` của `MessagingController`. Luồng được xử lý bởi `SendMessageCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/conversations/{conversationId}/messages` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/conversations/{conversationId}/messages` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/11111111-1111-4111-8111-111111111111/messages HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages` |

Body `input` — `SendMessageInput`:
```json
{
  "messageType": "Ví dụ",
  "content": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `messageType` | Trường `MessageType` của `SendMessageInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `SendMessageInput` | `string` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `MessageView` (ví dụ):
```json
{
  "messageId": "11111111-1111-4111-8111-111111111111",
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "senderAccountId": "11111111-1111-4111-8111-111111111111",
  "senderCompanyId": "11111111-1111-4111-8111-111111111111",
  "messageType": "Ví dụ",
  "content": null,
  "sentAt": "2026-11-22T09:00:00+07:00",
  "attachments": [
    {
      "messageAttachmentId": "11111111-1111-4111-8111-111111111111",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "fileSizeBytes": 1,
      "checksumSha256": "Ví dụ"
    }
  ],
  "ownReceipt": {
    "deliveredAt": null,
    "readAt": null
  },
  "partnerReceipt": {
    "deliveredAt": null,
    "readAt": null
  },
  "senderName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `messageId` | Trường `MessageId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `conversationId` | Trường `ConversationId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `senderAccountId` | Trường `SenderAccountId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `senderCompanyId` | Trường `SenderCompanyId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `messageType` | Trường `MessageType` của `MessageView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `MessageView` | `string` | Cho phép null | Xem Validation | `null` |
| `sentAt` | Trường `SentAt` của `MessageView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `attachments` | Trường `Attachments` của `MessageView` | `array<AttachmentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `attachments[].messageAttachmentId` | Trường `MessageAttachmentId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].contentType` | Trường `ContentType` của `MessageView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].fileSizeBytes` | Trường `FileSizeBytes` của `MessageView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `attachments[].checksumSha256` | Trường `ChecksumSha256` của `MessageView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `ownReceipt` | Trường `OwnReceipt` của `MessageView` | `ReceiptView` | Cho phép null | Xem Validation | `{"deliveredAt":null,"readAt":null}` |
| `ownReceipt.deliveredAt` | Trường `DeliveredAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `ownReceipt.readAt` | Trường `ReadAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `partnerReceipt` | Trường `PartnerReceipt` của `MessageView` | `ReceiptView` | Cho phép null | Xem Validation | `{"deliveredAt":null,"readAt":null}` |
| `partnerReceipt.deliveredAt` | Trường `DeliveredAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `partnerReceipt.readAt` | Trường `ReadAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `senderName` | Trường `SenderName` của `MessageView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MESSAGE_ATTACHMENTS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MESSAGE_ATTACHMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `MESSAGE_ATTACHMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `MESSAGE_ATTACHMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `MESSAGE_ATTACHMENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONVERSATION_PAIR_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 413 | `MESSAGE_ATTACHMENT_TOO_LARGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 413 | `MESSAGE_ATTACHMENT_TOO_LARGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_ATTACHMENT_METADATA` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MESSAGE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MESSAGING_RELATIONSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MessagingController-Send-be6dceb36268-activity.svg)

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
    N3["MessagingController.Send"]
    N2 --> N3
    N4["SendMessageCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingActions.LiveAsync"]
    N5 --> N6
    N7["MessagingStore.GetRelationshipAsync"]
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

![Sequence Diagram](diagrams/MessagingController-Send-be6dceb36268-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `Send` |
| SendMessageCommandHandler | `Handle` |
| MessagingActions | `LiveAsync` |
| MessagingStore | `GetRelationshipAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as SendMessageCommandHandler
    participant P3 as MessagingActions
    participant P4 as MessagingStore
    participant P5 as PostgreSQL
    P0->>P1: POST Send
    P1->>P2: Handle
    P2->>P3: LiveAsync
    P3->>P4: GetRelationshipAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/delivered

Action: `Delivered`.

### Overview

Thực hiện thao tác `Delivered` của `MessagingController`. Luồng được xử lý bởi `MarkMessageDeliveredCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/delivered` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/delivered` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/delivered` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/11111111-1111-4111-8111-111111111111/messages/11111111-1111-4111-8111-111111111111/delivered HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/delivered` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/delivered` |
| `messageId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/delivered` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ReceiptView` (ví dụ):
```json
{
  "deliveredAt": null,
  "readAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deliveredAt` | Trường `DeliveredAt` của `ReceiptView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `readAt` | Trường `ReadAt` của `ReceiptView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MESSAGE_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MESSAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MESSAGE_RECEIPT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/MessagingController-Delivered-2ca976c9591e-activity.svg)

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
    N3["MessagingController.Delivered"]
    N2 --> N3
    N4["MarkMessageDeliveredCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingActions.AcknowledgeAsync"]
    N5 --> N6
    N7["MessagingUnitOfWork.ExecuteAsync"]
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

![Sequence Diagram](diagrams/MessagingController-Delivered-2ca976c9591e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `Delivered` |
| MarkMessageDeliveredCommandHandler | `Handle` |
| MessagingActions | `AcknowledgeAsync` |
| MessagingUnitOfWork | `ExecuteAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as MarkMessageDeliveredCommandHandler
    participant P3 as MessagingActions
    participant P4 as MessagingUnitOfWork
    participant P5 as PostgreSQL
    P0->>P1: POST Delivered
    P1->>P2: Handle
    P2->>P3: AcknowledgeAsync
    P3->>P4: ExecuteAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. POST /api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/read

Action: `Read`.

### Overview

Thực hiện thao tác `Read` của `MessagingController`. Luồng được xử lý bởi `MarkMessageReadCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/read` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/read` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/{messageId}/read` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/11111111-1111-4111-8111-111111111111/messages/11111111-1111-4111-8111-111111111111/read HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/read` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/read` |
| `messageId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/{messageId:guid}/read` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `ReceiptView` (ví dụ):
```json
{
  "deliveredAt": null,
  "readAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deliveredAt` | Trường `DeliveredAt` của `ReceiptView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `readAt` | Trường `ReadAt` của `ReceiptView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MESSAGE_RECIPIENT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MESSAGE_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `INVALID_MESSAGE_RECEIPT` | Thông tin yêu cầu không hợp lệ. |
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

![Activity Diagram](diagrams/MessagingController-Read-31ae5fc9322f-activity.svg)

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
    N3["MessagingController.Read"]
    N2 --> N3
    N4["MarkMessageReadCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingActions.AcknowledgeAsync"]
    N5 --> N6
    N7["MessagingUnitOfWork.ExecuteAsync"]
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

![Sequence Diagram](diagrams/MessagingController-Read-31ae5fc9322f-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `Read` |
| MarkMessageReadCommandHandler | `Handle` |
| MessagingActions | `AcknowledgeAsync` |
| MessagingUnitOfWork | `ExecuteAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as MarkMessageReadCommandHandler
    participant P3 as MessagingActions
    participant P4 as MessagingUnitOfWork
    participant P5 as PostgreSQL
    P0->>P1: POST Read
    P1->>P2: Handle
    P2->>P3: AcknowledgeAsync
    P3->>P4: ExecuteAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. POST /api/companies/{companyId}/b2b/conversations/{conversationId}/messages/files

Action: `SendFiles`.

### Overview

Thực hiện thao tác `SendFiles` của `MessagingController`. Luồng được xử lý bởi `SendMessageCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/files` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/files` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/conversations/{conversationId}/messages/files` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 57671680 bytes.

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/11111111-1111-4111-8111-111111111111/messages/files HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/files` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/conversations/{conversationId:guid}/messages/files` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `content` | Trường `Content` của `SendMessageFilesInput` | `string` | Cho phép null | Xem Validation | `null` |
| `files` | Trường `Files` của `SendMessageFilesInput` | `array<file>` | Không nullable theo kiểu | Xem Validation | `["example.png"]` |

### Response sample

Schema `MessageView` (ví dụ):
```json
{
  "messageId": "11111111-1111-4111-8111-111111111111",
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "senderAccountId": "11111111-1111-4111-8111-111111111111",
  "senderCompanyId": "11111111-1111-4111-8111-111111111111",
  "messageType": "Ví dụ",
  "content": null,
  "sentAt": "2026-11-22T09:00:00+07:00",
  "attachments": [
    {
      "messageAttachmentId": "11111111-1111-4111-8111-111111111111",
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "fileSizeBytes": 1,
      "checksumSha256": "Ví dụ"
    }
  ],
  "ownReceipt": {
    "deliveredAt": null,
    "readAt": null
  },
  "partnerReceipt": {
    "deliveredAt": null,
    "readAt": null
  },
  "senderName": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `messageId` | Trường `MessageId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `conversationId` | Trường `ConversationId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `senderAccountId` | Trường `SenderAccountId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `senderCompanyId` | Trường `SenderCompanyId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `messageType` | Trường `MessageType` của `MessageView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `MessageView` | `string` | Cho phép null | Xem Validation | `null` |
| `sentAt` | Trường `SentAt` của `MessageView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `attachments` | Trường `Attachments` của `MessageView` | `array<AttachmentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `attachments[].messageAttachmentId` | Trường `MessageAttachmentId` của `MessageView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `attachments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].contentType` | Trường `ContentType` của `MessageView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `attachments[].fileSizeBytes` | Trường `FileSizeBytes` của `MessageView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `attachments[].checksumSha256` | Trường `ChecksumSha256` của `MessageView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `ownReceipt` | Trường `OwnReceipt` của `MessageView` | `ReceiptView` | Cho phép null | Xem Validation | `{"deliveredAt":null,"readAt":null}` |
| `ownReceipt.deliveredAt` | Trường `DeliveredAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `ownReceipt.readAt` | Trường `ReadAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `partnerReceipt` | Trường `PartnerReceipt` của `MessageView` | `ReceiptView` | Cho phép null | Xem Validation | `{"deliveredAt":null,"readAt":null}` |
| `partnerReceipt.deliveredAt` | Trường `DeliveredAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `partnerReceipt.readAt` | Trường `ReadAt` của `MessageView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `senderName` | Trường `SenderName` của `MessageView` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MESSAGE_ATTACHMENTS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MESSAGE_ATTACHMENTS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PROJECTION_EVENT` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MESSAGE_ATTACHMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `MESSAGE_ATTACHMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `MESSAGE_ATTACHMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `MESSAGE_ATTACHMENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `CONVERSATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONVERSATION_PAIR_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `MESSAGING_UNIT_OF_WORK_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 413 | `MESSAGE_ATTACHMENT_TOO_LARGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 413 | `MESSAGE_ATTACHMENT_TOO_LARGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 413 | `MESSAGE_ATTACHMENT_TOO_LARGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `INVALID_ATTACHMENT_METADATA` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `INVALID_MESSAGE` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `MESSAGING_RELATIONSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MessagingController-SendFiles-aaa5f34fd61d-activity.svg)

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
    N3["MessagingController.SendFiles"]
    N2 --> N3
    N4["SendMessageCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingActions.LiveAsync"]
    N5 --> N6
    N7["MessagingStore.GetRelationshipAsync"]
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

![Sequence Diagram](diagrams/MessagingController-SendFiles-aaa5f34fd61d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `SendFiles` |
| SendMessageCommandHandler | `Handle` |
| MessagingActions | `LiveAsync` |
| MessagingStore | `GetRelationshipAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as SendMessageCommandHandler
    participant P3 as MessagingActions
    participant P4 as MessagingStore
    participant P5 as PostgreSQL
    P0->>P1: POST SendFiles
    P1->>P2: Handle
    P2->>P3: LiveAsync
    P3->>P4: GetRelationshipAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. GET /api/companies/{companyId}/b2b/attachments/{attachmentId}/content

Action: `Attachment`.

### Overview

Đọc/tra cứu thao tác `Attachment` của `MessagingController`. Luồng được xử lý bởi `GetAttachmentFileQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/attachments/{attachmentId:guid}/content` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/attachments/{attachmentId}/content` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/attachments/{attachmentId}/content` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | File nhị phân; Content-Type và filename từ source |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/attachments/11111111-1111-4111-8111-111111111111/content HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/attachments/{attachmentId:guid}/content` |
| `attachmentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/attachments/{attachmentId:guid}/content` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 200 OK
Content-Type: <content-type>
Content-Disposition: attachment; filename="<file-name>"

<binary file content>
```

Nội dung trả về là file, không serialize DTO file thành JSON. Header bổ sung phụ thuộc loại file được trả về.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `ATTACHMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `ATTACHMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `ATTACHMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |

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

![Activity Diagram](diagrams/MessagingController-Attachment-ce97c532f351-activity.svg)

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
    N3["MessagingController.Attachment"]
    N2 --> N3
    N4["GetAttachmentFileQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MessagingStore.GetAccessibleAttachmentAsync"]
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

![Sequence Diagram](diagrams/MessagingController-Attachment-ce97c532f351-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MessagingController | `Attachment` |
| GetAttachmentFileQueryHandler | `Handle` |
| MessagingStore | `GetAccessibleAttachmentAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MessagingController
    participant P2 as GetAttachmentFileQueryHandler
    participant P3 as MessagingStore
    participant P4 as PostgreSQL
    P0->>P1: GET Attachment
    P1->>P2: Handle
    P2->>P3: GetAccessibleAttachmentAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
