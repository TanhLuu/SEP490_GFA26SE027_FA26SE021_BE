# Tài khoản nhận tiền (09/11/2026)

Qua Gateway với tiền tố /billing-payment. API cấu hình yêu cầu Bearer và iamScopeType/iamScopeId đúng phạm vi.

- SA: GET/PUT /api/admin/billing/payout-account (PLATFORM).
- AA hệ thống: GET/PUT /api/billing/payout-account?tenantId={id}, POST /api/billing/payout-account/deactivate?tenantId={id}. Staff bị cấm; chỉ tenant hiện tại.
- GET /api/billing/payout-account/availability công khai: {available, providerCode, displayName}; không trả merchant/khóa. Thay endpoint platform-payment-channel cho onboarding.

GET chưa cấu hình trả 200, các ID/status/version null, credentialConfigured=false. View: {payoutAccountId, merchantId, credentialConfigured, status, version, updatedAt, webhookStatus?}. PUT: {expectedVersion: UUID|null, merchantId, apiKey?, checksumKey?}; cùng merchant có thể để khóa trống để giữ khóa. Đổi merchant phải nhập đủ khóa. Mỗi PUT tạo phiên bản mới ACTIVE và tắt bản ACTIVE trước; intent cũ vẫn giữ khóa cũ. Deactivate nhận {expectedVersion}. Không trả ciphertext hoặc khóa; 409 MERCHANT_CONFIGURATION_CHANGED yêu cầu tải lại; webhookStatus giữ REGISTERED/NOT_CONFIGURED/URL_INVALID/REJECTED/UNAVAILABLE.

Chuyển đổi 09/11/2026 (migration ConsolidatePayoutAccounts): ba bảng PaymentChannel, MerchantCredential, TenantPaymentConfiguration gộp thành PayoutAccount. Khóa PayOS cũ không được chuyển; các lần thanh toán đã kết thúc trỏ tới tài khoản INACTIVE không có khóa (chỉ để tra lịch sử). Migration dừng nếu còn lần thanh toán CREATED/PENDING. Sau migration, SA và AA nhập lại khóa qua PUT ở trên.
