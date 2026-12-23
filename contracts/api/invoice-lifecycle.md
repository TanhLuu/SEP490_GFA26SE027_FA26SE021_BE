# Hóa đơn và phiên thanh toán

Owner POST Company package-subscriptions/{subscriptionId}/reconcile takes no body, requires current
Billing VOID evidence and completes closure of a missed cancellation only. It rejects payable invoices
with BILLING_VOID_EVIDENCE_REQUIRED. Payment status projects remainingAmount=0 for VOID invoices;
the original invoice total and paidAmount remain unchanged.

Membership purchase cancellation: owner POST Company package-subscriptions/{subscriptionId}/cancel
with `{reason}` delegates to tenant-bound Company service scope `billing.membership-fee.cancel`
(and the existing source-read credential). Internal Billing POST
`/api/internal/billing/membership-fee-invoices/by-source/{sourceId}/cancel?tenantId=...`
receives `{companyId,clientRequestId,reason}`. It checks source/payer/payee and closes all uncollected
checkout orders before VOID. AA manual membership invoice void now also closes provider orders
under the same invoice transaction. Company clears the initial unpaid current invoice reference;
paid subscriptions, active paid periods and their invoices remain unchanged.

Unpaid future Platform term cancellation now closes Billing synchronously before Platform commits
the term CANCELLED. Platform replays the immutable invoice creation request first, so delayed outbox
delivery cannot recreate a payable invoice. Trusted endpoint:
`POST /api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/cancel?tenantId=...`,
body `{clientRequestId,reason}`, requires tenant-bound `billing.platform-subscription.read` and
`billing.platform-subscription.cancel`. Billing locks the invoice, verifies its source/payer/payee,
rejects any collected funds, confirms all provider orders closed, then records VOID with history/outbox.
Provider errors, unknown outcomes or any received money leave the invoice unvoided and Platform
cancellation uncommitted. Retry is idempotent. ACTIVE end-of-term cancellation retains its paid invoice.
Paid future terms and initial unpaid terms cannot be cancelled through this unpaid-renewal operation.

Source purchase validation: before persisting a pending package purchase or emitting a platform
subscription invoice request, the effective amount must be a whole VND value from 1,000 to
50,000,000. Membership validation includes the frozen promotion discount and returns 422
`PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED`; rejected amounts create no purchase or invoice request.
Catalog decimal precision is unchanged. Free-plan activation is not inferred from a zero amount.

Checkout recovery: create-intent accepts optional `returnOrigin`. Billing validates it against
`PayOS:AllowedWebOrigins` or a single tenant label under `PayOS:TenantBaseDomains`, matching the
canonical callback's scheme/port. Callback paths remain server configured. Per-invoice locks reuse
one open intent across client request IDs; launch returns the original `clientRequestId` and `payUrl`.
Apply `PersistPaymentCheckoutAndProviderState` before starting updated Billing. It adds nullable
`checkout_url`, `provider_status`, `provider_amount_paid` on PaymentIntent; no invoice money changes.
Read-only intent and payment-attempt views expose `providerStatus` and `providerAmountPaid`.
These observations are not ledger allocations; collected funds block an additional new checkout
until reconciliation. CANCELLED/EXPIRED preserve their distinct payment states. Verified closure of all attempts with zero received money voids the unpaid invoice and synchronizes its source.

Initial onboarding refresh: owned Platform endpoint
`POST /api/association-registrations/{registrationId}/initial-billing/payment-intents/{intentId}/refresh`
resolves the owner, tenant and INITIAL term, then calls service-authenticated Billing
`POST /api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId}/payment-intents/{intentId}/refresh?tenantId=...`.
The Billing call requires `billing.platform-subscription.pay` and exact intent/invoice/source binding.
Initial launch adds server-owned `registrationId` to browser callback hints; it accepts
`{clientRequestId, returnOrigin?}`. Neither callback hints nor provider redirect status grant authority.

- `DRAFT`: bản nháp, chưa nhận thanh toán.
- `ISSUED`: đã phát hành, chờ thanh toán.
- `PAID`: Billing đã xác minh đủ tiền; service nghiệp vụ xử lý kích hoạt.
- `VOID`: đã hủy khi chưa thu tiền, không nhận thanh toán mới.

Không còn trạng thái hóa đơn quá hạn, API đánh dấu quá hạn hoặc worker nhắc công nợ. `dueAt` là hạn thanh toán, được gửi sang PayOS. Worker kiểm tra PayOS và chỉ hủy hóa đơn hết hạn khi xác nhận chưa nhận tiền.

Phiên thanh toán có trạng thái riêng: `CREATED`, `PENDING`, `SUCCEEDED`, `FAILED`, `CANCELLED`, `EXPIRED`. Phiên hết hạn/thất bại không đồng nghĩa hóa đơn đã hủy hoặc đã thanh toán. Web không tự suy diễn thanh toán thành công từ redirect hoặc ngày giờ.

AA chỉ đọc hóa đơn trong tenant của mình. AA được phát hành bản nháp và hủy hóa đơn chưa thu tiền thuộc khoản thu của hiệp hội; không tự sửa trạng thái đã thanh toán hay quản trị hóa đơn phí nền tảng. Các thao tác tiếp tục kiểm tra phiên bản và khóa giao dịch trên BE.

Migration `20261015233018_RetireInvoiceOverdueAndReminders` xóa bảng `PaymentReminder` và cập nhật ba CHECK constraint. Migration dừng nếu có lịch sử quá hạn hoặc nhắc việc chưa hủy, để dữ liệu cũ được xem xét trước. Giữ nguyên migration lịch sử; rollback schema không phục hồi các nhắc việc đã xóa.

Thanh toán toàn bộ: không chia khoản thu thành nhiều lần. Mỗi phiên mới yêu cầu đúng tổng hóa đơn chưa thu tiền. Tiền PayOS thực nhận chưa đủ được giữ ở providerAmountPaid để đối soát; hóa đơn vẫn ISSUED, không ghi nhận giao dịch thành công hoặc kích hoạt quyền lợi; khi quá hạn và PayOS đã kết thúc đơn thì tự VOID, bên nhận tự chuyển trả bên ngoài. Nhận dư vẫn PAID theo đúng tổng hóa đơn, phần dư chỉ hiện để bên nhận chuyển trả. DRAFT chỉ là bước lập hóa đơn nội bộ; ba luồng mua gói/sự kiện tự phát hành ngay trong cùng transaction.

## Quyền xem chi tiết và hủy khoản thu của bên nhận (18/10/2026)

SA được xem tổng thu và chi tiết hóa đơn/giao dịch/biên nhận của hiệp hội. Quyền hủy độc lập với quyền đọc: SA chỉ hủy khoản nền tảng nhận; AA chỉ hủy khoản hiệp hội mình nhận (phí hội viên hoặc sự kiện). Giữ kiểm tra version, đóng mọi đơn PayOS chưa nhận tiền, history/outbox; từ chối nếu đã nhận tiền, có kết quả chưa rõ hoặc provider lỗi. Người dùng không phải nhập lý do khi hủy.

Báo cáo tổng thu: `GET /billing-payment/api/admin/billing/association-revenue`; chi tiết hợp đồng ở [association-revenue-and-receiver-cancellation.md](association-revenue-and-receiver-cancellation.md). Chỉ cộng hóa đơn PAID đã xác minh đủ tiền theo paidAt và ngày Việt Nam; không cộng phí nền tảng, đơn chờ/đã hủy hay tiền PayOS chưa phân bổ. Từ báo cáo mở danh sách và từng hóa đơn.

Cấu hình merchant cho phép dùng chung Client ID, trả thêm sharedWithOtherUnits để cảnh báo; không cấp quyền truy cập chéo tenant, không đổi khóa/nơi nhận tiền. Giữ webhook chung. Không đổi schema hoặc dữ liệu hiện có.

## Lịch sử giao dịch của Business

`GET /billing-payment/api/billing/invoices` nhận IAM scope `COMPANY`. Chỉ SYSTEM BUSINESS_OWNER có scope doanh nghiệp hợp lệ được dùng: Billing tự buộc `payerType=COMPANY`, `payerId` bằng doanh nghiệp trong danh tính IAM. Không nhận mã doanh nghiệp khác từ client; bộ lọc payer khác trả 403 `INVOICE_READ_FORBIDDEN`.

Trả `Page<InvoiceResultV1>`: `{items,pageNumber,pageSize,total}`, giữ các bộ lọc `sourceType`, `status`, `tenantId`, `paidFromDate`/`paidToDate`, `page`/`pageSize`. Mặc định lấy mọi trạng thái và mọi hiệp hội của doanh nghiệp đó, bao gồm phí hội viên và phí sự kiện. Không kiểm tra tư cách hội viên hiện tại, nên rời hiệp hội vẫn xem được hóa đơn lịch sử. Quyền xem chi tiết dùng các API payer có sẵn: `checkout-summary`, `payment-attempts`; không mở quyền quản trị hóa đơn cho Business.

Biên nhận được Backend tự phát hành sau khi xác minh thanh toán đủ; không còn API/nút phát hành thủ công. Xem [hợp đồng biên nhận tự động](automatic-receipts.md).


## Mô tả hóa đơn và liên kết giao dịch (09/11/2026)

REST `InvoiceResultV1` có `description` (tối đa 200 ký tự), `priceSourceType`, `priceSourceId`. `InvoiceDetail` trả `{invoice,history}`; mô tả nằm ở `invoice.description`, thay cho mảng `lines`. Mỗi PaymentTransaction có một `invoiceId` bắt buộc; tiền đã nhận là tổng giao dịch PAYMENT SUCCEEDED của hóa đơn. Không đổi các trạng thái hay cơ chế xác minh thanh toán.

Proto gRPC giữ nguyên: adapter Billing dựng một item có quantity 1, unitPrice/lineTotal bằng subtotal và lineId bằng invoiceId. Các consumer gRPC giữ hợp đồng một item hiện có. Màn đăng ký hiệp hội qua Platform là REST passthrough, nên Web cũng đọc invoice.description ở màn này. Nguồn giá lịch sử là chuỗi được giữ nguyên, không cần bảng biểu phí cũ.
