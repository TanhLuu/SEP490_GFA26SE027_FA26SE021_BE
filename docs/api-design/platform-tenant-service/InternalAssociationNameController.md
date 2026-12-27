# InternalAssociationNameController

Platform-Tenant — nền tảng và hiệp hội.

Các JSON dưới đây dùng dữ liệu minh họa.

## 1. GET /api/internal/associations/{tenantId}/name

### Overview

Trả tên hiển thị của hiệp hội đã mở (đang hoạt động, tạm ngưng hoặc đã đóng) để Company-Membership viết nội dung lời mời vào hiệp hội. Luồng được xử lý bởi `GetAssociationColorsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/associations/{tenantId:guid}/name` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Token dịch vụ của Company-Membership, scheme `CompanyQuota`; `tenant_id` trong token phải trùng `tenantId` |
| HTTP thành công | 200 |

### Response sample

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "displayName": "Hiệp hội Doanh nghiệp Hòa Bình"
}
```

### Validation

| Status code | Description |
| --- | --- |
| 401 | Thiếu hoặc sai token dịch vụ (token người dùng không được chấp nhận) |
| 403 | Token của hiệp hội khác |
| 404 | Không có hiệp hội `ACTIVE` với ID này |

Company-Membership coi mọi lỗi là "không có tên" và vẫn gửi lời mời.
