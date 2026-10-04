# Billing & Payment — Swagger Test Guide

Phase7 current: production IAM boundary wired against read-only audited public contract; local AMQPS CA/CRL/name validation and Billing Outbox → RabbitMQ → read-only Company Inbox → ACTIVE/duplicate/commit-before-ACK verified. External IAM trust/production broker certificates/ACL still require provisioning; no real MoMo/human UAT claim.

User API: AA adds iamScopeType=TENANT&iamScopeId=<Tenant UUID>; BO uses COMPANY with Company UUID; SA uses PLATFORM and omits iamScopeId (default). Context selector is never authority: live IAM response grants role; Tenant/resource must still match. Swagger user operations expose both selectors; service/IPN exclude them. CUSTOM finance denied because IAM has no Billing delegation catalog; UNIT cannot administer Tenant.

Development: https://localhost:5105/swagger. Fresh inventory **41 paths /45 operations**; /health ngoài Swagger. Unit/API fake credentials chỉ dùng trong automated fixtures, không dùng để đăng nhập runtime.

Billing production IAM adapter wired: RS256 + live GET /api/accounts/me and /api/accounts/me/permissions. External BillingUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem and __IamBaseUrl required. Development contract: issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1. Missing trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; IAM unavailable503 IAM_DEPENDENCY_UNAVAILABLE; invalid/revoked401; forbidden403. No fixture/header bypass.

## Inventory đầy đủ

Prefix `/api/billing` cho các routes bên dưới trừ internal/system. AA=SYSTEM Association Admin @ own Tenant; SA=SYSTEM Super Admin @ Platform. Tenant query/body luôn phải khớp verified scope.

| Method | Route | Cách kiểm tra / kết quả |
|---|---|---|
| GET | /charge-rules?tenantId=... | AA own Tenant; page/filter; foreign403; pageSize>100400 |
| POST | /charge-rules | AA; valid201; invalid400; active interval overlap409 |
| GET | /charge-rules/{id}?tenantId=... | own row200; missing/foreign row404 |
| PUT | /charge-rules/{id}?tenantId=... | future rule200; effective/expired price edit409; identity/status override400 |
| POST | /charge-rules/{id}/activate?tenantId=... | empty body/{}; active overlap409 |
| POST | /charge-rules/{id}/deactivate?tenantId=... | empty body/{}; state updated200 |
| GET | /payment-channels | SA/AA200; exactly MOMO object; BO/CUSTOM403 |
| GET | /tenant-payment-configurations?tenantId=... | AA own scope; paged; no secret reference/value |
| POST | /tenant-payment-configurations | valid201 INACTIVE/non-default; invalid400; wrong channel409 |
| GET | /tenant-payment-configurations/{id}?tenantId=... | own200; missing404 |
| PUT | /tenant-payment-configurations/{id}?tenantId=... | metadata200; null/omitted preserves pointer; clear flag removes |
| POST | /tenant-payment-configurations/{id}/activate?tenantId=... |200; canonical channel must active |
| POST | /tenant-payment-configurations/{id}/deactivate?tenantId=... |200; clears default |
| POST | /tenant-payment-configurations/{id}/default?tenantId=... | active config200; inactive409; atomic default switch |
| GET | /invoices | SA global/AA own; filter/page; BO/CUSTOM403 |
| GET | /invoices/{id} | invoice/lines/history; scope404/403 |
| GET | /invoices/by-source/{sourceType}/{sourceId}?tenantId=... | user boundary; source enum invalid400; none404; duplicate legacy source409 |
| POST | /invoices/{id}/issue?tenantId=... | AA DRAFT→ISSUED, version required; invalid state/stale409 |
| POST | /invoices/{id}/void?tenantId=... | AA unpaid allowed state→VOID; paid/stale409 |
| POST | /invoices/{id}/mark-overdue?tenantId=... | AA ISSUED and dueAt<now→OVERDUE; otherwise409 |
| GET | /api/internal/billing/membership-fee-policy?tenantId=...&membershipTierId=... | Company + billing.membership-fee.policy.read; 0rule200 false,1rule200 true,>1rule409; only3responsefields |
| POST | /api/internal/billing/membership-fee-invoices | Company + create permission;201 new/200 equivalent/409 conflict/422 missing rule |
| GET | /api/internal/billing/membership-fee-invoices/by-source/{sourceId}?tenantId=... | Company + read permission; same service boundary; own authorized context200; none404 |
| POST | /invoices/{invoiceId}/payment-intents | verified payer; only clientRequestId;200 intent/launch; no money settlement |
| GET | /payment-intents/{id} | payer or scoped admin reader;200 intent+invoice payment projection; foreign403/missing404 |
| POST | /payment-intents/{id}/refresh | payer; no body; signed server Query, safe authoritative status |
| POST | /momo/ipn | no user Bearer; signed provider JSON;204 accepted/duplicate; signature401, mismatched facts409, malformed400, unknown404 |
| GET | /api/system/info | public service metadata200 |

## Request bodies

ChargeRule POST:

~~~json
{"tenantId":"<UUID>","chargeType":"MEMBERSHIP_FEE","sourceRefId":"<TIER_UUID>","amount":500000,"currency":"VND","billingCycle":"YEARLY","effectiveFrom":"2030-01-01T00:00:00Z","effectiveTo":null}
~~~

PUT rule: `{"amount":600000,"currency":"VND","effectiveTo":null}`. Amount>0/max2decimal; future/end>from; [from,to), null infinity. Begun price immutable.

Tenant config POST:

~~~json
{"tenantId":"<UUID>","paymentChannelId":"<CANONICAL_MOMO_UUID>","destinationType":"MERCHANT_ACCOUNT","destinationReference":"<MERCHANT_CODE>","secretReference":"env://billing/momo/merchant","verificationMethod":"WEBHOOK"}
~~~

PUT: destinationReference,verificationMethod,secretReference optional,clearSecretReference optional. No credential value; reference scheme secret/vault/env. clear+replacement400. Response chỉ secretReferenceConfigured. Activate rồi default; ACTIVE không có nghĩa MoMo verified.

Internal invoice POST:

~~~json
{"membershipFeeObligationId":"<OBLIGATION_UUID>","tenantId":"<TENANT_UUID>","companyId":"<COMPANY_UUID>","membershipTierId":"<TIER_UUID>","dueAt":"2030-01-15T00:00:00Z"}
~~~

Amount/currency lấy ChargeRule server; retry so original snapshot (tenant/company/tier/due). SourceId là obligation UUID mỗi kỳ. InvoiceResultV1: invoiceId,invoiceNumber,tenantId,sourceType,sourceId,payerType,payerId,payeeType,payeeId,currency,subtotal,totalAmount,paidAmount,status,issuedAt,dueAt,version. Recovery internal GET chỉ MEMBERSHIP_FEE; Company không được quyền user read/actions.

Invoice action: `{"version":0,"reason":"<optional>"}`. Không status/amount overrides, PATCH paid hay generic draft creator.

PaymentIntent:

~~~json
{"clientRequestId":"<NEW_UUID>"}
~~~

Dùng cùng UUID khi retry cùng invoice; khác invoice409. Không gửi amount/currency/provider/payer/payee/source/callback/secret. Server lấy remaining; VND integer1.000–50.000.000; eligible ISSUED/OVERDUE/PARTIALLY_PAID. DRAFT/VOID/PAID/REFUNDED409. Missing destination/channel/credential422 trước provider network.

200 response: `{"intent":{paymentIntentId,invoiceId,clientRequestId,requestedAmount,currency,status,providerReference,createdAt,updatedAt},"payUrl":"<verified initial launch URL or null>"}`. Retry trả cùng intent, URL không persisted/reissued. Initial accepted Create=PENDING, invoice chưa paid. Poll GET; cần recovery thì POST refresh. Không đánh dấu paid từ payUrl/redirect.


GET payment-intent trả {"intent":{...},"invoice":{"invoiceId":"<UUID>","status":"ISSUED|PARTIALLY_PAID|PAID|...","currency":"VND","totalAmount":500000,"paidAmount":0,"remainingAmount":500000,"paidAt":null,"version":0}}. Projection đọc cùng committed transaction snapshot và payer/admin scope; không mở quyền quản trị invoice cho BO. Refresh trả flat intent DTO. Verified pending Query1000/7000/7002 chuyển CREATED→PENDING, không ghi tiền.
IPN dùng actual MoMo signed fields: partnerCode,orderId,requestId,amount,transId,resultCode,responseTime,orderInfo,orderType,payType,extraData,message,signature. Values/signature phải do MoMo hoặc controlled fixture tạo; không nhập một chữ ký giả rồi mong settlement. requestId=clientRequestId N; orderId=BP-intentId N; amount phải khớp intent; orderInfo=`Billing invoice <invoiceId N>`; orderType=momo_wallet; extraData empty. Optional provider fields không được persisted. Duplicate JSON names reject. Currency nếu supplied phải VND.

## Outcome checks

Create/IPN/Query signing theo [official Create/IPN](https://developers.momo.vn/v3/docs/payment/api/wallet/onetime/) và [Query](https://developers.momo.vn/v3/docs/payment/api/payment-api/query/). Create response HMAC-verified; Query response không có documented signature, kiểm tra fixed HTTPS endpoint + partner/order/query requestId/amount. Query requestId mới mỗi query, orderId giữ nguyên.

0 hoặc9000 trong autoCapture one-step là accepted success; final failure→FAILED; pending/unknown không settlement. IPN duplicate204 không duplicate financial rows. One transaction: successful PAYMENT,allocation,SUCCEEDED,paidAmount,provider history,PARTIALLY_PAID/PAID,PENDING status outbox. current API không nhận tùy ý partial amount; regression partial dùng persisted legacy attempt fixture khớp signed amount.

400 malformed/mass assignment;401 unauthenticated/invalid IPN HMAC;403 scope;404 missing;409 conflict/replay/closed/overpay;422 configuration/unsupported VND amount;502 provider unavailable/malformed/signature/correlation;503 timeout/unconfigured trust/DB. Response chỉ stable code/traceId, không raw provider errors/secrets.

Normal tests dùng controlled HTTP, không live MoMo transaction. Runtime end-user adapter và deployment keys/credentials phải được cấu hình trước manual workflow. Phase 5 Receipt/Refund/on-demand reconciliation routes are documented below; RabbitMQ Outbox/Inbox đã verified qua broker Docker thật; live Company consumer còn chờ Phase 6.

## Phase 5 — Receipt / Refund / Reconciliation

Runtime IAM adapter wired; controlled API tests verify it. Manual Swagger needs external trust and real IAM login, no fixture/header bypass.

Prefix /api/billing; tất cả routes Phase5 require Bearer:

| Method / route | Test nhanh / expected |
|---|---|
|GET /invoices/{invoiceId}/transactions?pageNumber=1&pageSize=20|Payer/admin scoped safe history;use paymentTransactionId for Receipt/Refund;pageSize1–100,invalid400;foreign403|
|POST /invoices/{invoiceId}/transactions/{transactionId}/receipt|Verified successful PAYMENT đúng invoice→200 receipt;retry→cùng ID;pending/failed/uncollected422;foreign correlation409;foreign user403|
|GET /receipts/{id}|Payer/SA/scoped AA→200;missing404;foreign403|
|GET /invoices/{invoiceId}/receipts|Cùng read scope→array;không secret|
|POST /invoices/{invoiceId}/transactions/{transactionId}/refunds|AA own Association/SA Platform source→REQUESTED;BO/CUSTOM/foreign/SA-on-Association403|
|GET /refunds/{id}|Verified payer/admin scope→safe DTO;missing404|
|GET /invoices/{invoiceId}/refunds|Scoped invoice history→array|
|POST /refunds/{id}/approve|REQUESTED→APPROVED;repeatsame200;illegaltransition409|
|POST /refunds/{id}/reject|REQUESTED→REJECTED;repeat200;reservation released;history retained|
|POST /refunds/{id}/execute|APPROVED→PROCESSING→verifiedSUCCEEDED/FAILED;repeatPROCESSING returns same, không resend|
|POST /refunds/{id}/refresh|PROCESSING→officialrefundQuery;terminal returns current;unknown/pending giữPROCESSING|
|POST /reconciliations|SAPlatformonly;bodybatchId/period;querydiagnostics→MATCHED/NEED_REVIEW;unknownproviderstate422/batchOPEN|
|GET /reconciliations/{id}|SAPlatform→batch+items;missing404|
|POST /reconciliations/{id}/run|ResumeOPEN;duplicate không duplicate items/financial rows|
|POST /reconciliations/{id}/close|MATCHED→CLOSED;repeat200;NEED_REVIEW/OPEN409;items preserved|

Refund body:
~~~json
{"refundId":"<UUID>","amount":200000,"reason":"Customer refund request"}
~~~
amount VND integer1000–50000000;0/negative/fraction/missingreason400;exceed available/reserved409. Không currency/provider/status/orderId/secret overrides. Same refundId equivalent retry200;conflicting reuse409. Successful partial giữ invoicePAID/PARTIALLY_PAID; full collected refund→REFUNDED. paidAmount giữ gross collection, Receipt không thay đổi.

Reconciliation body:
~~~json
{"batchId":"<UUID>","periodStart":"2026-10-04T00:00:00Z","periodEnd":"2026-10-05T00:00:00Z"}
~~~
[start,end),start<end,max31days/500PaymentIntents;invalidperiod400,too-large422;conflictingbatchId409;providerfieldoverride400. Records selected theo intent.createdAt, chỉMOMO. MATCHED compare identity/amount/success;AMOUNT_MISMATCH/MISSING_SYSTEM/MISSING_PROVIDER→NEED_REVIEW. Không tự sửa dữ liệu, không bulk statement import, không refund-state reconciliation trong payment-query batch. Refund recovery dùng route riêng.

API errors:400invalid,401anonymous,403scope,404missing,409conflict,422configuration/business/unresolved,502providerHTTP/JSON/correlation,503trust/timeout. Không raw provider exception/credential/signature. Query response negative thiếu fields/correlation không được đoán: safe502 vàbatchOPEN.

**MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE**. Controlled HTTP fixtures chỉ chứng minh protocol/application behavior.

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


## Phase 6 — operations và health

RabbitMQ được phê duyệt và verified qua real Docker tests; không thêm public publish/consume API. Swagger Development vẫn **41 paths /45 operations**, Production UI/JSON404. Manual admin needs external IAM trust; absent config503; không dùng test handles/header role bypass.

|Method|Route|Kiểm tra / kết quả|
|---|---|---|
|POST|/api/billing/operations/outbox/{eventId}/retry|Verified SA@PLATFORM; FAILED + valid supported v1 →204, PENDING/retry0/sameUUID. Pending/published409; missing404; poison409. Không mark-PUBLISHED API.|
|POST|/api/billing/operations/inbox/{eventId}/retry|Verified SA@PLATFORM; FAILED + exactly one registered handler →204. Current production chưa có inbound handler →409 INBOX_NOT_RECOVERABLE; missing404. Enabled Inbox worker retry durable row theo binding đã xác minh.|
|GET|/health|200 độc lập DB/broker; không proof-of-payment. Ngoài Swagger.|
|GET|/health/ready|DB reachable và broker disabled→200; RabbitMQ.Enabled/InboxEnabled/Outbox.Enabled required nhưng unavailable/invalid→503; reconnect→200. Ngoài Swagger.|

Recovery anonymous401, AA/BO/CUSTOM/UNIT403, unconfigured real identity503. Broker correctness kiểm tra bằng **internal application ports + real PostgreSQL/RabbitMQ**, không browser. Native confirm/mandatory unroutable, outage/restart, concurrent publishers, same-event duplicate/transactional manualACK/DLQ đã có automated evidence. Company PAID/duplicate E2E verified; reminder TRIGGERED không chứng minh gửi email.
