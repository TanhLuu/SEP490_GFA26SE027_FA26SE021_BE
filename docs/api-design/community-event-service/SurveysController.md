# SurveysController

Community-Event — nội dung và sự kiện.
Nhóm API `SurveysController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/tenants/{tenantId}/surveys` | `Create` | [Chi tiết](#1-post-apitenantstenantidsurveys) |
| 2 | `GET` | `/api/tenants/{tenantId}/surveys` | `List` | [Chi tiết](#2-get-apitenantstenantidsurveys) |
| 3 | `GET` | `/api/tenants/{tenantId}/surveys/{surveyId}` | `Get` | [Chi tiết](#3-get-apitenantstenantidsurveyssurveyid) |
| 4 | `PUT` | `/api/tenants/{tenantId}/surveys/{surveyId}` | `Update` | [Chi tiết](#4-put-apitenantstenantidsurveyssurveyid) |
| 5 | `POST` | `/api/tenants/{tenantId}/surveys/{surveyId}/open` | `Open` | [Chi tiết](#5-post-apitenantstenantidsurveyssurveyidopen) |
| 6 | `POST` | `/api/tenants/{tenantId}/surveys/{surveyId}/close` | `Close` | [Chi tiết](#6-post-apitenantstenantidsurveyssurveyidclose) |
| 7 | `POST` | `/api/tenants/{tenantId}/surveys/{surveyId}/cancel` | `Cancel` | [Chi tiết](#7-post-apitenantstenantidsurveyssurveyidcancel) |
| 8 | `GET` | `/api/tenants/{tenantId}/surveys/{surveyId}/results` | `Results` | [Chi tiết](#8-get-apitenantstenantidsurveyssurveyidresults) |
| 9 | `GET` | `/api/tenants/{tenantId}/surveys/{surveyId}/questions/{questionId}/text-answers` | `TextAnswers` | [Chi tiết](#9-get-apitenantstenantidsurveyssurveyidquestionsquestionidtext-answers) |
| 10 | `GET` | `/api/tenants/{tenantId}/surveys/{surveyId}/responses` | `Responses` | [Chi tiết](#10-get-apitenantstenantidsurveyssurveyidresponses) |
| 11 | `GET` | `/api/tenants/{tenantId}/surveys/available` | `Available` | [Chi tiết](#11-get-apitenantstenantidsurveysavailable) |
| 12 | `GET` | `/api/tenants/{tenantId}/surveys/{surveyId}/participation` | `Participation` | [Chi tiết](#12-get-apitenantstenantidsurveyssurveyidparticipation) |
| 13 | `POST` | `/api/tenants/{tenantId}/surveys/{surveyId}/responses` | `Submit` | [Chi tiết](#13-post-apitenantstenantidsurveyssurveyidresponses) |

## 1. POST /api/tenants/{tenantId}/surveys

Action: `Create`.

### Overview

Thực hiện thao tác `Create` của `SurveysController`. Luồng được xử lý bởi `CreateSurveyCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 201 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_MANAGE` |
| `COMMUNITY_TEXT_INVALID` |
| `SURVEY_OPTIONS_DUPLICATE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/surveys HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys` |

Body `request` — `SurveyWriteRequest`:
```json
{
  "title": "Ví dụ",
  "description": null,
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `SurveyWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyWriteRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyWriteRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyWriteRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `audiences` | Trường `Audiences` của `SurveyWriteRequest` | `array<SurveyAudienceInput>` | Cho phép null | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyWriteRequest` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyWriteRequest` | `array<SurveyQuestionInput>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyWriteRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyWriteRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyWriteRequest` | `array<SurveyOptionInput>` | Cho phép null | Xem Validation | `[{"optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyWriteRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `SurveyDto` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `audiences` | Trường `Audiences` của `SurveyDto` | `array<SurveyAudienceInput>` | Không nullable theo kiểu | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyDto` | `array<SurveyQuestionDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyDto` | `array<SurveyOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"optionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `SURVEY_CLOSES_AT_REQUIRED` | Khảo sát bắt buộc có thời điểm đóng (hạn trả lời hội viên nhìn thấy). |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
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
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `SurveyStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Create-cd2ba57f0b61-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Create"]
    N1 --> N2
    N3["CreateSurveyCommandHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.CreateAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Create-cd2ba57f0b61-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Create` |
| CreateSurveyCommandHandler | `Handle` |
| SurveyStore | `CreateAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as CreateSurveyCommandHandler
    participant P3 as SurveyStore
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

## 2. GET /api/tenants/{tenantId}/surveys

Action: `List`.

### Overview

Đọc/tra cứu thao tác `List` của `SurveysController`. Luồng được xử lý bởi `GetSurveysQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/surveys?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys` |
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
      "surveyId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "status": "ACTIVE",
      "anonymousResponse": false,
      "opensAt": null,
      "closesAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "alreadySubmitted": false,
      "questionCount": 1
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SurveySummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].surveyId` | Trường `SurveyId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].anonymousResponse` | Trường `AnonymousResponse` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].opensAt` | Trường `OpensAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].closesAt` | Trường `ClosesAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].alreadySubmitted` | Trường `AlreadySubmitted` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].questionCount` | Trường `QuestionCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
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

![Activity Diagram](diagrams/SurveysController-List-85497f894275-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.List"]
    N1 --> N2
    N3["GetSurveysQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.ListAsync"]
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

![Sequence Diagram](diagrams/SurveysController-List-85497f894275-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `List` |
| GetSurveysQueryHandler | `Handle` |
| SurveyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as GetSurveysQueryHandler
    participant P3 as SurveyStore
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

## 3. GET /api/tenants/{tenantId}/surveys/{surveyId}

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `SurveysController`. Luồng được xử lý bởi `GetSurveyQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SurveyDto` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `audiences` | Trường `Audiences` của `SurveyDto` | `array<SurveyAudienceInput>` | Không nullable theo kiểu | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyDto` | `array<SurveyQuestionDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyDto` | `array<SurveyOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"optionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Get-ab8dec742135-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Get"]
    N1 --> N2
    N3["GetSurveyQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.FindAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Get-ab8dec742135-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Get` |
| GetSurveyQueryHandler | `Handle` |
| SurveyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as GetSurveyQueryHandler
    participant P3 as SurveyStore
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

## 4. PUT /api/tenants/{tenantId}/surveys/{surveyId}

Action: `Update`.

### Overview

Cập nhật thao tác `Update` của `SurveysController`. Luồng được xử lý bởi `UpdateSurveyCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_MANAGE` |
| `COMMUNITY_TEXT_INVALID` |
| `SURVEY_OPTIONS_DUPLICATE` |

### Request sample

```http
PUT /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}` |

Body `request` — `SurveyWriteRequest`:
```json
{
  "title": "Ví dụ",
  "description": null,
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `title` | Trường `Title` của `SurveyWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyWriteRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyWriteRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyWriteRequest` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `audiences` | Trường `Audiences` của `SurveyWriteRequest` | `array<SurveyAudienceInput>` | Cho phép null | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyWriteRequest` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyWriteRequest` | `array<SurveyQuestionInput>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyWriteRequest` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyWriteRequest` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyWriteRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyWriteRequest` | `array<SurveyOptionInput>` | Cho phép null | Xem Validation | `[{"optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyWriteRequest` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyWriteRequest` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Response sample

Schema `SurveyDto` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `audiences` | Trường `Audiences` của `SurveyDto` | `array<SurveyAudienceInput>` | Không nullable theo kiểu | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyDto` | `array<SurveyQuestionDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyDto` | `array<SurveyOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"optionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `SURVEY_CLOSES_AT_REQUIRED` | Khảo sát bắt buộc có thời điểm đóng (hạn trả lời hội viên nhìn thấy). |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `InputValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `SurveyStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Update-f2f13656816a-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Update"]
    N1 --> N2
    N3["UpdateSurveyCommandHandler.WithSurveyLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithLockedAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Update-f2f13656816a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Update` |
| UpdateSurveyCommandHandler | `WithSurveyLockAsync` |
| SurveyStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as UpdateSurveyCommandHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: PUT Update
    P1->>P2: WithSurveyLockAsync
    P2->>P3: WithLockedAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. POST /api/tenants/{tenantId}/surveys/{surveyId}/open

Action: `Open`.

### Overview

Thực hiện thao tác `Open` của `SurveysController`. Luồng được xử lý bởi `OpenSurveyCommand`.

Bản nháp phải có thời điểm đóng (`SURVEY_CLOSES_AT_REQUIRED`) và thời điểm đóng chưa qua (`COMMUNITY_TIME_EXPIRED`; giao diện gắn nhãn "Đã quá thời gian – cần sửa lại thời gian"). Một ngày trước khi đóng, doanh nghiệp thuộc đối tượng chưa trả lời nhận nhắc nhở (`SURVEY_UPDATED`) nếu khảo sát mở hơn một ngày.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/open` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/open` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/open` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_MANAGE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/open HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/open` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/open` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SurveyDto` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `audiences` | Trường `Audiences` của `SurveyDto` | `array<SurveyAudienceInput>` | Không nullable theo kiểu | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyDto` | `array<SurveyQuestionDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyDto` | `array<SurveyOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"optionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `SURVEY_CLOSES_AT_REQUIRED` | Bản nháp chưa có thời điểm đóng. |
| 400 | `COMMUNITY_TIME_EXPIRED` | Đã quá thời gian – cần sửa lại thời gian trước khi mở. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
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
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `SurveyStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Open-daef4656aa71-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Open"]
    N1 --> N2
    N3["OpenSurveyCommandHandler.WithSurveyLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithLockedAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Open-daef4656aa71-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Open` |
| OpenSurveyCommandHandler | `WithSurveyLockAsync` |
| SurveyStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as OpenSurveyCommandHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: POST Open
    P1->>P2: WithSurveyLockAsync
    P2->>P3: WithLockedAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/tenants/{tenantId}/surveys/{surveyId}/close

Action: `Close`.

### Overview

Thực hiện thao tác `Close` của `SurveysController`. Luồng được xử lý bởi `CloseSurveyCommand`.

Đóng sớm không cần lý do và không gửi thông báo; hội viên chưa trả lời không trả lời được nữa và khảo sát không mở lại được.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/close` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/close` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/close` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_MANAGE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/close HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/close` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/close` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SurveyDto` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `audiences` | Trường `Audiences` của `SurveyDto` | `array<SurveyAudienceInput>` | Không nullable theo kiểu | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyDto` | `array<SurveyQuestionDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyDto` | `array<SurveyOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"optionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 409 | `SURVEY_NOT_STARTED` | Khảo sát chưa đến giờ mở (`SCHEDULED`): chỉ hủy được, không đóng được. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `SurveyStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Close-406c0d3e1c6c-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Close"]
    N1 --> N2
    N3["CloseSurveyCommandHandler.WithSurveyLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithLockedAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Close-406c0d3e1c6c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Close` |
| CloseSurveyCommandHandler | `WithSurveyLockAsync` |
| SurveyStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as CloseSurveyCommandHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: POST Close
    P1->>P2: WithSurveyLockAsync
    P2->>P3: WithLockedAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. POST /api/tenants/{tenantId}/surveys/{surveyId}/cancel

Action: `Cancel`.

### Overview

Thực hiện thao tác `Cancel` của `SurveysController`. Luồng được xử lý bởi `CancelSurveyCommand`.

Hủy bản nháp không cần lý do. Hủy khảo sát đang mở (kể cả chưa đến giờ mở) phải có lý do, lưu ở `cancellationReason`; nếu khảo sát đã đến giờ mở, hội viên thuộc đối tượng nhận thông báo `SURVEY_UPDATED` kèm lý do.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/cancel` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/cancel` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/cancel` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json (tùy chọn) |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_MANAGE` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/cancel HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/cancel` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/cancel` |

Body `request` — `LifecycleReasonRequest` (tùy chọn, có thể bỏ trống body):
```json
{
  "reason": "Trùng khảo sát khác"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `reason` | Lý do; gửi kèm thông báo cho người liên quan | `string` | Bắt buộc khi khảo sát đang mở | Tối đa 500 ký tự, không chứa ký tự điều khiển | `"Trùng khảo sát khác"` |

### Response sample

Schema `SurveyDto` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "status": "ACTIVE",
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "createdByAccountId": "11111111-1111-4111-8111-111111111111",
  "createdAt": "2026-11-22T09:00:00+07:00",
  "audiences": [
    {
      "audienceType": "ALL_MEMBERS",
      "audienceId": null
    }
  ],
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `createdByAccountId` | Trường `CreatedByAccountId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `audiences` | Trường `Audiences` của `SurveyDto` | `array<SurveyAudienceInput>` | Không nullable theo kiểu | Xem Validation | `[{"audienceType":"ALL_MEMBERS","audienceId":null}]` |
| `audiences[].audienceType` | Trường `AudienceType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `ALL_MEMBERS`, `MEMBERSHIP_PACKAGE` | `"ALL_MEMBERS"` |
| `audiences[].audienceId` | Trường `AudienceId` của `SurveyDto` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyDto` | `array<SurveyQuestionDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyDto` | `array<SurveyOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"optionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `COMMUNITY_TEXT_INVALID` | Thiếu lý do khi hủy khảo sát đang mở, hoặc lý do quá 500 ký tự. |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `SurveyStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Cancel-e6c4716d9450-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Cancel"]
    N1 --> N2
    N3["CancelSurveyCommandHandler.WithSurveyLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithLockedAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Cancel-e6c4716d9450-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Cancel` |
| CancelSurveyCommandHandler | `WithSurveyLockAsync` |
| SurveyStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as CancelSurveyCommandHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: POST Cancel
    P1->>P2: WithSurveyLockAsync
    P2->>P3: WithLockedAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 8. GET /api/tenants/{tenantId}/surveys/{surveyId}/results

Action: `Results`.

### Overview

Đọc/tra cứu thao tác `Results` của `SurveysController`. Luồng được xử lý bởi `GetSurveyResultsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/results` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/results` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/results` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/results HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/results` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/results` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SurveyResults` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "totalResponses": 1,
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "answeredCount": 1,
      "numericCount": 1,
      "average": null,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "count": 1,
          "percentage": null
        }
      ]
    }
  ],
  "participatingCompanies": null,
  "eligibleCompanies": null,
  "eligibleParticipatingCompanies": null,
  "participationRate": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyResults` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `totalResponses` | Trường `TotalResponses` của `SurveyResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions` | Trường `Questions` của `SurveyResults` | `array<SurveyQuestionResult>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyResults` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyResults` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyResults` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].answeredCount` | Trường `AnsweredCount` của `SurveyResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].numericCount` | Trường `NumericCount` của `SurveyResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].average` | Trường `Average` của `SurveyResults` | `number` | Cho phép null | Xem Validation | `null` |
| `questions[].options` | Trường `Options` của `SurveyResults` | `array<SurveyOptionResult>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyResults` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyResults` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].count` | Trường `Count` của `SurveyResults` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options[].percentage` | Trường `Percentage` của `SurveyResults` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `participatingCompanies` | Trường `ParticipatingCompanies` của `SurveyResults` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `eligibleCompanies` | Trường `EligibleCompanies` của `SurveyResults` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `eligibleParticipatingCompanies` | Trường `EligibleParticipatingCompanies` của `SurveyResults` | `integer (int64)` | Cho phép null | Xem Validation | `null` |
| `participationRate` | Trường `ParticipationRate` của `SurveyResults` | `number (decimal)` | Cho phép null | Xem Validation | `null` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `ForbiddenException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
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

![Activity Diagram](diagrams/SurveysController-Results-faeb40f735f0-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Results"]
    N1 --> N2
    N3["GetSurveyResultsQueryHandler.WithSurveyReadLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithReadLockAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Results-faeb40f735f0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Results` |
| GetSurveyResultsQueryHandler | `WithSurveyReadLockAsync` |
| SurveyStore | `WithReadLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as GetSurveyResultsQueryHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: GET Results
    P1->>P2: WithSurveyReadLockAsync
    P2->>P3: WithReadLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 9. GET /api/tenants/{tenantId}/surveys/{surveyId}/questions/{questionId}/text-answers

Action: `TextAnswers`.

### Overview

Đọc/tra cứu thao tác `TextAnswers` của `SurveysController`. Luồng được xử lý bởi `GetSurveyTextAnswersQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/questions/{questionId:guid}/text-answers` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/questions/{questionId}/text-answers` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/questions/{questionId}/text-answers` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/questions/11111111-1111-4111-8111-111111111111/text-answers?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/questions/{questionId:guid}/text-answers` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/questions/{questionId:guid}/text-answers` |
| `questionId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/questions/{questionId:guid}/text-answers` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "text": "Ví dụ"
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SurveyTextAnswer>` | Không nullable theo kiểu | Xem Validation | `[{"text":"Ví dụ"}]` |
| `items[].text` | Trường `Text` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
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
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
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

![Activity Diagram](diagrams/SurveysController-TextAnswers-f78ff131cc5b-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.TextAnswers"]
    N1 --> N2
    N3["GetSurveyTextAnswersQueryHandler.WithSurveyReadLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithReadLockAsync"]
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

![Sequence Diagram](diagrams/SurveysController-TextAnswers-f78ff131cc5b-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `TextAnswers` |
| GetSurveyTextAnswersQueryHandler | `WithSurveyReadLockAsync` |
| SurveyStore | `WithReadLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as GetSurveyTextAnswersQueryHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: GET TextAnswers
    P1->>P2: WithSurveyReadLockAsync
    P2->>P3: WithReadLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 10. GET /api/tenants/{tenantId}/surveys/{surveyId}/responses

Action: `Responses`.

### Overview

Đọc/tra cứu thao tác `Responses` của `SurveysController`. Luồng được xử lý bởi `GetSurveyResponsesQuery`.

Khảo sát ẩn danh trả 403 `SURVEY_ANONYMOUS_RESPONSES`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/responses` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/responses` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/responses` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `COMMUNITY_SURVEY_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/responses?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/responses` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/responses` |
| `page` | query | `integer` | Default: `1` | Xem Validation |
| `pageSize` | query | `integer` | Default: `20` | Xem Validation |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `PageResult` (ví dụ):
```json
{
  "items": [
    {
      "responseId": "11111111-1111-4111-8111-111111111111",
      "accountId": null,
      "companyId": null,
      "submittedAt": "2026-11-22T09:00:00+07:00",
      "answers": [
        {
          "questionId": "11111111-1111-4111-8111-111111111111",
          "textValue": null,
          "numberValue": null,
          "optionIds": [
            null
          ]
        }
      ],
      "companyName": null,
      "accountName": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SurveyResponseDetail>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].responseId` | Trường `ResponseId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].accountId` | ID tài khoản | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].companyId` | ID doanh nghiệp | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `items[].submittedAt` | Trường `SubmittedAt` của `PageResult` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].answers` | Trường `Answers` của `PageResult` | `array<SurveyOwnAnswerDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].answers[].questionId` | Trường `QuestionId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].answers[].textValue` | Trường `TextValue` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].answers[].numberValue` | Trường `NumberValue` của `PageResult` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `items[].answers[].optionIds` | Trường `OptionIds` của `PageResult` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |
| `items[].companyName` | Trường `CompanyName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
| `items[].accountName` | Trường `AccountName` của `PageResult` | `string` | Cho phép null | Xem Validation | `null` |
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
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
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

![Activity Diagram](diagrams/SurveysController-Responses-16e9328ee0c5-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Responses"]
    N1 --> N2
    N3["GetSurveyResponsesQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithReadLockAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Responses-16e9328ee0c5-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Responses` |
| GetSurveyResponsesQueryHandler | `Handle` |
| SurveyStore | `WithReadLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as GetSurveyResponsesQueryHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: GET Responses
    P1->>P2: Handle
    P2->>P3: WithReadLockAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 11. GET /api/tenants/{tenantId}/surveys/available

Action: `Available`.

### Overview

Đọc/tra cứu thao tác `Available` của `SurveysController`. Luồng được xử lý bởi `GetAvailableSurveysQuery`.

Chỉ `BUSINESS_OWNER` có công ty. 403 có `code`: `SURVEY_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `SURVEY_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động), `SURVEY_MEMBERSHIP_REQUIRED` (không có hội viên còn hiệu lực). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/available` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/available` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/available` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/surveys/available?page=1&pageSize=20 HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/available` |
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
      "surveyId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "title": "Ví dụ",
      "status": "ACTIVE",
      "anonymousResponse": false,
      "opensAt": null,
      "closesAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "alreadySubmitted": false,
      "questionCount": 1
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `items` | Danh sách kết quả | `array<SurveySummary>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `items[].surveyId` | Trường `SurveyId` của `PageResult` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `items[].title` | Trường `Title` của `PageResult` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `items[].status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `items[].anonymousResponse` | Trường `AnonymousResponse` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].opensAt` | Trường `OpensAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].closesAt` | Trường `ClosesAt` của `PageResult` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `items[].createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `items[].alreadySubmitted` | Trường `AlreadySubmitted` của `PageResult` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `items[].questionCount` | Trường `QuestionCount` của `PageResult` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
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

![Activity Diagram](diagrams/SurveysController-Available-2454110cc908-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Available"]
    N1 --> N2
    N3["GetAvailableSurveysQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.ListAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Available-2454110cc908-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Available` |
| GetAvailableSurveysQueryHandler | `Handle` |
| SurveyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as GetAvailableSurveysQueryHandler
    participant P3 as SurveyStore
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

## 12. GET /api/tenants/{tenantId}/surveys/{surveyId}/participation

Action: `Participation`.

### Overview

Đọc/tra cứu thao tác `Participation` của `SurveysController`. Luồng được xử lý bởi `GetSurveyParticipationQuery`.

Chỉ `BUSINESS_OWNER` có công ty. 403 có `code`: `SURVEY_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `SURVEY_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động), `SURVEY_MEMBERSHIP_REQUIRED` (không có hội viên còn hiệu lực), `SURVEY_NOT_IN_AUDIENCE` (doanh nghiệp không thuộc đối tượng). Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/participation` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/participation` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/participation` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/participation HTTP/1.1
Host: localhost:5401
Accept: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/participation` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/participation` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `SurveyParticipationDto` (ví dụ):
```json
{
  "surveyId": "11111111-1111-4111-8111-111111111111",
  "title": "Ví dụ",
  "description": null,
  "anonymousResponse": false,
  "opensAt": null,
  "closesAt": null,
  "questions": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "questionText": "Ví dụ",
      "questionType": "SINGLE_CHOICE",
      "isRequired": false,
      "sortOrder": 1,
      "options": [
        {
          "optionId": "11111111-1111-4111-8111-111111111111",
          "optionText": "Ví dụ",
          "sortOrder": 1
        }
      ]
    }
  ],
  "alreadySubmitted": false,
  "status": "ACTIVE",
  "submittedAt": null,
  "myAnswers": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "textValue": null,
      "numberValue": null,
      "optionIds": [
        "11111111-1111-4111-8111-111111111111"
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `surveyId` | Trường `SurveyId` của `SurveyParticipationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `title` | Trường `Title` của `SurveyParticipationDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `anonymousResponse` | Trường `AnonymousResponse` của `SurveyParticipationDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `opensAt` | Trường `OpensAt` của `SurveyParticipationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `closesAt` | Trường `ClosesAt` của `SurveyParticipationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `questions` | Trường `Questions` của `SurveyParticipationDto` | `array<SurveyQuestionDto>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `questions[].questionId` | Trường `QuestionId` của `SurveyParticipationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].questionText` | Trường `QuestionText` của `SurveyParticipationDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].questionType` | Trường `QuestionType` của `SurveyParticipationDto` | `enum (string)` | Không nullable theo kiểu | Giá trị: `SINGLE_CHOICE`, `MULTIPLE_CHOICE`, `TEXT`, `RATING`, `NUMBER` | `"SINGLE_CHOICE"` |
| `questions[].isRequired` | Trường `IsRequired` của `SurveyParticipationDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `questions[].sortOrder` | Trường `SortOrder` của `SurveyParticipationDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `questions[].options` | Trường `Options` của `SurveyParticipationDto` | `array<SurveyOptionDto>` | Không nullable theo kiểu | Xem Validation | `[{"optionId":"11111111-1111-4111-8111-111111111111","optionText":"Ví dụ","sortOrder":1}]` |
| `questions[].options[].optionId` | Trường `OptionId` của `SurveyParticipationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `questions[].options[].optionText` | Trường `OptionText` của `SurveyParticipationDto` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `questions[].options[].sortOrder` | Trường `SortOrder` của `SurveyParticipationDto` | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `alreadySubmitted` | Trường `AlreadySubmitted` của `SurveyParticipationDto` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `status` | Trạng thái | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedAt` | Trường `SubmittedAt` của `SurveyParticipationDto` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `myAnswers` | Trường `MyAnswers` của `SurveyParticipationDto` | `array<SurveyOwnAnswerDto>` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `myAnswers[].questionId` | Trường `QuestionId` của `SurveyParticipationDto` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `myAnswers[].textValue` | Trường `TextValue` của `SurveyParticipationDto` | `string` | Cho phép null | Xem Validation | `null` |
| `myAnswers[].numberValue` | Trường `NumberValue` của `SurveyParticipationDto` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `myAnswers[].optionIds` | Trường `OptionIds` của `SurveyParticipationDto` | `array<string (GUID)>` | Không nullable theo kiểu | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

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
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Participation-65b97409ed8c-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Participation"]
    N1 --> N2
    N3["GetSurveyParticipationQueryHandler.Handle"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.FindAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Participation-65b97409ed8c-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Participation` |
| GetSurveyParticipationQueryHandler | `Handle` |
| SurveyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as GetSurveyParticipationQueryHandler
    participant P3 as SurveyStore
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

## 13. POST /api/tenants/{tenantId}/surveys/{surveyId}/responses

Action: `Submit`.

### Overview

Thực hiện thao tác `Submit` của `SurveysController`. Luồng được xử lý bởi `SubmitSurveyResponseCommand`.

Chỉ `BUSINESS_OWNER` có công ty. 403 có `code`: `SURVEY_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `SURVEY_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động), `SURVEY_MEMBERSHIP_REQUIRED` (không có hội viên còn hiệu lực), `SURVEY_NOT_IN_AUDIENCE`. Sai hiệp hội trả 403 không mã.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/responses` |
| URL service (Compose Development) | `http://localhost:5401/api/tenants/{tenantId}/surveys/{surveyId}/responses` |
| URL Gateway | `http://localhost:5001/community-event/api/tenants/{tenantId}/surveys/{surveyId}/responses` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/surveys/11111111-1111-4111-8111-111111111111/responses HTTP/1.1
Host: localhost:5401
Accept: application/json
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/responses` |
| `surveyId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/surveys/{surveyId:guid}/responses` |

Body `request` — `SurveySubmitRequest`:
```json
{
  "answers": [
    {
      "questionId": "11111111-1111-4111-8111-111111111111",
      "textValue": null,
      "numberValue": null,
      "optionIds": [
        "11111111-1111-4111-8111-111111111111"
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `answers` | Trường `Answers` của `SurveySubmitRequest` | `array<SurveyAnswerInput>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `answers[].questionId` | Trường `QuestionId` của `SurveySubmitRequest` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `answers[].textValue` | Trường `TextValue` của `SurveySubmitRequest` | `string` | Cho phép null | Xem Validation | `null` |
| `answers[].numberValue` | Trường `NumberValue` của `SurveySubmitRequest` | `number (decimal)` | Cho phép null | Xem Validation | `null` |
| `answers[].optionIds` | Trường `OptionIds` của `SurveySubmitRequest` | `array<string (GUID)>` | Cho phép null | Xem Validation | `["11111111-1111-4111-8111-111111111111"]` |

### Response sample

Schema `SurveySubmissionReceipt` (ví dụ):
```json
{
  "responseId": null,
  "submittedAt": null,
  "alreadySubmitted": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `responseId` | Trường `ResponseId` của `SurveySubmissionReceipt` | `string (GUID)` | Cho phép null | Xem Validation | `null` |
| `submittedAt` | Trường `SubmittedAt` của `SurveySubmissionReceipt` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `alreadySubmitted` | Trường `AlreadySubmitted` của `SurveySubmissionReceipt` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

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
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `ExternalDependencyUnavailableException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `NotSupportedException` | A supported relational provider is required. |
| Theo middleware | `SurveyStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `SurveyStateException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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

![Activity Diagram](diagrams/SurveysController-Submit-bcebab2e03c0-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SurveysController.Submit"]
    N1 --> N2
    N3["SubmitSurveyResponseCommandHandler.WithSurveyLockAsync"]
    N2 --> N3
    N4["Kiểm tra điều kiện nghiệp vụ"]
    N3 --> N4
    N5["SurveyStore.WithLockedAsync"]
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

![Sequence Diagram](diagrams/SurveysController-Submit-bcebab2e03c0-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SurveysController | `Submit` |
| SubmitSurveyResponseCommandHandler | `WithSurveyLockAsync` |
| SurveyStore | `WithLockedAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SurveysController
    participant P2 as SubmitSurveyResponseCommandHandler
    participant P3 as SurveyStore
    participant P4 as PostgreSQL
    P0->>P1: POST Submit
    P1->>P2: WithSurveyLockAsync
    P2->>P3: WithLockedAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
