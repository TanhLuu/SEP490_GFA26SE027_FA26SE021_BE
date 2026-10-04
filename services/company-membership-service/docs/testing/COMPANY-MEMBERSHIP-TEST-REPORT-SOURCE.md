# Company & Membership — Report 5 master test source

> **FINAL REPORT 5 CONSOLIDATION DEFERRED TO COMPANY PHASE 8.** Phase7 only updates factual current result in §6. §1–5/§7 onward are HISTORY Phase5/6, not current discovery. Formal cases/inventory/statistics are not expanded or finalized; current19 workflow mapping and fresh TRX are indexed in §6.

## 1. Authority, metadata and scope

Single canonical source for **Report5_Test Documentation.docx**, **Report5_Unit Test.xls**, **Report5_Test Report.xlsx**. Those templates were not edited. Authority is explicit Phase5 continuation requirements and actual service/Billing read-only contracts; no unseen SRS/BA document assumed.

Report owner/tester/reviewer/Created By/Executed By/UAT sign-off/report approval/date of human approval: **<TBD>**. Execution date: **2026-10-04**. LOC/KLOC and defect-density denominator: **<TBD>**, not invented. Automation is not UAT or human acceptance.

Scope: retained Phase1–4B plus production Company service JWT/Billing policy client, Membership lifecycle/change requests/contacts/tags/units/participation/MemberOffers. Financial authority stays in Billing; IAM owns user authentication/roles. No Business Staff/Company custom RBAC, cross-service references, Billing DB/financial model, real MoMo call or credential.

## 2. Worktree and mandatory preflight

Already in Company worktree: **E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE**, branch **feature/implementation_CompanyMembershipService**, HEAD **3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788**. No switch needed. Before **124 pending=7 modified+117 untracked; staged0**. Read-only preflight reconfirmed baseline58/58, EF no drift,32/278/2, existing Phase4B abstraction and public/unconfigured fee lookup. Billing Phase5.1 internal policy and exact service scopes inspected before source writes. Company manifest392 Git-visible hashes; Billing manifest378 hashes.

Billing worktree **E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE_BillingPayment**, branch **feature/implementation_BillingPaymentService**, same HEAD. Read-only throughout: **112 pending=9 modified+103 untracked; staged0**; all **378/378 hashes identical**, added/removed/changed0. No Billing build/test or source/doc write. Company Domain/entities/mappings/DbContext/snapshot/two migrations/Dockerfile/IAM adapters unchanged; no out-of-scope Git-visible delta. No stage/commit/push/reset/clean/stash/merge/rebase/pull.

## 3. Trusted contracts and policy

### Company → Billing

- Production JwtBillingCallCredentials uses Microsoft.IdentityModel.JsonWebTokens8.14.0, RSA2048+ RS256; typJWT; sub=service=company-membership-service; audience=billing-payment-service; issuer/kid/private PEM external. jti UUID, iat=nbf, tenant_id UUID, TTL default120/config60..300seconds. One exact scope per purpose: **billing.membership-fee.policy.read**, **billing.membership-fee.create**, **billing.membership-fee.read**. Thread-safe bounded32-entry process cache, refresh15seconds before expiry, clock rollback/config/kid/key rotation invalidates reuse. Missing/invalid/weak/public-only key fails503 BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED. No persisted JWT/key or Authorization logging.
- External configuration: BillingServiceAuthentication:Issuer/:KeyId/:PrivateKeyPem/:TokenLifetimeSeconds. Environment equivalents use double underscores; configure matching public-only trust/issuer/kid in Billing. No real values in source/seed/config/docs/image/evidence. Default allowed destination localhost:5105; other deployments require **BillingApi:BaseUrl + BillingApi:AllowedAuthority** exact HTTPS authority match. No redirects, default TLS/hostname validation,10s timeout/262144byte response bound/cancellation.
- **GET /api/internal/billing/membership-fee-policy?tenantId=UUID&membershipTierId=UUID** only; no public user-only ChargeRules call, no AA impersonation, no user token forwarding. Response exactly feeRequired/chargeRuleId/evaluatedAtUTC: false+null→0/free, true+nonemptyUUID→1/fee required. Billing controls serverUTC/[effective_from,effective_to). Contradictory/extra/missing fields503 BILLING_INVALID_RESPONSE. Billing ambiguous409→Company409 BILLING_POLICY_AMBIGUOUS;401/403→503 BILLING_AUTHENTICATION_FAILED;503/5xx→503 BILLING_DEPENDENCY_UNAVAILABLE;timeout→503 BILLING_TIMEOUT. None means free.
- POST /api/internal/billing/membership-fee-invoices exact five v1 fields: membershipFeeObligationId=application_id,tenantId,companyId,membershipTierId,dueAtUTC.201 first/200 equivalent accepted;409 conflicting obligation;422 missing rule NEVER free. No amount/currency/provider/payment-state override.
- GET /api/internal/billing/membership-fee-invoices/by-source/{applicationId}?tenantId=UUID uses read scope; response {invoice,lines,history}. Recover original application obligation and exact original due from Company-owned Outbox;404→same POST, found→no duplicate send, mismatch409/no overwrite. Do not generate new source ID or let caller inject invoiceId.
- TrustedBillingHost is a controlled in-process HTTP test host enforcing inspected Billing RS256/signature/issuer/audience/kid/type/lifetime/claims/scope/tenant policy. Production Company signer/client run unchanged against it using ephemeral RSA keys. No copied Billing entities/DB/financial engine. This proves contract compatibility, not deployed Billing/MoMo/broker E2E.

### Approval, events and remaining workflow

Free local approval: APPROVED application +ACTIVE Membership/startsAt/activatedAt +ACTIVATED history/Outbox atomic. Paid: approved eligibility +PENDING_FEE/no activation; after commit invoice HTTP may succeed or fail safely. Timeout409422/auth retains durable pending state; recovery uses original source/due.

Existing **billing.invoice.status_changed.v1/payloadVersion1** handler retained. Only authenticated upstream PAID with matching invoice/source application/tenant/COMPANY payer/company/TENANT payee activates PENDING_FEE. Inbox event PK +PostgreSQL advisory/row locks preserve duplicate/simultaneous delivery idempotency; Membership/history/Outbox/Inbox atomic. ISSUED/OVERDUE/PARTIALLY_PAID/VOID do not activate; REFUNDED does not auto-cancel. Live broker adapter/Outbox publisher remains deferred; never poll Billing DB or expose fake HTTP event.

AA SYSTEM ownTENANT lifecycle: ACTIVE→SUSPENDED/EXPIRED/CANCELLED {version,reason}; expiry needs existing elapsed EndsAt. BO ownCompany PENDING change request types UPGRADE_TIER/DOWNGRADE_TIER/LEAVE_ASSOCIATION/REACTIVATE; AA review; BO cancel; SA/CUSTOM/UNIT cannot review. Reactivate only SUSPENDED/EXPIRED, original term/activation preserved, no renewal. PENDING_FEE/CANCELLED rejected. Approved leave CANCELLED; no refund/delete.

Tier target sameTenant/ACTIVE/different. Free→free administrative change only when billingInvoiceId=null AND old/new internal policy0. Financial dependency409 **FINANCIAL_RECALCULATION_CONTRACT_DEFERRED**, request stays PENDING, history/tier unchanged; no invented proration/new invoice/credit. No tier-rank field means upgrade/downgrade are owner-declared request intent, not a fabricated ordering.

MembershipContacts separate global CompanyContacts; AA writes, BO ownread; atomic primary switch existingpartialunique. Tags ownTenant versioned CRUD/state/search and sameTenant idempotent assignments. Flexible UnitType/Unit valid parent/type/active ancestors/no self/cycle/foreignTenant. ACTIVE Membership join only; current composite interval retained, every join/leave append-only MembershipHistory preserves rejoin history. Effective participation false if Membership nonactive. Unit/Type no version column: tenant-serialized mutations, no invented field.

BO ownACTIVE Membership only creates/updates/activates informational offers. Effective visibility ACTIVE Membership +ACTIVE offer +half-openUTC period; scheduled/expired/nonactive Member false. Deactivate ARCHIVED; expiry actual ValidTo elapsed; historical rows not deleted. No commerce/checkout/payment flow.

Parent Membership version covers contacts/assignment/participation/offers/change requests; stale409 and row locks prevent cross-instance lost writes. Tag uses tag.version. All new admin families reject anonymous401,BO/foreignAA/SA/CUSTOM/UNIT403; permitted foreign child404. DTO unknown fields/integer enums reject400. No arbitrary status setter/manual PENDING_FEE activation.

### Retained boundaries

Registration ModelA/globalCompany/profile/publicprivacy/catalog/requirements snapshots/multiround information/invitation linkedDRAFT and application provenance retained. Production IAM allowlisted localHTTPS5100/account/live session+scoped SYSTEM roles unchanged; no identity headers/TLS bypass. TargetTenant validation port still NOT_VERIFIED; discovery does not label unknown fee FREE. Directory remains FOUNDATION/PARTIAL; binary storage/legal re-verification/IAM role consumer not implemented by this task.

## 4. History — not current results

| Snapshot | Unit | Integration/System | Total | Status |
|---|---:|---:|---:|---|
| Phase4B |10|48|58|58 passed/0 failed/0 skipped|
| Previous blocked Phase5 preflight |10|48|58|58 passed; fee-policy route blocker|
| Current continuation pre-write |10|48|58|58 passed before source writes|

Old policy blocker **RESOLVED by Billing Phase5.1**. Phase4B69paths/91operations and floating MCR metadataEOF/cached workaround are historical. Intermediate development failures (sandbox Docker denial; stale Swagger count/public recovery path assertions) repaired; not formal Round2/3. Repeated test executions do not create formal rounds.

## 5. Environment, evidence and reproduction

.NET SDK8 / net8.0 / ASP.NET; EF tool/Core8.0.11, Npgsql EF8.0.8; Windows/PowerShell +Docker PostgreSQL18.4. Integration fixture owns disposable containers and per-test databases; no shared public database recreated/dropped. Physical verification uses **cm_phase5_verifier**, company_membership_db in owned disposable container, not postgres admin. Current artifacts are ignored under **.artifacts/company-membership/phase5/**.

Run from repository root:

```powershell
$taskSolution='services/company-membership-service/BizConnect.CompanyMembership.sln'
dotnet restore $taskSolution
dotnet build $taskSolution --no-restore
dotnet test $taskSolution --no-build --logger trx
# Supply ConnectionStrings externally; do not store password/signing PEM here.
.artifacts/company-membership/tools/dotnet-ef migrations has-pending-model-changes --project services/company-membership-service/src/BizConnect.CompanyMembership.Infrastructure --startup-project services/company-membership-service/src/BizConnect.CompanyMembership.API --no-build
docker build -f services/company-membership-service/Dockerfile -t bizconnect-company-membership .
```

Evidence: company-before.json/billing-before.json, baseline*.trx/baseline-ef.log; restore.log/build.log; **authoritative-tests.log +authoritative/*.trx +test-inventory.json**; ef-final.log; database.json/ef-apply.log; runtime.json/swagger.json/production-swagger.log; docker-floating.log/docker.json; security-scan.txt; preservation.json/company-after.json/billing-after.json. Scripts verify-runtime.ps1/verify-preservation.ps1 scoped owned resources. No secret/token body in evidence. Shared container unchanged; audit-owned API/container/image cleaned.

## 6. CURRENT AUTHORITATIVE RESULT — Phase 7 fresh verification only

| Measure | Actual |
|---|---|
| Before / after discovered tests | **19 /19**; add **0 Fact/Theory**; existing workflows receive new assertions |
| Unit discovered/passed/failed/skipped | **5 /5 /0 /0** |
| Integration/System discovered/passed/failed/skipped | **14 /14 /0 /0** |
| Ordinary API /broker /persistence subsets | **10 /3 /1 within Integration**, not additional discoveries |
| GRAND TOTAL discovered/passed/failed/skipped | **19 /19 /0 /0**; fresh full unfiltered run; within hard maximum20 |
| Restore /build | PASS; **0 errors /0 warnings** |
| PostgreSQL | **18.4; company_membership_user@company_membership_db, non-superuser**, owned isolated verification/Compose DB |
| Business tables /columns /migrations | **32 /278 /2**; unchanged model/entities/mappings/snapshot/migrations |
| Migration names | 20261003122646_InitialCompanyMembershipSchema;20261003142857_AddMembershipInvitationApplicationLink |
| Constraints /EF | **39 RESTRICT internal FKs /35 CHECK /0 external FKs**; **no pending model changes** |
| IAM contract discovery | Read-only actual feature/implementation_IAMService at2c55962; **RS256**, issuer **https://localhost:5100**, actual common user audience **bizconnect.local**, local kid **iam-development-v1**; external SPKI public key only; no JWKS discovered or invented Company audience |
| User JWT boundary | Exact signature/algorithm/type/issuer/audience/kid/lifetime/skew30;required UUIDsub/sid/sst/jti,iat=nbf;key rotation and malformed/expired/future/unsigned/wrong-key failures grouped in existing Unit workflow. Missing public trust503;invalid401;no role/scope grant from token |
| Live authority boundary | Uncached production IAM account/permissions adapter;ACTIVE account matches signedsub;IAM owns session/stamp/revocation/device/MFA;exact scoped SYSTEM role. Controlled HTTP responses prove invalid/revoked/inactive/mismatch/unavailable behavior;real deployed IAM user session **NOT VERIFIED** |
| Authorization | AA ownTENANT;BO ownCOMPANY;SA platform registration, not substituteAA;CUSTOM/UNIT fail closed because no approved Company delegation exists. Identity headers ignored;route/request IDs do not grant authority |
| Input /redaction | UUID/enum/version/UTC/page/search guards retained;descriptions4000/reasons2000/contact500;metadata body1MiB. Safe400/401/403/404/409/413/500/503;REQUEST_TOO_LARGE;DATABASE_UNAVAILABLE;no raw provider/DB exception response or new credential/token logging |
| Company → Billing | Existing production RS256 signer/client+three distinct scopes,fee0/1/ambiguous/auth/timeout/malformed fail-closed,stable original application obligation/due retained;controlled trusted HTTP regression PASS;Billing files read-only |
| Membership invariants | PAID-only exact invoice/source/tenant/payer/payee correlation;duplicate/concurrent Inbox atomicity/history/outbox;closed lifecycle and stale versions;financial tier change remains deferred;contacts/tags/units/offers isolation/active/UTC/history guards PASS |
| Timestamp | Existing PostgreSQL microsecond comparison retained;next bucket rejected;no schema/transition redesign |
| Controlled AMQPS | **PASS** actual Production Company connection+consumer+real PostgreSQL;validCA/hostname/CRL accepts PAID;wrongCA/hostname rejected;Production plaintext/downgrade rejected. Default certificate/name/revocation checks retained;no validation callback/bypass |
| Broker least privilege | Runtime has no management/admin tags;configure/read exact own topology;write own queue/DLX;topic read only billing.invoice.status_changed.v1. Publish Billing/foreign queue/foreign bind denied403;bootstrap separate |
| RabbitMQ topology | Official4.3.4-management digest cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a;RabbitMQ.Client7.2.2;bizconnect.events.v1→company-membership.billing-events.v1;bizconnect.dlx.v1→company-membership.billing-events.dlq.v1 |
| E2E /delivery | Actual read-only Billing image/persisted Outbox/production publisher→real broker→Company transactional Inbox→ACTIVE;duplicate unchanged. Native/envelope producer,type/version/JSON/UUID and correlation rejects;manualACK aftercommit;poisonDLQ;bounded durable retry/backoff/restart retained |
| Outage /recovery | Broker stop→live200/ready503/no undelivered activation;restart/reconnect/volume persistence→ready200/PAID delivery |
| HTTPS /health | **https://localhost:5102** with default certificate validation;live/ready200;DBdownlive200/ready503;IAM not current readiness dependency |
| Swagger | Development UI/JSON200;**110 paths /145 operations**;Production404 |
| Docker | Fresh current Company build/smoke PASS;**USER app /UID1654 /HTTP8080**;separate PostgreSQL/RabbitMQ. Official resolved pinned .NET base digests in ignored build copy;production Dockerfile unchanged;33publishedfiles/no private material |
| Test-resource cleanup | One-day ephemeral CA confirmed by user through standard Windows trust dialog and removed by exact thumbprint in finally;owned broker/temp keys/containers/network/volumes cleaned;no root certificate policy override |
| Source /secret scan | No production TLS/auth bypass,identity-header grant,foreign IAM/Billing DB,actual private-key literal,unsupported financial product or cross-service business ProjectReference. Generated RSA/CA/broker values test-only;existing local Development DB value classified, no real production secret added |
| Company Git preflight /after | Existing targetworktree/branch feature/implementation_CompanyMembershipService,HEAD3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788;no switch;**152=14modified+138untracked→155=14modified+141untracked;staged0** |
| Phase7 delta /preservation | **16 existing files changed +3new /0deleted**, exact list in changed-files.txt relative to pre-write manifest. Billing **409/409 hashes/status/branch/HEAD unchanged;148=14modified+134untracked;staged0**. IAM audited tree and all outsideCompany files unchanged;frozen model unchanged |
| Canonical docs | Four engineering guides updated;this source only minimal current§6/history labels;no formal case expansion,new phase Markdown or template generation |
| Final report boundary | **FINAL REPORT 5 CONSOLIDATION DEFERRED TO COMPANY PHASE 8**. Company Phase8 will finalize this single canonical Report5 source,curated cases/evidence/release inventory;metadata remains<TBD> |
| External /product limits | Deployed IAM/public trust,Production AMQPS and real MoMo **NOT VERIFIED**;Tenant integration,Company Outbox publisher,renewal/proration/recalculation/refund/EventFee/PlatformSubscription deferred |
| Billing next | Recommend Billing Phase8 scoped final regression/release audit and its canonical Report5 consolidation;controlled broker evidence is not real payment/provider verification |
| Evidence | .artifacts/company-membership/phase7/verified/*.trx;test-counts.json;test-inventory.json;coverage-groups.json;final-report.json (85 facts);restore-final.log;build-final.log;ef-final.log;database.json;runtime.json;failure-result.json;Docker build/image scan;preservation-result.json;changed-files.txt |
| Git actions | **No stage /commit /push /reset /clean /stash /merge /rebase /pull**;Billing/IAM untouched |

## 7. HISTORY Phase5 automated inventory — not current discovery

| Stable ID | Assembly | Class | Method | Suite/category | Feature/objective | Actual | Formal mapping |
|---|---|---|---|---|---|---|---|
|AUT-AuthorizationTests.Adapter_DeniesUnapprovedDestination_RedirectsAndMalformedEvidence|BizConnect.CompanyMembership.IntegrationTests.dll|AuthorizationTests|Adapter_DeniesUnapprovedDestination_RedirectsAndMalformedEvidence|Integration/System /API subset|Adapter DeniesUnapprovedDestination RedirectsAndMalformedEvidence|Passed|CM-I-AuthorizationTests|
|AUT-AuthorizationTests.Swagger_DocumentsImplementedBusinessRoutes_AndScopedBearerSecurity|BizConnect.CompanyMembership.IntegrationTests.dll|AuthorizationTests|Swagger_DocumentsImplementedBusinessRoutes_AndScopedBearerSecurity|Integration/System /API subset|Swagger DocumentsImplementedBusinessRoutes AndScopedBearerSecurity|Passed|CM-I-AuthorizationTests|
|AUT-AuthorizationTests.TrustedIamResponses_EnforceActorScopeAndVerifiedEmail_IgnoreSpoofedHeaders|BizConnect.CompanyMembership.IntegrationTests.dll|AuthorizationTests|TrustedIamResponses_EnforceActorScopeAndVerifiedEmail_IgnoreSpoofedHeaders|Integration/System /API subset|TrustedIamResponses EnforceActorScopeAndVerifiedEmail IgnoreSpoofedHeaders|Passed|CM-I-AuthorizationTests|
|AUT-BillingContractTests.ActualV1WireContract_UsesFiveFields_InternalPolicy_AndDistinctAuthPurposes|BizConnect.CompanyMembership.IntegrationTests.dll|BillingContractTests|ActualV1WireContract_UsesFiveFields_InternalPolicy_AndDistinctAuthPurposes|Integration/System|ActualV1WireContract UsesFiveFields InternalPolicy AndDistinctAuthPurposes|Passed|CM-I-BillingContractTests|
|AUT-BillingContractTests.RuntimeCredentialAndDestinationBoundaries_FailClosedWithoutSending|BizConnect.CompanyMembership.IntegrationTests.dll|BillingContractTests|RuntimeCredentialAndDestinationBoundaries_FailClosedWithoutSending|Integration/System|RuntimeCredentialAndDestinationBoundaries FailClosedWithoutSending|Passed|CM-I-BillingContractTests|
|AUT-BillingContractTests.StatusFailures_TimeoutAndMalformedEvidence_AreSafeAndNeverBecomeFree|BizConnect.CompanyMembership.IntegrationTests.dll|BillingContractTests|StatusFailures_TimeoutAndMalformedEvidence_AreSafeAndNeverBecomeFree|Integration/System|StatusFailures TimeoutAndMalformedEvidence AreSafeAndNeverBecomeFree|Passed|CM-I-BillingContractTests|
|AUT-CompanyProfileTests.EveryNestedResource_ChecksAuthorizedCompany_AndCannotUseForeignChildIds|BizConnect.CompanyMembership.IntegrationTests.dll|CompanyProfileTests|EveryNestedResource_ChecksAuthorizedCompany_AndCannotUseForeignChildIds|Integration/System /API subset|EveryNestedResource ChecksAuthorizedCompany AndCannotUseForeignChildIds|Passed|CM-I-CompanyProfileTests|
|AUT-CompanyProfileTests.OwnerProfile_Resources_ChildIdor_Archive_Defaults_AndLegalFields|BizConnect.CompanyMembership.IntegrationTests.dll|CompanyProfileTests|OwnerProfile_Resources_ChildIdor_Archive_Defaults_AndLegalFields|Integration/System /API subset|OwnerProfile Resources ChildIdor Archive Defaults AndLegalFields|Passed|CM-I-CompanyProfileTests|
|AUT-CompanyProfileTests.PublicProjection_RequiresActivePublicPolicy_AndNeverLeaksRestrictedChildren|BizConnect.CompanyMembership.IntegrationTests.dll|CompanyProfileTests|PublicProjection_RequiresActivePublicPolicy_AndNeverLeaksRestrictedChildren|Integration/System /API subset|PublicProjection RequiresActivePublicPolicy AndNeverLeaksRestrictedChildren|Passed|CM-I-CompanyProfileTests|
|AUT-HealthTests.Health_ReturnsOk_WithoutDatabaseConnection|BizConnect.CompanyMembership.IntegrationTests.dll|HealthTests|Health_ReturnsOk_WithoutDatabaseConnection|Integration/System /API subset|Health ReturnsOk WithoutDatabaseConnection|Passed|CM-I-HealthTests|
|AUT-InvitationMigrationTests.Migration2_UpgradesExistingData_RollsBackAndReapplies_AndEnforcesLinkAndPrimaryConstraints|BizConnect.CompanyMembership.IntegrationTests.dll|InvitationMigrationTests|Migration2_UpgradesExistingData_RollsBackAndReapplies_AndEnforcesLinkAndPrimaryConstraints|Integration/System|Migration2 UpgradesExistingData RollsBackAndReapplies AndEnforcesLinkAndPrimaryConstraints|Passed|CM-I-InvitationMigrationTests|
|AUT-InvitationWorkflowTests.Acceptance_CreatesExactLinkedDraft_AtAcceptanceSnapshots_AndReusesPhase3Workflow|BizConnect.CompanyMembership.IntegrationTests.dll|InvitationWorkflowTests|Acceptance_CreatesExactLinkedDraft_AtAcceptanceSnapshots_AndReusesPhase3Workflow|Integration/System /API subset|Acceptance CreatesExactLinkedDraft AtAcceptanceSnapshots AndReusesPhase3Workflow|Passed|CM-I-InvitationWorkflowTests|
|AUT-InvitationWorkflowTests.AcceptanceFailureAfterSqlSave_RollsBackInvitationApplicationAndSnapshotsTogether|BizConnect.CompanyMembership.IntegrationTests.dll|InvitationWorkflowTests|AcceptanceFailureAfterSqlSave_RollsBackInvitationApplicationAndSnapshotsTogether|Integration/System /API subset|AcceptanceFailureAfterSqlSave RollsBackInvitationApplicationAndSnapshotsTogether|Passed|CM-I-InvitationWorkflowTests|
|AUT-InvitationWorkflowTests.CompetingAccepts_AndAcceptVersusCancel_CommitOneTerminalDecision|BizConnect.CompanyMembership.IntegrationTests.dll|InvitationWorkflowTests|CompetingAccepts_AndAcceptVersusCancel_CommitOneTerminalDecision|Integration/System /API subset|CompetingAccepts AndAcceptVersusCancel CommitOneTerminalDecision|Passed|CM-I-InvitationWorkflowTests|
|AUT-InvitationWorkflowTests.CreationAndAcceptance_ValidateCompanyTierAndExpiry_WithoutDefaultOrDuplicatePolicy|BizConnect.CompanyMembership.IntegrationTests.dll|InvitationWorkflowTests|CreationAndAcceptance_ValidateCompanyTierAndExpiry_WithoutDefaultOrDuplicatePolicy|Integration/System /API subset|CreationAndAcceptance ValidateCompanyTierAndExpiry WithoutDefaultOrDuplicatePolicy|Passed|CM-I-InvitationWorkflowTests|
|AUT-InvitationWorkflowTests.DeclineCancelAndEffectiveExpiry_PreserveTerminalStates_AndExpiryCommitsDespite409|BizConnect.CompanyMembership.IntegrationTests.dll|InvitationWorkflowTests|DeclineCancelAndEffectiveExpiry_PreserveTerminalStates_AndExpiryCommitsDespite409|Integration/System /API subset|DeclineCancelAndEffectiveExpiry PreserveTerminalStates AndExpiryCommitsDespite409|Passed|CM-I-InvitationWorkflowTests|
|AUT-InvitationWorkflowTests.InvitationAuthorization_IsScoped_RejectsMassAssignment_AndIamFailureDoesNotMutate|BizConnect.CompanyMembership.IntegrationTests.dll|InvitationWorkflowTests|InvitationAuthorization_IsScoped_RejectsMassAssignment_AndIamFailureDoesNotMutate|Integration/System /API subset|InvitationAuthorization IsScoped RejectsMassAssignment AndIamFailureDoesNotMutate|Passed|CM-I-InvitationWorkflowTests|
|AUT-MembershipApprovalTests.AfterSqlFailure_RollsBackApprovalAndPaidInboxHistoryOutboxAtomically|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|AfterSqlFailure_RollsBackApprovalAndPaidInboxHistoryOutboxAtomically|Integration/System /API subset|AfterSqlFailure RollsBackApprovalAndPaidInboxHistoryOutboxAtomically|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.ApprovalAndRetry_AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|ApprovalAndRetry_AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced|Integration/System /API subset|ApprovalAndRetry AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.ApprovalRevalidatesRequiredSnapshotEvidence_CompanyAndApprovedTier|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|ApprovalRevalidatesRequiredSnapshotEvidence_CompanyAndApprovedTier|Integration/System /API subset|ApprovalRevalidatesRequiredSnapshotEvidence CompanyAndApprovedTier|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.ConcurrentApprovals_CommitOneMembershipAndOneDecisionOnly|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|ConcurrentApprovals_CommitOneMembershipAndOneDecisionOnly|Integration/System /API subset|ConcurrentApprovals CommitOneMembershipAndOneDecisionOnly|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.FailedPaidCorrelation_CanRecoverAfterInvoiceReferenceExists_AndStaleWritesCannotOverwriteActivation|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|FailedPaidCorrelation_CanRecoverAfterInvoiceReferenceExists_AndStaleWritesCannotOverwriteActivation|Integration/System /API subset|FailedPaidCorrelation CanRecoverAfterInvoiceReferenceExists AndStaleWritesCannotOverwriteActivation|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.FreeApproval_IsAtomicActive_AndDuplicatesOrExistingRelationshipCannotCreateSecondMembership|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|FreeApproval_IsAtomicActive_AndDuplicatesOrExistingRelationshipCannotCreateSecondMembership|Integration/System /API subset|FreeApproval IsAtomicActive AndDuplicatesOrExistingRelationshipCannotCreateSecondMembership|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.InvitationLinkedApplicationApproval_PreservesTraceabilityAndUsesApplicationFeeIdentity|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|InvitationLinkedApplicationApproval_PreservesTraceabilityAndUsesApplicationFeeIdentity|Integration/System /API subset|InvitationLinkedApplicationApproval PreservesTraceabilityAndUsesApplicationFeeIdentity|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.InvoiceTimeout_IsDurablePending_RecoveryReadsSameSource_And200RetryReusesOriginalDue|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|InvoiceTimeout_IsDurablePending_RecoveryReadsSameSource_And200RetryReusesOriginalDue|Integration/System /API subset|InvoiceTimeout IsDurablePending RecoveryReadsSameSource And200RetryReusesOriginalDue|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.LostCreateResponse_ReconcilesLookupWithoutSecondSend_ConflictsAnd422NeverConvertToFree|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|LostCreateResponse_ReconcilesLookupWithoutSecondSend_ConflictsAnd422NeverConvertToFree|Integration/System /API subset|LostCreateResponse ReconcilesLookupWithoutSecondSend ConflictsAnd422NeverConvertToFree|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.PaidApproval_RequiresExplicitFutureUtcDue_UsesApplicationObligation_AndNeverActivatesOnInvoiceCreation|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|PaidApproval_RequiresExplicitFutureUtcDue_UsesApplicationObligation_AndNeverActivatesOnInvoiceCreation|Integration/System /API subset|PaidApproval RequiresExplicitFutureUtcDue UsesApplicationObligation AndNeverActivatesOnInvoiceCreation|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.PaidEvent_IsAtomicInboxActivation_IdempotentUnderConcurrentSameAndDistinctEventIds|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|PaidEvent_IsAtomicInboxActivation_IdempotentUnderConcurrentSameAndDistinctEventIds|Integration/System /API subset|PaidEvent IsAtomicInboxActivation IdempotentUnderConcurrentSameAndDistinctEventIds|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.RuleOutageOrMultipleRules_AbortApprovalAndCannotGrantFreeMembership|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|RuleOutageOrMultipleRules_AbortApprovalAndCannotGrantFreeMembership|Integration/System /API subset|RuleOutageOrMultipleRules AbortApprovalAndCannotGrantFreeMembership|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipApprovalTests.WrongCorrelationsUnsupportedContractsAndNonPaidEvents_NeverActivateOrCancel|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipApprovalTests|WrongCorrelationsUnsupportedContractsAndNonPaidEvents_NeverActivateOrCancel|Integration/System /API subset|WrongCorrelationsUnsupportedContractsAndNonPaidEvents NeverActivateOrCancel|Passed|CM-I-MembershipApprovalTests|
|AUT-MembershipManagementTests.ChangeRequests_TenantOwnerRoleAndStateIsolation_RejectCancelAndDuplicateProtection|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|ChangeRequests_TenantOwnerRoleAndStateIsolation_RejectCancelAndDuplicateProtection|Integration/System /API subset|ChangeRequests TenantOwnerRoleAndStateIsolation RejectCancelAndDuplicateProtection|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.ConcurrentInstances_OneLifecycleWinner_OnePrimaryWinner_AndOnePendingRequest|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|ConcurrentInstances_OneLifecycleWinner_OnePrimaryWinner_AndOnePendingRequest|Integration/System /API subset|ConcurrentInstances OneLifecycleWinner OnePrimaryWinner AndOnePendingRequest|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.Contacts_AtomicPrimarySwitch_ParentVersion_TenantOwnerReadAndGlobalDataPreserved|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|Contacts_AtomicPrimarySwitch_ParentVersion_TenantOwnerReadAndGlobalDataPreserved|Integration/System /API subset|Contacts AtomicPrimarySwitch ParentVersion TenantOwnerReadAndGlobalDataPreserved|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.Lifecycle_ExplicitVersionedActions_ExpiryTerm_ReactivationLeaveAndImmutableHistory|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|Lifecycle_ExplicitVersionedActions_ExpiryTerm_ReactivationLeaveAndImmutableHistory|Integration/System /API subset|Lifecycle ExplicitVersionedActions ExpiryTerm ReactivationLeaveAndImmutableHistory|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.NewAdminResources_ConsistentRoleIsolationAndForeignTenantRows|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|NewAdminResources_ConsistentRoleIsolationAndForeignTenantRows|Integration/System /API subset|NewAdminResources ConsistentRoleIsolationAndForeignTenantRows|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.Offers_OnlyOwnActiveMember_PublishingPeriodAndEffectiveVisibility_NoHistoricalDelete|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|Offers_OnlyOwnActiveMember_PublishingPeriodAndEffectiveVisibility_NoHistoricalDelete|Integration/System /API subset|Offers OnlyOwnActiveMember PublishingPeriodAndEffectiveVisibility NoHistoricalDelete|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.Tags_ConcurrencyStateTenantAssignmentIdempotencyAndMembershipFilter|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|Tags_ConcurrencyStateTenantAssignmentIdempotencyAndMembershipFilter|Integration/System /API subset|Tags ConcurrencyStateTenantAssignmentIdempotencyAndMembershipFilter|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.TierChanges_FreeAdministrativeUpgradeDowngrade_PaidOrAmbiguousPolicyStaysPending|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|TierChanges_FreeAdministrativeUpgradeDowngrade_PaidOrAmbiguousPolicyStaysPending|Integration/System /API subset|TierChanges FreeAdministrativeUpgradeDowngrade PaidOrAmbiguousPolicyStaysPending|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.UnitAndOfferRemainingLifecycle_UpdatesSchedulingExpiryAndReadPagination|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|UnitAndOfferRemainingLifecycle_UpdatesSchedulingExpiryAndReadPagination|Integration/System /API subset|UnitAndOfferRemainingLifecycle UpdatesSchedulingExpiryAndReadPagination|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipManagementTests.Units_FlexibleHierarchy_TenantIsolation_ActiveJoinLeaveRejoinHistoryAndStateGuards|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipManagementTests|Units_FlexibleHierarchy_TenantIsolation_ActiveJoinLeaveRejoinHistoryAndStateGuards|Integration/System /API subset|Units FlexibleHierarchy TenantIsolation ActiveJoinLeaveRejoinHistoryAndStateGuards|Passed|CM-I-MembershipManagementTests|
|AUT-MembershipWorkflowTests.Authorization_Idor_MassAssignment_AndIamDependencyRemainFailClosed|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|Authorization_Idor_MassAssignment_AndIamDependencyRemainFailClosed|Integration/System /API subset|Authorization Idor MassAssignment AndIamDependencyRemainFailClosed|Passed|CM-I-MembershipWorkflowTests|
|AUT-MembershipWorkflowTests.Catalog_IsTenantScoped_Unique_Descriptive_AndDiscoveryUsesOnlyActiveDefinitions|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|Catalog_IsTenantScoped_Unique_Descriptive_AndDiscoveryUsesOnlyActiveDefinitions|Integration/System /API subset|Catalog IsTenantScoped Unique Descriptive AndDiscoveryUsesOnlyActiveDefinitions|Passed|CM-I-MembershipWorkflowTests|
|AUT-MembershipWorkflowTests.CompetingReviewCommands_CommitExactlyOneRound_AndMapConflict|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|CompetingReviewCommands_CommitExactlyOneRound_AndMapConflict|Integration/System /API subset|CompetingReviewCommands CommitExactlyOneRound AndMapConflict|Passed|CM-I-MembershipWorkflowTests|
|AUT-MembershipWorkflowTests.Completeness_EnforcesSnapshotInformationAndLinkedDocuments_AndSubmittedEvidenceIsImmutable|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|Completeness_EnforcesSnapshotInformationAndLinkedDocuments_AndSubmittedEvidenceIsImmutable|Integration/System /API subset|Completeness EnforcesSnapshotInformationAndLinkedDocuments AndSubmittedEvidenceIsImmutable|Passed|CM-I-MembershipWorkflowTests|
|AUT-MembershipWorkflowTests.DraftSnapshots_AreImmutable_AndNewDefinitionsAffectOnlyFutureApplications|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|DraftSnapshots_AreImmutable_AndNewDefinitionsAffectOnlyFutureApplications|Integration/System /API subset|DraftSnapshots AreImmutable AndNewDefinitionsAffectOnlyFutureApplications|Passed|CM-I-MembershipWorkflowTests|
|AUT-MembershipWorkflowTests.MoreInfo_MultipleRounds_RequireResponsesAndCompleteness_ThenRejectWithoutMembershipOrCompanyChanges|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|MoreInfo_MultipleRounds_RequireResponsesAndCompleteness_ThenRejectWithoutMembershipOrCompanyChanges|Integration/System /API subset|MoreInfo MultipleRounds RequireResponsesAndCompleteness ThenRejectWithoutMembershipOrCompanyChanges|Passed|CM-I-MembershipWorkflowTests|
|AUT-MembershipWorkflowTests.NonActiveCompanies_AndTargetValidationPortErrors_BlockNewAndSubmittedApplications|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|NonActiveCompanies_AndTargetValidationPortErrors_BlockNewAndSubmittedApplications|Integration/System /API subset|NonActiveCompanies AndTargetValidationPortErrors BlockNewAndSubmittedApplications|Passed|CM-I-MembershipWorkflowTests|
|AUT-MembershipWorkflowTests.Transactions_RollBackDraftSnapshotsMoreInfoAndResubmit_AfterSqlWasWritten|BizConnect.CompanyMembership.IntegrationTests.dll|MembershipWorkflowTests|Transactions_RollBackDraftSnapshotsMoreInfoAndResubmit_AfterSqlWasWritten|Integration/System /API subset|Transactions RollBackDraftSnapshotsMoreInfoAndResubmit AfterSqlWasWritten|Passed|CM-I-MembershipWorkflowTests|
|AUT-PersistenceTests.Application_RequirementSnapshotOptionalDocumentAndForeignKeySafety|BizConnect.CompanyMembership.IntegrationTests.dll|PersistenceTests|Application_RequirementSnapshotOptionalDocumentAndForeignKeySafety|Integration/System|Application RequirementSnapshotOptionalDocumentAndForeignKeySafety|Passed|CM-I-PersistenceTests|
|AUT-PersistenceTests.Company_ModelA_SizeUniqueAndStaleWritesAreEnforced|BizConnect.CompanyMembership.IntegrationTests.dll|PersistenceTests|Company_ModelA_SizeUniqueAndStaleWritesAreEnforced|Integration/System|Company ModelA SizeUniqueAndStaleWritesAreEnforced|Passed|CM-I-PersistenceTests|
|AUT-PersistenceTests.Membership_MultipleTenants_UniquenessAndHistoryProtection|BizConnect.CompanyMembership.IntegrationTests.dll|PersistenceTests|Membership_MultipleTenants_UniquenessAndHistoryProtection|Integration/System|Membership MultipleTenants UniquenessAndHistoryProtection|Passed|CM-I-PersistenceTests|
|AUT-PersistenceTests.Migration_CreatesReconciledSchemaAndRollsBackWithoutModelDrift|BizConnect.CompanyMembership.IntegrationTests.dll|PersistenceTests|Migration_CreatesReconciledSchemaAndRollsBackWithoutModelDrift|Integration/System|Migration CreatesReconciledSchemaAndRollsBackWithoutModelDrift|Passed|CM-I-PersistenceTests|
|AUT-PersistenceTests.Registration_MetadataHistoryEnumChecksAndIntegrationPayloadRoundTrip|BizConnect.CompanyMembership.IntegrationTests.dll|PersistenceTests|Registration_MetadataHistoryEnumChecksAndIntegrationPayloadRoundTrip|Integration/System|Registration MetadataHistoryEnumChecksAndIntegrationPayloadRoundTrip|Passed|CM-I-PersistenceTests|
|AUT-PersistenceTests.TenantCatalogs_TagsRequirementsCompositeKeysAndVersionAdvance|BizConnect.CompanyMembership.IntegrationTests.dll|PersistenceTests|TenantCatalogs_TagsRequirementsCompositeKeysAndVersionAdvance|Integration/System|TenantCatalogs TagsRequirementsCompositeKeysAndVersionAdvance|Passed|CM-I-PersistenceTests|
|AUT-RegistrationWorkflowTests.ApprovalFailureAfterSqlSave_RollsBackCompanyRegistrationHistoryAndOutbox|BizConnect.CompanyMembership.IntegrationTests.dll|RegistrationWorkflowTests|ApprovalFailureAfterSqlSave_RollsBackCompanyRegistrationHistoryAndOutbox|Integration/System /API subset|ApprovalFailureAfterSqlSave RollsBackCompanyRegistrationHistoryAndOutbox|Passed|CM-I-RegistrationWorkflowTests|
|AUT-RegistrationWorkflowTests.CompetingApprovals_OnlyOneCommits_AndDuplicateEventCannotEscapeConcurrency|BizConnect.CompanyMembership.IntegrationTests.dll|RegistrationWorkflowTests|CompetingApprovals_OnlyOneCommits_AndDuplicateEventCannotEscapeConcurrency|Integration/System /API subset|CompetingApprovals OnlyOneCommits AndDuplicateEventCannotEscapeConcurrency|Passed|CM-I-RegistrationWorkflowTests|
|AUT-RegistrationWorkflowTests.MoreInfoCycle_Approval_IsAtomic_OutboxIsMinimal_AndNoMembershipIsCreated|BizConnect.CompanyMembership.IntegrationTests.dll|RegistrationWorkflowTests|MoreInfoCycle_Approval_IsAtomic_OutboxIsMinimal_AndNoMembershipIsCreated|Integration/System /API subset|MoreInfoCycle Approval IsAtomic OutboxIsMinimal AndNoMembershipIsCreated|Passed|CM-I-RegistrationWorkflowTests|
|AUT-RegistrationWorkflowTests.Rejection_RequiresReason_PreservesPendingCompany_AndEvidence|BizConnect.CompanyMembership.IntegrationTests.dll|RegistrationWorkflowTests|Rejection_RequiresReason_PreservesPendingCompany_AndEvidence|Integration/System /API subset|Rejection RequiresReason PreservesPendingCompany AndEvidence|Passed|CM-I-RegistrationWorkflowTests|
|AUT-TrustedBillingApprovalTests.CompanyApproval_UsesProductionJwtAcrossHttp_FreeAndPaidPathsAndStableRecoverySource|BizConnect.CompanyMembership.IntegrationTests.dll|TrustedBillingApprovalTests|CompanyApproval_UsesProductionJwtAcrossHttp_FreeAndPaidPathsAndStableRecoverySource|Integration/System /API subset|CompanyApproval UsesProductionJwtAcrossHttp FreeAndPaidPathsAndStableRecoverySource|Passed|CM-I-TrustedBillingApprovalTests|
|AUT-TrustedBillingTests.ProductionClientAndSigner_AcceptedByBillingCompatibleHost_PolicyCreateRetryConflictRecoveryAnd422|BizConnect.CompanyMembership.IntegrationTests.dll|TrustedBillingTests|ProductionClientAndSigner_AcceptedByBillingCompatibleHost_PolicyCreateRetryConflictRecoveryAnd422|Integration/System|ProductionClientAndSigner AcceptedByBillingCompatibleHost PolicyCreateRetryConflictRecoveryAnd422|Passed|CM-I-TrustedBillingTests|
|AUT-TrustedBillingTests.TrustedHost_RejectsWrongSignatureKidIssuerAudienceLifetimeScopeServiceAndIdentityHeaders|BizConnect.CompanyMembership.IntegrationTests.dll|TrustedBillingTests|TrustedHost_RejectsWrongSignatureKidIssuerAudienceLifetimeScopeServiceAndIdentityHeaders|Integration/System|TrustedHost RejectsWrongSignatureKidIssuerAudienceLifetimeScopeServiceAndIdentityHeaders|Passed|CM-I-TrustedBillingTests|
|AUT-BillingJwtTests.MissingInvalidOrRotatedAwaySigningConfig_FailsClosedAndDoesNotReuseCache|BizConnect.CompanyMembership.UnitTests.dll|BillingJwtTests|MissingInvalidOrRotatedAwaySigningConfig_FailsClosedAndDoesNotReuseCache|Unit|MissingInvalidOrRotatedAwaySigningConfig FailsClosedAndDoesNotReuseCache|Passed|CM-U-BillingJwtTests|
|AUT-BillingJwtTests.ProductionSigner_ExactBillingClaimsScopesAndSignature_CacheRefreshAndRotation|BizConnect.CompanyMembership.UnitTests.dll|BillingJwtTests|ProductionSigner_ExactBillingClaimsScopesAndSignature_CacheRefreshAndRotation|Unit|ProductionSigner ExactBillingClaimsScopesAndSignature CacheRefreshAndRotation|Passed|CM-U-BillingJwtTests|
|AUT-BusinessRulesTests.RegistrationLifecycle_IsClosed_AndTerminalStatesCannotReopen|BizConnect.CompanyMembership.UnitTests.dll|BusinessRulesTests|RegistrationLifecycle_IsClosed_AndTerminalStatesCannotReopen|Unit|RegistrationLifecycle IsClosed AndTerminalStatesCannotReopen|Passed|CM-U-BusinessRulesTests|
|AUT-BusinessRulesTests.VersionsAndOwnerDto_ProtectLegalAndSystemFields|BizConnect.CompanyMembership.UnitTests.dll|BusinessRulesTests|VersionsAndOwnerDto_ProtectLegalAndSystemFields|Unit|VersionsAndOwnerDto ProtectLegalAndSystemFields|Passed|CM-U-BusinessRulesTests|
|AUT-BusinessRulesTests.Visibility_RequiresActiveAndExplicitPublic_AndDefaultsArePrivate|BizConnect.CompanyMembership.UnitTests.dll|BusinessRulesTests|Visibility_RequiresActiveAndExplicitPublic_AndDefaultsArePrivate|Unit|Visibility RequiresActiveAndExplicitPublic AndDefaultsArePrivate|Passed|CM-U-BusinessRulesTests|
|AUT-DependencyInjectionTests.AddApplication_PreservesExistingRegistrations|BizConnect.CompanyMembership.UnitTests.dll|DependencyInjectionTests|AddApplication_PreservesExistingRegistrations|Unit|AddApplication PreservesExistingRegistrations|Passed|CM-U-DependencyInjectionTests|
|AUT-FeePolicyTests.Policy_ExactZeroOneDto_RejectsContradictionsMalformedFieldsAndFailureStatuses|BizConnect.CompanyMembership.UnitTests.dll|FeePolicyTests|Policy_ExactZeroOneDto_RejectsContradictionsMalformedFieldsAndFailureStatuses|Unit|Policy ExactZeroOneDto RejectsContradictionsMalformedFieldsAndFailureStatuses|Passed|CM-U-FeePolicyTests|
|AUT-InvitationRulesTests.ExpiryAndTransitions_AreClosed_AndCallerCannotAssignProvenanceOrSystemFields|BizConnect.CompanyMembership.UnitTests.dll|InvitationRulesTests|ExpiryAndTransitions_AreClosed_AndCallerCannotAssignProvenanceOrSystemFields|Unit|ExpiryAndTransitions AreClosed AndCallerCannotAssignProvenanceOrSystemFields|Passed|CM-U-InvitationRulesTests|
|AUT-MembershipBillingRulesTests.InvoiceCorrelationRejectsEveryMaterialMismatchWithoutFinancialAuthority|BizConnect.CompanyMembership.UnitTests.dll|MembershipBillingRulesTests|InvoiceCorrelationRejectsEveryMaterialMismatchWithoutFinancialAuthority|Unit|InvoiceCorrelationRejectsEveryMaterialMismatchWithoutFinancialAuthority|Passed|CM-U-MembershipBillingRulesTests|
|AUT-MembershipBillingRulesTests.OnlyActiveMembershipSatisfiesActiveCapabilities_AndClosedFinancialStatusesAreRecognized|BizConnect.CompanyMembership.UnitTests.dll|MembershipBillingRulesTests|OnlyActiveMembershipSatisfiesActiveCapabilities_AndClosedFinancialStatusesAreRecognized|Unit|OnlyActiveMembershipSatisfiesActiveCapabilities AndClosedFinancialStatusesAreRecognized|Passed|CM-U-MembershipBillingRulesTests|
|AUT-MembershipRulesTests.ApplicationAndInformationTransitions_AreClosed_AndOnlyDraftMoreInfoAreEditable|BizConnect.CompanyMembership.UnitTests.dll|MembershipRulesTests|ApplicationAndInformationTransitions_AreClosed_AndOnlyDraftMoreInfoAreEditable|Unit|ApplicationAndInformationTransitions AreClosed AndOnlyDraftMoreInfoAreEditable|Passed|CM-U-MembershipRulesTests|
|AUT-MembershipRulesTests.Completeness_RequiresMeaningfulInformation_AndDocumentLinkedToExactApplicationSnapshot|BizConnect.CompanyMembership.UnitTests.dll|MembershipRulesTests|Completeness_RequiresMeaningfulInformation_AndDocumentLinkedToExactApplicationSnapshot|Unit|Completeness RequiresMeaningfulInformation AndDocumentLinkedToExactApplicationSnapshot|Passed|CM-U-MembershipRulesTests|
|AUT-MembershipRulesTests.Snapshots_CopyDefinitions_AndTierSelectionIsActiveSameTenant_WithoutFeeOrLegalAuthority|BizConnect.CompanyMembership.UnitTests.dll|MembershipRulesTests|Snapshots_CopyDefinitions_AndTierSelectionIsActiveSameTenant_WithoutFeeOrLegalAuthority|Unit|Snapshots CopyDefinitions AndTierSelectionIsActiveSameTenant WithoutFeeOrLegalAuthority|Passed|CM-U-MembershipRulesTests|
|AUT-Phase5RulesTests.Hierarchy_RejectsSelfCycleAndMissingParent_AllowsFlexibleTrees|BizConnect.CompanyMembership.UnitTests.dll|Phase5RulesTests|Hierarchy_RejectsSelfCycleAndMissingParent_AllowsFlexibleTrees|Unit|Hierarchy RejectsSelfCycleAndMissingParent AllowsFlexibleTrees|Passed|CM-U-Phase5RulesTests|
|AUT-Phase5RulesTests.LifecycleMatrix_OnlyExplicitTransitionsAndReviewedReactivation|BizConnect.CompanyMembership.UnitTests.dll|Phase5RulesTests|LifecycleMatrix_OnlyExplicitTransitionsAndReviewedReactivation|Unit|LifecycleMatrix OnlyExplicitTransitionsAndReviewedReactivation|Passed|CM-U-Phase5RulesTests|
|AUT-Phase5RulesTests.OfferVisibility_RequiresActiveMembershipAndHalfOpenUtcPeriod|BizConnect.CompanyMembership.UnitTests.dll|Phase5RulesTests|OfferVisibility_RequiresActiveMembershipAndHalfOpenUtcPeriod|Unit|OfferVisibility RequiresActiveMembershipAndHalfOpenUtcPeriod|Passed|CM-U-Phase5RulesTests|
|AUT-Phase5RulesTests.RequestContracts_RequireVersionReasonContactNameAndBoundedTagName|BizConnect.CompanyMembership.UnitTests.dll|Phase5RulesTests|RequestContracts_RequireVersionReasonContactNameAndBoundedTagName|Unit|RequestContracts RequireVersionReasonContactNameAndBoundedTagName|Passed|CM-U-Phase5RulesTests|

Inventory IDs derive from class+method and remain stable across discovery order. No Theory row synthesized or Fact counted twice; actual TRX discovered78. Full class names use BizConnect.CompanyMembership.UnitTests or .IntegrationTests matching assembly. Each inventory row maps to the formal grouped case below; grouped sub-scenarios do not inflate automated count.

## 8. Formal Unit cases — representative grouped cases

Round1 is the fresh automated execution. Created By/Executed By are <TBD>; execution timestamp/date derives from TRX. Test classifications are mixed Normal/Abnormal/Boundary/Security within grouped cases; no fake classification totals.

### CM-U-BillingJwtTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-BillingJwtTests|
|Requirement /Feature|RS256/scoped trust/cache — explicit Phase5 plus retained regression|
|Component|BillingJwtTests;Unit|
|Method /Automated Mapping|MissingInvalidOrRotatedAwaySigningConfig_FailsClosedAndDoesNotReuseCache; ProductionSigner_ExactBillingClaimsScopesAndSignature_CacheRefreshAndRotation|
|Objective|Exact Billing claims/signature;bounded cache;early refresh;invalidconfig503,no token reuse|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|ephemeral RSA2048,configuration,controlled clock|
|Input|all three purposes; valid/missing/public-only/weak/rotated key;TTL0/301;cache concurrent callers|
|Procedure|Create and validate tokens;advance106s;rotatekid/key;40tenant cache;remove key;cancel|
|Expected|Exact Billing claims/signature;bounded cache;early refresh;invalidconfig503,no token reuse|
|Actual|2/2 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-U-BusinessRulesTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-BusinessRulesTests|
|Requirement /Feature|Registration lifecycle and normalized global identity — explicit Phase5 plus retained regression|
|Component|BusinessRulesTests;Unit|
|Method /Automated Mapping|RegistrationLifecycle_IsClosed_AndTerminalStatesCannotReopen; VersionsAndOwnerDto_ProtectLegalAndSystemFields; Visibility_RequiresActiveAndExplicitPublic_AndDefaultsArePrivate|
|Objective|Onlyallowedtransition;stabletaxidentity;noforeignroleauthority|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|pureRegistrationrules|
|Input|tax normalization/status transitions/modelA cases|
|Procedure|Runretainedrulesagainstnormalandinvalidcases|
|Expected|Onlyallowedtransition;stabletaxidentity;noforeignroleauthority|
|Actual|3/3 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-U-DependencyInjectionTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-DependencyInjectionTests|
|Requirement /Feature|Application DI registration — explicit Phase5 plus retained regression|
|Component|DependencyInjectionTests;Unit|
|Method /Automated Mapping|AddApplication_PreservesExistingRegistrations|
|Objective|Requiredregistrationsresolve;no cross-service dependencies|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|ServiceCollection|
|Input|Applicationregistration|
|Procedure|Registerandresolveapplicationservicecontracts|
|Expected|Requiredregistrationsresolve;no cross-service dependencies|
|Actual|1/1 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-U-FeePolicyTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-FeePolicyTests|
|Requirement /Feature|Internal fee policy interpretation — explicit Phase5 plus retained regression|
|Component|FeePolicyTests;Unit|
|Method /Automated Mapping|Policy_ExactZeroOneDto_RejectsContradictionsMalformedFieldsAndFailureStatuses|
|Objective|Only0/1 valid;ambiguous409;malformed/auth/outagefailclosed;public API unused|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|controlled HTTP handler;production client|
|Input|exactfalse/null,true/UUID;contradictory/extra/nonUTC;409/401/403/503|
|Procedure|Call existing policy port with each DTO/status|
|Expected|Only0/1 valid;ambiguous409;malformed/auth/outagefailclosed;public API unused|
|Actual|1/1 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-U-InvitationRulesTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-InvitationRulesTests|
|Requirement /Feature|Invitation effective expiry and acceptance — explicit Phase5 plus retained regression|
|Component|InvitationRulesTests;Unit|
|Method /Automated Mapping|ExpiryAndTransitions_AreClosed_AndCallerCannotAssignProvenanceOrSystemFields|
|Objective|Elapsedinvitationnotaccepted;terminalstatesprotected|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|pureInvitationrules|
|Input|pending/terminal/elapsed/locale timestampcases|
|Procedure|Computeeffective statusandallowedresponses|
|Expected|Elapsedinvitationnotaccepted;terminalstatesprotected|
|Actual|1/1 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-U-MembershipBillingRulesTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-MembershipBillingRulesTests|
|Requirement /Feature|Invoice/event correlation and active capability — explicit Phase5 plus retained regression|
|Component|MembershipBillingRulesTests;Unit|
|Method /Automated Mapping|InvoiceCorrelationRejectsEveryMaterialMismatchWithoutFinancialAuthority; OnlyActiveMembershipSatisfiesActiveCapabilities_AndClosedFinancialStatusesAreRecognized|
|Objective|Exactsource/partyfactsrequired;onlyACTIVEsatisfiescapability|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|pure v1DTO/rules|
|Input|matching and mismatchedparty/source/due;known/unknownstatus|
|Procedure|Validatecorrelations/status/activecapability|
|Expected|Exactsource/partyfactsrequired;onlyACTIVEsatisfiescapability|
|Actual|2/2 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-U-MembershipRulesTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-MembershipRulesTests|
|Requirement /Feature|Tier/application snapshot/state boundaries — explicit Phase5 plus retained regression|
|Component|MembershipRulesTests;Unit|
|Method /Automated Mapping|ApplicationAndInformationTransitions_AreClosed_AndOnlyDraftMoreInfoAreEditable; Completeness_RequiresMeaningfulInformation_AndDocumentLinkedToExactApplicationSnapshot; Snapshots_CopyDefinitions_AndTierSelectionIsActiveSameTenant_WithoutFeeOrLegalAuthority|
|Objective|Allowed lifecycle/required evidence only;immutable source snapshots|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|pureMembershiprules|
|Input|valid/invalidtransitions,evidence,snapshotcases|
|Procedure|Execute retained transition/snapshot/completeness methods|
|Expected|Allowed lifecycle/required evidence only;immutable source snapshots|
|Actual|3/3 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-U-Phase5RulesTests

| Field | Value |
|---|---|
|Test Case ID|CM-U-Phase5RulesTests|
|Requirement /Feature|Lifecycle/change/contact/tag/unit/offer rules — explicit Phase5 plus retained regression|
|Component|Phase5RulesTests;Unit|
|Method /Automated Mapping|Hierarchy_RejectsSelfCycleAndMissingParent_AllowsFlexibleTrees; LifecycleMatrix_OnlyExplicitTransitionsAndReviewedReactivation; OfferVisibility_RequiresActiveMembershipAndHalfOpenUtcPeriod; RequestContracts_RequireVersionReasonContactNameAndBoundedTagName|
|Objective|No arbitrary/PENDINGmanualactivation;reactivateonlysusp/expired;activeeligibility;invalidfieldsrejected|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|pure rules and actual DataAnnotations DTO contracts|
|Input|allstatuspairs;self/cycle/missingparent;UTCendboundary;missingversion/type;contactemail;tag100/101|
|Procedure|Run lifecyclematrix/hierarchy/visibility;validate requestDTOs|
|Expected|No arbitrary/PENDINGmanualactivation;reactivateonlysusp/expired;activeeligibility;invalidfieldsrejected|
|Actual|4/4 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

## 9. Formal non-Unit cases — Integration/System/API


### CM-I-AuthorizationTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-AuthorizationTests|
|Requirement /Feature|Production IAM authentication/role scope/Swagger — explicit Phase5 plus retained regression|
|Component|AuthorizationTests;Integration/System|
|Method /Automated Mapping|Adapter_DeniesUnapprovedDestination_RedirectsAndMalformedEvidence; Swagger_DocumentsImplementedBusinessRoutes_AndScopedBearerSecurity; TrustedIamResponses_EnforceActorScopeAndVerifiedEmail_IgnoreSpoofedHeaders|
|Objective|401/403/503correct;noheadersbypass;newroutespresent;publicprofileanonymous|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;controlledtrustedIAMHTTP|
|Input|valid/anonymous/spoofed/foreignscope/malformedIAM;Swagger|
|Procedure|ExerciseproductionAPI/authadapter;readSwagger|
|Expected|401/403/503correct;noheadersbypass;newroutespresent;publicprofileanonymous|
|Actual|3/3 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-BillingContractTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-BillingContractTests|
|Requirement /Feature|Exact v1 consumer wire/response/auth purpose/destination boundaries — explicit Phase5 plus retained regression|
|Component|BillingContractTests;Integration/System|
|Method /Automated Mapping|ActualV1WireContract_UsesFiveFields_InternalPolicy_AndDistinctAuthPurposes; RuntimeCredentialAndDestinationBoundaries_FailClosedWithoutSending; StatusFailures_TimeoutAndMalformedEvidence_AreSafeAndNeverBecomeFree|
|Objective|No publicChargeRules;sanitizedfailclosed;sameoriginalsource;unapproveddestinationnotsent|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|controlledHTTP;productionBillingclient|
|Input|fivefieldinvoice;internalpolicy;source recovery;failurestatuses/timeouts/malformed/allowlist|
|Procedure|ExecuteproductionHTTPadapterandinspectpaths/body/purposes|
|Expected|No publicChargeRules;sanitizedfailclosed;sameoriginalsource;unapproveddestinationnotsent|
|Actual|3/3 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-CompanyProfileTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-CompanyProfileTests|
|Requirement /Feature|Global profile children/visibility/owner IDOR — explicit Phase5 plus retained regression|
|Component|CompanyProfileTests;Integration/System|
|Method /Automated Mapping|EveryNestedResource_ChecksAuthorizedCompany_AndCannotUseForeignChildIds; OwnerProfile_Resources_ChildIdor_Archive_Defaults_AndLegalFields; PublicProjection_RequiresActivePublicPolicy_AndNeverLeaksRestrictedChildren|
|Objective|Correctcompanyauthority;PUBLIConlydata;private/restrictedchildrennotleaked|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;BOowner/foreignowners;publiccaller|
|Input|ownerresources/defaultvisibility/archive/legalfields/foreignchildren/publicrestricteddata|
|Procedure|ExecuteretainedprofileCRUD/publicprojection/privacy cases|
|Expected|Correctcompanyauthority;PUBLIConlydata;private/restrictedchildrennotleaked|
|Actual|3/3 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-HealthTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-HealthTests|
|Requirement /Feature|Health is independent liveness — explicit Phase5 plus retained regression|
|Component|HealthTests;Integration/System|
|Method /Automated Mapping|Health_ReturnsOk_WithoutDatabaseConnection|
|Objective|200Healthy;notSMTP/Billing/IAMreachabilityproof|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|API TestServer|
|Input|GEThealthwithdefaultinfrastructure|
|Procedure|Callhealthwithoutdatabase/provideravailability|
|Expected|200Healthy;notSMTP/Billing/IAMreachabilityproof|
|Actual|1/1 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-InvitationMigrationTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-InvitationMigrationTests|
|Requirement /Feature|Existing migration2 non-destructive invitation link — explicit Phase5 plus retained regression|
|Component|InvitationMigrationTests;Integration/System|
|Method /Automated Mapping|Migration2_UpgradesExistingData_RollsBackAndReapplies_AndEnforcesLinkAndPrimaryConstraints|
|Objective|Olddatapreserved;safeoptionalApplicationInvitationlink;oneprimaryconstraint|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;initialmigrationwitholdrows|
|Input|existinginvitation/applicationrows thenmigration2|
|Procedure|Applyexistingmigration2;querylink/unique/partialindex;rollback/reapply|
|Expected|Olddatapreserved;safeoptionalApplicationInvitationlink;oneprimaryconstraint|
|Actual|1/1 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-InvitationWorkflowTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-InvitationWorkflowTests|
|Requirement /Feature|Invitation traceability and linked application — explicit Phase5 plus retained regression|
|Component|InvitationWorkflowTests;Integration/System|
|Method /Automated Mapping|Acceptance_CreatesExactLinkedDraft_AtAcceptanceSnapshots_AndReusesPhase3Workflow; AcceptanceFailureAfterSqlSave_RollsBackInvitationApplicationAndSnapshotsTogether; CompetingAccepts_AndAcceptVersusCancel_CommitOneTerminalDecision; CreationAndAcceptance_ValidateCompanyTierAndExpiry_WithoutDefaultOrDuplicatePolicy; DeclineCancelAndEffectiveExpiry_PreserveTerminalStates_AndExpiryCommitsDespite409; InvitationAuthorization_IsScoped_RejectsMassAssignment_AndIamFailureDoesNotMutate|
|Objective|Oneapplicationlink;provenancepreserved;noMembership/IAM/Billingonaccept;tenantisolation|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;AAownTenant/BOtargetCompany|
|Input|invitationcreate/accept/decline/cancel/expiry/foreigntier/competingcommands|
|Procedure|RuninvitationAPIthroughlinkedDRAFT/submission|
|Expected|Oneapplicationlink;provenancepreserved;noMembership/IAM/Billingonaccept;tenantisolation|
|Actual|6/6 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-MembershipApprovalTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-MembershipApprovalTests|
|Requirement /Feature|Free/paid/invoice recovery/PAID/atomicity — explicit Phase5 plus retained regression|
|Component|MembershipApprovalTests;Integration/System|
|Method /Automated Mapping|AfterSqlFailure_RollsBackApprovalAndPaidInboxHistoryOutboxAtomically; ApprovalAndRetry_AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced; ApprovalRevalidatesRequiredSnapshotEvidence_CompanyAndApprovedTier; ConcurrentApprovals_CommitOneMembershipAndOneDecisionOnly; FailedPaidCorrelation_CanRecoverAfterInvoiceReferenceExists_AndStaleWritesCannotOverwriteActivation; FreeApproval_IsAtomicActive_AndDuplicatesOrExistingRelationshipCannotCreateSecondMembership; InvitationLinkedApplicationApproval_PreservesTraceabilityAndUsesApplicationFeeIdentity; InvoiceTimeout_IsDurablePending_RecoveryReadsSameSource_And200RetryReusesOriginalDue; LostCreateResponse_ReconcilesLookupWithoutSecondSend_ConflictsAnd422NeverConvertToFree; PaidApproval_RequiresExplicitFutureUtcDue_UsesApplicationObligation_AndNeverActivatesOnInvoiceCreation; PaidEvent_IsAtomicInboxActivation_IdempotentUnderConcurrentSameAndDistinctEventIds; RuleOutageOrMultipleRules_AbortApprovalAndCannotGrantFreeMembership; WrongCorrelationsUnsupportedContractsAndNonPaidEvents_NeverActivateOrCancel|
|Objective|FreeACTIVE;paidpending;failuresnotfree;exactinvoicev1;onlyPAIDactivation;atomic/idempotent|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;controlledBillingHTTP;AA/BO;verifiedeventport|
|Input|0/1/409policy;timeouts/201/200/409/422;matching/duplicate/nonPAID;concurrentapproval/events|
|Procedure|Runapprovalandoriginalsourceretry;invokeverifiedeventhandler;injectaftersavefailure|
|Expected|FreeACTIVE;paidpending;failuresnotfree;exactinvoicev1;onlyPAIDactivation;atomic/idempotent|
|Actual|13/13 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-MembershipManagementTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-MembershipManagementTests|
|Requirement /Feature|Phase5 lifecycle/requests/contacts/tags/units/offers/auth/concurrency — explicit Phase5 plus retained regression|
|Component|MembershipManagementTests;Integration/System|
|Method /Automated Mapping|ChangeRequests_TenantOwnerRoleAndStateIsolation_RejectCancelAndDuplicateProtection; ConcurrentInstances_OneLifecycleWinner_OnePrimaryWinner_AndOnePendingRequest; Contacts_AtomicPrimarySwitch_ParentVersion_TenantOwnerReadAndGlobalDataPreserved; Lifecycle_ExplicitVersionedActions_ExpiryTerm_ReactivationLeaveAndImmutableHistory; NewAdminResources_ConsistentRoleIsolationAndForeignTenantRows; Offers_OnlyOwnActiveMember_PublishingPeriodAndEffectiveVisibility_NoHistoricalDelete; Tags_ConcurrencyStateTenantAssignmentIdempotencyAndMembershipFilter; TierChanges_FreeAdministrativeUpgradeDowngrade_PaidOrAmbiguousPolicyStaysPending; UnitAndOfferRemainingLifecycle_UpdatesSchedulingExpiryAndReadPagination; Units_FlexibleHierarchy_TenantIsolation_ActiveJoinLeaveRejoinHistoryAndStateGuards|
|Objective|Historypreserved;financialdependencypending409;globalcontactsunchanged;scopedtags/units;ACTIVEoffers/participation;oneconcurrencywinner|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;AAownTenant/BOownCompany;twoAPIinstances|
|Input|allnewworkflowfamilies;foreignreferences;staleversions;active/nonactivestatuses;primary races|
|Procedure|Suspend/expire/reactivate/leave;reviewtierrequests;contactprimary;tagsassign;unitcycle/join/leave;offerpublish/expiry;parallelcommands|
|Expected|Historypreserved;financialdependencypending409;globalcontactsunchanged;scopedtags/units;ACTIVEoffers/participation;oneconcurrencywinner|
|Actual|10/10 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-MembershipWorkflowTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-MembershipWorkflowTests|
|Requirement /Feature|Catalog/application/evidence/review snapshots — explicit Phase5 plus retained regression|
|Component|MembershipWorkflowTests;Integration/System|
|Method /Automated Mapping|Authorization_Idor_MassAssignment_AndIamDependencyRemainFailClosed; Catalog_IsTenantScoped_Unique_Descriptive_AndDiscoveryUsesOnlyActiveDefinitions; CompetingReviewCommands_CommitExactlyOneRound_AndMapConflict; Completeness_EnforcesSnapshotInformationAndLinkedDocuments_AndSubmittedEvidenceIsImmutable; DraftSnapshots_AreImmutable_AndNewDefinitionsAffectOnlyFutureApplications; MoreInfo_MultipleRounds_RequireResponsesAndCompleteness_ThenRejectWithoutMembershipOrCompanyChanges; NonActiveCompanies_AndTargetValidationPortErrors_BlockNewAndSubmittedApplications; Transactions_RollBackDraftSnapshotsMoreInfoAndResubmit_AfterSqlWasWritten|
|Objective|Snapshotsimmutable;requiredcompleteness;scope/version/stateenforced|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;AAownTenant/BOownCompany|
|Input|tiers/benefits/requirements;draft/submit/multiround/rejection/foreignchild/stale|
|Procedure|ExecuteretainedcatalogandapplicationHTTPworkflows|
|Expected|Snapshotsimmutable;requiredcompleteness;scope/version/stateenforced|
|Actual|8/8 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-PersistenceTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-PersistenceTests|
|Requirement /Feature|Frozen32table278columnPostgreSQLschema — explicit Phase5 plus retained regression|
|Component|PersistenceTests;Integration/System|
|Method /Automated Mapping|Application_RequirementSnapshotOptionalDocumentAndForeignKeySafety; Company_ModelA_SizeUniqueAndStaleWritesAreEnforced; Membership_MultipleTenants_UniquenessAndHistoryProtection; Migration_CreatesReconciledSchemaAndRollsBackWithoutModelDrift; Registration_MetadataHistoryEnumChecksAndIntegrationPayloadRoundTrip; TenantCatalogs_TagsRequirementsCompositeKeysAndVersionAdvance|
|Objective|32/278/2;RESTRICT;externalUUIDonly;validity/uniqueness/concurrency barriers|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG18.4;two existing migrations|
|Input|allentities/internalFK/CHECK/version/unique constraints|
|Procedure|Migrate;querycatalog;writeconstraintviolations;rollback/reapply|
|Expected|32/278/2;RESTRICT;externalUUIDonly;validity/uniqueness/concurrency barriers|
|Actual|6/6 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-RegistrationWorkflowTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-RegistrationWorkflowTests|
|Requirement /Feature|Registration approval/rejection/concurrency/rollback — explicit Phase5 plus retained regression|
|Component|RegistrationWorkflowTests;Integration/System|
|Method /Automated Mapping|ApprovalFailureAfterSqlSave_RollsBackCompanyRegistrationHistoryAndOutbox; CompetingApprovals_OnlyOneCommits_AndDuplicateEventCannotEscapeConcurrency; MoreInfoCycle_Approval_IsAtomic_OutboxIsMinimal_AndNoMembershipIsCreated; Rejection_RequiresReason_PreservesPendingCompany_AndEvidence|
|Objective|GlobalCompanyactivation/history/outboxatomic;onewinner;failurefullrollback|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG;controlledIAM;SAreview|
|Input|registration/eligibility/evidence/reasons;competingreviews;aftersavefailure|
|Procedure|ExecuteModelAregistrationHTTPandtransactionfailures|
|Expected|GlobalCompanyactivation/history/outboxatomic;onewinner;failurefullrollback|
|Actual|4/4 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-TrustedBillingApprovalTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-TrustedBillingApprovalTests|
|Requirement /Feature|Company initial approval using production JWT HTTP client — explicit Phase5 plus retained regression|
|Component|TrustedBillingApprovalTests;Integration/System|
|Method /Automated Mapping|CompanyApproval_UsesProductionJwtAcrossHttp_FreeAndPaidPathsAndStableRecoverySource|
|Objective|FreeACTIVE/nullinvoice;paidPENDING_FEE/applicationobligation/invoiceref/noactivation|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|realPG+controlledBillingcompatibleTestServer;ephemeralRSA|
|Input|freepolicy0 andpaidpolicy1|
|Procedure|Create/submithonestapplication;AAapprovewithfutureUTCdue|
|Expected|FreeACTIVE/nullinvoice;paidPENDING_FEE/applicationobligation/invoiceref/noactivation|
|Actual|1/1 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-I-TrustedBillingTests

| Field | Value |
|---|---|
|Test Case ID|CM-I-TrustedBillingTests|
|Requirement /Feature|Production service JWT and exact HTTP Billing trust compatibility — explicit Phase5 plus retained regression|
|Component|TrustedBillingTests;Integration/System|
|Method /Automated Mapping|ProductionClientAndSigner_AcceptedByBillingCompatibleHost_PolicyCreateRetryConflictRecoveryAnd422; TrustedHost_RejectsWrongSignatureKidIssuerAudienceLifetimeScopeServiceAndIdentityHeaders|
|Objective|Verifiedserviceonly;exactscopes;failclosederrors;v1sourceidentity;no real provider/DB|
|Classification|Normal/Abnormal/Boundary/Security grouped sub-scenarios|
|Preconditions /DB prerequisite|controlledTestServer;ephemeralRSA;actualCompanysigner/client|
|Input|policy0/1/>1;invoice201/200/409/422/recovery;wrongsignature/kid/issuer/aud/TTL/scope/service/header|
|Procedure|Callproductionclient;validateRS256;runnegativeauthorityinputs|
|Expected|Verifiedserviceonly;exactscopes;failclosederrors;v1sourceidentity;no real provider/DB|
|Actual|2/2 mapped runner tests Passed;0failed/0skipped|
|Status /Round1|PASS — actual fresh automation|
|Round2 /Round3|N/A /N/A;not additional test runs|
|Created By /Executed By|<TBD> /<TBD>|
|Executed Date|2026-10-04;exact timestamps in TRX|
|Defect ID|None unresolved in scoped automation;human tracking ID<TBD>|
|Evidence|.artifacts/company-membership/phase5/authoritative/*.trx;authoritative-tests.log;test-inventory.json|
|Role/service identity|AA ownTENANT;BO ownCOMPANY;SA only retained registration review;negativeanonymous/foreign/CUSTOM/UNIT;Company serviceRS256 where applicable|
|Endpoint|Actual scoped routes in Swagger guide and methods above;trusted billing internal policy/create/by-source;event/persistence tests use internal ports,not public fake endpoints|
|Notes /Limitation|Controlled IAM/Billing;disposable realPostgreSQL;not real provider/livebroker/UAT. No model change or credentials persisted.|

### CM-S-Runtime /CM-S-EF /CM-S-Docker — formal deployment regression

| Field | CM-S-Runtime | CM-S-EF | CM-S-Docker |
|---|---|---|---|
|Feature/Requirement|HTTPS5102/health/DevelopmentSwagger/Productionpolicy|Frozen32/278/2 and no drift|OriginalDockerfile/nonroot/HTTP8080|
|Objective|Verify actual listening API/defaultTLS/policy|Verify physical model/migrations/externalUUID|Verify build+runtime user/liveness|
|Preconditions|OwnedAPI/process;trusted devcert;ownedDB|OwnedPostgreSQL18.4;cm_phase5_verifier|Docker;originalsourceDockerfile|
|Role/service identity|Publichealth/Swagger;productionauthunchanged|ScopedownedverificationDBidentity|app/UID1654|
|Endpoint|HTTPS/health,/swagger/index.html,/swagger/v1/swagger.json|NoAPI;EF+SQLcatalog|HTTP/health|
|DB/integration prerequisite|Existing2migrationsapplied|Existing2migrations;no sharedDBwrite|ExternalDB/IAM/Billingunavailable|
|Procedure|StartDevelopment;GEThealth/UI/JSON;restartProduction;GETSwagger|EFpendingcheck;apply2existing;SQLcountFK/columns/migrations|Freshdockerbuild;runownedcontainer;GEThealth;id;runtimeversion;cleanup|
|Expected|200/200/200;Production404|32/278/2;39internalRESTRICTFK/35CHECK;0external;no drift|buildPASS;health200;app1654/8080|
|Actual|200/200/200;110paths/145operations;Production404|32/278/2;39/35/0;EFnochanges|PASS;health200;app1654/8080;8.0.31|
|Status/Round1|PASS|PASS|PASS|
|Round2/Round3|N/A/N/A|N/A/N/A|N/A/N/A|
|Automated Mapping|verify-runtime.ps1|EFcommand/verify-runtime.ps1 SQL|RecordedCLIbuild/smoke command|
|Evidence|runtime.json/swagger.json/production-swagger.log|ef-final.log/database.json/ef-apply.log|docker-floating.log/docker.json|
|Limitation|NotliveIAM/Billing/UAT|Disposableverification,notsharedproductionDB|Notproductiondeployment/networkE2E|
|CreatedBy/ExecutedBy|<TBD>/<TBD>|<TBD>/<TBD>|<TBD>/<TBD>|
|ExecutedDate|2026-10-04|2026-10-04|2026-10-04|
|DefectID|Noneunresolved;humanID<TBD>|Noneunresolved;humanID<TBD>|Noneunresolved;humanID<TBD>|

## 10. HISTORY Phase5 statistics and traceability

Automated discovered78/pass78/fail0/skip0:100% automated pass; no UAT pass rate asserted. Unit17/17; Integration61/61;API49subset,other12. Formal grouped cases:8 Unit +13 non-Unit +3 runtime=24;all Round1PASS,Round2/3N/A. Grouped counts do not replace actual runner discovery. Defect-density/LOC/KLOC/UAT approvals<TBD>. Classification groups mixed, not invented per-scalar counts.

| Feature | Formal cases | Automated mapping | Actual/evidence |
|---|---|---|---|
|RS256/issuer/aud/kid/TTL/cache/rotation/keyfailclosed|CM-U-BillingJwtTests;CM-I-TrustedBillingTests|BillingJwtTests.*;TrustedBillingTests.*|PASS/TRX|
|Policy scope/0/1/>1/401403503/timeout|CM-U-FeePolicyTests;CM-I-BillingContractTests;CM-I-TrustedBillingTests;CM-I-MembershipApprovalTests|FeePolicyTests.*;BillingContractTests.*;TrustedBillingTests.*;Approval policy/failure methods|PASS/TRX|
|Invoice201200409422/original source recovery|CM-I-BillingContractTests;CM-I-MembershipApprovalTests;CM-I-TrustedBillingTests|ExactWire/StatusFailures/InvoiceTimeout/LostCreateResponse/Trustedclient methods|PASS/TRX|
|Free/paid initialapproval|CM-I-MembershipApprovalTests;CM-I-TrustedBillingApprovalTests|FreeApproval/PaidApproval/CompanyApproval methods|PASS/TRX|
|PAID/duplicate/nonPAID/Inbox atomicity|CM-I-MembershipApprovalTests;CM-U-MembershipBillingRulesTests|Paid-event/idempotency/concurrent/rollback methods|PASS/TRX;live broker deferred|
|Lifecycle/reactivate/leave/history|CM-U-Phase5RulesTests;CM-I-MembershipManagementTests|LifecycleMatrix;Lifecycle_ExplicitVersionedActions*;ChangeRequests*|PASS/TRX|
|Change requests/tier financialboundary|CM-I-MembershipManagementTests;CM-U-Phase5RulesTests|TierChanges*;ChangeRequests*;RequestContracts*|PASS/TRX;financialrecalc deferred|
|Contacts/oneprimary/globalpreservation|CM-I-MembershipManagementTests;CM-U-Phase5RulesTests|Contacts*;ConcurrentInstances*;RequestContracts*|PASS/TRX|
|Tags/assignment/filter/tenant/version|CM-I-MembershipManagementTests;CM-U-Phase5RulesTests|Tags*;NewAdminResources*;RequestContracts*|PASS/TRX|
|Unit types/hierarchy/participation/history|CM-I-MembershipManagementTests;CM-U-Phase5RulesTests|Units*;UnitAndOfferRemainingLifecycle*;Hierarchy*|PASS/TRX|
|MemberOffer ACTIVE/period/effectivevisibility|CM-I-MembershipManagementTests;CM-U-Phase5RulesTests|Offers*;UnitAndOfferRemainingLifecycle*;OfferVisibility*|PASS/TRX|
|Authorization/tenant isolation/stale/concurrency|CM-I-AuthorizationTests;CM-I-MembershipManagementTests;CM-I-MembershipApprovalTests|NewAdminResources*;ConcurrentInstances*;authorization/approval race methods|PASS/TRX|
|Registration/profile/privacy/invitation/snapshot|CM-I-RegistrationWorkflowTests;CM-I-CompanyProfileTests;CM-I-InvitationWorkflowTests;CM-I-MembershipWorkflowTests|Retainedclassmethods§7|PASS/TRX|
|PostgreSQL/EF/migrations|CM-I-PersistenceTests;CM-I-InvitationMigrationTests;CM-S-EF|PersistenceTests.*;InvitationMigrationTests.*;EF/SQLscript|PASS/TRX/database.json/ef-final.log|
|HTTPS/Swagger/health|CM-I-AuthorizationTests;CM-I-HealthTests;CM-S-Runtime|Swagger*;Health*;verify-runtime.ps1|PASS/runtime.json/Production404|
|Docker/security/preservation|CM-S-Docker;CM-I-BillingContractTests;CM-I-TrustedBillingTests|CLI/negativeauthority/destinationtests/hashmanifest|PASS/docker.json/security-scan/preservation.json|

## 11. Security classification, defects and limitations

Production source/config/canonicaldocs scanned for privatePEM/PFX/hardcodedBearer/serviceAPIkey/TLSbypass/trustedidentityheaders/BillingDB/crossDBFK/MoMoengine/VNPAY/manual/bank/cash/BusinessStaff/CompanyRBAC. Production matches for BEGINPRIVATEKEY are literal format validation, not key material; test keys are generated ephemeralRSA, never exported to evidence/source. Identity headers only negative tests/docs. Billing DB/financial/provider terms only forbidden boundary docs. No positive hardcoding/bypass/crossDB/payment-engine match. Existing disposable-fixture password is test-owned, not real deployment secret. No new logs carrying tokens/key/correlations wholesale.

Automatic review initially rejected arbitrary HTTPS signed-token egress; safer explicit AllowedAuthority gate implemented, no blocked action remains. Sandbox Docker named-pipe restriction resolved with narrowly authorized disposable verification;Git dubious ownership handled per-command safe.directory, no persistent global change. Stale Phase4B assertions updated;final0failed. No unresolved implementation defect observed; external dependency limits remain:

- **DEFERRED** Billing Outbox publisher/liveauthenticated Billing→Company broker transport;handler/Inbox ready but no deliveryclaim. No DBpolling workaround.
- **NOT VERIFIED** deployed IAM/Billing/realMoMoSandbox E2E;ephemeral compatible HTTP success is not provider/payment proof. External signing/trust/HTTPS deployment values must be supplied.
- **FINANCIAL RECALCULATION CONTRACT DEFERRED**: dependenttierchangesremainPENDING;membership renewal obligations/proration/credit/refund→membershippolicy undefined. No automaticrefund/cancel/paymentpolling.
- **DEFERRED** Event Fee/Platform Subscription,TargetTenant live validation,member-aware/connected directory,binaryupload/legalre-verification/IAMroleconsumer;retainedscopefoundation only.
- Unknown administrative names/UAT/signoff/reportdate/LOC/KLOC remain<TBD>. No real credential/token or UAT invented.

Recommend **Billing Phase6**: durable Outbox publisher, authenticated broker origin contract and Company consumer wiring, delivery/idempotency observability and controlled broker tests;optional realMoMoSandbox E2E only with externally managed secrets. Do not conflate this with Company financial engine.

## 12. Exact Phase 5 file delta

Relative paths below use services/company-membership-service/. Changed relative to fresh pre-write manifest, not total Git pending history. Only five canonical Markdown files updated; no extra phase report or Report5Office template edited.
| Change | Exact path |
|---|---|
|Updated|docs/COMPANY-MEMBERSHIP-FE-INTEGRATION.md|
|Updated|docs/COMPANY-MEMBERSHIP-RUNBOOK.md|
|Updated|docs/COMPANY-MEMBERSHIP-SWAGGER-TEST-GUIDE.md|
|Updated|docs/testing/COMPANY-MEMBERSHIP-TEST-REPORT-SOURCE.md|
|Updated|README.md|
|Updated|src/BizConnect.CompanyMembership.API/Controllers/MembershipsController.cs|
|Updated|src/BizConnect.CompanyMembership.Application/Business/Contracts.cs|
|Updated|src/BizConnect.CompanyMembership.Application/Business/MembershipBillingContracts.cs|
|Updated|src/BizConnect.CompanyMembership.Application/DependencyInjection.cs|
|Updated|src/BizConnect.CompanyMembership.Infrastructure/BizConnect.CompanyMembership.Infrastructure.csproj|
|Updated|src/BizConnect.CompanyMembership.Infrastructure/Business/BillingMembershipFeeClient.cs|
|Updated|src/BizConnect.CompanyMembership.Infrastructure/Business/CompanyStore.cs|
|Updated|src/BizConnect.CompanyMembership.Infrastructure/DependencyInjection.cs|
|Updated|tests/BizConnect.CompanyMembership.IntegrationTests/AuthorizationTests.cs|
|Updated|tests/BizConnect.CompanyMembership.IntegrationTests/BillingContractTests.cs|
|Updated|tests/BizConnect.CompanyMembership.IntegrationTests/ControlledBilling.cs|
|Updated|tests/BizConnect.CompanyMembership.IntegrationTests/MembershipApprovalTests.cs|
|Updated|tests/BizConnect.CompanyMembership.UnitTests/BizConnect.CompanyMembership.UnitTests.csproj|
|New|src/BizConnect.CompanyMembership.API/Controllers/MembershipManagementControllers.cs|
|New|src/BizConnect.CompanyMembership.API/Controllers/OrganizationControllers.cs|
|New|src/BizConnect.CompanyMembership.Application/Business/MemberOfferService.cs|
|New|src/BizConnect.CompanyMembership.Application/Business/MembershipLifecycleService.cs|
|New|src/BizConnect.CompanyMembership.Application/Business/MembershipManagementContracts.cs|
|New|src/BizConnect.CompanyMembership.Application/Business/MembershipMetadataService.cs|
|New|src/BizConnect.CompanyMembership.Application/Business/OrganizationUnitService.cs|
|New|src/BizConnect.CompanyMembership.Infrastructure/Business/JwtBillingCallCredentials.cs|
|New|tests/BizConnect.CompanyMembership.IntegrationTests/MembershipManagementTests.cs|
|New|tests/BizConnect.CompanyMembership.IntegrationTests/TrustedBillingTests.cs|
|New|tests/BizConnect.CompanyMembership.UnitTests/BillingJwtTests.cs|
|New|tests/BizConnect.CompanyMembership.UnitTests/FeePolicyTests.cs|
|New|tests/BizConnect.CompanyMembership.UnitTests/Phase5RulesTests.cs|

## 13. Canonical documentation and release gate

Updated README.md,docs/COMPANY-MEMBERSHIP-SWAGGER-TEST-GUIDE.md,docs/COMPANY-MEMBERSHIP-RUNBOOK.md,docs/COMPANY-MEMBERSHIP-FE-INTEGRATION.md,docs/testing/COMPANY-MEMBERSHIP-TEST-REPORT-SOURCE.md. This source includes current result/history/all78inventory/formalUnit+nonUnit/statistics/traceability/environment/evidence/security/defects/limitations for all three Report5 templates. FE/Swagger explain parent/tagversion,eligibility,errors;externaltrustsetup never includes private key values.

Company Phase5 scoped implementation COMPLETE:78/78,build0/0,32/278/2,EFno drift,HTTPS/Swagger/DockerPASS,Billing378hashespreserved,staged0. External broker/MoMo/financial extension dependencies explicitly deferred;not falsely marked complete. No stage/commit/push.
