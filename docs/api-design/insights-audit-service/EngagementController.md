# EngagementController

Insights-Audit — báo cáo và phân tích.
Đánh giá hội viên và quản lý job AI phân tích/chăm sóc hội viên.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/insights/tenants/{tenantId}/engagement/{companyId}/ai-analysis` | `Narrative` | [Chi tiết](#1-post-apiinsightstenantstenantidengagementcompanyidai-analysis) |
| 2 | `GET` | `/api/insights/tenants/{tenantId}/engagement/ai-analysis/jobs/{jobId}` | `NarrativeStatus` | [Chi tiết](#2-get-apiinsightstenantstenantidengagementai-analysisjobsjobid) |
| 3 | `GET` | `/api/insights/tenants/{tenantId}/engagement` | `List` | [Chi tiết](#3-get-apiinsightstenantstenantidengagement) |
| 4 | `GET` | `/api/insights/tenants/{tenantId}/engagement/settings` | `Settings` | [Chi tiết](#4-get-apiinsightstenantstenantidengagementsettings) |
| 5 | `PUT` | `/api/insights/tenants/{tenantId}/engagement/settings` | `UpdateSettings` | [Chi tiết](#5-put-apiinsightstenantstenantidengagementsettings) |
| 6 | `POST` | `/api/insights/tenants/{tenantId}/engagement/evaluations` | `Evaluate` | [Chi tiết](#6-post-apiinsightstenantstenantidengagementevaluations) |

## 1. POST /api/insights/tenants/{tenantId}/engagement/{companyId}/ai-analysis

Action: `Narrative`.

### Overview

Thực hiện thao tác `Narrative` của `EngagementController`. Luồng được xử lý bởi `QueueEngagementNarrativeCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/engagement/{companyId:guid}/ai-analysis` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/engagement/{companyId}/ai-analysis` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/engagement/{companyId}/ai-analysis` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 / 202 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_REPORT_READ` |
| `ADVANCED_ANALYTICS` |

### Request sample

```http
POST /api/insights/tenants/11111111-1111-4111-8111-111111111111/engagement/11111111-1111-4111-8111-111111111111/ai-analysis HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement/{companyId:guid}/ai-analysis` |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement/{companyId:guid}/ai-analysis` |

Body `input` — `NarrativeInput`:
```json
{
  "clientRequestId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `EngagementNarrativeJobView` (ví dụ):
```json
{
  "jobId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "status": "QUEUED",
  "requestedAt": "2026-11-22T09:00:00+07:00",
  "startedAt": null,
  "completedAt": null,
  "retryAfterSeconds": 1,
  "result": {
    "analysisId": "11111111-1111-4111-8111-111111111111",
    "engagementLevel": "Ví dụ",
    "rationaleText": "Ví dụ",
    "duplicate": false,
    "source": "AI",
    "assessment": {
      "observations": [
        "Ví dụ"
      ],
      "suggestedActions": [
        "Ví dụ"
      ]
    },
    "facts": {
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "companyName": null,
      "industries": [
        "Ví dụ"
      ],
      "windowStart": "2026-11-22T09:00:00+07:00",
      "windowEnd": "2026-11-22T09:00:00+07:00",
      "membershipEndsAt": null,
      "alreadyRenewed": false,
      "activeSellPosts": null,
      "financialRead": false,
      "overdueInvoices": null,
      "oldestDueAt": null,
      "activities": [
        {
          "code": "EXAMPLE",
          "count": 1,
          "opportunities": null,
          "available": false
        }
      ],
      "modelClassification": {
        "result": "Ví dụ",
        "reasons": [
          "Ví dụ"
        ],
        "evaluatedAt": "2026-11-22T09:00:00+07:00"
      }
    }
  },
  "errorCode": null,
  "requiresFinancialRead": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `jobId` | Trường `JobId` của `EngagementNarrativeJobView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `QUEUED`, `RUNNING`, `SUCCEEDED`, `FAILED` | `"QUEUED"` |
| `requestedAt` | Trường `RequestedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `startedAt` | Trường `StartedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `completedAt` | Trường `CompletedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `retryAfterSeconds` | Trường `RetryAfterSeconds` của `EngagementNarrativeJobView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `result` | Trường `Result` của `EngagementNarrativeJobView` | `EngagementNarrativeView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `result.analysisId` | Trường `AnalysisId` của `EngagementNarrativeJobView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.engagementLevel` | Trường `EngagementLevel` của `EngagementNarrativeJobView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `result.rationaleText` | Trường `RationaleText` của `EngagementNarrativeJobView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `result.duplicate` | Trường `Duplicate` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.source` | Trường `Source` của `EngagementNarrativeJobView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AI`, `RULES` | `"AI"` |
| `result.assessment` | Trường `Assessment` của `EngagementNarrativeJobView` | `MemberAssessment` | Cho phép null | Xem Validation | `{"observations":["Ví dụ"],"suggestedActions":["Ví dụ"]}` |
| `result.assessment.observations` | Trường `Observations` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.assessment.suggestedActions` | Trường `SuggestedActions` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.facts` | Trường `Facts` của `EngagementNarrativeJobView` | `MemberAssessmentFacts` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `result.facts.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.facts.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.facts.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.facts.companyName` | Trường `CompanyName` của `EngagementNarrativeJobView` | `string` | Cho phép null | Xem Validation | `null` |
| `result.facts.industries` | Trường `Industries` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.facts.windowStart` | Trường `WindowStart` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `result.facts.windowEnd` | Trường `WindowEnd` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `result.facts.membershipEndsAt` | Trường `MembershipEndsAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `result.facts.alreadyRenewed` | Trường `AlreadyRenewed` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.facts.activeSellPosts` | Trường `ActiveSellPosts` của `EngagementNarrativeJobView` | `integer` | Cho phép null | Xem Validation | `null` |
| `result.facts.financialRead` | Trường `FinancialRead` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.facts.overdueInvoices` | Trường `OverdueInvoices` của `EngagementNarrativeJobView` | `integer` | Cho phép null | Xem Validation | `null` |
| `result.facts.oldestDueAt` | Trường `OldestDueAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `result.facts.activities` | Trường `Activities` của `EngagementNarrativeJobView` | `array<MemberActivity>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","count":1,"opportunities":null,"available":false}]` |
| `result.facts.activities[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `result.facts.activities[].count` | Trường `Count` của `EngagementNarrativeJobView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `result.facts.activities[].opportunities` | Trường `Opportunities` của `EngagementNarrativeJobView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `result.facts.activities[].available` | Trường `Available` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.facts.modelClassification` | Trường `ModelClassification` của `EngagementNarrativeJobView` | `MemberClassificationFact` | Cho phép null | Xem Validation | `{"result":"Ví dụ","reasons":["Ví dụ"],"evaluatedAt":"2026-11-22T09:00:00+07:00"}` |
| `result.facts.modelClassification.result` | Trường `Result` của `EngagementNarrativeJobView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `result.facts.modelClassification.reasons` | Trường `Reasons` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.facts.modelClassification.evaluatedAt` | Trường `EvaluatedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `errorCode` | Trường `ErrorCode` của `EngagementNarrativeJobView` | `string` | Cho phép null | Xem Validation | `null` |
| `requiresFinancialRead` | Trường `RequiresFinancialRead` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 503 | `PLATFORM_CAPABILITY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_CAPABILITY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `SOURCE_SIGNING_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 503,
  "title": "PLATFORM_CAPABILITY_UNAVAILABLE",
  "code": "PLATFORM_CAPABILITY_UNAVAILABLE"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EngagementController-Narrative-9114e56b4ab5-activity.svg)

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
    N3["EngagementController.Narrative"]
    N2 --> N3
    N4["QueueEngagementNarrativeCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementFlagStore.LatestForAsync"]
    N5 --> N6
    N7["PostgreSQL"]
    N6 --> N7
    N8["Trả HTTP 200/202"]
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

![Sequence Diagram](diagrams/EngagementController-Narrative-9114e56b4ab5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EngagementController | `Narrative` |
| QueueEngagementNarrativeCommandHandler | `Handle` |
| EngagementFlagStore | `LatestForAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EngagementController
    participant P2 as QueueEngagementNarrativeCommandHandler
    participant P3 as EngagementFlagStore
    participant P4 as PostgreSQL
    P0->>P1: POST Narrative
    P1->>P2: Handle
    P2->>P3: LatestForAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200/202
```

</details>

## 2. GET /api/insights/tenants/{tenantId}/engagement/ai-analysis/jobs/{jobId}

Action: `NarrativeStatus`.

### Overview

Đọc/tra cứu thao tác `NarrativeStatus` của `EngagementController`. Luồng được xử lý bởi `GetEngagementNarrativeJobQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/engagement/ai-analysis/jobs/{jobId:guid}` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/engagement/ai-analysis/jobs/{jobId}` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/engagement/ai-analysis/jobs/{jobId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_REPORT_READ` |
| `ADVANCED_ANALYTICS` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/engagement/ai-analysis/jobs/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement/ai-analysis/jobs/{jobId:guid}` |
| `jobId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement/ai-analysis/jobs/{jobId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementNarrativeJobView` (ví dụ):
```json
{
  "jobId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "11111111-1111-4111-8111-111111111111",
  "status": "QUEUED",
  "requestedAt": "2026-11-22T09:00:00+07:00",
  "startedAt": null,
  "completedAt": null,
  "retryAfterSeconds": 1,
  "result": {
    "analysisId": "11111111-1111-4111-8111-111111111111",
    "engagementLevel": "Ví dụ",
    "rationaleText": "Ví dụ",
    "duplicate": false,
    "source": "AI",
    "assessment": {
      "observations": [
        "Ví dụ"
      ],
      "suggestedActions": [
        "Ví dụ"
      ]
    },
    "facts": {
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "companyId": "11111111-1111-4111-8111-111111111111",
      "membershipId": "11111111-1111-4111-8111-111111111111",
      "companyName": null,
      "industries": [
        "Ví dụ"
      ],
      "windowStart": "2026-11-22T09:00:00+07:00",
      "windowEnd": "2026-11-22T09:00:00+07:00",
      "membershipEndsAt": null,
      "alreadyRenewed": false,
      "activeSellPosts": null,
      "financialRead": false,
      "overdueInvoices": null,
      "oldestDueAt": null,
      "activities": [
        {
          "code": "EXAMPLE",
          "count": 1,
          "opportunities": null,
          "available": false
        }
      ],
      "modelClassification": {
        "result": "Ví dụ",
        "reasons": [
          "Ví dụ"
        ],
        "evaluatedAt": "2026-11-22T09:00:00+07:00"
      }
    }
  },
  "errorCode": null,
  "requiresFinancialRead": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `jobId` | Trường `JobId` của `EngagementNarrativeJobView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `QUEUED`, `RUNNING`, `SUCCEEDED`, `FAILED` | `"QUEUED"` |
| `requestedAt` | Trường `RequestedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `startedAt` | Trường `StartedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `completedAt` | Trường `CompletedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `retryAfterSeconds` | Trường `RetryAfterSeconds` của `EngagementNarrativeJobView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `result` | Trường `Result` của `EngagementNarrativeJobView` | `EngagementNarrativeView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `result.analysisId` | Trường `AnalysisId` của `EngagementNarrativeJobView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.engagementLevel` | Trường `EngagementLevel` của `EngagementNarrativeJobView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `result.rationaleText` | Trường `RationaleText` của `EngagementNarrativeJobView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `result.duplicate` | Trường `Duplicate` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.source` | Trường `Source` của `EngagementNarrativeJobView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AI`, `RULES` | `"AI"` |
| `result.assessment` | Trường `Assessment` của `EngagementNarrativeJobView` | `MemberAssessment` | Cho phép null | Xem Validation | `{"observations":["Ví dụ"],"suggestedActions":["Ví dụ"]}` |
| `result.assessment.observations` | Trường `Observations` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.assessment.suggestedActions` | Trường `SuggestedActions` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.facts` | Trường `Facts` của `EngagementNarrativeJobView` | `MemberAssessmentFacts` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `result.facts.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.facts.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.facts.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `result.facts.companyName` | Trường `CompanyName` của `EngagementNarrativeJobView` | `string` | Cho phép null | Xem Validation | `null` |
| `result.facts.industries` | Trường `Industries` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.facts.windowStart` | Trường `WindowStart` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `result.facts.windowEnd` | Trường `WindowEnd` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `result.facts.membershipEndsAt` | Trường `MembershipEndsAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `result.facts.alreadyRenewed` | Trường `AlreadyRenewed` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.facts.activeSellPosts` | Trường `ActiveSellPosts` của `EngagementNarrativeJobView` | `integer` | Cho phép null | Xem Validation | `null` |
| `result.facts.financialRead` | Trường `FinancialRead` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.facts.overdueInvoices` | Trường `OverdueInvoices` của `EngagementNarrativeJobView` | `integer` | Cho phép null | Xem Validation | `null` |
| `result.facts.oldestDueAt` | Trường `OldestDueAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `result.facts.activities` | Trường `Activities` của `EngagementNarrativeJobView` | `array<MemberActivity>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","count":1,"opportunities":null,"available":false}]` |
| `result.facts.activities[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `result.facts.activities[].count` | Trường `Count` của `EngagementNarrativeJobView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `result.facts.activities[].opportunities` | Trường `Opportunities` của `EngagementNarrativeJobView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `result.facts.activities[].available` | Trường `Available` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `result.facts.modelClassification` | Trường `ModelClassification` của `EngagementNarrativeJobView` | `MemberClassificationFact` | Cho phép null | Xem Validation | `{"result":"Ví dụ","reasons":["Ví dụ"],"evaluatedAt":"2026-11-22T09:00:00+07:00"}` |
| `result.facts.modelClassification.result` | Trường `Result` của `EngagementNarrativeJobView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `result.facts.modelClassification.reasons` | Trường `Reasons` của `EngagementNarrativeJobView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `result.facts.modelClassification.evaluatedAt` | Trường `EvaluatedAt` của `EngagementNarrativeJobView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `errorCode` | Trường `ErrorCode` của `EngagementNarrativeJobView` | `string` | Cho phép null | Xem Validation | `null` |
| `requiresFinancialRead` | Trường `RequiresFinancialRead` của `EngagementNarrativeJobView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 404 | `AI_ANALYSIS_JOB_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 503 | `PLATFORM_CAPABILITY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_CAPABILITY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `SOURCE_SIGNING_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 404,
  "title": "AI_ANALYSIS_JOB_NOT_FOUND",
  "code": "AI_ANALYSIS_JOB_NOT_FOUND"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EngagementController-NarrativeStatus-771c6e8837a7-activity.svg)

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
    N3["EngagementController.NarrativeStatus"]
    N2 --> N3
    N4["GetEngagementNarrativeJobQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementNarrativeJobs.GetAsync"]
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

![Sequence Diagram](diagrams/EngagementController-NarrativeStatus-771c6e8837a7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EngagementController | `NarrativeStatus` |
| GetEngagementNarrativeJobQueryHandler | `Handle` |
| EngagementNarrativeJobs | `GetAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EngagementController
    participant P2 as GetEngagementNarrativeJobQueryHandler
    participant P3 as EngagementNarrativeJobs
    participant P4 as PostgreSQL
    P0->>P1: GET NarrativeStatus
    P1->>P2: Handle
    P2->>P3: GetAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/insights/tenants/{tenantId}/engagement

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `EngagementController`. Luồng được xử lý bởi `GetEngagementRisksQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/engagement` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/engagement` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/engagement` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_REPORT_READ` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/engagement?page=1&size=50&sort=name HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `size` | query | `integer` | Default: `50` | Xem Validation |
| `classification` | query | `enum (string)` | Default: `null` | Giá trị: `NEEDS_ATTENTION`, `NORMAL`, `INSUFFICIENT_DATA` |
| `sort` | query | `string` | Default: `"name"` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementDashboardPage` (ví dụ):
```json
{
  "items": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "membershipId": null,
      "companyName": null,
      "industries": [
        "Ví dụ"
      ],
      "analyzedAt": null,
      "observations": [
        "Ví dụ"
      ],
      "analysisVersion": null,
      "recommendation": {
        "analysisId": "11111111-1111-4111-8111-111111111111",
        "engagementLevel": "Ví dụ",
        "rationaleText": "Ví dụ",
        "duplicate": false,
        "source": "AI",
        "assessment": {
          "observations": [
            null
          ],
          "suggestedActions": [
            null
          ]
        },
        "facts": {
          "tenantId": "11111111-1111-4111-8111-111111111111",
          "companyId": "11111111-1111-4111-8111-111111111111",
          "membershipId": "11111111-1111-4111-8111-111111111111",
          "companyName": null,
          "industries": [
            null
          ],
          "windowStart": "2026-11-22T09:00:00+07:00",
          "windowEnd": "2026-11-22T09:00:00+07:00",
          "membershipEndsAt": null,
          "alreadyRenewed": false,
          "activeSellPosts": null,
          "financialRead": false,
          "overdueInvoices": null,
          "oldestDueAt": null,
          "activities": [
            null
          ],
          "modelClassification": {
            "result": null,
            "reasons": null,
            "evaluatedAt": null
          }
        }
      },
      "canExplain": false,
      "assessment": {
        "observations": [
          "Ví dụ"
        ],
        "suggestedActions": [
          "Ví dụ"
        ]
      },
      "facts": {
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "companyId": "11111111-1111-4111-8111-111111111111",
        "membershipId": "11111111-1111-4111-8111-111111111111",
        "companyName": null,
        "industries": [
          "Ví dụ"
        ],
        "windowStart": "2026-11-22T09:00:00+07:00",
        "windowEnd": "2026-11-22T09:00:00+07:00",
        "membershipEndsAt": null,
        "alreadyRenewed": false,
        "activeSellPosts": null,
        "financialRead": false,
        "overdueInvoices": null,
        "oldestDueAt": null,
        "activities": [
          {
            "code": null,
            "count": null,
            "opportunities": null,
            "available": null
          }
        ],
        "modelClassification": {
          "result": "Ví dụ",
          "reasons": [
            null
          ],
          "evaluatedAt": "2026-11-22T09:00:00+07:00"
        }
      },
      "flag": {
        "classification": "NEEDS_ATTENTION",
        "probability": null,
        "reasons": [
          {
            "code": null,
            "effect": null,
            "text": null
          }
        ],
        "activities": [
          {
            "code": null,
            "current": null,
            "previous": null
          }
        ],
        "daysToTermEnd": null,
        "alreadyRenewed": false,
        "evaluatedAt": "2026-11-22T09:00:00+07:00"
      }
    }
  ],
  "page": 1,
  "size": 1,
  "total": 1,
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "summary": {
    "members": 1,
    "needsAttention": 1,
    "normal": 1,
    "insufficientData": 1,
    "notEvaluated": 1,
    "expiringSoon": 1,
    "activeMembers": 1,
    "activeMembersPrevious": 1,
    "needsAttentionPrevious": null,
    "lastEvaluatedAt": null
  },
  "model": {
    "modelVersion": "Ví dụ",
    "algorithm": "Ví dụ",
    "threshold": 1,
    "synthetic": false,
    "trainedAt": "2026-11-22T09:00:00+07:00",
    "trainingRows": 1,
    "testMetrics": {
      "example": 1
    },
    "appliedThreshold": null
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<EngagementDashboardRow>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].membershipId` | ID hội viên | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].companyName` | Trường `CompanyName` của `EngagementDashboardPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].industries` | Trường `Industries` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].analyzedAt` | Trường `AnalyzedAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].observations` | Trường `Observations` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].analysisVersion` | Trường `AnalysisVersion` của `EngagementDashboardPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].recommendation` | Trường `Recommendation` của `EngagementDashboardPage` | `EngagementNarrativeView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].recommendation.analysisId` | Trường `AnalysisId` của `EngagementDashboardPage` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].recommendation.engagementLevel` | Trường `EngagementLevel` của `EngagementDashboardPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendation.rationaleText` | Trường `RationaleText` của `EngagementDashboardPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendation.duplicate` | Trường `Duplicate` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].recommendation.source` | Trường `Source` của `EngagementDashboardPage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `AI`, `RULES` | `"AI"` |
| `items[].recommendation.assessment` | Trường `Assessment` của `EngagementDashboardPage` | `MemberAssessment` | Cho phép null | Xem Validation | `{"observations":["Ví dụ"],"suggestedActions":["Ví dụ"]}` |
| `items[].recommendation.assessment.observations` | Trường `Observations` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].recommendation.assessment.suggestedActions` | Trường `SuggestedActions` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].recommendation.facts` | Trường `Facts` của `EngagementDashboardPage` | `MemberAssessmentFacts` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].recommendation.facts.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].recommendation.facts.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].recommendation.facts.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].recommendation.facts.companyName` | Trường `CompanyName` của `EngagementDashboardPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].recommendation.facts.industries` | Trường `Industries` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].recommendation.facts.windowStart` | Trường `WindowStart` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].recommendation.facts.windowEnd` | Trường `WindowEnd` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].recommendation.facts.membershipEndsAt` | Trường `MembershipEndsAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].recommendation.facts.alreadyRenewed` | Trường `AlreadyRenewed` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].recommendation.facts.activeSellPosts` | Trường `ActiveSellPosts` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].recommendation.facts.financialRead` | Trường `FinancialRead` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].recommendation.facts.overdueInvoices` | Trường `OverdueInvoices` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].recommendation.facts.oldestDueAt` | Trường `OldestDueAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].recommendation.facts.activities` | Trường `Activities` của `EngagementDashboardPage` | `array<MemberActivity>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","count":1,"opportunities":null,"available":false}]` |
| `items[].recommendation.facts.modelClassification` | Trường `ModelClassification` của `EngagementDashboardPage` | `MemberClassificationFact` | Cho phép null | Xem Validation | `{"result":"Ví dụ","reasons":["Ví dụ"],"evaluatedAt":"2026-11-22T09:00:00+07:00"}` |
| `items[].canExplain` | Trường `CanExplain` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].assessment` | Trường `Assessment` của `EngagementDashboardPage` | `MemberAssessment` | Cho phép null | Xem Validation | `{"observations":["Ví dụ"],"suggestedActions":["Ví dụ"]}` |
| `items[].assessment.observations` | Trường `Observations` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].assessment.suggestedActions` | Trường `SuggestedActions` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].facts` | Trường `Facts` của `EngagementDashboardPage` | `MemberAssessmentFacts` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].facts.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].facts.companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].facts.membershipId` | ID hội viên | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].facts.companyName` | Trường `CompanyName` của `EngagementDashboardPage` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].facts.industries` | Trường `Industries` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].facts.windowStart` | Trường `WindowStart` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].facts.windowEnd` | Trường `WindowEnd` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].facts.membershipEndsAt` | Trường `MembershipEndsAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].facts.alreadyRenewed` | Trường `AlreadyRenewed` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].facts.activeSellPosts` | Trường `ActiveSellPosts` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].facts.financialRead` | Trường `FinancialRead` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].facts.overdueInvoices` | Trường `OverdueInvoices` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].facts.oldestDueAt` | Trường `OldestDueAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].facts.activities` | Trường `Activities` của `EngagementDashboardPage` | `array<MemberActivity>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","count":1,"opportunities":null,"available":false}]` |
| `items[].facts.activities[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].facts.activities[].count` | Trường `Count` của `EngagementDashboardPage` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].facts.activities[].opportunities` | Trường `Opportunities` của `EngagementDashboardPage` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].facts.activities[].available` | Trường `Available` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].facts.modelClassification` | Trường `ModelClassification` của `EngagementDashboardPage` | `MemberClassificationFact` | Cho phép null | Xem Validation | `{"result":"Ví dụ","reasons":["Ví dụ"],"evaluatedAt":"2026-11-22T09:00:00+07:00"}` |
| `items[].facts.modelClassification.result` | Trường `Result` của `EngagementDashboardPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].facts.modelClassification.reasons` | Trường `Reasons` của `EngagementDashboardPage` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `items[].facts.modelClassification.evaluatedAt` | Trường `EvaluatedAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].flag` | Trường `Flag` của `EngagementDashboardPage` | `EngagementFlagView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].flag.classification` | Trường `Classification` của `EngagementDashboardPage` | `enum (string)` | Không nullable theo kiểu | Giá trị: `NEEDS_ATTENTION`, `NORMAL`, `INSUFFICIENT_DATA` | `"NEEDS_ATTENTION"` |
| `items[].flag.probability` | Trường `Probability` của `EngagementDashboardPage` | `number` | Cho phép null | Xem Validation | `null` |
| `items[].flag.reasons` | Trường `Reasons` của `EngagementDashboardPage` | `array<FlagReason>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","effect":"Ví dụ","text":"Ví dụ"}]` |
| `items[].flag.reasons[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].flag.reasons[].effect` | Trường `Effect` của `EngagementDashboardPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].flag.reasons[].text` | Trường `Text` của `EngagementDashboardPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].flag.activities` | Trường `Activities` của `EngagementDashboardPage` | `array<FlagActivity>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","current":null,"previous":null}]` |
| `items[].flag.activities[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].flag.activities[].current` | Trường `Current` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].flag.activities[].previous` | Trường `Previous` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].flag.daysToTermEnd` | Trường `DaysToTermEnd` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `items[].flag.alreadyRenewed` | Trường `AlreadyRenewed` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].flag.evaluatedAt` | Trường `EvaluatedAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `page` | Trang cần lấy | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `total` | Trường `Total` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `evaluatedAt` | Trường `EvaluatedAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `summary` | Trường `Summary` của `EngagementDashboardPage` | `EngagementSummary` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `summary.members` | Trường `Members` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.needsAttention` | Trường `NeedsAttention` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.normal` | Trường `Normal` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.insufficientData` | Trường `InsufficientData` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.notEvaluated` | Trường `NotEvaluated` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.expiringSoon` | Trường `ExpiringSoon` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.activeMembers` | Trường `ActiveMembers` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.activeMembersPrevious` | Trường `ActiveMembersPrevious` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `summary.needsAttentionPrevious` | Trường `NeedsAttentionPrevious` của `EngagementDashboardPage` | `integer` | Cho phép null | Xem Validation | `null` |
| `summary.lastEvaluatedAt` | Trường `LastEvaluatedAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `model` | Trường `Model` của `EngagementDashboardPage` | `EngagementModelView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `model.modelVersion` | Trường `ModelVersion` của `EngagementDashboardPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `model.algorithm` | Trường `Algorithm` của `EngagementDashboardPage` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `model.threshold` | Trường `Threshold` của `EngagementDashboardPage` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `model.synthetic` | Trường `Synthetic` của `EngagementDashboardPage` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `model.trainedAt` | Trường `TrainedAt` của `EngagementDashboardPage` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `model.trainingRows` | Trường `TrainingRows` của `EngagementDashboardPage` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `model.testMetrics` | Trường `TestMetrics` của `EngagementDashboardPage` | `object<string, number>` | Không nullable theo kiểu | Xem Validation | `{"example":1}` |
| `model.appliedThreshold` | Trường `AppliedThreshold` của `EngagementDashboardPage` | `number` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 503 | `SOURCE_CONTRACT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `SOURCE_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `SOURCE_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `SOURCE_SIGNING_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 503,
  "title": "SOURCE_CONTRACT_INVALID",
  "code": "SOURCE_CONTRACT_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EngagementController-List-713a0f7cf891-activity.svg)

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
    N3["EngagementController.List"]
    N2 --> N3
    N4["GetEngagementRisksQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementRiskStore.RisksAsync"]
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

![Sequence Diagram](diagrams/EngagementController-List-713a0f7cf891-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EngagementController | `List` |
| GetEngagementRisksQueryHandler | `Handle` |
| EngagementRiskStore | `RisksAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EngagementController
    participant P2 as GetEngagementRisksQueryHandler
    participant P3 as EngagementRiskStore
    participant P4 as PostgreSQL
    P0->>P1: GET List
    P1->>P2: Handle
    P2->>P3: RisksAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/insights/tenants/{tenantId}/engagement/settings

Action: `Settings`.

### Overview

Mục đích: The association's data sharing consent and alert sensitivity.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/engagement/settings` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/engagement/settings` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/engagement/settings` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_REPORT_READ` |

### Request sample

```http
GET /api/insights/tenants/11111111-1111-4111-8111-111111111111/engagement/settings HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement/settings` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementTenantSettingsView` (ví dụ):
```json
{
  "shareForTraining": false,
  "threshold": null,
  "updatedAt": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `shareForTraining` | Trường `ShareForTraining` của `EngagementTenantSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `threshold` | Trường `Threshold` của `EngagementTenantSettingsView` | `number` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EngagementTenantSettingsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

### Activity Diagram

![Activity Diagram](diagrams/EngagementController-Settings-5e5d025c71fb-activity.svg)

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
    N3["EngagementController.Settings"]
    N2 --> N3
    N4["GetEngagementSettingsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementTenantSettingsStore.FindAsync"]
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

![Sequence Diagram](diagrams/EngagementController-Settings-5e5d025c71fb-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EngagementController | `Settings` |
| GetEngagementSettingsQueryHandler | `Handle` |
| EngagementTenantSettingsStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EngagementController
    participant P2 as GetEngagementSettingsQueryHandler
    participant P3 as EngagementTenantSettingsStore
    participant P4 as PostgreSQL
    P0->>P1: GET Settings
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. PUT /api/insights/tenants/{tenantId}/engagement/settings

Action: `UpdateSettings`.

### Overview

Cập nhật thao tác `UpdateSettings` của `EngagementController`. Luồng được xử lý bởi `UpdateEngagementSettingsCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/engagement/settings` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/engagement/settings` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/engagement/settings` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_REPORT_READ` |

### Request sample

```http
PUT /api/insights/tenants/11111111-1111-4111-8111-111111111111/engagement/settings HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement/settings` |

Body `change` — `EngagementTenantSettingsChange`:
```json
{
  "shareForTraining": false,
  "threshold": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `shareForTraining` | Trường `ShareForTraining` của `EngagementTenantSettingsChange` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `threshold` | Trường `Threshold` của `EngagementTenantSettingsChange` | `number` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EngagementTenantSettingsChange` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `EngagementTenantSettingsView` (ví dụ):
```json
{
  "shareForTraining": false,
  "threshold": null,
  "updatedAt": null,
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `shareForTraining` | Trường `ShareForTraining` của `EngagementTenantSettingsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `threshold` | Trường `Threshold` của `EngagementTenantSettingsView` | `number` | Cho phép null | Xem Validation | `null` |
| `updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `version` | Trường `Version` của `EngagementTenantSettingsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 409 | `ENGAGEMENT_SETTINGS_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ENGAGEMENT_SETTINGS_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InsightsFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 409,
  "title": "ENGAGEMENT_SETTINGS_CONFLICT",
  "code": "ENGAGEMENT_SETTINGS_CONFLICT"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EngagementController-UpdateSettings-75a3b9053ad0-activity.svg)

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
    N3["EngagementController.UpdateSettings"]
    N2 --> N3
    N4["UpdateEngagementSettingsCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EngagementTenantSettingsStore.FindAsync"]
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

![Sequence Diagram](diagrams/EngagementController-UpdateSettings-75a3b9053ad0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EngagementController | `UpdateSettings` |
| UpdateEngagementSettingsCommandHandler | `Handle` |
| EngagementTenantSettingsStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EngagementController
    participant P2 as UpdateEngagementSettingsCommandHandler
    participant P3 as EngagementTenantSettingsStore
    participant P4 as PostgreSQL
    P0->>P1: PUT UpdateSettings
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/insights/tenants/{tenantId}/engagement/evaluations

Action: `Evaluate`.

### Overview

Mục đích: Classify every member now instead of waiting for the daily run (at most every 10 minutes).

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/insights/tenants/{tenantId:guid}/engagement/evaluations` |
| URL service (Compose Development) | `http://localhost:5801/api/insights/tenants/{tenantId}/engagement/evaluations` |
| URL Gateway | `http://localhost:5001/insights-audit/api/insights/tenants/{tenantId}/engagement/evaluations` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `INSIGHTS_REPORT_READ` |
| `ADVANCED_ANALYTICS` |

### Request sample

```http
POST /api/insights/tenants/11111111-1111-4111-8111-111111111111/engagement/evaluations HTTP/1.1
Host: localhost:5801
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/insights/tenants/{tenantId:guid}/engagement/evaluations` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EngagementEvaluationResult` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "members": 1,
  "needsAttention": 1,
  "insufficientData": 1,
  "skipped": 1,
  "newlyFlagged": 1,
  "modelVersion": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `evaluatedAt` | Trường `EvaluatedAt` của `EngagementEvaluationResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `members` | Trường `Members` của `EngagementEvaluationResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `needsAttention` | Trường `NeedsAttention` của `EngagementEvaluationResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `insufficientData` | Trường `InsufficientData` của `EngagementEvaluationResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `skipped` | Trường `Skipped` của `EngagementEvaluationResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `newlyFlagged` | Trường `NewlyFlagged` của `EngagementEvaluationResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `modelVersion` | Trường `ModelVersion` của `EngagementEvaluationResult` | `string` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 503 | `AI_CLASSIFIER_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_CLASSIFIER_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_CONTRACT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_MODEL_NOT_READY` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `NOTIFICATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `NOTIFICATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_CAPABILITY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `PLATFORM_CAPABILITY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `SOURCE_SIGNING_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 503,
  "title": "AI_CLASSIFIER_UNAVAILABLE",
  "code": "AI_CLASSIFIER_UNAVAILABLE"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/EngagementController-Evaluate-113dbb27343d-activity.svg)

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
    N3["EngagementController.Evaluate"]
    N2 --> N3
    N4["RequestEngagementEvaluationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["EvaluateEngagementFlagsCommandHandler.Handle"]
    N5 --> N6
    N7["EngagementTenantSettingsStore.FindAsync"]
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

![Sequence Diagram](diagrams/EngagementController-Evaluate-113dbb27343d-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| EngagementController | `Evaluate` |
| RequestEngagementEvaluationCommandHandler | `Handle` |
| EvaluateEngagementFlagsCommandHandler | `Handle` |
| EngagementTenantSettingsStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as EngagementController
    participant P2 as RequestEngagementEvaluationCommandHandler
    participant P3 as EvaluateEngagementFlagsCommandHandler
    participant P4 as EngagementTenantSettingsStore
    participant P5 as PostgreSQL
    P0->>P1: POST Evaluate
    P1->>P2: Handle
    P2->>P3: Handle
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
