# API Design — BizConnect

Tài liệu API của **9 service: 8 service .NET và 1 AI service dùng FastAPI/gRPC**. Tổng cộng **651 API HTTP** (613 API .NET và 38 API AI), cùng **2 phương thức gRPC của AI**.

Mỗi controller .NET hoặc router HTTP của AI có một file Markdown; gRPC của AI có tài liệu riêng. Mỗi API/phương thức được trình bày bằng bảy phần:

1. Overview.
2. API Specification.
3. Request sample.
4. Response sample.
5. Validation.
6. Activity Diagram.
7. Sequence Diagram.

## Cách đọc

- Chọn service trong bảng dưới, sau đó chọn controller/router/API.
- Mở Markdown trong repository hoặc trình soạn thảo có hỗ trợ Markdown.
- Sơ đồ SVG hiển thị trực tiếp; file Mermaid đi kèm để chỉnh sửa sơ đồ.
- JSON là ví dụ minh họa; thay ID/token bằng giá trị hợp lệ của môi trường.
- Các URL service/Gateway đang dùng cấu hình Compose Development.
- API nội bộ dùng địa chỉ private service; public Gateway chặn các route nội bộ.

## Mục lục service

| Service | Controller / router | API HTTP | Tài liệu |
|---|---|---|---|
| IAM — tài khoản và phân quyền | 20 | 66 | [Mục lục](iam-service/README.md) |
| Platform-Tenant — nền tảng và hiệp hội | 37 | 163 | [Mục lục](platform-tenant-service/README.md) |
| Company-Membership — doanh nghiệp và hội viên | 34 | 153 | [Mục lục](company-membership-service/README.md) |
| Community-Event — nội dung và sự kiện | 15 | 81 | [Mục lục](community-event-service/README.md) |
| B2B-Networking — kết nối doanh nghiệp | 16 | 68 | [Mục lục](b2b-networking-service/README.md) |
| Billing-Payment — hóa đơn và thanh toán | 11 | 38 | [Mục lục](billing-payment-service/README.md) |
| Notification — email, thông báo và push | 6 | 20 | [Mục lục](notification-service/README.md) |
| Insights-Audit — báo cáo và phân tích | 5 | 24 | [Mục lục](insights-audit-service/README.md) |
| AI — tài liệu, trợ lý, gợi ý và phân tích | 4 router | 38 | [Mục lục](ai-service/README.md) |

AI có thêm [2 phương thức gRPC đồng bộ quyền và hội viên](ai-service/AiInternalService.md); không tính vào cột API HTTP. Tổng số nhóm HTTP: **144 controller .NET + 4 router AI**.

Sơ đồ mô tả luồng xử lý chính. Các nhánh phản hồi và điều kiện lỗi được trình bày trong Response sample và Validation.
