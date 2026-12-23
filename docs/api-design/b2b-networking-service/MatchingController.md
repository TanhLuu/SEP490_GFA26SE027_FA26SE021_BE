# MatchingController

B2B-Networking — kết nối doanh nghiệp.
Nhóm API `MatchingController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/explanation` | `ExplainNeed` | [Chi tiết](#1-post-apicompaniescompanyidb2bneedsbusinessneedidrecommendationsrecommendedcompanyidexplanation) |
| 2 | `POST` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations` | `Need` | [Chi tiết](#2-post-apicompaniescompanyidb2bneedsbusinessneedidrecommendations) |
| 3 | `GET` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations` | `StoredNeed` | [Chi tiết](#3-get-apicompaniescompanyidb2bneedsbusinessneedidrecommendations) |
| 4 | `GET` | `/api/companies/{companyId}/b2b/recommendations` | `Overview` | [Chi tiết](#4-get-apicompaniescompanyidb2brecommendations) |
| 5 | `GET` | `/api/companies/{companyId}/b2b/recommendations/new-count` | `NewCount` | [Chi tiết](#5-get-apicompaniescompanyidb2brecommendationsnew-count) |
| 6 | `POST` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/seen` | `Seen` | [Chi tiết](#6-post-apicompaniescompanyidb2bneedsbusinessneedidrecommendationsseen) |
| 7 | `PUT` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal` | `Dismiss` | [Chi tiết](#7-put-apicompaniescompanyidb2bneedsbusinessneedidrecommendationsrecommendedcompanyiddismissal) |
| 8 | `DELETE` | `/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal` | `Restore` | [Chi tiết](#8-delete-apicompaniescompanyidb2bneedsbusinessneedidrecommendationsrecommendedcompanyiddismissal) |

## 1. POST /api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/explanation

Action: `ExplainNeed`.

### Overview

Thực hiện thao tác `ExplainNeed` của `MatchingController`. Luồng được xử lý bởi `ExplainRecommendationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/explanation` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/explanation` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/explanation` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/recommendations/11111111-1111-4111-8111-111111111111/explanation HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/explanation` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/explanation` |
| `recommendedCompanyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/explanation` |

Body `input` — `ExplanationInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "clientRequestId": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `clientRequestId` | ID yêu cầu do client cung cấp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

Schema `RecommendationExplanationView` (ví dụ):
```json
{
  "explanationText": "Ví dụ",
  "duplicate": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `explanationText` | Trường `ExplanationText` của `RecommendationExplanationView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `duplicate` | Trường `Duplicate` của `RecommendationExplanationView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `AI_EXPLANATION_INVALID_REQUEST` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MATCHING_TOP_K` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MATCHING_NEED_TENANT_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MATCHING_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `MATCHING_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RECOMMENDATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RECOMMENDATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MATCHING_NEED_NOT_EFFECTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `RECOMMENDATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `RECOMMENDATION_CHANGED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `AI_MATCHING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `AI_MATCHING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_EXPLANATION_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `AI_MATCHING_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_MATCHING_INDEXING_IN_PROGRESS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_MATCHING_TENANT_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `RequestFailure` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "AI_EXPLANATION_INVALID_REQUEST",
  "code": "AI_EXPLANATION_INVALID_REQUEST",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/MatchingController-ExplainNeed-669ee155760a-activity.svg)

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
    N3["MatchingController.ExplainNeed"]
    N2 --> N3
    N4["ExplainRecommendationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendationActions.ViewAsync"]
    N5 --> N6
    N7["MatchingContextStore.TenantCandidatesAsync"]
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

![Sequence Diagram](diagrams/MatchingController-ExplainNeed-669ee155760a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `ExplainNeed` |
| ExplainRecommendationCommandHandler | `Handle` |
| RecommendationActions | `ViewAsync` |
| MatchingContextStore | `TenantCandidatesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as ExplainRecommendationCommandHandler
    participant P3 as RecommendationActions
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: POST ExplainNeed
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantCandidatesAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations

Action: `Need`.

### Overview

Mục đích: // Recompute now (also stores the list). The stored list is otherwise kept current in the background.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/recommendations HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations` |

Body `input` — `NeedRecommendationsInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "topK": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `topK` | Trường `TopK` của `NeedRecommendationsInput` | `integer` | Cho phép null | Xem Validation | `null` |

### Response sample

Schema `RecommendationsView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "subjectType": "Ví dụ",
  "subjectId": "11111111-1111-4111-8111-111111111111",
  "rankingMethod": "Ví dụ",
  "explanationStatus": "ACTIVE",
  "items": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "displayName": "Ví dụ",
      "description": "Ví dụ",
      "industries": [
        {
          "industryId": "11111111-1111-4111-8111-111111111111",
          "industryName": "Ví dụ"
        }
      ],
      "rank": 1,
      "lexicalScore": 1,
      "scoreKind": "Ví dụ",
      "relatedPost": {
        "businessNeedId": "11111111-1111-4111-8111-111111111111",
        "title": "Ví dụ",
        "direction": "Ví dụ",
        "specification": null,
        "sourceVersion": 1,
        "trade": { "price": null, "priceBasis": "TOTAL", "quantity": null, "unitId": null },
        "unitName": null
      },
      "conditions": [
        {
          "code": "EXAMPLE",
          "status": "ACTIVE",
          "detail": "Ví dụ"
        }
      ]
    }
  ],
  "supplyPlan": {
    "mode": "Ví dụ",
    "status": "ACTIVE",
    "reason": null,
    "targetQuantity": null,
    "unitName": null,
    "allocatedQuantity": 1,
    "coveragePercent": 1,
    "sufficientPartnerCount": 1,
    "parts": [
      {
        "companyId": "11111111-1111-4111-8111-111111111111",
        "displayName": "Ví dụ",
        "rank": 1,
        "businessNeedId": "11111111-1111-4111-8111-111111111111",
        "postTitle": "Ví dụ",
        "specification": null,
        "location": null,
        "partnerQuantityText": "Ví dụ",
        "availableQuantity": 1,
        "allocatedQuantity": 1,
        "sharePercent": 1,
        "minOrderQuantity": null,
        "timeStatus": "ACTIVE",
        "priceStatus": "ACTIVE",
        "unitPrice": null,
        "partAmount": null
      }
    ],
    "estimatedAmount": null,
    "budget": null,
    "amountStatus": null,
    "notes": [
      "Ví dụ"
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subjectType` | Trường `SubjectType` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `subjectId` | Trường `SubjectId` của `RecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `rankingMethod` | Trường `RankingMethod` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `explanationStatus` | Trường `ExplanationStatus` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items` | Danh sách kết quả | `array<CompanyRecommendationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].industries` | Trường `Industries` của `RecommendationsView` | `array<MatchingIndustry>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `items[].industries[].industryId` | Trường `IndustryId` của `RecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].industries[].industryName` | Trường `IndustryName` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].rank` | Trường `Rank` của `RecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].lexicalScore` | Trường `LexicalScore` của `RecommendationsView` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].scoreKind` | Trường `ScoreKind` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].relatedPost` | Trường `RelatedPost` của `RecommendationsView` | `RelatedBusinessPost` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].relatedPost.businessNeedId` | Trường `BusinessNeedId` của `RecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].relatedPost.title` | Trường `Title` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].relatedPost.direction` | Trường `Direction` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].relatedPost.specification` | Trường `Specification` của `RecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].relatedPost.trade` | Giá, số lượng và điều kiện của bài đối tác | `BusinessNeedTradeDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].relatedPost.unitName` | Tên đơn vị tính của bài đối tác | `string` | Cho phép null | Xem Validation | `null` |
| `items[].conditions` | Trường `Conditions` của `RecommendationsView` | `array<TradeCondition>` | Cho phép null | Xem Validation | `[{"code":"EXAMPLE","status":"ACTIVE","detail":"Ví dụ"}]` |
| `items[].conditions[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].conditions[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].conditions[].detail` | Trường `Detail` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan` | Trường `SupplyPlan` của `RecommendationsView` | `SupplyPlanView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `supplyPlan.mode` | Trường `Mode` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `supplyPlan.reason` | Trường `Reason` của `RecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.targetQuantity` | Trường `TargetQuantity` của `RecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.unitName` | Trường `UnitName` của `RecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.allocatedQuantity` | Trường `AllocatedQuantity` của `RecommendationsView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.coveragePercent` | Trường `CoveragePercent` của `RecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.sufficientPartnerCount` | Trường `SufficientPartnerCount` của `RecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts` | Trường `Parts` của `RecommendationsView` | `array<SupplyPlanPart>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `supplyPlan.parts[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `supplyPlan.parts[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.parts[].rank` | Trường `Rank` của `RecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].businessNeedId` | Trường `BusinessNeedId` của `RecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `supplyPlan.parts[].postTitle` | Trường `PostTitle` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.parts[].specification` | Trường `Specification` của `RecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].location` | Trường `Location` của `RecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].partnerQuantityText` | Trường `PartnerQuantityText` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.parts[].availableQuantity` | Trường `AvailableQuantity` của `RecommendationsView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].allocatedQuantity` | Trường `AllocatedQuantity` của `RecommendationsView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].sharePercent` | Trường `SharePercent` của `RecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].minOrderQuantity` | Trường `MinOrderQuantity` của `RecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].timeStatus` | Trường `TimeStatus` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `supplyPlan.parts[].priceStatus` | Trường `PriceStatus` của `RecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `supplyPlan.parts[].unitPrice` | Trường `UnitPrice` của `RecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].partAmount` | Trường `PartAmount` của `RecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.estimatedAmount` | Trường `EstimatedAmount` của `RecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.budget` | Trường `Budget` của `RecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.amountStatus` | Trường `AmountStatus` của `RecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.notes` | Trường `Notes` của `RecommendationsView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MATCHING_TOP_K` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MATCHING_NEED_TENANT_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MATCHING_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MATCHING_NEED_NOT_EFFECTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 502 | `AI_MATCHING_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_MATCHING_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_MATCHING_INDEXING_IN_PROGRESS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `AI_MATCHING_TENANT_DISABLED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/MatchingController-Need-64340a373397-activity.svg)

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
    N3["MatchingController.Need"]
    N2 --> N3
    N4["GenerateNeedRecommendationsCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["MatchingContextBuilder.NeedContextAsync"]
    N5 --> N6
    N7["MatchingContextStore.EligibleAsync"]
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

![Sequence Diagram](diagrams/MatchingController-Need-64340a373397-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `Need` |
| GenerateNeedRecommendationsCommandHandler | `Handle` |
| MatchingContextBuilder | `NeedContextAsync` |
| MatchingContextStore | `EligibleAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as GenerateNeedRecommendationsCommandHandler
    participant P3 as MatchingContextBuilder
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: POST Need
    P1->>P2: Handle
    P2->>P3: NeedContextAsync
    P3->>P4: EligibleAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. GET /api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations

Action: `StoredNeed`.

### Overview

Mục đích: // Stored lists: no AI call; recommended companies are re-checked against current eligibility.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/recommendations?tenantId=11111111-1111-4111-8111-111111111111&topK=1 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `topK` | query | `integer` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `StoredRecommendationsView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "subjectType": "Ví dụ",
  "subjectId": "11111111-1111-4111-8111-111111111111",
  "rankingMethod": "Ví dụ",
  "explanationStatus": "ACTIVE",
  "status": "ACTIVE",
  "generatedAt": null,
  "refreshing": false,
  "lastErrorCode": null,
  "items": [
    {
      "companyId": "11111111-1111-4111-8111-111111111111",
      "displayName": "Ví dụ",
      "description": "Ví dụ",
      "industries": [
        {
          "industryId": "11111111-1111-4111-8111-111111111111",
          "industryName": "Ví dụ"
        }
      ],
      "rank": 1,
      "lexicalScore": 1,
      "firstRecommendedAt": null,
      "isNew": false,
      "scoreKind": "Ví dụ",
      "relatedPost": {
        "businessNeedId": "11111111-1111-4111-8111-111111111111",
        "title": "Ví dụ",
        "direction": "Ví dụ",
        "specification": null,
        "sourceVersion": 1,
        "trade": { "price": null, "priceBasis": "TOTAL", "quantity": null, "unitId": null },
        "unitName": null
      },
      "conditions": [
        {
          "code": "EXAMPLE",
          "status": "ACTIVE",
          "detail": "Ví dụ"
        }
      ]
    }
  ],
  "supplyPlan": {
    "mode": "Ví dụ",
    "status": "ACTIVE",
    "reason": null,
    "targetQuantity": null,
    "unitName": null,
    "allocatedQuantity": 1,
    "coveragePercent": 1,
    "sufficientPartnerCount": 1,
    "parts": [
      {
        "companyId": "11111111-1111-4111-8111-111111111111",
        "displayName": "Ví dụ",
        "rank": 1,
        "businessNeedId": "11111111-1111-4111-8111-111111111111",
        "postTitle": "Ví dụ",
        "specification": null,
        "location": null,
        "partnerQuantityText": "Ví dụ",
        "availableQuantity": 1,
        "allocatedQuantity": 1,
        "sharePercent": 1,
        "minOrderQuantity": null,
        "timeStatus": "ACTIVE",
        "priceStatus": "ACTIVE",
        "unitPrice": null,
        "partAmount": null
      }
    ],
    "estimatedAmount": null,
    "budget": null,
    "amountStatus": null,
    "notes": [
      "Ví dụ"
    ]
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subjectType` | Trường `SubjectType` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `subjectId` | Trường `SubjectId` của `StoredRecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `rankingMethod` | Trường `RankingMethod` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `explanationStatus` | Trường `ExplanationStatus` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `generatedAt` | Trường `GeneratedAt` của `StoredRecommendationsView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `refreshing` | Trường `Refreshing` của `StoredRecommendationsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `lastErrorCode` | Trường `LastErrorCode` của `StoredRecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `items` | Danh sách kết quả | `array<StoredCompanyRecommendationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].industries` | Trường `Industries` của `StoredRecommendationsView` | `array<MatchingIndustry>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `items[].industries[].industryId` | Trường `IndustryId` của `StoredRecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].industries[].industryName` | Trường `IndustryName` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].rank` | Trường `Rank` của `StoredRecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].lexicalScore` | Trường `LexicalScore` của `StoredRecommendationsView` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].firstRecommendedAt` | Trường `FirstRecommendedAt` của `StoredRecommendationsView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].isNew` | Trường `IsNew` của `StoredRecommendationsView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].scoreKind` | Trường `ScoreKind` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].relatedPost` | Trường `RelatedPost` của `StoredRecommendationsView` | `RelatedBusinessPost` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].relatedPost.businessNeedId` | Trường `BusinessNeedId` của `StoredRecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].relatedPost.title` | Trường `Title` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].relatedPost.direction` | Trường `Direction` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].relatedPost.specification` | Trường `Specification` của `StoredRecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].relatedPost.trade` | Giá, số lượng và điều kiện của bài đối tác | `BusinessNeedTradeDetails` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].relatedPost.unitName` | Tên đơn vị tính của bài đối tác | `string` | Cho phép null | Xem Validation | `null` |
| `items[].conditions` | Trường `Conditions` của `StoredRecommendationsView` | `array<TradeCondition>` | Cho phép null | Xem Validation | `[{"code":"EXAMPLE","status":"ACTIVE","detail":"Ví dụ"}]` |
| `items[].conditions[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `items[].conditions[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].conditions[].detail` | Trường `Detail` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan` | Trường `SupplyPlan` của `StoredRecommendationsView` | `SupplyPlanView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `supplyPlan.mode` | Trường `Mode` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `supplyPlan.reason` | Trường `Reason` của `StoredRecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.targetQuantity` | Trường `TargetQuantity` của `StoredRecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.unitName` | Trường `UnitName` của `StoredRecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.allocatedQuantity` | Trường `AllocatedQuantity` của `StoredRecommendationsView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.coveragePercent` | Trường `CoveragePercent` của `StoredRecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.sufficientPartnerCount` | Trường `SufficientPartnerCount` của `StoredRecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts` | Trường `Parts` của `StoredRecommendationsView` | `array<SupplyPlanPart>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `supplyPlan.parts[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `supplyPlan.parts[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.parts[].rank` | Trường `Rank` của `StoredRecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].businessNeedId` | Trường `BusinessNeedId` của `StoredRecommendationsView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `supplyPlan.parts[].postTitle` | Trường `PostTitle` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.parts[].specification` | Trường `Specification` của `StoredRecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].location` | Trường `Location` của `StoredRecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].partnerQuantityText` | Trường `PartnerQuantityText` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `supplyPlan.parts[].availableQuantity` | Trường `AvailableQuantity` của `StoredRecommendationsView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].allocatedQuantity` | Trường `AllocatedQuantity` của `StoredRecommendationsView` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].sharePercent` | Trường `SharePercent` của `StoredRecommendationsView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `supplyPlan.parts[].minOrderQuantity` | Trường `MinOrderQuantity` của `StoredRecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].timeStatus` | Trường `TimeStatus` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `supplyPlan.parts[].priceStatus` | Trường `PriceStatus` của `StoredRecommendationsView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `supplyPlan.parts[].unitPrice` | Trường `UnitPrice` của `StoredRecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.parts[].partAmount` | Trường `PartAmount` của `StoredRecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.estimatedAmount` | Trường `EstimatedAmount` của `StoredRecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.budget` | Trường `Budget` của `StoredRecommendationsView` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.amountStatus` | Trường `AmountStatus` của `StoredRecommendationsView` | `string` | Cho phép null | Xem Validation | `null` |
| `supplyPlan.notes` | Trường `Notes` của `StoredRecommendationsView` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_MATCHING_TOP_K` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MATCHING_NEED_TENANT_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MATCHING_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MATCHING_NEED_NOT_EFFECTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/MatchingController-StoredNeed-a59022ef9439-activity.svg)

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
    N3["MatchingController.StoredNeed"]
    N2 --> N3
    N4["GetNeedRecommendationsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendationActions.ViewAsync"]
    N5 --> N6
    N7["MatchingContextStore.TenantCandidatesAsync"]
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

![Sequence Diagram](diagrams/MatchingController-StoredNeed-a59022ef9439-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `StoredNeed` |
| GetNeedRecommendationsQueryHandler | `Handle` |
| RecommendationActions | `ViewAsync` |
| MatchingContextStore | `TenantCandidatesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as GetNeedRecommendationsQueryHandler
    participant P3 as RecommendationActions
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: GET StoredNeed
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantCandidatesAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/companies/{companyId}/b2b/recommendations

Action: `Overview`.

### Overview

Mục đích: "AI suggestions" overview: the company's active needs in the association with their top suggestions.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/recommendations` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/recommendations` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/recommendations` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/recommendations?tenantId=11111111-1111-4111-8111-111111111111&page=1&pageSize=10&perNeed=3 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/recommendations` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `10` | Xem Validation |
| `perNeed` | query | `integer` | Default: `3` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PagedResult` (ví dụ):
```json
{
  "items": [
    {
      "businessNeedId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "needType": "Ví dụ",
      "newCount": 1,
      "recommendations": {
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "subjectType": "Ví dụ",
        "subjectId": "11111111-1111-4111-8111-111111111111",
        "rankingMethod": "Ví dụ",
        "explanationStatus": "ACTIVE",
        "status": "ACTIVE",
        "generatedAt": null,
        "refreshing": false,
        "lastErrorCode": null,
        "items": [
          {
            "companyId": null,
            "displayName": null,
            "description": null,
            "industries": null,
            "rank": null,
            "lexicalScore": null,
            "firstRecommendedAt": null,
            "isNew": null,
            "scoreKind": null,
            "relatedPost": null,
            "conditions": null
          }
        ],
        "supplyPlan": {
          "mode": "Ví dụ",
          "status": "ACTIVE",
          "reason": null,
          "targetQuantity": null,
          "unitName": null,
          "allocatedQuantity": 1,
          "coveragePercent": 1,
          "sufficientPartnerCount": 1,
          "parts": [
            null
          ],
          "estimatedAmount": null,
          "budget": null,
          "amountStatus": null,
          "notes": [
            null
          ]
        }
      }
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<NeedRecommendationsSummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].businessNeedId` | Trường `BusinessNeedId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].needType` | Trường `NeedType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].newCount` | Trường `NewCount` của `PagedResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].recommendations` | Trường `Recommendations` của `PagedResult` | `StoredRecommendationsView` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].recommendations.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].recommendations.subjectType` | Trường `SubjectType` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendations.subjectId` | Trường `SubjectId` của `PagedResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].recommendations.rankingMethod` | Trường `RankingMethod` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendations.explanationStatus` | Trường `ExplanationStatus` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].recommendations.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].recommendations.generatedAt` | Trường `GeneratedAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.refreshing` | Trường `Refreshing` của `PagedResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].recommendations.lastErrorCode` | Trường `LastErrorCode` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.items` | Danh sách kết quả | `array<StoredCompanyRecommendationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].recommendations.items[].companyId` | ID doanh nghiệp | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].recommendations.items[].displayName` | Tên hiển thị | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendations.items[].description` | Mô tả | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendations.items[].industries` | Trường `Industries` của `PagedResult` | `array<MatchingIndustry>` | Không nullable theo kiểu | Xem Validation | `[{"industryId":"11111111-1111-4111-8111-111111111111","industryName":"Ví dụ"}]` |
| `items[].recommendations.items[].rank` | Trường `Rank` của `PagedResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].recommendations.items[].lexicalScore` | Trường `LexicalScore` của `PagedResult` | `number` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].recommendations.items[].firstRecommendedAt` | Trường `FirstRecommendedAt` của `PagedResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.items[].isNew` | Trường `IsNew` của `PagedResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].recommendations.items[].scoreKind` | Trường `ScoreKind` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendations.items[].relatedPost` | Trường `RelatedPost` của `PagedResult` | `RelatedBusinessPost` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].recommendations.items[].conditions` | Trường `Conditions` của `PagedResult` | `array<TradeCondition>` | Cho phép null | Xem Validation | `[{"code":"EXAMPLE","status":"ACTIVE","detail":"Ví dụ"}]` |
| `items[].recommendations.supplyPlan` | Trường `SupplyPlan` của `PagedResult` | `SupplyPlanView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `items[].recommendations.supplyPlan.mode` | Trường `Mode` của `PagedResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].recommendations.supplyPlan.status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].recommendations.supplyPlan.reason` | Trường `Reason` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.supplyPlan.targetQuantity` | Trường `TargetQuantity` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.supplyPlan.unitName` | Trường `UnitName` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.supplyPlan.allocatedQuantity` | Trường `AllocatedQuantity` của `PagedResult` | `number (decimal)` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].recommendations.supplyPlan.coveragePercent` | Trường `CoveragePercent` của `PagedResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].recommendations.supplyPlan.sufficientPartnerCount` | Trường `SufficientPartnerCount` của `PagedResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `items[].recommendations.supplyPlan.parts` | Trường `Parts` của `PagedResult` | `array<SupplyPlanPart>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].recommendations.supplyPlan.estimatedAmount` | Trường `EstimatedAmount` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.supplyPlan.budget` | Trường `Budget` của `PagedResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.supplyPlan.amountStatus` | Trường `AmountStatus` của `PagedResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].recommendations.supplyPlan.notes` | Trường `Notes` của `PagedResult` | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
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
| 400 | `INVALID_MATCHING_TOP_K` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MATCHING_NEED_TENANT_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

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

![Activity Diagram](diagrams/MatchingController-Overview-6cf66ca2a834-activity.svg)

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
    N3["MatchingController.Overview"]
    N2 --> N3
    N4["GetNeedRecommendationsOverviewQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendationActions.ViewAsync"]
    N5 --> N6
    N7["MatchingContextStore.TenantCandidatesAsync"]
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

![Sequence Diagram](diagrams/MatchingController-Overview-6cf66ca2a834-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `Overview` |
| GetNeedRecommendationsOverviewQueryHandler | `Handle` |
| RecommendationActions | `ViewAsync` |
| MatchingContextStore | `TenantCandidatesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as GetNeedRecommendationsOverviewQueryHandler
    participant P3 as RecommendationActions
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: GET Overview
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantCandidatesAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/companies/{companyId}/b2b/recommendations/new-count

Action: `NewCount`.

### Overview

Mục đích: In-app notification badge: unseen recommended partners across the company's needs in the association.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/recommendations/new-count` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/recommendations/new-count` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/recommendations/new-count` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/companies/11111111-1111-4111-8111-111111111111/b2b/recommendations/new-count?tenantId=11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/recommendations/new-count` |
| `tenantId` | query | `string (GUID)` | Default: Không khai báo | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `NewRecommendationsCountView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "newCount": 1,
  "needCount": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `newCount` | Trường `NewCount` của `NewRecommendationsCountView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `needCount` | Trường `NeedCount` của `NewRecommendationsCountView` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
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

![Activity Diagram](diagrams/MatchingController-NewCount-d1419c4ba0fa-activity.svg)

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
    N3["MatchingController.NewCount"]
    N2 --> N3
    N4["GetNewRecommendationsCountQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendationActions.ViewAsync"]
    N5 --> N6
    N7["MatchingContextStore.TenantCandidatesAsync"]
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

![Sequence Diagram](diagrams/MatchingController-NewCount-d1419c4ba0fa-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `NewCount` |
| GetNewRecommendationsCountQueryHandler | `Handle` |
| RecommendationActions | `ViewAsync` |
| MatchingContextStore | `TenantCandidatesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as GetNewRecommendationsCountQueryHandler
    participant P3 as RecommendationActions
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: GET NewCount
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantCandidatesAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/seen

Action: `Seen`.

### Overview

Thực hiện thao tác `Seen` của `MatchingController`. Luồng được xử lý bởi `MarkNeedRecommendationsSeenCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/seen` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/seen` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/seen` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/recommendations/seen HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/seen` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/seen` |

Body `input` — `SeenRecommendationsInput`:
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyIds": [
    "11111111-1111-4111-8111-111111111111"
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `companyIds` | Trường `CompanyIds` của `SeenRecommendationsInput` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_SEEN_RECOMMENDATIONS` | Thông tin yêu cầu không hợp lệ. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 400 | `MATCHING_TENANT_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `MATCHING_NEED_TENANT_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MATCHING_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `MATCHING_NEED_NOT_EFFECTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/MatchingController-Seen-d050dde39fd0-activity.svg)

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
    N3["MatchingController.Seen"]
    N2 --> N3
    N4["MarkNeedRecommendationsSeenCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendationActions.ViewAsync"]
    N5 --> N6
    N7["MatchingContextStore.TenantCandidatesAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/MatchingController-Seen-d050dde39fd0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `Seen` |
| MarkNeedRecommendationsSeenCommandHandler | `Handle` |
| RecommendationActions | `ViewAsync` |
| MatchingContextStore | `TenantCandidatesAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as MarkNeedRecommendationsSeenCommandHandler
    participant P3 as RecommendationActions
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: POST Seen
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantCandidatesAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 7. PUT /api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal

Action: `Dismiss`.

### Overview

Cập nhật thao tác `Dismiss` của `MatchingController`. Luồng được xử lý bởi `DismissNeedRecommendationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
PUT /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/recommendations/11111111-1111-4111-8111-111111111111/dismissal HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |
| `recommendedCompanyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_RECOMMENDED_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MATCHING_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RECOMMENDED_COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `RECOMMENDATION_FEEDBACK_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/MatchingController-Dismiss-48e582025768-activity.svg)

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
    N3["MatchingController.Dismiss"]
    N2 --> N3
    N4["DismissNeedRecommendationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendationActions.SetDismissedAsync"]
    N5 --> N6
    N7["MatchingContextStore.NeedAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/MatchingController-Dismiss-48e582025768-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `Dismiss` |
| DismissNeedRecommendationCommandHandler | `Handle` |
| RecommendationActions | `SetDismissedAsync` |
| MatchingContextStore | `NeedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as DismissNeedRecommendationCommandHandler
    participant P3 as RecommendationActions
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: PUT Dismiss
    P1->>P2: Handle
    P2->>P3: SetDismissedAsync
    P3->>P4: NeedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 8. DELETE /api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal

Action: `Restore`.

### Overview

Xóa/thu hồi thao tác `Restore` của `MatchingController`. Luồng được xử lý bởi `RestoreNeedRecommendationCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |
| URL service (Compose Development) | `http://localhost:5501/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal` |
| URL Gateway | `http://localhost:5001/b2b-networking/api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations/{recommendedCompanyId}/dismissal` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng doanh nghiệp` |

### Request sample

```http
DELETE /api/companies/11111111-1111-4111-8111-111111111111/b2b/needs/11111111-1111-4111-8111-111111111111/recommendations/11111111-1111-4111-8111-111111111111/dismissal HTTP/1.1
Host: localhost:5501
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `companyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |
| `businessNeedId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |
| `recommendedCompanyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

```http
HTTP/1.1 204 No Content
```

Không có body JSON.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `INVALID_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_RECOMMENDED_COMPANY` | Thông tin yêu cầu không hợp lệ. |
| 401 | `TRUSTED_ACTOR_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `BUSINESS_NEED_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `MATCHING_NEED_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `RECOMMENDED_COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `RECOMMENDATION_FEEDBACK_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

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

![Activity Diagram](diagrams/MatchingController-Restore-f23b7d983481-activity.svg)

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
    N3["MatchingController.Restore"]
    N2 --> N3
    N4["RestoreNeedRecommendationCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RecommendationActions.SetDismissedAsync"]
    N5 --> N6
    N7["MatchingContextStore.NeedAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 204"]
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

![Sequence Diagram](diagrams/MatchingController-Restore-f23b7d983481-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| MatchingController | `Restore` |
| RestoreNeedRecommendationCommandHandler | `Handle` |
| RecommendationActions | `SetDismissedAsync` |
| MatchingContextStore | `NeedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as MatchingController
    participant P2 as RestoreNeedRecommendationCommandHandler
    participant P3 as RecommendationActions
    participant P4 as MatchingContextStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE Restore
    P1->>P2: Handle
    P2->>P3: SetDismissedAsync
    P3->>P4: NeedAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>
