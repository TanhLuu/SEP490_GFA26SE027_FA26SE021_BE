# TenantLegalVerificationController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantLegalVerificationController`.

Hồ sơ chứa tối đa 20 tệp, 5 tệp mỗi loại, tính theo tệp đang có trong hồ sơ. Khi hồ sơ chờ hiệp hội, mọi tệp đều gỡ được, kể cả tệp đã gửi duyệt: tệp đó được đánh dấu `removedAt`, không tính vào giới hạn hay điều kiện đủ giấy tờ, và vẫn hiện trong lịch sử từng lần nộp. Khi gửi lại hồ sơ xác minh lại bị trả về, chỉ cần tệp hiện có đủ các loại được yêu cầu (tệp đã đúng giữ nguyên) và phải có ít nhất một tệp được thêm hoặc gỡ sau lúc trả; nếu không trả `LEGAL_SUPPLEMENT_REQUIRED` (409). Khi SA trả hồ sơ xác minh lại, hạn bổ sung còn ít nhất 14 ngày kể từ lúc trả; hạn cũ dài hơn được giữ nguyên.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/legal-verification` | `Get` | [Chi tiết](#1-get-apitenantstenantidlegal-verification) |
| 2 | `POST` | `/api/tenants/{tenantId}/legal-verification/documents` | `Upload` | [Chi tiết](#2-post-apitenantstenantidlegal-verificationdocuments) |
| 3 | `DELETE` | `/api/tenants/{tenantId}/legal-verification/documents/{documentId}` | `Delete` | [Chi tiết](#3-delete-apitenantstenantidlegal-verificationdocumentsdocumentid) |
| 4 | `POST` | `/api/tenants/{tenantId}/legal-verification/submit` | `Submit` | [Chi tiết](#4-post-apitenantstenantidlegal-verificationsubmit) |
| 5 | `GET` | `/api/tenants/{tenantId}/legal-verification/documents/{documentId}/view` | `View` | [Chi tiết](#5-get-apitenantstenantidlegal-verificationdocumentsdocumentidview) |
| 6 | `POST` | `/api/tenants/{tenantId}/legal-verification/cancel` | `Cancel` | [Chi tiết](#6-post-apitenantstenantidlegal-verificationcancel) |

`AssociationLegalView` có thêm `documents` (mọi loại giấy tờ: `code`, `name`, `required`, `approvedAt`, `approvedFiles`, `progress`, `canAdd`) và `selfSubmissionBlocked`; mỗi hồ sơ có thêm `selfSubmitted`. `POST documents` không kèm `verificationId` và `version` khi hiệp hội đã xác minh và chưa có hồ sơ mở sẽ bắt đầu hồ sơ tự bổ sung giấy tờ không bắt buộc, hạn gửi 14 ngày.

`POST documents`, `POST submit` và `POST cancel` nhận `verificationId` cùng `version`: phiên bản của mọi hồ sơ đều bắt đầu từ 1, nên chỉ `version` thì không phân biệt được hồ sơ cũ và hồ sơ mới. Không khớp hồ sơ đang mở thì trả 409 `CONCURRENCY_CONFLICT`, không lưu gì. Kết quả của `POST documents` có `savedVerificationId` là hồ sơ đã nhận tệp, có thể khác `current` nếu hồ sơ vừa bị thay thế; khi tải nhiều tệp, client chỉ tải tiếp khi hai mã trùng nhau.

## 1. GET /api/tenants/{tenantId}/legal-verification

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `TenantLegalVerificationController`. Luồng được xử lý bởi `CheckAssociationLegalAccessCommand`, `GetAssociationLegalQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/legal-verification` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/legal-verification` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/legal-verification` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/legal-verification HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/legal-verification` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "taxId": "0101248141"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `taxId` | Mã số thuế hiệp hội đã khai khi gửi hồ sơ pháp lý lần đầu; null khi chưa khai | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Association was not found. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/legal-verification",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantLegalVerificationController-Get-a23bc8e7eb85-activity.svg)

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
    N3["TenantLegalVerificationController.Get"]
    N2 --> N3
    N4["GetAssociationLegalQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/TenantLegalVerificationController-Get-a23bc8e7eb85-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantLegalVerificationController | `Get` |
| GetAssociationLegalQueryHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantLegalVerificationController
    participant P2 as GetAssociationLegalQueryHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 2. POST /api/tenants/{tenantId}/legal-verification/documents

Action: `Upload`.

### Overview

Thực hiện thao tác `Upload` của `TenantLegalVerificationController`. Luồng được xử lý bởi `CheckAssociationLegalAccessCommand`, `UploadAssociationLegalDocumentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/legal-verification/documents` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/legal-verification/documents` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/legal-verification/documents` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | multipart/form-data |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Giới hạn request được khai báo: 5400000 bytes.

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/legal-verification/documents HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: multipart/form-data; boundary=EXAMPLE_BOUNDARY
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/legal-verification/documents` |

Gửi multipart/form-data; file là nội dung file thực, các field scalar nằm trong form.
| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `verificationId` | Mã hồ sơ đang xem (`current.verification.verificationId`); bỏ trống cùng `version` khi chưa có hồ sơ mở | `string (GUID)` | Cho phép null | Phải khớp hồ sơ đang mở | `"11111111-1111-4111-8111-111111111111"` |
| `version` | Field form-data | `integer (int64)` | Theo binding | Xem Validation | `1` |
| `documentType` | Field form-data | `string` | Theo binding | Xem Validation | `Ví dụ` |
| `file` | Field form-data | `file` | Theo binding | Xem Validation | `example.png` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "taxId": "0101248141"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `taxId` | Mã số thuế hiệp hội đã khai khi gửi hồ sơ pháp lý lần đầu; null khi chưa khai | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `LEGAL_DOCUMENT_INVALID` | A document must be a file of at most 5 MB. |
| 400 | `LEGAL_DOCUMENT_INVALID` | A document must be a file of at most 5 MB. |
| 400 | `LEGAL_DOCUMENT_INVALID` | Only PDF, PNG and JPEG files are accepted. |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `DOCUMENT_TYPE_NOT_ACTIVE` | This document type is not accepted for associations. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 409 | `LEGAL_VERIFICATION_NOT_OPEN` | No dossier is open; use a change request to update approved documents. |
| 409 | `TENANT_NOT_OPERATIONAL` | A closed association cannot submit documents. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `DOCUMENT_TYPE_NOT_REQUESTED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `LEGAL_REQUEST_EXPIRED` | Yêu cầu giấy tờ không bắt buộc đã quá hạn nên không nộp được nữa. |
| Theo middleware | `LEGAL_DOCUMENT_LIMIT_REACHED` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| Theo middleware | `DOCUMENT_TYPE_FILE_LIMIT_REACHED` | Loại giấy tờ đã đủ 5 tệp đang có trong hồ sơ. |
| Theo middleware | `LEGAL_VERIFICATION_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/legal-verification/documents",
  "detail": "A document must be a file of at most 5 MB.",
  "code": "LEGAL_DOCUMENT_INVALID"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantLegalVerificationController-Upload-baf32e531ff7-activity.svg)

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
    N3["TenantLegalVerificationController.Upload"]
    N2 --> N3
    N4["UploadAssociationLegalDocumentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.WriteAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.InLockAsync"]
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

![Sequence Diagram](diagrams/TenantLegalVerificationController-Upload-baf32e531ff7-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantLegalVerificationController | `Upload` |
| UploadAssociationLegalDocumentCommandHandler | `Handle` |
| AssociationVerificationContext | `WriteAsync` |
| AssociationVerificationStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantLegalVerificationController
    participant P2 as UploadAssociationLegalDocumentCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Upload
    P1->>P2: Handle
    P2->>P3: WriteAsync
    P3->>P4: InLockAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 3. DELETE /api/tenants/{tenantId}/legal-verification/documents/{documentId}

Action: `Delete`.

### Overview

Xóa/thu hồi thao tác `Delete` của `TenantLegalVerificationController`. Luồng được xử lý bởi `CheckAssociationLegalAccessCommand`, `DeleteAssociationLegalDocumentCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `DELETE` |
| Route tại service | `/api/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/legal-verification/documents/{documentId}` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/legal-verification/documents/{documentId}` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
DELETE /api/tenants/11111111-1111-4111-8111-111111111111/legal-verification/documents/11111111-1111-4111-8111-111111111111 HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}` |

Body `input` — `AssociationVerificationVersion`:
```json
{
  "version": 1
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `version` | Trường `Version` của `AssociationVerificationVersion` | `integer (int64)` | Không nullable theo kiểu | Từ 1 đến 9.223372036854776E+18 | `1` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "taxId": "0101248141"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `taxId` | Mã số thuế hiệp hội đã khai khi gửi hồ sơ pháp lý lần đầu; null khi chưa khai | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | No legal dossier is open. |
| 404 | `NotFoundException` | Document was not found. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `LEGAL_VERIFICATION_NOT_EDITABLE` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/legal-verification/documents/{documentId}",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantLegalVerificationController-Delete-ad4dcba2e4dc-activity.svg)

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
    N3["TenantLegalVerificationController.Delete"]
    N2 --> N3
    N4["DeleteAssociationLegalDocumentCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.ViewAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.TenantAsync"]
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

![Sequence Diagram](diagrams/TenantLegalVerificationController-Delete-ad4dcba2e4dc-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantLegalVerificationController | `Delete` |
| DeleteAssociationLegalDocumentCommandHandler | `Handle` |
| AssociationVerificationContext | `ViewAsync` |
| AssociationVerificationStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantLegalVerificationController
    participant P2 as DeleteAssociationLegalDocumentCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: DELETE Delete
    P1->>P2: Handle
    P2->>P3: ViewAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 4. POST /api/tenants/{tenantId}/legal-verification/submit

Action: `Submit`.

### Overview

Thực hiện thao tác `Submit` của `TenantLegalVerificationController`. Luồng được xử lý bởi `CheckAssociationLegalAccessCommand`, `SubmitAssociationLegalCommand`.

Gửi giấy tờ bắt buộc từ `dueAt` trở đi vẫn được nhận, nhưng hiệp hội đang hoạt động bị tạm đình chỉ trong cùng giao dịch cho đến khi hồ sơ được duyệt.

Với hồ sơ pháp lý lần đầu, hiệp hội khai mã số thuế của mình trong cùng yêu cầu gửi hồ sơ; Super Admin đối chiếu mã này với dữ liệu công khai của cơ quan thuế khi duyệt.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| Route tại service | `/api/tenants/{tenantId:guid}/legal-verification/submit` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/legal-verification/submit` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/legal-verification/submit` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | application/json |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
POST /api/tenants/11111111-1111-4111-8111-111111111111/legal-verification/submit HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
Content-Type: application/json
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/legal-verification/submit` |

Body `input` — `AssociationLegalSubmission`:
```json
{
  "verificationId": "11111111-1111-4111-8111-111111111111",
  "version": 1,
  "taxId": "0101248141"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `verificationId` | Mã hồ sơ đang xem (`current.verification.verificationId`) | `string (GUID)` | Bắt buộc | Phải khớp hồ sơ đang mở | `"11111111-1111-4111-8111-111111111111"` |
| `version` | Phiên bản hồ sơ pháp lý đang mở | `integer (int64)` | Không nullable theo kiểu | Từ 1 đến 9.223372036854776E+18 | `1` |
| `taxId` | Mã số thuế của hiệp hội, khai cùng hồ sơ pháp lý lần đầu; bỏ trống để giữ mã đã khai | `string` | Cho phép null | Bắt buộc với hồ sơ lần đầu nếu chưa khai; 10 chữ số, hoặc 13 chữ số dạng `0123456789-001`; đúng chữ số kiểm tra; không trùng hiệp hội khác. Hồ sơ xác minh lại không đổi được mã số thuế | `"0101248141"` |

### Response sample

Schema `AssociationLegalView` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantName": "Ví dụ",
  "tenantStatus": "ACTIVE",
  "verifiedAt": null,
  "canPurchase": false,
  "current": {
    "verification": {
      "verificationId": "11111111-1111-4111-8111-111111111111",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "kind": "INITIAL",
      "status": "APPROVED",
      "requestedDocumentTypes": [
        "Ví dụ"
      ],
      "reason": null,
      "dueAt": null,
      "severity": null,
      "suspendedByCase": false,
      "decisionReason": null,
      "submittedAt": null,
      "decidedAt": null,
      "createdAt": "2026-11-22T09:00:00+07:00",
      "updatedAt": "2026-11-22T09:00:00+07:00",
      "version": 1
    },
    "documents": [
      {
        "documentId": "11111111-1111-4111-8111-111111111111",
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "documentTypeCode": "EXAMPLE",
        "documentTypeName": "Ví dụ",
        "required": false,
        "fileName": "Ví dụ",
        "contentType": "Ví dụ",
        "size": 1,
        "uploadedAt": "2026-11-22T09:00:00+07:00",
        "submitted": false
      }
    ],
    "history": [
      {
        "fromStatus": null,
        "toStatus": "APPROVED",
        "reason": null,
        "changedAt": "2026-11-22T09:00:00+07:00"
      }
    ],
    "overdue": false
  },
  "checklist": [
    {
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "description": null,
      "required": false,
      "uploaded": false
    }
  ],
  "previous": [
    {
      "verification": {
        "verificationId": "11111111-1111-4111-8111-111111111111",
        "tenantId": "11111111-1111-4111-8111-111111111111",
        "kind": "INITIAL",
        "status": "APPROVED",
        "requestedDocumentTypes": [
          "Ví dụ"
        ],
        "reason": null,
        "dueAt": null,
        "severity": null,
        "suspendedByCase": false,
        "decisionReason": null,
        "submittedAt": null,
        "decidedAt": null,
        "createdAt": "2026-11-22T09:00:00+07:00",
        "updatedAt": "2026-11-22T09:00:00+07:00",
        "version": 1
      },
      "documents": [
        {
          "documentId": "11111111-1111-4111-8111-111111111111",
          "verificationId": "11111111-1111-4111-8111-111111111111",
          "documentTypeCode": "EXAMPLE",
          "documentTypeName": "Ví dụ",
          "required": false,
          "fileName": "Ví dụ",
          "contentType": "Ví dụ",
          "size": 1,
          "uploadedAt": "2026-11-22T09:00:00+07:00",
          "submitted": false
        }
      ],
      "history": [
        {
          "fromStatus": null,
          "toStatus": "APPROVED",
          "reason": null,
          "changedAt": "2026-11-22T09:00:00+07:00"
        }
      ],
      "overdue": false
    }
  ],
  "submittedDocuments": [
    {
      "source": "Ví dụ",
      "sourceId": "11111111-1111-4111-8111-111111111111",
      "sourceStatus": "ACTIVE",
      "fileId": "11111111-1111-4111-8111-111111111111",
      "documentTypeCode": null,
      "documentTypeName": null,
      "fileName": "Ví dụ",
      "contentType": "Ví dụ",
      "size": 1,
      "uploadedAt": "2026-11-22T09:00:00+07:00"
    }
  ],
  "taxId": "0101248141"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantName` | Trường `TenantName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `tenantStatus` | Trường `TenantStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `verifiedAt` | Trường `VerifiedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `canPurchase` | Trường `CanPurchase` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current` | Trường `Current` của `AssociationLegalView` | `AssociationVerificationView` | Cho phép null | Xem Validation | `Xem JSON mẫu` |
| `current.verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `current.verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `current.verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `current.verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `current.verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `current.verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `current.documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `current.documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `current.documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `current.documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `current.documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `current.history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `current.history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `current.history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `current.history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `current.history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `current.overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist` | Trường `Checklist` của `AssociationLegalView` | `array<AssociationDocumentChecklistItem>` | Không nullable theo kiểu | Xem Validation | `[{"code":"EXAMPLE","name":"Ví dụ","description":null,"required":false,"uploaded":false}]` |
| `checklist[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `checklist[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `checklist[].description` | Mô tả | `string` | Cho phép null | Xem Validation | `null` |
| `checklist[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `checklist[].uploaded` | Trường `Uploaded` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous` | Trường `Previous` của `AssociationLegalView` | `array<AssociationVerificationView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification` | Trường `Verification` của `AssociationLegalView` | `AssociationVerification` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].verification.verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].verification.kind` | Trường `Kind` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `INITIAL`, `REVERIFICATION` | `"INITIAL"` |
| `previous[].verification.status` | Trạng thái | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].verification.requestedDocumentTypes` | Trường `RequestedDocumentTypes` của `AssociationLegalView`. Document type codes the platform asked for (reverification only). | `array<string>` | Không nullable theo kiểu | Xem Validation | `["Ví dụ"]` |
| `previous[].verification.reason` | Trường `Reason` của `AssociationLegalView`. The platform's reason for a reverification. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.dueAt` | Trường `DueAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.severity` | Trường `Severity` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `NOTICE`, `SUSPEND` | `null` |
| `previous[].verification.suspendedByCase` | Trường `SuspendedByCase` của `AssociationLegalView`. This dossier owns the current suspension. A manual platform decision releases that ownership. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].verification.decisionReason` | Trường `DecisionReason` của `AssociationLegalView`. The platform's latest message: what to supplement, or why the dossier was rejected. | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.submittedAt` | Trường `SubmittedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.decidedAt` | Trường `DecidedAt` của `AssociationLegalView` | `string (ISO-8601)` | Cho phép null | Xem Validation | `null` |
| `previous[].verification.createdAt` | Thời điểm tạo | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.updatedAt` | Thời điểm cập nhật | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].verification.version` | Trường `Version` của `AssociationLegalView` | `integer (int64)` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents` | Trường `Documents` của `AssociationLegalView` | `array<AssociationVerificationDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `previous[].documents[].documentId` | Trường `DocumentId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].verificationId` | Trường `VerificationId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `previous[].documents[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `previous[].documents[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].required` | Trường `Required` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].documents[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `previous[].documents[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `previous[].documents[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].documents[].submitted` | Trường `Submitted` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `previous[].history` | Trường `History` của `AssociationLegalView` | `array<AssociationVerificationHistoryView>` | Không nullable theo kiểu | Xem Validation | `[{"fromStatus":null,"toStatus":"APPROVED","reason":null,"changedAt":"2026-11-22T09:00:00+07:00"}]` |
| `previous[].history[].fromStatus` | Trường `FromStatus` của `AssociationLegalView` | `enum (string)` | Cho phép null | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `null` |
| `previous[].history[].toStatus` | Trường `ToStatus` của `AssociationLegalView` | `enum (string)` | Không nullable theo kiểu | Giá trị: `DRAFT`, `SUBMITTED`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `CANCELLED` | `"APPROVED"` |
| `previous[].history[].reason` | Trường `Reason` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `previous[].history[].changedAt` | Trường `ChangedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `previous[].overdue` | Trường `Overdue` của `AssociationLegalView` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `submittedDocuments` | Trường `SubmittedDocuments` của `AssociationLegalView` | `array<AssociationSubmittedDocumentView>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `taxId` | Mã số thuế hiệp hội đã khai khi gửi hồ sơ pháp lý lần đầu; null khi chưa khai | `string` | Cho phép null | Xem Validation | `"0101248141"` |
| `submittedDocuments[].source` | Trường `Source` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].sourceId` | Trường `SourceId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].sourceStatus` | Trường `SourceStatus` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"ACTIVE"` |
| `submittedDocuments[].fileId` | Trường `FileId` của `AssociationLegalView` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `submittedDocuments[].documentTypeCode` | Trường `DocumentTypeCode` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].documentTypeName` | Trường `DocumentTypeName` của `AssociationLegalView` | `string` | Cho phép null | Xem Validation | `null` |
| `submittedDocuments[].fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].contentType` | Trường `ContentType` của `AssociationLegalView` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `submittedDocuments[].size` | Số phần tử mỗi trang | `integer` | Không nullable theo kiểu | Xem Validation | `1` |
| `submittedDocuments[].uploadedAt` | Trường `UploadedAt` của `AssociationLegalView` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 400 | Model binding / DataAnnotations | Payload, kiểu dữ liệu hoặc ràng buộc model không hợp lệ |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 400 | `DomainValidationException` | PayloadVersion must be at least 1. |
| 400 | `DomainValidationException` | Payload must contain valid JSON. |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 403 | `ForbiddenException` | An authenticated account is required. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | Association was not found. |
| 404 | `NotFoundException` | No legal dossier is open. |
| 409 | `CONCURRENCY_CONFLICT` | The legal dossier changed; reload before saving. |
| 409 | `ConflictException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | The legal dossier changed concurrently; reload before saving. |
| 409 | `LEGAL_DOCUMENTS_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |
| 409 | `LEGAL_VERIFICATION_ALREADY_OPEN` | The association already has an open legal dossier. |
| 503 | `ServiceUnavailableException` | The document catalog is not configured. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| 503 | `ServiceUnavailableException` | The document catalog returned invalid data. |
| 503 | `ServiceUnavailableException` | The document catalog is unavailable. |
| Theo middleware | `INVALID_LEGAL_VERIFICATION_TRANSITION` | Thông tin yêu cầu không hợp lệ. |
| Theo middleware | `LEGAL_REQUEST_EXPIRED` | Yêu cầu giấy tờ không bắt buộc đã quá hạn nên không nộp được nữa. |
| Theo middleware | `LEGAL_DOCUMENTS_REQUIRED` | Thiếu thông tin hoặc điều kiện bắt buộc của thao tác. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 400,
  "title": "Validation failed",
  "instance": "/api/tenants/{tenantId}/legal-verification/submit",
  "detail": "Nhánh lỗi tại Guard.Required"
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.
| 400 | `TENANT_TAX_ID_REQUIRED` | Hồ sơ lần đầu chưa có mã số thuế của hiệp hội. |
| 400 | `TENANT_TAX_ID_INVALID` | Mã số thuế không gồm 10 chữ số (hoặc 13 chữ số dạng `0123456789-001`) hoặc sai chữ số kiểm tra. |
| 409 | `TENANT_TAX_ID_IN_USE` | Mã số thuế đã thuộc một hiệp hội khác. |
| 409 | `TENANT_TAX_ID_LOCKED` | Hồ sơ xác minh lại không đổi được mã số thuế; dùng yêu cầu thay đổi thông tin hiệp hội. |

### Activity Diagram

![Activity Diagram](diagrams/TenantLegalVerificationController-Submit-e3d87f1b57ea-activity.svg)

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
    N3["TenantLegalVerificationController.Submit"]
    N2 --> N3
    N4["SubmitAssociationLegalCommandHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationContext.WriteAsync"]
    N5 --> N6
    N7["AssociationVerificationStore.InLockAsync"]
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

![Sequence Diagram](diagrams/TenantLegalVerificationController-Submit-e3d87f1b57ea-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantLegalVerificationController | `Submit` |
| SubmitAssociationLegalCommandHandler | `Handle` |
| AssociationVerificationContext | `WriteAsync` |
| AssociationVerificationStore | `InLockAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantLegalVerificationController
    participant P2 as SubmitAssociationLegalCommandHandler
    participant P3 as AssociationVerificationContext
    participant P4 as AssociationVerificationStore
    participant P5 as PostgreSQL
    P0->>P1: POST Submit
    P1->>P2: Handle
    P2->>P3: WriteAsync
    P3->>P4: InLockAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 5. GET /api/tenants/{tenantId}/legal-verification/documents/{documentId}/view

Action: `View`.

### Overview

Đọc/tra cứu thao tác `View` của `TenantLegalVerificationController`. Luồng được xử lý bởi `CheckAssociationLegalAccessCommand`, `ReadAssociationLegalDocumentQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/legal-verification/documents/{documentId}/view` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/legal-verification/documents/{documentId}/view` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `Quyền truy cập đúng hiệp hội` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/legal-verification/documents/11111111-1111-4111-8111-111111111111/view HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view` |
| `documentId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `AssociationVerificationFile` (ví dụ):
```json
{
  "fileName": "Ví dụ",
  "contentType": "Ví dụ",
  "content": "AQID"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `fileName` | Tên file | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `contentType` | Trường `ContentType` của `AssociationVerificationFile` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `content` | Trường `Content` của `AssociationVerificationFile` | `` | Không nullable theo kiểu | Xem Validation | `"AQID"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | Use the platform workspace. |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Document was not found. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/legal-verification/documents/{documentId}/view",
  "detail": "Use the platform workspace."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantLegalVerificationController-View-638648ca1f81-activity.svg)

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
    N3["TenantLegalVerificationController.View"]
    N2 --> N3
    N4["ReadAssociationLegalDocumentQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["AssociationVerificationStore.FindAsync"]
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

![Sequence Diagram](diagrams/TenantLegalVerificationController-View-638648ca1f81-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantLegalVerificationController | `View` |
| ReadAssociationLegalDocumentQueryHandler | `Handle` |
| AssociationVerificationStore | `FindAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantLegalVerificationController
    participant P2 as ReadAssociationLegalDocumentQueryHandler
    participant P3 as AssociationVerificationStore
    participant P4 as PostgreSQL
    P0->>P1: GET View
    P1->>P2: Handle
    P2->>P3: FindAsync
    P3->>P4: Truy vấn / lưu theo method source
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>

## 6. POST /api/tenants/{tenantId}/legal-verification/cancel

Action: `Cancel`.

### Overview

AA hủy hồ sơ giấy tờ không bắt buộc do chính mình bổ sung, trước khi SA quyết định. Tệp và lịch sử được giữ. Xử lý bởi `CancelOwnAssociationLegalCommand`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `POST` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/legal-verification/cancel` |
| Quyền | Quản trị của đúng hiệp hội, có quyền ghi hồ sơ pháp lý |
| Body | `{"verificationId": "11111111-1111-4111-8111-111111111111", "version": 3}` |
| Response | `AssociationLegalView` |

### Validation

| Status code | Code | Description |
| --- | --- | --- |
| 403 | Authorization | Không phải quản trị của hiệp hội này |
| 404 | Not found | Không có hồ sơ đang mở |
| 409 | `CONCURRENCY_CONFLICT` | Hồ sơ vừa đổi hoặc đã bị thay bằng hồ sơ khác |
| 409 | `LEGAL_VERIFICATION_NOT_OWN` | Hồ sơ do nền tảng, SA mở hoặc không rõ nguồn |

### Sequence Diagram

```mermaid
sequenceDiagram
    autonumber
    participant C as Web
    participant A as TenantLegalVerificationController
    participant H as CancelOwnAssociationLegalCommandHandler
    participant D as PostgreSQL
    C->>A: POST cancel (verificationId, version)
    A->>H: Handle
    H->>D: Khóa hiệp hội, đọc hồ sơ và người mở
    H->>D: CANCELLED, ghi lịch sử
    H-->>A: AssociationLegalView
    A-->>C: HTTP 200
```
