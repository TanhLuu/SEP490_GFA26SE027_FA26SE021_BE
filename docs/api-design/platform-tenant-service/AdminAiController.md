# AdminAiController

Platform-Tenant — nền tảng và hiệp hội.
Super Admin quản lý provider, model, chính sách và dữ liệu vận hành AI.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/admin/platform/ai/usage-policy` | `UsagePolicy` | [Chi tiết](#1-get-apiadminplatformaiusage-policy) |
| 2 | `PUT` | `/api/admin/platform/ai/usage-policy` | `UpdateUsagePolicy` | [Chi tiết](#2-put-apiadminplatformaiusage-policy) |
| 3 | `GET` | `/api/admin/platform/ai/providers/{code}/available-models` | `AvailableModels` | [Chi tiết](#3-get-apiadminplatformaiproviderscodeavailable-models) |
| 4 | `DELETE` | `/api/admin/platform/ai/providers/{code}` | `DeleteProvider` | [Chi tiết](#4-delete-apiadminplatformaiproviderscode) |
| 5 | `DELETE` | `/api/admin/platform/ai/models/{code}` | `DeleteModel` | [Chi tiết](#5-delete-apiadminplatformaimodelscode) |
| 6 | `GET` | `/api/admin/platform/ai/statistics` | `Statistics` | [Chi tiết](#6-get-apiadminplatformaistatistics) |
| 7 | `GET` | `/api/admin/platform/ai/providers` | `Providers` | [Chi tiết](#7-get-apiadminplatformaiproviders) |
| 8 | `PUT` | `/api/admin/platform/ai/providers/{code}` | `Provider` | [Chi tiết](#8-put-apiadminplatformaiproviderscode) |
| 9 | `POST` | `/api/admin/platform/ai/providers/{code}/test` | `TestProvider` | [Chi tiết](#9-post-apiadminplatformaiproviderscodetest) |
| 10 | `POST` | `/api/admin/platform/ai/models/{code}/test` | `TestModel` | [Chi tiết](#10-post-apiadminplatformaimodelscodetest) |
| 11 | `GET` | `/api/admin/platform/ai/models` | `Models` | [Chi tiết](#11-get-apiadminplatformaimodels) |
| 12 | `PUT` | `/api/admin/platform/ai/models/{code}` | `Model` | [Chi tiết](#12-put-apiadminplatformaimodelscode) |
| 13 | `GET` | `/api/admin/platform/ai/tenant-usage` | `TenantUsage` | [Chi tiết](#13-get-apiadminplatformaitenant-usage) |
| 14 | `GET` | `/api/admin/platform/ai/engagement-models` | `EngagementModels` | [Chi tiết](#14-get-apiadminplatformaiengagement-models) |
| 15 | `POST` | `/api/admin/platform/ai/engagement-models/train` | `TrainEngagementModel` | [Chi tiết](#15-post-apiadminplatformaiengagement-modelstrain) |
| 16 | `POST` | `/api/admin/platform/ai/engagement-models/{id}/activate` | `ActivateEngagementModel` | [Chi tiết](#16-post-apiadminplatformaiengagement-modelsidactivate) |
| 17 | `DELETE` | `/api/admin/platform/ai/engagement-models/{id}` | `DeleteEngagementModel` | [Chi tiết](#17-delete-apiadminplatformaiengagement-modelsid) |
| 18 | `PUT` | `/api/admin/platform/ai/engagement-models/{id}/threshold` | `EngagementModelThreshold` | [Chi tiết](#18-put-apiadminplatformaiengagement-modelsidthreshold) |

## 1. GET /api/admin/platform/ai/usage-policy

Action: `UsagePolicy`.

### Overview

Đọc/tra cứu thao tác `UsagePolicy` của `AdminAiController`. Luồng được xử lý bởi `GetAiUsagePolicyQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/ai/usage-policy` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/usage-policy` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/usage-policy` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/ai/usage-policy HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiUsagePolicyResponse` (ví dụ):
```json
{
  "configuration": {
    "answerStyle": "Ví dụ",
    "questionMaxChars": 1,
    "cacheEnabled": false,
    "cacheSeconds": 1,
    "maxFailovers": 1,
    "matchingRequestsPerCompanyMinute": 1,
    "modelMaxConcurrency": 1
  },
  "limitRule": null,
  "source": null,
  "serverLimits": {
    "chatOutputTokens": 1,
    "summaryOutputTokens": 1,
    "matchingOutputTokens": 1,
    "engagementOutputTokens": 1,
    "planningOutputTokens": 1,
    "clarificationOutputTokens": 1,
    "contextMaxChars": 1,
    "historyMaxChars": 1,
    "documentReadMaxCalls": null,
    "documentReadMaxChunks": null,
    "documentReadOutputTokens": null,
    "documentReadMaxCitations": null,
    "documentWorkflowTimeoutSeconds": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configuration` | Trường `Configuration` của `AiUsagePolicyResponse` | `AiUsageConfiguration` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.answerStyle` | Trường `AnswerStyle` của `AiUsagePolicyResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.questionMaxChars` | Trường `QuestionMaxChars` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.cacheEnabled` | Trường `CacheEnabled` của `AiUsagePolicyResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `configuration.cacheSeconds` | Trường `CacheSeconds` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.maxFailovers` | Trường `MaxFailovers` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.matchingRequestsPerCompanyMinute` | Trường `MatchingRequestsPerCompanyMinute` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.modelMaxConcurrency` | Trường `ModelMaxConcurrency` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `limitRule` | Trường `LimitRule` của `AiUsagePolicyResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `source` | Trường `Source` của `AiUsagePolicyResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `serverLimits` | Trường `ServerLimits` của `AiUsagePolicyResponse` | `AiServerLimits` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `serverLimits.chatOutputTokens` | Trường `ChatOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.summaryOutputTokens` | Trường `SummaryOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.matchingOutputTokens` | Trường `MatchingOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.engagementOutputTokens` | Trường `EngagementOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.planningOutputTokens` | Trường `PlanningOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.clarificationOutputTokens` | Trường `ClarificationOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.contextMaxChars` | Trường `ContextMaxChars` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.historyMaxChars` | Trường `HistoryMaxChars` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.documentReadMaxCalls` | Trường `DocumentReadMaxCalls` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentReadMaxChunks` | Trường `DocumentReadMaxChunks` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentReadOutputTokens` | Trường `DocumentReadOutputTokens` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentReadMaxCitations` | Trường `DocumentReadMaxCitations` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentWorkflowTimeoutSeconds` | Trường `DocumentWorkflowTimeoutSeconds` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/usage-policy",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-UsagePolicy-383065558622-activity.svg)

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
    N3["AdminAiController.UsagePolicy"]
    N2 --> N3
    N4["GetAiUsagePolicyQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-UsagePolicy-383065558622-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `UsagePolicy` |
| GetAiUsagePolicyQueryHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as GetAiUsagePolicyQueryHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: GET UsagePolicy
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. PUT /api/admin/platform/ai/usage-policy

Action: `UpdateUsagePolicy`.

### Overview

Cập nhật thao tác `UpdateUsagePolicy` của `AdminAiController`. Luồng được xử lý bởi `UpdateAiUsagePolicyCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/platform/ai/usage-policy` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/usage-policy` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/usage-policy` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/platform/ai/usage-policy HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `body` — `AiUsagePolicyRequest`:
```json
{
  "configuration": {
    "answerStyle": "Ví dụ",
    "questionMaxChars": 1,
    "cacheEnabled": false,
    "cacheSeconds": 1,
    "maxFailovers": 1,
    "matchingRequestsPerCompanyMinute": 1,
    "modelMaxConcurrency": 1
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configuration` | Trường `Configuration` của `AiUsagePolicyRequest` | `AiUsageConfiguration` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.answerStyle` | Trường `AnswerStyle` của `AiUsagePolicyRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.questionMaxChars` | Trường `QuestionMaxChars` của `AiUsagePolicyRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.cacheEnabled` | Trường `CacheEnabled` của `AiUsagePolicyRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `configuration.cacheSeconds` | Trường `CacheSeconds` của `AiUsagePolicyRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.maxFailovers` | Trường `MaxFailovers` của `AiUsagePolicyRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.matchingRequestsPerCompanyMinute` | Trường `MatchingRequestsPerCompanyMinute` của `AiUsagePolicyRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.modelMaxConcurrency` | Trường `ModelMaxConcurrency` của `AiUsagePolicyRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `AiUsagePolicyResponse` (ví dụ):
```json
{
  "configuration": {
    "answerStyle": "Ví dụ",
    "questionMaxChars": 1,
    "cacheEnabled": false,
    "cacheSeconds": 1,
    "maxFailovers": 1,
    "matchingRequestsPerCompanyMinute": 1,
    "modelMaxConcurrency": 1
  },
  "limitRule": null,
  "source": null,
  "serverLimits": {
    "chatOutputTokens": 1,
    "summaryOutputTokens": 1,
    "matchingOutputTokens": 1,
    "engagementOutputTokens": 1,
    "planningOutputTokens": 1,
    "clarificationOutputTokens": 1,
    "contextMaxChars": 1,
    "historyMaxChars": 1,
    "documentReadMaxCalls": null,
    "documentReadMaxChunks": null,
    "documentReadOutputTokens": null,
    "documentReadMaxCitations": null,
    "documentWorkflowTimeoutSeconds": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `configuration` | Trường `Configuration` của `AiUsagePolicyResponse` | `AiUsageConfiguration` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `configuration.answerStyle` | Trường `AnswerStyle` của `AiUsagePolicyResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `configuration.questionMaxChars` | Trường `QuestionMaxChars` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.cacheEnabled` | Trường `CacheEnabled` của `AiUsagePolicyResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `configuration.cacheSeconds` | Trường `CacheSeconds` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.maxFailovers` | Trường `MaxFailovers` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.matchingRequestsPerCompanyMinute` | Trường `MatchingRequestsPerCompanyMinute` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `configuration.modelMaxConcurrency` | Trường `ModelMaxConcurrency` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `limitRule` | Trường `LimitRule` của `AiUsagePolicyResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `source` | Trường `Source` của `AiUsagePolicyResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `serverLimits` | Trường `ServerLimits` của `AiUsagePolicyResponse` | `AiServerLimits` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `serverLimits.chatOutputTokens` | Trường `ChatOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.summaryOutputTokens` | Trường `SummaryOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.matchingOutputTokens` | Trường `MatchingOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.engagementOutputTokens` | Trường `EngagementOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.planningOutputTokens` | Trường `PlanningOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.clarificationOutputTokens` | Trường `ClarificationOutputTokens` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.contextMaxChars` | Trường `ContextMaxChars` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.historyMaxChars` | Trường `HistoryMaxChars` của `AiUsagePolicyResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `serverLimits.documentReadMaxCalls` | Trường `DocumentReadMaxCalls` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentReadMaxChunks` | Trường `DocumentReadMaxChunks` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentReadOutputTokens` | Trường `DocumentReadOutputTokens` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentReadMaxCitations` | Trường `DocumentReadMaxCitations` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `serverLimits.documentWorkflowTimeoutSeconds` | Trường `DocumentWorkflowTimeoutSeconds` của `AiUsagePolicyResponse` | `integer` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/usage-policy",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-UpdateUsagePolicy-c72d55f94e7a-activity.svg)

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
    N3["AdminAiController.UpdateUsagePolicy"]
    N2 --> N3
    N4["UpdateAiUsagePolicyCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-UpdateUsagePolicy-c72d55f94e7a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `UpdateUsagePolicy` |
| UpdateAiUsagePolicyCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as UpdateAiUsagePolicyCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: PUT UpdateUsagePolicy
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/admin/platform/ai/providers/{code}/available-models

Action: `AvailableModels`.

### Overview

Đọc/tra cứu thao tác `AvailableModels` của `AdminAiController`. Luồng được xử lý bởi `GetAvailableAiModelsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/ai/providers/{code}/available-models` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/providers/{code}/available-models` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/providers/{code}/available-models` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/ai/providers/EXAMPLE/available-models HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/providers/{code}/available-models` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiAvailableModelsResponse` (ví dụ):
```json
{
  "success": true,
  "code": "EXAMPLE",
  "providerCode": "EXAMPLE",
  "models": [
    "Ví dụ"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Trường `Success` của `AiAvailableModelsResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `models` | Trường `Models` của `AiAvailableModelsResponse` | `array<string>` | Cho phép null | Xem Validation | `["Ví dụ"]` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/providers/{code}/available-models",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-AvailableModels-d1aad39f7417-activity.svg)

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
    N3["AdminAiController.AvailableModels"]
    N2 --> N3
    N4["GetAvailableAiModelsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-AvailableModels-d1aad39f7417-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `AvailableModels` |
| GetAvailableAiModelsQueryHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as GetAvailableAiModelsQueryHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: GET AvailableModels
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. DELETE /api/admin/platform/ai/providers/{code}

Action: `DeleteProvider`.

### Overview

Xóa/thu hồi thao tác `DeleteProvider` của `AdminAiController`. Luồng được xử lý bởi `DeleteAiProviderCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/admin/platform/ai/providers/{code}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/providers/{code}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/providers/{code}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
DELETE /api/admin/platform/ai/providers/EXAMPLE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/providers/{code}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiDeletionResponse` (ví dụ):
```json
{
  "deleted": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deleted` | Trường `Deleted` của `AiDeletionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/providers/{code}",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-DeleteProvider-ed53944174b2-activity.svg)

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
    N3["AdminAiController.DeleteProvider"]
    N2 --> N3
    N4["DeleteAiProviderCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-DeleteProvider-ed53944174b2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `DeleteProvider` |
| DeleteAiProviderCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as DeleteAiProviderCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: DELETE DeleteProvider
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. DELETE /api/admin/platform/ai/models/{code}

Action: `DeleteModel`.

### Overview

Xóa/thu hồi thao tác `DeleteModel` của `AdminAiController`. Luồng được xử lý bởi `DeleteAiModelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/admin/platform/ai/models/{code}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/models/{code}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/models/{code}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
DELETE /api/admin/platform/ai/models/EXAMPLE?providerCode=EXAMPLE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/models/{code}` |
| `providerCode` | query | `string` | Theo kiểu dữ liệu | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiDeletionResponse` (ví dụ):
```json
{
  "deleted": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deleted` | Trường `Deleted` của `AiDeletionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/models/{code}",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-DeleteModel-fa5376b06257-activity.svg)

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
    N3["AdminAiController.DeleteModel"]
    N2 --> N3
    N4["DeleteAiModelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-DeleteModel-fa5376b06257-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `DeleteModel` |
| DeleteAiModelCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as DeleteAiModelCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: DELETE DeleteModel
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. GET /api/admin/platform/ai/statistics

Action: `Statistics`.

### Overview

Đọc/tra cứu thao tác `Statistics` của `AdminAiController`. Luồng được xử lý bởi `GetAiStatisticsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/ai/statistics` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/statistics` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/statistics` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/ai/statistics HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiStatistics` (ví dụ):
```json
{
  "models": [
    {
      "providerCode": "EXAMPLE",
      "modelCode": "EXAMPLE",
      "displayName": "Ví dụ",
      "requests": 1,
      "succeeded": 1,
      "failed": 1
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `models` | Trường `Models` của `AiStatistics` | `array<AiModelUsage>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `models[].providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `models[].modelCode` | Trường `ModelCode` của `AiStatistics` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `models[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `models[].requests` | Trường `Requests` của `AiStatistics` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `models[].succeeded` | Trường `Succeeded` của `AiStatistics` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `models[].failed` | Trường `Failed` của `AiStatistics` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/statistics",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-Statistics-ee652acd926b-activity.svg)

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
    N3["AdminAiController.Statistics"]
    N2 --> N3
    N4["GetAiStatisticsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-Statistics-ee652acd926b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `Statistics` |
| GetAiStatisticsQueryHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as GetAiStatisticsQueryHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: GET Statistics
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. GET /api/admin/platform/ai/providers

Action: `Providers`.

### Overview

Đọc/tra cứu thao tác `Providers` của `AdminAiController`. Luồng được xử lý bởi `GetAiProvidersQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/ai/providers` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/providers` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/providers` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/ai/providers HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AiProviderResponse>` (ví dụ):
```json
[
  {
    "id": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "displayName": "Ví dụ",
    "baseUrl": "https://example.com",
    "isEnabled": true,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].id` | Trường `Id` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].baseUrl` | Địa chỉ máy chủ | `string` | Không nullable theo kiểu | Xem Validation | `"https://example.com"` |
| `[].isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/providers",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-Providers-f9b9de0354a3-activity.svg)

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
    N3["AdminAiController.Providers"]
    N2 --> N3
    N4["GetAiProvidersQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-Providers-f9b9de0354a3-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `Providers` |
| GetAiProvidersQueryHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as GetAiProvidersQueryHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: GET Providers
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. PUT /api/admin/platform/ai/providers/{code}

Action: `Provider`.

### Overview

Cập nhật thao tác `Provider` của `AdminAiController`. Luồng được xử lý bởi `UpdateAiProviderCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/platform/ai/providers/{code}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/providers/{code}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/providers/{code}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/platform/ai/providers/EXAMPLE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/providers/{code}` |

Body `body` — `AiProviderRequest`:
```json
{
  "displayName": "Ví dụ",
  "baseUrl": "https://example.com",
  "isEnabled": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `baseUrl` | Địa chỉ máy chủ | `string` | Không nullable theo kiểu | Xem Validation | `"https://example.com"` |
| `isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |

### Response sample

Schema `AiProviderResponse` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "displayName": "Ví dụ",
  "baseUrl": "https://example.com",
  "isEnabled": true,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `AiProviderResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `baseUrl` | Địa chỉ máy chủ | `string` | Không nullable theo kiểu | Xem Validation | `"https://example.com"` |
| `isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/providers/{code}",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-Provider-1307ed51c1fd-activity.svg)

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
    N3["AdminAiController.Provider"]
    N2 --> N3
    N4["UpdateAiProviderCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-Provider-1307ed51c1fd-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `Provider` |
| UpdateAiProviderCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as UpdateAiProviderCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: PUT Provider
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. POST /api/admin/platform/ai/providers/{code}/test

Action: `TestProvider`.

### Overview

Thực hiện thao tác `TestProvider` của `AdminAiController`. Luồng được xử lý bởi `TestAiProviderConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/platform/ai/providers/{code}/test` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/providers/{code}/test` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/providers/{code}/test` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/platform/ai/providers/EXAMPLE/test HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/providers/{code}/test` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiConnectionResponse` (ví dụ):
```json
{
  "success": true,
  "code": "EXAMPLE",
  "providerCode": "EXAMPLE",
  "modelCode": null,
  "modelAvailable": null,
  "checkedAt": "2026-11-22T09:00:00+07:00",
  "modelKindSupported": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Trường `Success` của `AiConnectionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `modelCode` | Trường `ModelCode` của `AiConnectionResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `modelAvailable` | Trường `ModelAvailable` của `AiConnectionResponse` | `boolean` | Cho phép null | Xem Validation | `null` |
| `checkedAt` | Trường `CheckedAt` của `AiConnectionResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `modelKindSupported` | Trường `ModelKindSupported` của `AiConnectionResponse` | `boolean` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/providers/{code}/test",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-TestProvider-300d7d306c30-activity.svg)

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
    N3["AdminAiController.TestProvider"]
    N2 --> N3
    N4["TestAiProviderConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-TestProvider-300d7d306c30-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `TestProvider` |
| TestAiProviderConnectionCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as TestAiProviderConnectionCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: POST TestProvider
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. POST /api/admin/platform/ai/models/{code}/test

Action: `TestModel`.

### Overview

Thực hiện thao tác `TestModel` của `AdminAiController`. Luồng được xử lý bởi `TestAiModelConnectionCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/platform/ai/models/{code}/test` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/models/{code}/test` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/models/{code}/test` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/platform/ai/models/EXAMPLE/test HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/models/{code}/test` |

Body `body` — `AiModelConnectionRequest`:
```json
{
  "providerCode": "EXAMPLE"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |

### Response sample

Schema `AiConnectionResponse` (ví dụ):
```json
{
  "success": true,
  "code": "EXAMPLE",
  "providerCode": "EXAMPLE",
  "modelCode": null,
  "modelAvailable": null,
  "checkedAt": "2026-11-22T09:00:00+07:00",
  "modelKindSupported": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `success` | Trường `Success` của `AiConnectionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `modelCode` | Trường `ModelCode` của `AiConnectionResponse` | `string` | Cho phép null | Xem Validation | `null` |
| `modelAvailable` | Trường `ModelAvailable` của `AiConnectionResponse` | `boolean` | Cho phép null | Xem Validation | `null` |
| `checkedAt` | Trường `CheckedAt` của `AiConnectionResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `modelKindSupported` | Trường `ModelKindSupported` của `AiConnectionResponse` | `boolean` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/models/{code}/test",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-TestModel-c9dce13ed06e-activity.svg)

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
    N3["AdminAiController.TestModel"]
    N2 --> N3
    N4["TestAiModelConnectionCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-TestModel-c9dce13ed06e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `TestModel` |
| TestAiModelConnectionCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as TestAiModelConnectionCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: POST TestModel
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 11. GET /api/admin/platform/ai/models

Action: `Models`.

### Overview

Đọc/tra cứu thao tác `Models` của `AdminAiController`. Luồng được xử lý bởi `GetAiModelsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/ai/models` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/models` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/models` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/ai/models HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AiModelResponse>` (ví dụ):
```json
[
  {
    "id": "11111111-1111-4111-8111-111111111111",
    "providerId": "11111111-1111-4111-8111-111111111111",
    "code": "EXAMPLE",
    "displayName": "Ví dụ",
    "providerModelName": "Ví dụ",
    "modelKind": "Ví dụ",
    "contextWindow": null,
    "maxOutputTokens": null,
    "isEnabled": true,
    "createdAt": "2026-11-22T09:00:00+07:00",
    "updatedAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].id` | Trường `Id` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].providerId` | Trường `ProviderId` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].providerModelName` | Tên model trên máy chủ model | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].modelKind` | Trường `ModelKind` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].contextWindow` | Trường `ContextWindow` của `IReadOnlyList` | `integer` | Cho phép null | Xem Validation | `null` |
| `[].maxOutputTokens` | Trường `MaxOutputTokens` của `IReadOnlyList` | `integer` | Cho phép null | Xem Validation | `null` |
| `[].isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `[].updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/models",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-Models-3459f624215b-activity.svg)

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
    N3["AdminAiController.Models"]
    N2 --> N3
    N4["GetAiModelsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-Models-3459f624215b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `Models` |
| GetAiModelsQueryHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as GetAiModelsQueryHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: GET Models
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 12. PUT /api/admin/platform/ai/models/{code}

Action: `Model`.

### Overview

Cập nhật thao tác `Model` của `AdminAiController`. Luồng được xử lý bởi `UpdateAiModelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/platform/ai/models/{code}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/models/{code}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/models/{code}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/platform/ai/models/EXAMPLE HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `code` | route | `string` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/models/{code}` |

Body `body` — `AiModelRequest`:
```json
{
  "providerCode": "EXAMPLE",
  "displayName": "Ví dụ",
  "providerModelName": "Ví dụ",
  "modelKind": "Ví dụ",
  "contextWindow": null,
  "maxOutputTokens": null,
  "isEnabled": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `providerCode` | Mã provider | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `providerModelName` | Tên model trên máy chủ model | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `modelKind` | Trường `ModelKind` của `AiModelRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contextWindow` | Trường `ContextWindow` của `AiModelRequest` | `integer` | Cho phép null | Xem Validation | `null` |
| `maxOutputTokens` | Trường `MaxOutputTokens` của `AiModelRequest` | `integer` | Cho phép null | Xem Validation | `null` |
| `isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |

### Response sample

Schema `AiModelResponse` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "providerId": "11111111-1111-4111-8111-111111111111",
  "code": "EXAMPLE",
  "displayName": "Ví dụ",
  "providerModelName": "Ví dụ",
  "modelKind": "Ví dụ",
  "contextWindow": null,
  "maxOutputTokens": null,
  "isEnabled": true,
  "createdAt": "2026-11-22T09:00:00+07:00",
  "updatedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `AiModelResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `providerId` | Trường `ProviderId` của `AiModelResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `providerModelName` | Tên model trên máy chủ model | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `modelKind` | Trường `ModelKind` của `AiModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contextWindow` | Trường `ContextWindow` của `AiModelResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `maxOutputTokens` | Trường `MaxOutputTokens` của `AiModelResponse` | `integer` | Cho phép null | Xem Validation | `null` |
| `isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/models/{code}",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-Model-9dfc02dc76db-activity.svg)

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
    N3["AdminAiController.Model"]
    N2 --> N3
    N4["UpdateAiModelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-Model-9dfc02dc76db-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `Model` |
| UpdateAiModelCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as UpdateAiModelCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: PUT Model
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 13. GET /api/admin/platform/ai/tenant-usage

Action: `TenantUsage`.

### Overview

Mục đích: // Statistics table: associations with this month's member questions, analyses and AI request outcomes.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/ai/tenant-usage` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/tenant-usage` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/tenant-usage` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/ai/tenant-usage?page=1&pageSize=20 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |
| `search` | query | `string` | Default: `null` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiTenantUsagePage` (ví dụ):
```json
{
  "items": [
    {
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "tenantCode": "EXAMPLE",
      "legalName": "Ví dụ",
      "status": "ACTIVE",
      "chatQuestionsUsed": null,
      "analysesUsed": 1,
      "analysesLimit": null,
      "succeeded": 1,
      "failed": 1
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1,
  "periodStart": "2026-11-22T09:00:00+07:00",
  "periodEnd": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<AiTenantUsageRow>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantCode` | Trường `TenantCode` của `AiTenantUsagePage` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].legalName` | Trường `LegalName` của `AiTenantUsagePage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED` | `"ACTIVE"` |
| `items[].chatQuestionsUsed` | Trường `ChatQuestionsUsed` của `AiTenantUsagePage` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `items[].analysesUsed` | Trường `AnalysesUsed` của `AiTenantUsagePage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].analysesLimit` | Trường `AnalysesLimit` của `AiTenantUsagePage` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `items[].succeeded` | Trường `Succeeded` của `AiTenantUsagePage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].failed` | Trường `Failed` của `AiTenantUsagePage` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `pageSize` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalCount` | Tổng số phần tử | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `totalPages` | Trường `TotalPages` của `AiTenantUsagePage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `periodStart` | Trường `PeriodStart` của `AiTenantUsagePage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `periodEnd` | Trường `PeriodEnd` của `AiTenantUsagePage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Search is limited to 255 characters. |
| 400 | `ApplicationValidationException` | Too many matching associations; use a more specific search. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_USAGE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/tenant-usage",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-TenantUsage-3c96850fed7e-activity.svg)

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
    N3["AdminAiController.TenantUsage"]
    N2 --> N3
    N4["GetAiTenantUsageQueryHandler.BuildAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationClient.SendAsync"]
    N5 --> N6
    N7["Trả HTTP 200"]
    N6 --> N7
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N7 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/AdminAiController-TenantUsage-3c96850fed7e-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `TenantUsage` |
| GetAiTenantUsageQueryHandler | `BuildAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as GetAiTenantUsageQueryHandler
    participant P3 as AiAdministrationClient
    P0->>P1: GET TenantUsage
    P1->>P2: BuildAsync
    P2->>P3: SendAsync
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 14. GET /api/admin/platform/ai/engagement-models

Action: `EngagementModels`.

### Overview

Mục đích: // Member non-renewal classifiers: history, training (simulated or observed outcomes), activation, alert threshold.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/platform/ai/engagement-models` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/engagement-models` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/engagement-models` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/admin/platform/ai/engagement-models HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `array<AiEngagementModelResponse>` (ví dụ):
```json
[
  {
    "id": "11111111-1111-4111-8111-111111111111",
    "modelVersion": "Ví dụ",
    "source": "Ví dụ",
    "synthetic": false,
    "isActive": true,
    "selectedAlgorithm": "Ví dụ",
    "threshold": 1,
    "trainedThreshold": 1,
    "thresholdSource": "Ví dụ",
    "thresholdCurve": [
      {
        "threshold": 1,
        "precision": 1,
        "recall": 1,
        "f1": 1,
        "flaggedShare": 1
      }
    ],
    "metrics": {
      "example": {
        "example": {
          "example": 1
        }
      }
    },
    "parameters": {
      "example": 1
    },
    "trainingRows": 1,
    "positiveRows": 1,
    "createdByAccountId": null,
    "trainedAt": "2026-11-22T09:00:00+07:00"
  }
]
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `[].id` | Trường `Id` của `IReadOnlyList` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `[].modelVersion` | Trường `ModelVersion` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].source` | Trường `Source` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].synthetic` | Trường `Synthetic` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `[].isActive` | Trường `IsActive` của `IReadOnlyList` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `[].selectedAlgorithm` | Trường `SelectedAlgorithm` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].threshold` | Trường `Threshold` của `IReadOnlyList` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].trainedThreshold` | Trường `TrainedThreshold` của `IReadOnlyList` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].thresholdSource` | Trường `ThresholdSource` của `IReadOnlyList` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `[].thresholdCurve` | Trường `ThresholdCurve` của `IReadOnlyList` | `array<AiThresholdPoint>` | Không nullable theo kiểu | Xem Validation | `[{"threshold":1,"precision":1,"recall":1,"f1":1,"flaggedShare":1}]` |
| `[].thresholdCurve[].threshold` | Trường `Threshold` của `IReadOnlyList` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].thresholdCurve[].precision` | Trường `Precision` của `IReadOnlyList` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].thresholdCurve[].recall` | Trường `Recall` của `IReadOnlyList` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].thresholdCurve[].f1` | Trường `F1` của `IReadOnlyList` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].thresholdCurve[].flaggedShare` | Trường `FlaggedShare` của `IReadOnlyList` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].metrics` | Trường `Metrics` của `IReadOnlyList` | `object<string, object<string, object<string, number>>>` | Không nullable theo kiểu | Xem Validation | `{"example":{"example":{"example":1}}}` |
| `[].parameters` | Trường `Parameters` của `IReadOnlyList` | `object<string, number>` | Không nullable theo kiểu | Xem Validation | `{"example":1}` |
| `[].trainingRows` | Trường `TrainingRows` của `IReadOnlyList` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].positiveRows` | Trường `PositiveRows` của `IReadOnlyList` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `[].createdByAccountId` | Trường `CreatedByAccountId` của `IReadOnlyList` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `[].trainedAt` | Trường `TrainedAt` của `IReadOnlyList` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/engagement-models",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-EngagementModels-22c8a6c8b726-activity.svg)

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
    N3["AdminAiController.EngagementModels"]
    N2 --> N3
    N4["GetEngagementModelsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-EngagementModels-22c8a6c8b726-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `EngagementModels` |
| GetEngagementModelsQueryHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as GetEngagementModelsQueryHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: GET EngagementModels
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 15. POST /api/admin/platform/ai/engagement-models/train

Action: `TrainEngagementModel`.

### Overview

Thực hiện thao tác `TrainEngagementModel` của `AdminAiController`. Luồng được xử lý bởi `TrainEngagementModelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/platform/ai/engagement-models/train` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/engagement-models/train` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/engagement-models/train` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 2200000 bytes.

### Request sample

```http
POST /api/admin/platform/ai/engagement-models/train HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

Body `body` — `AiEngagementTrainRequest`:
```json
{
  "source": "Ví dụ",
  "activate": false,
  "parameters": {
    "companies": 1,
    "observationsPerCompany": 1,
    "seed": 1,
    "lrC": 1,
    "rfTrees": 1,
    "rfMaxDepth": 1,
    "rfMinSamplesLeaf": 1,
    "targetPrecision": 1,
    "minimumRecall": 1,
    "maximumFlaggedShare": 1
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `source` | Trường `Source` của `AiEngagementTrainRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `activate` | Trường `Activate` của `AiEngagementTrainRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `parameters` | Trường `Parameters` của `AiEngagementTrainRequest` | `AiEngagementTrainingParameters` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `parameters.companies` | Trường `Companies` của `AiEngagementTrainRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.observationsPerCompany` | Trường `ObservationsPerCompany` của `AiEngagementTrainRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.seed` | Trường `Seed` của `AiEngagementTrainRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.lrC` | Trường `LrC` của `AiEngagementTrainRequest` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.rfTrees` | Trường `RfTrees` của `AiEngagementTrainRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.rfMaxDepth` | Trường `RfMaxDepth` của `AiEngagementTrainRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.rfMinSamplesLeaf` | Trường `RfMinSamplesLeaf` của `AiEngagementTrainRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.targetPrecision` | Trường `TargetPrecision` của `AiEngagementTrainRequest` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.minimumRecall` | Trường `MinimumRecall` của `AiEngagementTrainRequest` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `parameters.maximumFlaggedShare` | Trường `MaximumFlaggedShare` của `AiEngagementTrainRequest` | `number` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `AiEngagementModelResponse` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "modelVersion": "Ví dụ",
  "source": "Ví dụ",
  "synthetic": false,
  "isActive": true,
  "selectedAlgorithm": "Ví dụ",
  "threshold": 1,
  "trainedThreshold": 1,
  "thresholdSource": "Ví dụ",
  "thresholdCurve": [
    {
      "threshold": 1,
      "precision": 1,
      "recall": 1,
      "f1": 1,
      "flaggedShare": 1
    }
  ],
  "metrics": {
    "example": {
      "example": {
        "example": 1
      }
    }
  },
  "parameters": {
    "example": 1
  },
  "trainingRows": 1,
  "positiveRows": 1,
  "createdByAccountId": null,
  "trainedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `AiEngagementModelResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `modelVersion` | Trường `ModelVersion` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `source` | Trường `Source` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `synthetic` | Trường `Synthetic` của `AiEngagementModelResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `isActive` | Trường `IsActive` của `AiEngagementModelResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `selectedAlgorithm` | Trường `SelectedAlgorithm` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `threshold` | Trường `Threshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `trainedThreshold` | Trường `TrainedThreshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdSource` | Trường `ThresholdSource` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdCurve` | Trường `ThresholdCurve` của `AiEngagementModelResponse` | `array<AiThresholdPoint>` | Không nullable theo kiểu | Xem Validation | `[{"threshold":1,"precision":1,"recall":1,"f1":1,"flaggedShare":1}]` |
| `thresholdCurve[].threshold` | Trường `Threshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].precision` | Trường `Precision` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].recall` | Trường `Recall` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].f1` | Trường `F1` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].flaggedShare` | Trường `FlaggedShare` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `metrics` | Trường `Metrics` của `AiEngagementModelResponse` | `object<string, object<string, object<string, number>>>` | Không nullable theo kiểu | Xem Validation | `{"example":{"example":{"example":1}}}` |
| `parameters` | Trường `Parameters` của `AiEngagementModelResponse` | `object<string, number>` | Không nullable theo kiểu | Xem Validation | `{"example":1}` |
| `trainingRows` | Trường `TrainingRows` của `AiEngagementModelResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `positiveRows` | Trường `PositiveRows` của `AiEngagementModelResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `AiEngagementModelResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `trainedAt` | Trường `TrainedAt` của `AiEngagementModelResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/engagement-models/train",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-TrainEngagementModel-b8bb26cfe501-activity.svg)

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
    N3["AdminAiController.TrainEngagementModel"]
    N2 --> N3
    N4["TrainEngagementModelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-TrainEngagementModel-b8bb26cfe501-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `TrainEngagementModel` |
| TrainEngagementModelCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as TrainEngagementModelCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: POST TrainEngagementModel
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 16. POST /api/admin/platform/ai/engagement-models/{id}/activate

Action: `ActivateEngagementModel`.

### Overview

Thực hiện thao tác `ActivateEngagementModel` của `AdminAiController`. Luồng được xử lý bởi `ActivateEngagementModelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/admin/platform/ai/engagement-models/{id:guid}/activate` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/engagement-models/{id}/activate` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/engagement-models/{id}/activate` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/admin/platform/ai/engagement-models/11111111-1111-4111-8111-111111111111/activate HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/engagement-models/{id:guid}/activate` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiEngagementModelResponse` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "modelVersion": "Ví dụ",
  "source": "Ví dụ",
  "synthetic": false,
  "isActive": true,
  "selectedAlgorithm": "Ví dụ",
  "threshold": 1,
  "trainedThreshold": 1,
  "thresholdSource": "Ví dụ",
  "thresholdCurve": [
    {
      "threshold": 1,
      "precision": 1,
      "recall": 1,
      "f1": 1,
      "flaggedShare": 1
    }
  ],
  "metrics": {
    "example": {
      "example": {
        "example": 1
      }
    }
  },
  "parameters": {
    "example": 1
  },
  "trainingRows": 1,
  "positiveRows": 1,
  "createdByAccountId": null,
  "trainedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `AiEngagementModelResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `modelVersion` | Trường `ModelVersion` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `source` | Trường `Source` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `synthetic` | Trường `Synthetic` của `AiEngagementModelResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `isActive` | Trường `IsActive` của `AiEngagementModelResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `selectedAlgorithm` | Trường `SelectedAlgorithm` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `threshold` | Trường `Threshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `trainedThreshold` | Trường `TrainedThreshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdSource` | Trường `ThresholdSource` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdCurve` | Trường `ThresholdCurve` của `AiEngagementModelResponse` | `array<AiThresholdPoint>` | Không nullable theo kiểu | Xem Validation | `[{"threshold":1,"precision":1,"recall":1,"f1":1,"flaggedShare":1}]` |
| `thresholdCurve[].threshold` | Trường `Threshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].precision` | Trường `Precision` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].recall` | Trường `Recall` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].f1` | Trường `F1` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].flaggedShare` | Trường `FlaggedShare` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `metrics` | Trường `Metrics` của `AiEngagementModelResponse` | `object<string, object<string, object<string, number>>>` | Không nullable theo kiểu | Xem Validation | `{"example":{"example":{"example":1}}}` |
| `parameters` | Trường `Parameters` của `AiEngagementModelResponse` | `object<string, number>` | Không nullable theo kiểu | Xem Validation | `{"example":1}` |
| `trainingRows` | Trường `TrainingRows` của `AiEngagementModelResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `positiveRows` | Trường `PositiveRows` của `AiEngagementModelResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `AiEngagementModelResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `trainedAt` | Trường `TrainedAt` của `AiEngagementModelResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/engagement-models/{id}/activate",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-ActivateEngagementModel-3aa6f8d4e6db-activity.svg)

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
    N3["AdminAiController.ActivateEngagementModel"]
    N2 --> N3
    N4["ActivateEngagementModelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-ActivateEngagementModel-3aa6f8d4e6db-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `ActivateEngagementModel` |
| ActivateEngagementModelCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as ActivateEngagementModelCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: POST ActivateEngagementModel
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 17. DELETE /api/admin/platform/ai/engagement-models/{id}

Action: `DeleteEngagementModel`.

### Overview

Xóa/thu hồi thao tác `DeleteEngagementModel` của `AdminAiController`. Luồng được xử lý bởi `DeleteEngagementModelCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/admin/platform/ai/engagement-models/{id:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/engagement-models/{id}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/engagement-models/{id}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
DELETE /api/admin/platform/ai/engagement-models/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/engagement-models/{id:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AiDeletionResponse` (ví dụ):
```json
{
  "deleted": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `deleted` | Trường `Deleted` của `AiDeletionResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/engagement-models/{id}",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-DeleteEngagementModel-b4a29dac5f7a-activity.svg)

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
    N3["AdminAiController.DeleteEngagementModel"]
    N2 --> N3
    N4["DeleteEngagementModelCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-DeleteEngagementModel-b4a29dac5f7a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `DeleteEngagementModel` |
| DeleteEngagementModelCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as DeleteEngagementModelCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: DELETE DeleteEngagementModel
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 18. PUT /api/admin/platform/ai/engagement-models/{id}/threshold

Action: `EngagementModelThreshold`.

### Overview

Cập nhật thao tác `EngagementModelThreshold` của `AdminAiController`. Luồng được xử lý bởi `SetEngagementModelThresholdCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/admin/platform/ai/engagement-models/{id:guid}/threshold` |
| URL service (Compose Development) | `http://localhost:5201/api/admin/platform/ai/engagement-models/{id}/threshold` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/admin/platform/ai/engagement-models/{id}/threshold` |
| Xác thực / permission | Yêu cầu xác thực; policy: `SuperAdminOnly` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
PUT /api/admin/platform/ai/engagement-models/11111111-1111-4111-8111-111111111111/threshold HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/platform/ai/engagement-models/{id:guid}/threshold` |

Body `body` — `AiEngagementThresholdRequest`:
```json
{
  "threshold": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `threshold` | Trường `Threshold` của `AiEngagementThresholdRequest` | `number` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `AiEngagementModelResponse` (ví dụ):
```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "modelVersion": "Ví dụ",
  "source": "Ví dụ",
  "synthetic": false,
  "isActive": true,
  "selectedAlgorithm": "Ví dụ",
  "threshold": 1,
  "trainedThreshold": 1,
  "thresholdSource": "Ví dụ",
  "thresholdCurve": [
    {
      "threshold": 1,
      "precision": 1,
      "recall": 1,
      "f1": 1,
      "flaggedShare": 1
    }
  ],
  "metrics": {
    "example": {
      "example": {
        "example": 1
      }
    }
  },
  "parameters": {
    "example": 1
  },
  "trainingRows": 1,
  "positiveRows": 1,
  "createdByAccountId": null,
  "trainedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `id` | Trường `Id` của `AiEngagementModelResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `modelVersion` | Trường `ModelVersion` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `source` | Trường `Source` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `synthetic` | Trường `Synthetic` của `AiEngagementModelResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `isActive` | Trường `IsActive` của `AiEngagementModelResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `selectedAlgorithm` | Trường `SelectedAlgorithm` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `threshold` | Trường `Threshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `trainedThreshold` | Trường `TrainedThreshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdSource` | Trường `ThresholdSource` của `AiEngagementModelResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `thresholdCurve` | Trường `ThresholdCurve` của `AiEngagementModelResponse` | `array<AiThresholdPoint>` | Không nullable theo kiểu | Xem Validation | `[{"threshold":1,"precision":1,"recall":1,"f1":1,"flaggedShare":1}]` |
| `thresholdCurve[].threshold` | Trường `Threshold` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].precision` | Trường `Precision` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].recall` | Trường `Recall` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].f1` | Trường `F1` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `thresholdCurve[].flaggedShare` | Trường `FlaggedShare` của `AiEngagementModelResponse` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `metrics` | Trường `Metrics` của `AiEngagementModelResponse` | `object<string, object<string, object<string, number>>>` | Không nullable theo kiểu | Xem Validation | `{"example":{"example":{"example":1}}}` |
| `parameters` | Trường `Parameters` của `AiEngagementModelResponse` | `object<string, number>` | Không nullable theo kiểu | Xem Validation | `{"example":1}` |
| `trainingRows` | Trường `TrainingRows` của `AiEngagementModelResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `positiveRows` | Trường `PositiveRows` của `AiEngagementModelResponse` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `AiEngagementModelResponse` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `trainedAt` | Trường `TrainedAt` của `AiEngagementModelResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_ADMIN_INVALID_OPERATION` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `ApplicationValidationException` | Invalid AI usage policy request. |
| 400 | `ApplicationValidationException` | Invalid classifier training request. |
| 400 | `ApplicationValidationException` | Invalid classifier id. |
| 400 | `ApplicationValidationException` | Invalid AI code. |
| 400 | `ApplicationValidationException` | Invalid AI provider code. |
| 403 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 403 | `ForbiddenException` | Super Admin is required. |
| 403 | `ForbiddenException` | An authenticated administrator is required. |
| 404 | `NotFoundException` | Association not found. |
| 409 | `AI_ADMIN_PACKAGE_REFERENCE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `AI_TRAINING_DATA_UNVERIFIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_ADMIN_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_TRAINING_DATA_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| Theo middleware | `AiAdministrationFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `JsonException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/admin/platform/ai/engagement-models/{id}/threshold",
  "detail": "Nhánh lỗi tại AiAdministrationClient.SendAsync",
  "code": "AI_ADMIN_INVALID_OPERATION"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/AdminAiController-EngagementModelThreshold-029256bfd30a-activity.svg)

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
    N3["AdminAiController.EngagementModelThreshold"]
    N2 --> N3
    N4["SetEngagementModelThresholdCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AiAdministrationActions.ExecuteAsync"]
    N5 --> N6
    N7["AiAdministrationClient.SendAsync"]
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

![Sequence Diagram](diagrams/AdminAiController-EngagementModelThreshold-029256bfd30a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| AdminAiController | `EngagementModelThreshold` |
| SetEngagementModelThresholdCommandHandler | `Handle` |
| AiAdministrationActions | `ExecuteAsync` |
| AiAdministrationClient | `SendAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as AdminAiController
    participant P2 as SetEngagementModelThresholdCommandHandler
    participant P3 as AiAdministrationActions
    participant P4 as AiAdministrationClient
    P0->>P1: PUT EngagementModelThreshold
    P1->>P2: Handle
    P2->>P3: ExecuteAsync
    P3->>P4: SendAsync
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
