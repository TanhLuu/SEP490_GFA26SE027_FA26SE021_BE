# Platform & Tenant — đơn giản hóa 10/11/2026

Mọi URL qua Gateway prefix /platform-tenant; quyền và kiểm tra phiên bản giữ nguyên.

- Yêu cầu đổi thông tin hiệp hội còn submit/cancel. AA muốn sửa yêu cầu đã nộp thì hủy rồi tạo yêu cầu mới. Hủy vẫn dùng cho AWAITING_TENANT và SUBMITTED; AWAITING_TENANT vẫn dùng khi SA yêu cầu bổ sung.
- Bỏ thao tác đồng bộ quyền AI thủ công của SA. AiEntitlementSyncWorker vẫn tự đồng bộ, mặc định mỗi 30 giây, qua SynchronizeAiEntitlements.
- PUT /api/tenants/{tenantId}/branding nhận {primaryColor,secondaryColor,expectedUpdatedAt}; giữ nguyên logo/favicon đang lưu. Ảnh thay đổi qua branding/logo hoặc branding/favicon.
- Kích hoạt ngay kỳ gói nền tảng và luồng xác nhận mất thời gian còn lại được giữ nguyên.
