# Billing & Payment — Runbook

Run only in the intended Billing worktree/branch;Company and IAM remain read-only. Do not recreate shared/public databases. Current model17tables/164columns/1migration/17RESTRICTFKs/40CHECKs. Use billing_payment_user application identity,not permanent postgres administrator.

## Local HTTPS and model

Supply ConnectionStrings__DefaultConnection externally without printing its value. Ensure the local ASP.NET certificate is trusted through the normal developer certificate procedure. launch profile https serves https://localhost:5105/swagger;no certificate-validation bypass.

```powershell
dotnet restore services/billing-payment-service/BizConnect.BillingPayment.sln
dotnet build services/billing-payment-service/BizConnect.BillingPayment.sln --no-restore
dotnet test services/billing-payment-service/BizConnect.BillingPayment.sln --no-build --logger trx
dotnet ef migrations has-pending-model-changes --project services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure --startup-project services/billing-payment-service/src/BizConnect.BillingPayment.API --no-build
dotnet run --project services/billing-payment-service/src/BizConnect.BillingPayment.API --launch-profile https
```

Apply only the existing initial migration to the intended Billing database with the application-owned migration privilege;never reset a database to make tests pass. EF check must say no changes. DevelopmentSeed__Enabled defaultsfalse;when explicitly enabled in Development it creates missing catalog/rules/inactive dummy receiving config,never financial deliveries/real credentials,and preserves admin modifications.

## External trust and secret deployment

|Boundary|External keys / notes|
|---|---|
|User IAM|BillingUserAuthentication__Issuer,__Audience,__KeyId,__PublicKeyPem,__IamBaseUrl;publicSPKI RSA≥2048;HTTPSIAM root,normalTLS,no redirects;no private signing key|
|Service caller|BillingServiceAuthentication__Issuer,__KeyId,__PublicKeyPem;audience billing-payment-service;caller signs externally,sub company-membership-service and exact permission;TTL≤300s;optional tenant_id|
|MoMo operational refs|MoMo__Environment=Sandbox or Production;__PlatformMerchantReference,__PlatformSecretReference,__RedirectUrl,__IpnUrl;callbacks validated HTTPS,IPN no query/fragment|
|MoMo secret resolution|MoMoCredentials__0__Reference,__AccessKey,__SecretKey supplied externally;exactly one match per opaque reference;never put values in source/docs/TRX|
|Broker|RabbitMQ__Enabled,__HostName,__Port,__VirtualHost,__UserName,__Password,__TlsEnabled,__TlsServerName;OS trust chain externally provisioned|
|Workers|Workers__Outbox__Enabled;Reminder/Reconciliation flags and cadence supplied externally;defaults disabled;invalid enabled config fails closed|

Development IAM reference issuer https://localhost:5100,audience bizconnect.local,kid iam-development-v1 is a known contract,not embedded trust/key. Rotate accepted public key+kid together;no invented JWKS/overlap/cache. Missing user trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED;IAM unreachable503 IAM_DEPENDENCY_UNAVAILABLE;missing service trust503 TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED. Invalid/revoked401,forbidden403. No X-Role/Tenant bypass.

## Broker and runtime operations

Pinned official RabbitMQ4.3.4-management digestcfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a. Production requires AMQPS,TLS1.2/1.3,chain/hostname/revocation verification. Plain AMQP only explicit Development/Testing. Broker separatecontainer;app UID1654HTTP8080;DockerDNSrabbitmq;named broker volume persists definitions/messages through recreate.

Publisher runtime:no administrator/management/impersonator tags. Configure regex `^(bizconnect\.events\.v1|bizconnect\.dlx\.v1)$`;write `^bizconnect\.events\.v1$`;read `^$`. Topicwrite `^billing\.(invoice\.status_changed|refund\.status_changed|payment_reminder\.due)\.v1$`;topicread `^$`. Bootstrap administration separately. Future enabled Inbox needs only exact queue/DLQ/exchange binding permissions and verified inbound contracts;current production handler adoption is not invented. NativeUserId must equal authenticated producer identity.

/health200 is liveness;/health/ready checks DB plus enabled required transport/workers. During broker outage readiness503,liveness200;persisted Outbox retries sameUUID and recovers automatically. PUBLISHED requires native confirm+mandatory routed publish;crash can cause same-ID duplicate. Inbox local handler+PROCESSED commit before manualACK,poison→inspectableDLQ,bounded retry. No exactly-once system claim.

Only verified SYSTEM SA@PLATFORM can POST /api/billing/operations/outbox/{eventId}/retry or /inbox/{eventId}/retry. FAILED and recoverable only;pending/published409,missing404,unsupported poison409. Current production Inbox without handler remains INBOX_NOT_RECOVERABLE. Never use manual SQL to fabricate PAID/PUBLISHED,blindly replay providerCreate/refundExecute,or mutate receipts/history. Reconciliation queries exact provider facts,flagsNEED_REVIEW/OPEN and never automatically repairs money.

## Controlled verification and cleanup

Full runner19=5Unit+14Integration/System,normal provider tests controlled. R3 requires current Billing image tag bizconnect-billing-phase7:20261004,existing old Billing alias restored in finally,and read-only built Company tests/image from sibling (BILLING_COMPANY_READONLY_ROOT override). It copies runtime into ignored Billing evidence,does not build/write Company. Nested Company execution is not another Billing discovery.

RabbitMqFixture waits actual internalTCP (90s) then native AMQP auth;startup bounded120s. This avoids stalled Docker log readiness and avoids root Erlang CLI cookie-ownership race during bootstrap. All original broker assertions retained. If Ryuk pull registryEOF,process-only TESTCONTAINERS_RYUK_DISABLED=true is permitted with explicit fixture disposal and cleanup verification. No filtering/skipping broker tests.

For temporary AMQPS trust:match current generated CA name,fingerprint/expiry to the Windows dialog before approval. Root/leaf/signed CRL are controlled;normal OS chain/name/revocation remains active. Remove only exact test-created CA/key directory/container after positive/negative TLS and ACL checks. Never delete shared Docker resources or unrelated root certificates. Interrupted test-owned resources must be identified by exact container IDs/names/image before cleanup.

Fresh Docker canonical build may encounter registry metadataEOF. Ignored equivalent harness can resolve official cached base digests while keeping all other instructions identical;record that external limitation,not a false canonical registry success. Fresh Phase8 verifies nonroot,DNS,Outbox→broker,outage/recovery,namedvolume,DevSwagger41/45 and Production404.

**MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE.** Optional future Sandbox run requires legitimate external merchant credentials,validated reachable callbacks and approved safe transaction. Never paste secrets into Markdown/source/test files. HumanUAT,productionbroker/IAMmerchantdeployment,Notification delivery and ReceiptPDF remain unverified. [Master result](testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md) contains authoritative fresh counts and limitations.