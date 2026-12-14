# DocumentFilesController

Company-Membership — doanh nghiệp và hội viên.
Nhóm API `DocumentFilesController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `POST` | `/api/business-registrations/{id}/documents/upload` | `RegistrationUpload` | [Chi tiết](#1-post-apibusiness-registrationsiddocumentsupload) |
| 2 | `DELETE` | `/api/business-registrations/{id}/documents/{documentId}` | `RegistrationDelete` | [Chi tiết](#2-delete-apibusiness-registrationsiddocumentsdocumentid) |
| 3 | `GET` | `/api/business-registrations/{id}/documents/{documentId}/download` | `RegistrationDownload` | [Chi tiết](#3-get-apibusiness-registrationsiddocumentsdocumentiddownload) |
| 4 | `GET` | `/api/business-registrations/{id}/documents/{documentId}/view` | `RegistrationView` | [Chi tiết](#4-get-apibusiness-registrationsiddocumentsdocumentidview) |
| 5 | `GET` | `/api/admin/business-registrations/{id}/documents/{documentId}/view` | `RegistrationAdminView` | [Chi tiết](#5-get-apiadminbusiness-registrationsiddocumentsdocumentidview) |
| 6 | `GET` | `/api/membership-applications/{id}/approved-business-documents/{documentId}/download` | `ApprovedBusinessOwnerDownload` | [Chi tiết](#6-get-apimembership-applicationsidapproved-business-documentsdocumentiddownload) |
| 7 | `GET` | `/api/association/tenants/{tenantId}/membership-applications/{id}/approved-business-documents/{documentId}/view` | `ApprovedBusinessReviewView` | [Chi tiết](#7-get-apiassociationtenantstenantidmembership-applicationsidapproved-business-documentsdocumentidview) |

Hồ sơ đăng ký doanh nghiệp hiện tại gồm cả tệp giữ lại khi bổ sung, tối đa 20 tệp, 5 tệp mỗi loại và 50 MB tổng cộng. Khi được yêu cầu bổ sung, doanh nghiệp có thể gỡ tệp rồi tải bản thay thế. Tệp từng nộp được giữ cho SA đối chiếu qua danh sách và API xem tệp quản trị (`removedAt` khác null). Tệp đã gỡ không tính vào hồ sơ hiện tại hoặc điều kiện đủ giấy tờ.

## 1. POST /api/business-registrations/{id}/documents/upload

Action: `RegistrationUpload`.

### Overview

Thực hiện thao tác `RegistrationUpload` của `DocumentFilesController`. Luồng được xử lý bởi `UploadRegistrationDocumentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/business-registrations/{id:guid}/documents/upload` |
| URL service (Compose Development) | `http://localhost:5301/api/business-registrations/{id}/documents/upload` |
| URL Gateway | `http://localhost:5001/company-membership/api/business-registrations/{id}/documents/upload` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 10551296 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
POST /api/business-registrations/11111111-1111-4111-8111-111111111111/documents/upload HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/business-registrations/{id:guid}/documents/upload` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `DocumentUploadForm` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |
| `documentType` | Trường `DocumentType` của `DocumentUploadForm` | `string` | Bắt buộc | Bắt buộc; Tối đa 80 ký tự/phần tử | `"Ví dụ"` |
| `file` | File tải lên | `file` | Bắt buộc | Bắt buộc | `"example.png"` |

### Response sample

Schema `BusinessRegistrationDocumentView` (ví dụ):
```json
{
  "documentId": "11111111-1111-4111-8111-111111111111",
  "registrationId": "11111111-1111-4111-8111-111111111111",
  "documentType": "Ví dụ",
  "fileName": "Ví dụ",
  "objectKey": "Ví dụ",
  "contentType": "Ví dụ",
  "checksumSha256": "Ví dụ",
  "uploadedAt": "2026-11-22T09:00:00+07:00"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `documentId` | Trường `DocumentId` của `BusinessRegistrationDocumentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `registrationId` | Trường `RegistrationId` của `BusinessRegistrationDocumentView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `documentType` | Trường `DocumentType` của `BusinessRegistrationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `objectKey` | Trường `ObjectKey` của `BusinessRegistrationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `BusinessRegistrationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checksumSha256` | Trường `ChecksumSha256` của `BusinessRegistrationDocumentView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `uploadedAt` | Trường `UploadedAt` của `BusinessRegistrationDocumentView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_MISMATCH` | Dữ liệu yêu cầu không khớp thông tin đang được kiểm tra. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_METADATA` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_METADATA` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `REGISTRATION_DOCUMENT_COUNT_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `REGISTRATION_DOCUMENT_TOTAL_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `REGISTRATION_DOCUMENT_TOTAL_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `DOCUMENT_TYPE_FILE_LIMIT_REACHED` | Loại giấy tờ đã đủ 5 tệp đang có trong hồ sơ. |
| 409 | `DOCUMENT_TYPE_FILE_LIMIT_REACHED` | Loại giấy tờ đã đủ 5 tệp đang có trong hồ sơ. |
| 409 | `DOCUMENT_TYPE_NOT_ACTIVE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 413 | `DOCUMENT_TOO_LARGE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "DOCUMENT_CONTENT_INVALID",
  "code": "DOCUMENT_CONTENT_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/DocumentFilesController-RegistrationUpload-3753645c29d9-activity.svg)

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
    N3["DocumentFilesController.RegistrationUpload"]
    N2 --> N3
    N4["UploadRegistrationDocumentCommandHandler.HandleCoreAsync"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.LoadAsync"]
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

![Sequence Diagram](diagrams/DocumentFilesController-RegistrationUpload-3753645c29d9-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| DocumentFilesController | `RegistrationUpload` |
| UploadRegistrationDocumentCommandHandler | `HandleCoreAsync` |
| RegistrationActions | `LoadAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as DocumentFilesController
    participant P2 as UploadRegistrationDocumentCommandHandler
    participant P3 as RegistrationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: POST RegistrationUpload
    P1->>P2: HandleCoreAsync
    P2->>P3: LoadAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. DELETE /api/business-registrations/{id}/documents/{documentId}

Action: `RegistrationDelete`.

### Overview

Xóa/thu hồi thao tác `RegistrationDelete` của `DocumentFilesController`. Luồng được xử lý bởi `DeleteRegistrationDocumentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/business-registrations/{id:guid}/documents/{documentId:guid}` |
| URL service (Compose Development) | `http://localhost:5301/api/business-registrations/{id}/documents/{documentId}` |
| URL Gateway | `http://localhost:5001/company-membership/api/business-registrations/{id}/documents/{documentId}` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | application/json |
| HTTP thành công | 204 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `VERSION_REQUIRED` |
| `CONCURRENCY_CONFLICT` |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
DELETE /api/business-registrations/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/business-registrations/{id:guid}/documents/{documentId:guid}` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/business-registrations/{id:guid}/documents/{documentId:guid}` |

Body `input` — `VersionCommand`:
```json
{
  "version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `VersionCommand` | `integer (int64)` | Bắt buộc | Bắt buộc; Từ 0 đến 9.223372036854776E+18 | `null` |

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
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_REQUEST` | Thông tin yêu cầu không hợp lệ. |
| 400 | `VERSION_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `COMPANY_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `CONCURRENCY_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `LEGAL_IDENTITY_LOCKED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REFERENCE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_ALREADY_EXISTS` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `REGISTRATION_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `UNIQUE_CONFLICT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `VERIFICATION_CASE_ALREADY_OPEN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DATABASE_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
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
  "title": "INVALID_DOCUMENT_OBJECT_KEY",
  "code": "INVALID_DOCUMENT_OBJECT_KEY",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/DocumentFilesController-RegistrationDelete-02f66f158baf-activity.svg)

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
    N3["DocumentFilesController.RegistrationDelete"]
    N2 --> N3
    N4["DeleteRegistrationDocumentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.LoadAsync"]
    N5 --> N6
    N7["CompanyStore.FindAsync"]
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

![Sequence Diagram](diagrams/DocumentFilesController-RegistrationDelete-02f66f158baf-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| DocumentFilesController | `RegistrationDelete` |
| DeleteRegistrationDocumentCommandHandler | `Handle` |
| RegistrationActions | `LoadAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as DocumentFilesController
    participant P2 as DeleteRegistrationDocumentCommandHandler
    participant P3 as RegistrationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE RegistrationDelete
    P1->>P2: Handle
    P2->>P3: LoadAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 204
```

</details>

## 3. GET /api/business-registrations/{id}/documents/{documentId}/download

Action: `RegistrationDownload`.

### Overview

Đọc/tra cứu thao tác `RegistrationDownload` của `DocumentFilesController`. Luồng được xử lý bởi `DownloadRegistrationDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/business-registrations/{id:guid}/documents/{documentId:guid}/download` |
| URL service (Compose Development) | `http://localhost:5301/api/business-registrations/{id}/documents/{documentId}/download` |
| URL Gateway | `http://localhost:5001/company-membership/api/business-registrations/{id}/documents/{documentId}/download` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/business-registrations/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111/download HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/business-registrations/{id:guid}/documents/{documentId:guid}/download` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/business-registrations/{id:guid}/documents/{documentId:guid}/download` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `DocumentDownload` (ví dụ):
```json
{
  "bytes": "AQID",
  "contentType": "Ví dụ",
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `bytes` | Trường `Bytes` của `DocumentDownload` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `DocumentDownload` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "DOCUMENT_CONTENT_INVALID",
  "code": "DOCUMENT_CONTENT_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/DocumentFilesController-RegistrationDownload-34742b752880-activity.svg)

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
    N3["DocumentFilesController.RegistrationDownload"]
    N2 --> N3
    N4["DownloadRegistrationDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.LoadAsync"]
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

![Sequence Diagram](diagrams/DocumentFilesController-RegistrationDownload-34742b752880-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| DocumentFilesController | `RegistrationDownload` |
| DownloadRegistrationDocumentQueryHandler | `Handle` |
| RegistrationActions | `LoadAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as DocumentFilesController
    participant P2 as DownloadRegistrationDocumentQueryHandler
    participant P3 as RegistrationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET RegistrationDownload
    P1->>P2: Handle
    P2->>P3: LoadAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. GET /api/business-registrations/{id}/documents/{documentId}/view

Action: `RegistrationView`.

### Overview

Đọc/tra cứu thao tác `RegistrationView` của `DocumentFilesController`. Luồng được xử lý bởi `DownloadRegistrationDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/business-registrations/{id:guid}/documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5301/api/business-registrations/{id}/documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/company-membership/api/business-registrations/{id}/documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/business-registrations/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/business-registrations/{id:guid}/documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/business-registrations/{id:guid}/documents/{documentId:guid}/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `DocumentDownload` (ví dụ):
```json
{
  "bytes": "AQID",
  "contentType": "Ví dụ",
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `bytes` | Trường `Bytes` của `DocumentDownload` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `DocumentDownload` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 415 | `DOCUMENT_PREVIEW_UNSUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "DOCUMENT_CONTENT_INVALID",
  "code": "DOCUMENT_CONTENT_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/DocumentFilesController-RegistrationView-faca54c54610-activity.svg)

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
    N3["DocumentFilesController.RegistrationView"]
    N2 --> N3
    N4["DownloadRegistrationDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.LoadAsync"]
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

![Sequence Diagram](diagrams/DocumentFilesController-RegistrationView-faca54c54610-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| DocumentFilesController | `RegistrationView` |
| DownloadRegistrationDocumentQueryHandler | `Handle` |
| RegistrationActions | `LoadAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as DocumentFilesController
    participant P2 as DownloadRegistrationDocumentQueryHandler
    participant P3 as RegistrationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET RegistrationView
    P1->>P2: Handle
    P2->>P3: LoadAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/admin/business-registrations/{id}/documents/{documentId}/view

Action: `RegistrationAdminView`.

### Overview

Đọc/tra cứu thao tác `RegistrationAdminView` của `DocumentFilesController`. Luồng được xử lý bởi `DownloadRegistrationDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/admin/business-registrations/{id:guid}/documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5301/api/admin/business-registrations/{id}/documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/company-membership/api/admin/business-registrations/{id}/documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `SUPER_ADMIN` |
| `PLATFORM` |

### Request sample

```http
GET /api/admin/business-registrations/11111111-1111-4111-8111-111111111111/documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/business-registrations/{id:guid}/documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/admin/business-registrations/{id:guid}/documents/{documentId:guid}/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `DocumentDownload` (ví dụ):
```json
{
  "bytes": "AQID",
  "contentType": "Ví dụ",
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `bytes` | Trường `Bytes` của `DocumentDownload` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `DocumentDownload` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `REGISTRATION_OWNER_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `REGISTRATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 415 | `DOCUMENT_PREVIEW_UNSUPPORTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "DOCUMENT_CONTENT_INVALID",
  "code": "DOCUMENT_CONTENT_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/DocumentFilesController-RegistrationAdminView-73cfdf492f45-activity.svg)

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
    N3["DocumentFilesController.RegistrationAdminView"]
    N2 --> N3
    N4["DownloadRegistrationDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["RegistrationActions.LoadAsync"]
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

![Sequence Diagram](diagrams/DocumentFilesController-RegistrationAdminView-73cfdf492f45-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| DocumentFilesController | `RegistrationAdminView` |
| DownloadRegistrationDocumentQueryHandler | `Handle` |
| RegistrationActions | `LoadAsync` |
| CompanyStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as DocumentFilesController
    participant P2 as DownloadRegistrationDocumentQueryHandler
    participant P3 as RegistrationActions
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET RegistrationAdminView
    P1->>P2: Handle
    P2->>P3: LoadAsync
    P3->>P4: FindAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. GET /api/membership-applications/{id}/approved-business-documents/{documentId}/download

Action: `ApprovedBusinessOwnerDownload`.

### Overview

Đọc/tra cứu thao tác `ApprovedBusinessOwnerDownload` của `DocumentFilesController`. Luồng được xử lý bởi `DownloadApprovedBusinessDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/download` |
| URL service (Compose Development) | `http://localhost:5301/api/membership-applications/{id}/approved-business-documents/{documentId}/download` |
| URL Gateway | `http://localhost:5001/company-membership/api/membership-applications/{id}/approved-business-documents/{documentId}/download` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/membership-applications/11111111-1111-4111-8111-111111111111/approved-business-documents/11111111-1111-4111-8111-111111111111/download HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/download` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/download` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `DocumentDownload` (ví dụ):
```json
{
  "bytes": "AQID",
  "contentType": "Ví dụ",
  "fileName": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `bytes` | Trường `Bytes` của `DocumentDownload` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |
| `contentType` | Trường `ContentType` của `DocumentDownload` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `JOIN_REQUEST_NOT_SUBMITTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `JOIN_REQUEST_WITHDRAWN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "DOCUMENT_CONTENT_INVALID",
  "code": "DOCUMENT_CONTENT_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/DocumentFilesController-ApprovedBusinessOwnerDownload-a55d91b53bc2-activity.svg)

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
    N3["DocumentFilesController.ApprovedBusinessOwnerDownload"]
    N2 --> N3
    N4["DownloadApprovedBusinessDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ApprovedBusinessProfile.FindAsync"]
    N5 --> N6
    N7["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/DocumentFilesController-ApprovedBusinessOwnerDownload-a55d91b53bc2-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| DocumentFilesController | `ApprovedBusinessOwnerDownload` |
| DownloadApprovedBusinessDocumentQueryHandler | `Handle` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as DocumentFilesController
    participant P2 as DownloadApprovedBusinessDocumentQueryHandler
    participant P3 as ApprovedBusinessProfile
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET ApprovedBusinessOwnerDownload
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 7. GET /api/association/tenants/{tenantId}/membership-applications/{id}/approved-business-documents/{documentId}/view

Action: `ApprovedBusinessReviewView`.

### Overview

Đọc/tra cứu thao tác `ApprovedBusinessReviewView` của `DocumentFilesController`. Luồng được xử lý bởi `DownloadApprovedBusinessDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/association/tenants/{tenantId:guid}/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5301/api/association/tenants/{tenantId}/membership-applications/{id}/approved-business-documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/company-membership/api/association/tenants/{tenantId}/membership-applications/{id}/approved-business-documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | File nhị phân; Content-Type và filename từ source |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `ASSOCIATION_ADMIN` |
| `TENANT` |
| `BUSINESS_OWNER` |
| `COMPANY` |

### Request sample

```http
GET /api/association/tenants/11111111-1111-4111-8111-111111111111/membership-applications/11111111-1111-4111-8111-111111111111/approved-business-documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5301
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/view` |
| `id` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/association/tenants/{tenantId:guid}/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/view` |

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
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_CONTENT_TYPE_NOT_ALLOWED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_IMAGE_DIMENSIONS_INVALID` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DOCUMENT_PAGE_LIMIT` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `INVALID_DOCUMENT_OBJECT_KEY` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_DOCUMENT_SCOPE` | Thông tin yêu cầu không hợp lệ. |
| 400 | `INVALID_TENANT_ID` | Thông tin yêu cầu không hợp lệ. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 401 | `UNAUTHORIZED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `IAM_ACCESS_DENIED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `JOIN_REQUEST_NOT_SUBMITTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `JOIN_REQUEST_WITHDRAWN` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `SYSTEM_ROLE_SCOPE_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 403 | `VERIFIED_EMAIL_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `APPLICATION_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 404 | `DOCUMENT_NOT_FOUND` | Không tìm thấy dữ liệu được yêu cầu. |
| 409 | `BUSINESS_REGISTRATION_NOT_APPROVED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_BINARY_MISSING` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `DOCUMENT_CHECKSUM_MISMATCH` | Checksum của nội dung file không khớp giá trị đã lưu. |
| 409 | `INVALID_DOCUMENT_EVIDENCE` | Thông tin yêu cầu không hợp lệ. |
| 503 | `DOCUMENT_STORAGE_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `DOCUMENT_STORAGE_UNSAFE_PATH` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `GRPC_DEPENDENCY_REJECTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_DEPENDENCY_UNAVAILABLE` | Thành phần cần cho thao tác hiện chưa sẵn sàng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `IAM_INVALID_RESPONSE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 503 | `TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `CryptographicException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "DOCUMENT_CONTENT_INVALID",
  "code": "DOCUMENT_CONTENT_INVALID",
  "traceId": "EXAMPLE_TRACE_ID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/DocumentFilesController-ApprovedBusinessReviewView-58163e9f5afd-activity.svg)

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
    N3["DocumentFilesController.ApprovedBusinessReviewView"]
    N2 --> N3
    N4["DownloadApprovedBusinessDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["ApprovedBusinessProfile.FindAsync"]
    N5 --> N6
    N7["CompanyStore.ListAsync"]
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

![Sequence Diagram](diagrams/DocumentFilesController-ApprovedBusinessReviewView-58163e9f5afd-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| DocumentFilesController | `ApprovedBusinessReviewView` |
| DownloadApprovedBusinessDocumentQueryHandler | `Handle` |
| ApprovedBusinessProfile | `FindAsync` |
| CompanyStore | `ListAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as DocumentFilesController
    participant P2 as DownloadApprovedBusinessDocumentQueryHandler
    participant P3 as ApprovedBusinessProfile
    participant P4 as CompanyStore
    participant P5 as PostgreSQL
    P0->>P1: GET ApprovedBusinessReviewView
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: ListAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
