# Hoàn thiện bàn giao realtime và thanh toán — 13/10/2026

Đã sửa các lỗi xác nhận trong Billing, Community và Web, bổ sung kiểm tra Mobile; đã áp các migration local trong bảng bên dưới. Chưa kiểm thử xuyên các service bằng merchant thật. Không commit/push, không tạo/xóa DB/container, không reset/truncate dữ liệu.

## Cập nhật tài khoản nhận tiền SA/AA

- SA: **Tài chính → Kênh thanh toán** (`/admin/finance/payment-channels`), thiết lập merchant rồi chọn kênh thu phí gói nền tảng.
- AA: **Cấu hình nhận tiền** (`/association/billing/receiving`), thiết lập merchant, kích hoạt rồi chọn kênh nhận phí hội viên/sự kiện.
- PayOS nhập Client ID, API Key, Checksum Key; ngân hàng nhận tiền được liên kết tại nhà cung cấp.
- Khóa mã hóa AES-256-GCM trong DB; GET không trả khóa/ciphertext/secret reference. Khóa trống khi sửa giữ giá trị cũ; đổi merchant cần nhập đủ khóa mới. Save lỗi giữ form, Save thành công xóa draft khóa.
- SA chỉ sửa phạm vi PLATFORM; AA chỉ sửa TENANT của mình. Business/CUSTOM không được quản trị merchant. Tham chiếu hạ tầng cũ cho tenant phải khai báo TenantId owner; không dùng chung khóa nền tảng.
- PaymentIntent mới giữ phiên bản merchant riêng, nên đổi tài khoản hoặc khóa không chuyển giao dịch đang chờ sang merchant mới. Khi đổi merchant AA, tạo cấu hình INACTIVE mới và giữ cấu hình cũ phục vụ giao dịch cũ.
- Khóa mã hóa Billing Development đã cấu hình trong user-secrets; Bootstrap sẽ tạo khi còn thiếu và giữ nguyên sau restart. Production cần cấp/giữ khóa mã hóa ở secret store.
- Callback/Webhook công khai vẫn thuộc cấu hình hạ tầng; form merchant không nhận endpoint tùy ý và không tự tạo giao dịch kiểm tra.
- Contract: `contracts/api/payout-accounts.md` (từ 09/11/2026), gồm GET/PUT cho SA và GET/PUT/deactivate cho AA.

## Thay đổi Backend

### Billing & Payment

- Thêm quản trị kênh thanh toán cho SYSTEM SUPER_ADMIN ở scope PLATFORM:
  - `GET /api/admin/billing/payment-channels`.
  - `POST /api/admin/billing/payment-channels/{id}/activate`.
  - `POST /api/admin/billing/payment-channels/{id}/deactivate`.
  - POST không có body. Gateway prefix: `/billing-payment`.
- Activate tắt kênh cũ và bật kênh được chọn trong cùng transaction, có advisory lock dùng chung giữa các instance. Deactivate ngừng nhận thanh toán mới. Intent đã tạo vẫn dùng provider/channel ban đầu.
- Một channel ACTIVE là lựa chọn cho phí gói nền tảng; `Payments:Provider` chỉ còn fallback cho luồng này. Nếu dữ liệu có hơn một channel chuẩn ACTIVE, Backend từ chối thay vì chọn tùy ý. Phí hội viên/sự kiện dùng merchant mặc định riêng của tenant.
- Sửa thông báo thiếu kênh PAYOS.
- PayOS bắt buộc response có chữ ký hợp lệ; không chấp nhận response thiếu/null/rỗng/sai chữ ký. Description do hệ thống sinh dài 9 ký tự.
- Không suy diễn mã lỗi create thành giao dịch FAILED. Kết quả create không được xác nhận giữ intent đã lưu để truy vấn lại trạng thái thật, không tạo charge thứ hai.
- HTTP callback loopback chỉ dùng Development; Production yêu cầu HTTPS. ReturnUrl/CancelUrl được thêm `paymentIntentId` để Web tra cứu giao dịch theo quyền hiện tại.
- Đã gỡ toàn bộ đối soát theo lô và khôi phục sự kiện thủ công (xem mục "Đơn thanh toán" bên dưới).

### Community & Event

- Khi Billing từ chối hóa đơn bằng 400/422: hủy đăng ký PENDING_PAYMENT và trả chỗ. Invoice VOID được xử lý tương tự.
- Lỗi hạ tầng/401/409/503 vẫn retry; không tự coi là từ chối nghiệp vụ.
- Không cho notice thất bại hủy đăng ký CONFIRMED, hoặc dùng invoice khác để hủy đăng ký.
- Retry giữ timestamp từ đăng ký nguồn cùng delivery ID; không còn payload thay đổi theo thời gian chạy worker.
- Response invoice được đối chiếu tenant, source, payer/payee trước khi dùng.
- Billing trả snapshot hóa đơn cũ khi retry; không tính lại giá hoặc tạo hóa đơn thứ hai cho cùng registration.

### Bootstrap dev

- Đã chạy Bootstrap; xác minh 22/22 trust edges. Khóa RSA/encryption hiện có được giữ nguyên.
- Bật `ReferenceSeed:Enabled=true` cho Notification theo cơ chế chỉ tạo mục còn thiếu; không sửa nội dung/credential đã lưu.
- Thêm callback PayOS local nếu chưa cấu hình: `/payment/return`, `/payment/cancel` trên `http://localhost:5173`.
- Bootstrap không tạo merchant credentials thật và không tự bật channel. Cần restart process để nạp user-secrets mới.

## Thay đổi Web/Mobile

- SA: thêm mục **Tài chính → Kênh thanh toán**, có chọn kênh/ngừng nhận thanh toán mới, giải thích giới hạn PayOS.
- Web: thêm `/payment/return` và `/payment/cancel`; refresh Billing rồi đọc hóa đơn. `success/status/code` trên URL không quyết định đã trả tiền. Mọi request dùng scope IAM hiện tại.
- Thanh toán phí sự kiện: lưu request ID trước POST, không replay mutation khi token thay đổi; mở lại checkout dùng liên kết trong bộ nhớ, không POST tạo intent lần nữa. Không lưu checkout URL/amount/token vào attempt storage.
- SA và AA xem đơn thanh toán đã nhận tại mục **Đơn thanh toán** (có popup chi tiết).
- Sửa hai test Web dùng kỳ vọng cũ: nhãn điểm engagement và lựa chọn model CHAT/EMBEDDING của gói. Không bỏ kiểm tra nghiệp vụ.
- Mobile: bổ sung widget test màn phí sự kiện và AuthBloc trong test harness; không thêm quản trị SA lên Mobile. Chuông thông báo đã có ở Business shell nên không thêm trùng.
- Cập nhật contract handoff ở cả hai repo: `contracts/openapi/realtime-notifications-checkin-payments.md`.

## Database local đã migration

| DB | Migration | Thay đổi |
|---|---|---|
| notification_db | `20261013095435_InAppNotificationIdempotency` | Unique partial index `(source_service, source_event_id)`, chỉ áp dụng source_event_id không null |
| billing_payment_db | `20261013104009_MultiProviderPayments` | Ba CHECK provider_code; thêm row PAYOS INACTIVE nếu chưa có |
| billing_payment_db | `20261013134607_RemoveRefundSupport` | Xóa bảng Refund chứa một yêu cầu seed REJECTED; bỏ REFUND/REFUNDED khỏi CHECK, không có lịch sử hoàn tiền thật |
| billing_payment_db | `20261013141421_ManagedMerchantCredentials` | Thêm MerchantCredential và PaymentIntent.merchant_credential_id nullable; giữ dữ liệu thanh toán hiện có |
| billing_payment_db | `20261013162308_RemoveReconciliation` | Xóa bảng ReconciliationItem và ReconciliationBatch (1 batch + 3 dòng thử); Invoice/PaymentIntent không đổi |

Đã xác nhận migration history, index UNIQUE, 0 nhóm notification trùng và ba CHECK mới. Kênh PAYOS hiện INACTIVE. Migration merchant chỉ thêm schema; chưa nhập credential merchant thật. Migration bỏ hoàn tiền chỉ xóa yêu cầu seed đã xác minh. Mỗi migration chạy trong transaction dưới role chủ bảng, có kiểm tra head và thời gian chờ lock.

## Kiểm tra đã chạy

| Kiểm tra | Kết quả |
|---|---|
| Billing unit tests | 52/52 PASS sau cấu hình merchant SA/AA |
| Community unit tests | 19/19 PASS |
| Notification unit tests | 27/27 PASS |
| Company unit tests | 46/46 PASS |
| Gateway tests | 25/25 PASS |
| Billing và Community Release solution build | PASS, 0 errors, 0 warnings; integration projects chỉ compile |
| Bootstrap dev | PASS, 22/22 trust edges |
| Web typecheck + lint | PASS |
| Web toàn bộ tests | 277/277 PASS sau cấu hình merchant SA/AA |
| Web build | PASS; cảnh báo bundle lớn hơn 500 kB |
| Mobile analyze | PASS, không có issues |
| Mobile toàn bộ tests | 128/128 PASS |

Các test mới kiểm tra: SA/AA/BO với quản trị channel; chuyển/tắt channel; PayOS chữ ký/callback/description/retry; response invoice sai tenant; notice rejected/VOID; Inbox replay/payload conflict; URL callback không giả mạo thành công; widget Mobile chờ xác minh Billing.

Không chạy integration suite tạo DB/container; không gọi merchant thật; không chạy E2E realtime/email/QR/thanh toán; không build APK. Test adapter Billing dùng HTTP giả; chưa kiểm chứng worker dispatcher bằng PostgreSQL E2E.

## Việc vận hành còn cần

1. Restart Billing, Community, Notification để nạp code/user-secrets; Gateway cũng cần bản realtime của bàn giao Claude. Web dev nhận source mới qua Vite hoặc khởi động lại nếu cần.
2. SA/AA nhập merchant và khóa trực tiếp trên Web. Cấu hình qua `PayOS:PlatformClientId/PlatformSecretReference` và `PayOSCredentials` chỉ là tương thích hạ tầng cũ. Không đưa khóa vào Git hoặc log.
3. Trên server đổi `PayOS:ReturnUrl/CancelUrl` sang URL HTTPS của Web. Đăng ký webhook công khai `/billing-payment/api/billing/payos/webhook` với PayOS.
4. Sau khi có merchant đúng, SA chọn PayOS tại Kênh thanh toán. Hiệp hội cấu hình tài khoản nhận tiền của mình cho channel đó nếu thu phí hội viên/sự kiện.
5. Kiểm tra thật các luồng chat, thông báo, nhắc gia hạn, QR, phí sự kiện và callback/webhook. Bản sửa đã qua test tự động nhưng chưa được xác nhận gửi email/nhận tiền thật.

Đối chiếu PayOS: [API chính thức](https://payos.vn/docs/api/), [kiểm tra chữ ký](https://payos.vn/docs/tich-hop-webhook/kiem-tra-du-lieu-voi-signature/). Chưa thêm nhà cung cấp VietQR độc lập, AI tài liệu hiệp hội hoặc subdomain.

## Bổ sung: AA chọn kênh nhận tiền riêng

- AA mở **Cấu hình nhận tiền → Thiết lập tài khoản** của PayOS, nhập merchant và khóa trực tiếp, kích hoạt rồi **Dùng để nhận thanh toán mới**.
- API mới: `GET /api/billing/payment-channels/available?tenantId={id}` với selector TENANT. Chỉ AA đúng hiệp hội được dùng.
- AA chọn tài khoản PayOS của hiệp hội mình, độc lập với tài khoản thu phí nền tảng của SA.
- Chọn mặc định bỏ lựa chọn cũ trên mọi provider của cùng tenant, trong transaction có tenant lock. Không thay lựa chọn tenant khác hoặc kênh nền tảng.
- Giao dịch đã tạo/retry vẫn giữ intent, channel và merchant đã lưu; không chuyển nhà cung cấp theo lựa chọn mới.
- Thiếu merchant tenant không fallback sang credential nền tảng. Dữ liệu có nhiều default được từ chối rõ ràng để AA chọn lại.
- Một tenant chọn một cấu hình nhận thanh toán mới; Business chưa tự chọn nhiều cổng tại checkout.
- Đợt lựa chọn kênh AA trước đây dùng schema sẵn có; đợt cấu hình merchant mới đã migration như bảng phía trên. Mobile không đổi source vì các API payment-intent giữ nguyên.
- Test mới kiểm tra quyền AA, tenant khác, lựa chọn PayOS độc lập kênh nền tảng, đổi default, retry không đổi intent, thiếu merchant không lấy credential nền tảng. Billing build PASS 0 errors/0 warnings; Web typecheck/lint/build PASS (còn cảnh báo chunk lớn).

## Cập nhật: gộp Đơn thanh toán vào Hóa đơn

- Thêm `GET /api/billing/invoices/{invoiceId}/payment-attempts`: mọi lần thanh toán của một hóa đơn, quyền như đọc hóa đơn.
- Web: SA và AA chỉ còn trang **Hóa đơn & thanh toán**; chi tiết hóa đơn có mục "Các lần thanh toán". AA thấy cả hóa đơn phí sự kiện (lọc theo loại khoản thu).
