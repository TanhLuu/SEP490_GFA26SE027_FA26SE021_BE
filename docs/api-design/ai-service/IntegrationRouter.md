# IntegrationRouter

Tài liệu, trợ lý, gợi ý doanh nghiệp và phân tích tương tác.

JSON, ID, token và chỉ số dưới đây là ví dụ minh họa cấu trúc; không phải kết quả chạy API. Thay bằng dữ liệu thực tế đã được service sở hữu kiểm tra.

[Hướng dẫn tích hợp và mục lục AI](README.md)

## Mục lục API

| # | Method | Route | Chức năng |
| --- | --- | --- | --- |
| 1 | `PUT` | `/internal/ai/association-profiles` | [Đồng bộ hồ sơ công khai hiệp hội](#api-1) |
| 2 | `POST` | `/internal/ai/context/files` | [Nạp tài liệu làm nguồn trả lời](#api-2) |
| 3 | `POST` | `/internal/ai/context/documents/activation` | [Bật hoặc ngừng một phiên bản tài liệu](#api-3) |
| 4 | `POST` | `/internal/ai/context/documents/purge` | [Xóa tài liệu hiệp hội khỏi AI](#api-4) |
| 5 | `PUT` | `/internal/ai/match-candidates` | [Đồng bộ ứng viên kết nối doanh nghiệp](#api-5) |
| 6 | `POST` | `/internal/ai/match-candidates/deactivate` | [Ngừng ứng viên kết nối](#api-6) |
| 7 | `POST` | `/internal/ai/recommendations` | [Gợi ý doanh nghiệp phù hợp với nhu cầu](#api-7) |
| 8 | `POST` | `/internal/ai/recommendations/explain` | [Giải thích một gợi ý kết nối](#api-8) |
| 9 | `POST` | `/internal/ai/assistant/answer` | [Trả lời từ tài liệu](#api-9) |
| 10 | `POST` | `/internal/ai/assistant/answer/stream` | [Trả lời từ tài liệu qua streaming](#api-10) |
| 11 | `POST` | `/internal/ai/conversations` | [Tạo cuộc hội thoại](#api-11) |
| 12 | `POST` | `/internal/ai/conversations/{conversation_id}/deactivate` | [Xóa cuộc hội thoại](#api-12) |
| 13 | `POST` | `/internal/ai/engagement/analyze` | [Phân tích tương tác và đề xuất hỗ trợ](#api-13) |
| 14 | `POST` | `/internal/ai/engagement/classify` | [Phân loại hội viên cần quan tâm](#api-14) |
| 15 | `POST` | `/internal/ai/assistant/limits` | [Đọc giới hạn câu hỏi trợ lý](#api-15) |

<a id="api-1"></a>

## 1. PUT /internal/ai/association-profiles

### Overview

Platform gửi snapshot hồ sơ công khai để AI có nguồn thông tin hiệp hội. So sánh phiên bản trước khi cập nhật; snapshot cũ được bỏ qua và snapshot lặp không tạo bản mới.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/internal/ai/association-profiles` |
| URL Compose Development | `http://localhost:5901/internal/ai/association-profiles` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/association-profiles` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Chỉ platform-tenant-service, bằng khóa Platform entitlement được cấu hình. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
PUT /internal/ai/association-profiles HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "tenant_version": 1,
  "profile_version": 1,
  "eligible": true,
  "display_name": "Hiệp hội doanh nghiệp mẫu",
  "description": "Kết nối và hỗ trợ doanh nghiệp."
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenant_version` | Phiên bản hiệp hội | `integer` | Bắt buộc | ≥ 0; ≤ 9223372036854775807 | `1` |
| `profile_version` | Phiên bản hồ sơ | `integer` | Bắt buộc | ≥ 0; ≤ 9223372036854775807 | `1` |
| `eligible` | Có đủ điều kiện được sử dụng | `boolean` | Bắt buộc | Xem Validation | `true` |
| `display_name` | Tên hiển thị | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 255 | `"Hiệp hội doanh nghiệp mẫu"` |
| `description` | Mô tả | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 10000 | `"Kết nối và hỗ trợ doanh nghiệp."` |

### Response sample

status có thể là APPLIED, DUPLICATE hoặc STALE_IGNORED.

```json
{
  "status": "APPLIED"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `status` | Trạng thái kết quả | `string` | Bắt buộc | Xem Validation | `"APPLIED"` |

### Validation

tenant_id phải khác UUID rỗng; tenant_version/profile_version là số nguyên không âm. eligible=false cập nhật điều kiện sử dụng nguồn hồ sơ.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_CONTEXT_PERSISTENCE_UNAVAILABLE` | Chưa thể lưu hoặc đọc dữ liệu tài liệu/cache. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-association-profile-activity.svg)

[Mermaid](diagrams/IntegrationRouter-association-profile-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-association-profile-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-association-profile-sequence.mmd)

<a id="api-2"></a>

## 2. POST /internal/ai/context/files

### Overview

Nhận một file, kiểm tra định dạng, trích xuất văn bản, chia đoạn và lưu vào kho tài liệu AI. File gốc được dọn sau xử lý; việc lập vector có thể được thực hiện khi truy xuất.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/context/files` |
| URL Compose Development | `http://localhost:5901/internal/ai/context/files` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/context/files` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  Caller phải trong allowlist context writer; token có tenant_id. Tài liệu hiệp hội chỉ company-membership-service, khóa Company context và external_source_id=tenant. |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/context/files HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: multipart/form-data; boundary=example-boundary
```

Gửi các trường sau trong form; file là dữ liệu nhị phân, không phải JSON:

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `file` | File cần trích xuất văn bản | `string (binary)` | Bắt buộc | Xem Validation | `"@huong-dan.txt"` |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `expires_at` | Thời điểm hết hạn | `string (date-time) / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |
| `external_source_id` | ID nguồn tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"11111111-1111-4111-8111-111111111111"` |
| `source_type` | Loại nguồn tài liệu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` | `"ASSOCIATION_DOCUMENT"` |
| `external_document_id` | ID tài liệu tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"33333333-3333-4333-8333-333333333333"` |
| `source_version` | Phiên bản nguồn | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"1"` |
| `title` | Tiêu đề | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 256 | `"Hướng dẫn tham dự sự kiện"` |

Ví dụ trên Ubuntu (curl tự tạo multipart boundary; không đặt Content-Type bằng tay):

```bash
curl -X POST http://localhost:5901/internal/ai/context/files \
  -H "Authorization: Bearer $SERVICE_JWT" \
  -H "X-Correlation-Id: ai-upload-001" \
  -F "tenant_id=11111111-1111-4111-8111-111111111111" \
  -F "source_type=ASSOCIATION_DOCUMENT" \
  -F "external_source_id=11111111-1111-4111-8111-111111111111" \
  -F "external_document_id=33333333-3333-4333-8333-333333333333" \
  -F "source_version=1" \
  -F "title=Hướng dẫn tham dự sự kiện" \
  -F "file=@huong-dan.txt;type=text/plain"
```

### Response sample

page_count có thể null ở định dạng không xác định trang. Các giới hạn trên là mặc định ứng dụng; cấu hình môi trường có thể thay đổi.

```json
{
  "source_id": "11111111-1111-4111-8111-111111111111",
  "document_id": "33333333-3333-4333-8333-333333333333",
  "chunk_count": 3,
  "content_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "duplicate": false,
  "source_version": "1",
  "original_filename": "huong-dan.txt",
  "detected_file_type": "TXT",
  "extracted_character_count": 4200,
  "page_count": 2
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `source_id` | ID nguồn trong AI | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `document_id` | ID tài liệu trong AI | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `chunk_count` | Số đoạn được lưu | `integer` | Bắt buộc | Xem Validation | `3` |
| `content_sha256` | Checksum của nội dung theo hợp đồng API | `string` | Bắt buộc | Xem Validation | `"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"` |
| `duplicate` | Kết quả xử lý lại dữ liệu đã có | `boolean` | Bắt buộc | Mặc định `false` | `false` |
| `source_version` | Phiên bản nguồn | `string` | Bắt buộc | Xem Validation | `"1"` |
| `original_filename` | Tên file gốc | `string` | Bắt buộc | Xem Validation | `"huong-dan.txt"` |
| `detected_file_type` | Định dạng xác định sau kiểm tra | `string` | Bắt buộc | Xem Validation | `"TXT"` |
| `extracted_character_count` | Số ký tự trích xuất | `integer` | Bắt buộc | Xem Validation | `4200` |
| `page_count` | Số trang đọc được hoặc ước tính | `integer / null` | Bắt buộc; nhận null | Xem Validation | `2` |

### Validation

Một file và tối đa 7 trường form, không lặp tên trường. Metadata tối đa 4096 byte mỗi trường. File mặc định ≤5 MiB; request multipart thêm tối đa 65536 byte overhead. Không OCR. Nguồn ASSOCIATION_DOCUMENT chỉ cho TXT/DOC/DOCX và mặc định ≤25 trang; các nguồn được phép khác có thể dùng PDF văn bản (mặc định ≤200 trang). DOC cần bộ chuyển đổi được cài trong môi trường. Với tài liệu hiệp hội, external_source_id phải bằng tenant và source_version là số nguyên dương tăng dần. Upload lặp cùng version/nội dung trả duplicate=true; cùng version/nội dung khác trả xung đột.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_DOCUMENT_INVALID_FILE` | File, tên file hoặc metadata multipart không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 409 | `AI_CONTEXT_VERSION_CONFLICT` | Phiên bản xung đột, nội dung khác ở cùng phiên bản hoặc cập nhật phiên bản cũ. |
| 413 | `AI_CONTEXT_DOCUMENT_TOO_LARGE` | Văn bản vượt giới hạn xử lý của môi trường. |
| 413 | `AI_DOCUMENT_FILE_TOO_LARGE` | File hoặc request multipart vượt giới hạn byte. |
| 413 | `AI_DOCUMENT_TOO_MANY_PAGES` | Tài liệu vượt số trang cho phép. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_DOCUMENT_UNSUPPORTED_TYPE` | Định dạng hoặc MIME không được phép cho nguồn này. |
| 415 | `AI_MULTIPART_REQUIRED` | Upload phải dùng Content-Type multipart/form-data. |
| 422 | `AI_DOCUMENT_EXTRACTION_FAILED` | Không hoàn tất trích xuất văn bản của file. |
| 422 | `AI_DOCUMENT_TEXT_NOT_FOUND` | Không đọc được văn bản; ảnh scan không được OCR. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_CONTEXT_PERSISTENCE_UNAVAILABLE` | Chưa thể lưu hoặc đọc dữ liệu tài liệu/cache. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-ingest-file-activity.svg)

[Mermaid](diagrams/IntegrationRouter-ingest-file-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-ingest-file-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-ingest-file-sequence.mmd)

<a id="api-3"></a>

## 3. POST /internal/ai/context/documents/activation

### Overview

Đổi hiệu lực phiên bản tài liệu được chỉ định. Khi bật, ngừng các phiên bản khác của cùng tài liệu; giữ nguyên các tài liệu khác trong nguồn.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/context/documents/activation` |
| URL Compose Development | `http://localhost:5901/internal/ai/context/documents/activation` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/context/documents/activation` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  Caller phải trong allowlist context writer; token có tenant_id. Tài liệu hiệp hội chỉ company-membership-service, khóa Company context và external_source_id=tenant. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/context/documents/activation HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "source_type": "ASSOCIATION_DOCUMENT",
  "external_source_id": "11111111-1111-4111-8111-111111111111",
  "external_document_id": "33333333-3333-4333-8333-333333333333",
  "source_version": "1",
  "is_active": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `source_type` | Loại nguồn tài liệu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` | `"ASSOCIATION_DOCUMENT"` |
| `external_source_id` | ID nguồn tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"11111111-1111-4111-8111-111111111111"` |
| `external_document_id` | ID tài liệu tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"33333333-3333-4333-8333-333333333333"` |
| `source_version` | Phiên bản nguồn | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"1"` |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `true` |

### Response sample

```json
{
  "is_active": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `true` |

### Validation

Không dùng cho projection do service sở hữu. Với ASSOCIATION_DOCUMENT chỉ thay đổi phiên bản mới nhất.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_CONTEXT_INVALID_INPUT` | Nguồn, truy vấn hoặc yêu cầu tài liệu không được hỗ trợ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 404 | `AI_CONTEXT_NOT_FOUND` | Chưa tìm thấy tài liệu hoặc bằng chứng phù hợp. |
| 409 | `AI_CONTEXT_VERSION_CONFLICT` | Phiên bản xung đột, nội dung khác ở cùng phiên bản hoặc cập nhật phiên bản cũ. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_CONTEXT_PERSISTENCE_UNAVAILABLE` | Chưa thể lưu hoặc đọc dữ liệu tài liệu/cache. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-document-activation-activity.svg)

[Mermaid](diagrams/IntegrationRouter-document-activation-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-document-activation-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-document-activation-sequence.mmd)

<a id="api-4"></a>

## 4. POST /internal/ai/context/documents/purge

### Overview

Xóa mọi phiên bản của một tài liệu cùng các đoạn và vector liên quan. Lưu dấu xóa để upload đang chạy không khôi phục tài liệu; xóa cache của tenant.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/context/documents/purge` |
| URL Compose Development | `http://localhost:5901/internal/ai/context/documents/purge` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/context/documents/purge` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  Caller phải trong allowlist context writer; token có tenant_id. Tài liệu hiệp hội chỉ company-membership-service, khóa Company context và external_source_id=tenant. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/context/documents/purge HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "source_type": "ASSOCIATION_DOCUMENT",
  "external_source_id": "11111111-1111-4111-8111-111111111111",
  "external_document_id": "33333333-3333-4333-8333-333333333333"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `source_type` | Loại nguồn tài liệu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` | `"ASSOCIATION_DOCUMENT"` |
| `external_source_id` | ID nguồn tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"11111111-1111-4111-8111-111111111111"` |
| `external_document_id` | ID tài liệu tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"33333333-3333-4333-8333-333333333333"` |

### Response sample

```json
{
  "removed_versions": 2
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `removed_versions` | Số phiên bản tài liệu bị xóa | `integer` | Bắt buộc | Xem Validation | `2` |

### Validation

Chỉ nguồn ASSOCIATION_DOCUMENT được cấu hình. Có thể gọi lại; removed_versions=0 nếu các phiên bản đã được xóa. Lỗi cache có thể xuất hiện sau khi dữ liệu đã xóa; service sở hữu cần cho phép thử lại.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_CONTEXT_INVALID_INPUT` | Nguồn, truy vấn hoặc yêu cầu tài liệu không được hỗ trợ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_CONTEXT_PERSISTENCE_UNAVAILABLE` | Chưa thể lưu hoặc đọc dữ liệu tài liệu/cache. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-document-purge-activity.svg)

[Mermaid](diagrams/IntegrationRouter-document-purge-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-document-purge-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-document-purge-sequence.mmd)

<a id="api-5"></a>

## 5. PUT /internal/ai/match-candidates

### Overview

Lưu snapshot hồ sơ doanh nghiệp và các bài mua/bán để phục vụ ghép đối tác. Đồng bộ projection là thao tác lưu ngắn; vector được xử lý theo lô trong luồng gợi ý.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `PUT` |
| Route tại service | `/internal/ai/match-candidates` |
| URL Compose Development | `http://localhost:5901/internal/ai/match-candidates` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/match-candidates` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Body batch ứng viên có giới hạn tối thiểu 4 MiB. `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
PUT /internal/ai/match-candidates HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "external_candidate_id": "b2b:22222222-2222-4222-8222-222222222222",
  "source_version": "1",
  "display_name": "Hiệp hội doanh nghiệp mẫu",
  "profile_text": "Doanh nghiệp cung cấp bao bì giấy.",
  "expires_at": null,
  "posts": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `external_candidate_id` | ID doanh nghiệp ứng viên tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"b2b:22222222-2222-4222-8222-222222222222"` |
| `source_version` | Phiên bản nguồn | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"1"` |
| `display_name` | Tên hiển thị | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 256 | `"Hiệp hội doanh nghiệp mẫu"` |
| `profile_text` | Văn bản hồ sơ để lập chỉ mục | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 100000 | `"Doanh nghiệp cung cấp bao bì giấy."` |
| `expires_at` | Thời điểm hết hạn | `string (date-time) / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |
| `posts` | Các bài giao thương của ứng viên | `array<object> / null` | Có thể bỏ qua; nhận null | Phần tử ≤ 2000 | `null` |
| `posts[].external_post_id` | ID bài giao thương | `string (uuid)` | Bắt buộc | Xem Validation | `null` |
| `posts[].direction` | Chiều mua hoặc bán | `string` | Bắt buộc | BUY, SELL | `null` |
| `posts[].post_version` | Phiên bản bài | `integer` | Bắt buộc | ≥ 0 | `null` |
| `posts[].content` | Nội dung | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 16000 | `null` |
| `posts[].category_code` | Mã ngành hàng | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 50; Pattern `^[A-Z0-9_]+$` | `null` |
| `posts[].parent_category_code` | Mã nhóm ngành hàng cha | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 50; Pattern `^[A-Z0-9_]+$` | `null` |

### Response sample

```json
{
  "candidate_id": "11111111-1111-4111-8111-111111111111",
  "profile_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "duplicate": false,
  "is_active": true,
  "external_candidate_id": "b2b:22222222-2222-4222-8222-222222222222",
  "source_version": "1"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `candidate_id` | ID ứng viên trong AI | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `profile_sha256` | Checksum của hồ sơ theo hợp đồng API | `string` | Bắt buộc | Xem Validation | `"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"` |
| `duplicate` | Kết quả xử lý lại dữ liệu đã có | `boolean` | Bắt buộc | Mặc định `false` | `false` |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Mặc định `true` | `true` |
| `external_candidate_id` | ID doanh nghiệp ứng viên tại service sở hữu | `string` | Bắt buộc | Xem Validation | `"b2b:22222222-2222-4222-8222-222222222222"` |
| `source_version` | Phiên bản nguồn | `string` | Bắt buộc | Xem Validation | `"1"` |

### Validation

candidate_type được server đặt COMPANY, không gửi trong body. ID bài trong posts phải khác nhau. expires_at nếu có phải kèm múi giờ. Giới hạn profile_text trong DTO là 100000 ký tự, nhưng mặc định xử lý là 20000. Snapshot cũ được gửi lại không tự kích hoạt ứng viên đã ngừng.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 400 | `AI_MATCH_INVALID_INPUT` | Hồ sơ, ID chủ doanh nghiệp, truy vấn hoặc giới hạn gợi ý không hợp lệ. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 409 | `AI_MATCH_CANDIDATE_VERSION_CONFLICT` | Cùng phiên bản ứng viên nhưng nội dung đã thay đổi. |
| 413 | `AI_MATCH_CANDIDATE_TOO_LARGE` | Hồ sơ ứng viên vượt giới hạn ký tự xử lý. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_MATCH_PERSISTENCE_UNAVAILABLE` | Chưa thể đọc/lưu ứng viên hoặc kết quả gợi ý. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-ingest-candidate-activity.svg)

[Mermaid](diagrams/IntegrationRouter-ingest-candidate-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-ingest-candidate-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-ingest-candidate-sequence.mmd)

<a id="api-6"></a>

## 6. POST /internal/ai/match-candidates/deactivate

### Overview

Đặt ứng viên thuộc tenant sang không hoạt động để các lần ghép sau bỏ qua ứng viên này.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/match-candidates/deactivate` |
| URL Compose Development | `http://localhost:5901/internal/ai/match-candidates/deactivate` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/match-candidates/deactivate` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/match-candidates/deactivate HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "external_candidate_id": "b2b:22222222-2222-4222-8222-222222222222"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `external_candidate_id` | ID doanh nghiệp ứng viên tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"b2b:22222222-2222-4222-8222-222222222222"` |

### Response sample

```json
{
  "is_active": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `false` |

### Validation

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 400 | `AI_MATCH_INVALID_INPUT` | Hồ sơ, ID chủ doanh nghiệp, truy vấn hoặc giới hạn gợi ý không hợp lệ. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_MATCH_PERSISTENCE_UNAVAILABLE` | Chưa thể đọc/lưu ứng viên hoặc kết quả gợi ý. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-deactivate-candidate-activity.svg)

[Mermaid](diagrams/IntegrationRouter-deactivate-candidate-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-deactivate-candidate-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-deactivate-candidate-sequence.mmd)

<a id="api-7"></a>

## 7. POST /internal/ai/recommendations

### Overview

Lọc snapshot ứng viên đủ điều kiện trong tenant, ghép theo nội dung và lưu kết quả theo lần chạy. Nếu có vector phù hợp, dùng độ tương đồng embedding; có luồng xếp hạng tìm kiếm văn bản khi semantic snapshot chưa khả dụng.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/recommendations` |
| URL Compose Development | `http://localhost:5901/internal/ai/recommendations` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/recommendations` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/recommendations HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Idempotency-Key: ai-request-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "owner_company_id": "22222222-2222-4222-8222-222222222222",
  "subject_type": "NEED",
  "external_subject_id": "b2b:33333333-3333-4333-8333-333333333333",
  "subject_version": "1",
  "query_text": "Cần mua bao bì giấy.",
  "top_k": 5,
  "candidate_id_prefix": null,
  "exclude_external_candidate_ids": [
    "Giá trị minh họa"
  ],
  "subject_direction": null,
  "category_code": null,
  "parent_category_code": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `owner_company_id` | ID doanh nghiệp yêu cầu gợi ý | `string (uuid)` | Bắt buộc | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `subject_type` | Loại đối tượng cần xử lý | `string` | Bắt buộc | NEED | `"NEED"` |
| `external_subject_id` | ID đối tượng tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"b2b:33333333-3333-4333-8333-333333333333"` |
| `subject_version` | Phiên bản đối tượng | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"1"` |
| `query_text` | Nội dung nhu cầu cần ghép | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 16000 | `"Cần mua bao bì giấy."` |
| `top_k` | Số kết quả tối đa | `integer / null` | Có thể bỏ qua; nhận null | ≥ 1; ≤ 100 | `5` |
| `candidate_id_prefix` | Giới hạn namespace ứng viên, ví dụ b2b: | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≥ 2; Ký tự ≤ 17; Pattern `^[a-z0-9]{1,16}:$` | `null` |
| `exclude_external_candidate_ids` | Các ID ứng viên cần loại khỏi kết quả | `array<string>` | Có thể bỏ qua | Phần tử ≤ 1000 | `["Giá trị minh họa"]` |
| `subject_direction` | Chiều của bài nhu cầu | `string / null` | Có thể bỏ qua; nhận null | BUY, SELL | `null` |
| `category_code` | Mã ngành hàng | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 50; Pattern `^[A-Z0-9_]+$` | `null` |
| `parent_category_code` | Mã nhóm ngành hàng cha | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≤ 50; Pattern `^[A-Z0-9_]+$` | `null` |

### Response sample

score_kind là EMBEDDING_COSINE hoặc LEXICAL_FTS; reason_code tương ứng SEMANTIC_MATCH hoặc LEXICAL_MATCH. recommendations có thể rỗng. score không thể so sánh trực tiếp giữa hai cách tính.

```json
{
  "recommendation_run_id": "11111111-1111-4111-8111-111111111111",
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "subject_type": "NEED",
  "external_subject_id": "b2b:33333333-3333-4333-8333-333333333333",
  "subject_version": "1",
  "duplicate": false,
  "candidate_count": 1,
  "recommendations": [
    {
      "candidate_id": "22222222-2222-4222-8222-222222222222",
      "external_candidate_id": "b2b:22222222-2222-4222-8222-222222222222",
      "candidate_type": "COMPANY",
      "source_version": "1",
      "display_name": "Doanh nghiệp bao bì mẫu",
      "rank": 1,
      "score": 0.81,
      "score_kind": "EMBEDDING_COSINE",
      "reason_code": "SEMANTIC_MATCH",
      "recommendation_result_id": "33333333-3333-4333-8333-333333333333",
      "matched_unit_id": "33333333-3333-4333-8333-333333333333",
      "matched_post_id": "33333333-3333-4333-8333-333333333333",
      "matched_post_version": 1
    }
  ],
  "status": "SUCCEEDED"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `recommendation_run_id` | ID lần chạy gợi ý | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `subject_type` | Loại đối tượng cần xử lý | `string` | Bắt buộc | Xem Validation | `"NEED"` |
| `external_subject_id` | ID đối tượng tại service sở hữu | `string` | Bắt buộc | Xem Validation | `"b2b:33333333-3333-4333-8333-333333333333"` |
| `subject_version` | Phiên bản đối tượng | `string` | Bắt buộc | Xem Validation | `"1"` |
| `duplicate` | Kết quả xử lý lại dữ liệu đã có | `boolean` | Bắt buộc | Xem Validation | `false` |
| `candidate_count` | Số ứng viên trong snapshot | `integer` | Bắt buộc | Xem Validation | `1` |
| `recommendations` | Các gợi ý theo thứ tự | `array<object>` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `recommendations[].candidate_id` | ID ứng viên trong AI | `string (uuid)` | Bắt buộc | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `recommendations[].external_candidate_id` | ID doanh nghiệp ứng viên tại service sở hữu | `string` | Bắt buộc | Xem Validation | `"b2b:22222222-2222-4222-8222-222222222222"` |
| `recommendations[].candidate_type` | Loại ứng viên | `string` | Bắt buộc | Xem Validation | `"COMPANY"` |
| `recommendations[].source_version` | Phiên bản nguồn | `string` | Bắt buộc | Xem Validation | `"1"` |
| `recommendations[].display_name` | Tên hiển thị | `string / null` | Bắt buộc; nhận null | Xem Validation | `"Doanh nghiệp bao bì mẫu"` |
| `recommendations[].rank` | Thứ hạng | `integer` | Bắt buộc | Xem Validation | `1` |
| `recommendations[].score` | Điểm phù hợp/tra cứu; không phải xác suất | `number` | Bắt buộc | Xem Validation | `0.81` |
| `recommendations[].score_kind` | Cách tính điểm | `string` | Có thể bỏ qua | Mặc định `"LEXICAL_FTS"` | `"EMBEDDING_COSINE"` |
| `recommendations[].reason_code` | Lý do ghép | `string` | Có thể bỏ qua | Mặc định `"LEXICAL_MATCH"` | `"SEMANTIC_MATCH"` |
| `recommendations[].recommendation_result_id` | ID một kết quả trong lần chạy | `string (uuid) / null` | Có thể bỏ qua; nhận null | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `recommendations[].matched_unit_id` | ID đơn vị nội dung được ghép | `string (uuid) / null` | Có thể bỏ qua; nhận null | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `recommendations[].matched_post_id` | ID bài được ghép | `string / null` | Có thể bỏ qua; nhận null | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `recommendations[].matched_post_version` | Phiên bản bài được ghép | `integer / null` | Có thể bỏ qua; nhận null | Xem Validation | `1` |
| `status` | Trạng thái kết quả | `string` | Có thể bỏ qua | Mặc định `"SUCCEEDED"` | `"SUCCEEDED"` |

### Validation

owner_company_id phải khác UUID rỗng. top_k DTO cho 1–100 nhưng mặc định xử lý tối đa 20. query_text mặc định xử lý ≤8000 ký tự. candidate_id_prefix/exclusions chỉ thu hẹp tập ứng viên của tenant. subject_direction yêu cầu bài đối tác ngược chiều. Dùng Idempotency-Key ổn định khi thử lại cùng yêu cầu; không tái sử dụng cho nội dung mới. Không gọi chat model để xếp hạng.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 400 | `AI_MATCH_INVALID_INPUT` | Hồ sơ, ID chủ doanh nghiệp, truy vấn hoặc giới hạn gợi ý không hợp lệ. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 403 | `AI_ENTITLEMENT_DENIED` | Hiệp hội chưa có quyền sử dụng AI còn hiệu lực. |
| 409 | `AI_RECOMMENDATION_IDEMPOTENCY_CONFLICT` | Khóa xử lý lại xung đột với nội dung hoặc snapshot ứng viên. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 429 | `AI_RATE_LIMITED` | Vượt giới hạn yêu cầu theo chính sách. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 502 | `AI_OUTPUT_TRUNCATED` | Đầu ra model bị cắt trước khi hoàn tất. |
| 502 | `AI_PROVIDER_INVALID_RESPONSE` | Đầu ra provider không đúng hợp đồng. |
| 502 | `AI_PROVIDER_REJECTED` | Provider từ chối yêu cầu. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_BUSY` | Chưa có chỗ chạy model hoặc model chưa sẵn sàng. |
| 503 | `AI_MATCH_INDEXING_IN_PROGRESS` | Chỉ mục cần thiết đang được xử lý. |
| 503 | `AI_MATCH_PERSISTENCE_UNAVAILABLE` | Chưa thể đọc/lưu ứng viên hoặc kết quả gợi ý. |
| 503 | `AI_PROVIDER_UNAVAILABLE` | Provider chưa khả dụng. |
| 504 | `AI_PROVIDER_TIMEOUT` | Provider không hoàn tất trong thời hạn. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-recommend-activity.svg)

[Mermaid](diagrams/IntegrationRouter-recommend-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-recommend-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-recommend-sequence.mmd)

<a id="api-8"></a>

## 8. POST /internal/ai/recommendations/explain

### Overview

Đọc kết quả gợi ý đã lưu, xác minh đối tượng và bài được ghép, rồi tạo lời giải thích dựa trên dữ liệu của hai bên.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/recommendations/explain` |
| URL Compose Development | `http://localhost:5901/internal/ai/recommendations/explain` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/recommendations/explain` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/recommendations/explain HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Idempotency-Key: ai-request-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "recommendation_run_id": "11111111-1111-4111-8111-111111111111",
  "recommendation_result_id": "33333333-3333-4333-8333-333333333333",
  "subject_text": "Cần mua bao bì giấy.",
  "matched_post_text": null,
  "matched_post_id": null,
  "matched_post_version": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `recommendation_run_id` | ID lần chạy gợi ý | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `recommendation_result_id` | ID một kết quả trong lần chạy | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `subject_text` | Văn bản đối tượng cần giải thích | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 24000 | `"Cần mua bao bì giấy."` |
| `matched_post_text` | Văn bản bài của đối tác | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≥ 1; Ký tự ≤ 8000 | `null` |
| `matched_post_id` | ID bài được ghép | `string (uuid) / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |
| `matched_post_version` | Phiên bản bài được ghép | `integer / null` | Có thể bỏ qua; nhận null | ≥ 0 | `null` |

### Response sample

```json
{
  "explanation_id": "11111111-1111-4111-8111-111111111111",
  "execution_id": "11111111-1111-4111-8111-111111111111",
  "explanation_text": "Doanh nghiệp bạn đang cần: “Mua bao bì giấy”. Doanh nghiệp mẫu đang cung cấp: “Bao bì giấy in logo”.\n\nĐiểm chung hai bên đều ghi: “giấy kraft”.\n\nNên trao đổi thêm về: “hộp 5 lớp”.",
  "explanation_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "duplicate": false,
  "recommendation_result_id": "33333333-3333-4333-8333-333333333333",
  "prompt_key": "recommendation.explanation",
  "prompt_version": "v5"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `explanation_id` | ID lời giải thích | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `execution_id` | ID lần thực thi, có thể null với lời đáp không gọi model | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `explanation_text` | Lời giải thích | `string` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `explanation_sha256` | Checksum lời giải thích theo hợp đồng API | `string` | Bắt buộc | Xem Validation | `"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"` |
| `duplicate` | Kết quả xử lý lại dữ liệu đã có | `boolean` | Bắt buộc | Xem Validation | `false` |
| `recommendation_result_id` | ID một kết quả trong lần chạy | `string (uuid)` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `prompt_key` | Tên hợp đồng prompt | `string` | Bắt buộc | Xem Validation | `"recommendation.explanation"` |
| `prompt_version` | Phiên bản prompt | `string` | Bắt buộc | Xem Validation | `"v5"` |

### Validation

recommendation_run_id và recommendation_result_id phải thuộc cùng tenant/lần chạy. subject_text phải khớp đối tượng đã gợi ý. Metadata bài đối tác phải khớp nếu được cung cấp. Cùng Idempotency-Key không được đổi nội dung.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_EXPLANATION_INVALID_INPUT` | Kết quả gợi ý, bài liên quan hoặc nội dung giải thích không hợp lệ. |
| 400 | `AI_EXPLANATION_SUBJECT_MISMATCH` | Văn bản không khớp đối tượng của lần gợi ý. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 403 | `AI_ENTITLEMENT_DENIED` | Hiệp hội chưa có quyền sử dụng AI còn hiệu lực. |
| 409 | `AI_EXPLANATION_IDEMPOTENCY_CONFLICT` | Khóa lời giải thích được dùng cho nội dung khác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 502 | `AI_EXPLANATION_INVALID_RESPONSE` | Lời giải thích model không qua được kiểm tra đầu ra. |
| 502 | `AI_OUTPUT_TRUNCATED` | Đầu ra model bị cắt trước khi hoàn tất. |
| 502 | `AI_PROVIDER_INVALID_RESPONSE` | Đầu ra provider không đúng hợp đồng. |
| 502 | `AI_PROVIDER_REJECTED` | Provider từ chối yêu cầu. |
| 503 | `AI_ADVISORY_PERSISTENCE_UNAVAILABLE` | Không thể đọc/lưu kết quả tư vấn. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_BUSY` | Chưa có chỗ chạy model hoặc model chưa sẵn sàng. |
| 503 | `AI_PROVIDER_UNAVAILABLE` | Provider chưa khả dụng. |
| 504 | `AI_PROVIDER_TIMEOUT` | Provider không hoàn tất trong thời hạn. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-explain-activity.svg)

[Mermaid](diagrams/IntegrationRouter-explain-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-explain-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-explain-sequence.mmd)

<a id="api-9"></a>

## 9. POST /internal/ai/assistant/answer

### Overview

Kiểm tra quyền, câu hỏi, lịch sử và tài liệu được chọn; tìm bằng chứng, đọc các đoạn phù hợp và trả lời có nguồn tham khảo. Có thể dùng cache hoặc lời đáp mẫu mà không gọi model.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/assistant/answer` |
| URL Compose Development | `http://localhost:5901/internal/ai/assistant/answer` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/assistant/answer` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  Khi caller là Company: dùng khóa Company context và claim tenant_id khớp body. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/assistant/answer HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Idempotency-Key: ai-request-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "retrieval_query": "Quy trình đăng ký tham dự sự kiện",
  "top_k": 5,
  "source_types": [
    "ASSOCIATION_DOCUMENT"
  ],
  "document_selection_ids": [
    "33333333-3333-4333-8333-333333333333"
  ],
  "association_document_ids": null,
  "no_evidence_message": null,
  "user_message": "Đăng ký tham dự sự kiện như thế nào?",
  "conversation_id": null,
  "external_actor_id": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `retrieval_query` | Câu truy vấn tài liệu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 2048 | `"Quy trình đăng ký tham dự sự kiện"` |
| `top_k` | Số kết quả tối đa | `integer / null` | Có thể bỏ qua; nhận null | ≥ 1; ≤ 100 | `5` |
| `source_types` | Giới hạn loại nguồn khi truy xuất | `array<string> / null` | Có thể bỏ qua; nhận null | Phần tử ≥ 1; Phần tử ≤ 32 | `["ASSOCIATION_DOCUMENT"]` |
| `document_selection_ids` | Các ID tài liệu AI được chọn | `array<string> / null` | Có thể bỏ qua; nhận null | Phần tử ≥ 1; Phần tử ≤ 5 | `["33333333-3333-4333-8333-333333333333"]` |
| `association_document_ids` | Danh sách tài liệu hiệp hội theo hợp đồng | `array<string> / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |
| `no_evidence_message` | Lời đáp khi không tìm được bằng chứng | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≥ 1; Ký tự ≤ 4000 | `null` |
| `user_message` | Câu hỏi của người dùng | `string` | Bắt buộc | Ký tự ≥ 1 | `"Đăng ký tham dự sự kiện như thế nào?"` |
| `conversation_id` | ID cuộc hội thoại | `string (uuid) / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |
| `external_actor_id` | ID người sử dụng do service gọi quản lý | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≥ 1; Ký tự ≤ 128; Pattern `^[A-Za-z0-9._:-]+$` | `null` |

### Response sample

execution_id có thể null với lời đáp mẫu. read_coverage có thể null khi không đọc tài liệu. citations có thể rỗng; no_evidence=true thể hiện chưa có bằng chứng. Khi request có conversation_id, response thêm conversation_id và history_message_count_used.

```json
{
  "execution_id": "11111111-1111-4111-8111-111111111111",
  "duplicate": false,
  "status": "SUCCEEDED",
  "content": "Mở trang sự kiện, chọn sự kiện còn hạn đăng ký và gửi yêu cầu tham dự.",
  "prompt_key": "assistant.grounded",
  "prompt_version": "documents-multi-v1",
  "retrieved_chunk_count": 2,
  "citations": [
    {
      "source_type": "ASSOCIATION_DOCUMENT",
      "external_source_id": "11111111-1111-4111-8111-111111111111",
      "external_document_id": "33333333-3333-4333-8333-333333333333",
      "title": "Hướng dẫn tham dự sự kiện",
      "excerpt": "Người dùng gửi yêu cầu tham dự tại trang chi tiết sự kiện.",
      "score": 0.85,
      "source_version": "1",
      "supports": []
    }
  ],
  "no_evidence": false,
  "read_coverage": {
    "documents_selected": 1,
    "documents_read": 1,
    "chunks_read": 2,
    "chunks_available": 3,
    "read_calls": 1,
    "partial": true
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `execution_id` | ID lần thực thi, có thể null với lời đáp không gọi model | `string (uuid) / null` | Bắt buộc; nhận null | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `duplicate` | Kết quả xử lý lại dữ liệu đã có | `boolean` | Bắt buộc | Xem Validation | `false` |
| `status` | Trạng thái kết quả | `string` | Bắt buộc | PENDING, RUNNING, SUCCEEDED, FAILED, CANCELLED | `"SUCCEEDED"` |
| `content` | Nội dung | `string / null` | Bắt buộc; nhận null | Xem Validation | `"Mở trang sự kiện, chọn sự kiện còn hạn đăng ký và gửi yêu cầu tham dự."` |
| `prompt_key` | Tên hợp đồng prompt | `string` | Bắt buộc | Xem Validation | `"assistant.grounded"` |
| `prompt_version` | Phiên bản prompt | `string` | Bắt buộc | Xem Validation | `"documents-multi-v1"` |
| `retrieved_chunk_count` | Số đoạn tài liệu được sử dụng | `integer` | Bắt buộc | Xem Validation | `2` |
| `citations` | Các nguồn tham khảo | `array<object>` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `citations[].source_type` | Loại nguồn tài liệu | `string` | Bắt buộc | Xem Validation | `"ASSOCIATION_DOCUMENT"` |
| `citations[].external_source_id` | ID nguồn tại service sở hữu | `string` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `citations[].external_document_id` | ID tài liệu tại service sở hữu | `string` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `citations[].title` | Tiêu đề | `string / null` | Bắt buộc; nhận null | Xem Validation | `"Hướng dẫn tham dự sự kiện"` |
| `citations[].excerpt` | Trích đoạn bằng chứng | `string` | Bắt buộc | Xem Validation | `"Người dùng gửi yêu cầu tham dự tại trang chi tiết sự kiện."` |
| `citations[].score` | Điểm phù hợp/tra cứu; không phải xác suất | `number` | Bắt buộc | Xem Validation | `0.85` |
| `citations[].source_version` | Phiên bản nguồn | `string` | Bắt buộc | Xem Validation | `"1"` |
| `citations[].supports` | Các phần câu trả lời được bằng chứng hỗ trợ | `array<string>` | Có thể bỏ qua | Mặc định `[]` | `[]` |
| `no_evidence` | Chưa tìm thấy bằng chứng tài liệu | `boolean` | Bắt buộc | Xem Validation | `false` |
| `read_coverage` | Mức độ đã đọc tài liệu | `object / null` | Bắt buộc; nhận null | Xem Validation | `Xem JSON mẫu` |
| `read_coverage.documents_selected` | Số tài liệu được chọn | `integer` | Bắt buộc | Xem Validation | `1` |
| `read_coverage.documents_read` | Số tài liệu đã đọc | `integer` | Bắt buộc | Xem Validation | `1` |
| `read_coverage.chunks_read` | Số đoạn đã đọc | `integer` | Bắt buộc | Xem Validation | `2` |
| `read_coverage.chunks_available` | Tổng đoạn khả dụng, có thể chưa xác định | `integer / null` | Bắt buộc; nhận null | Xem Validation | `3` |
| `read_coverage.read_calls` | Số lượt đọc | `integer` | Bắt buộc | Xem Validation | `1` |
| `read_coverage.partial` | Chỉ đọc được một phần | `boolean` | Bắt buộc | Xem Validation | `true` |
| `conversation_id` | ID cuộc hội thoại | `string (uuid)` | Có thể bỏ qua | Xem Validation | `Không có trong ví dụ này` |
| `history_message_count_used` | Số tin nhắn lịch sử dùng để hiểu hội thoại | `integer / null` | Có thể bỏ qua; nhận null | Xem Validation | `Không có trong ví dụ này` |

### Validation

Câu hỏi chịu question_max_chars của usage policy (mặc định 2000); vượt trả 422 kèm max_question_chars. document_selection_ids gồm 1–5 UUID tài liệu khác nhau khi gửi. Nếu có conversation_id phải gửi external_actor_id đúng chủ cuộc hội thoại. Lịch sử dùng để hiểu câu hỏi tiếp nối; bằng chứng lấy từ tài liệu đang được phép đọc. Không tự thực hiện nghiệp vụ. top_k chịu giới hạn môi trường. Cùng Idempotency-Key chỉ dùng lại cho cùng nội dung.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_ASSISTANT_INVALID_INPUT` | Câu hỏi, lựa chọn tài liệu hoặc dữ liệu truy xuất không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 403 | `AI_ENTITLEMENT_DENIED` | Hiệp hội chưa có quyền sử dụng AI còn hiệu lực. |
| 404 | `AI_CONTEXT_NOT_FOUND` | Chưa tìm thấy tài liệu hoặc bằng chứng phù hợp. |
| 404 | `AI_CONVERSATION_NOT_FOUND` | Không tìm thấy cuộc hội thoại thuộc tenant, caller và actor này. |
| 409 | `AI_CONVERSATION_CONFLICT` | Cuộc hội thoại đang bị thay đổi đồng thời. |
| 409 | `AI_CONVERSATION_EXPIRED` | Cuộc hội thoại đã hết hạn. |
| 409 | `AI_CONVERSATION_INACTIVE` | Cuộc hội thoại đã bị ngừng. |
| 409 | `AI_CONVERSATION_MESSAGE_LIMIT_REACHED` | Cuộc hội thoại đã đủ số tin nhắn cho phép. |
| 409 | `AI_IDEMPOTENCY_CONFLICT` | Khóa idempotency đã gắn với nội dung khác. |
| 413 | `AI_CONVERSATION_MESSAGE_TOO_LARGE` | Tin nhắn vượt giới hạn. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 422 | `AI_QUESTION_TOO_LONG` | Câu hỏi vượt chính sách hiện tại; response bổ sung max_question_chars. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 502 | `AI_ASSISTANT_INVALID_RESPONSE` | Lời đáp model không qua được kiểm tra định dạng/bằng chứng. |
| 502 | `AI_OUTPUT_TRUNCATED` | Đầu ra model bị cắt trước khi hoàn tất. |
| 502 | `AI_PROVIDER_INVALID_RESPONSE` | Đầu ra provider không đúng hợp đồng. |
| 502 | `AI_PROVIDER_REJECTED` | Provider từ chối yêu cầu. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_BUSY` | Chưa có chỗ chạy model hoặc model chưa sẵn sàng. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |
| 503 | `AI_PROVIDER_UNAVAILABLE` | Provider chưa khả dụng. |
| 504 | `AI_PROVIDER_TIMEOUT` | Provider không hoàn tất trong thời hạn. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-answer-activity.svg)

[Mermaid](diagrams/IntegrationRouter-answer-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-answer-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-answer-sequence.mmd)

<a id="api-10"></a>

## 10. POST /internal/ai/assistant/answer/stream

### Overview

Kiểm tra quyền, câu hỏi, lịch sử và tài liệu được chọn; tìm bằng chứng, đọc các đoạn phù hợp và trả lời có nguồn tham khảo. Có thể dùng cache hoặc lời đáp mẫu mà không gọi model.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/assistant/answer/stream` |
| URL Compose Development | `http://localhost:5901/internal/ai/assistant/answer/stream` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/assistant/answer/stream` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  Khi caller là Company: dùng khóa Company context và claim tenant_id khớp body. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | text/event-stream (SSE) |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/assistant/answer/stream HTTP/1.1
Host: localhost:5901
Accept: text/event-stream
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Idempotency-Key: ai-request-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "retrieval_query": "Quy trình đăng ký tham dự sự kiện",
  "top_k": 5,
  "source_types": [
    "ASSOCIATION_DOCUMENT"
  ],
  "document_selection_ids": [
    "33333333-3333-4333-8333-333333333333"
  ],
  "association_document_ids": null,
  "no_evidence_message": null,
  "user_message": "Đăng ký tham dự sự kiện như thế nào?",
  "conversation_id": null,
  "external_actor_id": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `retrieval_query` | Câu truy vấn tài liệu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 2048 | `"Quy trình đăng ký tham dự sự kiện"` |
| `top_k` | Số kết quả tối đa | `integer / null` | Có thể bỏ qua; nhận null | ≥ 1; ≤ 100 | `5` |
| `source_types` | Giới hạn loại nguồn khi truy xuất | `array<string> / null` | Có thể bỏ qua; nhận null | Phần tử ≥ 1; Phần tử ≤ 32 | `["ASSOCIATION_DOCUMENT"]` |
| `document_selection_ids` | Các ID tài liệu AI được chọn | `array<string> / null` | Có thể bỏ qua; nhận null | Phần tử ≥ 1; Phần tử ≤ 5 | `["33333333-3333-4333-8333-333333333333"]` |
| `association_document_ids` | Danh sách tài liệu hiệp hội theo hợp đồng | `array<string> / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |
| `no_evidence_message` | Lời đáp khi không tìm được bằng chứng | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≥ 1; Ký tự ≤ 4000 | `null` |
| `user_message` | Câu hỏi của người dùng | `string` | Bắt buộc | Ký tự ≥ 1 | `"Đăng ký tham dự sự kiện như thế nào?"` |
| `conversation_id` | ID cuộc hội thoại | `string (uuid) / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |
| `external_actor_id` | ID người sử dụng do service gọi quản lý | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≥ 1; Ký tự ≤ 128; Pattern `^[A-Za-z0-9._:-]+$` | `null` |

### Response sample

execution_id có thể null với lời đáp mẫu. read_coverage có thể null khi không đọc tài liệu. citations có thể rỗng; no_evidence=true thể hiện chưa có bằng chứng. Khi request có conversation_id, response thêm conversation_id và history_message_count_used.

Luồng có thể gồm `progress` rồi `delta`, kết thúc bằng đúng một `done` hoặc `error`. `delta.text` là lời đáp đã qua kiểm tra; `done.content` là lời đáp cuối cùng và thay thế văn bản ghép từ delta.

```text
event: progress
data: {"stage":"READING","completed":1,"total":1}

event: delta
data: {"text":"Mở trang sự kiện, chọn sự kiện còn hạn đăng ký và gửi yêu cầu tham dự."}

event: done
data: {"execution_id": "11111111-1111-4111-8111-111111111111", "duplicate": false, "status": "SUCCEEDED", "content": "Mở trang sự kiện, chọn sự kiện còn hạn đăng ký và gửi yêu cầu tham dự.", "prompt_key": "assistant.grounded", "prompt_version": "documents-multi-v1", "retrieved_chunk_count": 2, "citations": [{"source_type": "ASSOCIATION_DOCUMENT", "external_source_id": "11111111-1111-4111-8111-111111111111", "external_document_id": "33333333-3333-4333-8333-333333333333", "title": "Hướng dẫn tham dự sự kiện", "excerpt": "Người dùng gửi yêu cầu tham dự tại trang chi tiết sự kiện.", "score": 0.85, "source_version": "1", "supports": []}], "no_evidence": false, "read_coverage": {"documents_selected": 1, "documents_read": 1, "chunks_read": 2, "chunks_available": 3, "read_calls": 1, "partial": true}}

```

Body của sự kiện `done` dùng cùng hợp đồng JSON với `/assistant/answer`:

```json
{
  "execution_id": "11111111-1111-4111-8111-111111111111",
  "duplicate": false,
  "status": "SUCCEEDED",
  "content": "Mở trang sự kiện, chọn sự kiện còn hạn đăng ký và gửi yêu cầu tham dự.",
  "prompt_key": "assistant.grounded",
  "prompt_version": "documents-multi-v1",
  "retrieved_chunk_count": 2,
  "citations": [
    {
      "source_type": "ASSOCIATION_DOCUMENT",
      "external_source_id": "11111111-1111-4111-8111-111111111111",
      "external_document_id": "33333333-3333-4333-8333-333333333333",
      "title": "Hướng dẫn tham dự sự kiện",
      "excerpt": "Người dùng gửi yêu cầu tham dự tại trang chi tiết sự kiện.",
      "score": 0.85,
      "source_version": "1",
      "supports": []
    }
  ],
  "no_evidence": false,
  "read_coverage": {
    "documents_selected": 1,
    "documents_read": 1,
    "chunks_read": 2,
    "chunks_available": 3,
    "read_calls": 1,
    "partial": true
  }
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `execution_id` | ID lần thực thi, có thể null với lời đáp không gọi model | `string (uuid) / null` | Bắt buộc; nhận null | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `duplicate` | Kết quả xử lý lại dữ liệu đã có | `boolean` | Bắt buộc | Xem Validation | `false` |
| `status` | Trạng thái kết quả | `string` | Bắt buộc | PENDING, RUNNING, SUCCEEDED, FAILED, CANCELLED | `"SUCCEEDED"` |
| `content` | Nội dung | `string / null` | Bắt buộc; nhận null | Xem Validation | `"Mở trang sự kiện, chọn sự kiện còn hạn đăng ký và gửi yêu cầu tham dự."` |
| `prompt_key` | Tên hợp đồng prompt | `string` | Bắt buộc | Xem Validation | `"assistant.grounded"` |
| `prompt_version` | Phiên bản prompt | `string` | Bắt buộc | Xem Validation | `"documents-multi-v1"` |
| `retrieved_chunk_count` | Số đoạn tài liệu được sử dụng | `integer` | Bắt buộc | Xem Validation | `2` |
| `citations` | Các nguồn tham khảo | `array<object>` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `citations[].source_type` | Loại nguồn tài liệu | `string` | Bắt buộc | Xem Validation | `"ASSOCIATION_DOCUMENT"` |
| `citations[].external_source_id` | ID nguồn tại service sở hữu | `string` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `citations[].external_document_id` | ID tài liệu tại service sở hữu | `string` | Bắt buộc | Xem Validation | `"33333333-3333-4333-8333-333333333333"` |
| `citations[].title` | Tiêu đề | `string / null` | Bắt buộc; nhận null | Xem Validation | `"Hướng dẫn tham dự sự kiện"` |
| `citations[].excerpt` | Trích đoạn bằng chứng | `string` | Bắt buộc | Xem Validation | `"Người dùng gửi yêu cầu tham dự tại trang chi tiết sự kiện."` |
| `citations[].score` | Điểm phù hợp/tra cứu; không phải xác suất | `number` | Bắt buộc | Xem Validation | `0.85` |
| `citations[].source_version` | Phiên bản nguồn | `string` | Bắt buộc | Xem Validation | `"1"` |
| `citations[].supports` | Các phần câu trả lời được bằng chứng hỗ trợ | `array<string>` | Có thể bỏ qua | Mặc định `[]` | `[]` |
| `no_evidence` | Chưa tìm thấy bằng chứng tài liệu | `boolean` | Bắt buộc | Xem Validation | `false` |
| `read_coverage` | Mức độ đã đọc tài liệu | `object / null` | Bắt buộc; nhận null | Xem Validation | `Xem JSON mẫu` |
| `read_coverage.documents_selected` | Số tài liệu được chọn | `integer` | Bắt buộc | Xem Validation | `1` |
| `read_coverage.documents_read` | Số tài liệu đã đọc | `integer` | Bắt buộc | Xem Validation | `1` |
| `read_coverage.chunks_read` | Số đoạn đã đọc | `integer` | Bắt buộc | Xem Validation | `2` |
| `read_coverage.chunks_available` | Tổng đoạn khả dụng, có thể chưa xác định | `integer / null` | Bắt buộc; nhận null | Xem Validation | `3` |
| `read_coverage.read_calls` | Số lượt đọc | `integer` | Bắt buộc | Xem Validation | `1` |
| `read_coverage.partial` | Chỉ đọc được một phần | `boolean` | Bắt buộc | Xem Validation | `true` |
| `conversation_id` | ID cuộc hội thoại | `string (uuid)` | Có thể bỏ qua | Xem Validation | `Không có trong ví dụ này` |
| `history_message_count_used` | Số tin nhắn lịch sử dùng để hiểu hội thoại | `integer / null` | Có thể bỏ qua; nhận null | Xem Validation | `Không có trong ví dụ này` |

### Validation

Câu hỏi chịu question_max_chars của usage policy (mặc định 2000); vượt trả 422 kèm max_question_chars. document_selection_ids gồm 1–5 UUID tài liệu khác nhau khi gửi. Nếu có conversation_id phải gửi external_actor_id đúng chủ cuộc hội thoại. Lịch sử dùng để hiểu câu hỏi tiếp nối; bằng chứng lấy từ tài liệu đang được phép đọc. Không tự thực hiện nghiệp vụ. top_k chịu giới hạn môi trường. Cùng Idempotency-Key chỉ dùng lại cho cùng nội dung.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_ASSISTANT_INVALID_INPUT` | Câu hỏi, lựa chọn tài liệu hoặc dữ liệu truy xuất không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 403 | `AI_ENTITLEMENT_DENIED` | Hiệp hội chưa có quyền sử dụng AI còn hiệu lực. |
| 404 | `AI_CONTEXT_NOT_FOUND` | Chưa tìm thấy tài liệu hoặc bằng chứng phù hợp. |
| 404 | `AI_CONVERSATION_NOT_FOUND` | Không tìm thấy cuộc hội thoại thuộc tenant, caller và actor này. |
| 409 | `AI_CONVERSATION_CONFLICT` | Cuộc hội thoại đang bị thay đổi đồng thời. |
| 409 | `AI_CONVERSATION_EXPIRED` | Cuộc hội thoại đã hết hạn. |
| 409 | `AI_CONVERSATION_INACTIVE` | Cuộc hội thoại đã bị ngừng. |
| 409 | `AI_CONVERSATION_MESSAGE_LIMIT_REACHED` | Cuộc hội thoại đã đủ số tin nhắn cho phép. |
| 409 | `AI_IDEMPOTENCY_CONFLICT` | Khóa idempotency đã gắn với nội dung khác. |
| 413 | `AI_CONVERSATION_MESSAGE_TOO_LARGE` | Tin nhắn vượt giới hạn. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 422 | `AI_QUESTION_TOO_LONG` | Câu hỏi vượt chính sách hiện tại; response bổ sung max_question_chars. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 502 | `AI_ASSISTANT_INVALID_RESPONSE` | Lời đáp model không qua được kiểm tra định dạng/bằng chứng. |
| 502 | `AI_OUTPUT_TRUNCATED` | Đầu ra model bị cắt trước khi hoàn tất. |
| 502 | `AI_PROVIDER_INVALID_RESPONSE` | Đầu ra provider không đúng hợp đồng. |
| 502 | `AI_PROVIDER_REJECTED` | Provider từ chối yêu cầu. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_BUSY` | Chưa có chỗ chạy model hoặc model chưa sẵn sàng. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |
| 503 | `AI_PROVIDER_UNAVAILABLE` | Provider chưa khả dụng. |
| 504 | `AI_PROVIDER_TIMEOUT` | Provider không hoàn tất trong thời hạn. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

Lỗi trước sự kiện đầu tiên trả status/body HTTP bình thường. Sau khi streaming bắt đầu, HTTP vẫn là 200; đọc `event: error` với `code` và có thể `max_question_chars`. Khi caller ngắt kết nối, công việc chưa xong bị hủy.

```text
event: error
data: {"code":"AI_PROVIDER_TIMEOUT"}

```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-answer-stream-activity.svg)

[Mermaid](diagrams/IntegrationRouter-answer-stream-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-answer-stream-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-answer-stream-sequence.mmd)

<a id="api-11"></a>

## 11. POST /internal/ai/conversations

### Overview

Tạo cuộc hội thoại thuộc tenant, service gọi và actor cụ thể. AI kiểm tra quyền sử dụng và thời hạn trước khi lưu.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/conversations` |
| URL Compose Development | `http://localhost:5901/internal/ai/conversations` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/conversations` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  Khi caller là Company: dùng khóa Company context và claim tenant_id khớp body. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/conversations HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "external_actor_id": "22222222-2222-4222-8222-222222222222",
  "expires_at": null
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `external_actor_id` | ID người sử dụng do service gọi quản lý | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128; Pattern `^[A-Za-z0-9._:-]+$` | `"22222222-2222-4222-8222-222222222222"` |
| `expires_at` | Thời điểm hết hạn | `string (date-time) / null` | Có thể bỏ qua; nhận null | Xem Validation | `null` |

### Response sample

```json
{
  "conversation_id": "11111111-1111-4111-8111-111111111111",
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "external_actor_id": "22222222-2222-4222-8222-222222222222",
  "created_at": "2026-11-22T02:00:00Z",
  "expires_at": "2026-12-22T02:00:00Z",
  "is_active": true
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversation_id` | ID cuộc hội thoại | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `external_actor_id` | ID người sử dụng do service gọi quản lý | `string (uuid)` | Bắt buộc | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `created_at` | Thời điểm tạo | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |
| `expires_at` | Thời điểm hết hạn | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-12-22T02:00:00Z"` |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `true` |

### Validation

expires_at nếu gửi phải có múi giờ, nằm sau hiện tại và không vượt TTL tối đa cấu hình. Bỏ qua để server dùng thời hạn mặc định. Mỗi lần gọi tạo một cuộc hội thoại mới.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_CONVERSATION_INVALID_INPUT` | Actor, thời hạn hoặc thông tin cuộc hội thoại không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 403 | `AI_ENTITLEMENT_DENIED` | Hiệp hội chưa có quyền sử dụng AI còn hiệu lực. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-create-conversation-activity.svg)

[Mermaid](diagrams/IntegrationRouter-create-conversation-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-create-conversation-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-create-conversation-sequence.mmd)

<a id="api-12"></a>

## 12. POST /internal/ai/conversations/{conversation_id}/deactivate

### Overview

Xóa cuộc hội thoại thuộc tenant, caller và actor cùng tin nhắn của nó. Cuộc hội thoại không còn (đã xóa vì 15 phút không có tin nhắn mới) vẫn trả 200, để thao tác "Cuộc trò chuyện mới" không bị kẹt; cuộc của người khác không bị xóa và cũng trả 200 nên không lộ là có tồn tại.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/conversations/{conversation_id}/deactivate` |
| URL Compose Development | `http://localhost:5901/internal/ai/conversations/{conversation_id}/deactivate` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/conversations/{conversation_id}/deactivate` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Machine JWT được AI tin cậy; caller nằm trong allowlist.  Khi caller là Company: dùng khóa Company context và claim tenant_id khớp body. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/conversations/11111111-1111-4111-8111-111111111111/deactivate HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "external_actor_id": "22222222-2222-4222-8222-222222222222"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `external_actor_id` | ID người sử dụng do service gọi quản lý | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128; Pattern `^[A-Za-z0-9._:-]+$` | `"22222222-2222-4222-8222-222222222222"` |
| Tham số | Nơi gửi | Kiểu | Bắt buộc | Ràng buộc |
| --- | --- | --- | --- | --- |
| `conversation_id` | path | `string (uuid)` | Có | UUID hợp lệ nếu kiểu UUID |

### Response sample

```json
{
  "conversation_id": "11111111-1111-4111-8111-111111111111",
  "is_active": false
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `conversation_id` | ID cuộc hội thoại | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `is_active` | Đang có hiệu lực | `boolean` | Bắt buộc | Xem Validation | `false` |

### Validation

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-deactivate-conversation-activity.svg)

[Mermaid](diagrams/IntegrationRouter-deactivate-conversation-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-deactivate-conversation-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-deactivate-conversation-sequence.mmd)

<a id="api-13"></a>

## 13. POST /internal/ai/engagement/analyze

### Overview

Insights gửi snapshot tương tác của hội viên; AI tạo nhận xét và hành động hỗ trợ bằng tiếng Việt. Cùng nội dung/ngữ cảnh có thể được trả từ cache.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/engagement/analyze` |
| URL Compose Development | `http://localhost:5901/internal/ai/engagement/analyze` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/engagement/analyze` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Chỉ insights-audit-service với khóa Insights engagement, scope ai.engagement.analyze và claim tenant khớp body. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/engagement/analyze HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Idempotency-Key: ai-request-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "retrieval_query": "Quy trình đăng ký tham dự sự kiện",
  "top_k": 5,
  "source_types": null,
  "external_source_ids": null,
  "subject_type": "MEMBER",
  "external_subject_id": "22222222-2222-4222-8222-222222222222",
  "subject_version": "1",
  "interaction_summary": "{\"activity_level\": \"MEDIUM\", \"events_attended\": 2, \"financial_read\": false}"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `retrieval_query` | Câu truy vấn tài liệu; MEMBERSHIP_ASSESSMENT không dùng, các loại khác bắt buộc | `string / null` | Có thể bỏ qua; nhận null | Ký tự ≥ 1; Ký tự ≤ 2048 | `"Quy trình đăng ký tham dự sự kiện"` |
| `top_k` | Số kết quả tối đa | `integer / null` | Có thể bỏ qua; nhận null | ≥ 1; ≤ 100 | `5` |
| `source_types` | Giới hạn loại nguồn khi truy xuất | `array<string> / null` | Có thể bỏ qua; nhận null | Phần tử ≥ 1; Phần tử ≤ 32 | `null` |
| `external_source_ids` | Các nguồn được phép truy xuất | `array<string> / null` | Có thể bỏ qua; nhận null | Phần tử ≥ 1; Phần tử ≤ 32 | `null` |
| `subject_type` | Loại đối tượng cần xử lý | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 64; Pattern `^[A-Za-z0-9._:-]+$` | `"MEMBER"` |
| `external_subject_id` | ID đối tượng tại service sở hữu | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"22222222-2222-4222-8222-222222222222"` |
| `subject_version` | Phiên bản đối tượng | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 128 | `"1"` |
| `interaction_summary` | Snapshot tương tác dưới dạng văn bản; MEMBERSHIP_ASSESSMENT yêu cầu chuỗi JSON | `string` | Bắt buộc | Ký tự ≥ 1; Ký tự ≤ 24000 | `"{\"activity_level\": \"MEDIUM\", \"events_attended\": 2, \"financial_read\": false}"` |

### Response sample

Với MEMBERSHIP_ASSESSMENT, AI chỉ viết lại các ý trong care của interaction_summary (bắt buộc có), không tra cứu hồ sơ hay tài liệu nên bỏ qua bốn trường truy xuất và retrieved_chunk_count=0. engagement_level=UNKNOWN; assessment chứa observations (mỗi câu ứng với một ý trong care.insights) và suggested_actions (mỗi câu ứng với một mục trong care.focus), tối đa 3 câu mỗi loại; prompt_key=engagement.analysis, prompt_version=support-v3. Phân tích thông thường trả assessment=null.

```json
{
  "analysis_id": "11111111-1111-4111-8111-111111111111",
  "execution_id": "11111111-1111-4111-8111-111111111111",
  "engagement_level": "MEDIUM",
  "rationale_text": "Nên trao đổi nhu cầu kết nối để giới thiệu hoạt động phù hợp.",
  "rationale_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "context_fingerprint": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "retrieved_chunk_count": 2,
  "duplicate": false,
  "assessment": null,
  "subject_type": "MEMBER",
  "external_subject_id": "22222222-2222-4222-8222-222222222222",
  "subject_version": "1",
  "prompt_key": "engagement.analysis",
  "prompt_version": "v4"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `analysis_id` | ID kết quả phân tích | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `execution_id` | ID lần thực thi, có thể null với lời đáp không gọi model | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `engagement_level` | Mức hoạt động; assessment dùng UNKNOWN | `string` | Bắt buộc | Xem Validation | `"MEDIUM"` |
| `rationale_text` | Nhận xét hoặc hành động hỗ trợ | `string` | Bắt buộc | Xem Validation | `"Nên trao đổi nhu cầu kết nối để giới thiệu hoạt động phù hợp."` |
| `rationale_sha256` | Checksum nhận xét theo hợp đồng API | `string` | Bắt buộc | Xem Validation | `"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"` |
| `context_fingerprint` | Dấu nhận diện tập bằng chứng theo hợp đồng API | `string` | Bắt buộc | Xem Validation | `"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"` |
| `retrieved_chunk_count` | Số đoạn tài liệu được sử dụng | `integer` | Bắt buộc | Xem Validation | `2` |
| `duplicate` | Kết quả xử lý lại dữ liệu đã có | `boolean` | Bắt buộc | Xem Validation | `false` |
| `assessment` | Quan sát và gợi ý hỗ trợ nếu dùng assessment | `object / null` | Bắt buộc; nhận null | Xem Validation | `null` |
| `subject_type` | Loại đối tượng cần xử lý | `string` | Bắt buộc | Xem Validation | `"MEMBER"` |
| `external_subject_id` | ID đối tượng tại service sở hữu | `string (uuid)` | Bắt buộc | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `subject_version` | Phiên bản đối tượng | `string` | Bắt buộc | Xem Validation | `"1"` |
| `prompt_key` | Tên hợp đồng prompt | `string` | Bắt buộc | Xem Validation | `"engagement.analysis"` |
| `prompt_version` | Phiên bản prompt | `string` | Bắt buộc | Xem Validation | `"v4"` |

Ví dụ request cho MEMBERSHIP_ASSESSMENT (interaction_summary là chuỗi JSON):

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "subject_type": "MEMBERSHIP_ASSESSMENT",
  "external_subject_id": "22222222-2222-4222-8222-222222222222",
  "subject_version": "1",
  "interaction_summary": "{\"activities\": [{\"code\": \"EVENTS_ATTENDED\", \"available\": true, \"count\": 2}, {\"code\": \"COMMUNITY_PARTICIPATIONS\", \"available\": true, \"count\": 1}, {\"code\": \"B2B_POSTS_PUBLISHED\", \"available\": true, \"count\": 0}, {\"code\": \"B2B_CONNECTIONS_MADE\", \"available\": true, \"count\": 0}], \"financial_read\": false}"
}
```

### Validation

Idempotency-Key bắt buộc. interaction_summary mặc định xử lý ≤12000 ký tự; phải chứa dữ kiện đã tính ở Insights. Với subject_type=MEMBERSHIP_ASSESSMENT, gửi chuỗi JSON có đúng bốn nhóm activities: EVENTS_ATTENDED, COMMUNITY_PARTICIPATIONS, B2B_POSTS_PUBLISHED, B2B_CONNECTIONS_MADE; mỗi nhóm có code/available/count, count 0–1000000. financial_read là boolean; nếu false thì overdue_invoices/oldest_due_at phải bỏ qua hoặc null. model_classification nếu có gồm result/reasons/evaluated_at, tối đa 3 lý do. Mức phân loại học máy do classify tạo, không do chat model quyết định. Hạn mức tháng tính lượt phân tích thành công qua provider; cache không tạo thêm lượt provider.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_CONTEXT_INVALID_INPUT` | Nguồn, truy vấn hoặc yêu cầu tài liệu không được hỗ trợ. |
| 400 | `AI_ENGAGEMENT_INVALID_INPUT` | Snapshot, bộ đếm, CSV hoặc tham số huấn luyện không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 403 | `AI_ENTITLEMENT_DENIED` | Hiệp hội chưa có quyền sử dụng AI còn hiệu lực. |
| 404 | `AI_CONTEXT_NOT_FOUND` | Chưa tìm thấy tài liệu hoặc bằng chứng phù hợp (không xảy ra với MEMBERSHIP_ASSESSMENT). |
| 409 | `AI_ENGAGEMENT_IDEMPOTENCY_CONFLICT` | Khóa phân tích được dùng cho nội dung hoặc ngữ cảnh khác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 429 | `AI_ANALYSIS_LIMIT_REACHED` | Đã dùng hết lượt phân tích thành công trong tháng. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 502 | `AI_ENGAGEMENT_INVALID_RESPONSE` | Nhận xét model không đúng schema hoặc có dữ kiện không được hỗ trợ. |
| 502 | `AI_OUTPUT_TRUNCATED` | Đầu ra model bị cắt trước khi hoàn tất. |
| 502 | `AI_PROVIDER_INVALID_RESPONSE` | Đầu ra provider không đúng hợp đồng. |
| 502 | `AI_PROVIDER_REJECTED` | Provider từ chối yêu cầu. |
| 503 | `AI_ADVISORY_PERSISTENCE_UNAVAILABLE` | Không thể đọc/lưu kết quả tư vấn. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_BUSY` | Chưa có chỗ chạy model hoặc model chưa sẵn sàng. |
| 503 | `AI_PROVIDER_UNAVAILABLE` | Provider chưa khả dụng. |
| 504 | `AI_PROVIDER_TIMEOUT` | Provider không hoàn tất trong thời hạn. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-analyze-activity.svg)

[Mermaid](diagrams/IntegrationRouter-analyze-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-analyze-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-analyze-sequence.mmd)

<a id="api-14"></a>

## 14. POST /internal/ai/engagement/classify

### Overview

Dùng model Logistic Regression đang hoạt động để phân loại nguy cơ không gia hạn từ bộ đếm hoạt động. Không gọi provider, không trừ hạn mức phân tích và không lưu output của lần phân loại.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/engagement/classify` |
| URL Compose Development | `http://localhost:5901/internal/ai/engagement/classify` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/engagement/classify` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Chỉ insights-audit-service với khóa Insights engagement, scope ai.engagement.classify và claim tenant khớp body. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/engagement/classify HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "members": [
    {
      "subject_id": "22222222-2222-4222-8222-222222222222",
      "events_attended": 0,
      "community_participations": 1,
      "b2b_posts_published": 0,
      "b2b_connections_made": 0,
      "previous_total": 10,
      "days_to_term_end": 15
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `members` | Danh sách hội viên | `array<object>` | Bắt buộc | Phần tử ≥ 1; Phần tử ≤ 500 | `Xem JSON mẫu` |
| `members[].subject_id` | ID hội viên cần phân loại | `string (uuid)` | Bắt buộc | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `members[].events_attended` | Lượt tham dự sự kiện trong 30 ngày; null khi không áp dụng | `integer / null` | Có thể bỏ qua; nhận null | ≥ 0; ≤ 1000000 | `0` |
| `members[].community_participations` | Lượt khảo sát/bình chọn trong 30 ngày; null khi không áp dụng | `integer / null` | Có thể bỏ qua; nhận null | ≥ 0; ≤ 1000000 | `1` |
| `members[].b2b_posts_published` | Bài B2B xuất bản trong 30 ngày; null khi không áp dụng | `integer / null` | Có thể bỏ qua; nhận null | ≥ 0; ≤ 1000000 | `0` |
| `members[].b2b_connections_made` | Kết nối mới trong 30 ngày; null khi không áp dụng | `integer / null` | Có thể bỏ qua; nhận null | ≥ 0; ≤ 1000000 | `0` |
| `members[].previous_total` | Tổng hoạt động 30 ngày trước | `integer` | Bắt buộc | ≥ 0; ≤ 4000000 | `10` |
| `members[].days_to_term_end` | Số ngày đến hết hạn hội viên; null khi chưa biết | `integer / null` | Có thể bỏ qua; nhận null | ≥ 0; ≤ 3650 | `15` |

### Response sample

```json
{
  "model": {
    "model_version": "member-renewal-example-v1",
    "threshold": 0.5,
    "synthetic": true,
    "trained_at": "2026-11-22T02:00:00Z",
    "training_rows": 1600,
    "test_metrics": {
      "auc": 0.8,
      "f1": 0.7,
      "precision": 0.75,
      "recall": 0.66
    }
  },
  "members": [
    {
      "subject_id": "22222222-2222-4222-8222-222222222222",
      "classification": "NEEDS_ATTENTION",
      "probability": 0.71,
      "reasons": [
        {
          "feature": "months_to_term_end",
          "effect": "RAISES",
          "weight": 0.34
        }
      ]
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `model` | Thông tin model đã áp dụng | `object` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `model.model_version` | Phiên bản model | `string` | Bắt buộc | Xem Validation | `"member-renewal-example-v1"` |
| `model.threshold` | Ngưỡng cảnh báo | `number` | Bắt buộc | Xem Validation | `0.5` |
| `model.synthetic` | Huấn luyện bằng dữ liệu mô phỏng | `boolean` | Bắt buộc | Xem Validation | `true` |
| `model.trained_at` | Thời gian huấn luyện | `string (date-time)` | Bắt buộc | Xem Validation | `"2026-11-22T02:00:00Z"` |
| `model.training_rows` | Số dòng huấn luyện | `integer` | Bắt buộc | Xem Validation | `1600` |
| `model.test_metrics` | Chỉ số đánh giá model | `object` | Bắt buộc | Xem Validation | `{"auc": 0.8, "f1": 0.7, "precision": 0.75, "recall": 0.66}` |
| `members` | Danh sách hội viên | `array<object>` | Bắt buộc | Xem Validation | `Xem JSON mẫu` |
| `members[].subject_id` | ID hội viên cần phân loại | `string (uuid)` | Bắt buộc | Xem Validation | `"22222222-2222-4222-8222-222222222222"` |
| `members[].classification` | Nhóm phân loại | `string` | Bắt buộc | NEEDS_ATTENTION, NORMAL, INSUFFICIENT_DATA | `"NEEDS_ATTENTION"` |
| `members[].probability` | Xác suất không gia hạn do model huấn luyện ước tính | `number / null` | Bắt buộc; nhận null | Xem Validation | `0.71` |
| `members[].reasons` | Các yếu tố đóng góp cho phân loại | `array<object>` | Bắt buộc | Xem Validation | `[{"feature": "months_to_term_end", "effect": "RAISES", "weight": 0.34}]` |
| `members[].reasons[].feature` | Tên đặc trưng | `string` | Bắt buộc | Xem Validation | `"months_to_term_end"` |
| `members[].reasons[].effect` | Tăng hoặc giảm khả năng cần quan tâm | `string` | Bắt buộc | RAISES, LOWERS | `"RAISES"` |
| `members[].reasons[].weight` | Mức đóng góp của đặc trưng | `number` | Bắt buộc | Xem Validation | `0.34` |

### Validation

1–500 hội viên mỗi request. null biểu thị hoạt động không áp dụng, khác với 0 lượt. Nếu mọi nhóm hoạt động đều null, trả INSUFFICIENT_DATA với probability=null và reasons=[]. Ngưỡng gắn cờ lấy từ file model, request không gửi ngưỡng. Có tối đa 3 lý do; xác suất là ước tính của model, không khẳng định ý định của doanh nghiệp.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_ENGAGEMENT_INVALID_INPUT` | Snapshot, bộ đếm, CSV hoặc tham số huấn luyện không hợp lệ. |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_ENGAGEMENT_MODEL_UNAVAILABLE` | Chưa có model phân loại đang hoạt động với artifact hợp lệ. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-classify-activity.svg)

[Mermaid](diagrams/IntegrationRouter-classify-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-classify-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-classify-sequence.mmd)

<a id="api-15"></a>

## 15. POST /internal/ai/assistant/limits

### Overview

Service sở hữu đọc giới hạn câu hỏi và giới hạn trang tài liệu hiện tại trước khi hiển thị cho người dùng.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/internal/ai/assistant/limits` |
| URL Compose Development | `http://localhost:5901/internal/ai/assistant/limits` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/internal/ai/assistant/limits` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Chỉ company-membership-service; JWT có tenant_id và khóa Company context. |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | application/json |

Header bắt buộc: `Authorization: Bearer SERVICE_JWT`, `X-Correlation-Id`. Header correlation và idempotency chỉ chứa chữ/số hoặc `._:-`, dài 1–128 ký tự, không gửi lặp. `Idempotency-Key` bắt buộc với engagement/analyze; các API có hỗ trợ xử lý lại nên giữ nguyên key cho cùng yêu cầu.

Giới hạn body HTTP mặc định 262144 byte (256 KiB). `Content-Type: application/json` vẫn bắt buộc ở thao tác không có body. ID correlation/idempotency nằm ở header, không thêm vào DTO.

Response thành công echo `X-Correlation-Id`; mọi response /internal/ai có `Cache-Control: no-store`.

### Request sample

```http
POST /internal/ai/assistant/limits HTTP/1.1
Host: localhost:5901
Accept: application/json
Authorization: Bearer SERVICE_JWT
X-Correlation-Id: ai-example-001
Content-Type: application/json
```

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenant_id` | ID hiệp hội; đối chiếu tenant đã xác thực | `string (uuid)` | Bắt buộc | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |

### Response sample

```json
{
  "max_question_chars": 2000,
  "max_document_pages": 25,
  "document_chars_per_page": 3000
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `max_question_chars` | Số ký tự tối đa câu hỏi theo chính sách hiện tại | `integer` | Bắt buộc | Xem Validation | `2000` |
| `max_document_pages` | Số trang tối đa của một tài liệu hiệp hội | `integer` | Bắt buộc | Xem Validation | `25` |
| `document_chars_per_page` | Số ký tự tính là một trang | `integer` | Bắt buộc | Xem Validation | `3000` |

### Validation

Gửi body tenant_id để middleware đối chiếu với tenant_id đã ký trong JWT Company, dù thao tác nghiệp vụ chỉ đọc policy. Gửi Content-Type application/json. Giá trị có thể thay đổi khi quản trị viên cập nhật usage policy.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | `AI_INVALID_HEADERS` | Header thiếu, bị lặp hoặc sai định dạng. |
| 401 | `AI_AUTH_INVALID_TOKEN` | Token sai chữ ký, issuer, audience, thời hạn hoặc loại token. |
| 401 | `AI_AUTH_REQUIRED` | Thiếu Bearer token service. |
| 403 | `AI_AUTH_CALLER_FORBIDDEN` | Service, khóa ký, scope hoặc tenant không được phép thực hiện thao tác. |
| 413 | `AI_REQUEST_TOO_LARGE` | Body HTTP vượt giới hạn byte của endpoint. |
| 415 | `AI_JSON_REQUIRED` | Phải gửi Content-Type application/json, kể cả thao tác không có body. |
| 422 | `AI_INVALID_REQUEST` | Body, path hoặc query không đúng schema; trường lạ trong DTO bị từ chối. |
| 500 | `INTERNAL_ERROR` | Lỗi ngoài các nhánh đã ánh xạ; không trả chi tiết nội bộ. |
| 503 | `AI_AUTH_CONFIGURATION_INVALID` | Chưa cấu hình đúng các khóa tin cậy. |
| 503 | `AI_PERSISTENCE_UNAVAILABLE` | Chưa thể truy cập dữ liệu AI. |

Ví dụ body lỗi HTTP 401:

```json
{
  "code": "AI_AUTH_REQUIRED",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/IntegrationRouter-assistant-limits-activity.svg)

[Mermaid](diagrams/IntegrationRouter-assistant-limits-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/IntegrationRouter-assistant-limits-sequence.svg)

[Mermaid](diagrams/IntegrationRouter-assistant-limits-sequence.mmd)
