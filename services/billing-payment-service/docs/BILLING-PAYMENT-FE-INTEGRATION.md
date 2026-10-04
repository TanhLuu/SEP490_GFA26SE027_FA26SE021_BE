# Billing & Payment — FE Integration

Phase7 current: production IAM boundary wired against read-only audited public contract; local AMQPS CA/CRL/name validation and Billing Outbox → RabbitMQ → read-only Company Inbox → ACTIVE/duplicate/commit-before-ACK verified. External IAM trust/production broker certificates/ACL still require provisioning; no real MoMo/human UAT claim.

User API: AA adds iamScopeType=TENANT&iamScopeId=<Tenant UUID>; BO uses COMPANY with Company UUID; SA uses PLATFORM and omits iamScopeId (default). Context selector is never authority: live IAM response grants role; Tenant/resource must still match. Swagger user operations expose both selectors; service/IPN exclude them. CUSTOM finance denied because IAM has no Billing delegation catalog; UNIT cannot administer Tenant.

Local base https://localhost:5105. Swagger41paths45operations; [full API guide](BILLING-PAYMENT-SWAGGER-TEST-GUIDE.md). Phase4 payment backend có protocol adapter nhưng real provider transactions chưa verified.

## Identity / authority

Billing production IAM adapter wired: RS256 + live GET /api/accounts/me and /api/accounts/me/permissions. External BillingUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem and __IamBaseUrl required. Development contract: issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1. Missing trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; IAM unavailable503 IAM_DEPENDENCY_UNAVAILABLE; invalid/revoked401; forbidden403. No fixture/header bypass.

AA@ownTENANT quản lý ChargeRule/Tenant config và invoice issue/void/overdue. SA@PLATFORM đọc catalog/invoice. BO không quản trị config/rule/invoice actions; BO@COMPANY có thể initiate/refresh/read payment cho đúng Company payer khi identity đã verified. AA có thể initiate Platform Subscription khi Tenant của mình là payer; AA payee chỉ đọc payment. CUSTOM deny.

## Configuration và invoice UI

ChargeRule: amount positive/max2decimal, uppercase currency, interval [from,to), null end infinity. ACTIVE overlap409. Không sửa price đã effective; tạo kỳ giá kế tiếp. PUT không tenant/type/source/cycle/from/status. Page mặc định20/max100.

Catalog trả một MOMO/ONLINE_GATEWAY object, không provider dropdown. Config chỉ MERCHANT_ACCOUNT,WEBHOOK/PROVIDER_API; createINACTIVE/non-default, activate rồi default. Deactivate xóa default. Update omitted/null secretReference giữ pointer; clearSecretReference xóa. FE chỉ show secretReferenceConfigured; không hiển thị/reference vào URL/log. ACTIVE không nghĩa merchant/network đã verified.

GET invoices/list/byID/by-source là user auth. Invoice detail gồm invoice/lines/history; expected version bắt buộc khi issue/void/overdue. 409 reload, không tự thay financial facts. Company service recovery có route internal riêng, FE không gọi route đó. Company owns obligation/membership; Billing owns financial status/price. Missing rule422, no-fee policy không tự suy ra.

## Payment flow

1. Chọn invoice payer được phép; trạng thái ISSUED/OVERDUE/PARTIALLY_PAID, remaining>0.
2. Tạo UUID clientRequestId, giữ cùng UUID cho retry cùng invoice.
3. POST `/api/billing/invoices/{invoiceId}/payment-intents` với `{"clientRequestId":"<UUID>"}`. Không gửi amount/currency/provider/payer/payee/secret hay callback override.
4. Response200 gồm safe intent và payUrl nếu lần initial Create có accepted verified launch URL. Mở URL cho người dùng.
5. GET `/api/billing/payment-intents/{id}` trả `{intent,invoice}`; đọc `intent.status` và `invoice.status/paidAmount/remainingAmount`. POST `/{id}/refresh` trả intent mới nhất khi cần provider recovery; không body.
6. Xác nhận tiền/trạng thái bằng projection invoice trong GET payment-intent; BO không gọi API invoice quản trị. payUrl hoặc browser redirect không phải thanh toán thành công.

Server tự chọn active channel/default config đúng Association payee; Platform receiving config riêng. VND integer1.000–50.000.000 theo MoMo. Retry trả cùng intent nhưng payUrl có thể null vì URL không được persisted/reissued. Nếu outcome Create chưa rõ, không tạo UUID mới ngay; recovery bằng refresh cùng intent. Không tự retry Query vô hạn, không thêm body success/status.

UI states: CREATED=initiation recorded/uncertain; PENDING=provider accepted; SUCCEEDED=verified settlement; FAILED=verified final failure. API không có cancel/expire mutation. Refresh terminal state trả trạng thái đã lưu. PARTIALLY_PAID/PAID là Invoice states riêng; không so chuỗi intent với Invoice status.

Trong test legacy partial, provider phải match exact persisted attempt, và lần sau server chỉ lấy remaining; FE không được submit partial amount. Nhiều pending attempts có thể tồn tại; backend không overallocate hoặc double-settle.

## Errors / safety

400 input/mass assignment;401 missing/invalid verification;403 scope;404 unknown;409 request reused for different invoice/replay/closed/overpay;422 missing destination/credential or unsupported amount;502 provider response/network/signature/correlation;503 timeout/DB/trust unavailable. Show localized message theo stable code, không raw exception. Reload on409; giữ original clientRequestId khi network outcome chưa rõ.

IPN là server/provider boundary, không gọi từ browser và không lưu signature/merchant secrets trong frontend. Provider URL response chỉ là HMAC-protected payUrl; unsigned QR/deeplink extras không expose. Logs/telemetry không Authorization/private key/accessKey/secretKey/signing input/raw provider response.

## Integration status

Company client/consumer are read-only runtime prerequisites.11-field invoice-status v1 preserved; current Billing→Company PAID/duplicate/commit-ACK E2E verified.

Phase7:19 discovered workflows=5Unit+14Integration/System;101 original assertion steps merged, none deleted. API subset10 workflows; broker subset3 counted once. Owned disposable PostgreSQL/Docker; no Internet MoMo. Current fresh results in canonical test source §6; Report5 consolidation deferred Phase8.

## Phase 5 — financial UI

First GET /api/billing/invoices/{invoiceId}/transactions?pageNumber=1&pageSize=20 to obtain paymentTransactionId;max pageSize100. Safe history includes PAYMENT/REFUND type,amount,currency,status,occurredAt/verifiedAt;no provider credentials/IDs. Verified payer/admin read scope;foreign403. Then use a successful PAYMENT ID for Receipt/Refund.

Receipt:
- POST /api/billing/invoices/{invoiceId}/transactions/{transactionId}/receipt;server tạo RC-number,duplicate trả cùng receipt.
- GET /api/billing/receipts/{id},GET /api/billing/invoices/{invoiceId}/receipts.
- Chỉ verified collected PAYMENT;objectKey có thểnull,FEkhông giả PDFdownload. Receipt giữ nguyên saurefund.

Refund administration:
- AAownAssociation quản trị Membership/Event;SAPlatform quản trị PlatformSubscription. BO/CUSTOM không refund;SAkhông Associationrefund.
- POST /api/billing/invoices/{invoiceId}/transactions/{transactionId}/refunds với {refundId:<stableUUID>,amount:<VNDinteger>,reason:<text>}.
- GET /api/billing/refunds/{id},GET /api/billing/invoices/{invoiceId}/refunds.
- Explicit POST /refunds/{id}/approve|reject|execute|refresh,không statusPATCH.
- REQUESTED→APPROVED|REJECTED;APPROVED→PROCESSING;PROCESSING→SUCCEEDED|FAILED. PROCESSING khôngfailedvìHTTPtimeout;giữrefundId vàrefresh,cấm client đổiproviderIDs.
- paidAmount làgrosscollection;partialrefund khôngInvoiceREFUNDED. Fullcollectedrefund→REFUNDED,receipt/historypreserved. Sum successfulrefundDTO amounts đểshowrefundfacts;không trừ paidAmount hoặc giả netbalance.
- 409reload/conflictingid/over-reservation;422invalidoriginal/config;502/503sanitizedprovider/trust. Không tựsend refund mới sau ambiguous timeout.

Reconciliation:
- SAPlatformonly;POST /api/billing/reconciliations {batchId,periodStart,periodEnd},GET /{id},POST /{id}/run|close.
- Diagnostic payment-query theo intent.createdAt,max31days500intents;batchOPEN còn providerambiguity,MATCHED no mismatches,NEED_REVIEW needsoperatorreview,CLOSED lịch sử.
- Items MATCHED/MISSING_SYSTEM/MISSING_PROVIDER/AMOUNT_MISMATCH;show sanitizedfacts;không tựrepair/settlement/refund,không giả bulksettlementfile.
- OnlyMATCHED canclose;unknown/pending khôngshowmatched. Emptybatchmatched nghĩa no eligiblelocalintents,không chứng minhproviderledgerempty.

Billing production IAM adapter wired: RS256 + live GET /api/accounts/me and /api/accounts/me/permissions. External BillingUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem and __IamBaseUrl required. Development contract: issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1. Missing trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; IAM unavailable503 IAM_DEPENDENCY_UNAVAILABLE; invalid/revoked401; forbidden403. No fixture/header bypass.
**MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE**. 19 workflows (including3 real-broker workflows) không phải liveprovider/UATevidence.

## Phase 5.1 — Internal Membership Fee policy

`GET /api/internal/billing/membership-fee-policy?tenantId=<UUID>&membershipTierId=<UUID>` dành riêng cho `company-membership-service` với scope `billing.membership-fee.policy.read`. Dùng production RS256 verifier hiện có; optional `tenant_id` vẫn giới hạn Tenant. Đây là service authority, không phải vai trò AA; FE không gọi API này và không giữ service JWT/private key.

Query chỉ có `tenantId` và `membershipTierId`, UUID khác empty; query khác hoặc lặp bị từ chối400. Billing dùng server UTC và query hiện có: cùng Tenant/tier, `MEMBERSHIP_FEE`, `ACTIVE`, khoảng `[effectiveFrom,effectiveTo)`; null end là vô hạn. Caller không chọn thời điểm.

Response200 chỉ có:

~~~json
{"feeRequired":false,"chargeRuleId":null,"evaluatedAt":"2035-01-01T12:00:00Z"}
~~~

0rule → `feeRequired=false`; 1rule → `feeRequired=true`, `chargeRuleId` là UUID rule. >1 →409 `AMBIGUOUS_MEMBERSHIP_CHARGE_RULE`, không trả quyết định free. Missing/invalid token401; sai service/scope/tenant403; thiếu trust503 `TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED`; DB unavailable503. Không trả amount/currency/merchant/secret.

Resolver read-only: không đổi ChargeRule/config hay tạo invoice/payment/receipt/refund/inbox/outbox. Invoice create sau đó tự resolve giá lại; policy không giữ chỗ giá và không thay hợp đồng v1 gồm5fields. Company chỉ được coi free sau response200 hợp lệ; auth/network/409 và invoice422 đều không phải free.

GET /api/billing/charge-rules requires SYSTEM ASSOCIATION_ADMIN @ own TENANT; service JWT never substitutes for AA. Billing production IAM adapter wired: RS256 + live GET /api/accounts/me and /api/accounts/me/permissions. External BillingUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem and __IamBaseUrl required. Development contract: issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1. Missing trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; IAM unavailable503 IAM_DEPENDENCY_UNAVAILABLE; invalid/revoked401; forbidden403. No fixture/header bypass.


## Phase 6 — trạng thái bất đồng bộ

**Billing PostgreSQL Outbox -> Dockerized real RabbitMQ VERIFIED.**
**Billing → RabbitMQ → read-only Company Inbox → Membership ACTIVE VERIFIED; duplicate eventId has no second effect.**

Browser không kết nối broker, không giữ broker credentials/service JWT hay tự publish event. Poll/read scoped Billing APIs để hiển thị Invoice/Receipt/Refund authoritative state; redirect không chứng minh PAID. Read-only Company consumer processed11-field Membership Fee PAID v1; ACTIVE, duplicate and commit-before-ACK verified.

Reminder TRIGGERED nghĩa logical event đã enqueue Outbox; PUBLISHED nghĩa broker native-confirmed và routable, chưa chứng minh email/SMS/consumer xử lý. Broker outage giữ pending/retry rồi tự recover; FE không tạo payment mới vì event delivery đang retry. Recovery chỉ verified Platform SA, không arbitrary publisher control.

/health200 là liveness; /health/ready kiểm tra DB và enabled broker, unavailable→503, recovery→200. User runtime needs external IAM public key/endpoint; absent config fails closed. Real MoMo Sandbox và human UAT chưa verified.
