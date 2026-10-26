# Hỗ trợ Business: nơi nhận và hộp thư hiệp hội

> Phân loại hiện dùng ENUM cố định và định tuyến theo trách nhiệm; xem [contract phân luồng](support-responsibility-routing.md). Không nhận phân loại tự nhập hoặc gửi nghiệp vụ hội viên sang SA.

Gateway prefix `/platform-tenant`; mọi API xác minh live IAM.

- Business GET `/api/companies/{companyId}/support-requests/recipients` trả `[{tenantId,displayName}]` dựa trên hồ sơ gia nhập và lịch sử hội viên do Company xác nhận, lọc hiệp hội ACTIVE/SUSPENDED.
- POST tạo yêu cầu giữ category/subject/description, thêm `recipientTenantId?: uuid|null`. Null gửi BizConnect; UUID gửi AA của hiệp hội liên quan. Backend kiểm tra lại quan hệ khi tạo.
- Response chi tiết/danh sách thêm `recipientTenantId`, `recipientName`. Những yêu cầu cũ vẫn gửi BizConnect.
- AA nhận tại `/api/tenants/{tenantId}/support-inbox`: GET danh sách/chi tiết `/{requestId}`, GET `/{requestId}/messages`; POST `messages`, `start`, `request-info`, `resolve` có `{clientRequestId,version,body,attachmentIds?}`. File attachments upload/download như hỗ trợ hiện có.
- AA chỉ đọc/ghi đúng hộp thư hiệp hội IAM cho phép. Business chỉ xem yêu cầu của công ty mình. SA không đọc yêu cầu gửi riêng AA qua API hỗ trợ nền tảng.
- Business phản hồi/xác nhận/mở lại qua API company hiện có. Nhắc ngày 5, tự đóng ngày 7 giữ nguyên.
- Thông báo AA dùng objectType `ASSOCIATION_SUPPORT_REQUEST`; Business và yêu cầu gửi SA giữ `SUPPORT_REQUEST`.
- Mỗi yêu cầu có một nơi nhận cố định. AA gửi SA vẫn dùng `/support-requests`, không trộn `/support-inbox`.
- Server cấu hình `PlatformIntegration:CompanyBaseUrl`: HTTPS root, không redirect/cookie. Header xác thực chỉ chuyển tới địa chỉ server cấu hình.

Mã trạng thái cũ `WAITING_FOR_AA` được giữ để tương thích dữ liệu; Web hiển thị “Chờ người gửi phản hồi”, Mobile Business hiển thị “Chờ doanh nghiệp phản hồi”.
