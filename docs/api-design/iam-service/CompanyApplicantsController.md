# CompanyApplicantsController

IAM — tài khoản và phân quyền.
Nhóm API `CompanyApplicantsController`. API nội bộ, không qua public Gateway.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/internal/company/applicants/{accountId}` | `Contact` | [Chi tiết](#1-get-apiinternalcompanyapplicantsaccountid) |

## 1. GET /api/internal/company/applicants/{accountId}

Action: `Contact`.

### Overview

Company-Membership hỏi email đăng nhập đã xác minh của người nộp hồ sơ để gửi kết quả xét duyệt. Luồng được xử lý bởi `CompanyApplicantQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/company/applicants/{accountId:guid}` |
| Xác thực / permission | Scheme `CompanyService`; scope `iam.company-applicant.read`; claim `account_id` phải trùng `accountId` trên route |
| HTTP thành công | 200 |

### Response sample

```json
{
  "email": "user@example.com",
  "displayName": "Ví dụ"
}
```

Tài khoản không tồn tại, không ở trạng thái `ACTIVE` hoặc chưa xác minh email trả 200 với hai giá trị `null`; bên gọi không gửi email.

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 401 | Authentication | Thiếu token, sai scope hoặc token không hợp lệ |
| 403 | `SERVICE_ACCOUNT_SCOPE_MISMATCH` | Token được cấp cho tài khoản khác |
