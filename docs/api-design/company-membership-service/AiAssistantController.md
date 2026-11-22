# AiAssistantController

Company-Membership — doanh nghiệp và hội viên.
Quản lý cuộc hội thoại và hỏi đáp AI theo doanh nghiệp/hiệp hội.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/companies/{companyId}/tenants/{tenantId}/ai/documents` | `Documents` | [Chi tiết](#1-get-apicompaniescompanyidtenantstenantidaidocuments) |
| 2 | `POST` | `/api/companies/{companyId}/tenants/{tenantId}/ai/conversations` | `Create` | [Chi tiết](#2-post-apicompaniescompanyidtenantstenantidaiconversations) |
| 3 | `POST` | `/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages` | `Answer` | [Chi tiết](#3-post-apicompaniescompanyidtenantstenantidaiconversationsconversationidmessages) |
| 4 | `POST` | `/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages/stream` | `Stream` | [Chi tiết](#4-post-apicompaniescompanyidtenantstenantidaiconversationsconversationidmessagesstream) |
| 5 | `POST` | `/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/deactivate` | `Deactivate` | [Chi tiết](#5-post-apicompaniescompanyidtenantstenantidaiconversationsconversationiddeactivate) |

## 1. GET /api/companies/{companyId}/tenants/{tenantId}/ai/documents

Action: `Documents`.

### Overview

Đọc/tra cứu thao tác `Documents` của `AiAssistantController`. Luồng được xử lý bởi `AssistantDocumentsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/documents` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/tenants/{tenantId}/ai/documents` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/tenants/{tenantId}/ai/documents` |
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
GET /api/companies/11111111-1111-4111-8111-111111111111/tenants/11111111-1111-4111-8111-111111111111/ai/documents HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/documents` |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/documents` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AssistantDocumentView>` (ví dụ):
```json
[
  {
    "documentId": "11111111-1111-4111-8111-111111111111",
    "title": "Ví dụ",
    "sourceVersion": 1
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].documentId` | Trường `DocumentId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].title` | Trường `Title` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].sourceVersion` | Trường `SourceVersion` của `IReadOnlyList` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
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
  "title": "AI_INVALID_REQUEST",
  "code": "AI_INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AiAssistantController-Documents-a09a7ae478fa-activity.svg)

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
    N3["AiAssistantController.Documents"]
    N2 --> N3
    N4["AssistantDocumentsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssistantMemberAccess.RequireAsync"]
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

![Sequence Diagram](diagrams/AiAssistantController-Documents-a09a7ae478fa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AiAssistantController | `Documents` |
| AssistantDocumentsQueryHandler | `Handle` |
| AssistantMemberAccess | `RequireAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AiAssistantController
    participant P2 as AssistantDocumentsQueryHandler
    participant P3 as AssistantMemberAccess
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET Documents
    P1->>P2: Handle
    P2->>P3: RequireAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/companies/{companyId}/tenants/{tenantId}/ai/conversations

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `AiAssistantController`. Luồng được xử lý bởi `AiAssistantCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/tenants/{tenantId}/ai/conversations` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/tenants/{tenantId}/ai/conversations` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/tenants/11111111-1111-4111-8111-111111111111/ai/conversations HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations` |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiConversationView` (ví dụ):
```json
{
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "isActive": true,
  "expiresAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversationId` | Trường `ConversationId` của `AiConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `isActive` | Trường `IsActive` của `AiConversationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `expiresAt` | Trường `ExpiresAt` của `AiConversationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_CONVERSATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_DOCUMENT_SELECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BENEFIT_RELEASE_QUANTITY_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `AI_DOCUMENT_SELECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `AI_QUESTION_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `ANSWER_CONTRACT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_NOT_ACTIVE_OR_OWNED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_NOT_SELECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_VERSION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_PARAGRAPH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_SCOPE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEMBERSHIP_BENEFIT_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `READ_COVERAGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "AI_CONVERSATION_REQUIRED",
  "code": "AI_CONVERSATION_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AiAssistantController-Create-d58f2fdb6bc9-activity.svg)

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
    N3["AiAssistantController.Create"]
    N2 --> N3
    N4["AiAssistantCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipAllowanceActions.ActiveAsync"]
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

![Sequence Diagram](diagrams/AiAssistantController-Create-d58f2fdb6bc9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AiAssistantController | `Create` |
| AiAssistantCommandHandler | `Handle` |
| MembershipAllowanceActions | `ActiveAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AiAssistantController
    participant P2 as AiAssistantCommandHandler
    participant P3 as MembershipAllowanceActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Create
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. POST /api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages

Action: `Answer`.

### Overview

Thực hiện thao tác `Answer` của `AiAssistantController`. Luồng được xử lý bởi `AiAssistantCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/tenants/11111111-1111-4111-8111-111111111111/ai/conversations/11111111-1111-4111-8111-111111111111/messages HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages` |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages` |

Body `input` — `AiAssistantInput`:
```json
{
  "message": "Ví dụ",
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "documentIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `message` | Trường `Message` của `AiAssistantInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documentIds` | Trường `DocumentIds` của `AiAssistantInput` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

Schema `AiAnswerView` (ví dụ):
```json
{
  "executionId": null,
  "status": "ACTIVE",
  "content": null,
  "duplicate": false,
  "retrievedChunkCount": null,
  "citations": [
    {
      "sourceType": "Ví dụ",
      "externalSourceId": "Ví dụ",
      "externalDocumentId": "Ví dụ",
      "title": null,
      "excerpt": "Ví dụ",
      "score": 1,
      "sourceVersion": "Ví dụ",
      "supports": [
        "Ví dụ"
      ]
    }
  ],
  "disclaimer": null,
  "noEvidence": false,
  "readCoverage": {
    "documentsSelected": 1,
    "documentsRead": 1,
    "chunksRead": 1,
    "chunksAvailable": null,
    "readCalls": 1,
    "partial": false
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `executionId` | Trường `ExecutionId` của `AiAnswerView` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `content` | Trường `Content` của `AiAnswerView` | `string` | Cho phép null | Xem Validation | `null` |
| `duplicate` | Trường `Duplicate` của `AiAnswerView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `retrievedChunkCount` | Trường `RetrievedChunkCount` của `AiAnswerView` | `integer` | Cho phép null | Xem Validation | `null` |
| `citations` | Trường `Citations` của `AiAnswerView` | `array<AiCitationView>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `citations[].sourceType` | Trường `SourceType` của `AiAnswerView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `citations[].externalSourceId` | Trường `ExternalSourceId` của `AiAnswerView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `citations[].externalDocumentId` | Trường `ExternalDocumentId` của `AiAnswerView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `citations[].title` | Trường `Title` của `AiAnswerView` | `string` | Cho phép null | Xem Validation | `null` |
| `citations[].excerpt` | Trường `Excerpt` của `AiAnswerView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `citations[].score` | Trường `Score` của `AiAnswerView` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `citations[].sourceVersion` | Trường `SourceVersion` của `AiAnswerView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `citations[].supports` | Trường `Supports` của `AiAnswerView` | `array<string>` | Cho phép null | Xem Validation | `["Ví dụ"]` |
| `disclaimer` | Trường `Disclaimer` của `AiAnswerView` | `string` | Cho phép null | Xem Validation | `null` |
| `noEvidence` | Trường `NoEvidence` của `AiAnswerView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `readCoverage` | Trường `ReadCoverage` của `AiAnswerView` | `AiDocumentReadCoverage` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `readCoverage.documentsSelected` | Trường `DocumentsSelected` của `AiAnswerView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `readCoverage.documentsRead` | Trường `DocumentsRead` của `AiAnswerView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `readCoverage.chunksRead` | Trường `ChunksRead` của `AiAnswerView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `readCoverage.chunksAvailable` | Trường `ChunksAvailable` của `AiAnswerView` | `integer` | Cho phép null | Xem Validation | `null` |
| `readCoverage.readCalls` | Trường `ReadCalls` của `AiAnswerView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `readCoverage.partial` | Trường `Partial` của `AiAnswerView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_CONVERSATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_DOCUMENT_SELECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BENEFIT_RELEASE_QUANTITY_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `AI_DOCUMENT_SELECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `AI_QUESTION_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `ANSWER_CONTRACT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_NOT_ACTIVE_OR_OWNED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_NOT_SELECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_VERSION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_PARAGRAPH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_SCOPE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEMBERSHIP_BENEFIT_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `READ_COVERAGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "AI_CONVERSATION_REQUIRED",
  "code": "AI_CONVERSATION_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AiAssistantController-Answer-2e2227386c1d-activity.svg)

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
    N3["AiAssistantController.Answer"]
    N2 --> N3
    N4["AiAssistantCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipAllowanceActions.ActiveAsync"]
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

![Sequence Diagram](diagrams/AiAssistantController-Answer-2e2227386c1d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AiAssistantController | `Answer` |
| AiAssistantCommandHandler | `Handle` |
| MembershipAllowanceActions | `ActiveAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AiAssistantController
    participant P2 as AiAssistantCommandHandler
    participant P3 as MembershipAllowanceActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Answer
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages/stream

Action: `Stream`.

### Overview

Mục đích: Same answer as , sent as server-sent events: delta pieces while the model writes, then done with the validated answer (which replaces the pieces) or error . Failures before the first event are ordinary problem responses.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages/stream` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages/stream` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/messages/stream` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | text/event-stream (SSE) |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/tenants/11111111-1111-4111-8111-111111111111/ai/conversations/11111111-1111-4111-8111-111111111111/messages/stream HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages/stream` |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages/stream` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/messages/stream` |

Body `input` — `AiAssistantInput`:
```json
{
  "message": "Ví dụ",
  "clientRequestId": "11111111-1111-4111-8111-111111111111",
  "documentIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `message` | Trường `Message` của `AiAssistantInput` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documentIds` | Trường `DocumentIds` của `AiAssistantInput` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

```http
HTTP/1.1 200 OK
Content-Type: text/event-stream
Cache-Control: no-store
X-Accel-Buffering: no

event: delta
data: {"text":"Một phần câu trả lời minh họa"}

event: done
data: <JSON AiAnswerView theo contract>
```

Đọc từng event cho đến khi hoàn tất; payload và nhánh lỗi được mô tả bên dưới.
| Event | Payload | Ý nghĩa |
| --- | --- | --- |
| delta | {"text":"..."} | Phần văn bản đang sinh |
| progress | Progress payload từ callback | Tiến trình xử lý |
| done | AiAnswerView | Câu trả lời đã validate; thay thế các delta |
| error | {"code":"...","maxQuestionChars":null} | Lỗi sau khi stream đã bắt đầu |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_CONVERSATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_DOCUMENT_SELECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BENEFIT_RELEASE_QUANTITY_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `AI_DOCUMENT_SELECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `AI_QUESTION_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `ANSWER_CONTRACT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_NOT_ACTIVE_OR_OWNED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_NOT_SELECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_VERSION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_PARAGRAPH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_SCOPE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEMBERSHIP_BENEFIT_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `READ_COVERAGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "AI_CONVERSATION_REQUIRED",
  "code": "AI_CONVERSATION_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AiAssistantController-Stream-b90f324e989c-activity.svg)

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
    N3["AiAssistantController.Stream"]
    N2 --> N3
    N4["AiAssistantCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipAllowanceActions.ActiveAsync"]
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

![Sequence Diagram](diagrams/AiAssistantController-Stream-b90f324e989c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AiAssistantController | `Stream` |
| AiAssistantCommandHandler | `Handle` |
| MembershipAllowanceActions | `ActiveAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AiAssistantController
    participant P2 as AiAssistantCommandHandler
    participant P3 as MembershipAllowanceActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Stream
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/deactivate

Action: `Deactivate`.

### Overview

Thực hiện thao tác `Deactivate` của `AiAssistantController`. Luồng được xử lý bởi `AiAssistantCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/deactivate` |
| URL service (Compose Development) | `http://localhost:5301/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/deactivate` |
| URL Gateway | `http://localhost:5001/company-membership/api/companies/{companyId}/tenants/{tenantId}/ai/conversations/{conversationId}/deactivate` |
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
POST /api/companies/11111111-1111-4111-8111-111111111111/tenants/11111111-1111-4111-8111-111111111111/ai/conversations/11111111-1111-4111-8111-111111111111/deactivate HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/deactivate` |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/deactivate` |
| `conversationId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/conversations/{conversationId:guid}/deactivate` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiConversationView` (ví dụ):
```json
{
  "conversationId": "11111111-1111-4111-8111-111111111111",
  "isActive": true,
  "expiresAt": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversationId` | Trường `ConversationId` của `AiConversationView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `isActive` | Trường `IsActive` của `AiConversationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `expiresAt` | Trường `ExpiresAt` của `AiConversationView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_CONVERSATION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_DOCUMENT_SELECTION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `AI_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `BENEFIT_RELEASE_QUANTITY_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 400 | `INVALID_BENEFIT_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_COMPANY_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_PACKAGE_ALLOWANCE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_COMPANY_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `ACTIVE_MEMBERSHIP_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `BENEFIT_CALLER_FORBIDDEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `MEMBERSHIP_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `PLATFORM_OPERATIONAL_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `TENANT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `AI_DOCUMENT_SELECTION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `BENEFIT_IDEMPOTENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `TENANT_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 422 | `AI_QUESTION_TOO_LONG` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_TIMEOUT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ASSISTANT_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_SYNC_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_USAGE_POLICY_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `ANSWER_CONTRACT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `BENEFIT_USAGE_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_NOT_ACTIVE_OR_OWNED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_NOT_SELECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_VERSION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_PARAGRAPH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `EVIDENCE_SCOPE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `MEMBERSHIP_BENEFIT_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `PACKAGE_VERSION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_QUOTA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `READ_COVERAGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TENANT_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `BusinessException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "AI_CONVERSATION_REQUIRED",
  "code": "AI_CONVERSATION_REQUIRED",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AiAssistantController-Deactivate-6a7dc1ae7ff2-activity.svg)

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
    N3["AiAssistantController.Deactivate"]
    N2 --> N3
    N4["AiAssistantCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MembershipAllowanceActions.ActiveAsync"]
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

![Sequence Diagram](diagrams/AiAssistantController-Deactivate-6a7dc1ae7ff2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AiAssistantController | `Deactivate` |
| AiAssistantCommandHandler | `Handle` |
| MembershipAllowanceActions | `ActiveAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AiAssistantController
    participant P2 as AiAssistantCommandHandler
    participant P3 as MembershipAllowanceActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST Deactivate
    P1->>P2: Handle
    P2->>P3: ActiveAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
