# Cấu hình tài khoản nhận tiền

Các endpoint mới thuộc Billing, qua Gateway prefix `/billing-payment`.

| Người dùng | Endpoint | Phạm vi |
|---|---|---|
| SUPER_ADMIN | GET / PUT `/api/admin/billing/payment-channels/{channelId}/merchant` | Tài khoản thu phí gói nền tảng |
| ASSOCIATION_ADMIN | GET / PUT `/api/billing/payment-channels/{channelId}/merchant?tenantId={tenantId}` | Chỉ hiệp hội đang đăng nhập |

Query IAM giữ nguyên: SA dùng `iamScopeType=PLATFORM`; AA dùng `iamScopeType=TENANT&iamScopeId={tenantId}`.
Business và CUSTOM staff không được đọc/sửa merchant. Không có endpoint công khai lấy khóa.

PUT PayOS: `{ expectedVersion, merchantId, apiKey, checksumKey }`; `merchantId` là Client ID.
Lần đầu `expectedVersion=null` và các khóa bắt buộc. Lần sửa gửi version nhận từ GET.
Khóa null/rỗng giữ giá trị cũ, chỉ khi giữ cùng merchant. Đổi merchant cần nhập đủ khóa mới.
Không nhận URL API tùy ý từ form.

GET và PUT chỉ trả `{ paymentChannelId, merchantId, credentialConfigured, version, tenantPaymentConfigurationId, updatedAt, webhookStatus, tenantConfiguration, receivingConfiguration }` (`webhookStatus` chỉ có ở PUT; GET trả `null`).
Không trả khóa, ciphertext, encryption key hoặc secret reference. Response không cache.

SAVE chỉ lưu cấu hình; SA vẫn chọn kênh thu phí, AA vẫn kích hoạt/đặt cấu hình làm kênh nhận tiền mới.
AA lưu lần đầu sẽ tạo TenantPaymentConfiguration INACTIVE, không tự nhận tiền.
Các khoản thanh toán mới lưu phiên bản merchant trên PaymentIntent. Đổi khóa/merchant hoặc tắt kênh không đổi phiên bản của intent đã tạo.
Các intent cũ chưa có phiên bản tiếp tục dùng cơ chế tham chiếu cũ để tương thích.
Tham chiếu hạ tầng cũ của AA chỉ được dùng cho thanh toán mới khi entry trong `PayOSCredentials` có `TenantId` đúng hiệp hội.
Nếu chưa khai báo owner, hãy lưu merchant qua Web; hệ thống từ chối mượn khóa nền tảng/hiệp hội khác.
Kích hoạt/đặt mặc định sẽ kiểm tra cấu hình callback và khả năng giải mã khóa tại server, không gọi provider để tạo giao dịch.

DB mới: `MerchantCredential` chỉ lưu khóa mã hóa AES-256-GCM; `PaymentIntent.merchant_credential_id` nullable.
Khóa mã hóa ngoài DB: Billing `CredentialEncryption:CurrentKeyVersion` và `CredentialEncryption:Keys:{version}` (base64, 32 byte).
Bootstrap Development tạo khóa còn thiếu trong user-secrets và giữ khóa sau restart. Production phải cấp khóa qua secret store và giữ các version cũ.
Merchant và khóa thanh toán được cấp trên tài khoản PayOS; số tài khoản ngân hàng liên kết được quản lý tại nhà cung cấp.
Callback/Webhook và base URL PayOS vẫn là cấu hình hạ tầng tin cậy của Billing.

Lỗi: `MERCHANT_CREDENTIAL_REQUIRED` (400), `INVALID_MERCHANT_ID` (400), `MERCHANT_PROVIDER_FIELDS_INVALID` (400),
`MERCHANT_CONFIGURATION_CHANGED` (409), `MERCHANT_ENCRYPTION_UNAVAILABLE` (503).
Lưu cấu hình không xác nhận merchant hợp lệ tại nhà cung cấp và không tự tạo giao dịch thanh toán.

## Đăng ký webhook tự động

- Cấu hình hạ tầng `PayOS:WebhookUrl`: URL HTTPS public tới gateway, ví dụ `https://<domain>/billing-payment/api/billing/payos/webhook`.
  Script `deploy/local-dev/Configure-PayOsCallbacks.ps1` lưu giá trị này vào user-secrets Development.
- Sau khi PUT merchant đã commit, Billing gọi PayOS `POST /confirm-webhook` `{ webhookUrl }`
  bằng `x-client-id`/`x-api-key` của merchant đó. Mỗi merchant (nền tảng hoặc từng hiệp hội) được trỏ về cùng một endpoint;
  Billing phân biệt merchant qua `orderCode` và kiểm tra chữ ký bằng checksum key của đúng merchant.
- PayOS gửi một webhook thử tới URL trước khi trả lời; endpoint trả 2xx cho `orderCode` không thuộc đơn nào nên bước xác nhận thành công.
- `webhookStatus`: `REGISTERED`, `NOT_CONFIGURED` (chưa cấu hình URL, không gửi gì), `URL_INVALID` (URL không phải HTTPS public),
  `REJECTED` (PayOS từ chối, thường do không gọi được URL hoặc sai khóa), `UNAVAILABLE` (lỗi mạng/timeout/phản hồi sai).
- Đăng ký thất bại không làm hỏng việc lưu khóa; sửa nguyên nhân rồi lưu lại tài khoản để đăng ký lại.


## Trạng thái nhận tiền hiệp hội

GET/PUT merchant bổ sung hai trường chỉ đọc, không thay đổi schema DB:

- `tenantConfiguration`: cấu hình gắn với phiên bản merchant hiện tại, hoặc `null` khi chưa lưu; `{tenantPaymentConfigurationId,merchantId,status,isDefault}`.
- `receivingConfiguration`: cấu hình ACTIVE và được chọn mặc định của chính tenant, hoặc `null`. Shape giống `tenantConfiguration`. Có thể khác tài khoản hiện tại sau khi AA lưu merchant mới.
- Phía SA cả hai trường là `null`. Không trả khóa, ciphertext hoặc secret reference.

Màn AA chỉ tải merchant hiện tại, không liệt kê cấu hình lịch sử hoặc lọc theo chuỗi demo.
Bật nhận thanh toán dùng endpoint `activate` nếu cần rồi `default` với cùng tenant; chỉ báo thành công khi cả bước cần thiết hoàn tất. Nếu bước sau thất bại, đọc lại trạng thái trước khi thử tiếp. Ngừng nhận thanh toán gọi `deactivate` của cấu hình đang nhận tiền. Các endpoint nằm dưới `/api/billing/tenant-payment-configurations/{id}/`, giữ query IAM và `tenantId`.

Cấu hình cũ được giao dịch tham chiếu giữ nguyên. Lưu thông tin merchant vẫn không tự bật nhận tiền, và việc bật nhận tiền không phải bằng chứng đã kiểm thử giao dịch thật.

GET/PUT bổ sung `sharedWithOtherUnits` boolean: cho phép trùng Client ID, cảnh báo khi merchant hiện tại đang được đơn vị khác dùng. Không trả tên/mã đơn vị khác hay khóa của đơn vị đó. Quyền xem hóa đơn vẫn theo IAM và tenant của hóa đơn.
