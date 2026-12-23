# InternalInsightsController

Platform-Tenant — nền tảng và hiệp hội.

Các JSON dưới đây dùng dữ liệu minh họa.

## 1. GET /api/internal/insights/association-names

### Overview

Trả tên các hiệp hội để Insights-Audit ghi cột "Hiệp hội" trong tệp Excel nhật ký toàn hệ thống của Super Admin. Luồng được xử lý bởi `GetTenantNamesQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/internal/insights/association-names?ids={tenantId}&ids={tenantId}` |
| URL Gateway | Không qua public Gateway; dùng địa chỉ service nội bộ |
| Xác thực / permission | Token dịch vụ của Insights-Audit, scheme `InsightsRead`, phạm vi PLATFORM |
| HTTP thành công | 200 |

`ids`: từ 1 đến 100 ID hiệp hội.

### Response sample

```json
[
  {
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "displayName": "Hiệp hội Doanh nghiệp Hòa Bình"
  }
]
```

### Validation

| Status code | Description |
| --- | --- |
| 400 | Không có ID, quá 100 ID hoặc ID rỗng |
| 401 | Thiếu hoặc sai token dịch vụ (token người dùng không được chấp nhận) |
| 403 | Token chỉ thuộc một hiệp hội |

Hiệp hội không tồn tại thì không có trong kết quả. Insights-Audit coi mọi lỗi là "chưa lấy được tên" và vẫn tạo tệp.
