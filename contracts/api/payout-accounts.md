# Tài khoản nhận tiền (09/11/2026)

Qua Gateway với tiền tố /billing-payment. API cấu hình yêu cầu Bearer và iamScopeType/iamScopeId đúng phạm vi.

- SA: GET/PUT /api/admin/billing/payout-account (PLATFORM).
- AA hệ thống: GET/PUT /api/billing/payout-account?tenantId={id}, POST /api/billing/payout-account/deactivate?tenantId={id}. Staff bị cấm; chỉ tenant hiện tại.
- GET /api/billing/payout-account/availability công khai: {available, providerCode, displayName}; không trả merchant/khóa. Thay endpoint platform-payment-channel cho onboarding.

GET chưa cấu hình trả 200, các ID/status/version null, credentialConfigured=false. View: {payoutAccountId, merchantId, credentialConfigured, status, version, updatedAt, webhookStatus?}. PUT: {expectedVersion: UUID|null, merchantId, apiKey?, checksumKey?}; cùng merchant có thể để khóa trống để giữ khóa. Đổi merchant phải nhập đủ khóa. PUT của SA (tài khoản nền tảng) tạo phiên bản mới ACTIVE và tắt bản ACTIVE trước. PUT của AA chỉ gửi yêu cầu chờ SA duyệt; tài khoản đang dùng vẫn nhận tiền đến khi yêu cầu được duyệt; intent cũ vẫn giữ khóa cũ. Deactivate nhận {expectedVersion}. Không trả ciphertext hoặc khóa; 409 MERCHANT_CONFIGURATION_CHANGED yêu cầu tải lại; webhookStatus giữ REGISTERED/NOT_CONFIGURED/URL_INVALID/REJECTED/UNAVAILABLE.

Chuyển đổi 09/11/2026 (migration ConsolidatePayoutAccounts): ba bảng PaymentChannel, MerchantCredential, TenantPaymentConfiguration gộp thành PayoutAccount. Khóa PayOS cũ không được chuyển; các lần thanh toán đã kết thúc trỏ tới tài khoản INACTIVE không có khóa (chỉ để tra lịch sử). Migration dừng nếu còn lần thanh toán CREATED/PENDING. Sau migration, SA và AA nhập lại khóa qua PUT ở trên.

## Kiểm tra trước khi thu phí (23/12/2026)

- Nội bộ, chỉ token dịch vụ: `GET /api/internal/billing/event-fees/receiving?tenantId=` (Community) và `GET /api/internal/billing/membership-fee-invoices/receiving?tenantId=` (Company). Trả `{available}`: hiệp hội có tài khoản đã duyệt và đang dùng hay không. Không trả thông tin tài khoản.
- Chưa có tài khoản đang dùng: vẫn lưu được bản nháp sự kiện có phí nhưng công bố trả 409 `PAYOUT_ACCOUNT_REQUIRED`; gói hội viên mới được lưu ở trạng thái Ngừng bán, mở bán trả 409 cùng mã. Sự kiện miễn phí không bị ảnh hưởng.
- Tài khoản bị khóa sau khi đã công bố hoặc mở bán: đăng ký sự kiện có phí và mua/gia hạn/đổi gói trả 409 `TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE` trước khi giữ chỗ hoặc tạo hóa đơn; danh sách chờ giữ nguyên thứ tự đến khi tài khoản dùng lại được. Bước tạo thanh toán vẫn kiểm tra lại.
- Không hỏi được Billing thì trả 503 và không thay đổi dữ liệu.
