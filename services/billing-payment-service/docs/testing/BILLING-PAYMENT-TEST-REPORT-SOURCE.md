# Billing & Payment — Final Test Master Source

This self-contained technical source covers the implemented Billing service. Automated runner discovery and curated formal cases are separate inventories. No Office templates were read/generated. Unknown human metadata remains `<TBD>`.

## 1. Document Metadata

| Field | Value |
|---|---|
|Project Name|BizConnect|
|Project Code|`<TBD>`|
|Group Name|`<TBD>`|
|Service Name|Billing & Payment Service|
|Service Identifier|billing-payment-service|
|Document Name|Final Test Master Source|
|Document Code|`<TBD>`|
|Document Version|`<TBD>`|
|Document Status|Technically verified;human sign-off pending|
|Creator|`<TBD>`|
|Reviewer|`<TBD>`|
|Approver|`<TBD>`|
|Official Tester|`<TBD>`|
|Issue Date|`<TBD>`|
|Official Test Date|`<TBD>`|
|Technical Verification Date|2026-10-04|
|Repository / Worktree|E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE_BillingPayment|
|Branch|feature/implementation_BillingPaymentService|
|Final Published Commit SHA|`<TBD — authoritative SHA recorded in Phase 8 final execution result>`|
|Runtime Environment|Windows;net8.0;trusted HTTPS localhost5105;isolated PostgreSQL18/RabbitMQ Docker;container HTTP8080|

## 2. Record of Changes

|Phase|Scope/change|Result classification|
|---|---|---|
|1|Authoritative17-table persistence,EF,HTTPS;aggregate162 corrected164 without removing columns|Historical|
|2–5.1|Configuration,invoices,service JWT,MoMo,settlement,Receipt/Refund/reconciliation and fee policy|Historical|
|6|Outbox/Inbox,real RabbitMQ,reminders/scheduled reconciliation|Historical|
|7|Production IAM user adapter,AMQPS/ACL,original assertions grouped into19 discoveries|Historical|
|8|Fresh audit/checkpoint publication and five canonical documentation consolidation;no production/model changes;one fixture readiness fix|Current|

## 3. Scope of Testing

MOMO only. Three flows: PLATFORM_SUBSCRIPTION Tenant→Platform; MEMBERSHIP_FEE Company→Tenant; EVENT_FEE Company→Tenant. No VNPAY, bank transfer, cash, manual payments or generic provider selection. Obsolete ManualPaymentSubmission/ManualPaymentVerification remain absent. Billing owns financial facts; Company owns Membership; IAM owns account/session/RBAC. No foreign database queries/FKs/cross-service ProjectReference.

Covered:ChargeRule/config/catalog/seed;read-only fee policy;five-field source invoice creation/read and immutable retries;invoice version/history/lifecycle;payment Create/Query/IPN/correlation/atomic settlement;Receipt;Refund/recovery/reservations;reconciliation;reminders/scheduler;Outbox/Inbox;real RabbitMQ/AMQPS/ACL;production auth with controlled external responses;HTTPS/Docker;read-only Company E2E. Real-money transactions,production deployment,performance/SLA,UAT and complete penetration testing are not verified.

## 4. Test Strategy

Preserve frozen model and19 existing discoveries. Unit: pure policies and controlled HTTP/crypto/trust. Integration: real PostgreSQL,independent API hosts,races,idempotency and injected precommit rollback. Broker: native confirms/mandatory return/manual ACK/DLQ/restart and normal OS chain/name/revocation TLS. System: built HTTPS API,fresh non-root Docker Compose,DNS and volume persistence. No assertion was removed to reduce discovery. Exit requires all19 pass,0build errors/warnings,17/164/1/17/40,no EF drift,preservation,security scan,aligned docs and normal clean final publication.

## 5. Testing Types

Functional;API contract;DB integrity;authorization/security;cryptographic/protocol;idempotency/concurrency;rollback/recovery;runtime/health;container/network/persistence regression. N=Normal,A=Abnormal,B=Boundary are primary formal Unit labels; grouped workflows also exercise secondary variations without creating cases. No measured coverage/load/UAT claim.

## 6. Testing Levels

|Type|Unit|Integration|System|Acceptance|
|---|---|---|---|---|
|Functional/policy|X|X|X|N/A|
|API/auth/crypto|X|X|X|N/A|
|Persistence/concurrency/recovery|X (rules)|X|X (broker/Docker)|N/A|
|Runtime/health/TLS/container|X (policy)|X|X|N/A|

X=technically exercised. Acceptance/UAT NOT PERFORMED.

## 7. Supporting Tools

|Purpose|Tool|Vendor / In-house|Version|Usage Notes|
|---|---|---|---|---|
|Build/runtime|.NET SDK/target runtime|Microsoft|10.0.401/net8.0;runtime8.0.31|Six Billing projects|
|Runner|xUnit/runner/TestSDK|xUnit/Microsoft|2.9.2/2.8.2/17.11.1|19 discoveries|
|Model/migration|EF Core/dotnet-ef/Npgsql EF|Microsoft/Npgsql|8.0.11/8.0.11/8.0.8|Single frozen migration|
|Persistence|PostgreSQL|PostgreSQL|18.4|Owned DB;app non-superuser|
|Containers|Docker/Compose|Docker|29.6.2/5.3.1|Disposable projects|
|Broker fixture|Testcontainers.RabbitMq|Testcontainers|4.15.0|Explicit fixture disposal|
|Transport|RabbitMQ/RabbitMQ.Client|RabbitMQ|4.3.4/7.2.2|Pinned official broker image|
|API tests|Mvc.Testing|Microsoft|8.0.11|Independent hosts|
|JWT|IdentityModel.JsonWebTokens|Microsoft|8.14.0|External public RSA trust|
|API specification|Swagger/OpenAPI|Swashbuckle|6.6.2;OpenAPI3.0.1|Actual41paths45operations|
|Publication|Git|Git for Windows|2.55.0.windows.3|Local identity unchanged;normal push|
|HTTP|PowerShell Invoke-WebRequest/in-house probes|Microsoft/In-house|PowerShell5.1/probe N/A|Default TLS,no credential output|

## 8. Test Plan

|Field|Value|
|---|---|
|Test Objective|Prove implemented financial scope scoped,atomic,recoverable and documented|
|Test Level|Unit/Integration/System;Acceptance N/A|
|Responsible Role|Technical execution agent;official person`<TBD>`|
|Input / Required Environment|Built Billing,Docker official images,PostgreSQL18,read-only Company runtime,controlled HTTP/RSA,temporary CA approval|
|Focus|Money integrity,auth isolation,idempotency,sanitized providers,reliable messaging,frozen persistence|
|Entry Criteria|Branch/worktree gate,pending classification,secret scan,checkpoint published,Company hashes|
|Exit Criteria|19/19,no errors/warnings,17/164/1/17/40,no EF drift,runtime/TLS/E2E pass,five aligned docs,clean final push|
|Dependencies|Docker/OS trust,official cached images,read-only Company binary/image|
|Known Constraints|No safe real MoMo credential/transaction;external deployment/UAT not verified|

## 9. Human Resources

|Worker / Doer|Role|Specific Responsibilities / Comments|
|---|---|---|
|Technical agent|Execution/audit/documentation|Technical verification only;not official human tester|
|`<TBD>`|Official tester|Formal execution attribution/date unknown|
|`<TBD>`|Reviewer/approver/UAT representative|Human review/acceptance not performed;never infer from Git author|

## 10. Test Environment

|Purpose|Tool / Environment|Provider|Version|Configuration / Notes|
|---|---|---|---|---|
|Application|Windows/.NET|Microsoft|SDK10.0.401/net8.0|HTTPS localhost5105 default OS TLS|
|DB|PostgreSQL billing_payment_db|PostgreSQL|18.4|billing_payment_user,superuser=false;owned store|
|Containers|Docker/Compose|Docker|29.6.2/5.3.1|HTTP8080;app UID1654;DNS rabbitmq|
|Broker|RabbitMQ/client|RabbitMQ|4.3.4/7.2.2|Separatecontainer;temporary current-user CA,leaf,signed loopback CRL|
|IAM|Production RS256+live profile/scoped permissions|BizConnect|Read-only2c55962|Controlled HTTP;real endpoint/public trust external|
|MoMo|Production captureWallet/query/refund adapter|MoMo|v3|MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE|
|Swagger|Development OpenAPI|Billing|3.0.1|41/45;Production404|

## 11. Test Milestones

|Milestone|Task|Start Date|End Date|Result / Notes|
|---|---|---|---|---|
|Persistence baseline|Freeze schema/EF|`<TBD>`|`<TBD>`|Historical implementation;fresh technical recheck2026-10-04|
|Financial workflow|Invoices/payment/refund/reconciliation|`<TBD>`|`<TBD>`|Historical implementation;fresh technical recheck2026-10-04|
|RabbitMQ integration|Reliable broker/consumer|`<TBD>`|`<TBD>`|Historical implementation;fresh technical recheck2026-10-04|
|Security hardening|IAM/AMQPS/ACL|`<TBD>`|`<TBD>`|Historical implementation;fresh technical recheck2026-10-04|
|Final regression/publication|Checkpoint,fresh audit,docs,final commit/push|2026-10-04 (technical)|`<TBD>` (official)|Passed;official schedule unknown|

## 12. Current Authoritative Automated Test Result

19 discovered =5 Unit+14Integration/System;19Passed/0Failed/0Skipped.

|Level|Discovered|Passed|Failed|Skipped|
|---|---:|---:|---:|---:|
|Unit|5|5|0|0|
|Integration/System|14|14|0|0|
|TOTAL|19|19|0|0|

API,RabbitMQ,AMQPS,Security and Docker classifications are subsets of Integration/System and are NOT added to the grand total.

Restore PASS;build0errors/0warnings. No new discoveries,no removed assertions. PostgreSQL17tables/164business columns/1migration/17internal RESTRICT FKs/40CHECKs. EF reports no changes since last migration. Fresh default-TLS HTTPS and Docker/Compose checks PASS. Nested Company E2E belongs to R3,not an extra Billing discovery. Controlled success does not prove real external MoMo.

Initial diagnostic run hit registry EOF pulling Ryuk; final test process sets TESTCONTAINERS_RYUK_DISABLED=true with explicit fixture disposal. Interrupted runner results are diagnostic history only. Mutable MCR tag metadata also hit registry EOF;fresh Docker build used resolved cached official base digests with every other Dockerfile instruction identical. Neither workaround changes product TLS or assertions.

## 13. Historical Test Results

|Phase|Unit|Integration|Total|Classification|
|---|---:|---:|---:|---|
|5|17|43|60|Historical documented execution|
|5.1|17|46|63|Historical documented execution|
|6 final|24|77|101|Historical pre-grouping discovery|
|7|5|14|19|Historical grouped execution|

Do not sum phases/subsets. Old101 discoveries and API subsets do not describe current discovery. Earlier user-verifier/Billing→Company deferrals are superseded by implemented adapters and controlled E2E;external deployment remains limited.

## 14. Final Automated Test Inventory

|Automated Test ID|Project / Assembly|Class|Method|Level|Category|Feature / Workflow|Objective|Critical Risks Covered|Primary Requirement / Rule|Dependency|Actual Result|Formal Test Mapping|Evidence Reference|
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
|U1|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U1_FinancialLifecycle|Unit|Grouped policy/security|Financial lifecycle|Approved transitions/entitledpayer accepted;override/fractional/closed/foreign denied|Platform Tenant→Platform;membership/event Company→Tenant;VNDinteger1000..50000000,closed/fractional/foreign variants|R-FIN:three party flows,immutable snapshot,server remaining balance|Pure InvoiceRules/PaymentRules|Passed|FU01|E03;matching TRX method|
|U2|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U2_ChargeRulePolicy|Unit|Grouped policy/security|ChargeRule/configuration|Valid boundaries accepted;overlap/metadata/foreignCUSTOM denied;DI preserved|Adjacent/overlap[from,to);malformed metadata;SYSTEM AAown/foreign andCUSTOM|R-CFG:ownTenant AA,controlled metadata,half-open periods|Pure ConfigurationRules/DI|Passed|FU02|E03;matching TRX method|
|U3|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U3_CryptographyAndTransport|Unit|Grouped policy/security|MoMo crypto/user/service trust|Verified contracts pass;invalid/revoked/unconfigured denied;raw errors sanitized;no real provider call|Ephemeral RSA/JWT;wrong issuer/aud/kid/signature/lifetime/session;controlled HMAC HTTP,timeout/JSON/cancellation|R-TRUST:exact RS256/live IAM,HMAC/TLS/correlation and bounded HTTP|Controlled HTTP/RSA|Passed|FU03|E03;matching TRX method|
|U4|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U4_RefundReconciliation|Unit|Grouped policy/security|Refund/reconciliation|Only privileged validrefund/exactmatch;overrefund/foreign/pending rejected;discrepancy retained|Successful/pending originalpayment;wrong actor/amount/provider;missing/mismatched sides|R-REF:privileged refund within collected balance,exact two-sided matching|Pure FinancialRules|Passed|FU04|E03;matching TRX method|
|U5|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U5_MessagingReminderPolicy|Unit|Grouped policy/security|Messaging/reminder|Exact supported contracts/eligible reminders pass;unsafe modes rejected;bounded deterministic retries|Malformed/oversized envelope,retry limits,due/paid/closed,UTC grid,Productionplain/guest/wildcard|R-MSG:bounded v1/retry,UTCwindow,outstanding due reminder,strict TLS/binding|Pure DeliveryRules/RabbitMqOptions|Passed|FU05|E03;matching TRX method|
|I1|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I1_PostgreSqlFrozenSchema|Integration/System|PostgreSQL/API|Persistence/schema/migration|17/164/1/17/40 exact; invalid constraints and stale writer rejected; no external FK or table18|17entity graph, JSON, unsupported providers/parties/amounts, duplicate source/request/provider references, stale Invoice version|R-DB: frozen17tables/164columns/1migration;17internalRESTRICT FKs/40CHECKs|Real PostgreSQL|Passed|F01|E03;matching TRX;E04–E09;I1 TRX|
|I2|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I2_ConfigurationAndServiceAuthority|Integration/System|PostgreSQL/API|ChargeRule + Membership Fee policy|Create-missing non-destructive seed;no overlap/one active default;0=false/null,1=true/ruleID,>1=409 AMBIGUOUS_MEMBERSHIP_CHARGE_RULE;policy no writes;401/403/503 fail closed|Adjacent/overlapping[from,to);two default candidates;0/1/>1 rules;unknown/duplicate query and mass assignment|R-CFG/R-POL: own-Tenant SYSTEM AA; half-open periods; atomic default; 0/1/>1 effective policy|PostgreSQL,API hosts,ephemeral RSA|Passed|F02,F11|E03;matching TRX;E16;I2 TRX|
|I3|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I3_InvoiceSourceIdempotency|Integration/System|PostgreSQL/API|Membership Fee Invoice idempotency/recovery|New201/retry200;one invoice/line/history/event;old snapshot retained;conflict409/missing price422;rollback no partial financial rows|membershipFeeObligationId,tenantId,companyId,membershipTierId,dueAt only;UUID source;server price500000 VND|R-SRC: trusted five-field obligation; source retry preserves snapshot|PostgreSQL,independent API hosts|Passed|F03|E03;matching TRX;I3 TRX;E20|
|I4|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I4_InvoiceLifecycleAuthorization|Integration/System|PostgreSQL/API|Invoice lifecycle/immutability|Only approved transitions;immutable issued snapshot;version advances;stale/forbidden fails without partial records or money rewrite|Current/stale Version,Reason,valid/invalid transitions and paid facts|R-INV: approved transitions,current version,atomic history/event|PostgreSQL/API|Passed|F04|E03;matching TRX;I4 TRX|
|I5|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I5_PaymentLaunchAndQuery|Integration/System|PostgreSQL/API|PaymentIntent + MoMo Create/Query|One Create per request;approved HTTPS payUrl only;invoice unpaid before verification;Platform never uses Tenant default;unsafe correlation/input denied|clientRequestId UUID only;three party flows;uncertain Create/correlated Query/terminal failure|R-PAY: server outstanding balance,request idempotency,authoritative payee|PostgreSQL/API/controlled MoMo|Passed|F05|E03;matching TRX;I5 TRX;E17|
|I6|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I6_VerifiedPartialFullSettlement|Integration/System|PostgreSQL/API|Verified settlement/replay/concurrency|One PAYMENT/allocation/history/event per success;full timestamp only at500000;duplicate no second money;invalid/overpay denied;full rollback atomic|Exact partner/order/request/amount/currency/transId;modified fields,duplicate,replay,overpay|R-SET: exact verified result,unique provider transaction,no overpay,atomic commit|PostgreSQL/independent hosts/controlled provider|Passed|F06|E03;matching TRX;I6/I7 TRX;E18|
|I7|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I7_PaymentRacesReplayRollback|Integration/System|PostgreSQL/API|Verified settlement/replay/concurrency|One PAYMENT/allocation/history/event per success;full timestamp only at500000;duplicate no second money;invalid/overpay denied;full rollback atomic|Exact partner/order/request/amount/currency/transId;modified fields,duplicate,replay,overpay|R-SET: exact verified result,unique provider transaction,no overpay,atomic commit|PostgreSQL/independent hosts/controlled provider|Passed|F06|E03;matching TRX;I6/I7 TRX;E18|
|I8|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I8_ReceiptReadAndUserBoundary|Integration/System|PostgreSQL/API|Receipt + transaction history|One immutable receipt/stable number;pending/foreign denied;signature alone cannot revive revoked session;no forged payment from read APIs|Concurrent same-transaction receipt;foreign invoice,pending payment and controlled IAM revocation|R-REC: successful correlated PAYMENT only;one receipt per transaction;scoped read|PostgreSQL/API/controlled IAM HTTP|Passed|F07,F11|E03;matching TRX;I8 TRX;E16|
|I9|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I9_RefundLifecycleRecovery|Integration/System|PostgreSQL/API|Refund/over-refund/concurrency|Reservations≤collected;one execution identity;partial keeps invoice state,full REFUNDED;gross paid_amount/original PAYMENT/Receipt unchanged;invalid result no money;rollback atomic|RefundId,Amount,Reason;partial/full;parallel reservations/executions;timeout/invalid correlation|R-REF: scoped privilege,balance reservations,single execution,separate accounting|PostgreSQL/API/controlled MoMo|Passed|F08|E03;matching TRX;I9/I10 TRX;E19|
|I10|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I10_RefundRacesAndOverRefund|Integration/System|PostgreSQL/API|Refund/over-refund/concurrency|Reservations≤collected;one execution identity;partial keeps invoice state,full REFUNDED;gross paid_amount/original PAYMENT/Receipt unchanged;invalid result no money;rollback atomic|RefundId,Amount,Reason;partial/full;parallel reservations/executions;timeout/invalid correlation|R-REF: scoped privilege,balance reservations,single execution,separate accounting|PostgreSQL/API/controlled MoMo|Passed|F08|E03;matching TRX;I9/I10 TRX;E19|
|I11|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RiskWorkflows|I11_ReconciliationReminderOperations|Integration/System|PostgreSQL/API|Reconciliation + PaymentReminder|Idempotent batches/items;no financial repair;one reminder Outbox;TRIGGERED=enqueue only;health200/readiness503 dependency down→200 recovery|UTC[start,end)≤31days,≤500intents;two workers;failure injection|R-OPS: query-only discrepancy audit,stable UTC window,one due reminder|PostgreSQL/API/controlled provider|Passed|F09|E03;matching TRX;I11 TRX;E11/E13|
|R1|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.BrokerRiskWorkflows|R1_RealBrokerPublishInbox|Integration/System|RealBroker|RabbitMQ/AMQPS/outage recovery|PUBLISHED only routed native confirm;at-least-once same-ID replay;ACK after durable local commit;bounded retry/DLQ;outage recovery;valid TLS succeeds/wrong chain/name fails/downgrade denied/ACL403|v1 envelope,same UUID replay,poison/wrong producer/version,unroutable key,wrong CA/name/plaintext|R-MSG/R-TLS: native mandatory confirm,commit-before-ACK,authenticated producer,strict TLS|PostgreSQL/RabbitMQ/Docker/OS root store|Passed|F10|E03;matching TRX;R1/R2/R3 TRX;E14/E15|
|R2|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.BrokerRiskWorkflows|R2_RealBrokerOutageClaimsRecovery|Integration/System|RealBroker|RabbitMQ/AMQPS/outage recovery|PUBLISHED only routed native confirm;at-least-once same-ID replay;ACK after durable local commit;bounded retry/DLQ;outage recovery;valid TLS succeeds/wrong chain/name fails/downgrade denied/ACL403|v1 envelope,same UUID replay,poison/wrong producer/version,unroutable key,wrong CA/name/plaintext|R-MSG/R-TLS: native mandatory confirm,commit-before-ACK,authenticated producer,strict TLS|PostgreSQL/RabbitMQ/Docker/OS root store|Passed|F10|E03;matching TRX;R1/R2/R3 TRX;E14/E15|
|R3|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.AmqpsWorkflow|R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E|Integration/System|RealBroker|RabbitMQ/AMQPS/outage recovery|PUBLISHED only routed native confirm;at-least-once same-ID replay;ACK after durable local commit;bounded retry/DLQ;outage recovery;valid TLS succeeds/wrong chain/name fails/downgrade denied/ACL403|v1 envelope,same UUID replay,poison/wrong producer/version,unroutable key,wrong CA/name/plaintext|R-MSG/R-TLS: native mandatory confirm,commit-before-ACK,authenticated producer,strict TLS|PostgreSQL/RabbitMQ/Docker/OS root store|Passed|F10,F11|E03;matching TRX;R1/R2/R3 TRX;E14/E15|

## 15. Unit Function List

|No.|Requirement / Feature|Class|Function / Method|Description|Precondition|Formal Unit Test Case ID|
|---|---|---|---|---|---|---|
|U1|R-FIN:three party flows,immutable snapshot,server remaining balance|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U1_FinancialLifecycle|Financial lifecycle|Pure InvoiceRules/PaymentRules;built assembly|FU01|
|U2|R-CFG:ownTenant AA,controlled metadata,half-open periods|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U2_ChargeRulePolicy|ChargeRule/configuration|Pure ConfigurationRules/DI;built assembly|FU02|
|U3|R-TRUST:exact RS256/live IAM,HMAC/TLS/correlation and bounded HTTP|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U3_CryptographyAndTransport|MoMo crypto/user/service trust|Controlled HTTP/RSA;built assembly|FU03|
|U4|R-REF:privileged refund within collected balance,exact two-sided matching|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U4_RefundReconciliation|Refund/reconciliation|Pure FinancialRules;built assembly|FU04|
|U5|R-MSG:bounded v1/retry,UTCwindow,outstanding due reminder,strict TLS/binding|BizConnect.BillingPayment.UnitTests.RiskWorkflows|U5_MessagingReminderPolicy|Messaging/reminder|Pure DeliveryRules/RabbitMqOptions;built assembly|FU05|

## 16. Formal Unit Test Cases

### FU01 — Financial lifecycle

|Field|Value|
|---|---|
|Test Case ID|FU01|
|Requirement ID / Description|R-FIN:three party flows,immutable snapshot,server remaining balance|
|Component|Financial lifecycle|
|Class Name|BizConnect.BillingPayment.UnitTests.RiskWorkflows|
|Function / Method|U1_FinancialLifecycle|
|Objective|Approved transitions/entitledpayer accepted;override/fractional/closed/foreign denied|
|Test Requirement|Retain all grouped assertion steps,valid/invalid/boundary variants|
|Test Type|N|
|Preconditions|Pure InvoiceRules/PaymentRules;built Unit assembly;no external provider|
|Input Data|Platform Tenant→Platform;membership/event Company→Tenant;VNDinteger1000..50000000,closed/fractional/foreign variants|
|Expected Result|Approved transitions/entitledpayer accepted;override/fractional/closed/foreign denied|
|Actual Result|Passed;mapped grouped assertion workflow|
|Status|Passed|
|Related Automated Test|U1 / U1_FinancialLifecycle|
|Evidence|E03;final Unit TRX|
|Defect ID|N/A|
|Notes|Representative grouped case;secondary N/A/B variants are not additional cases|
|Created By|`<TBD>`|
|Executed By|`<TBD>`|
|Executed Date|`<TBD>` official;technical2026-10-04|

### FU02 — ChargeRule/configuration

|Field|Value|
|---|---|
|Test Case ID|FU02|
|Requirement ID / Description|R-CFG:ownTenant AA,controlled metadata,half-open periods|
|Component|ChargeRule/configuration|
|Class Name|BizConnect.BillingPayment.UnitTests.RiskWorkflows|
|Function / Method|U2_ChargeRulePolicy|
|Objective|Valid boundaries accepted;overlap/metadata/foreignCUSTOM denied;DI preserved|
|Test Requirement|Retain all grouped assertion steps,valid/invalid/boundary variants|
|Test Type|B|
|Preconditions|Pure ConfigurationRules/DI;built Unit assembly;no external provider|
|Input Data|Adjacent/overlap[from,to);malformed metadata;SYSTEM AAown/foreign andCUSTOM|
|Expected Result|Valid boundaries accepted;overlap/metadata/foreignCUSTOM denied;DI preserved|
|Actual Result|Passed;mapped grouped assertion workflow|
|Status|Passed|
|Related Automated Test|U2 / U2_ChargeRulePolicy|
|Evidence|E03;final Unit TRX|
|Defect ID|N/A|
|Notes|Representative grouped case;secondary N/A/B variants are not additional cases|
|Created By|`<TBD>`|
|Executed By|`<TBD>`|
|Executed Date|`<TBD>` official;technical2026-10-04|

### FU03 — MoMo crypto/user/service trust

|Field|Value|
|---|---|
|Test Case ID|FU03|
|Requirement ID / Description|R-TRUST:exact RS256/live IAM,HMAC/TLS/correlation and bounded HTTP|
|Component|MoMo crypto/user/service trust|
|Class Name|BizConnect.BillingPayment.UnitTests.RiskWorkflows|
|Function / Method|U3_CryptographyAndTransport|
|Objective|Verified contracts pass;invalid/revoked/unconfigured denied;raw errors sanitized;no real provider call|
|Test Requirement|Retain all grouped assertion steps,valid/invalid/boundary variants|
|Test Type|A|
|Preconditions|Controlled HTTP/RSA;built Unit assembly;no external provider|
|Input Data|Ephemeral RSA/JWT;wrong issuer/aud/kid/signature/lifetime/session;controlled HMAC HTTP,timeout/JSON/cancellation|
|Expected Result|Verified contracts pass;invalid/revoked/unconfigured denied;raw errors sanitized;no real provider call|
|Actual Result|Passed;mapped grouped assertion workflow|
|Status|Passed|
|Related Automated Test|U3 / U3_CryptographyAndTransport|
|Evidence|E03;final Unit TRX|
|Defect ID|N/A|
|Notes|Representative grouped case;secondary N/A/B variants are not additional cases|
|Created By|`<TBD>`|
|Executed By|`<TBD>`|
|Executed Date|`<TBD>` official;technical2026-10-04|

### FU04 — Refund/reconciliation

|Field|Value|
|---|---|
|Test Case ID|FU04|
|Requirement ID / Description|R-REF:privileged refund within collected balance,exact two-sided matching|
|Component|Refund/reconciliation|
|Class Name|BizConnect.BillingPayment.UnitTests.RiskWorkflows|
|Function / Method|U4_RefundReconciliation|
|Objective|Only privileged validrefund/exactmatch;overrefund/foreign/pending rejected;discrepancy retained|
|Test Requirement|Retain all grouped assertion steps,valid/invalid/boundary variants|
|Test Type|A|
|Preconditions|Pure FinancialRules;built Unit assembly;no external provider|
|Input Data|Successful/pending originalpayment;wrong actor/amount/provider;missing/mismatched sides|
|Expected Result|Only privileged validrefund/exactmatch;overrefund/foreign/pending rejected;discrepancy retained|
|Actual Result|Passed;mapped grouped assertion workflow|
|Status|Passed|
|Related Automated Test|U4 / U4_RefundReconciliation|
|Evidence|E03;final Unit TRX|
|Defect ID|N/A|
|Notes|Representative grouped case;secondary N/A/B variants are not additional cases|
|Created By|`<TBD>`|
|Executed By|`<TBD>`|
|Executed Date|`<TBD>` official;technical2026-10-04|

### FU05 — Messaging/reminder

|Field|Value|
|---|---|
|Test Case ID|FU05|
|Requirement ID / Description|R-MSG:bounded v1/retry,UTCwindow,outstanding due reminder,strict TLS/binding|
|Component|Messaging/reminder|
|Class Name|BizConnect.BillingPayment.UnitTests.RiskWorkflows|
|Function / Method|U5_MessagingReminderPolicy|
|Objective|Exact supported contracts/eligible reminders pass;unsafe modes rejected;bounded deterministic retries|
|Test Requirement|Retain all grouped assertion steps,valid/invalid/boundary variants|
|Test Type|B|
|Preconditions|Pure DeliveryRules/RabbitMqOptions;built Unit assembly;no external provider|
|Input Data|Malformed/oversized envelope,retry limits,due/paid/closed,UTC grid,Productionplain/guest/wildcard|
|Expected Result|Exact supported contracts/eligible reminders pass;unsafe modes rejected;bounded deterministic retries|
|Actual Result|Passed;mapped grouped assertion workflow|
|Status|Passed|
|Related Automated Test|U5 / U5_MessagingReminderPolicy|
|Evidence|E03;final Unit TRX|
|Defect ID|N/A|
|Notes|Representative grouped case;secondary N/A/B variants are not additional cases|
|Created By|`<TBD>`|
|Executed By|`<TBD>`|
|Executed Date|`<TBD>` official;technical2026-10-04|


## 17. Unit Test Statistics

|Field|Value|
|---|---|
|Formal Unit Case Count|5|
|Normal Count|1 primary N|
|Abnormal Count|2 primary A|
|Boundary Count|2 primary B|
|Formal Passed|5|
|Formal Failed|0 observed|
|Formal N/A|0|
|Formal Success Percentage|100% (5/5)|
|Automated Unit Discovered|5|
|Automated Unit Passed|5|
|Automated Unit Failed|0|
|Automated Unit Skipped|0|
|Lines of Code|N/A — not measured|
|KLOC|N/A|
|Normal Test Cases / KLOC|N/A|
|Lack of Test Cases|N/A|
|Source Code Coverage|N/A — no approved coverage execution|


## 18. Formal Non-Unit Test Case List

|No.|Feature / Function|Suggested Sheet Name|Description|Pre-Condition|Formal Case ID|
|---|---|---|---|---|---|
|F01|Persistence/schema/migration|Persistence|R-DB: frozen17tables/164columns/1migration;17internalRESTRICT FKs/40CHECKs|Owned PostgreSQL18; migration initially applicable;N/A|F01|
|F02|ChargeRule + Membership Fee policy|ChargeRule_Policy|R-CFG/R-POL: own-Tenant SYSTEM AA; half-open periods; atomic default; 0/1/>1 effective policy|MOMO catalog;TenantA/B;effective TierA rules and admin-modified seed/config;N/A|F02|
|F03|Membership Fee Invoice idempotency/recovery|Membership_Invoice|R-SRC: trusted five-field obligation; source retry preserves snapshot|One ACTIVE effective Membership Fee ChargeRule;no source invoice;N/A;local Outbox persisted|F03|
|F04|Invoice lifecycle/immutability|Invoice_Lifecycle|R-INV: approved transitions,current version,atomic history/event|DRAFT/ISSUED/OVERDUE/paid immutable snapshots;N/A;local Outbox|F04|
|F05|PaymentIntent + MoMo Create/Query|Payment_Intent|R-PAY: server outstanding balance,request idempotency,authoritative payee|Outstanding invoice;ACTIVE MOMO channel;resolved receiving config;N/A|F05|
|F06|Verified settlement/replay/concurrency|Settlement|R-SET: exact verified result,unique provider transaction,no overpay,atomic commit|500000invoice;existing controlled200000attempt then remaining300000;N/A;atomic financial Outbox|F06|
|F07|Receipt + transaction history|Receipt_History|R-REC: successful correlated PAYMENT only;one receipt per transaction;scoped read|Successful PAYMENT exact invoice/intent;pending/foreign variants;N/A|F07|
|F08|Refund/over-refund/concurrency|Refund|R-REF: scoped privilege,balance reservations,single execution,separate accounting|Successful original PAYMENT;unrefunded balance and reservation variants;N/A;atomic refund Outbox|F08|
|F09|Reconciliation + PaymentReminder|Reconcile_Reminder|R-OPS: query-only discrepancy audit,stable UTC window,one due reminder|Matched/missing/mismatched sides;outstanding/closed due states;FAILED/PENDING/PUBLISHED recovery;Controlled transport plus separate fresh real Compose checks|F09|
|F10|RabbitMQ/AMQPS/outage recovery|RabbitMQ_AMQPS|R-MSG/R-TLS: native mandatory confirm,commit-before-ACK,authenticated producer,strict TLS|PENDING/FAILED Outbox;durable Inbox eventId and transactional handler mutation;Pinned real RabbitMQ4.3.4;owned queue/DLX;ephemeral CA/leaf/signed loopback CRL|F10|
|F11|IAM authorization/Docker/Billing→Company E2E|IAM_Docker_E2E|R-TRUST/R-E2E: no header authority;matching PAID activates read-only Company Membership once|Owned Billing/Company stores;matching pending Membership obligation;no IAM DB queries;Real RabbitMQ;fresh Billing image;existing read-only Company binary/image|F11|

## 19. Formal Integration/System/API/Security/Runtime Test Cases

### F01 — Persistence/schema/migration

|Field|Value|
|---|---|
|Test Case ID|F01|
|Feature|Persistence/schema/migration|
|Module / Function|I1_PostgreSqlFrozenSchema|
|Requirement / Rule|R-DB: frozen17tables/164columns/1migration;17internalRESTRICT FKs/40CHECKs|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|17/164/1/17/40 exact; invalid constraints and stale writer rejected; no external FK or table18|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|Real PostgreSQL;current build and owned fixtures|
|Role / User Context|Application DB role, no HTTP identity|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|N/A|
|HTTP Method if applicable|N/A|
|Database Preconditions|Owned PostgreSQL18; migration initially applicable|
|Broker Preconditions|N/A|
|External Provider Preconditions|N/A|
|Test Data|17entity graph, JSON, unsupported providers/parties/amounts, duplicate source/request/provider references, stale Invoice version|
|Detailed Procedure / Steps|1 Apply the single migration; inspect catalog shape. 2 Insert/round-trip valid financial graph and JSON. 3 Attempt invalid CHECK/FK/unique writes and stale version. 4 Rollback/reapply only in disposable fixture and verify unchanged schema.|
|Expected Result|17/164/1/17/40 exact; invalid constraints and stale writer rejected; no external FK or table18|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I1_PostgreSqlFrozenSchema|
|Evidence|E04–E09;I1 TRX|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|Disposable data; public/shared database never recreated|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F02 — ChargeRule + Membership Fee policy

|Field|Value|
|---|---|
|Test Case ID|F02|
|Feature|ChargeRule + Membership Fee policy|
|Module / Function|I2_ConfigurationAndServiceAuthority|
|Requirement / Rule|R-CFG/R-POL: own-Tenant SYSTEM AA; half-open periods; atomic default; 0/1/>1 effective policy|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|Create-missing non-destructive seed;no overlap/one active default;0=false/null,1=true/ruleID,>1=409 AMBIGUOUS_MEMBERSHIP_CHARGE_RULE;policy no writes;401/403/503 fail closed|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL,API hosts,ephemeral RSA;current build and owned fixtures|
|Role / User Context|AA TenantA;foreign AA/BO/CUSTOM/anonymous negative;Company service exact scopes|
|Service Identity if applicable|company-membership-service;RS256/narrow scope/optional tenant_id|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/billing/charge-rules; /api/billing/tenant-payment-configurations; /api/internal/billing/membership-fee-policy|
|HTTP Method if applicable|GET/POST/PUT/state POST|
|Database Preconditions|MOMO catalog;TenantA/B;effective TierA rules and admin-modified seed/config|
|Broker Preconditions|N/A|
|External Provider Preconditions|No execution, opaque secretReference metadata only|
|Test Data|Adjacent/overlapping[from,to);two default candidates;0/1/>1 rules;unknown/duplicate query and mass assignment|
|Detailed Procedure / Steps|1 Run gated seed concurrently, edit admin metadata, rerun. 2 Own AA manages rules/config; attempt foreign/override input. 3 Race overlap/default updates. 4 Query fee policy with valid/invalid real service JWT and Tenant restriction. 5 Compare all financial counts before/after.|
|Expected Result|Create-missing non-destructive seed;no overlap/one active default;0=false/null,1=true/ruleID,>1=409 AMBIGUOUS_MEMBERSHIP_CHARGE_RULE;policy no writes;401/403/503 fail closed|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I2_ConfigurationAndServiceAuthority|
|Evidence|E16;I2 TRX|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|Controlled API user identities; real user verifier covered separately|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F03 — Membership Fee Invoice idempotency/recovery

|Field|Value|
|---|---|
|Test Case ID|F03|
|Feature|Membership Fee Invoice idempotency/recovery|
|Module / Function|I3_InvoiceSourceIdempotency|
|Requirement / Rule|R-SRC: trusted five-field obligation; source retry preserves snapshot|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|New201/retry200;one invoice/line/history/event;old snapshot retained;conflict409/missing price422;rollback no partial financial rows|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL,independent API hosts;current build and owned fixtures|
|Role / User Context|company-membership-service;billing.membership-fee.create/read;optional tenant_id restriction|
|Service Identity if applicable|company-membership-service;RS256/narrow scope/optional tenant_id|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/internal/billing/membership-fee-invoices; /by-source/{sourceId}|
|HTTP Method if applicable|POST/GET|
|Database Preconditions|One ACTIVE effective Membership Fee ChargeRule;no source invoice|
|Broker Preconditions|N/A;local Outbox persisted|
|External Provider Preconditions|N/A|
|Test Data|membershipFeeObligationId,tenantId,companyId,membershipTierId,dueAt only;UUID source;server price500000 VND|
|Detailed Procedure / Steps|1 Create source invoice. 2 Retry/read after price changes. 3 Conflict immutable source identity and race same source across independent hosts. 4 Missing/ambiguous price. 5 Inject after-SQL precommit failure then retry.|
|Expected Result|New201/retry200;one invoice/line/history/event;old snapshot retained;conflict409/missing price422;rollback no partial financial rows|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I3_InvoiceSourceIdempotency|
|Evidence|I3 TRX;E20|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|No caller amount/currency/party override;no Company/IAM DB access|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F04 — Invoice lifecycle/immutability

|Field|Value|
|---|---|
|Test Case ID|F04|
|Feature|Invoice lifecycle/immutability|
|Module / Function|I4_InvoiceLifecycleAuthorization|
|Requirement / Rule|R-INV: approved transitions,current version,atomic history/event|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|Only approved transitions;immutable issued snapshot;version advances;stale/forbidden fails without partial records or money rewrite|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/API;current build and owned fixtures|
|Role / User Context|Verified scoped admin;foreign/BO/CUSTOM/anonymous negative variants|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/billing/invoices; /{id}/issue; /{id}/void; /{id}/mark-overdue|
|HTTP Method if applicable|GET/POST|
|Database Preconditions|DRAFT/ISSUED/OVERDUE/paid immutable snapshots|
|Broker Preconditions|N/A;local Outbox|
|External Provider Preconditions|N/A|
|Test Data|Current/stale Version,Reason,valid/invalid transitions and paid facts|
|Detailed Procedure / Steps|1 Read own scoped invoice. 2 Issue DRAFT and inspect unchanged totals/lines plus history/Outbox. 3 Overdue/void only eligible state. 4 Stale version/foreign actor/forbidden paid mutation and transactional failure variants.|
|Expected Result|Only approved transitions;immutable issued snapshot;version advances;stale/forbidden fails without partial records or money rewrite|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I4_InvoiceLifecycleAuthorization|
|Evidence|I4 TRX|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|External Event/Platform source-specific producers not added|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F05 — PaymentIntent + MoMo Create/Query

|Field|Value|
|---|---|
|Test Case ID|F05|
|Feature|PaymentIntent + MoMo Create/Query|
|Module / Function|I5_PaymentLaunchAndQuery|
|Requirement / Rule|R-PAY: server outstanding balance,request idempotency,authoritative payee|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|One Create per request;approved HTTPS payUrl only;invoice unpaid before verification;Platform never uses Tenant default;unsafe correlation/input denied|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/API/controlled MoMo;current build and owned fixtures|
|Role / User Context|Verified entitled payer/scoped reader;foreign/CUSTOM negative|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/billing/invoices/{invoiceId}/payment-intents; /api/billing/payment-intents/{id}; /{id}/refresh|
|HTTP Method if applicable|POST/GET/POST|
|Database Preconditions|Outstanding invoice;ACTIVE MOMO channel;resolved receiving config|
|Broker Preconditions|N/A|
|External Provider Preconditions|Production adapter with controlled HTTP responses|
|Test Data|clientRequestId UUID only;three party flows;uncertain Create/correlated Query/terminal failure|
|Detailed Procedure / Steps|1 Parallel same-request initiation. 2 Inspect persisted server amount/currency/destination. 3 Reject overrides/foreign/closed/missing-config input. 4 Uncertain Create→Query same order;no second Create. 5 Mismatch and terminal failure replay.|
|Expected Result|One Create per request;approved HTTPS payUrl only;invoice unpaid before verification;Platform never uses Tenant default;unsafe correlation/input denied|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I5_PaymentLaunchAndQuery|
|Evidence|I5 TRX;E17|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|No real Sandbox;new initiation always remaining balance,not user-selected partial amount|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F06 — Verified settlement/replay/concurrency

|Field|Value|
|---|---|
|Test Case ID|F06|
|Feature|Verified settlement/replay/concurrency|
|Module / Function|I6_VerifiedPartialFullSettlement; I7_PaymentRacesReplayRollback|
|Requirement / Rule|R-SET: exact verified result,unique provider transaction,no overpay,atomic commit|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|One PAYMENT/allocation/history/event per success;full timestamp only at500000;duplicate no second money;invalid/overpay denied;full rollback atomic|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/independent hosts/controlled provider;current build and owned fixtures|
|Role / User Context|Signed provider IPN or authorized Query;hostile signature/correlation variants|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/billing/momo/ipn; /api/billing/payment-intents/{id}/refresh|
|HTTP Method if applicable|POST|
|Database Preconditions|500000invoice;existing controlled200000attempt then remaining300000|
|Broker Preconditions|N/A;atomic financial Outbox|
|External Provider Preconditions|Controlled HMAC IPN and exact HTTPS Query|
|Test Data|Exact partner/order/request/amount/currency/transId;modified fields,duplicate,replay,overpay|
|Detailed Procedure / Steps|1 Settle existing200000 attempt→PARTIALLY_PAID with PaidAt null. 2 New remaining300000→PAID. 3 Replay/race IPN-IPN and Query-IPN independent hosts. 4 Reuse provider transaction/overpay. 5 Inject precommit failure then retry.|
|Expected Result|One PAYMENT/allocation/history/event per success;full timestamp only at500000;duplicate no second money;invalid/overpay denied;full rollback atomic|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I6_VerifiedPartialFullSettlement; I7_PaymentRacesReplayRollback|
|Evidence|I6/I7 TRX;E18|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|Fixture partial amount is persisted historical attempt;not fabricated live MoMo partial transaction|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F07 — Receipt + transaction history

|Field|Value|
|---|---|
|Test Case ID|F07|
|Feature|Receipt + transaction history|
|Module / Function|I8_ReceiptReadAndUserBoundary|
|Requirement / Rule|R-REC: successful correlated PAYMENT only;one receipt per transaction;scoped read|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|One immutable receipt/stable number;pending/foreign denied;signature alone cannot revive revoked session;no forged payment from read APIs|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/API/controlled IAM HTTP;current build and owned fixtures|
|Role / User Context|Verified entitled scoped identities;foreign/header-spoof/revoked variants|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/billing/invoices/{invoiceId}/transactions; /transactions/{transactionId}/receipt; /api/billing/receipts/{id}; /api/billing/invoices/{invoiceId}/receipts|
|HTTP Method if applicable|GET/POST|
|Database Preconditions|Successful PAYMENT exact invoice/intent;pending/foreign variants|
|Broker Preconditions|N/A|
|External Provider Preconditions|No new provider execution|
|Test Data|Concurrent same-transaction receipt;foreign invoice,pending payment and controlled IAM revocation|
|Detailed Procedure / Steps|1 Issue Receipt concurrently across hosts. 2 Read receipt/history and compare immutable payment. 3 Deny pending/foreign correlation. 4 Exercise production user adapter with controlled live IAM,revoked session and spoofed headers.|
|Expected Result|One immutable receipt/stable number;pending/foreign denied;signature alone cannot revive revoked session;no forged payment from read APIs|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I8_ReceiptReadAndUserBoundary|
|Evidence|I8 TRX;E16|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|Receipt objectKey null;PDF/document generation unimplemented|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F08 — Refund/over-refund/concurrency

|Field|Value|
|---|---|
|Test Case ID|F08|
|Feature|Refund/over-refund/concurrency|
|Module / Function|I9_RefundLifecycleRecovery; I10_RefundRacesAndOverRefund|
|Requirement / Rule|R-REF: scoped privilege,balance reservations,single execution,separate accounting|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|Reservations≤collected;one execution identity;partial keeps invoice state,full REFUNDED;gross paid_amount/original PAYMENT/Receipt unchanged;invalid result no money;rollback atomic|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/API/controlled MoMo;current build and owned fixtures|
|Role / User Context|AA own Tenant membership/event;SA Platform subscription;BO/CUSTOM/foreign denied|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/billing/invoices/{invoiceId}/transactions/{transactionId}/refunds; /api/billing/refunds/{id}; /approve; /reject; /execute; /refresh|
|HTTP Method if applicable|POST/GET|
|Database Preconditions|Successful original PAYMENT;unrefunded balance and reservation variants|
|Broker Preconditions|N/A;atomic refund Outbox|
|External Provider Preconditions|Controlled Refund/Query via validated TLS semantics|
|Test Data|RefundId,Amount,Reason;partial/full;parallel reservations/executions;timeout/invalid correlation|
|Detailed Procedure / Steps|1 Request/approve/execute partial and inspect separate REFUND. 2 Refund remaining gross amount. 3 Race idempotent requests/reservations/execution. 4 Timeout→Query stable BR-refundId without second execute. 5 Invalid/over-refund/foreign/pending and injected precommit recovery failure.|
|Expected Result|Reservations≤collected;one execution identity;partial keeps invoice state,full REFUNDED;gross paid_amount/original PAYMENT/Receipt unchanged;invalid result no money;rollback atomic|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I9_RefundLifecycleRecovery; I10_RefundRacesAndOverRefund|
|Evidence|I9/I10 TRX;E19|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|Company Membership reversal after refund requires separate policy|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F09 — Reconciliation + PaymentReminder

|Field|Value|
|---|---|
|Test Case ID|F09|
|Feature|Reconciliation + PaymentReminder|
|Module / Function|I11_ReconciliationReminderOperations|
|Requirement / Rule|R-OPS: query-only discrepancy audit,stable UTC window,one due reminder|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|Idempotent batches/items;no financial repair;one reminder Outbox;TRIGGERED=enqueue only;health200/readiness503 dependency down→200 recovery|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/API/controlled provider;current build and owned fixtures|
|Role / User Context|SYSTEM SA Platform batch/recovery;configured workers;AA/BO/CUSTOM denied global operations|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|/api/billing/reconciliations; /{id}/run; /{id}/close; /api/billing/operations/outbox/{eventId}/retry; /inbox/{eventId}/retry; /health; /health/ready|
|HTTP Method if applicable|POST/GET|
|Database Preconditions|Matched/missing/mismatched sides;outstanding/closed due states;FAILED/PENDING/PUBLISHED recovery|
|Broker Preconditions|Controlled transport plus separate fresh real Compose checks|
|External Provider Preconditions|Controlled Query unknown/timeout/success;never blind repair|
|Test Data|UTC[start,end)≤31days,≤500intents;two workers;failure injection|
|Detailed Procedure / Steps|1 Match/close batch. 2 Keep mismatch NEED_REVIEW and unknown OPEN without financial mutation. 3 Race stable scheduler window/resume OPEN. 4 Race due reminders and rollback. 5 Check privileged recovery,defaults,invalid settings,cancellation and dependency outages.|
|Expected Result|Idempotent batches/items;no financial repair;one reminder Outbox;TRIGGERED=enqueue only;health200/readiness503 dependency down→200 recovery|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I11_ReconciliationReminderOperations|
|Evidence|I11 TRX;E11/E13|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|No Notification/email/SMS proof;cadence external|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F10 — RabbitMQ/AMQPS/outage recovery

|Field|Value|
|---|---|
|Test Case ID|F10|
|Feature|RabbitMQ/AMQPS/outage recovery|
|Module / Function|R1_RealBrokerPublishInbox; R2_RealBrokerOutageClaimsRecovery; R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E|
|Requirement / Rule|R-MSG/R-TLS: native mandatory confirm,commit-before-ACK,authenticated producer,strict TLS|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|PUBLISHED only routed native confirm;at-least-once same-ID replay;ACK after durable local commit;bounded retry/DLQ;outage recovery;valid TLS succeeds/wrong chain/name fails/downgrade denied/ACL403|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/RabbitMQ/Docker/OS root store;current build and owned fixtures|
|Role / User Context|Non-admin per-service broker user,native UserId,exact binding/ACL|
|Service Identity if applicable|N/A except exact native broker identity where noted|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|Internal application ports;no public publisher/relay|
|HTTP Method if applicable|N/A|
|Database Preconditions|PENDING/FAILED Outbox;durable Inbox eventId and transactional handler mutation|
|Broker Preconditions|Pinned real RabbitMQ4.3.4;owned queue/DLX;ephemeral CA/leaf/signed loopback CRL|
|External Provider Preconditions|N/A|
|Test Data|v1 envelope,same UUID replay,poison/wrong producer/version,unroutable key,wrong CA/name/plaintext|
|Detailed Procedure / Steps|1 Publish persistent routable/mandatory-unroutable. 2 Race SKIP LOCKED/crash after confirm before commit. 3 Duplicate/poison with commit barrier;preintake/handler failures and restart. 4 Stop/start broker/retry same UUID. 5 Valid CA→wrong name/wrong CA/plaintext;forbidden exchange/topic ACL.|
|Expected Result|PUBLISHED only routed native confirm;at-least-once same-ID replay;ACK after durable local commit;bounded retry/DLQ;outage recovery;valid TLS succeeds/wrong chain/name fails/downgrade denied/ACL403|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|R1_RealBrokerPublishInbox; R2_RealBrokerOutageClaimsRecovery; R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E|
|Evidence|R1/R2/R3 TRX;E14/E15|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|Local production TLS factory verification,not external deployed broker;OS temporary trust approval required|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|

### F11 — IAM authorization/Docker/Billing→Company E2E

|Field|Value|
|---|---|
|Test Case ID|F11|
|Feature|IAM authorization/Docker/Billing→Company E2E|
|Module / Function|I2_ConfigurationAndServiceAuthority; I8_ReceiptReadAndUserBoundary; R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E|
|Requirement / Rule|R-TRUST/R-E2E: no header authority;matching PAID activates read-only Company Membership once|
|Test Case Description|Grouped representative workflow including failure/denial/recovery variants|
|Objective|401/403/503 fail closed;appUID1654;Dev41paths45operations/200,Production404;exact PAID→ACTIVE once;no Company/IAM writes or cross-service ProjectReference|
|Test Level|Integration/System/API/Security where applicable;Acceptance N/A|
|Test Type|Normal/Abnormal/Boundary variations;one formal case|
|Preconditions|PostgreSQL/RabbitMQ/Docker/controlled IAM/read-only Company runtime;current build and owned fixtures|
|Role / User Context|Production verifiers/controlled IAM HTTP+ephemeral keys;non-root Billing;read-only Company consumer|
|Service Identity if applicable|company-membership-service;RS256/narrow scope/optional tenant_id|
|Tenant / Company Context if applicable|Fixture TenantA/CompanyA;foreign TenantB/CompanyB;no real IDs/secrets|
|Endpoint if applicable|IAM /api/accounts/me and /api/accounts/me/permissions;Billing protected APIs;Swagger/health|
|HTTP Method if applicable|GET/POST|
|Database Preconditions|Owned Billing/Company stores;matching pending Membership obligation;no IAM DB queries|
|Broker Preconditions|Real RabbitMQ;fresh Billing image;existing read-only Company binary/image|
|External Provider Preconditions|Controlled verified payment,no real MoMo|
|Test Data|Wrong/expired RSA claims,revoked session,foreign context,spoofed X-Role/Tenant;11-field PAID payload+duplicate|
|Detailed Procedure / Steps|1 Local JWT checks then uncached IAM profile/scoped authority;deny revoked/spoofed. 2 Fresh default-TLS HTTPS5105/Swagger counts. 3 Fresh Compose non-root/DNS/outage/volume/Production404. 4 Current Billing Outbox→RabbitMQ→existing read-only Company Inbox→ACTIVE;duplicate no effect,commit barrier protects ACK. 5 Compare all416Company hashes/branch/HEAD/status and IAM/frozen Billing hashes.|
|Expected Result|401/403/503 fail closed;appUID1654;Dev41paths45operations/200,Production404;exact PAID→ACTIVE once;no Company/IAM writes or cross-service ProjectReference|
|Actual Result|Passed;mapped assertion workflow proves expected result when complete|
|Status|Passed|
|Related Automated Test(s)|I2_ConfigurationAndServiceAuthority; I8_ReceiptReadAndUserBoundary; R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E|
|Evidence|I2/I8/R3 TRX;E10–E16/E20/E23|
|Defect ID|N/A — no confirmed new production defect|
|Limitations|Existing finalized Company runtime read-only;real IAM deployment/merchant availability/UAT unverified|
|Notes|Overlap/nested mappings do not add discoveries/cases|
|Round 1 Result|Passed|
|Round 1 Test Date|`<TBD>` official;technical2026-10-04|
|Round 1 Tester|`<TBD>`|
|Round 2 Result|N/A — not performed as formal round|
|Round 2 Test Date|N/A|
|Round 2 Tester|N/A|
|Round 3 Result|N/A — not performed as formal round|
|Round 3 Test Date|N/A|
|Round 3 Tester|N/A|


## 20. Formal Non-Unit Test Statistics

|Feature|Total Formal Non-Unit Cases|Passed|Failed|Pending|N/A|Success Percentage|
|---|---:|---:|---:|---:|---:|---|
|F01 Persistence/schema/migration|1|1|0|0|0|100%|
|F02 ChargeRule + Membership Fee policy|1|1|0|0|0|100%|
|F03 Membership Fee Invoice idempotency/recovery|1|1|0|0|0|100%|
|F04 Invoice lifecycle/immutability|1|1|0|0|0|100%|
|F05 PaymentIntent + MoMo Create/Query|1|1|0|0|0|100%|
|F06 Verified settlement/replay/concurrency|1|1|0|0|0|100%|
|F07 Receipt + transaction history|1|1|0|0|0|100%|
|F08 Refund/over-refund/concurrency|1|1|0|0|0|100%|
|F09 Reconciliation + PaymentReminder|1|1|0|0|0|100%|
|F10 RabbitMQ/AMQPS/outage recovery|1|1|0|0|0|100%|
|F11 IAM authorization/Docker/Billing→Company E2E|1|1|0|0|0|100%|
|TOTAL|11|11|0|0|0|100%|
Test Coverage: N/A — no approved requirement denominator. Execution success formula: Passed / (Passed + Failed) * 100; 11/(11+0)*100=100%. This is execution success,not source/requirement coverage.

## 21. Overall Formal Test Statistics

FormalUnit5+FormalnonUnit11=**16 formal cases**. Passed16/Failed0/Pending0/N/A0;success100%.
**Automated test cases and formal test cases are different inventories and must not be added together.** Automated19=5+14;formal16=5+11. No formal rounds2/3 or UAT. Primary Unit types1N+2A+2B=5;secondary variants not counted again.
Automated test count and formal Report test-case count are different concepts.

## 22. Requirement-to-Test Traceability

|Requirement|Feature / Rule|Formal IDs|Automated IDs|Evidence|Actual Result / Limits|
|---|---|---|---|---|---|
|R-DB|R-DB: frozen17tables/164columns/1migration;17internalRESTRICT FKs/40CHECKs|F01|I1_PostgreSqlFrozenSchema|E04–E09;I1 TRX|Passed;Disposable data; public/shared database never recreated|
|R-CFG/R-POL|R-CFG/R-POL: own-Tenant SYSTEM AA; half-open periods; atomic default; 0/1/>1 effective policy|F02|I2_ConfigurationAndServiceAuthority|E16;I2 TRX|Passed;Controlled API user identities; real user verifier covered separately|
|R-SRC|R-SRC: trusted five-field obligation; source retry preserves snapshot|F03|I3_InvoiceSourceIdempotency|I3 TRX;E20|Passed;No caller amount/currency/party override;no Company/IAM DB access|
|R-INV|R-INV: approved transitions,current version,atomic history/event|F04|I4_InvoiceLifecycleAuthorization|I4 TRX|Passed;External Event/Platform source-specific producers not added|
|R-PAY|R-PAY: server outstanding balance,request idempotency,authoritative payee|F05|I5_PaymentLaunchAndQuery|I5 TRX;E17|Passed;No real Sandbox;new initiation always remaining balance,not user-selected partial amount|
|R-SET|R-SET: exact verified result,unique provider transaction,no overpay,atomic commit|F06|I6_VerifiedPartialFullSettlement; I7_PaymentRacesReplayRollback|I6/I7 TRX;E18|Passed;Fixture partial amount is persisted historical attempt;not fabricated live MoMo partial transaction|
|R-REC|R-REC: successful correlated PAYMENT only;one receipt per transaction;scoped read|F07|I8_ReceiptReadAndUserBoundary|I8 TRX;E16|Passed;Receipt objectKey null;PDF/document generation unimplemented|
|R-REF|R-REF: scoped privilege,balance reservations,single execution,separate accounting|F08|I9_RefundLifecycleRecovery; I10_RefundRacesAndOverRefund|I9/I10 TRX;E19|Passed;Company Membership reversal after refund requires separate policy|
|R-OPS|R-OPS: query-only discrepancy audit,stable UTC window,one due reminder|F09|I11_ReconciliationReminderOperations|I11 TRX;E11/E13|Passed;No Notification/email/SMS proof;cadence external|
|R-MSG/R-TLS|R-MSG/R-TLS: native mandatory confirm,commit-before-ACK,authenticated producer,strict TLS|F10|R1_RealBrokerPublishInbox; R2_RealBrokerOutageClaimsRecovery; R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E|R1/R2/R3 TRX;E14/E15|Passed;Local production TLS factory verification,not external deployed broker;OS temporary trust approval required|
|R-TRUST/R-E2E|R-TRUST/R-E2E: no header authority;matching PAID activates read-only Company Membership once|F11|I2_ConfigurationAndServiceAuthority; I8_ReceiptReadAndUserBoundary; R3_AmqpsLeastPrivilegeAndCurrentBillingCompanyE2E|I2/I8/R3 TRX;E10–E16/E20/E23|Passed;Existing finalized Company runtime read-only;real IAM deployment/merchant availability/UAT unverified|
|R-FIN|R-FIN:three party flows,immutable snapshot,server remaining balance|FU01|U1|E03|Passed;pure/controlled only|
|R-CFG|R-CFG:ownTenant AA,controlled metadata,half-open periods|FU02|U2|E03|Passed;pure/controlled only|
|R-TRUST|R-TRUST:exact RS256/live IAM,HMAC/TLS/correlation and bounded HTTP|FU03|U3|E03|Passed;pure/controlled only|
|R-REF|R-REF:privileged refund within collected balance,exact two-sided matching|FU04|U4|E03|Passed;pure/controlled only|
|R-MSG|R-MSG:bounded v1/retry,UTCwindow,outstanding due reminder,strict TLS/binding|FU05|U5|E03|Passed;pure/controlled only|
## 23. Evidence Index

|Evidence ID|Area|Verification|Command / Method|Actual Result|Artifact / Location if available|Notes|
|---|---|---|---|---|---|---|
|E01|Restore|Dependencies|dotnet restore Billing solution|PASS|restore-final.log|No product secrets|
|E02|Build|Six projects|dotnet build --no-restore|0errors/0warnings|build-final.log|No Phase8 production/model changes|
|E03|Test runner|Current19 discoveries|dotnet test --no-build --logger trx|19 discovered =5 Unit+14Integration/System;19Passed/0Failed/0Skipped.|final/*.trx;tests-final.log|Nested Company belongs to R3|
|E04|PostgreSQL|Server/database|Owned runtime SQL|18.4;billing_payment_db|runtime/database-result.json|Shared DB untouched|
|E05|DB privilege|current_user/rolsuper|Application SQL|billing_payment_user;superuser=false|runtime/database-result.json|No admin to force verification|
|E06|Schema count|Business shape|information_schema public|17tables/164columns|runtime/database-result.json;I1|EF history excluded|
|E07|Migration|Applied history|__EFMigrationsHistory|1:20261003152741_InitialBillingPaymentSchema|runtime/database-migration.log|No new migration|
|E08|FK/CHECK|Catalog constraints|pg_constraint|17FKs/allRESTRICT;40CHECKs|runtime/database-result.json;I1|Internal only|
|E09|EF drift|Model comparison|dotnet-ef migrations has-pending-model-changes --no-build|No changes since last migration|ef-model.log|No shared DB writes|
|E10|HTTPS|localhost5105|Invoke-WebRequest defaultTLS|Health/UI/JSON200|runtime/https-result.json|No TLS bypass|
|E11|Health/readiness|DB/broker outage|Built API plus Compose stop/restart|health200;ready503 unavailable;recovered200|runtime/https-result.json;compose-result.json|External provider not liveness dependency|
|E12|Swagger|Actual gating/inventory|Enumerate JSON;Production GET|Dev41paths45operations200;ProductionUI/JSON404|runtime/swagger.json;compose-result.json|No public relay|
|E13|Docker|Fresh image/user/DNS/volume|Build,Compose,outage,recreate|PASS;appUID1654;DNSrabbitmq;volume retains queue/bindings|image-identity.txt;compose-result.json|Cached official resolved bases after registryEOF|
|E14|RabbitMQ|Native confirm/mandatory/ACK/DLQ/recovery|R1/R2;fresh Compose|Passed;Compose native publication/outage/recovery PASS|final/TRX;compose-result.json|At-least-once,not exactly-once|
|E15|AMQPS|Valid CA/wrong CA/name/downgrade/ACL|R3 production TLS factory|Passed|final/TRX;test-ca-public.json|Controlled local broker;exact trust cleanup required|
|E16|IAM/service JWT|RS256/live scope/no headers|U3/I2/I8 and read-only IAM audit|Passed;real deployment external|final/TRX;IAMbranch2c55962|No IAM writes/query|
|E17|MoMo contract|HMAC/TLS/correlation|U3/I5;official v3 docs|Controlled adapter tested;realSandboxNOTEXECUTED|final/TRX;production adapter|Query/Refund useTLS+correlation,not invented responseHMAC|
|E18|Settlement concurrency|Independent-host races/replay/rollback|I6/I7 realPostgreSQL|Passed|final/TRX|Atomic financial/history/event writes|
|E19|Refund concurrency|Reservations/execution/recovery/rollback|I9/I10 realPostgreSQL|Passed|final/TRX|Gross original payment and receipt preserved|
|E20|Billing→Company E2E|PAID→ACTIVE/duplicate/commit barrier|R3 current Billing image/read-only Company harness|Passed|phase8/e2e evidence copied from fresh R3|No Company build/source write|
|E21|Security scan|Production/config/docs call paths|rg + manual classification|PASS — classified security/secret publication scan;no actual secret or bypass|security-scan.json|Negative examples/test-only fixtures classified|
|E22|Secret scan|Publication content|Key/JWT/credential URI/file scans|CheckpointPASS;PASS — classified security/secret publication scan;no actual secret or bypass|checkpoint-secret-scan.json;final-secret-scan.json|Ignored evidence never staged|
|E23|Company/IAM preservation|416trackedCompany SHA256/branch/HEAD/status;IAMref/files|Read-only manifests|PASS — Company416/416hashes,branch/HEAD/status preserved;IAM and frozen Billing unchanged|company-before.json;preservation-final.json|Company baseline clean2a5fa22ba969537fa56cacb527ab380c1217eebd|
|E24|Git|Checkpoint/final local/remote|fetch/ls-remote/rev-parse/status|Checkpoint520375b1a80b122c90b800babf783f3b2165a057=remote;final SHA in execution result|checkpoint-publication.json;final-publication.json|Normal push only|

Artifacts are ignored support. Material outcomes,procedures and limitations appear directly here;future report generation must not open artifacts/source to infer values. Official protocol references checked2026-10-04: [Create/IPN](https://developers.momo.vn/v3/docs/payment/api/wallet/onetime/),[Query](https://developers.momo.vn/v3/docs/payment/api/payment-api/query/),[Refund](https://developers.momo.vn/v3/docs/payment/api/payment-api/refund/),[Result codes](https://developers.momo.vn/v3/docs/payment/api/result-handling/resultcode/).

## 24. Defects and Resolved Issues

|Issue|Classification|Resolution / Current Status|
|---|---|---|
|Aggregate162 vs explicit164|Historical arithmetic defect|Corrected164;no column removed|
|Registry EOF for Ryuk/MCR tag metadata|External tooling obstacle|Test-only Ryuk disabled with explicit disposal;official cached resolved base images;no product auth/TLS bypass|
|Interrupted test run|Incomplete evidence|Diagnostic only;fresh full runner required|
|Default broker log readiness stalls despite boot/TCP ready|Test harness defect|RabbitMqFixture uses internal broker TCP readiness plus native AMQP authentication with90s wait/120s start timeout;no assertions removed or discovery added|
|Build attempted while hung testhost locked DLLs|Diagnostic execution issue|Owned hung testhost stopped;fresh rebuild0errors/0warnings|
|Windows temporary CA confirmation|OS trust prerequisite|Exact current certificate approval then exact removal;never trust-all|
|New production defects|None confirmed by final source audit|Passed;final gates still apply|

## 25. Current Limitations

**MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE.** No external real-money success. User/service public trust,merchant secret references/callbacks,broker credential/CA and worker cadence require external deployment. Missing trust fails closed503. Controlled IAM HTTP is not remote live deployment verification. Local AMQPS is not external production broker verification. No human UAT/sign-off,performance SLA,LOC/KLOC/coverage metrics,Receipt PDF or Notification delivery. Pending intents may coexist;verified settlement prevents overpay/duplicate allocation. Service JWT jti is not persisted single-use auth:shortTTL+business idempotency,not exactly-once authentication.

## 26. Deferred Work

External environment/product adoption:optional safe real MoMo Sandbox;production merchant/trust/AMQPS deployment;human acceptance;unwired Event/Platform producers/downstream consumers;Receipt document generation;Notification delivery;Membership refund/renewal/proration policy. Implemented Receipt/Refund/reconciliation,production user adapter,RabbitMQ correctness and controlled Billing→Company E2E are not deferred.

## 27. Final Persistence Snapshot

PostgreSQL18.4;database billing_payment_db;current_user billing_payment_user;superuser=false.17business tables/164business columns;1migration20261003152741_InitialBillingPaymentSchema;17internalRESTRICTFKs;40CHECKs;0externalFK. EF no changes since last migration. Phase8 Domain/mappings/migration unchanged.

|Persistence Field|Actual Value|
|---|---|
|Database Engine|PostgreSQL|
|Version|18.4 (Debian18.4-1.pgdg12+1)|
|Database Name|billing_payment_db|
|Application DB User|billing_payment_user|
|Superuser Status|false / non-superuser|
|Business Tables|17|
|Business Columns|164|
|Migration Count|1|
|Migration Names|20261003152741_InitialBillingPaymentSchema|
|Internal FK Count|17|
|Delete Behavior|RESTRICT for all17|
|External FK Count|0|
|CHECK Count|40|
|EF Drift|NONE|
|Verification Status|PASS — fresh owned PostgreSQL runtime with application identity|

|Business Table|Named Columns|
|---|---:|
|ChargeRule|11|
|InboxMessage|13|
|Invoice|20|
|InvoiceLine|8|
|InvoiceStatusHistory|8|
|OutboxMessage|11|
|PaymentAllocation|5|
|PaymentChannel|6|
|PaymentIntent|13|
|PaymentReminder|6|
|PaymentTransaction|12|
|PaymentWebhookEvent|9|
|Receipt|6|
|ReconciliationBatch|7|
|ReconciliationItem|8|
|Refund|10|
|TenantPaymentConfiguration|11|
|TOTAL|164|

Previous 162-column target was corrected to 164 because the explicit 17-table schema contains 164 named columns; no business column was removed.

Unique source/request/provider/reference indexes,Invoice concurrency version,active-default partial index and money/party/provider CHECKs preserved. No table18,new migration or data recreation. Owned disposable stores used;shared/public databases not dropped.

## 28. Final Runtime/API/Docker Snapshot

Trusted HTTPS https://localhost:5105;SwaggerUI/JSON200,41paths45operations. ProductionUI/JSON404. /health200 independent of DB/broker; /health/ready200 healthy,503 unavailable DB/enabled broker,200 after recovery. ContainerHTTP8080,USERapp UID1654. Separate RabbitMQ4.3.4,Docker DNSrabbitmq;canonical/externalCompose valid. Fresh persisted PAID Outbox reaches real broker;sameUUID recovers stop/start;named volume retains user/vhost/durable queues/bindings after recreate. No server embedded in app image.

Fresh app imageSHA256 ab5b5a626e3fa640e1035846f6fc90c5bd73edcc577d4a6ad13d59f84e5b435d. Canonical Dockerfile unchanged;ignored equivalent harness resolved official sdk8.0 digest78235e09001f52b6592c458ac010775ebac6725422e80cd0c1650590f67b2743 and aspnet8.0 digest2f202e1169ec507bdc07007cf68c14d0ff3a098110b17c460a60185e1f36a9d1 after metadataEOF. No certificate,credential or private key embedded.

## 29. Final Security Snapshot

User adapter:externalRS256 issuer/audience/kid/publicRSA≥2048;UUIDsub/sid/sst/jti;boundedJWT/lifetime/iat/nbf;live uncached IAM profile and exact scoped permissions. IAM checks ACTIVE/verified account,session/device revocation/stamp/expiry/MFA. CUSTOM denied until an authoritative Billing delegation catalog exists. SYSTEM AA ownTenant;BO entitled Company payer/read only;SA intended Platform/global operations only. No X-Role/Tenant/Company authority. IAM read-only branch2c55962,not imported.

Service adapter:publicRSA only,audience billing-payment-service,TTL≤300s,exact Company service/narrow permission,optional tenant_id. Missing trust503;invalid401;forbidden403. Billing never holds caller signing private key.

MoMo:two fixed validated HTTPS endpoints;30s timeout,bounded JSON/no redirects. Canonical UTF8HMAC-SHA256,fixed-time comparison,Create/IPN signature verification. Query/Refund response authority is normal verified TLS plus exact financial correlation;no invented response signature. Only correlated success commits money. External secretReference resolution;raw provider error/signature/token/credentials never API/log/durable payload.

AMQPS:TLS1.2/1.3,AcceptablePolicyErrors.None,hostname/chain/revocation validation;Production plaintext denied. Exact exchange/topic ACL,non-admin/no-guest/no-impersonator runtime identity,native broker-validated UserId. Native-confirmed mandatory Outbox;Inbox manual ACK after commit,bounded retries/inspectableDLQ. Safe category/id/count logs only,no whole payload or secrets. No cross-service DB/no certificate bypass. PASS — classified security/secret publication scan;no actual secret or bypass;PASS — Company416/416hashes,branch/HEAD/status preserved;IAM and frozen Billing unchanged.

|Security Area|Control|Verification|Result|Limitations|
|---|---|---|---|---|
|IAM RS256|External publicRSA≥2048;RS256only|U3/I8 productionadapter|PASS|ControlledIAMHTTP;realdeployment external|
|Issuer/audience/kid|Exact match,lifetime/UUIDclaims|U3 invalid-key/claims/lifetime variants|PASS|Oneacceptedkey;noJWKS/overlap invented|
|Permission/session lookup|Live uncached profile/scoped role;IAM revocation/stamp/MFA authority|U3/I8 revoked/foreign/dependency variants|PASS|Noauthoritycache;IamBaseUrlexternal|
|Tenant/Company authorization|SYSTEM roles,exact scoped resource|I2/I4/I5/I8/I9/I10|PASS|Invoiceadmin readsSA/AAonly;CUSTOMfinancialdelegationdenied|
|Spoofed headers|IgnoreX-Role/User/Tenant grants|U3/I2/I8 negativeheaderassertions|PASS|Selectorschoosecontextonly|
|ServiceJWT|RS256 exactCompany/sub/audience/scope/TTL/Tenant|U3/I2 realverifier|PASS|Signingkeycaller-owned;jtinotsingleuse|
|MoMoHMAC|CanonicalUTF8SHA256/fixedtime;Create/IPNvalidation|U3/I5/I6|PASS|Controlledprovider,notSandbox|
|MoMoHTTPS|Fixedendpoints/defaultTLS/noRedirects/boundedtimeouts|U3;productionadapteraudit|PASS|Query/RefundnoinventedresponseHMAC|
|AMQPS|TLS1.2/1.3 normalOSvalidation|R3 realbroker|PASS|Localcontrolleddeployment|
|CAvalidation|Trustedchainandrevocation|R3 valid/wrongCA+signedCRL|PASS|TemporaryCAremoved|
|Hostnamevalidation|ExactTLSservername|R3 wrongname|PASS|Noacceptanycallback|
|Downgradeprevention|ProductionplainAMQPinvalid|U5/R3|PASS|PlainallowedonlyDevelopment/Testing|
|Brokerleastprivilege|Noadmin/guest/impersonator;exactexchange/topic/nativeUserId|R1/R3 forbiddenexchange/topic403|PASS|ProductionACLdeploymentexternal|
|Secretredaction|Externalreferences,noactualkey/JWT/credentialURI in tracked169paths|Finalsecret scan|PASS|Generatedtestmaterialignored/transient|
|Error/logredaction|SafeCategory/ID/count;Authorizationredacted|U3/I11/sourceaudit|PASS|NoHTTP/protocolsecrettranscript|
|Cross-serviceDB prohibition|NoforeignDB/FK/ProjectReference|Source scan/17FKaudit/manifest|PASS|Companyruntimecopiedread-only|
|Dockernonroot|USERapp UID1654|FreshCompose id/nonembeddedbroker|PASS|Deploymentorchestratoroutsidecurrentaudit|

|Authority boundary|Current allowed policy|
|---|---|
|ChargeRule/Tenant receiving configuration|SYSTEM AA ownTENANT only|
|Invoice catalog/detail/by-source reads|SYSTEM SA PLATFORM or AA ownTENANT;BO/CUSTOM denied|
|Invoice lifecycle actions|SYSTEM AA ownTENANT only,currentVersion and state|
|Payment initiation|SYSTEM BO exactCompanypayer or AA exactTenantpayer;SAreader is not payer|
|Payment read/refresh,history,Receipt issue/read,Refund read|PaymentRules.Access(false):entitledpayer or scopedSA/AA|
|Refund administration|AA ownTenant MEMBERSHIP_FEE/EVENT_FEE;SA PLATFORM_SUBSCRIPTION|
|Global reconciliation/recovery|SYSTEM SA PLATFORM only|
## 30. Git/Release Snapshot

|Field|Value|
|---|---|
|Branch|feature/implementation_BillingPaymentService|
|InitialHEAD|3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788|
|Initial counts|148pending=14modified+134untracked;0staged|
|Initial remote/ancestry|LOCAL_ONLY:target absent;normal new branch publication|
|Checkpoint classified files|100Billing source+40Billingtests+5docs+3Billing-ownedCompose=148|
|Excluded|Ignored artifacts/bin/obj/TRX/log/cert/key/credential files;Company/IAM changes|
|Checkpointscan/staging|PASS;148exact paths;diff--cached--checkPASS|
|CheckpointSHA|520375b1a80b122c90b800babf783f3b2165a057|
|Checkpointmessage|feat(billing-payment): complete implementation through phase 7|
|Checkpointpush/remote|PASS;remote520375b1a80b122c90b800babf783f3b2165a057=local|
|Upstream|origin/feature/implementation_BillingPaymentService|
|Phase8trackedscope|Five canonical Billing Markdown files+RabbitMqFixture internalTCP/nativeAMQP readiness and bounded-startup fix;6files,no production/model changes|
|Finalcommitmessage|chore(billing-payment): finalize phase 8 release readiness|
|FinalSHA/remoteproof|`<TBD — authoritative SHA recorded in Phase 8 final execution result>`|
|Finalstatus|Authoritative execution result records clean local==remote after final authorized publication|
|Final Modified Count|0 — confirmed by final post-commit execution gate|
|Final Untracked Count|0 — confirmed by final post-commit execution gate|
|Final Staged Count|0 — confirmed by final post-commit execution gate|
|Local == Remote|Confirmed after normal final push;authoritative SHA recorded in Phase8 execution result|
|Force Push Used|No|
|Company Preservation|PASS:416/416trackedhashes,branch/HEAD/status unchanged|
|IAM Preservation|PASS:reference tree and working files unchanged;noIAMDBquery|
|Safety|No branch switch/force push/pull/merge/rebase/reset/clean/stash;local Git author unchanged|

## 31. Final Release Readiness

READY FOR CURRENT IMPLEMENTED BILLING SERVICE SCOPE. Final publication proof is recorded by Phase8 execution;real production merchant/UAT not claimed.

Technical implemented-scope readiness is distinct from production merchant reachability,UAT and human sign-off. Environment limitations in§25 remain explicit and do not erase implemented controlled workflow proof.

## 32. Administrative/Human Sign-off

|Field|Value|
|---|---|
|Prepared By|`<TBD>`|
|Technical Verification By|Technical execution agent;not official human tester|
|Official Tester|`<TBD>`|
|Reviewer|`<TBD>`|
|Approver|`<TBD>`|
|UAT Representative|`<TBD>`|
|Official Execution/Review/Approval Dates|`<TBD>`|
|Technical Verification Date|2026-10-04|
|Human Sign-off Status|`<TBD>` — not performed|
|UAT Result|N/A — NOT PERFORMED|
|Formal Rounds2/3|N/A — not performed|

## REPORT 5 GENERATION INSTRUCTION

A future AI receives actual blank Office templates later. This Markdown defines authoritative values and is sufficient without rereading source/artifacts or guessing missing report values.

A. Software Test Documentation:use Document Metadata,Record of Changes,Scope,Strategy,Types,Levels,Supporting Tools,Test Plan,Human Resources,Environment,Milestones,curated Test Cases,Reports/Statistics,Limitations/Deferred Work from§§1–33.

B. Unit Test workbook:use Metadata,Unit Function List,only5 curated Formal Unit Cases,Unit Statistics and LOC/KLOC/Coverage fields. Map Requirement,Class,Function,Description,Precondition,Input,Expected,Actual,N/A/B Test Type,Status,Tester,Execution Date,Defect,Notes. Preserve N/A for unmeasured metrics;secondary variations never create extra cases.

C. Non-Unit Test Report:use Metadata,Changes,11-case Non-Unit List,Statistics and detailed Integration/System/API/Security/Runtime Cases. Map Feature,Module,Requirement,Description,Preconditions,Role,Endpoint,Test Data,Detailed Procedure,Expected,Actual,Status,Round1 result/date/tester,Round2/3 fields,Evidence,Defect,Limitations,Notes.

Rules:preserve every `<TBD>` and N/A;do not invent values,people,dates,UAT,formal rounds,LOC/KLOC/coverage or secrets. Use only CURRENT AUTHORITATIVE RESULT;historical phases never sum. Automated19 and formal16 are different inventories and never added;nested/subsets do not increase counts. Unit workbook5curated cases,non-Unit workbook11curated cases. Do not expand old101 discoveries,expose secrets or reread code to guess unknown metadata.
