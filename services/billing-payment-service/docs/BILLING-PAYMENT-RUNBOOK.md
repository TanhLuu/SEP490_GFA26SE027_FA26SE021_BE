# Billing & Payment — Runbook

Phase7 current: production IAM boundary wired against read-only audited public contract; local AMQPS CA/CRL/name validation and Billing Outbox → RabbitMQ → read-only Company Inbox → ACTIVE/duplicate/commit-before-ACK verified. External IAM trust/production broker certificates/ACL still require provisioning; no real MoMo/human UAT claim.

User API: AA adds iamScopeType=TENANT&iamScopeId=<Tenant UUID>; BO uses COMPANY with Company UUID; SA uses PLATFORM and omits iamScopeId (default). Context selector is never authority: live IAM response grants role; Tenant/resource must still match. Swagger user operations expose both selectors; service/IPN exclude them. CUSTOM finance denied because IAM has no Billing delegation catalog; UNIT cannot administer Tenant.

Worktree: E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE_BillingPayment; branch feature/implementation_BillingPaymentService. Chỉ Billing được thay đổi. Company branch/state/hash được giữ nguyên; không stage/commit/push.

## 1. Build / tests

~~~powershell
dotnet restore services/billing-payment-service/BizConnect.BillingPayment.sln
dotnet build services/billing-payment-service/BizConnect.BillingPayment.sln --no-restore
dotnet test services/billing-payment-service/BizConnect.BillingPayment.sln --no-build --logger trx
~~~

Phase7:19 discovered workflows=5Unit+14Integration/System;101 original assertion steps merged, none deleted. API subset10 workflows; broker subset3 counted once. Owned disposable PostgreSQL/Docker; no Internet MoMo. Current fresh results in canonical test source §6; Report5 consolidation deferred Phase8.

## 2. Database / migration

Deployment DB billing_payment_db, role billing_payment_user; external connection override scaffold Development placeholder. Không dùng shared service DB. Một initial migration `20261003152741_InitialBillingPaymentSchema`.

~~~powershell
$env:ConnectionStrings__DefaultConnection='<EXTERNAL_BILLING_CONNECTION>'
dotnet ef database update --project services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure --startup-project services/billing-payment-service/src/BizConnect.BillingPayment.API
dotnet ef migrations has-pending-model-changes --project services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure --startup-project services/billing-payment-service/src/BizConnect.BillingPayment.API
~~~

Dùng dotnet-ef8.0.11 phù hợp EF package. Không generate migration2. Phase4 đã migrate owned disposable billing_phase4_runtime với billing_payment_user NOSUPERUSER/NOCREATEDB/NOCREATEROLE:PG18.4,17tables164columns1migration17RESTRICTFK40CHECK; regression tests cũng rollback/reapply một migration. No external FK/model drift.

## 3. Local HTTPS / health

~~~powershell
dotnet run --project services/billing-payment-service/src/BizConnect.BillingPayment.API --launch-profile https
~~~

https://localhost:5105/health, /swagger, /swagger/v1/swagger.json. Default TLS trust, không -k/cert bypass. Fresh200/200/200,41paths45operations. /health chỉ liveness, vẫn200 khi DB unavailable/MoMo outage; /health/ready là readiness DB + broker khi Outbox enabled. Production Swagger404.

Development seed off mặc định; enable chỉ DevelopmentSeed__Enabled=true với Development và migrated DB. Create-missing,non-destructive,concurrency-safe;1channel2rules1inactive config. IDs:
channel51050000-0000-0000-0000-000000000001;
Tenant...001001;Tier...002001;Event...003001;
Membership rule...004001;Event rule...004002;Config...005001.
Seed merchant dev-momo-merchant-not-real/reference secret://development/non-resolving/momo không có credential; không thanh toán bằng seed.

## 4. Exact Company service trust contract

Billing không phát token và không chứa private key. Provision public verification key externally:

- BillingServiceAuthentication__Issuer: exact trusted issuer URI/identifier.
- BillingServiceAuthentication__KeyId: trusted public key kid.
- BillingServiceAuthentication__PublicKeyPem: RSA SubjectPublicKeyInfo PUBLIC KEY PEM (≥2048bit), secret manager/environment. Không private PEM/PFX ở Billing.
- audience fixed billing-payment-service; RS256 only, typ JWT, đúng kid; token TTL≤300seconds, clock skew15seconds.
- signed payload: iss, aud, sub=company-membership-service, service=company-membership-service, iat=nbf Unix seconds, exp>iat, UUID jti, scope space-delimited. Optional tenant_id UUID restricts all membership operations.
- POST internal membership invoice requires billing.membership-fee.create.
- GET internal membership-fee-invoices/by-source/{sourceId}?tenantId=... requires billing.membership-fee.read.
- Role/end-user tokens không thành service authority; wrong service/scope/tenant403; invalid signature/issuer/audience/lifetime/alg/kid401; missing/invalid verification config503.

Company Phase 5 đã có production RS256 signer/client và recovery calls qua audit read-only. Deployment phải provision external trust/key/issuer và giữ private key phía caller. Company source/hash không thay đổi; service JWT không đưa vào FE; jti không có durable auth replay table, short TTL + business idempotency.

Billing production IAM adapter wired: RS256 + live GET /api/accounts/me and /api/accounts/me/permissions. External BillingUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem and __IamBaseUrl required. Development contract: issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1. Missing trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; IAM unavailable503 IAM_DEPENDENCY_UNAVAILABLE; invalid/revoked401; forbidden403. No fixture/header bypass.

## 5. MoMo runtime configuration / secrets

Operational MoMo values cấu hình ngoài source/image/log/docs:
MoMo__Environment=Sandbox|Production;
MoMo__RedirectUrl và MoMo__IpnUrl là absolute HTTPS, không userinfo/control chars; IPN URL không query/fragment;
MoMo__PlatformMerchantReference,MoMo__PlatformSecretReference chỉ Platform destination references.

Tenant config DB chứa merchant partnerCode + opaque secretReference URI; active/default/canonical channel required khi initiate. Secret resolver exact-matches external MoMoCredentials entries:
MoMoCredentials__<ENTRY>__Reference,
MoMoCredentials__<ENTRY>__AccessKey,
MoMoCredentials__<ENTRY>__SecretKey.
Không ghi credential value vào Markdown/appsettings/source/env tracked. Provider keys chỉ ở memory khi HTTP signing/IPN verification; no raw signing input/protocol logs.

Fixed Sandbox https://test-payment.momo.vn; Production https://payment.momo.vn. Create /v2/gateway/api/create captureWallet,autoCapture=true,extraData empty; Query /v2/gateway/api/query. HttpClient30s/CT,normal certificate/hostname checks, redirects disabled, response bounded64KiB. No generic endpoint override.

[Official Create/IPN](https://developers.momo.vn/v3/docs/payment/api/wallet/onetime/), [Query](https://developers.momo.vn/v3/docs/payment/api/payment-api/query/), [result handling](https://developers.momo.vn/v3/docs/payment/api/result-handling/resultcode/) verified2026-10-04. Query response has no documented signature; trust normal TLS to fixed endpoint plus exact request/order/partner/amount matching. Create response/IPN HMAC are verified constant-time.

## 6. Recovery / settlement inspection

CREATED persists before external Create; uncertain timeout/network response không success. Retry original clientRequestId returns same intent, no second Create. Refresh signed Query for known order. Browser redirect chỉ UX, không financial write API.

requestId=clientRequestId UUID N;orderId=BP-paymentIntentId UUID N;transId=provider_transaction_id decimal string.
IPN event identity=SHA256(partnerCode:orderId:transId:resultCode), không random dedup identity. Audit payload chỉ OrderId/TransId/ResultCode/Amount; no signature/raw response/accessKey/secretKey.
0/9000 success chỉ auto-capture one-step; terminal failure code allowlist từ official docs; pending/unknown không ghi successful money.

Successful transaction+allocation+intent+Invoice paidAmount/status/history+outbox cùngDBtransaction. paidAmount=sum successful PAYMENT allocations; ≤total,paidAt only full. Advisory locks request→invoice→provider transaction; generic invoice actions dùng cùng invoice lock. No automatic durable worker/retry, no process-only financial idempotency.

~~~sql
SELECT invoice_id,source_type,source_id,total_amount,paid_amount,status,paid_at,version FROM "Invoice";
SELECT payment_intent_id,invoice_id,client_request_id,requested_amount,status,provider_reference FROM "PaymentIntent";
SELECT payment_transaction_id,payment_intent_id,provider_transaction_id,amount,status,occurred_at,verified_at FROM "PaymentTransaction";
SELECT invoice_id,payment_transaction_id,allocated_amount FROM "PaymentAllocation";
SELECT provider_event_id,signature_valid,status,payload FROM "PaymentWebhookEvent";
SELECT invoice_id,from_status,to_status,changed_by_type,changed_at FROM "InvoiceStatusHistory";
SELECT event_id,event_type,payload_version,status,published_at FROM "OutboxMessage";
~~~

No hard deletes/financial overwrite. Config destination must match intent snapshot; don't replace old merchant/reference/key before existing attempts finish. Old-key rotation retention/operator recovery needs later deployment policy; fail closed if snapshot no longer resolvable.

## 7. Docker / evidence / limits

~~~powershell
docker build -f services/billing-payment-service/Dockerfile -t bizconnect-billing-payment .
docker run --rm --env-file '<LOCAL_IGNORED_ENV_FILE>' -p 127.0.0.1:5105:8080 bizconnect-billing-payment
~~~

Chạy riêng Docker HTTP5105 và local HTTPS5105 để tránh collision. USER app UID1654,HTTP8080. Fresh health200,ProductionSwagger404,internalanonymous401,unconfiguredservice/userBearer503.

Floating8.0 MCR metadata EOF; cached official SDK/ASP.NET digests diagnostic build/publish/smoke PASS. Production Dockerfile unchanged; no claim current registry/tag freshness.

Evidence ignored under .artifacts/billing-payment/phase5-1: baseline/final TRX, restore/build/EF logs, database/HTTPS/Swagger/Docker result JSON, preservation/source scan. [Master source](testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md) embeds current facts/test mappings for Report5, không yêu cầu ignored evidence để hiểu kết quả.

MoMo Sandbox/Production chưa verified; runtime user trust must be provisioned externally. RabbitMQ delivery đã verified; production AMQPS deployment needs separate provisioning; controlled TLS and Company E2E verified; core workers đã có nhưng mặc định tắt. Không stage/commit/push.

## 8. Phase 5 — external configuration / controlled operations

Trust verification material: BillingServiceAuthentication__Issuer (nonsecret exact trusted issuer),
BillingServiceAuthentication__KeyId (nonsecret identifier), BillingServiceAuthentication__PublicKeyPem (public verification material). Audiencefixedbilling-payment-service,servicecompany-membership-service,scopebilling.membership-fee.create/read or dedicated billing.membership-fee.policy.read;RSA2048+/RS256/typJWT/TTL300s/skew15s. Không private key ở Billing. One active accepted key: provision caller key,coordinate issuer/caller deployment,update kid+public key together;old kid rejected immediately,no overlap grace. Configuration read mỗi verify; external config provider phải reload hoặc redeploy theo deployment plumbing. Ephemeral RSA test keys không dùng production. Missing/badtrust503,token401,scope403.

Nonsecret MoMo keys: MoMo__Environment=Sandbox|Production; MoMo__RedirectUrl/MoMo__IpnUrl HTTPS callbacks; PlatformMerchantReference merchant ID. Secret-reference keys: MoMo__PlatformSecretReference,MoMoCredentials__<ENTRY>__Reference;Tenant.secret_reference persisted opaque pointer. Secret values: MoMoCredentials__<ENTRY>__AccessKey/SecretKey. Inject bằng environment/externalsecretstore;không echo/configdump/envfiletracked. Lookup exactcase;duplicate/missing/empty/controlchar/oversizedvalue422 MOMO_CREDENTIAL_NOT_CONFIGURED. Giữ references và merchant keys cũ để recovery existing intent/refund; đổi destination khác snapshot bị từ chối. Không tạo fake Platform Tenant.

First GET /api/billing/invoices/{invoiceId}/transactions (scoped,default page1/20,max100) to discover eligible local transaction IDs;safe DTO exposes no provider credential/reference.

Receipt: issue servermetadata từ successfulPAYMENT;RC-UUID number,objectKeyNULL,requestretry recovers receipt. Payer/authorized reader có thể issue/get;không PDF/storage prerequisite. DRAFT/ISSUED/OVERDUE without collection/pending/failed/foreign transaction khôngissue.

Refund sequence: AAownAssociation hoặcSAPlatform source;POSTrequest→approve hoặcreject→execute. Stable refundId; requestId=UUID N,orderId=BR-UUID N,originaltransId frompayment. Reserve pending requests dướiinvoiceadvisorylock. No second Execute for PROCESSING. Timeout/malformed/correlation keepsPROCESSING;POSTrefresh gọi /v2/gateway/api/refund/query newqueryrequestID,stableBRorder. Response onlysuccess0;1080/1081/1088 and documentedfinal failures→FAILED;unknown/pending/9000 khôngsuccess. Failure retry asnewrefund chỉsau verifiedterminalfailure;uncertain khôngđổiidentity.

Receipt preserved; originalPAYMENT/allocation/paidAmount/paidAt khôngrewrite. Refundsuccess atomic Refund+separateREFUNDtransaction+refundOutbox;fullcollected→InvoiceREFUNDED+history+existinginvoiceOutbox. OutboxPENDING sau financial commit; publisher port chỉ mark PUBLISHED sau native transport acknowledgement. Default unconfigured transport không publish. Reject/approve/processing/final transitions cũng có refundv1events.

Reconciliation: SAPlatformonly globaldiagnostic;POSTbatchId/period,max31days500intents,interval[start,end) intent.createdAt;runresumesOPEN,GETitems,closeMATCHEDonly. VerifiedpaymentQuery comparesidentity/amount/state;pending/unknown/network keepsOPEN,negativeinsufficientfields502 neverinventMISSING_PROVIDER. NEED_REVIEW doesnotcloseorrepair;no scheduledworker/providerbulkAPI. Financialsettlement untouched;refundstatususesrefundrefresh separately.

Optional Sandbox prerequisites: externallyprovided sandboxmerchantcredentials,approvedsafeSDK/wallet test flow,HTTPS callbacks,valid sandboxpaidtransaction before refund,verifiedruntimeuser/calleridentity where APIrequires. Không production-money;khôngmanufacturepayment orwriteproviderstatus. Chỉ lưu sanitizedoperation/date/result,khôngrawrequest/credential. Current **MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE**;no environmentMoMo/trust values found atpreflight (only key names inspected).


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


## Phase 6 — RabbitMQ vận hành

Package production RabbitMQ.Client7.2.2; tests Testcontainers.RabbitMq4.15.0. [Official .NET guide](https://www.rabbitmq.com/client-libraries/dotnet-api-guide), [validated UserId](https://www.rabbitmq.com/docs/validated-user-id). Native confirm tracking + mandatory/basic.return, persistent JSON UTF-8, routing=eventType, MessageId=eventUUID. Database claim SKIP LOCKED; retry giữ UUID; at-least-once, không distributed exactly-once.

### External configuration

Inject ngoài source: RabbitMQ__Enabled, HostName, Port, VirtualHost, UserName, Password, TlsEnabled, TlsServerName, ConnectionName, TimeoutSeconds(1–60), RecoverySeconds(1–60). Defaults Enabled=false, TLS=true, port5671, timeout5/recovery5; host/vhost/user/password/server name không có working fallback. **Production AMQPS**, TLS1.2/1.3/default certificate+hostname+revocation verification. Plain AMQP chỉ Development/Testing khi explicitly false. Không URI secret, guest/guest hoặc protocol transcript logging.

Production provision external broker service account riêng cho producer, hẹp vhost/exchange/topic ACL; không administrator/impersonator tag. Inbound binding phải map exact EventType, PayloadVersion, ProducerService, AuthenticatedUser. Broker validates BasicProperties.UserId; body/headers/tenant tự khai không đủ authority. Controlled AMQPS chain/name/revocation and scoped ACL verified; real production deployment still unverified.

### Canonical Development Compose

Trong Billing worktree inject RABBITMQ_DEFAULT_USER/PASS externally (không điền secret vào Markdown); RABBITMQ_VHOST=bizconnect. `deploy/.env.example` chỉ tên flag/blank credentials; local .env ignored. Bootstrap account chỉ dành Development, không thay provision Production account/ACL.

~~~powershell
docker compose -f deploy/docker-compose.yml config --quiet
docker compose -f deploy/docker-compose.yml up -d postgres rabbitmq
# Apply frozen Billing migration using external billing_payment_user connection before enabling worker.
docker compose -f deploy/docker-compose.yml up -d --build billing-payment-service
# Existing postgres-pgvector: add -f deploy/docker-compose.external.yml; shared network bizconnect-local.
~~~

Official RabbitMQ4.3.4-management pinned digest cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a; healthcheck rabbitmq-diagnostics -q ping. Stable hostname rabbitmq, named rabbitmq-data volume (do not remove real deployment data). Development AMQP5672/management15672 exposed127.0.0.1; production broker/management belongs external secured infrastructure. Billing Docker USERapp UID1654 HTTP8080, no broker server inside image. External override preserves rabbitmq healthy depends_on.

Transport + Workers.Outbox/Reminder/Reconciliation.Enabled defaultfalse; independent flags. Inbox uses RabbitMQ.InboxEnabled=false and empty bindings until an actual inbound contract exists. Enabling transport does not enable workers. Compose BILLING_RABBITMQ_ENABLED/BILLING_OUTBOX_ENABLED map explicit flags. Outbox batch1–100, poll1–300sec, timeout1–60sec, bounded retry attempts1–30/base1–60/max≤3600; defaults batch20/poll5/timeout15/attempt8/base2/max300. Required broker outage gives ready503/live200, automatically recover ready200. No SMTP/network check in liveness.

### Topology, ACK and recovery

Durable topic bizconnect.events.v1 and bizconnect.dlx.v1. Future Company durable queue company-membership.billing-events.v1 /DLQ company-membership.billing-events.dlq.v1; Company Phase6 must declare/bind billing.invoice.status_changed.v1 before Billing publisher is enabled. Current task creates only isolated test queues, no production Company consumer. Without matching binding mandatory publish is rejected and Outbox retries.

Consumer prefetch1/manualACK, serial callback, bounded payload70000bytes. Exact UUID/MessageId/type/routing/version/verified producer required. ACK after Inbox transaction Processed/Duplicate, or committed Retry when local Inbox retry owns the event. Durable local retry handles pending/failed due rows (bounded20 per binding), exponential8-attempt limit, survives adapter restart. Cross-instance advisory DB lock prevents duplicate handler mutation. Before durable intake: wait2sec, NACK requeue once; subsequent redelivery rejected into durable DLQ, inspect/recover operationally. Poison/unknown contract →DLQ, no financial mutation. After durable terminal handler failure, safe FAILED Inbox is inspectable, no broker hot loop. Recovery API only SA; no arbitrary replay/mark-published.

Reminder existing approved rules unchanged: SCHEDULED/due + positive outstanding ISSUED/OVERDUE/PARTIALLY_PAID; no DRAFT/PAID/VOID/REFUNDED or zero balance. One due_at-anchored OVERDUE occurrence, deterministic eventID; TRIGGERED+Outbox commit atomic, no Notification/SMTP integration.

Reconciliation still Phase5 algorithm with UTC grid/window, deterministic batchID, PostgreSQL non-pooled session lock510506001. Retry unfinished scheduled OPEN before next window; scans100 oldest OPEN rows, large manual backlog needs operator review. Does not take over manual batches, catch up every missed period, auto-repair financial mismatch or route reconciliation through broker.

### Verification and limits

~~~powershell
dotnet restore services/billing-payment-service/BizConnect.BillingPayment.sln
dotnet build services/billing-payment-service/BizConnect.BillingPayment.sln --no-restore
dotnet test services/billing-payment-service/BizConnect.BillingPayment.sln --no-build
# EF8 tool: migrations has-pending-model-changes; Infrastructure project/API startup.
~~~

Docker required. Tests own disposable PostgreSQL/RabbitMQ, ephemeral broker credential, exact official4.3.4 image; never use deployment credentials. When Ryuk cannot be pulled, TESTCONTAINERS_RYUK_DISABLED=true may be set for test process; fixture still explicitly disposes its owned container in success/failure, no skipped broker tests. Do not delete shared postgres-pgvector/other developer resources.


## Phase7 — trust, least privilege and compact suite

IAM audit: local feature/implementation_IAMService at2c55962; no source/db writes. RS256/public RSA SPKI≥2048bit, exact external issuer/audience/kid; no JWKS endpoint discovered. UUID sub/sid/sst/jti, iat=nbf Unix seconds, exp; no role/Tenant/Company token claims. Local crypto/lifetime checks precede live profile/session/scoped-permission calls. IAM validates ACTIVE/verified account, stamp, session/device expiry/revocation, MFA. No authority cache.

Externally inject BillingUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem, __IamBaseUrl (HTTPS root/no userinfo/query/fragment). PUBLIC KEY only. HTTP5sec/max262144bytes/no redirects/default TLS/Authorization redaction. Rotate accepted public key and kid together; old key immediately refused, no invented overlap/JWKS.

Publisher runtime needs no admin/management/impersonator tags. Its vhost configure regex ^(bizconnect\.events\.v1|bizconnect\.dlx\.v1)$; write ^bizconnect\.events\.v1$; read ^$. Topic write ^billing\.(invoice\.status_changed|refund\.status_changed|payment_reminder\.due)\.v1$; publisher topic read ^$. Bootstrap administration separate.

Optional Billing Inbox: extend configure to exact Inbox/DLQ queues, write to queues for bindings and DLX for dead-letter declaration, read to queues and source exchanges for bindings. No wildcard across services. Production Inbox/handlers disabled pending actual inbound contract. [Permission table](https://www.rabbitmq.com/docs/access-control).

Controlled R3: ephemeral CA/leaf/signed CRL/loopback CRL endpoint; default chain/name/revocation enabled. Wrong CA/name must fail TLS, not merely TCP; production plain-AMQP refused. Temporary current-user CA trust removed in finally, along with private files/container. No certificate validation callback. [CRL builder](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.x509certificates.certificaterevocationlistbuilder?view=net-8.0).

Suite prerequisites: Docker, PostgreSQL18/RabbitMQ4.3.4 images; current bizconnect-billing-phase7:20261004; previous Billing phase6 image alias; read-only built Company Phase6 binaries/image bizconnect-company-phase6-rabbitmq:20261004. R3 uses that existing E2E harness from sibling worktree (BILLING_COMPANY_READONLY_ROOT override), copies into ignored Billing artifacts, owns disposable data and restores old image alias. Never builds/writes Company; no cross-service ProjectReference. Nested E2E evidence belongs to R3, not another Billing discovery.

~~~powershell
docker build -f services/billing-payment-service/Dockerfile -t bizconnect-billing-phase7:20261004 .
dotnet restore services/billing-payment-service/BizConnect.BillingPayment.sln
dotnet build services/billing-payment-service/BizConnect.BillingPayment.sln --no-restore
dotnet test services/billing-payment-service/BizConnect.BillingPayment.sln --no-build --logger trx
~~~

This machine: uncached Ryuk pull failed; externally set TESTCONTAINERS_RYUK_DISABLED=true with explicit fixture cleanup. No filter/skip in final full suite. Docker build uses resolved official cached SDK/ASP.NET digests when floating-tag metadata unavailable.

Coverage: U1 lifecycle;U2 rules/config;U3 user/service JWT+MoMo crypto/HTTP;U4 refund/reconciliation;U5 delivery/reminder. I1 schema;I2 config/service/policy;I3 source idempotency;I4 invoice/auth;I5 create/query;I6 settlement;I7 PG settlement races/replay;I8 receipts/live-IAM boundary;I9 refund;I10 over-refund races;I11 reconciliation/reminders/health/recovery;R1 confirms/Inbox;R2 outage/claims/replay;R3 AMQPS+Company E2E.101 original methods retained as assertion steps; ignored phase7/test-inventory.json maps each prior discovery.

FINAL REPORT 5 CONSOLIDATION DEFERRED TO BILLING PHASE 8

No new formal cases/extra Phase7 Markdown. Phase8 finalizes the single canonical test source; §6 updated minimally. MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE.
