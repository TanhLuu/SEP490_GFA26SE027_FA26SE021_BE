# Kênh thanh toán gói nền tảng

GET `/billing-payment/api/billing/platform-payment-channel` qua Gateway.
Endpoint chỉ đọc metadata công khai, không cần Bearer để quản trị viên hiệp hội chưa kích hoạt cũng đọc được.

Response: `{ available: boolean, providerCode: string | null, displayName: string | null }`.
Chỉ trả kênh supported ACTIVE do SA chọn. Không có kênh active: `available=false` và hai trường còn lại null.
Hai kênh active: 409 `PAYMENT_CHANNEL_SELECTION_AMBIGUOUS`.
Không trả merchant, ngân hàng, khóa hoặc secret reference; không gọi provider, không tạo giao dịch.

Web hiển thị kênh nhận tiền của nền tảng ở thanh toán kỳ đầu và gia hạn/đổi gói, không cho AA tự chọn kênh thu của SA.
Billing vẫn chọn kênh tại thời điểm tạo payment intent; metadata trước đó không phải bằng chứng thanh toán hay xác thực merchant.
Các intent cũ giữ kênh/tài khoản riêng của chúng. Không suy đoán provider từ nhãn UI.

Local cần `PlatformIntegration:Enabled=true` để gửi invoice outbox sang Billing, và `OutboxProcessor:Enabled=true` để xử lý cấp quyền IAM.
Bootstrap local cấp cả hai flag, URL và trust keys; Production phải cấu hình các service boundary riêng.

## Đổi gói ngay

- POST `/platform-tenant/api/tenants/{tenantId}/subscriptions/change-plan` nhận `{targetPlanVersionId, acceptRemainingTimeLoss:true}` sau hộp xác nhận mất thời gian còn lại. Gói cũ giữ hiệu lực đến khi hệ thống xác minh thanh toán. Khi xác minh, kết thúc gói cũ và bắt đầu đầy đủ một chu kỳ mới trong cùng giao dịch DB; không hoàn tiền hoặc quy đổi.
- Kỳ `CHANGE_PLAN` cũ hoặc `RENEW` đã thanh toán nhưng chưa hiệu lực có thể dùng POST `/platform-tenant/api/tenants/{tenantId}/subscriptions/{subscriptionId}/activate-now` với `{acceptRemainingTimeLoss:true}`. Chỉ hiệp hội có quyền quản lý đăng ký được gọi sau xác nhận mất thời gian còn lại. Dùng đúng phiên bản đã mua, bắt đầu đầy đủ chu kỳ từ lúc áp dụng, không tạo hóa đơn hay thu tiền lần nữa; gọi lại không dời ngày kích hoạt. Giữ `operation` và yêu cầu hóa đơn ban đầu làm lịch sử giao dịch, không đổi nguồn `RENEW` thành `CHANGE_PLAN`.
- Response thêm `activatesImmediatelyOnPayment` để phân biệt yêu cầu đổi ngay với kỳ cũ theo lịch. Kỳ cũ không tự kích hoạt sớm. `RENEW` vẫn theo lịch gia hạn hiện có trừ khi AA chủ động xác nhận áp dụng kỳ đã trả tiền ngay qua API trên; worker và xác nhận thanh toán không tự chuyển kỳ gia hạn sang áp dụng ngay.
- Giữ nguyên hóa đơn, kỳ mua ban đầu và lịch sử. Kỳ cũ kết thúc sớm được ghi `CANCELLED` cùng `cancelledAt`; không sửa giá trị thời gian đã mua ban đầu.

## Mua và gia hạn thủ công

- Không tự động gia hạn hoặc thu tiền. Bỏ thao tác hủy khi hết kỳ, trường response `cancelAtPeriodEnd` và cột DB `cancel_at_period_end` (migration `20261024110000_RemoveSubscriptionEndCancellation`). Gói đã đánh dấu hủy trước đây giữ nguyên thời hạn đã mua và được phép gia hạn/đổi gói nếu chưa có kỳ chờ xử lý.
- Hết hạn mà không mua tiếp thì chuyển `EXPIRED`. Hủy chỉ áp dụng cho yêu cầu chưa trả tiền; gói hiện tại và kỳ kế tiếp đã thanh toán đều bị chặn hủy ở BE. API hủy không nhận body.
- UI bỏ nhãn loại kỳ ở AA/SA; `operation` vẫn giữ nội bộ để xử lý thanh toán và kích hoạt. Kỳ gia hạn đã trả hiện rõ ngày bắt đầu và thời hạn đã gia hạn, không tạo kỳ trùng.
- Down khôi phục cột mặc định false, không tái lập lựa chọn hủy tương lai đã loại bỏ; lịch sử `CANCELLED`, `cancelledAt`, hóa đơn và ngày mua vẫn được giữ.

## Gia hạn cùng gói, không chọn lại

- GET `/platform-tenant/api/tenants/{tenantId}/subscriptions/renewal-preview` yêu cầu quyền quản lý đăng ký. BE tự lấy cấu hình đang bán của cùng gói với kỳ hiện tại (hoặc kỳ đã trả gần nhất khi hết hạn), chọn phiên bản cao nhất đang hiệu lực bán. Không chọn phiên bản tương lai, gói ngừng bán hoặc gói khác. GET không tạo kỳ/hóa đơn.
- Response gồm `subscriptionId`, `planName`, `currentConfiguration`, `renewalConfiguration`, `startsAt`, `endsAt`, `priceChanged`, `benefitsChanged`. Web hiển thị tên gói, giá kỳ trước/kỳ mới nếu đổi, quyền lợi và thời hạn gia hạn; không có ô chọn phiên bản. Thay đổi cấu hình không ảnh hưởng kỳ đã mua.
- POST `/platform-tenant/api/tenants/{tenantId}/subscriptions/renew` nhận `{expectedPlanVersionId, expectedSubscriptionId}` từ bản xem trước. Đây là dữ liệu đối chiếu xác nhận, không phải lựa chọn gói. BE khóa tenant và gói, tự xác định lại cấu hình; nếu khác bản đã xem trả 409, không tạo hóa đơn/kỳ và không tự gửi lại yêu cầu. Client bỏ body `targetPlanVersionId` cũ.
- Gói ngừng bán/chưa có cấu hình hợp lệ trả 400 `SUBSCRIPTION_RENEWAL_UNAVAILABLE`; người dùng chọn Đổi gói khi gói hiện tại còn hiệu lực. Lỗi tải/đang tải vô hiệu nút xác nhận. Gia hạn đúng cùng gói, nối tiếp khi còn hạn và bắt đầu từ lúc đăng ký khi đã hết hạn; chỉ có hiệu lực sau xác nhận thanh toán. Không thay đổi DB/migration trong việc này.
