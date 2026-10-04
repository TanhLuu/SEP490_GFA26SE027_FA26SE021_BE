# Billing & Payment — Test Report Master Source

> Phase7 alignment: §6 is the only current authoritative execution result. Detailed Phase1–6 inventories, formal cases, statistics and limitations elsewhere are HISTORY until Phase8 reconciliation; their 101-test counts and earlier user/Company deferrals do not describe the current suite. No formal cases were added in Phase7.
>
> FINAL REPORT 5 CONSOLIDATION DEFERRED TO BILLING PHASE 8
## 1. Document metadata and authority

| Field | Value |
|---|---|
| Project name | BizConnect |
| Service scope | Billing & Payment Service through Phase7; current result in §6; retained Phase1–6 formal inventory is HISTORY |
| Project code | <TBD> |
| Document code | <TBD> |
| Version | <TBD> |
| Created By | <TBD> |
| Reviewer | <TBD> |
| Issue date | <TBD> |
| Official tester | <TBD> |
| Official execution/report date | <TBD> |
| Technical verification date | 2026-10-04 |
| Sign-off / UAT | <TBD> / NOT PERFORMED |


This canonical Markdown supplies structured source for Report5_Test Documentation.docx, Report5_Unit Test.xls and Report5_Test Report.xlsx. No Word/XLS/XLSX generated here. Administrative metadata remains <TBD>; technical CI/CLI execution is not a human tester/date/sign-off.

Authority: supplied self-contained Phase6 requirements, retained Phase5.1 policy-resolution requirements, retained Phase5 requirements, complete frozen 17-table schema and actual source; protocol details verified against official MoMo public docs. No reliance on inaccessible SRS/BA/private workbook. [Create/IPN](https://developers.momo.vn/v3/docs/payment/api/wallet/onetime/), [Query](https://developers.momo.vn/v3/docs/payment/api/payment-api/query/), [result codes](https://developers.momo.vn/v3/docs/payment/api/result-handling/resultcode/), checked2026-10-04.

Previous 162-column target was corrected to 164 because the explicit 17-table schema contains 164 named columns; no business column was removed.

## 2. Record of changes / history

| Phase | Historical result | Change |
|---|---|---|
| Phase1 |8passed|Frozen persistence and HTTPS baseline|
| Phase2 |15passed|Rules/catalog/Tenant receiving config/seed|
| Phase3 |24passed:6Unit18Integration|Invoice/source contract/lifecycle/outbox|
| Phase4 |Historical13Unit+31Integration=44passed/0failed/0skipped;24API cases nested|RS256 service auth,PaymentIntent,MoMo Create/Query/IPN,verified atomic settlement,expanded tests and Report5 source|
| Phase5 |Historical60/60:17Unit+43Integration;36API subset|Receipt/refund/transaction-query reconciliation and external trust/secret contract|
| Phase5.1 |HISTORY:63/63;17Unit+46Integration;39APIsubset|Narrow internal Membership Fee policy resolution; no persistence or invoice-contract change|

| Phase6 baseline |HISTORY87/87:21Unit+66Integration;42API subset;brokerBLOCKED then|Transport-neutral core before latest explicit RabbitMQ approval|

Historical rows are previous documented results, not new executions or current totals. Phase4 read-only preflight reran all24baseline cases successfully before production writes. Swagger baseline18paths22operations is HISTORY; final inventory in §6.

Billing worktree E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE_BillingPayment; branch feature/implementation_BillingPaymentService; HEAD3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788 unchanged. Before79pending=7modified+72untracked,0staged. Phase4 final99pending=9modified+90untracked,0staged; original Phase1–3 pending files were not discarded.

HISTORY Phase5.1 Company preservation snapshot: E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE; branch feature/implementation_CompanyMembershipService; sameHEAD. 392 Git-visible files SHA256 unchanged,0added,0deleted;124pending=7modified+117untracked and porcelain unchanged,0staged. No stage/commit/push/branch switch/pull/reset/clean/stash/merge/rebase. Other services untouched.

Phase5.1 pre-write baseline rerun:17Unit+43Integration=60pass/0failed/0skipped;SQL schema assertions17/164/1 and EFNONE passed. Trust gap confirmed:public ChargeRule required AA;only internal invoice create/read existed.

## 3. Test scope, product rules, assumptions

Phase6 continuation adds approved RabbitMQ.Client transport,confirmed persistent Outbox,manualACK/durableInbox retry,canonicalbroker container andreadiness recovery;existing reminder/scheduler/SA recovery preserved. Phase5.1 adds read-only Membership Fee policy resolution through production service JWT; Phase5 adds Receipt issue/read/idempotency, privileged Refund request/approve/reject/execute/recovery, partial/full refund accounting and on-demand transaction-query reconciliation; all Phase1–4 scope is retained.

Functional scope: ChargeRule controlled financial values/effective overlap, one MOMO channel, Tenant receiving config, seed safety, Invoice immutable snapshots/lifecycle, Company Membership Fee source idempotency; service trust and recovery; PaymentIntent eligibility/amount/destination/idempotency; signed MoMo Create/IPN and authenticated Query; PaymentTransaction/allocation/paidAmount/history/outbox, duplicate/replay/rollback/concurrency.

Nonfunctional scope: fail-closed auth, crypto/signature validation, least-authority scope, response/payload redaction, CT/timeouts/TLS endpoint restrictions, PostgreSQL isolation, cross-instance correctness, schema/model preservation, trusted local HTTPS, health and non-root Docker. Not measured: LOC, line/branch coverage %, production throughput/load/SLA, penetration-test completeness, external Internet payment availability. No invented coverage percentage.

Deferred:live CompanyPhase6 consumer/Inbox/Membership ACTIVE E2E,ProductionAMQPS deployment/ACL verification,liveend-userverifier,externaltrust/merchantcredentialdeployment,Notification/Event/Platformconsumeradoption,renewal/proration/refundMembershippolicy. CompanyPhase5clientalreadyexists; noCompanywrites. No UAT or real sandbox/production financial transaction.

Assumptions/limits: official captureWallet autoCapture one-step, VND integer1000–50000000. Current initiation always server remaining; no arbitrary partial amount from user. Legacy partial regression arranges an existing persisted200000attempt; controlled signed provider result must exactly match it, then next initiation requests300000remaining. It is fixture evidence, not a fabricated live MoMo partial transaction.

Real user identity is still unconfigured: anonymous401/runtimeBearer503. Test end-user verifier exists only in test assembly. Service authentication uses production RS256 verifier with ephemeral test keys. Missing deployment public key remains503, not bypass. Service jti not persisted as single-use auth replay key; short TTL/business idempotency, no exactly-once JWT claim.

One frozen migration, no model/persistence changes. Request locking guarantees approved application writers; direct SQL is not authorized production workflow. Pending intents may coexist; settlement prevents double allocation/overpay, with refund/cancel remediation deferred.

## 4. Test strategy, levels and completion criteria

| Level | Objective | Techniques | Completion |
|---|---|---|---|
| Unit |Pure rules/signing/verified service claims and adapters|Grouped normal/abnormal/boundary/security assertions; known HMAC vector; local HTTP handler; generatedRSA|All discovered Unit cases pass, no live provider network|
| Integration |Real PG persistence + API auth/workflows|Single migration, SQL constraints, transactional fault injection, WAF endpoints, independent host races|All discovered Integration cases pass; schema17/164/1 and no drift|
| System technical checks |Built HTTPS/process/image behavior|Default TLS GETs,actual Swagger enumeration,DB-unavailable liveness,non-root Docker|health/UI/JSON200,actual inventory,appUID1654HTTP8080; external registry issue classified|
| UAT/live provider |Future environment/product acceptance|Not executed|N/A until trusted user/caller and MoMo credentials available|

Controlledimplementationcriteria: final restore/build successful0errors0warnings; all final discovered tests pass with0failed0skipped; frozen model/migration SHA256 unchanged; real PostgreSQL physical baseline proved; duplicate/race/rollback exact counts; sanitized protocol errors; five canonical docs aligned; Company preservation; no Git publication actions.

## 5. Plan, resources and environment

| Item | Current observed value |
|---|---|
| Agent technical responsibility |Implement/run/audit/document only Billing worktree; no human UAT attribution|
| Product reviewer / official tester |<TBD>|
| Technical milestones |Read-only preflight→baseline test→official protocol audit→implementation→controlled tests→PG/EF/HTTPS/Docker→docs/hash/secret scan|
| Schedule |Technical execution2026-10-04; official dates/milestones<TBD>|
| Host |Windows,PowerShell,VSCode/DockerDesktop; shared postgres-pgvector preserved|
| SDK / target |dotnetSDK10.0.401;net8.0 target,6projects|
| EF tools |EFCore8.0.11,NpgsqlEF8.0.8,dotnet-ef8.0.11|
| Added dependencies |RetainedMicrosoft.IdentityModel.JsonWebTokens8.14.0;Microsoft.Extensions.Http8.0.1;RabbitMQ.Client7.2.2 Infrastructure;Testcontainers.RabbitMq4.15.0 Integration;InfrastructureFrameworkReferenceMicrosoft.AspNetCore.App hosting/healthchecks|
| Test tools |xUnit2.9.2,runner2.8.2,TestSDK17.11.1,Mvc.Testing8.0.11|
| PostgreSQL |18.4(Debian18.4-1.pgdg12+1),test-owned containers/databases|
| Identities |Integration bootstrap billing_persistence_test in isolated test container; independent runtime migration/inspection billing_payment_user NOSUPERUSER/NOCREATEDB/NOCREATEROLE|
| Docker engine |29.6.2;cached official MCRSDK/ASP.NET8.0 digests;Microsoft.NETCore.App/Microsoft.AspNetCore.App8.0.31|
| Transport |RealMoMoPaymentClientwithcontrolledHTTP/HMACfixture;Outboxportwithcontrolledeventtransport;production RabbitMQ adapter,real disposable/Docker broker verified|
| Runtime |HTTPSlocalhost5105 defaultTLS;DockerHTTP8080USERappUID1654|
| Reports |Canonical Markdown+ignored TRX/JSON/logs;Report5 artifact generation deferred|
| Risk |LiveCompany/user/MoMo deployment deferred;freshMCRtagEOF,build using resolved officialdigests|
| Defect reporting |Real defects described in §13; formal fieldsDefect=N/A if no tracked ticket; no fabricated ticket IDs|

## 6. CURRENT AUTHORITATIVE RESULT

Fresh Phase7 execution: 2026-10-04. Restore PASS; build **0 errors / 0 warnings**. Full suite ran without a filter; no skipped tests. Latest evidence is under ignored .artifacts/billing-payment/phase7/.

| Assembly | Discovered | Passed | Failed | Skipped |
|---|---:|---:|---:|---:|
| BizConnect.BillingPayment.UnitTests | 5 | 5 | 0 | 0 |
| BizConnect.BillingPayment.IntegrationTests | 14 | 14 | 0 | 0 |
| **Total** | **19** | **19** | **0** | **0** |

Baseline 101 =24 Unit+77 Integration passed before edits. All 101 named assertion methods are retained and explicitly invoked by 19 coherent workflows; discovery reduced by82, no unique assertion method deleted, no Theory-row counting or filtering trick. API subset10 and real-RabbitMQ subset3 are included in14 Integration, never added twice. One Company runtime scenario runs inside R3, not as an extra Billing discovered test. The per-method merge inventory is phase7/test-inventory.json.

| Current verification | Actual result |
|---|---|
| Worktree/branch/HEAD | Existing Billing worktree; feature/implementation_BillingPaymentService; 3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788; no branch switch |
| Git gate/final | Before138=12modified+126untracked; after148=14modified+134untracked; staged0 throughout. Phase7 delta31 changed/8 new/0 deleted; exact list phase7/changed-files.txt |
| PostgreSQL |18.4 (Debian18.4-1.pgdg12+1); actual migration/inspection billing_payment_user NOSUPERUSER/NOCREATEDB/NOCREATEROLE in isolated owned runtime/Compose state |
| Frozen persistence |17 business tables,164 business columns,1 unchanged migration 20261003152741_InitialBillingPaymentSchema;17 internal RESTRICT FKs,0 external,40 CHECK; EF no pending changes |
| User identity |Production adapter added: actual IAM RS256 contract, external exact issuer/audience/kid/SPKI public key; UUID sub/sid/sst/jti, iat/nbf/exp. Role/scope are absent from JWT and resolved via live HTTPS /api/accounts/me + scoped /api/accounts/me/permissions; no authority cache |
| Deployment identity status |Adapter implemented and verified using controlled IAM responses. Real IAM runtime/key deployment is not configured here: missing trust503; anonymous/invalid/revoked401. No real end-user session issuance or live IAM process verification claim |
| Financial authority |SYSTEM SA@PLATFORM for allowed Platform operations; AA own Tenant only; BO own Company payer/read only; CUSTOM denied absent actual Billing delegation; UNIT denied tenant-wide administration. Context query selects, never grants; forged identity headers do not authenticate |
| Service JWT |Production RS256 retained; issuer/audience/kid/signature/time/service/narrow scope/Tenant verified; unknown key, wrong key/alg/issuer/audience, expiry, missing scope rejected; rotation tested |
| TLS broker |Controlled RabbitMQ4.3.4: proper ephemeral CA/SAN/CRL and external ephemeral user; native strict chain/name/revocation validation. Valid certificate succeeds; wrong CA and hostname mismatch fail with TLS authentication error; Production plain-AMQP downgrade rejected |
| Least privilege/topology |Runtime publisher no admin/management/impersonator tag; exact configure/write/read plus topic routing allowlist tested, unauthorized exchange/routing denied. Existing durable topic bizconnect.events.v1/DLX bizconnect.dlx.v1, mandatory/native confirms/persistent delivery/manual ACK/durable retry preserved. Real external Production ACL deployment remains unverified |
| Billing→Company |Current Billing Phase7 image Outbox→real RabbitMQ→unchanged Company Inbox→Membership ACTIVE; same eventUUID duplicate leaves History/Outbox/activatedAt unchanged; ACK follows committed transaction. Disposable runtime only |
| MoMo/security |Only official HTTPS Wallet v2 endpoints;30sec bounded HTTP,CT,no redirects/default certificate validation,64KiB response cap,stable sanitized errors/external secret references. IPN/Query correlation, replay, settlement/refund races, SA recovery and input bounds retain focused assertions |
| Timestamp |Existing UTC microsecond normalization already handles PostgreSQL precision; submicrosecond source retry assertion retained. No timestamp/model/schema edit |
| HTTPS/Swagger |https://localhost:5105 default TLS; live200/ready200; Development UI/JSON200,41paths/45operations; Production UI/JSON404 |
| Docker/Compose |Current image non-root app/UID1654/HTTP8080; separate healthy RabbitMQ/PG, Docker DNS. Official resolved cached .NET image digests used after mutable-tag registry EOF; canonical Dockerfile unchanged. Named broker volume recreate preserves topology |
| Outages |DB/broker unavailable: liveness200/readiness503; broker recovery ready200 and same persisted eventUUID published |
| Preservation |Company413 Git-visible SHA256/status/branch/HEAD unchanged,152pending0staged; IAM tree unchanged; all outside-Billing source hashes unchanged; Domain/EF/migration unchanged |
| Scan |No production TLS bypass, private-key literal, identity-header trust, unsupported provider, cross-service DB or ProjectReference addition. Final image36 files, no credential/private certificate/artifact file; test CA/credentials transient and controlled |
| Coverage/evidence |U1–U5 financial/policy/crypto/refund/messaging;I1–I11 realPG/config/source/invoice/payment/settlement/races/receipt/refund/reconciliation/health;R1 publish/Inbox,R2 outage/claim/replay,R3 AMQPS+Company. Fresh TRX verified_net8.0_20261004151615.trx and verified_net8.0_20261004151744.trx |
| Documentation/Git |Five canonical Markdown files aligned; no extra Phase7 report Markdown; no stage/commit/push or destructive Git action |

MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE

Deployment of actual IAM public trust, external Production AMQPS credentials/certificates/ACL and MoMo merchant secrets remains an external release prerequisite; controlled success is not evidence of a production endpoint. No Notification/Event/Platform consumer delivery is claimed.

**FINAL REPORT 5 CONSOLIDATION DEFERRED TO BILLING PHASE 8**

Phase8 will reconcile this single canonical test-report Markdown and curate the final Report5 cases/export readiness. Existing formal-case inventory is retained as HISTORY; no final Report5 consolidation or artifact generation was performed.

## 7. Frozen persistence inventory

| Table | Columns |
|---|---:|
|ChargeRule|11|
|Invoice|20|
|InvoiceLine|8|
|InvoiceStatusHistory|8|
|PaymentChannel|6|
|TenantPaymentConfiguration|11|
|PaymentIntent|13|
|PaymentTransaction|12|
|PaymentAllocation|5|
|PaymentWebhookEvent|9|
|Receipt|6|
|Refund|10|
|ReconciliationBatch|7|
|ReconciliationItem|8|
|PaymentReminder|6|
|InboxMessage|13|
|OutboxMessage|11|
|**17tables**|**164**|

No table18,manual-payment tables,newmigration,foreignDBrelations or stored provider credentials. Financial NUMERIC/UUID/TIMESTAMPTZ/enum constraints remain original. Existing provider_reference/client_request_id/provider_transaction_id/event uniqueness reused.

## 8. HISTORY — Phase6 automated inventory

Exactly101fresh runner records:24Unit+77Integration;35Infrastructure(including11RealBroker)+42API subset. StableAUTO001–087 retained;AUTO088–101 appended. Exact class/method from final TRX. RealBroker class has actual xUnit Trait Category=RealBroker;other categories are reporting partitions,not invented traits. Formal groups are representative,not a second test total.

|Report ID|Assembly/project|Exact class|Exact method|Suite/category|Feature|Objective|Formal case|Result|Evidence|
|---|---|---|---|---|---|---|---|---|---|
|AUTO-001|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests|Authorization_FailsClosedScopesResourcesAndRejectsMassAssignment|API Integration|ConfigurationWorkflow|Authorization — Fails Closed Scopes Resources And Rejects Mass Assignment|TC-002|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-002|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests|ChargeRules_ValidateFilterHistoryAndConcurrentOverlap|API Integration|ConfigurationWorkflow|Charge Rules — Validate Filter History And Concurrent Overlap|TC-003|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-003|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests|DevelopmentSeed_IsGatedDeterministicConcurrentAndNonDestructive|Infrastructure|ConfigurationWorkflow|Development Seed — Is Gated Deterministic Concurrent And Non Destructive|TC-004|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-004|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests|MoMoDescriptor_ContainsOnlyExternalReferencesAndNoExecution|Infrastructure|ConfigurationWorkflow|Mo Mo Descriptor — Contains Only External References And No Execution|TC-004|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-005|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests|TenantConfigurations_ValidateSafeMetadataAndAtomicDefaults|API Integration|ConfigurationWorkflow|Tenant Configurations — Validate Safe Metadata And Atomic Defaults|TC-002|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-006|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.HealthTests|Health_ReturnsOk_WithoutDatabaseConnection|API Integration|Health|Health — Returns Ok — Without Database Connection|TC-015|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-007|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests|ConcurrentSourceRetries_AcrossIndependentHostsCreateExactlyOneInvoice|API Integration|InvoiceWorkflow|Concurrent Source Retries — Across Independent Hosts Create Exactly One Invoice|TC-007|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-008|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests|DraftAdministration_ValidatesTotalsPreservesCreationHistoryAndIssuesMembershipEvent|API Integration|InvoiceWorkflow|Draft Administration — Validates Totals Preserves Creation History And Issues Membership Event|TC-006|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-009|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests|InvoiceApiAuthorization_IsScopedAndInternalEndpointRequiresVerifiedService|API Integration|InvoiceWorkflow|Invoice Api Authorization — Is Scoped And Internal Endpoint Requires Verified Service|TC-008|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-010|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests|LifecycleActions_WriteAtomicHistoryEventsProtectVersionsAndPaidFacts|API Integration|InvoiceWorkflow|Lifecycle Actions — Write Atomic History Events Protect Versions And Paid Facts|TC-006|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-011|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests|MembershipContract_ResolvesSnapshotRetriesAndConflictsWithoutDuplicatingFacts|API Integration|InvoiceWorkflow|Membership Contract — Resolves Snapshot Retries And Conflicts Without Duplicating Facts|TC-005|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-012|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests|MissingAmbiguousPricesAndInjectedAfterSqlFailure_DoNotLeaveFinancialRecords|API Integration|InvoiceWorkflow|Missing Ambiguous Prices And Injected After Sql Failure — Do Not Leave Financial Records|TC-005|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-013|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|ConcurrentIpn_AcrossIndependentHostsAppliesOneTransactionAllocationHistoryAndOutbox|API Integration|PaymentWorkflow|Concurrent Ipn — Across Independent Hosts Applies One Transaction Allocation History And Outbox|TC-013|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-014|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|ConcurrentQueryAndIpn_UsesCommittedStateInsteadOfStaleSnapshot|API Integration|PaymentWorkflow|Concurrent Query And Ipn — Uses Committed State Instead Of Stale Snapshot|TC-013|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-015|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|DuplicateProviderTransaction_OnDifferentIntentAndOverpaymentNeverDoubleAllocates|API Integration|PaymentWorkflow|Duplicate Provider Transaction — On Different Intent And Overpayment Never Double Allocates|TC-012|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-016|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|InvalidIpn_SignatureAmountPartnerRequestAndMalformedFieldsCannotMutateMoney|API Integration|PaymentWorkflow|Invalid Ipn — Signature Amount Partner Request And Malformed Fields Cannot Mutate Money|TC-011|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-017|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|PartialPayment_UsesExactVerifiedOutstandingAttemptThenNewIntentCollectsOnlyRemaining|API Integration|PaymentWorkflow|Partial Payment — Uses Exact Verified Outstanding Attempt Then New Intent Collects Only Remaining|TC-014|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-018|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|PaymentAccess_RejectsOverridesForeignScopesMissingConfigurationAndClosedInvoicesWithoutCallingProvider|API Integration|PaymentWorkflow|Payment Access — Rejects Overrides Foreign Scopes Missing Configuration And Closed Invoices Without Calling Provider|TC-010|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-019|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|PaymentLaunch_PreservesUnpaidInvoiceUsesSnapshotAndIdempotentRequestAcrossHosts|API Integration|PaymentWorkflow|Payment Launch — Preserves Unpaid Invoice Uses Snapshot And Idempotent Request Across Hosts|TC-009|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-020|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|PlatformAndEventDestinations_UseAuthoritativePayeeAndPlatformNeverUsesTenantConfiguration|API Integration|PaymentWorkflow|Platform And Event Destinations — Use Authoritative Payee And Platform Never Uses Tenant Configuration|TC-010|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-021|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|SettlementFailure_AfterSqlBeforeCommitRollsBackAllFinancialRecordsAndAllowsSafeRetry|API Integration|PaymentWorkflow|Settlement Failure — After Sql Before Commit Rolls Back All Financial Records And Allows Safe Retry|TC-012|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-022|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|SignedIpn_SettlesAtomicallyAndDuplicateReplayLeavesOneFinancialTransitionAndSafeEvent|API Integration|PaymentWorkflow|Signed Ipn — Settles Atomically And Duplicate Replay Leaves One Financial Transition And Safe Event|TC-011|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-023|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|UncertainCreate_QueryRecoversWithoutAnotherCreateOrRedirectFinancialAuthority|API Integration|PaymentWorkflow|Uncertain Create — Query Recovers Without Another Create Or Redirect Financial Authority|TC-014|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-024|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests|VerifiedTerminalFailure_CannotBeRewrittenAsSuccessAndQueryMismatchDoesNotPay|API Integration|PaymentWorkflow|Verified Terminal Failure — Cannot Be Rewritten As Success And Query Mismatch Does Not Pay|TC-012|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-025|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PersistenceTests|IdempotencyAndDestinationIndexes_RejectDuplicatesAllowNullReferences|Infrastructure|Persistence|Idempotency And Destination Indexes — Reject Duplicates Allow Null References|TC-001|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-026|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PersistenceTests|InitialSchema_ExactShapeAndConstraints_RollbackAndReapply|Infrastructure|Persistence|Initial Schema — Exact Shape And Constraints — Rollback And Reapply|TC-001|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-027|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PersistenceTests|InvoiceVersion_AdvancesOnUpdatesAndRejectsStaleWriter|Infrastructure|Persistence|Invoice Version — Advances On Updates And Rejects Stale Writer|TC-001|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-028|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PersistenceTests|MoMoOnlyAndFinancialPartyRules_RejectUnsupportedValuesAndInvalidAmounts|Infrastructure|Persistence|Mo Mo Only And Financial Party Rules — Reject Unsupported Values And Invalid Amounts|TC-001|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-029|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.PersistenceTests|ProviderEventsAndInboxOutbox_RoundTripJsonAndProtectFinancialReferences|Infrastructure|Persistence|Provider Events And Inbox Outbox — Round Trip Json And Protect Financial References|TC-001|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-030|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ScaffoldTests|DevelopmentSwagger_ExposesConfigurationInvoiceAndMoMoApis_WithoutDatabaseOrProvider|API Integration|Scaffold|Development Swagger — Exposes Configuration Invoice And Mo Mo Apis — Without Database Or Provider|TC-015|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-031|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ServiceBoundaryTests|InternalApis_ValidateRealServiceTokensNarrowPermissionsAndTenantScopeWhileDefaultRuntimeFailsClosed|API Integration|ServiceBoundary|Internal Apis — Validate Real Service Tokens Narrow Permissions And Tenant Scope While Default Runtime Fails Closed|TC-008|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-032|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.ConfigurationRulesTests|ActorScope_RequiresVerifiedSystemAssociationContext|Unit|ConfigurationRules|Actor Scope — Requires Verified System Association Context|UT-002|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-033|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.ConfigurationRulesTests|EffectivePeriodsAndMetadata_EnforceControlledFinancialContract|Unit|ConfigurationRules|Effective Periods And Metadata — Enforce Controlled Financial Contract|UT-001|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-034|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.DependencyInjectionTests|AddApplication_PreservesExistingRegistrations|Unit|DependencyInjection|Add Application — Preserves Existing Registrations|UT-003|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-035|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.InvoiceRulesTests|Lifecycle_AllowsOnlyApprovedTransitionsAndProtectsIssuedSnapshots|Unit|InvoiceRules|Lifecycle — Allows Only Approved Transitions And Protects Issued Snapshots|UT-004|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-036|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.InvoiceRulesTests|PartyAndSnapshotRules_EnforceAllThreeProductFlowsAndServerTotals|Unit|InvoiceRules|Party And Snapshot Rules — Enforce All Three Product Flows And Server Totals|UT-005|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-037|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.InvoiceRulesTests|TimestampAndServiceScope_AreExplicitAndDoNotDependOnCallerHeaders|Unit|InvoiceRules|Timestamp And Service Scope — Are Explicit And Do Not Depend On Caller Headers|UT-006|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-038|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.MoMoProtocolTests|CanonicalHmac_StableUtf8SignatureRejectsModifiedFieldsMissingValuesAndWrongKeys|Unit|MoMoProtocol|Canonical Hmac — Stable Utf8Signature Rejects Modified Fields Missing Values And Wrong Keys|UT-007|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-039|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.MoMoProtocolTests|ProductionHttpAdapter_SignsCreateQueryVerifiesCreateResponseAndIpnUsingControlledHttp|Unit|MoMoProtocol|Production Http Adapter — Signs Create Query Verifies Create Response And Ipn Using Controlled Http|UT-007|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-040|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.MoMoProtocolTests|ProviderFailure_SanitizesNetworkTimeoutMalformedJsonAndHonorsCancellation|Unit|MoMoProtocol|Provider Failure — Sanitizes Network Timeout Malformed Json And Honors Cancellation|UT-007|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-041|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.MoMoProtocolTests|RuntimeConfiguration_RequiresExternalSecretsAndHttpsCallbacksAndRejectsArbitraryProviderEndpoint|Unit|MoMoProtocol|Runtime Configuration — Requires External Secrets And Https Callbacks And Rejects Arbitrary Provider Endpoint|UT-007|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-042|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.PaymentPolicyTests|Collection_UsesRemainingVndAndRejectsClosedFractionalAndUnsupportedAmounts|Unit|PaymentPolicy|Collection — Uses Remaining Vnd And Rejects Closed Fractional And Unsupported Amounts|UT-008|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-043|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.PaymentPolicyTests|PaymentAuthority_IsVerifiedPayerOrScopedReaderNeverCustomOrSpoofedTenant|Unit|PaymentPolicy|Payment Authority — Is Verified Payer Or Scoped Reader Never Custom Or Spoofed Tenant|UT-008|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-044|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.ServiceAuthenticationTests|RealRs256Verifier_EnforcesIssuerAudienceSignatureAlgorithmLifetimeAndFailClosedKeyConfiguration|Unit|ServiceAuthentication|Real Rs256Verifier — Enforces Issuer Audience Signature Algorithm Lifetime And Fail Closed Key Configuration|UT-006|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-045|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Phase5SwaggerAndRuntimeAuth_AreProtectedWithoutBypass|API Integration|FinancialLifecycle|Phase5Swagger And Runtime Auth Are Protected Without Bypass|TC-024|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-046|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Receipt_IssuesOnceAcrossHostsValidatesPaymentAndPreservesHistory|API Integration|FinancialLifecycle|Receipt Issues Once Across Hosts Validates Payment And Preserves History|TC-017|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-047|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|ReceiptAndRefund_RejectPendingAndForeignInvoiceCorrelation|API Integration|FinancialLifecycle|Receipt And Refund Reject Pending And Foreign Invoice Correlation|TC-017|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-048|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Reconciliation_CleanBatchConcurrentRetryClosesWithoutFinancialMutation|API Integration|FinancialLifecycle|Reconciliation Clean Batch Concurrent Retry Closes Without Financial Mutation|TC-023|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-049|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Reconciliation_InvalidUnresolvedAndUnauthorizedRequestsFailSafely|API Integration|FinancialLifecycle|Reconciliation Invalid Unresolved And Unauthorized Requests Fail Safely|TC-023|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-050|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Reconciliation_MismatchMissingSidesStayNeedReviewWithoutBlindRepair|API Integration|FinancialLifecycle|Reconciliation Mismatch Missing Sides Stay Need Review Without Blind Repair|TC-023|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-051|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Refund_ExecuteRaceCallsProviderOnceRejectsInvalidCorrelationAndFinalFailure|API Integration|FinancialLifecycle|Refund Execute Race Calls Provider Once Rejects Invalid Correlation And Final Failure|TC-021|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-052|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Refund_PartialThenFullKeepsGrossCollectionReceiptAndAtomicEvents|API Integration|FinancialLifecycle|Refund Partial Then Full Keeps Gross Collection Receipt And Atomic Events|TC-019|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-053|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Refund_RecoveryCommitFailureRollsBackMoneyHistoryAndOutbox|API Integration|FinancialLifecycle|Refund Recovery Commit Failure Rolls Back Money History And Outbox|TC-022|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-054|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Refund_RejectAndInvalidRequestsDoNotCallProvider|API Integration|FinancialLifecycle|Refund Reject And Invalid Requests Do Not Call Provider|TC-018|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-055|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Refund_RequestIdempotencyReservationsAndAuthorizationAcrossHosts|API Integration|FinancialLifecycle|Refund Request Idempotency Reservations And Authorization Across Hosts|TC-018|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-056|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests|Refund_TimeoutRecoversSameProviderIdentityWithoutSecondExecute|API Integration|FinancialLifecycle|Refund Timeout Recovers Same Provider Identity Without Second Execute|TC-020|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-057|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.FinancialPolicyTests|ExternalSecretResolver_IsExactReferenceFailClosedAndRedacted|Unit|FinancialPolicy|External Secret Resolver Is Exact Reference Fail Closed And Redacted|UT-012|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-058|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.FinancialPolicyTests|ReconciliationMatching_RequiresIdentityAmountAndBothSides|Unit|FinancialPolicy|Reconciliation Matching Requires Identity Amount And Both Sides|UT-010|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-059|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.FinancialPolicyTests|RefundCanonicalization_UsesOfficialOrderInvariantUtf8AndStableIdentities|Unit|FinancialPolicy|Refund Canonicalization Uses Official Order Invariant Utf8And Stable Identities|UT-011|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-060|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.FinancialPolicyTests|RefundValidation_AuthorityAmountsAndCollectedPaymentAreRequired|Unit|FinancialPolicy|Refund Validation Authority Amounts And Collected Payment Are Required|UT-009|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-061|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.MembershipFeePolicyTests|PolicyAuthorization_UsesRealJwtNarrowScopeTenantRestrictionAndPreservesPublicUserBoundary|API Integration|MembershipFeePolicy|Real RS256 Company policy scope, invalid tokens, headers, missing trust and public AA boundary|TC-025|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-062|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.MembershipFeePolicyTests|PolicyResolution_FiltersAtServerUtcMinimizesResponseAndNeverWritesFinancialFacts|API Integration|MembershipFeePolicy|0/1 rules, server UTC boundaries, Tenant/tier/type/state filters, strict input and read-only minimal DTO|TC-026|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-063|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.MembershipFeePolicyTests|MultipleApplicableRules_FailClosedWithConflictAndNoFinancialSideEffects|API Integration|MembershipFeePolicy|Legacy ambiguous policy409, no free decision or financial writes|TC-027|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-064|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.DeliveryRulesTests|Envelope_PreservesEightFieldsAndRejectsMalformedOrOversizedContracts|Unit|DeliveryRules|Envelope PreservesEightFieldsAndRejectsMalformedOrOversizedContracts|UT-013|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-065|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.DeliveryRulesTests|Backoff_IsBoundedAndLegacyMetadataDoesNotBreakRecovery|Unit|DeliveryRules|Backoff IsBoundedAndLegacyMetadataDoesNotBreakRecovery|UT-014|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-066|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.DeliveryRulesTests|ScheduledWindow_UsesUtcGridAndStableBatchIdWithoutInventingCadence|Unit|DeliveryRules|ScheduledWindow UsesUtcGridAndStableBatchIdWithoutInventingCadence|UT-016|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-067|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.DeliveryRulesTests|Reminder_RequiresOutstandingStatusBalanceAndReachedSchedule|Unit|DeliveryRules|Reminder RequiresOutstandingStatusBalanceAndReachedSchedule|UT-015|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-068|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests|Publisher_AcknowledgementPreservesCompanyPaidV1AndSkipsPublishedRows|Infrastructure|OutboxDelivery|Publisher AcknowledgementPreservesCompanyPaidV1AndSkipsPublishedRows|TC-028|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-069|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ScheduledReconciliationTests|Scheduler_ProviderOutageRetriesOpenBatchAcrossWindowAndMismatchNeedsReviewWithoutRepair|Infrastructure|ScheduledReconciliation|Scheduler ProviderOutageRetriesOpenBatchAcrossWindowAndMismatchNeedsReviewWithoutRepair|TC-031|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-070|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests|Readiness_TracksDatabaseAndEnabledBrokerWhileLivenessStaysIndependent|API Integration|DeliveryOperations|Readiness TracksDatabaseAndEnabledBrokerWhileLivenessStaysIndependent|TC-032|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-071|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests|Inbox_TwoContextsDeliverDuplicateOnlyOnceAndCancellationRollsBack|Infrastructure|InboxDelivery|Inbox TwoContextsDeliverDuplicateOnlyOnceAndCancellationRollsBack|TC-029|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-072|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests|Publisher_PoisonAndDeferredRowsDoNotStarveLaterValidRows|Infrastructure|OutboxDelivery|Publisher PoisonAndDeferredRowsDoNotStarveLaterValidRows|TC-028|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-073|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ReminderDeliveryTests|Reminder_StatusBalanceAndTimingMatrixEnqueuesOnlyOutstandingOccurrences|Infrastructure|ReminderDelivery|Reminder StatusBalanceAndTimingMatrixEnqueuesOnlyOutstandingOccurrences|TC-030|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-074|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests|Inbox_RetryLimitAndControlledRecoveryRetainEventAndRejectMissingHandler|Infrastructure|InboxDelivery|Inbox RetryLimitAndControlledRecoveryRetainEventAndRejectMissingHandler|TC-029|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-075|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests|Publisher_UnconfiguredTimeoutAndCancellationFailSafely|Infrastructure|OutboxDelivery|Publisher UnconfiguredTimeoutAndCancellationFailSafely|TC-028|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-076|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests|Inbox_HandlerFailureRollsBackBusinessMutationAndRetriesSameMessageSafely|Infrastructure|InboxDelivery|Inbox HandlerFailureRollsBackBusinessMutationAndRetriesSameMessageSafely|TC-029|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-077|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ScheduledReconciliationTests|Scheduler_UsesExistingAlgorithmAndDatabaseLockForOneLogicalWindowAcrossInstances|Infrastructure|ScheduledReconciliation|Scheduler UsesExistingAlgorithmAndDatabaseLockForOneLogicalWindowAcrossInstances|TC-031|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-078|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ReminderDeliveryTests|Reminder_SaveFailureRollsBackScheduleAndOutboxThenRetrySucceeds|Infrastructure|ReminderDelivery|Reminder SaveFailureRollsBackScheduleAndOutboxThenRetrySucceeds|TC-030|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-079|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests|Publisher_MultipleContextsClaimOnceWhileAcknowledgementIsPending|Infrastructure|OutboxDelivery|Publisher MultipleContextsClaimOnceWhileAcknowledgementIsPending|TC-028|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-080|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests|Publisher_OutageBackoffExhaustionAndAdminRecoveryKeepOriginalIdentity|Infrastructure|OutboxDelivery|Publisher OutageBackoffExhaustionAndAdminRecoveryKeepOriginalIdentity|TC-028|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-081|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests|Publisher_CrashAfterAcknowledgementReplaysSameUuidWithoutExactlyOnceClaim|Infrastructure|OutboxDelivery|Publisher CrashAfterAcknowledgementReplaysSameUuidWithoutExactlyOnceClaim|TC-028|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-082|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests|RecoverySwaggerAndRuntimeIdentityRemainFailClosedWithoutHeaderBypass|API Integration|DeliveryOperations|RecoverySwaggerAndRuntimeIdentityRemainFailClosedWithoutHeaderBypass|TC-032|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-083|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests|Inbox_UnexpectedProducerVersionTypeAndMalformedEnvelopeNeverExecuteHandler|Infrastructure|InboxDelivery|Inbox UnexpectedProducerVersionTypeAndMalformedEnvelopeNeverExecuteHandler|TC-029|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-084|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.ReminderDeliveryTests|Reminder_TwoInstancesAndRetryCreateOneLogicalOverdueEvent|Infrastructure|ReminderDelivery|Reminder TwoInstancesAndRetryCreateOneLogicalOverdueEvent|TC-030|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-085|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests|Workers_DefaultDisabledEnabledRunInvalidConfigAndGracefulStopAreSafe|Infrastructure|DeliveryOperations|Workers DefaultDisabledEnabledRunInvalidConfigAndGracefulStopAreSafe|TC-032|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-086|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests|RecoveryApi_RequiresSystemPlatformSuperAdminAndOnlyRetriesFailedRows|API Integration|DeliveryOperations|RecoveryApi RequiresSystemPlatformSuperAdminAndOnlyRetriesFailedRows|TC-032|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-087|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests|Inbox_ProcessesAtomicallyAndDeduplicatesReorderedJsonWithoutSecondMutation|Infrastructure|InboxDelivery|Inbox ProcessesAtomicallyAndDeduplicatesReorderedJsonWithoutSecondMutation|TC-029|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-088|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|BrokerOutage_RetrySameUuidAndReadinessRecoverAfterRealNodeRestart|Infrastructure /RealBroker|RabbitMQ|BrokerOutage — RetrySameUuidAndReadinessRecoverAfterRealNodeRestart|TC-033|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-089|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|ConcurrentPublishers_PostgreSqlSkipLockedDistributesRealBrokerMessagesWithoutLoss|Infrastructure /RealBroker|RabbitMQ|ConcurrentPublishers — PostgreSqlSkipLockedDistributesRealBrokerMessagesWithoutLoss|TC-033|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-090|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|CrashAfterRealConfirm_PostgreSqlRollbackReplaysSameEventIdAtLeastOnce|Infrastructure /RealBroker|RabbitMQ|CrashAfterRealConfirm — PostgreSqlRollbackReplaysSameEventIdAtLeastOnce|TC-033|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-091|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|Inbox_BeforeDurableIntakeFailureHasOneDelayedRedeliveryThenInspectableDlq|Infrastructure /RealBroker|RabbitMQ|Inbox — BeforeDurableIntakeFailureHasOneDelayedRedeliveryThenInspectableDlq|TC-034|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-092|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|Inbox_DurableFailureAckTransfersToBoundedApplicationRetryAndRecoversAfterAdapterRestart|Infrastructure /RealBroker|RabbitMQ|Inbox — DurableFailureAckTransfersToBoundedApplicationRetryAndRecoversAfterAdapterRestart|TC-034|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-093|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|Inbox_ManualAckWaitsForCommitAndDuplicateRealDeliveriesMutateOnlyOnce|Infrastructure /RealBroker|RabbitMQ|Inbox — ManualAckWaitsForCommitAndDuplicateRealDeliveriesMutateOnlyOnce|TC-034|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-094|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|Inbox_PoisonWrongProducerTypeVersionAndMalformedEnvelopeDeadLetterWithoutMutation|Infrastructure /RealBroker|RabbitMQ|Inbox — PoisonWrongProducerTypeVersionAndMalformedEnvelopeDeadLetterWithoutMutation|TC-034|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-095|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|PaidOutbox_RealConfirmPreservesCompanyV1EnvelopeAndPersistentProperties|Infrastructure /RealBroker|RabbitMQ|PaidOutbox — RealConfirmPreservesCompanyV1EnvelopeAndPersistentProperties|TC-033|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-096|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|Reminder_EligibleDueInvoiceReachesRealBrokerWithoutNotificationOrFinancialMutation|Infrastructure /RealBroker|RabbitMQ|Reminder — EligibleDueInvoiceReachesRealBrokerWithoutNotificationOrFinancialMutation|TC-033|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-097|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|UnroutableMandatory_RealReturnDoesNotMarkPublishedAndRetainsRetryIdentity|Infrastructure /RealBroker|RabbitMQ|UnroutableMandatory — RealReturnDoesNotMarkPublishedAndRetainsRetryIdentity|TC-033|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-098|BizConnect.BillingPayment.IntegrationTests|BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests|ValidatedUserId_NativeBrokerRejectsForgedAuthenticatedPublisherIdentity|Infrastructure /RealBroker|RabbitMQ|ValidatedUserId — NativeBrokerRejectsForgedAuthenticatedPublisherIdentity|TC-035|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|AUTO-099|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RabbitMqPolicyTests|Configuration_InvalidValuesFailClosedWithoutLeakingOrInventingDefaults|Unit|RabbitMQ|Configuration — InvalidValuesFailClosedWithoutLeakingOrInventingDefaults|UT-019|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-100|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RabbitMqPolicyTests|Envelope_MapsPersistentPropertiesAndRejectsUntrustedOrMalformedBrokerInput|Unit|RabbitMQ|Envelope — MapsPersistentPropertiesAndRejectsUntrustedOrMalformedBrokerInput|UT-018|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|AUTO-101|BizConnect.BillingPayment.UnitTests|BizConnect.BillingPayment.UnitTests.RabbitMqPolicyTests|Options_RequireExternalSecretsTlsAndExactInboundIdentityBindings|Unit|RabbitMQ|Options — RequireExternalSecretsTlsAndExactInboundIdentityBindings|UT-017|Passed|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|

## 9. Formal representative Unit cases — Report5_Unit Test.xls

Retained Phase1–4:8formal cases group13automated methods;Phase5 adds4formal cases for4methods in§9A,so currentUnit=12formal/17automated. The field values below are complete export source; metadata<TBD> is intentional. LOC=N/A; no coverage percentage. Not one case per scalar input.

### UT-001 — ChargeRule financial contract

| Field | Value |
|---|---|
| Case ID | UT-001 |
| Function / feature | ChargeRule financial contract |
| Requirement | REQ-RULE |
| Class | ConfigurationRules |
| Method | EffectivePeriodsAndMetadata_EnforceControlledFinancialContract |
| Objective | Verify chargerule financial contract |
| Level | Unit |
| Type | Boundary |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | valid intervals, reversed/equal ends, decimal/currency/reference boundaries |
| Procedure | Call grouped pure rules with valid and invalid intervals/metadata |
| Expected result | Only valid metadata accepted; adjacent intervals do not overlap |
| Actual result | Only valid metadata accepted; adjacent intervals do not overlap — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-033 / BizConnect.BillingPayment.UnitTests.ConfigurationRulesTests.EffectivePeriodsAndMetadata_EnforceControlledFinancialContract |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |


### UT-002 — Verified Association scope

| Field | Value |
|---|---|
| Case ID | UT-002 |
| Function / feature | Verified Association scope |
| Requirement | REQ-USER-SCOPE |
| Class | BillingActor |
| Method | ActorScope_RequiresVerifiedSystemAssociationContext |
| Objective | Verify verified association scope |
| Level | Unit |
| Type | Security |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | verified SYSTEM AA own Tenant; SA/BO/CUSTOM/foreign scopes |
| Procedure | Construct verified identity values then call scoped policy |
| Expected result | Only authoritative scoped Association actor accepted; spoofed context denied |
| Actual result | Only authoritative scoped Association actor accepted; spoofed context denied — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-032 / BizConnect.BillingPayment.UnitTests.ConfigurationRulesTests.ActorScope_RequiresVerifiedSystemAssociationContext |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |


### UT-003 — Application DI registration

| Field | Value |
|---|---|
| Case ID | UT-003 |
| Function / feature | Application DI registration |
| Requirement | REQ-ARCH |
| Class | DependencyInjection |
| Method | AddApplication_PreservesExistingRegistrations |
| Objective | Verify application di registration |
| Level | Unit |
| Type | Normal |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | existing singleton/scoped registrations and AddApplication |
| Procedure | Resolve expected application ports/actors |
| Expected result | Existing registrations preserved and required scoped services registered |
| Actual result | Existing registrations preserved and required scoped services registered — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-034 / BizConnect.BillingPayment.UnitTests.DependencyInjectionTests.AddApplication_PreservesExistingRegistrations |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |


### UT-004 — Invoice lifecycle and immutable issued snapshot

| Field | Value |
|---|---|
| Case ID | UT-004 |
| Function / feature | Invoice lifecycle and immutable issued snapshot |
| Requirement | REQ-INVOICE |
| Class | InvoiceRules |
| Method | Lifecycle_AllowsOnlyApprovedTransitionsAndProtectsIssuedSnapshots |
| Objective | Verify invoice lifecycle and immutable issued snapshot |
| Level | Unit |
| Type | Abnormal |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | DRAFT/ISSUED/OVERDUE/VOID, stale versions, paid facts |
| Procedure | Exercise legal/illegal transitions and draft-only financial changes |
| Expected result | Legal transitions preserve history; stale/manual paid/invalid edits rejected |
| Actual result | Legal transitions preserve history; stale/manual paid/invalid edits rejected — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-035 / BizConnect.BillingPayment.UnitTests.InvoiceRulesTests.Lifecycle_AllowsOnlyApprovedTransitionsAndProtectsIssuedSnapshots |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |


### UT-005 — Product parties and server totals

| Field | Value |
|---|---|
| Case ID | UT-005 |
| Function / feature | Product parties and server totals |
| Requirement | REQ-PARTIES |
| Class | InvoiceRules |
| Method | PartyAndSnapshotRules_EnforceAllThreeProductFlowsAndServerTotals |
| Objective | Verify product parties and server totals |
| Level | Unit |
| Type | Normal |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | three product flows, line quantity/unit price/currency/precision |
| Procedure | Create draft snapshots and invalid parties/line boundaries |
| Expected result | Server computes totals; only Tenant→Platform or Company→Tenant allowed |
| Actual result | Server computes totals; only Tenant→Platform or Company→Tenant allowed — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-036 / BizConnect.BillingPayment.UnitTests.InvoiceRulesTests.PartyAndSnapshotRules_EnforceAllThreeProductFlowsAndServerTotals |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |


### UT-006 — Service scope, UTC and real RS256 trust

| Field | Value |
|---|---|
| Case ID | UT-006 |
| Function / feature | Service scope, UTC and real RS256 trust |
| Requirement | REQ-SERVICE-AUTH |
| Class | BillingServiceActor / JwtBillingServiceIdentityVerifier |
| Method | TimestampAndServiceScope_AreExplicitAndDoNotDependOnCallerHeaders; RealRs256Verifier_EnforcesIssuerAudienceSignatureAlgorithmLifetimeAndFailClosedKeyConfiguration |
| Objective | Verify service scope, utc and real rs256 trust |
| Level | Unit |
| Type | Security |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | ephemeral RSA2048, trusted token; wrong issuer/audience/signature/RS512/none/TTL/key; UTC microseconds |
| Procedure | Verify repeated valid JWT; invalid variants; test narrow service scope and UTC normalization |
| Expected result | Repeated valid signatures verify; invalid JWT rejected; missing/wrong verification material503 |
| Actual result | Repeated valid signatures verify; invalid JWT rejected; missing/wrong verification material503 — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-037 / BizConnect.BillingPayment.UnitTests.InvoiceRulesTests.TimestampAndServiceScope_AreExplicitAndDoNotDependOnCallerHeaders; AUTO-044 / BizConnect.BillingPayment.UnitTests.ServiceAuthenticationTests.RealRs256Verifier_EnforcesIssuerAudienceSignatureAlgorithmLifetimeAndFailClosedKeyConfiguration |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |


### UT-007 — MoMo signing, HTTP adapter and secure runtime

| Field | Value |
|---|---|
| Case ID | UT-007 |
| Function / feature | MoMo signing, HTTP adapter and secure runtime |
| Requirement | REQ-MOMO-PROTOCOL |
| Class | MoMoProtocol / MoMoPaymentClient / MoMoRuntime |
| Method | CanonicalHmac_StableUtf8SignatureRejectsModifiedFieldsMissingValuesAndWrongKeys; ProductionHttpAdapter_SignsCreateQueryVerifiesCreateResponseAndIpnUsingControlledHttp; ProviderFailure_SanitizesNetworkTimeoutMalformedJsonAndHonorsCancellation; RuntimeConfiguration_RequiresExternalSecretsAndHttpsCallbacksAndRejectsArbitraryProviderEndpoint |
| Objective | Verify momo signing, http adapter and secure runtime |
| Level | Unit |
| Type | Security |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | UTF8 Unicode signed IPN, modified amount/result/key, missing fields; controlled Create/Query responses and network faults |
| Procedure | Check known HMAC vector; call real adapter with local HttpMessageHandler; exercise malformed/timeout/cancellation/missing external settings |
| Expected result | Correct canonical signatures and matching responses accepted; invalid signatures/facts sanitized; no arbitrary endpoint/credential fallback |
| Actual result | Correct canonical signatures and matching responses accepted; invalid signatures/facts sanitized; no arbitrary endpoint/credential fallback — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-038 / BizConnect.BillingPayment.UnitTests.MoMoProtocolTests.CanonicalHmac_StableUtf8SignatureRejectsModifiedFieldsMissingValuesAndWrongKeys; AUTO-039 / BizConnect.BillingPayment.UnitTests.MoMoProtocolTests.ProductionHttpAdapter_SignsCreateQueryVerifiesCreateResponseAndIpnUsingControlledHttp; AUTO-040 / BizConnect.BillingPayment.UnitTests.MoMoProtocolTests.ProviderFailure_SanitizesNetworkTimeoutMalformedJsonAndHonorsCancellation; AUTO-041 / BizConnect.BillingPayment.UnitTests.MoMoProtocolTests.RuntimeConfiguration_RequiresExternalSecretsAndHttpsCallbacksAndRejectsArbitraryProviderEndpoint |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |


### UT-008 — Payment eligibility and payer authority

| Field | Value |
|---|---|
| Case ID | UT-008 |
| Function / feature | Payment eligibility and payer authority |
| Requirement | REQ-INTENT |
| Class | PaymentRules |
| Method | Collection_UsesRemainingVndAndRejectsClosedFractionalAndUnsupportedAmounts; PaymentAuthority_IsVerifiedPayerOrScopedReaderNeverCustomOrSpoofedTenant |
| Objective | Verify payment eligibility and payer authority |
| Level | Unit |
| Type | Boundary |
| Preconditions | Pure policy/adapter call; ephemeral test data only; no real provider credentials |
| Input | remainingVND, closed states, fractional/min/max amounts, BO Company/AA Tenant, foreign/custom identity |
| Procedure | Call Payable/Access/result-code classification |
| Expected result | Only permitted payer initiates; scoped admin read; unsupported amounts/states rejected |
| Actual result | Only permitted payer initiates; scoped admin read; unsupported amounts/states rejected — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-042 / BizConnect.BillingPayment.UnitTests.PaymentPolicyTests.Collection_UsesRemainingVndAndRejectsClosedFractionalAndUnsupportedAmounts; AUTO-043 / BizConnect.BillingPayment.UnitTests.PaymentPolicyTests.PaymentAuthority_IsVerifiedPayerOrScopedReaderNeverCustomOrSpoofedTenant |
| Evidence | final-release Unit TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |



## 9A. Phase 5 additional formal Unit cases

### UT-009

| Field | Value |
|---|---|
|Test Case ID|UT-009|
|Requirement/Function|Refund validation, Receipt eligible PAYMENT and financial authorization|
|Class/Component|FinancialPolicyTests /FinancialRules /MoMoProtocol /ConfigurationMoMoSecretResolver|
|Method|RefundValidation_AuthorityAmountsAndCollectedPaymentAreRequired|
|Objective|Refund validation, Receipt eligible PAYMENT and financial authorization|
|Type|Boundary|
|Preconditions|Invoice Membership/Tenant and Platform samples, verified AA/SA identities; payment type/status/currency/VerifiedAt|
|Input|VND1000 positive accepted;0,-1,999,fraction,50000001 and CR/LF reason rejected;foreign AA/CUSTOM/BO/SA-on-Association denied;pending/failed/reversed not eligible|
|Procedure|Call FinancialRules.Request/Admin/Payment for the grouped inputs; switch Invoice source for Platform control.|
|Expected|Rules accept only eligible scoped financial administration; no arbitrary refund of uncollected money.|
|Actual|All assertions passed; documented VND boundaries and least-privilege split enforced.|
|Status|Passed|
|Automated mapping|AUTO-060:BizConnect.BillingPayment.UnitTests.FinancialPolicyTests.RefundValidation_AuthorityAmountsAndCollectedPaymentAreRequired|
|Evidence|Current Phase5.1 Unit TRX,17/17|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>;technical execution2026-10-04|
|Defect ID|N/A;no fabricated tracking ticket|
|LOC/KLOC|N/A;not measured|
|Notes|Controlled automation;not human UAT. Formal Round1 corresponds to automation;Round2/3N/A.|

### UT-010

| Field | Value |
|---|---|
|Test Case ID|UT-010|
|Requirement/Function|Reconciliation matching and refund result-code policy|
|Class/Component|FinancialPolicyTests /FinancialRules /MoMoProtocol /ConfigurationMoMoSecretResolver|
|Method|ReconciliationMatching_RequiresIdentityAmountAndBothSides|
|Objective|Reconciliation matching and refund result-code policy|
|Type|Abnormal|
|Preconditions|Local payment providerId123/amount500000|
|Input|Same identity and amount;wrong amount/identity;missing local/provider;refund1080/1081/1088 versus40/7000/9000|
|Procedure|Evaluate FinancialRules.Match and RefundFailure for each input.|
|Expected|Correct MATCHED/AMOUNT_MISMATCH/MISSING_SYSTEM/MISSING_PROVIDER;refund-only failures supported,unknown/pending not success.|
|Actual|All grouped matching/result classification assertions passed.|
|Status|Passed|
|Automated mapping|AUTO-058:BizConnect.BillingPayment.UnitTests.FinancialPolicyTests.ReconciliationMatching_RequiresIdentityAmountAndBothSides|
|Evidence|Current Phase5.1 Unit TRX,17/17|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>;technical execution2026-10-04|
|Defect ID|N/A;no fabricated tracking ticket|
|LOC/KLOC|N/A;not measured|
|Notes|Controlled automation;not human UAT. Formal Round1 corresponds to automation;Round2/3N/A.|

### UT-011

| Field | Value |
|---|---|
|Test Case ID|UT-011|
|Requirement/Function|Official refund HMAC canonicalization|
|Class/Component|FinancialPolicyTests /FinancialRules /MoMoProtocol /ConfigurationMoMoSecretResolver|
|Method|RefundCanonicalization_UsesOfficialOrderInvariantUtf8AndStableIdentities|
|Objective|Official refund HMAC canonicalization|
|Type|Security|
|Preconditions|Controlled fake HMAC key; refund stable IDs,originaltransId123|
|Input|Amount150000;Unicode description and ampersand;tampered amount and wrong signing key|
|Procedure|Assert exact canonical string;compute HMAC;verify valid input;alter amount/key and recheck.|
|Expected|Official canonical field order,invariant integers,UTF8;mutation cannot validate original signature.|
|Actual|Canonical string and cryptographic mutation assertions passed;no provider response HMAC invented.|
|Status|Passed|
|Automated mapping|AUTO-059:BizConnect.BillingPayment.UnitTests.FinancialPolicyTests.RefundCanonicalization_UsesOfficialOrderInvariantUtf8AndStableIdentities|
|Evidence|Current Phase5.1 Unit TRX,17/17|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>;technical execution2026-10-04|
|Defect ID|N/A;no fabricated tracking ticket|
|LOC/KLOC|N/A;not measured|
|Notes|Controlled automation;not human UAT. Formal Round1 corresponds to automation;Round2/3N/A.|

### UT-012

| Field | Value |
|---|---|
|Test Case ID|UT-012|
|Requirement/Function|External secret reference contract|
|Class/Component|FinancialPolicyTests /FinancialRules /MoMoProtocol /ConfigurationMoMoSecretResolver|
|Method|ExternalSecretResolver_IsExactReferenceFailClosedAndRedacted|
|Objective|External secret reference contract|
|Type|Security|
|Preconditions|ConfigurationMoMoSecretResolver with controlled in-memory test entries|
|Input|Missing ref;exactsecret://test;different-case ref;fake values only|
|Procedure|Resolve missing/exact/case-different reference;inspect credential ToString.|
|Expected|Missing/unknown422;exact mapping only;diagnostic string redacted.|
|Actual|All assertions passed;secret values do not enter DB/report.|
|Status|Passed|
|Automated mapping|AUTO-057:BizConnect.BillingPayment.UnitTests.FinancialPolicyTests.ExternalSecretResolver_IsExactReferenceFailClosedAndRedacted|
|Evidence|Current Phase5.1 Unit TRX,17/17|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>;technical execution2026-10-04|
|Defect ID|N/A;no fabricated tracking ticket|
|LOC/KLOC|N/A;not measured|
|Notes|Controlled automation;not human UAT. Formal Round1 corresponds to automation;Round2/3N/A.|


## 9B. Phase 6 additional formal Unit cases

### UT-013 — Envelope /producer /type-version contract

|Field|Value|
|---|---|
|Test Case ID|UT-013|
|Requirement/Function|Envelope /producer /type-version contract|
|Component|Application.Delivery pure contract/rules|
|Method|IntegrationEnvelope.From/Validate; DeliveryRules.SupportedOutbox|
|Objective|Validate normal/abnormal/boundary policy without broker/database/network|
|Test type|Unit /Security|
|Preconditions|Built .NET8 application; deterministic UTC input; no approved broker required|
|Input|event UUID/type/version/time/aggregate/object payload; scalar/oversized/control/nonUTC/unknown body members|
|Procedure|Construct real Outbox envelope; serialize eight fields; inject invalid UUID/producer/header/UTC/payload/version/unknown JSON property; enumerate supportedv1 contracts.|
|Expected|Exact8fields/stableUUID/currentproducer; malformed/oversized/unmapped rejected; only canonicalv1 allowed.|
|Actual|All assertions passed in fresh Phase6 Unit TRX|
|Status|Passed|
|Automated mapping|AUTO-064 /BizConnect.BillingPayment.UnitTests.DeliveryRulesTests.Envelope_PreservesEightFieldsAndRejectsMalformedOrOversizedContracts|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>; technical2026-10-04 recorded separately|
|Defect ID|N/A; no ticket invented|
|Notes|SQL selection/claim, producer authentication, worker config/lifetime and duplicate dispatch verified as Integration TC028/029/032, not relabelled Unit; RabbitMQ config/TLS policy verified UT017–019/TC033–036;Production AMQPS deployment not externally verified. LOC/KLOC N/A.|

### UT-014 — Retry/backoff and safe scheduling metadata

|Field|Value|
|---|---|
|Test Case ID|UT-014|
|Requirement/Function|Retry/backoff and safe scheduling metadata|
|Component|Application.Delivery pure contract/rules|
|Method|RetrySettings.Validate/Next; DeliveryRules.NextAttempt|
|Objective|Validate normal/abnormal/boundary policy without broker/database/network|
|Test type|Unit /Boundary|
|Preconditions|Built .NET8 application; deterministic UTC input; no approved broker required|
|Input|Now UTC; max8/base2/cap300; invalid max0/31/base0/cap<base|
|Procedure|Evaluate attempts1/2/30, cap300s, parse failure JSON and legacy/null/array/invalid timestamps, reject invalid policy ranges.|
|Expected|Delays2/4/cap300; UTC safe nextAttempt; invalid legacy returnsnull and no exception.|
|Actual|All assertions passed in fresh Phase6 Unit TRX|
|Status|Passed|
|Automated mapping|AUTO-065 /BizConnect.BillingPayment.UnitTests.DeliveryRulesTests.Backoff_IsBoundedAndLegacyMetadataDoesNotBreakRecovery|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>; technical2026-10-04 recorded separately|
|Defect ID|N/A; no ticket invented|
|Notes|SQL selection/claim, producer authentication, worker config/lifetime and duplicate dispatch verified as Integration TC028/029/032, not relabelled Unit; RabbitMQ config/TLS policy verified UT017–019/TC033–036;Production AMQPS deployment not externally verified. LOC/KLOC N/A.|

### UT-015 — Reminder eligibility/timing/occurrence identity

|Field|Value|
|---|---|
|Test Case ID|UT-015|
|Requirement/Function|Reminder eligibility/timing/occurrence identity|
|Component|Application.Delivery pure contract/rules|
|Method|DeliveryRules.Outstanding/ReminderEligible/OverdueId|
|Objective|Validate normal/abnormal/boundary policy without broker/database/network|
|Test type|Unit /Boundary|
|Preconditions|Built .NET8 application; deterministic UTC input; no approved broker required|
|Input|Total100/paid40; all7statuses; paid100/110; futuretime/TRIGGERED|
|Procedure|Iterate all Invoice statuses; test balance0/negative, future/notSCHEDULED rows; compare stable due occurrence IDs.|
|Expected|Only ISSUED/OVERDUE/PARTIALLY_PAID +positive remaining+reachedSCHEDULED; fixeddue stableID.|
|Actual|All assertions passed in fresh Phase6 Unit TRX|
|Status|Passed|
|Automated mapping|AUTO-067 /BizConnect.BillingPayment.UnitTests.DeliveryRulesTests.Reminder_RequiresOutstandingStatusBalanceAndReachedSchedule|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>; technical2026-10-04 recorded separately|
|Defect ID|N/A; no ticket invented|
|Notes|SQL selection/claim, producer authentication, worker config/lifetime and duplicate dispatch verified as Integration TC028/029/032, not relabelled Unit; RabbitMQ config/TLS policy verified UT017–019/TC033–036;Production AMQPS deployment not externally verified. LOC/KLOC N/A.|

### UT-016 — Scheduled window and deterministic identity

|Field|Value|
|---|---|
|Test Case ID|UT-016|
|Requirement/Function|Scheduled window and deterministic identity|
|Component|Application.Delivery pure contract/rules|
|Method|DeliveryRules.Window/ScheduledBatchId|
|Objective|Validate normal/abnormal/boundary policy without broker/database/network|
|Test type|Unit /Boundary|
|Preconditions|Built .NET8 application; deterministic UTC input; no approved broker required|
|Input|2026-10-04T01:00:37Z and+10s/+1min/+07; interval60/lookback3600|
|Procedure|Compare two times same60s window, next window, +07offset time; validate configuredinterval/lookback ranges.|
|Expected|UTCfloor stablebatch withinwindow, nextwindowdifferent; hourlookback; invalid0/59/lookback<interval/>31days rejected.|
|Actual|All assertions passed in fresh Phase6 Unit TRX|
|Status|Passed|
|Automated mapping|AUTO-066 /BizConnect.BillingPayment.UnitTests.DeliveryRulesTests.ScheduledWindow_UsesUtcGridAndStableBatchIdWithoutInventingCadence|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|Created By|<TBD>|
|Executed By|<TBD>|
|Executed Date|<TBD>; technical2026-10-04 recorded separately|
|Defect ID|N/A; no ticket invented|
|Notes|SQL selection/claim, producer authentication, worker config/lifetime and duplicate dispatch verified as Integration TC028/029/032, not relabelled Unit; RabbitMQ config/TLS policy verified UT017–019/TC033–036;Production AMQPS deployment not externally verified. LOC/KLOC N/A.|


## 9C. RabbitMQ continuation additional formal Unit cases

### UT-017 — External options, TLS and inbound identity

|Field|Value|
|---|---|
|Test Case ID|UT-017|
|Requirement/Function|Latest RabbitMQ continuation:External options, TLS and inbound identity|
|Feature/Component|Billing transport + existing Application delivery ports|
|Method|RabbitMqPolicyTests.Options_RequireExternalSecretsTlsAndExactInboundIdentityBindings|
|Objective|Prove External options, TLS and inbound identity with observable state/protocol assertions|
|Test type|Unit /Security|
|Preconditions|BuiltBilling.NET8;Unit pure controlledconfig;Integration ownedPG+officialRabbitMQ4.3.4;no deployment secret|
|Input||
|Detailed Procedure|Exercise production rejection,explicitDevAMQP,factorymapping,certificate validation,bindinguniqueness/identity/limits|
|Expected|Missing/guest/invalid failsclosed;ProductionTLS;no callbackbypass;exactservicebinding|
|Actual|All stated assertions passed in fresh final evidence|
|Status|Passed|
|Automated mapping|AUTO-101 / BizConnect.BillingPayment.UnitTests.RabbitMqPolicyTests.Options_RequireExternalSecretsTlsAndExactInboundIdentityBindings|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|Limitations|ExternalProductioncertificate/ACL not verified|
|Defect ID|N/A;no fabricatedticket|
|Created By/Executed By/Executed Date|<TBD>/<TBD>/<TBD>;technical2026-10-04 separate|
|Round 1|Passed;actual final execution|
|Round 2|N/A—not executed as formalround|
|Round 3|N/A—not executed as formalround|
### UT-018 — Persistent metadata and guarded envelope

|Field|Value|
|---|---|
|Test Case ID|UT-018|
|Requirement/Function|Latest RabbitMQ continuation:Persistent metadata and guarded envelope|
|Feature/Component|Billing transport + existing Application delivery ports|
|Method|RabbitMqPolicyTests.Envelope_MapsPersistentPropertiesAndRejectsUntrustedOrMalformedBrokerInput|
|Objective|Prove Persistent metadata and guarded envelope with observable state/protocol assertions|
|Test type|Unit /Security|
|Preconditions|BuiltBilling.NET8;Unit pure controlledconfig;Integration ownedPG+officialRabbitMQ4.3.4;no deployment secret|
|Input||
|Detailed Procedure|Map persistentfields;independently alter identity/routing/version andmalformedboundary|
|Expected|MessageId/type/timestamp/UTF8mapped;untrusted/malformed rejected|
|Actual|All stated assertions passed in fresh final evidence|
|Status|Passed|
|Automated mapping|AUTO-100 / BizConnect.BillingPayment.UnitTests.RabbitMqPolicyTests.Envelope_MapsPersistentPropertiesAndRejectsUntrustedOrMalformedBrokerInput|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|Limitations|Native validatedUserId separately TC035|
|Defect ID|N/A;no fabricatedticket|
|Created By/Executed By/Executed Date|<TBD>/<TBD>/<TBD>;technical2026-10-04 separate|
|Round 1|Passed;actual final execution|
|Round 2|N/A—not executed as formalround|
|Round 3|N/A—not executed as formalround|
### UT-019 — Invalid configuration fails closed

|Field|Value|
|---|---|
|Test Case ID|UT-019|
|Requirement/Function|Latest RabbitMQ continuation:Invalid configuration fails closed|
|Feature/Component|Billing transport + existing Application delivery ports|
|Method|RabbitMqPolicyTests.Configuration_InvalidValuesFailClosedWithoutLeakingOrInventingDefaults|
|Objective|Prove Invalid configuration fails closed with observable state/protocol assertions|
|Test type|Unit /Abnormal|
|Preconditions|BuiltBilling.NET8;Unit pure controlledconfig;Integration ownedPG+officialRabbitMQ4.3.4;no deployment secret|
|Input||
|Detailed Procedure|Use realbinder;assertdisabled/invalidwithoutsecretserialization|
|Expected|Invalidconfignotusable;optionsToStringhasnopassword|
|Actual|All stated assertions passed in fresh final evidence|
|Status|Passed|
|Automated mapping|AUTO-099 / BizConnect.BillingPayment.UnitTests.RabbitMqPolicyTests.Configuration_InvalidValuesFailClosedWithoutLeakingOrInventingDefaults|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004123934.trx|
|Limitations|Runtime/readiness TC032/036|
|Defect ID|N/A;no fabricatedticket|
|Created By/Executed By/Executed Date|<TBD>/<TBD>/<TBD>;technical2026-10-04 separate|
|Round 1|Passed;actual final execution|
|Round 2|N/A—not executed as formalround|
|Round 3|N/A—not executed as formalround|

## 10. Formal non-Unit cases — Report5_Test Report.xlsx

16representative cases cover Integration/API and CLI System evidence. Round1 is actual automated technical evidence; Round2/Round3=N/A. No human UAT execution/sign-off implied.

### TC-001 — Frozen schema, constraints and persistence

| Field | Value |
|---|---|
| Case ID | TC-001 |
| Function / feature | Frozen schema, constraints and persistence |
| Requirement | REQ-PERSISTENCE |
| Class | BizConnect.BillingPayment.IntegrationTests.PersistenceTests |
| Method | IdempotencyAndDestinationIndexes_RejectDuplicatesAllowNullReferences; InitialSchema_ExactShapeAndConstraints_RollbackAndReapply; InvoiceVersion_AdvancesOnUpdatesAndRejectsStaleWriter; MoMoOnlyAndFinancialPartyRules_RejectUnsupportedValuesAndInvalidAmounts; ProviderEventsAndInboxOutbox_RoundTripJsonAndProtectFinancialReferences |
| Objective | Verify frozen schema, constraints and persistence |
| Level | Integration |
| Type | Boundary |
| Preconditions | owned PostgreSQL18 database; no external service |
| Input | single migration and valid/invalid financial/provider/JSON/FK/index/version fixtures |
| Procedure | Migrate; inspect SQL physical shape; exercise uniqueness/CHECK/RESTRICT; stale writer; rollback/reapply |
| Expected result | 17/164/1,17RESTRICT/0externalFK,40CHECK,EFNONE; supported JSON roundtrip; stale writer/invalid records rejected |
| Actual result | 17/164/1,17RESTRICT/0externalFK,40CHECK,EFNONE; supported JSON roundtrip; stale writer/invalid records rejected — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-025 / BizConnect.BillingPayment.IntegrationTests.PersistenceTests.IdempotencyAndDestinationIndexes_RejectDuplicatesAllowNullReferences; AUTO-026 / BizConnect.BillingPayment.IntegrationTests.PersistenceTests.InitialSchema_ExactShapeAndConstraints_RollbackAndReapply; AUTO-027 / BizConnect.BillingPayment.IntegrationTests.PersistenceTests.InvoiceVersion_AdvancesOnUpdatesAndRejectsStaleWriter; AUTO-028 / BizConnect.BillingPayment.IntegrationTests.PersistenceTests.MoMoOnlyAndFinancialPartyRules_RejectUnsupportedValuesAndInvalidAmounts; AUTO-029 / BizConnect.BillingPayment.IntegrationTests.PersistenceTests.ProviderEventsAndInboxOutbox_RoundTripJsonAndProtectFinancialReferences |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-002 — Configuration CRUD and resource authorization

| Field | Value |
|---|---|
| Case ID | TC-002 |
| Function / feature | Configuration CRUD and resource authorization |
| Requirement | REQ-CONFIG |
| Class | BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests |
| Method | Authorization_FailsClosedScopesResourcesAndRejectsMassAssignment; TenantConfigurations_ValidateSafeMetadataAndAtomicDefaults |
| Objective | Verify configuration crud and resource authorization |
| Level | Integration |
| Type | Security |
| Preconditions | controlled verified AA/SA/BO/CUSTOM identities; owned DB |
| Input | own/foreign tenants, mass assignment, default replacement and rollback |
| Procedure | Call config/catalog APIs; mutate default atomically; assert safe DTO and error status |
| Expected result | 401/403/404 boundaries; no secret reference/value response; exactly one active default; failure rollback |
| Actual result | 401/403/404 boundaries; no secret reference/value response; exactly one active default; failure rollback — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-001 / BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests.Authorization_FailsClosedScopesResourcesAndRejectsMassAssignment; AUTO-005 / BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests.TenantConfigurations_ValidateSafeMetadataAndAtomicDefaults |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-003 — ChargeRule history and concurrent overlap

| Field | Value |
|---|---|
| Case ID | TC-003 |
| Function / feature | ChargeRule history and concurrent overlap |
| Requirement | REQ-RULE |
| Class | BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests |
| Method | ChargeRules_ValidateFilterHistoryAndConcurrentOverlap |
| Objective | Verify chargerule history and concurrent overlap |
| Level | Integration |
| Type | Boundary |
| Preconditions | owned DB and two API callers |
| Input | current/future/adjacent/overlapping effective ranges; stale financial metadata |
| Procedure | CRUD/filter; concurrent overlapping creates; assert protected begun prices |
| Expected result | Only allowed active ranges;409 overlap; price history preserved; filters/page valid |
| Actual result | Only allowed active ranges;409 overlap; price history preserved; filters/page valid — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-002 / BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests.ChargeRules_ValidateFilterHistoryAndConcurrentOverlap |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-004 — Non-destructive seed and endpoint descriptors

| Field | Value |
|---|---|
| Case ID | TC-004 |
| Function / feature | Non-destructive seed and endpoint descriptors |
| Requirement | REQ-SEED |
| Class | BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests |
| Method | DevelopmentSeed_IsGatedDeterministicConcurrentAndNonDestructive; MoMoDescriptor_ContainsOnlyExternalReferencesAndNoExecution |
| Objective | Verify non-destructive seed and endpoint descriptors |
| Level | Integration |
| Type | Normal |
| Preconditions | Development/Production/test factories and original frozen schema |
| Input | seed off/on/repeated/concurrent; admin edits; external Platform references |
| Procedure | Run seed gated/repeated/concurrent; compare edits; inspect MoMo descriptor |
| Expected result | 1channel2rules1inactiveconfig; no overwrite or network/financial seed; Platform descriptor only references |
| Actual result | 1channel2rules1inactiveconfig; no overwrite or network/financial seed; Platform descriptor only references — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-003 / BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests.DevelopmentSeed_IsGatedDeterministicConcurrentAndNonDestructive; AUTO-004 / BizConnect.BillingPayment.IntegrationTests.ConfigurationWorkflowTests.MoMoDescriptor_ContainsOnlyExternalReferencesAndNoExecution |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-005 — Membership invoice contract and atomic source snapshot

| Field | Value |
|---|---|
| Case ID | TC-005 |
| Function / feature | Membership invoice contract and atomic source snapshot |
| Requirement | REQ-MEMBERSHIP |
| Class | BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests |
| Method | MembershipContract_ResolvesSnapshotRetriesAndConflictsWithoutDuplicatingFacts; MissingAmbiguousPricesAndInjectedAfterSqlFailure_DoNotLeaveFinancialRecords |
| Objective | Verify membership invoice contract and atomic source snapshot |
| Level | Integration |
| Type | Abnormal |
| Preconditions | Company service permission fixture; active/missing/ambiguous rule; owned DB |
| Input | obligation UUID, tenant/company/tier/due; equivalent/conflicting retry; injected SQL-before-commit failure |
| Procedure | POST contract; retry after price changes; conflict fields; test missing/ambiguous prices and injected rollback |
| Expected result | 201new/200same/409conflict/422missing; original financial snapshot; no orphan financial records |
| Actual result | 201new/200same/409conflict/422missing; original financial snapshot; no orphan financial records — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-011 / BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests.MembershipContract_ResolvesSnapshotRetriesAndConflictsWithoutDuplicatingFacts; AUTO-012 / BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests.MissingAmbiguousPricesAndInjectedAfterSqlFailure_DoNotLeaveFinancialRecords |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-006 — Invoice administration, version/history/events

| Field | Value |
|---|---|
| Case ID | TC-006 |
| Function / feature | Invoice administration, version/history/events |
| Requirement | REQ-INVOICE |
| Class | BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests |
| Method | DraftAdministration_ValidatesTotalsPreservesCreationHistoryAndIssuesMembershipEvent; LifecycleActions_WriteAtomicHistoryEventsProtectVersionsAndPaidFacts |
| Objective | Verify invoice administration, version/history/events |
| Level | Integration |
| Type | Abnormal |
| Preconditions | verified own-Tenant AA, issued/draft invoices and owned DB |
| Input | version/reason; legitimate issue/void/overdue and illegal paid/financial mutation |
| Procedure | Call actions; verify creation/transition history and outbox; stale writer and immutable financial snapshot |
| Expected result | Only allowed transitions; concurrency protected; Invoice/history/PENDING outbox atomic; manual paid denied |
| Actual result | Only allowed transitions; concurrency protected; Invoice/history/PENDING outbox atomic; manual paid denied — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-008 / BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests.DraftAdministration_ValidatesTotalsPreservesCreationHistoryAndIssuesMembershipEvent; AUTO-010 / BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests.LifecycleActions_WriteAtomicHistoryEventsProtectVersionsAndPaidFacts |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-007 — Source request concurrency across hosts

| Field | Value |
|---|---|
| Case ID | TC-007 |
| Function / feature | Source request concurrency across hosts |
| Requirement | REQ-IDEMPOTENCY |
| Class | BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests |
| Method | ConcurrentSourceRetries_AcrossIndependentHostsCreateExactlyOneInvoice |
| Objective | Verify source request concurrency across hosts |
| Level | Integration |
| Type | Boundary |
| Preconditions | two independent API hosts on same owned PostgreSQL |
| Input | 12 equivalent Company source requests |
| Procedure | Dispatch requests concurrently; inspect Invoice/Line/history/outbox counts |
| Expected result | Exactly1invoice,1line,2history,1issuanceoutbox;1created11recovered |
| Actual result | Exactly1invoice,1line,2history,1issuanceoutbox;1created11recovered — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-007 / BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests.ConcurrentSourceRetries_AcrossIndependentHostsCreateExactlyOneInvoice |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-008 — Production service JWT and internal recovery boundary

| Field | Value |
|---|---|
| Case ID | TC-008 |
| Function / feature | Production service JWT and internal recovery boundary |
| Requirement | REQ-SERVICE-AUTH |
| Class | BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests; BizConnect.BillingPayment.IntegrationTests.ServiceBoundaryTests |
| Method | InvoiceApiAuthorization_IsScopedAndInternalEndpointRequiresVerifiedService; InternalApis_ValidateRealServiceTokensNarrowPermissionsAndTenantScopeWhileDefaultRuntimeFailsClosed |
| Objective | Verify production service jwt and internal recovery boundary |
| Level | Integration |
| Type | Security |
| Preconditions | ephemeral RSA issuer trusted only by Billing API; seeded owned DB |
| Input | valid Company create/read scopes; spoofed headers/anonymous/invalid JWT/other service/foreign tenant/no key |
| Procedure | POST internal invoice; GET internal by-source; negative identity and permission variants; verify fail-closed health |
| Expected result | Valid service operation accepted;401 invalid/anonymous,403 wrong service/scope/tenant,503unconfigured; narrow read/create separation |
| Actual result | Valid service operation accepted;401 invalid/anonymous,403 wrong service/scope/tenant,503unconfigured; narrow read/create separation — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-009 / BizConnect.BillingPayment.IntegrationTests.InvoiceWorkflowTests.InvoiceApiAuthorization_IsScopedAndInternalEndpointRequiresVerifiedService; AUTO-031 / BizConnect.BillingPayment.IntegrationTests.ServiceBoundaryTests.InternalApis_ValidateRealServiceTokensNarrowPermissionsAndTenantScopeWhileDefaultRuntimeFailsClosed |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-009 — PaymentIntent idempotent launch

| Field | Value |
|---|---|
| Case ID | TC-009 |
| Function / feature | PaymentIntent idempotent launch |
| Requirement | REQ-INTENT |
| Class | BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests |
| Method | PaymentLaunch_PreservesUnpaidInvoiceUsesSnapshotAndIdempotentRequestAcrossHosts |
| Objective | Verify paymentintent idempotent launch |
| Level | Integration |
| Type | Boundary |
| Preconditions | issued Company payer invoice; active default MOMO config; two API hosts; controlled HTTP |
| Input | 10 concurrent same clientRequestId; conflicting other invoice |
| Procedure | Create across hosts; compare stable IDs/provider calls; inspect unpaid invoice/no transactions |
| Expected result | Exactly1intent/1providerCreate,stable request/order mapping; conflictinginvoice409; PENDING does not mean InvoicePAID |
| Actual result | Exactly1intent/1providerCreate,stable request/order mapping; conflictinginvoice409; PENDING does not mean InvoicePAID — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-019 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.PaymentLaunch_PreservesUnpaidInvoiceUsesSnapshotAndIdempotentRequestAcrossHosts |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-010 — Payer scope and destination selection

| Field | Value |
|---|---|
| Case ID | TC-010 |
| Function / feature | Payer scope and destination selection |
| Requirement | REQ-DESTINATION |
| Class | BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests |
| Method | PaymentAccess_RejectsOverridesForeignScopesMissingConfigurationAndClosedInvoicesWithoutCallingProvider; PlatformAndEventDestinations_UseAuthoritativePayeeAndPlatformNeverUsesTenantConfiguration |
| Objective | Verify payer scope and destination selection |
| Level | Integration |
| Type | Security |
| Preconditions | controlled payer/foreign/admin identities, owned DB, Platform/Event fixtures |
| Input | forbidden DTO fields; missing/inactive config; closed invoice; Platform external receiving ref; foreign Association payee |
| Procedure | Call payment endpoints; reject overrides/scopes/states; check correct destination/snapshot |
| Expected result | No provider call when missing/forbidden; Platform configIDnull; correct Tenant payee only; no fallback/fakeTenant |
| Actual result | No provider call when missing/forbidden; Platform configIDnull; correct Tenant payee only; no fallback/fakeTenant — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-018 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.PaymentAccess_RejectsOverridesForeignScopesMissingConfigurationAndClosedInvoicesWithoutCallingProvider; AUTO-020 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.PlatformAndEventDestinations_UseAuthoritativePayeeAndPlatformNeverUsesTenantConfiguration |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-011 — Signed IPN settlement and minimal safe metadata

| Field | Value |
|---|---|
| Case ID | TC-011 |
| Function / feature | Signed IPN settlement and minimal safe metadata |
| Requirement | REQ-IPN-SETTLEMENT |
| Class | BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests |
| Method | InvalidIpn_SignatureAmountPartnerRequestAndMalformedFieldsCannotMutateMoney; SignedIpn_SettlesAtomicallyAndDuplicateReplayLeavesOneFinancialTransitionAndSafeEvent |
| Objective | Verify signed ipn settlement and minimal safe metadata |
| Level | Integration |
| Type | Security |
| Preconditions | known pending intent, production HMAC adapter, controlled provider request |
| Input | valid IPN; duplicate3times; wrong HMAC/partner/request/amount/missing fields/unknown order |
| Procedure | POST signed IPN; assert money/history/events and sanitized metadata; inspect response for fake markers/signature |
| Expected result | Valid204;invalid401/400/404/409; one PAYMENT/allocation;exact invoice amount;providerhistory+PENDING11-fieldv1outbox;no credential/signature/reference leak |
| Actual result | Valid204;invalid401/400/404/409; one PAYMENT/allocation;exact invoice amount;providerhistory+PENDING11-fieldv1outbox;no credential/signature/reference leak — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-016 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.InvalidIpn_SignatureAmountPartnerRequestAndMalformedFieldsCannotMutateMoney; AUTO-022 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.SignedIpn_SettlesAtomicallyAndDuplicateReplayLeavesOneFinancialTransitionAndSafeEvent |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-012 — Replay, terminal failure and financial rollback

| Field | Value |
|---|---|
| Case ID | TC-012 |
| Function / feature | Replay, terminal failure and financial rollback |
| Requirement | REQ-ATOMICITY |
| Class | BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests |
| Method | DuplicateProviderTransaction_OnDifferentIntentAndOverpaymentNeverDoubleAllocates; SettlementFailure_AfterSqlBeforeCommitRollsBackAllFinancialRecordsAndAllowsSafeRetry; VerifiedTerminalFailure_CannotBeRewrittenAsSuccessAndQueryMismatchDoesNotPay |
| Objective | Verify replay, terminal failure and financial rollback |
| Level | Integration |
| Type | Abnormal |
| Preconditions | pending attempts, owned DB, controlled provider result and SaveChanges interceptor |
| Input | same transId different intent; distinct transId overpay; final failure then success; wrong Query amount; afterSQL failure |
| Procedure | Settle/replay/conflict; inject afterSQL beforecommit; inspect persisted rows; retry valid IPN |
| Expected result | No double allocation/overpay/terminal rewrite; failure rollback restores PENDING/unpaid and no orphan rows; valid retry settlesonce |
| Actual result | No double allocation/overpay/terminal rewrite; failure rollback restores PENDING/unpaid and no orphan rows; valid retry settlesonce — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-015 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.DuplicateProviderTransaction_OnDifferentIntentAndOverpaymentNeverDoubleAllocates; AUTO-021 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.SettlementFailure_AfterSqlBeforeCommitRollsBackAllFinancialRecordsAndAllowsSafeRetry; AUTO-024 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.VerifiedTerminalFailure_CannotBeRewrittenAsSuccessAndQueryMismatchDoesNotPay |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-013 — IPN and Query races across instances

| Field | Value |
|---|---|
| Case ID | TC-013 |
| Function / feature | IPN and Query races across instances |
| Requirement | REQ-CONCURRENCY |
| Class | BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests |
| Method | ConcurrentIpn_AcrossIndependentHostsAppliesOneTransactionAllocationHistoryAndOutbox; ConcurrentQueryAndIpn_UsesCommittedStateInsteadOfStaleSnapshot |
| Objective | Verify ipn and query races across instances |
| Level | Integration |
| Type | Boundary |
| Preconditions | two independent hosts share PG; controlled Query barrier |
| Input | 12duplicateIPNs; Query paused while another host settles IPN |
| Procedure | Run concurrent requests and query/IPN barrier; inspect committed state |
| Expected result | Exactly1transaction1allocation1PAIDhistory1statusoutbox1webhook; paidAmount500000; stale Query cannot overwrite |
| Actual result | Exactly1transaction1allocation1PAIDhistory1statusoutbox1webhook; paidAmount500000; stale Query cannot overwrite — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-013 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.ConcurrentIpn_AcrossIndependentHostsAppliesOneTransactionAllocationHistoryAndOutbox; AUTO-014 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.ConcurrentQueryAndIpn_UsesCommittedStateInsteadOfStaleSnapshot |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-014 — Uncertain Create and legacy partial recovery

| Field | Value |
|---|---|
| Case ID | TC-014 |
| Function / feature | Uncertain Create and legacy partial recovery |
| Requirement | REQ-RECOVERY |
| Class | BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests |
| Method | PartialPayment_UsesExactVerifiedOutstandingAttemptThenNewIntentCollectsOnlyRemaining; UncertainCreate_QueryRecoversWithoutAnotherCreateOrRedirectFinancialAuthority |
| Objective | Verify uncertain create and legacy partial recovery |
| Level | Integration |
| Type | Abnormal |
| Preconditions | owned DB, ambiguous network Create; controlled persisted legacy partial attempt |
| Input | same clientRequestId retry; signedQuery pending/success; legacy200000attempt then remaining300000 |
| Procedure | Recover same CREATED intent without another Create; process exact signed legacy amount; collect next remaining |
| Expected result | No redirect financial authority; Query recovery;PARTIALLY_PAID200000/paidAtnull thenPAID500000;2transactions2allocations2events |
| Actual result | No redirect financial authority; Query recovery;PARTIALLY_PAID200000/paidAtnull thenPAID500000;2transactions2allocations2events — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-017 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.PartialPayment_UsesExactVerifiedOutstandingAttemptThenNewIntentCollectsOnlyRemaining; AUTO-023 / BizConnect.BillingPayment.IntegrationTests.PaymentWorkflowTests.UncertainCreate_QueryRecoversWithoutAnotherCreateOrRedirectFinancialAuthority |
| Evidence | final-release Integration TRX |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-015 — HTTPS, health, Swagger and EF regression

| Field | Value |
|---|---|
| Case ID | TC-015 |
| Function / feature | HTTPS, health, Swagger and EF regression |
| Requirement | REQ-RUNTIME |
| Class | BizConnect.BillingPayment.IntegrationTests.HealthTests; BizConnect.BillingPayment.IntegrationTests.ScaffoldTests |
| Method | Health_ReturnsOk_WithoutDatabaseConnection; DevelopmentSwagger_ExposesConfigurationInvoiceAndMoMoApis_WithoutDatabaseOrProvider |
| Objective | Verify https, health, swagger and ef regression |
| Level | System runtime + integration evidence |
| Type | Normal |
| Preconditions | final built service, trusted local certificate; owned runtime DB and unavailableDB probe |
| Input | https://localhost:5105 health/UI/JSON; production IPN schema; final modelcheck |
| Procedure | Run CLI runtime script; fetch with default TLS; enumerate actual routes; test unavailable DB liveness; run EF tool |
| Expected result | health/UI/JSON200;41paths45ops; HMAC IPN schema/no globalBearer; health200 unavailableDB;modelNONE |
| Actual result | health/UI/JSON200;41paths45ops; HMAC IPN schema/no globalBearer; health200 unavailableDB;modelNONE — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | AUTO-006 / BizConnect.BillingPayment.IntegrationTests.HealthTests.Health_ReturnsOk_WithoutDatabaseConnection; AUTO-030 / BizConnect.BillingPayment.IntegrationTests.ScaffoldTests.DevelopmentSwagger_ExposesConfigurationInvoiceAndMoMoApis_WithoutDatabaseOrProvider |
| Evidence | final-release Integration TRX; https-result.json; swagger.json; database-result.json; ef-model.log |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |


### TC-016 — Production Docker non-root regression

| Field | Value |
|---|---|
| Case ID | TC-016 |
| Function / feature | Production Docker non-root regression |
| Requirement | REQ-DOCKER |
| Class | CLI runtime script |
| Method | verify-docker.ps1 |
| Objective | Verify production docker non-root regression |
| Level | System runtime + integration evidence |
| Type | Normal |
| Preconditions | final source; unmodifiedproductionDockerfile/officialfloatingtagsresolved; test-ownedimage/container |
| Input | build/publish,image USER/UID,HTTP8080,health/auth/Swagger |
| Procedure | Build unmodifiedproductionDockerfile; verifyofficialtagsresolve; runownedimage withallworkersenabled/missingdependencies; inspectid/status/productionSwagger;cleanup |
| Expected result | ProductionbuildPASS,appUID1654,health200,readiness503,SwaggerUI/JSON404,internalanonymous401,unconfiguredBearer503;noresourcedamage;historicalEOFnotreproduced |
| Actual result | ProductionbuildPASS,appUID1654,health200,readiness503,SwaggerUI/JSON404,internalanonymous401,unconfiguredBearer503;noresourcedamage;historicalEOFnotreproduced — assertions/CLI evidence PASS on final verified source |
| Status | Passed |
| Automated mapping | Task-owned automated CLI evidence, not an xUnit discovered test |
| Evidence | phase6/docker-result.json;phase6/docker-build-floating.log |
| Created By | <TBD> |
| Executed By | <TBD> |
| Executed Date | <TBD> (formal report field; technical verification date 2026-10-04 recorded separately) |
| Defect | N/A |
| LOC | N/A; not measured |
| Constraints / notes | Controlled identity/provider fixtures; no UAT/live provider transaction claim |
| Round 1 | Passed — actual automated technical execution |
| Round 2 | N/A — not executed |
| Round 3 | N/A — not executed |



## 10A. Phase 5 additional formal Integration/API/System cases

### TC-017

| Field | Value |
|---|---|
|Test Case ID|TC-017|
|Feature /Requirement|Receipt eligibility, idempotency, safe transaction discovery and history|
|Objective|Receipt eligibility, idempotency, safe transaction discovery and history|
|Type|Boundary|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|Arrange verified successful PAYMENT and pending/failed/cross-invoice fixtures.|
|Role/service identity|Payer/SA/scoped AA reads; actual payer issue tested|
|Endpoint|POST invoice/transaction/receipt;GET receipts/id;GET invoices/id/receipts|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|Run10issue calls across2hosts;compare IDs/numbers;GET by ID/invoice;try foreign BO,failed/pending payment andwrong invoice.|
|Expected|Scoped paginated history returns eligible local paymentTransactionId only;foreign403/pageSize101→400;one Receipt;server unique number;nullobjectKey;403foreign,422uncollected/failed/pending,409correlation;Receipt survives refund.|
|Actual|1 receipt from10requests;negative statuses verified;partial/full-refund case preserves same historical record.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-046:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Receipt_IssuesOnceAcrossHostsValidatesPaymentAndPreservesHistory; AUTO-047:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.ReceiptAndRefund_RejectPendingAndForeignInvoiceCorrelation|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|No PDF/object-storage/live financial evidence.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-018

| Field | Value |
|---|---|
|Test Case ID|TC-018|
|Feature /Requirement|Refund request, reserve, approval/rejection and scope|
|Objective|Refund request, reserve, approval/rejection and scope|
|Type|Security|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|Arrange verified successful500000PAYMENT.|
|Role/service identity|AA@own Tenant;BO/foreignAA/SA-on-Association/CUSTOM/anonymous negatives|
|Endpoint|POST invoice/transaction/refunds;POST refunds/id/approve|reject|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|Send10sameUUIDrequests across2hosts;changebodyfor409;reserve300000then race two200000requests;tryinvalidamount/scope;reject then reserve again;illegalexecute/approve checks.|
|Expected|One logical Refund;reservation≤500000;one extra200000 accepted/one409;privilegedownmoneyonly;rejectreleasesreservation;no provider callforinvalidrequest.|
|Actual|All assertions passed;2requests sum500000 afterrace,illegaltransitions rejected,originalfailedpayment rejected.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-054:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Refund_RejectAndInvalidRequestsDoNotCallProvider; AUTO-055:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Refund_RequestIdempotencyReservationsAndAuthorizationAcrossHosts|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|No live IAM adapter;controlled identity fixture.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-019

| Field | Value |
|---|---|
|Test Case ID|TC-019|
|Feature /Requirement|Verified partial/full refund financial facts|
|Objective|Verified partial/full refund financial facts|
|Type|Normal|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|Successful500000PAYMENT andissuedReceipt.|
|Role/service identity|AA@Association payee|
|Endpoint|POST request/approve/execute|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|Refund200000,inspectInvoicePAID;refund300000withdistinctproviderID;retryexecution;inspect Invoice/Refund/Transaction/Allocation/History/Outbox/Receipt.|
|Expected|PartialnotREFUNDED;fullREFUNDED;grosspaidAmount500000andpaidAtretained;2separateREFUNDtransactions;originalunchanged;eventsatomicPENDING.|
|Actual|2REFUNDtransactions;1originalPAYMENT/allocation/Receipt;8refundevents;1full-refundhistory;2totalinvoice-statusevents including originalPAID.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-052:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Refund_PartialThenFullKeepsGrossCollectionReceiptAndAtomicEvents|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|Controlled provider;no live returned money.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-020

| Field | Value |
|---|---|
|Test Case ID|TC-020|
|Feature /Requirement|Refund timeout idempotency and official Query recovery|
|Objective|Refund timeout idempotency and official Query recovery|
|Type|Abnormal|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|Approved fullRefund,productionadapterwithcontrolledHTTPfixture.|
|Role/service identity|AA@own Tenant|
|Endpoint|POST refunds/id/execute|refresh|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|Injecttimeoutduringexecute;assertsafe503;retryexecute;countproviderrequests;refresh twice withstableBRorder.|
|Expected|TimeoutdoesnotFAILED/release reservation;no secondrefundlaunch;Queryonly;oneSUCCEEDED/REFUNDtransaction.|
|Actual|PROCESSING survived;Execute retry no call;one Query result recovered;terminalrefresh didnotduplicate.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-056:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Refund_TimeoutRecoversSameProviderIdentityWithoutSecondExecute|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|Crash-before-send ambiguity also requires Query/operator recovery;no automatic resend.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-021

| Field | Value |
|---|---|
|Test Case ID|TC-021|
|Feature /Requirement|Refund execution race and mismatched/final provider results|
|Objective|Refund execution race and mismatched/final provider results|
|Type|Boundary|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|ApprovedRefund andcontrolledproviderbarrier;separatefixtureinvoiceforfailure.|
|Role/service identity|AA@own Tenant on2hosts|
|Endpoint|POST refunds/id/execute|refresh|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|Pause firstHTTPrefund;secondhostexecute;release;assertonecall/result;secondworkflowwrongamount→502;correctQuery1081→FAILED.|
|Expected|Singlelogicalproviderexecution;invalidfinancialresponsecannotcreditrefund;documentedfailurecreatesnofinancialrefundrecord.|
|Actual|One successfulREFUND transaction;wrongamount502;1081FAILED with0REFUNDtransactions.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-051:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Refund_ExecuteRaceCallsProviderOnceRejectsInvalidCorrelationAndFinalFailure|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|No claim documented response signature;verifiedTLS/correlation contract.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-022

| Field | Value |
|---|---|
|Test Case ID|TC-022|
|Feature /Requirement|Refund SQL-before-commit rollback|
|Objective|Refund SQL-before-commit rollback|
|Type|Abnormal|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|PROCESSINGRefund aftercontrolledtimeout;SaveChanges interceptor.|
|Role/service identity|Controlled verifiedAA|
|Endpoint|ApplicationRefundService.ExecuteAsync(recovery=true);thenPOSTrefresh|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|QuerysuccessunderinterceptorwhichthrowsafterSQLbeforecommit;inspectalltables;repeatverifiedrecoverywithoutinterceptor.|
|Expected|Rollbackallnewrefundmoney/history/successoutbox;retainPROCESSING/InvoicePAID;retrysettlesonce.|
|Actual|0REFUND transactions afterrollback;3priorrefundevents retained;successfulretrycreates1REFUND andInvoiceREFUNDED.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-053:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Refund_RecoveryCommitFailureRollsBackMoneyHistoryAndOutbox|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|Faultinjectionisin testassemblyonly.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-023

| Field | Value |
|---|---|
|Test Case ID|TC-023|
|Feature /Requirement|On-demand reconciliation matching, concurrency and recovery|
|Objective|On-demand reconciliation matching, concurrency and recovery|
|Type|Boundary|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|RealPG/knownlocalintents;controlledauthoritativeMoMo Query.|
|Role/service identity|SA@PLATFORM only|
|Endpoint|POST reconciliations;GET{id};POST{id}/run|close|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|Race2samebatchrequests;closecleanbatch;arrangewrongamount/provider42/missinglocal;verifyNEED_REVIEWandno mutation;invalidperiod/provideroverride/scopesdenied;pending7000keepsOPENthenrecoverrun.|
|Expected|Oneitemperbatch/intent;cleanMATCHED→CLOSED;amount/missingstatusescorrect;unresolvednotMATCHED;no payment/refundmutation.|
|Actual|1item/1PAYMENT/1allocation afterrace;3mismatch scenarioscorrect;close409;OPENretryworks;auth/invalidoverridesdenied.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-048:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Reconciliation_CleanBatchConcurrentRetryClosesWithoutFinancialMutation; AUTO-049:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Reconciliation_InvalidUnresolvedAndUnauthorizedRequestsFailSafely; AUTO-050:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Reconciliation_MismatchMissingSidesStayNeedReviewWithoutBlindRepair|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|PaymentQueryforlocalintentsonly;no bulkexternalledger/refundaudit/autorepair.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-024

| Field | Value |
|---|---|
|Test Case ID|TC-024|
|Feature /Requirement|Phase5 endpoint Swagger and real default authorization|
|Objective|Phase5 endpoint Swagger and real default authorization|
|Type|Security|
|Class/Component|FinancialLifecycleTests;ReceiptService/RefundService/ReconciliationService and existing MoMo adapter|
|Preconditions|Defaultidentityadapter;Developmenthost;DBavailable.|
|Role/service identity|Runtimeanonymous/unconfiguredBearer;controlledtestselsewhere|
|Endpoint|GET receipts/id/refunds/id/reconciliations/id;SwaggerDevelopmentJSON|
|Provider/database prerequisite|Disposable real PostgreSQL18;production MoMoPaymentClient with controlled HTTP fixture;no real keys/money|
|Detailed procedure|InspectnewSwaggeroperationsrequireBearer;invokeanonymousandunconfiguredBearerfor3newresources.|
|Expected|401anonymous;503trustedidentityunconfigured;noheader/devbypass;SwaggerrequiresBearer.|
|Actual|All criticalroute security andfail-closedresponsespassed;41paths45operations runtimeCLI.|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A;no invented human rounds|
|Automated mapping|AUTO-045:BizConnect.BillingPayment.IntegrationTests.FinancialLifecycleTests.Phase5SwaggerAndRuntimeAuth_AreProtectedWithoutBypass|
|Evidence|Current Phase5.1 IntegrationTRX46/46;database/HTTPS/Swagger/Docker logs where applicable|
|Limitations|ProductionSwagger404verifiedDocker;manualFEcallsremainBLOCKED.|
|Defect ID|N/A;no fabricated ticket|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|


## 10B. Phase 5.1 policy-resolution formal cases

These three representative cases group the requested valid/invalid/scope/0/1/>1/filter/privacy/public-auth scenarios. They map to exactly3 newly discovered API methods, not additional executions. All run with real PostgreSQL18 and production RS256 service verification, ephemeral RSA keys; no real MoMo network or human UAT.

### TC-025 — Trusted policy lookup and unchanged public authorization

| Field | Value |
|---|---|
|Test Case ID|TC-025|
|Feature /Requirement|Internal Membership Fee policy trust; retained public ChargeRule authorization|
|Objective|Allow only verified Company service with dedicated policy scope, without end-user impersonation|
|Type|Security|
|Class/Component|MembershipFeePolicyTests;MembershipFeePolicyController;BillingServiceAuthentication;JwtBillingServiceIdentityVerifier|
|Preconditions|Migrated isolated PostgreSQL;RSA2048 ephemeral public-key trust configured;default user adapter tested in separate runtime host|
|Input|Valid Company JWT with billing.membership-fee.policy.read;missing scope/create-only/read-only;wrong service/tenant;wrong signature/kid/issuer/audience;expired/future token;missing token;identity headers;missing trust;AA/SA/BO/CUSTOM/UNIT handles in test verifier only|
|Procedure|GET policy with each token/header;GET public ChargeRule for own/foreign Tenant and service JWT;repeat policy with no public trust and public endpoint with real unconfigured user verifier|
|Expected|Valid Company200;wrong service/scope/tenant403;invalid/missing JWT401;missing trust503 TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED;headers do not grant access;AA own public200,foreign403;service JWT cannot use public endpoint;SA/BO/CUSTOM/UNIT403;default userBearer503|
|Actual|All expected statuses observed;no user-role impersonation or financial writes;optional tenant_id restriction retained|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A|
|Automated mapping|AUTO-061:MembershipFeePolicyTests.PolicyAuthorization_UsesRealJwtNarrowScopeTenantRestrictionAndPreservesPublicUserBoundary;retained AUTO-001/AUTO-031 auth regression|
|Evidence|Phase5.1 final IntegrationTRX46/46;https-result.json (new policy anonymous401/unconfigured503);tests.log|
|Limitations|Runtime user verifier still unconfigured;ephemeral JWTs prove verifier contract,not deployed Company issuer/client|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-026 — Zero/one rule, UTC boundaries, safe response and read-only behavior

| Field | Value |
|---|---|
|Test Case ID|TC-026|
|Feature /Requirement|Membership Fee policy resolution;0/1 decision;input and financial-data minimization|
|Objective|Resolve only active effective Membership Fee rule in requested Tenant/tier using Billing UTC;return only needed decision|
|Type|Boundary|
|Class/Component|MembershipFeePolicyService;existing InvoiceStore.EffectiveMembershipRulesAsync|
|Preconditions|Isolated migrated PostgreSQL;valid Company policy JWT;controlled TimeProvider2035-01-01T12:00:00Z for exact boundaries|
|Input|No rule;inactive/future/expired/end-at-now/wrong Tenant/wrong tier/EVENT_FEE rules;one rule starting exactlynow;empty/malformed UUID;extra time/type/provider/amount/currency/status query;duplicate query|
|Procedure|GET empty policy;insert excluded fixture rules andGET;insert active start-boundary rule andGET;assert exact response keys/evaluatedAt;invalid-input GETs;compare complete ChargeRule rows before/after and count financial/config/inbox/outbox tables|
|Expected|0rule200 false/null;excluded rules stillfalse;1rule200 true/correct UUID;server timestamp exactUTC;start inclusive/end exclusive;extra/duplicate/invalid input400;only feeRequired,chargeRuleId,evaluatedAt;no amount/currency/merchant/secret;all rows unchanged/no side effects|
|Actual|All assertions passed;complete ChargeRule snapshot unchanged and all checked financial/config/inbox/outbox tables empty|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A|
|Automated mapping|AUTO-062:MembershipFeePolicyTests.PolicyResolution_FiltersAtServerUtcMinimizesResponseAndNeverWritesFinancialFacts;retained AUTO-028 schema rejects PLATFORM_SUBSCRIPTION ChargeRule|
|Evidence|Phase5.1 final IntegrationTRX46/46;swagger.json query/DTO;tests.log|
|Limitations|PLATFORM_SUBSCRIPTION is forbidden in ChargeRule persistence by unchanged CHECK;query override rejected400 instead of introducing invalid production data. Policy is an observation,not a price reservation;invoice later re-resolves price|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|

### TC-027 — Multiple-rule invariant fails closed

| Field | Value |
|---|---|
|Test Case ID|TC-027|
|Feature /Requirement|Ambiguous Membership Fee rule invariant|
|Objective|Never select an arbitrary rule or classify ambiguity as free|
|Type|Abnormal|
|Class/Component|MembershipFeePolicyService;BillingErrors safe ProblemDetails|
|Preconditions|Isolated migrated PostgreSQL;test-only EF insertion of2overlapping active rules simulating legacy/corrupt data;valid Company policy JWT|
|Input|Same Tenant/tier with2currently applicable Membership Fee rules|
|Procedure|GET internal policy;assert409/stable code/no feeRequired;check both ChargeRules retained and no financial/config/inbox/outbox writes;run old overlap prevention regression|
|Expected|409 AMBIGUOUS_MEMBERSHIP_CHARGE_RULE;safe code/traceId diagnostics only;no free decision;no invoice/payment/receipt/refund/event or config mutations|
|Actual|409/stable code observed;no feeRequired field;both rules retained;all checked side-effect tables empty;public overlap regression passes|
|Status /Round1|Passed;controlled automated execution|
|Round2 /Round3|N/A /N/A|
|Automated mapping|AUTO-063:MembershipFeePolicyTests.MultipleApplicableRules_FailClosedWithConflictAndNoFinancialSideEffects;AUTO-002 retained public overlap regression|
|Evidence|Phase5.1 final IntegrationTRX46/46;tests.log|
|Limitations|Direct fixture insertion is not allowed production administration;no new DB exclusion constraint/migration introduced|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>;technical date2026-10-04|
## 10C. Phase 6 additional formal Integration/API/System cases

### TC-028 — Outbox claim/ack/retry/at-least-once

|Field|Value|
|---|---|
|Test Case ID|TC-028|
|Feature|Outbox claim/ack/retry/at-least-once|
|Requirement|Supplied Phase6 Outbox claim/ack/retry/at-least-once acceptance; frozen17/164/1 and readonlyCompany|
|Objective|Prove Outbox claim/ack/retry/at-least-once with observable committed behavior and truthful transport boundary|
|Test type|Integration/System/API /Abnormal|
|Detailed Procedure|Use independent DB contexts; insert canonical PAID event and blocked transport, outage/poison/deferred/rejected rows; inject exception after ack/save; compare committed row state/UUID and retry recovery.|
|Preconditions|Real PostgreSQL18 migrated1, controlled transport with explicitAck/timeout/barriers; test-onlySA for retry API.|
|Service identity|Internalapplication/worker; no fabricatedproductionuseridentity|
|Broker/database prerequisite|RealPostgreSQL18 isolatedowneddatabase; controlledtesttransport/HTTP only; noInternetbrokerneeded|
|Expected|Only ack commitsPUBLISHED; pending beforeack; SkipLocked oneclaim; sameUUID replay aftercrash; safeboundedbackoff/FAILED/SAreset; exactCompany11-fieldv1.|
|Actual|6 methodsPassed; including two controlled deliveries for unavoidableack-beforecommit crash; no livebroker proof.|
|Status|Passed|
|Automated mapping|AUTO-068 /BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests.Publisher_AcknowledgementPreservesCompanyPaidV1AndSkipsPublishedRows; AUTO-072 /BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests.Publisher_PoisonAndDeferredRowsDoNotStarveLaterValidRows; AUTO-075 /BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests.Publisher_UnconfiguredTimeoutAndCancellationFailSafely; AUTO-079 /BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests.Publisher_MultipleContextsClaimOnceWhileAcknowledgementIsPending; AUTO-080 /BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests.Publisher_OutageBackoffExhaustionAndAdminRecoveryKeepOriginalIdentity; AUTO-081 /BizConnect.BillingPayment.IntegrationTests.OutboxDeliveryTests.Publisher_CrashAfterAcknowledgementReplaysSameUuidWithoutExactlyOnceClaim|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|Limitations|Controlled app transport only; TLS/auth/native broker acknowledgements/routing not verified.|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>; technicalexecution2026-10-04 separate|
|Round 1|Passed; actualcurrenttechnicalexecution|
|Round 2|N/A — notexecuted|
|Round 3|N/A — notexecuted|

### TC-029 — Inbox trusted envelope/idempotency/rollback

|Field|Value|
|---|---|
|Test Case ID|TC-029|
|Feature|Inbox trusted envelope/idempotency/rollback|
|Requirement|Supplied Phase6 Inbox trusted envelope/idempotency/rollback acceptance; frozen17/164/1 and readonlyCompany|
|Objective|Prove Inbox trusted envelope/idempotency/rollback with observable committed behavior and truthful transport boundary|
|Test type|Integration/System/API /Security|
|Detailed Procedure|Dispatch allowed triple via controlled verifiedproducer; reorderJSON; replay/concurrentcontexts; alterproducer/type/version/immutablefields; save handlerlocalrowthenfault; cancel; exhaust8attempts and recover withsamehandler.|
|Preconditions|Real PostgreSQL18; scopedtest-onlylocalhandler sharesprocessorDbContext; no production fakebusinesshandler.|
|Service identity|Controlled test-producer bound to registeredtype/version; no userrole/bodytenantauthority|
|Broker/database prerequisite|RealPostgreSQL18 isolatedowneddatabase; controlledtesttransport/HTTP only; noInternetbrokerneeded|
|Expected|One localmutation+PROCESSEDtransaction; duplicate nohandler; conflictingUUID rejects; wrongproducer/type/version nevermutates; rollback/savepoint+safefailure/backoff; cancellationnoextraInbox; max8retainsrow.|
|Actual|5 methodsPassed; concurrent2contexts totals1handler mutation; wrongproducerwrites0; failedhandlerbusinessrow0, laterretry1.|
|Status|Passed|
|Automated mapping|AUTO-071 /BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests.Inbox_TwoContextsDeliverDuplicateOnlyOnceAndCancellationRollsBack; AUTO-074 /BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests.Inbox_RetryLimitAndControlledRecoveryRetainEventAndRejectMissingHandler; AUTO-076 /BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests.Inbox_HandlerFailureRollsBackBusinessMutationAndRetriesSameMessageSafely; AUTO-083 /BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests.Inbox_UnexpectedProducerVersionTypeAndMalformedEnvelopeNeverExecuteHandler; AUTO-087 /BizConnect.BillingPayment.IntegrationTests.InboxDeliveryTests.Inbox_ProcessesAtomicallyAndDeduplicatesReorderedJsonWithoutSecondMutation|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|Limitations|Real RabbitMQ authenticatedUserId/manualACK/redelivery/DLQ verified TC034–035;productionbindings disabled.|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>; technicalexecution2026-10-04 separate|
|Round 1|Passed; actualcurrenttechnicalexecution|
|Round 2|N/A — notexecuted|
|Round 3|N/A — notexecuted|

### TC-030 — Explicit/overdue PaymentReminder enqueue

|Field|Value|
|---|---|
|Test Case ID|TC-030|
|Feature|Explicit/overdue PaymentReminder enqueue|
|Requirement|Supplied Phase6 Explicit/overdue PaymentReminder enqueue acceptance; frozen17/164/1 and readonlyCompany|
|Objective|Prove Explicit/overdue PaymentReminder enqueue with observable committed behavior and truthful transport boundary|
|Test type|Integration/System/API /Boundary|
|Detailed Procedure|Seed all7Invoice states, balances/times plus explicitSCHEDULEDrows; runtwoworkers/repeat; inject secondSaveexception after enqueue; retry; compare fullInvoiceJSON snapshot.|
|Preconditions|Real PostgreSQL18; existingInvoice/Reminder/Outboxschema; fixedcontrolledclock.|
|Service identity|Internalapplication/worker; no fabricatedproductionuseridentity|
|Broker/database prerequisite|RealPostgreSQL18 isolatedowneddatabase; controlledtesttransport/HTTP only; noInternetbrokerneeded|
|Expected|Outstanding/positive/timeonly; explicitdue+singleoverdue; deterministicoccurrence/eventID; atomicTRIGGERED+Outbox; no financialstate/contact/NotificationDBwrites.|
|Actual|3 methodsPassed; matrix6events, race1logicaloverdueevent, rollback0reminder/outbox thenretry1; InvoiceJSONunchanged.|
|Status|Passed|
|Automated mapping|AUTO-073 /BizConnect.BillingPayment.IntegrationTests.ReminderDeliveryTests.Reminder_StatusBalanceAndTimingMatrixEnqueuesOnlyOutstandingOccurrences; AUTO-078 /BizConnect.BillingPayment.IntegrationTests.ReminderDeliveryTests.Reminder_SaveFailureRollsBackScheduleAndOutboxThenRetrySucceeds; AUTO-084 /BizConnect.BillingPayment.IntegrationTests.ReminderDeliveryTests.Reminder_TwoInstancesAndRetryCreateOneLogicalOverdueEvent|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|Limitations|Approvedpre-duecadenceabsent; no daily/7day/3day policy; TRIGGERED=enqueued not externaldelivery.|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>; technicalexecution2026-10-04 separate|
|Round 1|Passed; actualcurrenttechnicalexecution|
|Round 2|N/A — notexecuted|
|Round 3|N/A — notexecuted|

### TC-031 — Scheduled reconciliation shared algorithm/concurrency/retry

|Field|Value|
|---|---|
|Test Case ID|TC-031|
|Feature|Scheduled reconciliation shared algorithm/concurrency/retry|
|Requirement|Supplied Phase6 Scheduled reconciliation shared algorithm/concurrency/retry acceptance; frozen17/164/1 and readonlyCompany|
|Objective|Prove Scheduled reconciliation shared algorithm/concurrency/retry with observable committed behavior and truthful transport boundary|
|Test type|Integration/System/API /Boundary|
|Detailed Procedure|Arrangepayment using retainedproduction Invoice/payment/IPN withcontrolledMoMoHTTP; holdQuery andrace2schedulerDBsessions; repeatwindow; failproviderOPEN thenadvancewindow andretry withamountmismatch.|
|Preconditions|Real PostgreSQL18; actualReconciliationService via internalport; fixedUTCclock; controlledMoMoHMACHTTP.|
|Service identity|Internalapplication/worker; no fabricatedproductionuseridentity|
|Broker/database prerequisite|RealPostgreSQL18 isolatedowneddatabase; controlledtesttransport/HTTP only; noInternetbrokerneeded|
|Expected|ConfiguredUTCwindow/deterministicbatch; onesessionlock; onebatch/item; provideroutageOPEN oldwindowretry; cleanMATCHED/mismatchNEED_REVIEW; no duplicateallocation/settlement/auto-repair.|
|Actual|2 methodsPassed; secondconcurrentschedulerfalse; onebatch/item/PAYMENT/allocation; oldbatchrecoveredafterwindowchange, grosspaid500000unchanged.|
|Status|Passed|
|Automated mapping|AUTO-069 /BizConnect.BillingPayment.IntegrationTests.ScheduledReconciliationTests.Scheduler_ProviderOutageRetriesOpenBatchAcrossWindowAndMismatchNeedsReviewWithoutRepair; AUTO-077 /BizConnect.BillingPayment.IntegrationTests.ScheduledReconciliationTests.Scheduler_UsesExistingAlgorithmAndDatabaseLockForOneLogicalWindowAcrossInstances|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|Limitations|No InternetMoMo; scheduler inspects up to100oldestOPEN fordeterministicID; missedofflinewindowsnotbackfilledautomatically.|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>; technicalexecution2026-10-04 separate|
|Round 1|Passed; actualcurrenttechnicalexecution|
|Round 2|N/A — notexecuted|
|Round 3|N/A — notexecuted|

### TC-032 — Recovery authorization/health/workers/config/shutdown

|Field|Value|
|---|---|
|Test Case ID|TC-032|
|Feature|Recovery authorization/health/workers/config/shutdown|
|Requirement|Supplied Phase6 Recovery authorization/health/workers/config/shutdown acceptance; frozen17/164/1 and readonlyCompany|
|Objective|Prove Recovery authorization/health/workers/config/shutdown with observable committed behavior and truthful transport boundary|
|Test type|Integration/System/API /Security|
|Detailed Procedure|Calltwo recoveryPOSTs withanon/SA/AA/BO/CUSTOM/UNIT andmissingrows/nonFAILED/nohandler; inspectsecuritySwagger; tryroleheader andunconfiguredruntime; verifyhealth/ready withDBandOutboxstates; startdisabled/enabled/invalid/faultworkers andstopunderdeadline.|
|Preconditions|Real PostgreSQL18/WAF forAPI; controlledend-userverifier onlytestassembly; isolated DI forworkerconfig/shutdown, safeLogger.|
|Service identity|Test-only verified SYSTEM SA@PLATFORM; deniedAA/BO/CUSTOM/UNIT; realruntimefailclosed|
|Broker/database prerequisite|RealPostgreSQL18 isolatedowneddatabase; controlledtesttransport/HTTP only; noInternetbrokerneeded|
|Expected|OnlyverifiedSYSTEMSA@PLATFORM;204sameIDor409/404; anonymous401/nonSA403/runtime503; noheaderbypass; live200/ready200or503; disablednorun, enabledinvoke, invalid/faultsafe-defer, gracefulcancellation.|
|Actual|4 methodsPassed; 3primaryAPIcases and1Infrastructureworkercase; production/HTTPS/Dockerobservationsin§6 reinforceactualruntime.|
|Status|Passed|
|Automated mapping|AUTO-070 /BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests.Readiness_TracksDatabaseAndEnabledBrokerWhileLivenessStaysIndependent; AUTO-082 /BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests.RecoverySwaggerAndRuntimeIdentityRemainFailClosedWithoutHeaderBypass; AUTO-085 /BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests.Workers_DefaultDisabledEnabledRunInvalidConfigAndGracefulStopAreSafe; AUTO-086 /BizConnect.BillingPayment.IntegrationTests.DeliveryOperationsTests.RecoveryApi_RequiresSystemPlatformSuperAdminAndOnlyRetriesFailedRows|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx; runtime/https-result.json; docker-result.json; docker-workers.log|
|Limitations|Real manual user identity adapter unconfigured; no force-published API; RabbitMQ adapter verified by TC033–036.|
|Defect ID|N/A|
|Created By /Executed By /Executed Date|<TBD> /<TBD> /<TBD>; technicalexecution2026-10-04 separate|
|Round 1|Passed; actualcurrenttechnicalexecution|
|Round 2|N/A — notexecuted|
|Round 3|N/A — notexecuted|

### TC-033 — Real confirmed Outbox, recovery and reminder

|Field|Value|
|---|---|
|Test Case ID|TC-033|
|Requirement/Function|Latest RabbitMQ continuation:Real confirmed Outbox, recovery and reminder|
|Feature/Component|Billing transport + existing Application delivery ports|
|Method|RabbitMqDeliveryTests.PaidOutbox/UnroutableMandatory/BrokerOutage/ConcurrentPublishers/CrashAfterRealConfirm/Reminder (6methods)|
|Objective|Prove Real confirmed Outbox, recovery and reminder with observable state/protocol assertions|
|Test type|Integration /Security (normal, abnormal, boundary grouped)|
|Preconditions|BuiltBilling.NET8;Unit pure controlledconfig;Integration ownedPG+officialRabbitMQ4.3.4;no deployment secret|
|Input||
|Detailed Procedure|Bindisolateddurablequeues;publish/get;stop/restart;checkretry/health;2publishers;faultDBsaveafterconfirm;dispatchReminder|
|Expected|Nativepersistentprops/envelope;PUBLISHEDonlyconfirm+routable;outage sameUUID;12distinct;crashreplaysUUID;reminderreachesbroker|
|Actual|All stated assertions passed in fresh final evidence|
|Status|Passed|
|Automated mapping|AUTO-088 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.BrokerOutage_RetrySameUuidAndReadinessRecoverAfterRealNodeRestart; AUTO-089 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.ConcurrentPublishers_PostgreSqlSkipLockedDistributesRealBrokerMessagesWithoutLoss; AUTO-090 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.CrashAfterRealConfirm_PostgreSqlRollbackReplaysSameEventIdAtLeastOnce; AUTO-095 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.PaidOutbox_RealConfirmPreservesCompanyV1EnvelopeAndPersistentProperties; AUTO-096 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.Reminder_EligibleDueInvoiceReachesRealBrokerWithoutNotificationOrFinancialMutation; AUTO-097 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.UnroutableMandatory_RealReturnDoesNotMarkPublishedAndRetainsRetryIdentity|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|Limitations|At-least-once;noCompanyE2E/Notification send|
|Defect ID|N/A;no fabricatedticket|
|Created By/Executed By/Executed Date|<TBD>/<TBD>/<TBD>;technical2026-10-04 separate|
|Round 1|Passed;actual final execution|
|Round 2|N/A—not executed as formalround|
|Round 3|N/A—not executed as formalround|
### TC-034 — ManualACK, durable retry, duplicate and DLQ

|Field|Value|
|---|---|
|Test Case ID|TC-034|
|Requirement/Function|Latest RabbitMQ continuation:ManualACK, durable retry, duplicate and DLQ|
|Feature/Component|Billing transport + existing Application delivery ports|
|Method|RabbitMqDeliveryTests.Inbox_* (4methods)|
|Objective|Prove ManualACK, durable retry, duplicate and DLQ with observable state/protocol assertions|
|Test type|Integration /Security|
|Preconditions|BuiltBilling.NET8;Unit pure controlledconfig;Integration ownedPG+officialRabbitMQ4.3.4;no deployment secret|
|Input||
|Detailed Procedure|Observeunackedwithheldtx;release/duplicate;checkDLQ/noeffect;ACKcommittedfailure;newadapterretries;boundedpre-intakeredelivery|
|Expected|OneInbox/oneeffect;noearlyACK;poisonDLQ;rollback/noerrorleak;retryrestart;pre-intake neverACK/lostsilently|
|Actual|All stated assertions passed in fresh final evidence|
|Status|Passed|
|Automated mapping|AUTO-091 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.Inbox_BeforeDurableIntakeFailureHasOneDelayedRedeliveryThenInspectableDlq; AUTO-092 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.Inbox_DurableFailureAckTransfersToBoundedApplicationRetryAndRecoversAfterAdapterRestart; AUTO-093 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.Inbox_ManualAckWaitsForCommitAndDuplicateRealDeliveriesMutateOnlyOnce; AUTO-094 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.Inbox_PoisonWrongProducerTypeVersionAndMalformedEnvelopeDeadLetterWithoutMutation|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|Limitations|Productionbindings empty/disabled;handler only tests;terminalFAILED inspectable|
|Defect ID|N/A;no fabricatedticket|
|Created By/Executed By/Executed Date|<TBD>/<TBD>/<TBD>;technical2026-10-04 separate|
|Round 1|Passed;actual final execution|
|Round 2|N/A—not executed as formalround|
|Round 3|N/A—not executed as formalround|
### TC-035 — Native authenticated publisher identity

|Field|Value|
|---|---|
|Test Case ID|TC-035|
|Requirement/Function|Latest RabbitMQ continuation:Native authenticated publisher identity|
|Feature/Component|Billing transport + existing Application delivery ports|
|Method|RabbitMqDeliveryTests.ValidatedUserId_NativeBrokerRejectsForgedAuthenticatedPublisherIdentity|
|Objective|Prove Native authenticated publisher identity with observable state/protocol assertions|
|Test type|Integration /Security|
|Preconditions|BuiltBilling.NET8;Unit pure controlledconfig;Integration ownedPG+officialRabbitMQ4.3.4;no deployment secret|
|Input||
|Detailed Procedure|PublishforgednativeUserId;assertbrokerrejection/channelclose;queuereceivesnothing|
|Expected|Cannotforgeothernativeauthenticateduser;body/headernotauth|
|Actual|All stated assertions passed in fresh final evidence|
|Status|Passed|
|Automated mapping|AUTO-098 / BizConnect.BillingPayment.IntegrationTests.RabbitMqDeliveryTests.ValidatedUserId_NativeBrokerRejectsForgedAuthenticatedPublisherIdentity|
|Evidence|phase6-rabbitmq/current-final/final-rabbitmq_net8.0_20261004124014.trx|
|Limitations|ProductionACL/noimpersonatortag prerequisite;externaldeploymentnotclaimed|
|Defect ID|N/A;no fabricatedticket|
|Created By/Executed By/Executed Date|<TBD>/<TBD>/<TBD>;technical2026-10-04 separate|
|Round 1|Passed;actual final execution|
|Round 2|N/A—not executed as formalround|
|Round 3|N/A—not executed as formalround|
### TC-036 — Canonical Compose full stack/DNS/volume

|Field|Value|
|---|---|
|Test Case ID|TC-036|
|Requirement/Function|Latest RabbitMQ continuation:Canonical Compose full stack/DNS/volume|
|Feature/Component|Billing transport + existing Application delivery ports|
|Method|verify-compose.ps1 + ignored ComposeProbe|
|Objective|Prove Canonical Compose full stack/DNS/volume with observable state/protocol assertions|
|Test type|System CLI /Normal|
|Preconditions|BuiltBilling.NET8;Unit pure controlledconfig;Integration ownedPG+officialRabbitMQ4.3.4;no deployment secret|
|Input||
|Detailed Procedure|Validateconfigs;start3;migrateappuser;DNS;seed/getOutbox;stop/start;recreatevolume;republish;UID/serverabsence/Swagger;cleanup|
|Expected|3healthy,DNS,live200/ready200;brokerdownlive200/ready503;restart/recreateready200/sameUUID;retainedqueue/vhost/user;UID1654;ProdSwagger404|
|Actual|All stated assertions passed in fresh final evidence|
|Status|Passed|
|Automated mapping|verify-compose.ps1 + ignored ComposeProbe;exactAUTO IDs/methods in§8|
|Evidence|phase6-rabbitmq/compose-result.json;compose-database.json;compose-published.json;compose-outage-pending.json;compose-recovery-published.json;docker-build-resolved.log|
|Limitations|RegistryEOF→exactcached.NETdigests;cachedPG18override;CLIoutside101;Companynotstarted|
|Defect ID|N/A;no fabricatedticket|
|Created By/Executed By/Executed Date|<TBD>/<TBD>/<TBD>;technical2026-10-04 separate|
|Round 1|Passed;actual final execution|
|Round 2|N/A—not executed as formalround|
|Round 3|N/A—not executed as formalround|

## 11. HISTORY — Phase6 statistics and requirement traceability

|Formal partition|Cases|Passed Round1|Failed|BLOCKED|Round2/3|
|---|---:|---:|---:|---:|---|
|Unit UT001–UT019|19|19|0|0|N/A|
|Non-Unit TC001–TC036|36|36|0|0|N/A|
|Total representative|55|55|0|0|N/A|

Formal55 is separate from xUnit101. TC016/TC036 CLI checks do not increase discovery. ActualRound1 only;no formalRound2/3/UAT/LOC/KLOC/coverage percentage invented.

|Formal dominant type|Unit|Non-Unit|Total|
|---|---:|---:|---:|
|Normal|2|5|7|
|Abnormal|3|8|11|
|Boundary|6|11|17|
|Security|8|12|20|
|Total|19|36|55|

### Fresh executable accounting by formal group

|Formal group|Unit|Infrastructure|API subset|Total unique|Evidence|
|---|---:|---:|---:|---:|---|
|TC-001|0|5|0|5|§8 exact final TRX|
|TC-002|0|0|2|2|§8 exact final TRX|
|TC-003|0|0|1|1|§8 exact final TRX|
|TC-004|0|2|0|2|§8 exact final TRX|
|TC-005|0|0|2|2|§8 exact final TRX|
|TC-006|0|0|2|2|§8 exact final TRX|
|TC-007|0|0|1|1|§8 exact final TRX|
|TC-008|0|0|2|2|§8 exact final TRX|
|TC-009|0|0|1|1|§8 exact final TRX|
|TC-010|0|0|2|2|§8 exact final TRX|
|TC-011|0|0|2|2|§8 exact final TRX|
|TC-012|0|0|3|3|§8 exact final TRX|
|TC-013|0|0|2|2|§8 exact final TRX|
|TC-014|0|0|2|2|§8 exact final TRX|
|TC-015|0|0|2|2|§8 exact final TRX|
|TC-017|0|0|2|2|§8 exact final TRX|
|TC-018|0|0|2|2|§8 exact final TRX|
|TC-019|0|0|1|1|§8 exact final TRX|
|TC-020|0|0|1|1|§8 exact final TRX|
|TC-021|0|0|1|1|§8 exact final TRX|
|TC-022|0|0|1|1|§8 exact final TRX|
|TC-023|0|0|3|3|§8 exact final TRX|
|TC-024|0|0|1|1|§8 exact final TRX|
|TC-025|0|0|1|1|§8 exact final TRX|
|TC-026|0|0|1|1|§8 exact final TRX|
|TC-027|0|0|1|1|§8 exact final TRX|
|TC-028|0|6|0|6|§8 exact final TRX|
|TC-029|0|5|0|5|§8 exact final TRX|
|TC-030|0|3|0|3|§8 exact final TRX|
|TC-031|0|2|0|2|§8 exact final TRX|
|TC-032|0|1|3|4|§8 exact final TRX|
|TC-033|0|6|0|6|§8 exact final TRX|
|TC-034|0|4|0|4|§8 exact final TRX|
|TC-035|0|1|0|1|§8 exact final TRX|
|UT-001|1|0|0|1|§8 exact final TRX|
|UT-002|1|0|0|1|§8 exact final TRX|
|UT-003|1|0|0|1|§8 exact final TRX|
|UT-004|1|0|0|1|§8 exact final TRX|
|UT-005|1|0|0|1|§8 exact final TRX|
|UT-006|2|0|0|2|§8 exact final TRX|
|UT-007|4|0|0|4|§8 exact final TRX|
|UT-008|2|0|0|2|§8 exact final TRX|
|UT-009|1|0|0|1|§8 exact final TRX|
|UT-010|1|0|0|1|§8 exact final TRX|
|UT-011|1|0|0|1|§8 exact final TRX|
|UT-012|1|0|0|1|§8 exact final TRX|
|UT-013|1|0|0|1|§8 exact final TRX|
|UT-014|1|0|0|1|§8 exact final TRX|
|UT-015|1|0|0|1|§8 exact final TRX|
|UT-016|1|0|0|1|§8 exact final TRX|
|UT-017|1|0|0|1|§8 exact final TRX|
|UT-018|1|0|0|1|§8 exact final TRX|
|UT-019|1|0|0|1|§8 exact final TRX|
|Total|24|35|42|101|API42/broker11 counted once|

|Requirement|Formal/automated|Evidence|
|---|---|---|
|Native confirmations/mandatory/routable persistentOutbox/PAID/reminder|TC033/6realBroker methods;TC028/030 regressions|Fresh realPG+RabbitMQ TRX +compose actualpublication|
|ManualACK/dedup/durable retry/poisonDLQ/pre-intakefailure|TC034/4realBroker methods;TC029 regressions|Nativeunacked/committedDB/effect/DLQ assertions|
|TLS/externalconfig/nofallback/nativeproduceridentity|UT017–019/TC035|3Unit+nativeforgedUserId realbroker;source review;ProdAMQPSnotexternalverification|
|Canonicalstack/DNS/health/outage/recreate/non-root|TC036/TC016/032|compose-result.json+HTTPS+image evidence|
|Scheduler/financial/auth/schema regressions|UT001–016/TC001–032|Freshfinal101inventory includes every prior87test|
|Company/other-service/model preservation|§14C|Before/afterSHA256/status/17-164-1 physical/EFNONE|

## 12. Evidence and security review

All current paths below are under ignored .artifacts/billing-payment/phase6-rabbitmq in Billing worktree. Administrative tester/reviewer/dates/sign-off remain<TBD>.

|Evidence|Observation|
|---|---|
|billing-before.json/company-before.json|Exact branch/HEAD/status/SHA256 preflight;Billing129pending,Company139|
|baseline-tests.log/baseline/*.trx|Fresh87/87 pre-write gate, historical after continuation|
|restore.log/build.log/tests.log/current-final/*.trx|Fresh101/101,24Unit/77Integration,0failed/0skipped,restorePASS,build0/0|
|ef-model.log|No pending changes;no schema rewrite|
|runtime/database-result.json|Non-admin billing_payment_user,PG18.4,17/164/1,17RESTRICT/0external/40CHECK|
|runtime/https-result.json|DefaultTLS5105,health/UI/JSON200,41/45;missingbroker/DBready503/live200,auth401/503|
|compose-result.json/compose-database.json|Canonical full stack healthy,DNS,non-rootUID1654,noembeddedbroker;native4.3.4;ready outage/recovery/recreate|
|compose-published.json/compose-outage-pending.json/compose-recovery-published.json|Actual Docker Billing worker→real broker11-fieldPAID,sameUUIDpending/recovery;no financial rewrite|
|docker-build.log/docker-build-retry.log|Fresh mutableMCRtaglookup EOF;not reported as success|
|docker-build-resolved.log/Dockerfile.resolved|Equivalent ignored Dockerfile pinned actual official.NETdigests;fresh application build PASS;productionDockerfile unchanged|
|rabbitmq-pull.log/rabbitmq-pull-retry.log|DockerHub4.3.6 auth EOF;actual cached4.3.4 officialRepoDigest used truthfully|
|preservation-result.json|Company405hashes/status unchanged;Billing frozen model/non-scope files preserved;exact18-file delta|
|source-scan.txt/security-result.json|Security/secret/cross-service scans categorized;no workingsecret/certbypass/foreignDBaccess/fakeproductionevent|

Security:Production requires AMQPS;no accept-any certificate/hostname downgrade;no guest fallback. BrokerUserId is native validated authentication metadata with externally enforced no-impersonator/per-service ACL prerequisite. No arbitrary event endpoint or test handler in production;empty inbound bindings. ACK timing/durable retry/poisonDLQ proved through real broker and PG. No logs dump body/providerexception/password. Integration keys/passwords ephemeral/test-only,never deployed. Docker runtimeUSERapp, broker separate. TLS deployment/realMoMo/humanUAT/liveCompany not claimed.

## 13. Defects, limitations and deferred matrix

|Item|Current state|Evidence/next action|
|---|---|---|
|NO APPROVED BROKER|RESOLVED latest explicit RabbitMQ approval|Production7.2.2 adapter + exact official Docker image + canonical Compose|
|NO REAL BROKER VERIFIED|RESOLVED|11real-broker tests and owned Compose full-stack PASS|
|Initial controlled retry fixture clock mismatch|Resolved before final runner|Shared controlledclock;fresh101/101;not production defect|
|Poison-test routing specificity|Strengthened before final runner|Valid bound routing independently exercises wrong producer/version|
|PowerShell system-helper/native port/template issues|Resolved in ignored verification helper|Final canonical Compose overallPASS;not application/model change|
|Mutable Docker registry EOF|Environment limitation|Official cached RabbitMQ4.3.4 /resolved.NETbase digests/cachedPG18;no fabricatedpullsuccess|
|Production AMQPS/certificates/ACL|NOT externally VERIFIED|Secure fail-closed policy exists;deployment provision/verify separately|
|Company broker consumer/Inbox/Membership ACTIVE E2E|NOT YET VERIFIED;deferred CompanyPhase6|Companyworktree unchanged;recommend next task only after Billing completion|
|Manual runtime user identity|BLOCKED TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED|Anonymous401/Bearer503;no dev/header bypass|
|Real MoMo Sandbox|NOT VERIFIED|No real credentials/safe external transaction;controlledHTTP retained|
|Human UAT/sign-off/reportmetadata|<TBD>/NOT PERFORMED|No agent identity substituted for tester|
|Durable terminalInbox failure|Inspectable FAILED;no automatic infinite retry|VerifiedSA recovery with registered handler/binding;operationalDLQ replay must preserve original identity|
|Scheduler large OPEN/manual backlog|Existing limitation preserved|Bounded100oldest candidate scan;operator review;no blind money repair|
|Renewal/proration/refund→Membership/Event/Platform producer adoption/final security/release|Deferred|No scope expansion/other service edits|

No remaining discovered test failure or Billing Phase6 acceptance blocker. Former broker blockers are resolved;deferred live Company/realMoMo/user identity are not fabricated Phase6 delivery claims.

## 14. HISTORY — exact Phase5 files changed /created

Compared to fresh Phase5-start SHA256 manifest:12 existing files modified +10 new =22 Git-visible files. All paths below are relative to Billing worktree. Domain/EF/migration/DbContext/other-service paths unchanged. Ignored technical evidence is not staged.

Modified existing files:

- services/billing-payment-service/docs/BILLING-PAYMENT-FE-INTEGRATION.md
- services/billing-payment-service/docs/BILLING-PAYMENT-RUNBOOK.md
- services/billing-payment-service/docs/BILLING-PAYMENT-SWAGGER-TEST-GUIDE.md
- services/billing-payment-service/docs/testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md
- services/billing-payment-service/README.md
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/DependencyInjection.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Payments/Contracts.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/DependencyInjection.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Payments/MoMoPaymentClient.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Payments/MoMoProtocol.cs
- services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/ScaffoldTests.cs
- services/billing-payment-service/tests/Shared/MoMoFixture.cs

New files:

- services/billing-payment-service/src/BizConnect.BillingPayment.API/Controllers/FinancialLifecycleController.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Finance/Contracts.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Finance/FinancialHistoryService.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Finance/FinancialRules.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Finance/ReceiptService.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Finance/ReconciliationService.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Finance/RefundService.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Finance/FinancialStore.cs
- services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/FinancialLifecycleTests.cs
- services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/FinancialPolicyTests.cs
## 14A. Exact Phase5.1 files changed/created

Compared to phase5-1/billing-before.json:7existing Git-visible files changed +3new files =10files, all under services/billing-payment-service. Git pending109→112:9modified+103untracked;0staged. Company preservation:392Git-visible files,branch/HEAD/status/hash unchanged;124pending/0staged. Frozen entity/model/migration files and public ChargeRule controller unchanged.

Changed existing:

- services/billing-payment-service/README.md
- services/billing-payment-service/docs/BILLING-PAYMENT-SWAGGER-TEST-GUIDE.md
- services/billing-payment-service/docs/BILLING-PAYMENT-RUNBOOK.md
- services/billing-payment-service/docs/BILLING-PAYMENT-FE-INTEGRATION.md
- services/billing-payment-service/docs/testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/DependencyInjection.cs
- services/billing-payment-service/tests/Shared/ServiceTokens.cs

New:

- services/billing-payment-service/src/BizConnect.BillingPayment.API/Controllers/MembershipFeePolicyController.cs
- services/billing-payment-service/src/BizConnect.BillingPayment.Application/Invoices/MembershipFeePolicyService.cs
- services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/MembershipFeePolicyTests.cs

No package/entity/EF/schema/migration change;one narrow internal GET. Test helper kid override uses generated ephemeral keys only. Ignored technical evidence under phase5-1 is separate from source/docs inventory;no stage/commit/push.
## 14B. Exact Phase6 files changed/created

Start-of-task hash delta: **26files =17new +9updated**. These are Phase6 changes against the preserved112pending baseline, not a list of all pending129files. All under Billing service. Ignored technical artifacts under .artifacts/billing-payment/phase6 are evidence and excluded from Git pending/filedelta. No additional phaseMarkdown.

|Change|Exact path relative to Billing worktree|
|---|---|
|Updated|services/billing-payment-service/docs/BILLING-PAYMENT-FE-INTEGRATION.md|
|Updated|services/billing-payment-service/docs/BILLING-PAYMENT-RUNBOOK.md|
|Updated|services/billing-payment-service/docs/BILLING-PAYMENT-SWAGGER-TEST-GUIDE.md|
|Updated|services/billing-payment-service/docs/testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md|
|Updated|services/billing-payment-service/README.md|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.API/Controllers/DeliveryOperationsController.cs|
|Updated|services/billing-payment-service/src/BizConnect.BillingPayment.API/Program.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Application/Delivery/Contracts.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Application/Delivery/OutboxPublisher.cs|
|Updated|services/billing-payment-service/src/BizConnect.BillingPayment.Application/Finance/ReconciliationService.cs|
|Updated|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/BizConnect.BillingPayment.Infrastructure.csproj|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/BillingDeliveryWorker.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/DeliveryReadiness.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/EventRecovery.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/InboxProcessor.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/OutboxStore.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/ReconciliationScheduler.cs|
|New|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/ReminderProcessor.cs|
|Updated|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/DependencyInjection.cs|
|New|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/DeliveryOperationsTests.cs|
|New|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/DeliveryTestSupport.cs|
|New|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/InboxDeliveryTests.cs|
|New|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/OutboxDeliveryTests.cs|
|New|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/ReminderDeliveryTests.cs|
|New|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/ScheduledReconciliationTests.cs|
|New|services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/DeliveryRulesTests.cs|


## 14C. Exact RabbitMQ continuation changed/new files

Baseline129pending retained;18files changed relative to fresh395-file preflight snapshot;6new and12updated. Canonical deploy changes authorized only in Billing worktree;Companycopy untouched. No model/DbContext/entity/mapping/migration/Dockerfile changes. No extra canonicalphase/reportMarkdown.

|Exact repository-relative path|Action|
|---|---|
|deploy/.env.example|Updated|
|deploy/docker-compose.external.yml|Updated|
|deploy/docker-compose.yml|Updated|
|services/billing-payment-service/docs/BILLING-PAYMENT-FE-INTEGRATION.md|Updated|
|services/billing-payment-service/docs/BILLING-PAYMENT-RUNBOOK.md|Updated|
|services/billing-payment-service/docs/BILLING-PAYMENT-SWAGGER-TEST-GUIDE.md|Updated|
|services/billing-payment-service/docs/testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md|Updated|
|services/billing-payment-service/README.md|Updated|
|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/BizConnect.BillingPayment.Infrastructure.csproj|Updated|
|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/DeliveryReadiness.cs|Updated|
|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/RabbitMqEventTransport.cs|New|
|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/RabbitMqInboxAdapter.cs|New|
|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Delivery/RabbitMqOptions.cs|New|
|services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/DependencyInjection.cs|Updated|
|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/BizConnect.BillingPayment.IntegrationTests.csproj|Updated|
|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RabbitMqDeliveryTests.cs|New|
|services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RabbitMqFixture.cs|New|
|services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/RabbitMqPolicyTests.cs|New|

## 15. Report5 export mapping and release status

Report5_Test Documentation.docx:§1–7scope/product/strategy/resources/current101results/frozenpersistence;§11–13statistics/traceability/evidence/limitations;§14Cfiles;§16all96requiredfacts. No generatedofficeartifact.

Report5_Unit Test.xls:§8all101inventoryincluding24Unit;§9/9A/9B/9C19representativeUnitcases. Brokerconfig/propertyguard/TLSpolicy Unit;SQL/nativebroker/ACK/Docker correctly Integration/System.

Report5_Test Report.xlsx:§8all101runnerrecords/77Integrationwith42API subset;§10/10A/10B/10C36non-Unitcases allPassedRound1. TC033formerbrokerblocker resolved;TC034–036receive/security/Compose. CLIoutside101;Round2/3N/A;administrative<TBD>. Fivecanonicaldocs aligned;noUAT/liveMoMo/CompanyE2Eclaim.

Billing PostgreSQL Outbox -> Dockerized real RabbitMQ VERIFIED

RabbitMQ -> Company live consumer NOT YET VERIFIED

No stage/commit/push. BILLING PAYMENT PHASE 6: COMPLETE

## 16. Required Phase6 final technical facts

|#|Fact|Current observed result|
|---|---|---|
|1|Initial worktree/branch|IDECompany root/feature_Company;all execution/writes explicitly existing Billing worktree|
|2|Branch switch|Not performed;correct Billing worktree used|
|3|Billing branch|feature/implementation_BillingPaymentService|
|4|Billing HEAD|3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788 unchanged|
|5|Preflight|87/87 fresh;EFNONE;non-admin17/164/1;HTTPS41/45|
|6|Pending before|129|
|7|Pending after|138|
|8|Modified/untracked/staged|12/126/0|
|9|Staged0|Confirmed;noindexwrites|
|10|Exact continuation files|18files,12updated+6new;§14C exactpaths|
|11|Company preservation|405hashes/status/branch/HEAD unchanged;139pending9modified130untracked0staged|
|12|RabbitMQ decision|Explicit latestuserapproval;formerbrokerblocker RESOLVED|
|13|RabbitMQ.Client|7.2.2 Infrastructure only;testtoolTestcontainers.RabbitMq4.15.0|
|14|Exact official image|rabbitmq:4.3.4-management@sha256:cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a|
|15|Image tag|4.3.4-management;actualserver_version4.3.4|
|16|Image digest|cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a resolved cached official RepoDigest|
|17|Canonical Compose|Billingworktree deploy/docker-compose.yml +docker-compose.external.yml;ownedignoredtestoverride only|
|18|RabbitMQ service|rabbitmq,separate infrastructurecontainer|
|19|Docker network|billing-p6rabbit-67c9357151_default owned verification;externalconfig bizconnect-local|
|20|Internal/exposed ports|RabbitMQ5672;Development127.0.0.1:5672;test randomloopback;Production externalAMQPS5671|
|21|Management|15672 Developmentloopback only;test randomloopback;notBillingAPI/publicProductionserver|
|22|Healthcheck|rabbitmq-diagnostics -q ping;5sec/timeout5/retries30/start10;actualhealthy|
|23|Named volume|rabbitmq-data;ownedbilling-p6rabbit-67c9357151_rabbitmq-data;stablehostname/recreate retained state|
|24|Credentials|Externally injected env/secretmanager;ephemeraltestbroker;no workingdefaultsecret|
|25|ProductionAMQPS|RequiredTLS1.2/1.3,chain/hostname/revocation,no customvalidationbypass;externaldeploymentnotverified|
|26|guest/guest|No fallback;guest rejectedbyoptions;canonicaltemplateblankcredential|
|27|Billing Dockerfile|Unchanged6project.NET8restore/publish;runtimeappUSER/HTTP8080|
|28|Broker insideimage|Absent/usr/sbin/rabbitmq-server and/usr/lib/rabbitmq;actualcontainerassertion|
|29|Exchange|bizconnect.events.v1|
|30|Exchange settings|topic,durabletrue,autoDeletefalse|
|31|DLX|bizconnect.dlx.v1,durabletopic/autoDeletefalse|
|32|Future Companyqueue|company-membership.billing-events.v1;notproductiondeclaredbyBilling|
|33|Future CompanyDLQ|company-membership.billing-events.dlq.v1;futureCompanyownsconsumer|
|34|Routing|ExacteventType;Companyfuturebind billing.invoice.status_changed.v1|
|35|Envelope|eventId,eventType,payloadVersion,occurredAt,producerService,aggregateType,aggregateId,payload;8portablefields|
|36|MessageId|eventId UUID preserved|
|37|Persistence|DeliveryMode2/Persistent,JSONUTF8,durableexchange/testqueue|
|38|Publisherconfirms|Native7.2.2 confirmationtracking;awaitedbeforePUBLISHED|
|39|Mandatory/unroutable|mandatorytrue;basic.return/nack→Rejected;actualunroutablePGrowpending/retry|
|40|OutboxPUBLISHED|Only confirmed+routable thenpublishedAt/save/commit|
|41|Retryidentity|SameUUID on outage/restart;actualCompose pending/published evidence|
|42|Crashafterconfirm|Realbrokerdelivered;faultDBsave rolledback;recovery replayssameUUID|
|43|At-least-once|Explicit;consumeridempotencyrequired;noexactly-onceclaim|
|44|Brokeroutage|Actualnode/Dockerstop;Outboxnotpublished/safeerror;processalive|
|45|Restart/recovery|SameUUID published;ready200 recovers;recreatevolume verified|
|46|Concurrentpublishers|2DBcontexts/nativeconnections;12distinctevents/12PUBLISHED;SKIPLOCKED preserved|
|47|Inboxadapter|Real RabbitMQ receive→existing IInboxProcessor;productionbindings empty/disabled|
|48|ManualACK|prefetch1;nativeunacked whiletxheld;ACKonlycommittedProcessed/Duplicate/durableRetry|
|49|Duplicate|SameUUID2brokerdeliveries→1Inbox/1handlereffect;safeACK|
|50|Poison/DLQ|Malformed/wrongproducer/type/version→DLQ/no financialeffect;pre-intakedelayedrequeueonce thenDLQ|
|51|Producer/type/version|Exact configuredbinding+broker-validatedUserId;nativeforgeryrejected;noimpersonator/per-serviceACL externalprerequisite|
|52|MembershipFeePAID|Actual11-fieldv1 throughrealRabbitMQ andDockerBillingworker|
|53|PaymentReminder|Existingeligibleoutstandingdueinvoice→Outbox→realRabbitMQ;nofinancialmutation/Notificationclaim|
|54|Scheduledreconciliation|Allprevious2realPGschedulerregressionspass;sharedPhase5algorithm/locks/retry preserved|
|55|Composefullstack|PASS canonicalBilling+PG+RabbitMQ;ownedrandomports/managedPG18override|
|56|DockerDNS|Billing getenthosts rabbitmq;actualnode reachability confirmed viareadiness/publication|
|57|RabbitMQhealth|Healthy;native4.3.4|
|58|Liveness|200healthy/brokerdown/DBunavailable|
|59|Readinesshealthy|200DB+enabledbroker|
|60|Readinessbrokerdown|503whilelive200|
|61|Readinessrecovery|200afterrestart/recreate;nextpublishconfirmed|
|62|Migrationname|20261003152741_InitialBillingPaymentSchema|
|63|Migrationcount|1;no newmigration|
|64|PostgreSQL/user|18.4Debian18.4-1.pgdg12+1;billing_payment_usernon-superuser runtime/migration/inspection|
|65|Businesstables|17|
|66|Businesscolumns|164|
|67|Foreignkeys|17internalRESTRICT/0external|
|68|CHECK|40|
|69|EFdrift|NONE;entity/mapping/DbContext/migration/snapshothashesunchanged|
|70|Unitdiscovered/pass/fail/skip|24/24/0/0|
|71|Integrationdiscovered/pass/fail/skip|77/77/0/0|
|72|APIsubset|42inside77;35Infrastructure includes11realBroker|
|73|Docker/Systemaccounting|CLIchecksnotseparatexUnitsuite/notaddedto101|
|74|Grandtotal|101/101/0/0,no doubledsubsets/history|
|75|Restore|PASS|
|76|Build|0errors/0warnings|
|77|HTTPS|https://localhost:5105/defaultTLS,no bypass;health/UI/JSON200|
|78|SwaggerDevelopment|UI/JSON200|
|79|SwaggerProduction|UI/JSON404|
|80|Paths|41|
|81|Operations|45|
|82|Dockerbuild/smoke|PASS fresh equivalentDockerfile officialresolved.NETdigests;mutableMCRtagEOF transparently recorded|
|83|Runtimeuser/UID|app/1654,HTTP8080|
|84|Securityscan|NoTLSbypass/authrolebypass/fakeproductionhandler/publicrelay;source-scan/security-result evidence|
|85|Secretscan|No workingbrokersecret/key/JWT/providerrawpayload added;ephemeralexternaltestenv only;noimagecredentials|
|86|Cross-serviceDBscan|No foreignDB/context/cross-serviceProjectReference;Billing appuseronly|
|87|Fivecanonicaldocs|README;SWAGGER-TEST-GUIDE;RUNBOOK;FE-INTEGRATION;testing/TEST-REPORT-SOURCE;exactpaths§14C|
|88|Report5inventory|101stableAUTO records,exactclass/method/category/objective/formal/outcome/evidence|
|89|FormalUnit|19representativeUT001–019;24realUnitmethods|
|90|FormalnonUnit|36representativeTC001–036;allPassedRound1;CLIexcludedrunnercount|
|91|Traceability|§8inventory/§9–10formal/§11statistics/§12evidence;round2/3N/A|
|92|Administrativefields|Project/documentcode,version,tester/reviewer/humandates/sign-off/UAT remain<TBD>;LOC/KLOC/coverageN/A|
|93|Outboxboundary|Billing PostgreSQL Outbox -> Dockerized real RabbitMQ VERIFIED|
|94|Companyboundary|RabbitMQ -> Company live consumer NOT YET VERIFIED|
|95|Deferredwork|Companyconsumer/Inbox/ACTIVEE2E,realMoMo/useradapter/ProductionAMQPSdeployment,renewal/proration/refundMembershippolicy/externalproduceradoption/finalrelease|
|96|Recommendation|ProceedCompanyPhase6inseparatescopedtask:declarefuturequeue/DLQ/exactPAIDbinding,verifiedproducer,durableInbox/manualACK,eventIddedup,liveACTIVEverification|

Current frozen17-table schema still contains164namedcolumns;previous162 aggregate corrected,no businesscolumn removed. Company preserved;no stage/commit/push.

BILLING PAYMENT PHASE 6: COMPLETE