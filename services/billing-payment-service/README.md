# BizConnect Billing & Payment

Phase7 current: production IAM boundary wired against read-only audited public contract; local AMQPS CA/CRL/name validation and Billing Outbox → RabbitMQ → read-only Company Inbox → ACTIVE/duplicate/commit-before-ACK verified. External IAM trust/production broker certificates/ACL still require provisioning; no real MoMo/human UAT claim.

User API: AA adds iamScopeType=TENANT&iamScopeId=<Tenant UUID>; BO uses COMPANY with Company UUID; SA uses PLATFORM and omits iamScopeId (default). Context selector is never authority: live IAM response grants role; Tenant/resource must still match. Swagger user operations expose both selectors; service/IPN exclude them. CUSTOM finance denied because IAM has no Billing delegation catalog; UNIT cannot administer Tenant.

Phase 6 đã thêm core Outbox/Inbox, reminder và scheduled reconciliation trên nền financial Phases 1–5.1; RabbitMQ delivery đã được kiểm chứng với broker Docker thật. MoMo vẫn là provider duy nhất; giữ ba luồng PLATFORM_SUBSCRIPTION, MEMBERSHIP_FEE, EVENT_FEE.

.NET 8, 6 projects, solution độc lập; Application phụ thuộc ports, Infrastructure thực hiện EF/PostgreSQL/HttpClient/HMAC. Không cross-service ProjectReference/database. Phase 6 continuation thêm RabbitMQ.Client 7.2.2 (Infrastructure), Testcontainers.RabbitMq 4.15.0 (Integration tests); thêm Microsoft.AspNetCore.App FrameworkReference để dùng hosting/health checks hiện có. Phase 5 giữ Microsoft.IdentityModel.JsonWebTokens 8.14.0 và Microsoft.Extensions.Http 8.0.1.

## Persistence / ownership

**17 bảng /164 cột /1 migration**, 17 internal RESTRICT FKs, 0 external FKs, 40 CHECK. Migration `20261003152741_InitialBillingPaymentSchema`. Domain entities, EF mappings, snapshot, migration và DbContext không đổi.

Previous 162-column target was corrected to 164 because the explicit 17-table schema contains 164 named columns; no business column was removed.

Company giữ nguyên: Company sở hữu membership/obligation; Billing sở hữu financial facts. Invoice paid_amount là **gross đã thu**, không trừ refund; successful Refund/REFUND transactions thể hiện tiền hoàn. Full refund toàn bộ collected amount chuyển REFUNDED; partial refund giữ status cũ. Receipt lịch sử không sửa/xóa.

## Authorization và external configuration

Billing production IAM adapter wired: RS256 + live GET /api/accounts/me and /api/accounts/me/permissions. External BillingUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem and __IamBaseUrl required. Development contract: issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1. Missing trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; IAM unavailable503 IAM_DEPENDENCY_UNAVAILABLE; invalid/revoked401; forbidden403. No fixture/header bypass.

Company service JWT: RS256, public RSA key ≥2048bit ngoài source, issuer exact, audience billing-payment-service, kid exact, typJWT, TTL≤300s/skew15s, sub=service, UUIDjti/iat=nbf/exp/scope. Chỉ company-membership-service với billing.membership-fee.create/read hoặc billing.membership-fee.policy.read cho policy lookup, optional tenant_id restricts scope. Missing trust503, invalidtoken401, insufficient scope403. Rotation một accepted key: đổi external kid+public key đồng bộ; old key bị từ chối ngay, không grace window. Caller giữ private key; Billing không tạo/private-store key.

AA own Association Tenant quản trị Membership/Event refunds; SA Platform quản trị Platform Subscription refunds. SA không được hoàn tiền Association; BO/CUSTOM không refund. Receipt/read financial DTO theo Phase4 payer/admin scopes. Reconciliation global read-only diagnostic chỉ SA@PLATFORM; AA không được truy vấn toàn bộ merchants qua batch không có Tenant column.

MoMo merchant identifiers và opaque secret_reference là metadata; accessKey/secretKey là secret values chỉ resolve qua external configuration, không DB/source/image/docs. Secret lookup exact reference, thiếu/duplicate/bad values422. Platform merchant/reference bên ngoài, không fake Tenant. Xem [Runbook](docs/BILLING-PAYMENT-RUNBOOK.md).

## Financial workflows

PaymentIntent chỉ nhận clientRequestId. Invoice ISSUED/OVERDUE/PARTIALLY_PAID, remaining=total-paid, VND integer1000–50000000. CREATED persisted trước HTTP; retries không tạo payment thứ hai. Signed IPN/verified Query mới tạo PAYMENT+allocation+paid state+history+PENDINGoutbox. Redirect không proof-of-payment. GET intent trả {intent,invoice} scoped projection.

GET /api/billing/invoices/{invoiceId}/transactions exposes scoped paginated safe PAYMENT/REFUND history for transactionId discovery (pageNumber1/pageSize20,max100); no provider secret/reference is returned.

Receipt issue/recover từ verified successful PAYMENT đúng invoice; server-generated RC-UUID number, objectKey=null, duplicate10requests/2hosts→1receipt. Không render PDF/object storage.

Refund body refundId/amount/reason; server resolves original successful PAYMENT/currency/provider. REQUESTED→APPROVED|REJECTED→PROCESSING→SUCCEEDED|FAILED; mọi state change có PENDING billing.refund.status_changed.v1. Reserve cả REQUESTED/APPROVED/PROCESSING/SUCCEEDED dưới shared Invoice DB lock để chống concurrent over-refund. Timeout giữ PROCESSING; execute retry không send lần hai; refresh queries BR-refundId order. Success0 mới ghi REFUND transaction; unknown/pending/9000 không refund-success.

MoMo refund API /v2/gateway/api/refund; recovery /v2/gateway/api/refund/query, request HMAC đúng official canonical order. Refund requestId=refundId N; new orderId=BR-refundId N; original transId từ successful PAYMENT; response refund transId→Refund.provider_refund_id và separate REFUND PaymentTransaction. Refund/Query response không có documented signature: fixedHTTPS/defaultTLS+strictcorrelation, không tự thêm HMAC.

Reconciliation là **transaction-query reconciliation**, không bulk settlement/file API. SA tạo batchId/period, tối đa31days/500intents, interval[start,end), theo PaymentIntent.created_at. Reuse MoMo Query, compare identity/amount/success/local record, MATCHED/MISSING_SYSTEM/MISSING_PROVIDER/AMOUNT_MISMATCH. Pending/unknown/HTTP ambiguity giữ OPEN để retry; mismatch NEED_REVIEW, không close/repair mù. MATCHED→CLOSED giữ items; deterministic item ID+DB locks chống duplicate. Không tự settlement/refund trong diagnostic run; refund audit dùng refund GET/refresh riêng.

Protocol checked2026-10-04: [Refund/Query](https://developers.momo.vn/v3/docs/payment/api/payment-api/refund/), [payment Query](https://developers.momo.vn/v3/docs/payment/api/payment-api/query/), [result codes](https://developers.momo.vn/v3/docs/payment/api/result-handling/resultcode/).

## Run / verification

~~~powershell
dotnet restore services/billing-payment-service/BizConnect.BillingPayment.sln
dotnet build services/billing-payment-service/BizConnect.BillingPayment.sln --no-restore
dotnet test services/billing-payment-service/BizConnect.BillingPayment.sln --no-build
$env:ConnectionStrings__DefaultConnection='<EXTERNAL_BILLING_CONNECTION>'
dotnet run --project services/billing-payment-service/src/BizConnect.BillingPayment.API --launch-profile https
~~~

HTTPS https://localhost:5105/swagger; **41 paths/45 operations**. Health200 liveness kể cả DB unavailable; ProductionSwagger404. Docker USERapp/UID1654/HTTP8080, fresh image build/smoke dùng cùng Dockerfile với base .NET official digest đã resolve; floating-tag lookup gặp MCR EOF. Dockerfile production giữ nguyên; xem evidence trong Report5.

Phase7:19 discovered workflows=5Unit+14Integration/System;101 original assertion steps merged, none deleted. API subset10 workflows; broker subset3 counted once. Owned disposable PostgreSQL/Docker; no Internet MoMo. Current fresh results in canonical test source §6; Report5 consolidation deferred Phase8.

**MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE**

Controlled fixtures are not live MoMo/UAT. Company PAID/duplicate E2E and local AMQPS verified; deployed IAM trust, production broker provisioning, Notification/Event/Platform adoption and renewal/proration/refund→Membership policies remain outside this task. No stage/commit/push.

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


## Phase 6 — RabbitMQ delivery

**Billing PostgreSQL Outbox -> Dockerized real RabbitMQ VERIFIED.**
**Billing → RabbitMQ → read-only Company Inbox → Membership ACTIVE VERIFIED; duplicate eventId has no second effect.**

RabbitMQ.Client 7.2.2 chỉ ở Infrastructure; Application dùng IEventTransport. Connection/channel sống lâu, publisher channel được serialize; PostgreSQL `FOR UPDATE SKIP LOCKED` vẫn quyết định claim giữa các instance. Durable topic exchange `bizconnect.events.v1`; routing key=eventType; persistent JSON UTF-8, MessageId=eventId, Type=eventType, Timestamp=occurredAt. Native publisher confirm + mandatory/basic.return phải thành công trước PUBLISHED. Retry giữ UUID; crash sau confirm trước DB commit có thể gửi lại: **at-least-once**, consumer dedup.

Durable topic DLX `bizconnect.dlx.v1`. Company queue `company-membership.billing-events.v1`, DLQ `company-membership.billing-events.dlq.v1`; Company cần bind `billing.invoice.status_changed.v1` trước khi bật Billing publisher. Read-only Company runtime implements the consumer; E2E proves ACTIVE without Company edits. Không có queue phù hợp thì mandatory publish giữ Outbox pending/retry, không silently drop.

Inbox consumer manual ACK: Processed/Duplicate sau commit; Retry chỉ ACK sau durable Inbox commit và worker retry nhận trách nhiệm. Application retry bounded8 attempts/backoff, recover pending/failed sau restart; advisory DB lock + eventId chống duplicate. Lỗi trước durable intake: delayed2s requeue một lần, redelivery tiếp theo vào DLQ. Invalid producer/type/version/envelope bị DLQ, không mutate financial state. Production inbound bindings mặc định trống/tắt, không invent business event. Producer binding dùng RabbitMQ-validated UserId + exact service/type/version; production phải dùng service account riêng, ACL hẹp, không impersonator/admin tag.

Canonical Compose trong worktree Billing: `deploy/docker-compose.yml`, service `rabbitmq`, official `rabbitmq:4.3.4-management` pinned digest `sha256:cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a`. Separate container, healthy diagnostic ping, stable hostname, named `rabbitmq-data` volume. Development AMQP5672 và management15672 chỉ bind loopback; Billing dùng DNS rabbitmq:5672. External-DB override giữ RabbitMQ healthy dependency trên network bizconnect-local. Credentials inject qua external environment/secret manager; `.env.example` không có working broker secret/guest fallback.

Production AMQPS bắt buộc: TLS1.2/1.3, server name/certificate chain/revocation validation; không certificate bypass. Plain AMQP chỉ Development/Testing khi explicitly TlsEnabled=false. Các flag RabbitMQ.Enabled, RabbitMQ.InboxEnabled và Workers.Outbox/Reminder/Reconciliation.Enabled độc lập, mặc định false. Enabled broker thiếu cấu hình/mất kết nối →ready503; /health liveness vẫn200. Không bake secret vào image. Không stage/commit/push.
