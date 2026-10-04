# Company & Membership — FINAL Report 5 technical and test source

This is the single authoritative Company & Membership source for Report5_Test Documentation.docx, Report5_Unit Test.xls and Report5_Test Report.xlsx. It records the implemented service scope and fresh Phase 8 verification. No Office artifact was generated. Automated evidence is technical verification, not human UAT or platform production certification.

## 1. Project and document metadata

| Field | Value |
|---|---|
| Project Name | BizConnect |
| Project Code | `<TBD>` (official project code not supplied) |
| Group Name | `<TBD>` |
| Service Name | Company & Membership Service |
| Service identifier | company-membership-service |
| Document title | Company & Membership — Final Report 5 technical and test source |
| Document code / official version | `<TBD>` / `<TBD>` |
| Technical revision | Phase 8 final consolidated source |
| Creator / Reviewer / Approver | `<TBD>` / `<TBD>` / `<TBD>` |
| Issue Date / Official Tester / Official Test Date | `<TBD>` / `<TBD>` / `<TBD>` |
| Technical Verification Date | 2026-10-04 (Asia/Saigon); exact runner timestamps in §6 |
| Repository/worktree | E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE |
| Branch | feature/implementation_CompanyMembershipService |
| Initial HEAD | 3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788 |
| Published Phase 1–7 checkpoint | 3b8d48775f6cdf2fad23c61631799545f79111df |
| Final HEAD / Git commit SHA | The immutable commit containing this finalized file on `feature/implementation_CompanyMembershipService`. Literal SHA: `<TBD>` within this pre-commit source; exact post-commit SHA is supplied by the final execution report and verified publication record. A commit cannot embed its own SHA without changing that SHA. For a Report 5 generated from this Markdown alone, preserve `<TBD>`; never substitute the checkpoint SHA. |
| Runtime/environment | Windows 10.0.26200 win-x64; SDK10.0.401/MSBuild18.9.11; net8.0/ASP.NET8.0.31; Docker Linux containers; PostgreSQL18.4/RabbitMQ4.3.4 |
| Human UAT/sign-off/report approval | `<TBD>`; Acceptance NOT PERFORMED |

### Record of Changes (official)

| Date | A/M/D | In charge | Change Description |
|---|---|---|---|
| `<TBD>` | M | `<TBD>` | Official issue/review of consolidated Company & Membership test documentation; human approval not supplied |

Technical history, not official project milestones: Phases 1–4B established schema and registration/application/invitation/approval; Phase 5 added trusted Billing client and Membership management; Phase 6 compacted tests and added live broker delivery; Phase 7 hardened JWT/input/AMQPS; Phase 8 re-audited implemented scope, reran compact regression and finalized this source.

## 2. Scope, constraints and acceptance boundary

Six independent net8.0 projects: Domain, Application, Infrastructure, API, UnitTests, IntegrationTests. Application owns use cases and narrow persistence/identity/Billing ports; Infrastructure implements PostgreSQL/HTTP/RS256/RabbitMQ; API exposes explicit commands and safe ProblemDetails. No cross-service ProjectReference or foreign database access in production.

In scope: global Company registration/verification/profile privacy and nested master metadata; Tenant MembershipTier/benefits/requirements; MembershipInvitation traceability; MembershipApplication snapshots/required evidence/multiple information rounds; authoritative free/paid approval and stable invoice recovery; Billing PAID consumer/Inbox; Membership lifecycle/change requests; contacts/tags/assignments; organization unit types/hierarchy/participation/history; informational MemberOffer; concurrency; durable logical Outbox; TLS/authorization/controlled broker/runtime behavior.

Out of scope: Business Staff, Company custom roles/RBAC/staff invitations; B2B checkout/contract execution/fulfillment/commercial payments; manual/cash/bank-transfer/VNPAY/provider selection; financial entities or MoMo client inside Company. Binary file storage is not implemented: endpoints accept metadata/checksum/object key. Company directory/context discovery remains FOUNDATION/PARTIAL. Industry CRUD, legal re-verification and broad Company status administration are not invented.

Assumptions: controlled tests use ephemeral signers and current IAM response contract, not deployed IAM sessions. Billing images and compiled migrate/seed probe are read-only prerequisites; tests use owned disposable databases/containers and never modify shared databases. External operational secrets/public trust are supplied by deployment. Technical readiness applies only to current implemented scope.

Deferred: Tenant status integration (NOT_VERIFIED adapter); production IAM destination/public trust and deployment; production AMQPS deployment; real MoMo transactions; Company Outbox publisher/IAM role-provisioning consumer; renewal fee contract; proration/recalculation; refund→Membership policy; Event Fee/Platform Subscription. These are explicit dependency/product limits, not silently completed features.

## 3. Product behavior and authoritative contracts

### Registration and Company profile

Verified-email Applicant creates Company PENDING_VERIFICATION + own DRAFT registration atomically. DRAFT/NEED_MORE_INFO editing requires registration and Company versions. Allowed registration transitions: DRAFT→SUBMITTED; SUBMITTED→UNDER_REVIEW; UNDER_REVIEW→NEED_MORE_INFO/APPROVED/REJECTED; NEED_MORE_INFO→SUBMITTED. More-info/reject require reason; original submittedAt survives resubmission. SYSTEM SUPER_ADMIN@PLATFORM reviews registration; approval transaction sets Company ACTIVE/verifiedAt and creates history plus one BusinessRegistrationApproved Outbox. It creates no Membership and grants no IAM role. Rejection preserves historical application/Company evidence.

SYSTEM BUSINESS_OWNER@exact COMPANY manages only its ACTIVE Company profile, contacts/representatives/industries/products-services/capabilities/markets/visibility policy. TaxId/LegalName/status/verifiedAt/system fields are absent from owner DTOs. Representatives are descriptive metadata, never staff/role provisioning. Child IDs are constrained to the authorized parent. Company version covers child writes. Public projection requires ACTIVE Company and explicit PROFILE PUBLIC; default visibility PRIVATE; only PUBLIC contacts and PUBLIC+ACTIVE products/capabilities are projected. Legal identity/private representatives/restricted children are excluded. ASSOCIATION_MEMBERS/CONNECTED_ONLY exist as persisted values but do not imply an implemented member/connection discovery flow.

### Catalog, invitation, application

SYSTEM ASSOCIATION_ADMIN@exact TENANT governs its catalogs and Membership review. Tier/benefits are descriptive, not IAM permissions. ACTIVE same Tenant tiers/requirements only are selectable; requirement definitions are snapshotted once at DRAFT creation and later definition changes affect future applications only. Required INFORMATION needs meaningful response; required DOCUMENT needs metadata linked to the exact snapshot. Submitted evidence is immutable except authorized NEED_MORE_INFO workflow. Information requests OPEN→RESPONDED→CLOSED, supporting multiple rounds and optimistic concurrency. Terminal/review/foreign-child and mass assignment attempts are rejected.

AA creates MembershipInvitation for an ACTIVE Company and optional ACTIVE same Tenant tier. BO of that Company accepts/declines; AA cancels. Acceptance locks invitation and uses the same draft-creation/snapshot transaction, setting application.invitation_id under existing unique/FK. It creates no Membership/fee/email/token/IAM role. PENDING→ACCEPTED/DECLINED/CANCELLED/EXPIRED only. Effective expiry normalized before return409 is committed rather than rolled back. Competing accept/cancel/repeat produce one terminal decision. New/submitted application revalidates Company/tier/target Tenant port; unsupported Tenant trust is explicit NOT_VERIFIED, never invented ACTIVE.

### Free / paid approval and financial authority

AA approves only complete eligible SUBMITTED application against ACTIVE Company/same Tenant approved tier. Requested tier, when nonnull, must equal approved tier. Billing alone evaluates current fee policy using server UTC. Exactly0→free ACTIVE Membership/startsAt/activatedAt and atomic history/Outbox; exactly1→APPROVED application + PENDING_FEE Membership with explicit future UTC due. Failure/ambiguity/auth/timeout/422 never becomes free. Company+Tenant Membership unique relationship prevents duplicate creation.

Paid local transaction retains original five-field obligation intent in existing Outbox. Invoice HTTP occurs after commit. Failed provisioning leaves durable APPROVED/PENDING_FEE state; it cannot erase approval or grant activation. Recovery looks up original application source first: found invoice avoids secondPOST; 404 retries same original source/due; conflicting metadata fails. Invoice UUID only is copied into Membership; no Billing financial model/table copy. No caller amount/currency/provider/invoice-state override.

Company→Billing RS256 service JWT: sub=service=company-membership-service; aud=billing-payment-service; external issuer/kid/private signing key; UUID jti/tenant_id; iat=nbf; TTL default120, configurable60..300 seconds. One exact scope per purpose: billing.membership-fee.policy.read, billing.membership-fee.create, billing.membership-fee.read. Process cache≤32 entries/refresh15seconds before expiry; key/kid/issuer/config change or clock rollback invalidates reuse. No AA impersonation or user-token forwarding. Destination HTTPS localhost:5105 by default; alternate deployment requires exact BillingApi:AllowedAuthority match; redirects forbidden; default TLS; timeout10s/buffer262144bytes/cancellation.

| Contract | Request | Result |
|---|---|---|
| GET /api/internal/billing/membership-fee-policy | tenantId, membershipTierId | Exactly feeRequired, chargeRuleId, evaluatedAtUTC; false+null=0, true+nonempty UUID=1 |
| POST /api/internal/billing/membership-fee-invoices | membershipFeeObligationId=applicationId, tenantId, companyId, membershipTierId, dueAtUTC | 201 first/200 equivalent; correlate invoice/source/tenant/COMPANY payer/TENANT payee/due |
| GET /api/internal/billing/membership-fee-invoices/by-source/{applicationId} | tenantId | Read invoice envelope; 404 permits original command resend; found/conflict never overwrite |

Safe error mapping: policy ambiguity409 BILLING_POLICY_AMBIGUOUS; obligation conflict409 BILLING_OBLIGATION_CONFLICT; 422 BILLING_RULE_UNAVAILABLE; 401/403→503 BILLING_AUTHENTICATION_FAILED; timeout503 BILLING_TIMEOUT; malformed503 BILLING_INVALID_RESPONSE; missing signer503 BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED; unavailable503 BILLING_DEPENDENCY_UNAVAILABLE.

### Membership governance and metadata

AA own Tenant performs explicit ACTIVE→SUSPENDED/EXPIRED/CANCELLED actions with version/reason; expiry requires existing elapsed EndsAt. BO own Company submits/cancels one PENDING change request UPGRADE_TIER/DOWNGRADE_TIER/LEAVE_ASSOCIATION/REACTIVATE; AA reviews. Reactivation only SUSPENDED/EXPIRED preserves original term/activation; no automatic renewal. PENDING_FEE/CANCELLED cannot be manually reactivated. Approved leave cancels without deletion/refund.

Administrative tier change is allowed only with billingInvoiceId=null and old/new fee policy0. Financially dependent change returns FINANCIAL_RECALCULATION_CONTRACT_DEFERRED and request remains PENDING with tier/history unchanged. No invented tier ordering/proration/credit/invoice/refund. REFUNDED Billing event does not automatically cancel Membership because policy is undefined.

MembershipContact is separate from CompanyContact; AA writes/BO own reads; primary switch clears previous primary inside one locked transaction/partial unique constraint. Tag name/state/version scoped to Tenant; assignment same Tenant and idempotent. UnitType/Unit dynamic hierarchy rejects self/cycle/missing/foreign/inactive parent/type/ancestors; Tenant-serialized mutation where schema has no version. ACTIVE Membership joins ACTIVE Unit; current composite participation interval is retained while each join/leave/rejoin creates immutable MembershipHistory. Effective participation false if Membership/Unit nonactive. Offers are informational: BO own ACTIVE Membership creates/edits/publishes; effective visible only ACTIVE member+ACTIVE offer and half-open UTC period; archive/expiry preserve history, no checkout.

Parent Membership version covers contacts/assignments/participation/offers/change requests; Tag uses own version; DB advisory/row locks protect cross-instance decisions. Pagination page1..100000, size1..100; bounded strings/UUID/closed enums/versions; unknown JSON fields and integer enum values rejected. Kestrel global metadata body limit is 1MiB; business controllers annotated with RequestSizeLimit enforce the stricter 65,536-byte limit. Stable safe error codes; no exception detail/secret response.

### User authentication / scope / sessions

Actual read-only IAM contract at feature/implementation_IAMService commit2c55962d12a2f4dfd9622aa3c3687e7244e53619:RS256, local issuer https://localhost:5100, audience bizconnect.local, kid iam-development-v1, SPKI public key. No JWKS contract discovered. Access JWT carries sub/sid/sst/jti/iat/nbf/exp/amr/mfa, no role/scope/tenant/company/emailVerified authority. CompanyUserAuthentication:Issuer/:Audience/:KeyId/:PublicKeyPem supplied externally; never use IAM private key.

Local check verifies signed RS256/typeJWT/exact issuer/audience/kid/RSA≥2048/lifetime+30second skew; required nonempty UUID sub/sid/sst/jti and iat=nbf. Invalid/expired token401; missing/invalid trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED. Only then uncached GET https://localhost:5100/api/accounts/me validates live IAM session/account/stamp/revocation (IAM owns device/MFA/session checks); ACTIVE accountId must match signedsub/email verified. GET /api/accounts/me/permissions?scopeType=...&scopeId=... verifies exact context and at most one active SYSTEM role. Missing/invalid dependency evidence fails503, wrong role/scope403; no cached authority fallback. HttpClient no redirect/default TLS/5second timeout/262144byte response bound.

| Actor | Authority |
|---|---|
| Verified Applicant | Own registration; does not fabricate zero-role rule |
| SYSTEM SUPER_ADMIN@PLATFORM | Platform registration review; does not substitute AA Tenant governance |
| SYSTEM ASSOCIATION_ADMIN@TENANT | Own Tenant catalogs/invitations/reviews/Membership governance |
| SYSTEM BUSINESS_OWNER@COMPANY | Own Company profile/application/response/change request/offer |
| CUSTOM / UNIT | Fail closed for Company governance; actual IAM catalog has no approved Company delegated permission contract |
| Anonymous | Public Company projection/system info/health only; protected endpoints401 |

X-Role/X-UserId/X-Account/X-Tenant/X-Company/X-Service/X-Permission cannot grant identity. IDs in routes/DTOs select objects, never authority. Company neither reads iam_db nor locally owns IAM role/session tables.

### Reliable Billing event delivery

Pinned RabbitMQ4.3.4-management digest cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a; RabbitMQ.Client7.2.2. Durable topic exchange bizconnect.events.v1→queue company-membership.billing-events.v1; topic DLX bizconnect.dlx.v1→DLQ company-membership.billing-events.dlq.v1. Routing/type billing.invoice.status_changed.v1, payloadVersion1. Validate native BasicProperties.UserId against external Billing publisher user; MessageId/type/contentTypeapplication/json/contentEncodingutf-8; exact envelope8/payload11 fields; unique JSON names/depth/20KB limit; producer billing-payment-service; aggregate Invoice; valid UUID/UTC/time/material correlations. Broker permissions prevent native UserId impersonation.

Only validated matching PAID with invoice/application/tenant/COMPANY payer/TENANT payee and approved tier activates PENDING_FEE. InboxPK+advisory/row locks; Inbox/Membership/history/CompanyOutbox atomic; one activation; duplicate no new history/outbox/activation timestamp. PostgreSQL timestamps compare within the same microsecond bucket; next bucket rejects. Non-PAID/refund/alreadyactive event never causes manual activation/cancellation.

At-least-once, manual ACK after durable transaction; prefetch1(default) configurable1..32. Poison/unsupported forged envelope reject-without-requeue→DLQ. Pre-intake failed SQL gets one delayed broker redelivery, thenDLQ; never ACK uncommitted intake. Committed FAILED correlation Inbox owns max8 durable retries; persisted receivedAt/retryCount cumulative schedule5,15,35,…1275 seconds; serialized retry slot; restart-safe; safe error code and logical payload only. No distributed exactly-once claim.

Production requires AMQPS/TlsEnabled=true/servername; TLS1.2/1.3/default certificate/name/revocation checks; AcceptablePolicyErrors.None; guest rejected. Plain AMQP allowed only Development/Testing. Controlled TLS uses ephemeral one-day CA+SAN leaf+signed loopback CRL, with exact public CA CurrentUser trust/OS consent then cleanup. Valid CA succeeds; untrusted CA/wrong hostname fail; Production plaintext rejected. No trust-all/certificate policy override.

Runtime broker user has no admin/management tags. Configure/read exact own exchanges+queues; write own queue/DLX only; events-topic read only billing.invoice.status_changed.v1 and write^$; DLX topic exact own queue route. Bootstrap admin separate. Company cannot publish Billing exchange/read unrelatedqueue/bind unrelatedroute; denied403. Company Outbox publisher is not implemented; no speculative publish permissions.

## 4. Test strategy, levels and resources

| Test type actually used | Objective / technique | Level | Completion criterion |
|---|---|---|---|
| Functional / Validation | Closed-state tables, positive/negative/boundary DTO/evidence workflows | Unit + Integration/System | Named valid effects and forbidden effects asserted |
| Authorization / Tenant/Company isolation | Actual JWT verification, controlled live IAM evidence, foreign scope/child and spoofed headers | Unit + Integration/System | Invalid401, forbidden403, missing trust503; no mutation |
| Security | Cryptographic key rotation/expiry, HTTPS allowlist, TLS/ACL and sanitized errors | Unit + Integration/System | No bypass/secret leak; negative trust rejected |
| Persistence / Concurrency | Real PostgreSQL constraints, migration compatibility, post-SQL rollback, row locks, two-host racing writes | Integration/System | Frozen32/278/2; one winner; atomic preserved data |
| Integration / Idempotency / API | Production Company signer/client over controlled HTTP; stable source/retry/Inbox dedup | Unit + Integration/System | Exact contracts and repeat-safe outcomes |
| RabbitMQ/Event / Docker/Runtime | Actual Billing image publisher→real broker→Company image, manual ACK/DLQ/AMQPS/outage/volume | Integration + System | Real secured path and recovery; non-root/default TLS/health |
| Acceptance / human UAT | Not performed | N/A | Official sign-off `<TBD>`, not inferred from automation |

No measured load/performance/penetration certification or numeric code coverage claim. Timeouts/limits are boundary assertions, not a throughput benchmark.

| Level | Evidence | Status |
|---|---|---|
| Unit | Five RiskWorkflowTests with grouped pure/crypto/controlled HTTP assertions | Per §6 |
| Integration | Real PostgreSQL and HTTP/broker adapter/transaction assertions | Per §6; contained in 14 Integration/System discoveries |
| System | ASP.NET application hosts +actual Docker/two-service runtime flows | Per §6; not a third additive test total |
| Acceptance | Human UAT not supplied | NOT PERFORMED /N/A |

### Supporting tools (actual versions)

| Purpose | Tool | Vendor/in-house | Verified version |
|---|---|---|---|
| Compile/run | .NET SDK /MSBuild /ASP.NET+NET runtime | Microsoft | 10.0.401 /18.9.11 /8.0.31; targetnet8.0 |
| Test runner | Microsoft.NET.Test.Sdk /xUnit /VS adapter | Microsoft /xUnit | 17.11.1 /2.9.2 /2.8.2 |
| API host tests | Microsoft.AspNetCore.Mvc.Testing | Microsoft | 8.0.11 |
| ORM/migration | EFCore/EF tool /Npgsql EF | Microsoft /Npgsql | 8.0.11 /8.0.8 |
| JWT | Microsoft.IdentityModel.JsonWebTokens | Microsoft | 8.14.0 |
| Database | PostgreSQL Docker image pgvector/pgvector:pg18 | PostgreSQL/pgvector | Server18.4(Debian18.4-1.pgdg12+1) |
| Broker/client | RabbitMQ /RabbitMQ.Client | RabbitMQ | 4.3.4 /7.2.2 |
| Containers | Docker client/server /Compose | Docker | 29.6.2 /29.6.2 /5.3.1 |
| OpenAPI | Swashbuckle | Swashbuckle project | 6.6.2; OpenAPI3.0.1 |
| HTTP verification | HttpClient; PowerShell Invoke-WebRequest | Microsoft | net8.0 runtime8.0.31; Windows PowerShell5.1.26100.9444 |
| Test resource control | Owned Docker CLI/PowerShell helpers | In-house fixture | Current committed Company workflow version; Testcontainers not used |

### Human resources and milestones

| Worker/Doer | Role | Specific Responsibilities/Comments |
|---|---|---|
| `<TBD>` | Official tester | Formal execution/acceptance; not inferred from Git author |
| `<TBD>` | Reviewer /Approver | Review/sign-off and issue approval |
| Automated runner | Technical verification | Build/TRX/PG/API/crypto/broker/runtime checks; not human acceptance |

| Milestone | Official Start | Official End | Technical evidence |
|---|---|---|---|
| Test planning and source consolidation | `<TBD>` | `<TBD>` | Phase 8 technical work2026-10-04 |
| Functional/security/integration regression | `<TBD>` | `<TBD>` | Fresh Phase 8 TRX in §6 |
| Review/UAT/report issue | `<TBD>` | `<TBD>` | NOT PERFORMED; human sign-off`<TBD>` |

## 5. Runtime, persistence and release prerequisites

Endpoint https://localhost:5102 uses standard trusted Development certificate. Development Swagger UI/JSON enabled; Production Swagger404. /health and /health/live liveness excludes dependencies; /health/ready checks DB and configured/enabled broker consumer plus fresh passive queue RPC. DBdown→live200/ready503; brokerdown enabled→live200/ready503; recovery→ready200. IAM is not a readiness dependency in current design; required protected HTTP actions fail closed instead. Health never reveals credentials.

Docker Company HTTP 8080, USERapp/UID1654; separate PostgreSQL and RabbitMQ; service DNS rabbitmq; named rabbitmq-data; secrets externally injected. Canonical Compose DevelopmentAMQP is opt-in runtime configuration; broker credential variables required to start the explicit broker service, not guest/default production fallbacks. External Compose retains shared PostgreSQL destination and broker dependency. No broker server in Company image.

Persistence frozen:32business tables/278columns/2migrations; 39internal RESTRICT FK/35 CHECK/0external FK. No migration3/table33/business column change. External tenant/account/billing_invoice_id are UUIDreferences, not cross-service FK. Existing migrations:20261003122646_InitialCompanyMembershipSchema and20261003142857_AddMembershipInvitationApplicationLink. Second adds invitation provenance and primary contact partialunique; old migration preserved. Verification role company_membership_user@company_membership_db is non-superuser in owned isolated DB; tests never drop/recreate shared public DB.

Secrets: public IAM trust CompanyUserAuthentication__Issuer/__Audience/__KeyId/__PublicKeyPem; Company private Billing signer BillingServiceAuthentication__Issuer/__KeyId/__PrivateKeyPem/__TokenLifetimeSeconds; Billing destination BillingApi__BaseUrl/__AllowedAuthority; ConnectionStrings__DefaultConnection; RabbitMQ host/port/vhost/runtime/publisher identities/password/TLS/servername externally provisioned. No real credential in this Markdown. Existing Development DB value is a placeholder; generated RSA/CA/broker passwords are test-only transient resources, not deployment secrets.

Controlled E2E prerequisites: Docker, official approved RabbitMQ image, current built Company image tagged bizconnect-company-phase7:20261004 (existing harness naming retained), read-only sibling BillingPhase 7 image bizconnect-billing-phase7:20261004 and built ComposeProbe.dll under sibling .artifacts/billing-payment/phase6-rabbitmq/compose-probe/bin/Debug/net8.0 or external COMPANY_PHASE6_BILLING_PROBE. No Billing source/build/model edit permitted. Generated broker projects remain named company-p7-... by existing helper; fresh TRX/report live under phase8; names do not imply stale evidence.

## 6. CURRENT AUTHORITATIVE RESULT — fresh Phase 8 only



| Level | Discovered | Passed | Failed | Skipped |
|---|---:|---:|---:|---:|
| Unit | 5 | 5 | 0 | 0 |
| Integration/System | 14 | 14 | 0 | 0 |
| GRAND TOTAL | **19** | **19** | **0** | **0** |

API workflow subset 10, broker workflow subset 3, persistence workflow 1 are contained in 14 Integration/System. No double count. Five Unit+fourteen Integration discoveries; zero new Fact/Theory, filter or skip. Each curated formal case maps one final workflow; named helper assertions are not extra discoveries.

| Check | Fresh result |
|---|---|
| Restore/build | PASS; 0 errors/0 warnings |
| PostgreSQL |18.4; company_membership_user@company_membership_db; non-superuser in owned canonical verification |
| Tables/columns/migrations |32/278/2; unchanged two migration names in §5/§11 |
| Constraints |39 RESTRICT internal FKs; 35 CHECK; 0external FK |
| EF model |NONE; no changes since last migration |
| HTTPS/live/ready/UI/JSON |https://localhost:5102; 200/200/200/200; default trusted certificate validation |
| Swagger |110 paths/145 operations; Production 404 |
| Default real user adapter |Anonymous 401; missing public trust 503; controlled JWT/session/scope regression PASS; deployed IAM NOT VERIFIED |
| Controlled AMQPS |Actual Production connection + consumer + PostgreSQL; valid CA PASS; wrong CA/name rejected; Production plaintext rejected; ACL denials403; no TLS bypass |
| Real E2E |Read-only Billing production Outbox/publisher→real broker→Company consumer/Inbox→ACTIVE; one history/outbox; duplicate activatedAt unchanged; manual ACK after commit |
| Resiliency |Poison DLQ; durable correlation retry/restart; broker down live200/ready503; recovery ready200/queued PAID; named volume preserved |
| Docker |Fresh build PASS; canonical Compose smoke; app/UID1654/HTTP 8080; sha256:6c86ca274ad30c40742344ac81abb038376ea8147366fac2be8b322f17bf7115 app; separate broker/PostgreSQL; no private material in published files |
| Source/security/secret |PASS; no actual private PEM/JWT/TLS bypass/header grant/foreign database/cross-service ProjectReference/prohibited financial or staff implementation; test secrets transient |
| Billing/IAM preservation |409/409 Billing Git-visible hashes/status/branch/HEAD unchanged; IAM tree / files outside Company unchanged; frozen model unchanged; final manifest in evidence |
| Phase 8 changes |Five canonical docs finalized; no production/test/model redesign; checkpoint-only 20 files whitespace formatting had identical non-whitespace C# |
| Git publication |Initial LOCAL_ONLY; checkpoint 3b8d48775f6cdf2fad23c61631799545f79111df pushed/upstream verified; final published commit containing this document verified local == remote in publication evidence; no force-push |
| Release decision |READY FOR CURRENT IMPLEMENTED SERVICE SCOPE; external production IAM/AMQPS/real MoMo NOT VERIFIED; human UAT NOT PERFORMED |

Fresh runner evidence (technical dates, not official formal execution date):

- Unit: phase8_net8.0_20261004162325.trx; start 2026-10-04T16:23:23.6787801+07:00; finish 2026-10-04T16:23:25.3145531+07:00; all 5 Passed.
- Integration/System: phase8_net8.0_20261004164649.trx; start 2026-10-04T16:23:23.6685795+07:00; finish 2026-10-04T16:46:49.0872845+07:00; all 14 Passed.


### Phase 8 test CA and resource cleanup

The existing full run completed with normal OS certificate chain, hostname and revocation validation. No test or production TLS code was changed and no bypass/custom callback was added. The generated test CA thumbprint was `F11FB13671C32AD1DF7DD631822253074B4EAAE2`; its temporary store was CurrentUser Root. After fixture cleanup, exact-thumbprint checks found zero entries in CurrentUser Root and LocalMachine Root; the CurrentUser registry trust entry was absent. The owned TLS certificate/key directory, test containers, networks and volumes were absent. The root private key existed only in the exited test process; the temporary server private key was deleted. Shared containers, databases and unrelated certificates were preserved. Evidence: `cleanup-result.json`.

## 7. Concise history — never current/additive

| Historical snapshot | Unit | Integration/System | Total | Meaning |
|---|---:|---:|---:|---|
| Phase 5 before rationalization |17|61|78|78 Passed; historical discoveries/helpers, not current inventory |
| Phase 6 |5|14|19|19 Passed; compact workflow suite+live broker |
| Phase 7 |5|14|19|19 Passed; JWT/input/AMQPS hardening |
| Phase 8 |5|14|19|Current fresh result only§6 |

Historical assertion steps remain inside coherent workflows. Counts are not summed across phases. Intermediate diagnostics/reruns are not formal Round 2/3.

## 8. FINAL automated inventory and critical risk coverage

| Stable automated ID | Project/assembly | Class /method | Level/category | Feature /objective /critical risk | Actual | Formal mapping |
|---|---|---|---|---|---|---|
| AUT-CM-U-01 | BizConnect.CompanyMembership.UnitTests.dll | BizConnect.CompanyMembership.UnitTests.RiskWorkflowTests.MembershipLifecycleAndApplicationEvidence | Unit | Membership/application evidence and lifecycle; Closed application, invitation and Membership state transitions; immutable snapshots; meaningful required evidence. | Passed | CM-U-01 |
| AUT-CM-U-02 | BizConnect.CompanyMembership.UnitTests.dll | BizConnect.CompanyMembership.UnitTests.RiskWorkflowTests.FeePolicyAndFinancialCorrelationFailClosed | Unit | Fee policy and financial correlation; Billing failure must never become free Membership; only matching financial obligation can activate. | Passed | CM-U-02 |
| AUT-CM-U-03 | BizConnect.CompanyMembership.UnitTests.dll | BizConnect.CompanyMembership.UnitTests.RiskWorkflowTests.TrustedBillingSignerScopesRotationAndFailClosed | Unit | Trusted Company service JWT; Company service identity/scopes/tenant/lifetime/key rotation; no impersonation. | Passed | CM-U-03 |
| AUT-CM-U-04 | BizConnect.CompanyMembership.UnitTests.dll | BizConnect.CompanyMembership.UnitTests.RiskWorkflowTests.ActorValidationLegalVisibilityAndDependencyBoundaries | Unit | IAM JWT, actor/input and architecture boundary; Local cryptographic trust before live authority; protected legal/system fields and safe visibility. | Passed | CM-U-04 |
| AUT-CM-U-05 | BizConnect.CompanyMembership.UnitTests.dll | BizConnect.CompanyMembership.UnitTests.RiskWorkflowTests.OrganizationHierarchyAndActiveOfferEligibility | Unit | Hierarchy and effective Member Offer visibility; No self/cycle/foreign parent; only active membership/offer in half-open interval is visible. | Passed | CM-U-05 |
| AUT-CM-I-01 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.PersistenceSchemaConstraintsConcurrencyAndMigrationCompatibility | Integration/System | Frozen persistence baseline; Schema/count/constraints/uniqueness/optimistic concurrency and safe migration compatibility. | Passed | CM-I-01 |
| AUT-CM-I-02 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.RegistrationDecisionAtomicityAndCompanyProfilePrivacy | Integration/System | Registration verification and global Company profile; SA/platform review; Applicant own draft; BO own Company; privacy/child IDOR; transaction rollback. | Passed | CM-I-02 |
| AUT-CM-I-03 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.MembershipApplicationSnapshotsEvidenceReviewAndTenantIsolation | Integration/System | Tier/benefit/requirement and application review; AA Tenant isolation; active catalog and immutable evidence; multi-round requests; no invented Tenant status trust. | Passed | CM-I-03 |
| AUT-CM-I-04 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.InvitationTraceabilityTerminalDecisionsAndRollback | Integration/System | Membership invitation → linked application; Exact provenance and one terminal response; acceptance is not membership/fee creation. | Passed | CM-I-04 |
| AUT-CM-I-05 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.FreeApprovalEligibilityFeePolicyAndConcurrentDecisions | Integration/System | Free Membership approval; Only authoritative zero applicable fee permits ACTIVE; eligibility revalidation/concurrency. | Passed | CM-I-05 |
| AUT-CM-I-06 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.PaidApprovalProvisioningRecoveryAuthorizationAndTraceability | Integration/System | Paid approval and original obligation recovery; Invoice creation is not payment; durable pending state; stable application/due idempotency and trust. | Passed | CM-I-06 |
| AUT-CM-I-07 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.PaidInboxAtomicityCorrelationIdempotencyAndRecovery | Integration/System | PAID Inbox transaction/correlation; Exact paid correlation; duplicate/replay/concurrent events and crash safety. | Passed | CM-I-07 |
| AUT-CM-I-08 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.MembershipLifecycleChangeRequestsAndFinancialTierBoundary | Integration/System | Lifecycle and change requests; AA/BO governance; closed transitions; one pending request; free-only administrative tier changes. | Passed | CM-I-08 |
| AUT-CM-I-09 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.MembershipContactsTagsUnitsOffersAndScopedManagement | Integration/System | Contacts/tags/units/participation/offers; Tenant/Company IDOR, atomic primary, parent versions, hierarchy/history/effective visibility. | Passed | CM-I-09 |
| AUT-CM-I-10 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.HttpAuthorizationDestinationSwaggerAndLiveness | Integration/System | IAM HTTP/JWT/headers/API contract; Invalid token never leaves service; live session/permission fail closed; safe errors/egress/Swagger/health. | Passed | CM-I-10 |
| AUT-CM-I-11 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RiskWorkflowTests.TrustedRs256BillingHttpPolicyInvoiceAndFailureSemantics | Integration/System | Company → Billing secured HTTP contract; Three scopes and service identity; five-field wire contract; policy/invoice/retry errors. | Passed | CM-I-11 |
| AUT-CM-I-12 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RabbitMqWorkflows.BillingOutboxToCompanyPaidActivation_DuplicateAndCommitBarrier | Integration/System | Actual Billing Outbox → broker → Company PAID; Real application binaries, Inbox durability, manual ACK after commit, idempotent replay. | Passed | CM-I-12 |
| AUT-CM-I-13 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RabbitMqWorkflows.NonPaidPoisonProducerDlqAndDurableCorrelationRetry | Integration/System | Producer/type/version/DLQ/retry; No unauthorized/poison activation; bounded durable correlation recovery. | Passed | CM-I-13 |
| AUT-CM-I-14 | BizConnect.CompanyMembership.IntegrationTests.dll | BizConnect.CompanyMembership.IntegrationTests.RabbitMqWorkflows.CanonicalComposeDockerOutageReadinessRecoveryAndVolumePersistence | Integration/System | AMQPS/ACL/Docker/outage/recovery; Native certificate/name/revocation validation; least privilege; runtime/readiness/resiliency. | Passed | CM-I-14 |

Each full class + method is unique; tests include 5 Unit RiskWorkflowTests, 11 Integration RiskWorkflowTests and 3 RabbitMqWorkflows. Coverage is qualitative mapping to explicit requirements, not a measured coverage percentage. Actual helper names are not required to generate reports.

## 9. Curated formal Unit test cases — exactly5

Shared formal-round rule:Round 1=actual technical mapped result; OfficialRound 1Date/Tester`<TBD>`; Round 2/3=N/A. Technical Execution Date2026-10-04 is separate. CreatedBy/ExecutedBy`<TBD>`; no human role inferred from Git.

### CM-U-01 — Membership/application evidence and lifecycle

| Field | Value |
|---|---|
| Test Case ID | CM-U-01 |
| Requirement /Function /Feature | Closed application, invitation and Membership state transitions; immutable snapshots; meaningful required evidence. |
| Class Name /Function or Method | RiskWorkflowTests.MembershipLifecycleAndApplicationEvidence |
| Function/Module | Membership/application evidence and lifecycle |
| Objective /Test Requirement | Closed application, invitation and Membership state transitions; immutable snapshots; meaningful required evidence. |
| Test Case Description | Membership/application evidence and lifecycle grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Unit; Normal/Abnormal/Boundary (N/A/B) grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Pure domain; controlled UTC clock. |
| Inputs /Test Data | INFO/DOCUMENT snapshots, blank/nonblank response, linked/unlinked documents, PENDING/terminal invitation, each lifecycle pair. |
| Role/Service Identity | N/A human actor; generated controlled cryptographic inputs or pure ports as described |
| Endpoint where applicable | N/A |
| Database prerequisite | N/A; no database |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Enumerate allowed/forbidden transition pairs<br>2. create snapshots from active definitions<br>3. change definitions<br>4. test INFO completion and exact DOCUMENT link<br>5. test expiry boundary and invalid reopening. |
| Expected Result | Only defined transitions succeed; snapshot remains unchanged; missing/mislinked required evidence blocks submission; terminal invitation cannot reopen. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-U-01; RiskWorkflowTests.MembershipLifecycleAndApplicationEvidence |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004162325.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-U-02 — Fee policy and financial correlation

| Field | Value |
|---|---|
| Test Case ID | CM-U-02 |
| Requirement /Function /Feature | Billing failure must never become free Membership; only matching financial obligation can activate. |
| Class Name /Function or Method | RiskWorkflowTests.FeePolicyAndFinancialCorrelationFailClosed |
| Function/Module | Fee policy and financial correlation |
| Objective /Test Requirement | Billing failure must never become free Membership; only matching financial obligation can activate. |
| Test Case Description | Fee policy and financial correlation grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Unit; Normal/Abnormal/Boundary (N/A/B) grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Controlled HTTP response/clock; no provider network. |
| Inputs /Test Data | feeRequired false/null and true/UUID; contradictory/missing/extra fields; 401/403/409/503; invoice/source/tenant/payer/payee/due variations. |
| Role/Service Identity | N/A human actor; generated controlled cryptographic inputs or pure ports as described |
| Endpoint where applicable | GET internal membership-fee-policy (controlled adapter) |
| Database prerequisite | N/A; no database |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Feed production policy decoder controlled responses<br>2. verify exactly 0/1<br>3. corrupt each correlation field<br>4. check recognized non-PAID statuses and ACTIVE-only capabilities. |
| Expected Result | Invalid/error/ambiguous policy fails safely; only exact invoice correlation accepted; non ACTIVE cannot grant active capability. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-U-02; RiskWorkflowTests.FeePolicyAndFinancialCorrelationFailClosed |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004162325.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-U-03 — Trusted Company service JWT

| Field | Value |
|---|---|
| Test Case ID | CM-U-03 |
| Requirement /Function /Feature | Company service identity/scopes/tenant/lifetime/key rotation; no impersonation. |
| Class Name /Function or Method | RiskWorkflowTests.TrustedBillingSignerScopesRotationAndFailClosed |
| Function/Module | Trusted Company service JWT |
| Objective /Test Requirement | Company service identity/scopes/tenant/lifetime/key rotation; no impersonation. |
| Test Case Description | Trusted Company service JWT grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Unit; Normal/Abnormal/Boundary (N/A/B) grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | In-memory configuration/ephemeral RSA; controlled Time Provider. |
| Inputs /Test Data | Ephemeral RSA 2048; three purposes; UUID tenant; TTL60..300; time rollback/advance; more than 32 tenants; missing/public/weak/rotated key. |
| Role/Service Identity | N/A human actor; generated controlled cryptographic inputs or pure ports as described |
| Endpoint where applicable | N/A |
| Database prerequisite | N/A; no database |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Generate and independently validate RS256 tokens<br>2. assert claims/scopes/cache reuse<br>3. advance near expiry<br>4. rotate issuer/kid/key<br>5. remove configuration<br>6. exercise concurrency and cancellation. |
| Expected Result | Exact service/sub/audience/tenant/scope; bounded cache refreshes/invalidate on rotation; missing/invalid key503 and no reuse; plaintext key/token never persisted. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-U-03; RiskWorkflowTests.TrustedBillingSignerScopesRotationAndFailClosed |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004162325.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-U-04 — IAM JWT, actor/input and architecture boundary

| Field | Value |
|---|---|
| Test Case ID | CM-U-04 |
| Requirement /Function /Feature | Local cryptographic trust before live authority; protected legal/system fields and safe visibility. |
| Class Name /Function or Method | RiskWorkflowTests.ActorValidationLegalVisibilityAndDependencyBoundaries |
| Function/Module | IAM JWT, actor/input and architecture boundary |
| Objective /Test Requirement | Local cryptographic trust before live authority; protected legal/system fields and safe visibility. |
| Test Case Description | IAM JWT, actor/input and architecture boundary grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Unit; Normal/Abnormal/Boundary (N/A/B) grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | In-memory public trust and generated test-only signer; no IAM database. |
| Inputs /Test Data | Valid/wrong RSA, alg None, wrong issuer/aud/kid, expired/future token, malformed UUID claims, private/weak public trust; stale versions; private/default visibility. |
| Role/Service Identity | N/A human actor; generated controlled cryptographic inputs or pure ports as described |
| Endpoint where applicable | N/A |
| Database prerequisite | N/A; no database |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Validate production IAM token checker with generated JWTs<br>2. rotate public trust<br>3. reject missing/malformed trust<br>4. assert cancellation<br>5. check legal DTO/version/default privacy and Application DI. |
| Expected Result | Only exact RS256 signed contract accepted; missingtrust503/invalid401; no roles inferred from JWT; legal/system mass assignment unavailable; defaultprivate; required versions and bounded inputs. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-U-04; RiskWorkflowTests.ActorValidationLegalVisibilityAndDependencyBoundaries |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004162325.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-U-05 — Hierarchy and effective Member Offer visibility

| Field | Value |
|---|---|
| Test Case ID | CM-U-05 |
| Requirement /Function /Feature | No self/cycle/foreign parent; only active membership/offer in half-open interval is visible. |
| Class Name /Function or Method | RiskWorkflowTests.OrganizationHierarchyAndActiveOfferEligibility |
| Function/Module | Hierarchy and effective Member Offer visibility |
| Objective /Test Requirement | No self/cycle/foreign parent; only active membership/offer in half-open interval is visible. |
| Test Case Description | Hierarchy and effective Member Offer visibility grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Unit; Normal/Abnormal/Boundary (N/A/B) grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Pure rules; controlled UTC clock. |
| Inputs /Test Data | Valid tree, self-parent, cycle, missing parent; ACTIVE/SUSPENDED/CANCELLED memberships; DRAFT/ACTIVE/EXPIRED/ARCHIVED offers; UTCfrom/to boundaries. |
| Role/Service Identity | N/A human actor; generated controlled cryptographic inputs or pure ports as described |
| Endpoint where applicable | N/A |
| Database prerequisite | N/A; no database |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Validate hierarchy chains<br>2. evaluate offer visibility before/start/end/after interval and for inactive member<br>3. test invalid periods. |
| Expected Result | Invalid hierarchy rejected; offer visible only ACTIVE member+ACTIVE offer and from<=now<to; no checkout/financial grant. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-U-05; RiskWorkflowTests.OrganizationHierarchyAndActiveOfferEligibility |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004162325.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

## 10. Curated formal Integration/System cases — exactly14

Same formal-round/date/personnel rules as§9. Tests use generated UUIDs and ephemeralcredentials. Actor A/B represent different authorized scopes; eachworkflow creates isolated data. No actual key/token/password is a Report 5 input.

### CM-I-01 — Frozen persistence baseline

| Field | Value |
|---|---|
| Test Case ID | CM-I-01 |
| Requirement /Function /Feature | Schema/count/constraints/uniqueness/optimistic concurrency and safe migration compatibility. |
| Class Name /Function or Method | RiskWorkflowTests.PersistenceSchemaConstraintsConcurrencyAndMigrationCompatibility |
| Function/Module | Frozen persistence baseline |
| Objective /Test Requirement | Schema/count/constraints/uniqueness/optimistic concurrency and safe migration compatibility. |
| Test Case Description | Frozen persistence baseline grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned isolated real Postgre SQL; no shared DB drop/recreate; application role separately verified. |
| Inputs /Test Data | Disposable Postgre SQL18.4; 32 tables/278columns; invalid enums/Company Size; duplicate unique keys; stale versions; existing migration1 data. |
| Role/Service Identity | N/A human actor; generated controlled cryptographic inputs or pure ports as described |
| Endpoint where applicable | N/A (EF workflow) |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Apply two migrations<br>2. count tables/columns/FKs/CHECKs<br>3. exercise invalid unique/FK/CHECK and version updates<br>4. create pre-migration 2 invitation/application/contact data<br>5. upgrade/rollback/reapply and compare preserved values. |
| Expected Result | 32/278/2; 39 RESTRICT FK/35 CHECK/0external FK; invalid persistence rejected; stale write conflicts; upgrade preserves rows; EF drift NONE. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-01; RiskWorkflowTests.PersistenceSchemaConstraintsConcurrencyAndMigrationCompatibility |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-02 — Registration verification and global Company profile

| Field | Value |
|---|---|
| Test Case ID | CM-I-02 |
| Requirement /Function /Feature | SA/platform review; Applicant own draft; BO own Company; privacy/child IDOR; transaction rollback. |
| Class Name /Function or Method | RiskWorkflowTests.RegistrationDecisionAtomicityAndCompanyProfilePrivacy |
| Function/Module | Registration verification and global Company profile |
| Objective /Test Requirement | SA/platform review; Applicant own draft; BO own Company; privacy/child IDOR; transaction rollback. |
| Test Case Description | Registration verification and global Company profile grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG and actual Company API; controlled ephemeral signed IAM identities. |
| Inputs /Test Data | Applicant A/B; SYSTEM SA@PLATFORM; BO@Company A/B; DRAFT/UNDER_REVIEW; required reason; private/public/archived children. |
| Role/Service Identity | Verified Applicant; SYSTEM SA@PLATFORM; SYSTEM BO@own Company; foreign scope negatives |
| Endpoint where applicable | /api/business-registrations; /api/admin/business-registrations; /api/companies/{companyId}; /api/companies/{companyId}/public-profile |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Create/edit/submit<br>2. start review/more info/resubmit/approve/reject<br>3. inject post-SQL failure and competing approvals<br>4. CRUD owner profile children<br>5. try foreign nested IDs<br>6. request public profile before/after privacy changes. |
| Expected Result | Approval atomically Company ACTIVE+verified At+one history/Outbox; no Membership/role grant; failed SQL fully rolls back; one competing winner; legal names protected; private children never exposed. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-02; RiskWorkflowTests.RegistrationDecisionAtomicityAndCompanyProfilePrivacy |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-03 — Tier/benefit/requirement and application review

| Field | Value |
|---|---|
| Test Case ID | CM-I-03 |
| Requirement /Function /Feature | AA Tenant isolation; active catalog and immutable evidence; multi-round requests; no invented Tenant status trust. |
| Class Name /Function or Method | RiskWorkflowTests.MembershipApplicationSnapshotsEvidenceReviewAndTenantIsolation |
| Function/Module | Tier/benefit/requirement and application review |
| Objective /Test Requirement | AA Tenant isolation; active catalog and immutable evidence; multi-round requests; no invented Tenant status trust. |
| Test Case Description | Tier/benefit/requirement and application review grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG/API; controlled IAM/Billing/Tenant ports, not deployed services. |
| Inputs /Test Data | AA@Tenant A/B, BO@Company A, SA, CUSTOM, UNIT; ACTIVE/inactive tiers; INFO/DOCUMENT definitions; open/responded requests; foreign child IDs. |
| Role/Service Identity | SYSTEM AA@own Tenant; BO@own Company; SA/CUSTOM/UNIT/foreignTenant negatives |
| Endpoint where applicable | Tenant membership tiers/requirements/review APIs; Company membership application APIs |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. CRUD Tenant catalogs<br>2. create DRAFT and compare snapshots after definition updates<br>3. complete exact evidence<br>4. submit/moreinfo/respond/resubmit/reject<br>5. try foreign Tenant/system fields<br>6. simulate IAM/Tenant failures and post SQL rollback/competing reviews. |
| Expected Result | Only authorized scoped actor; no stale/private/foreign access; submitted evidence immutable; responses close on resubmit; only complete valid DRAFT submits; failures no partial writes; NOT_VERIFIED Tenant state explicit. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-03; RiskWorkflowTests.MembershipApplicationSnapshotsEvidenceReviewAndTenantIsolation |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-04 — Membership invitation → linked application

| Field | Value |
|---|---|
| Test Case ID | CM-I-04 |
| Requirement /Function /Feature | Exact provenance and one terminal response; acceptance is not membership/fee creation. |
| Class Name /Function or Method | RiskWorkflowTests.InvitationTraceabilityTerminalDecisionsAndRollback |
| Function/Module | Membership invitation → linked application |
| Objective /Test Requirement | Exact provenance and one terminal response; acceptance is not membership/fee creation. |
| Test Case Description | Membership invitation → linked application grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG/API; controlled IAM; invitation link unique FK. |
| Inputs /Test Data | AA own Tenant, BO own Company; optional same Tenant active tier; expired invitation; accept/cancel/decline competitions; new active requirements. |
| Role/Service Identity | SYSTEM AA@Tenant; SYSTEM BO@invited Company |
| Endpoint where applicable | Tenant membership-invitations; Company membership-invitations accept/decline |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Create invitation<br>2. accept through shared draft workflow<br>3. compare invitation_id and current snapshots<br>4. repeat accept<br>5. race accept/cancel<br>6. normalize expired then return409<br>7. inject SQL failure. |
| Expected Result | One linked DRAFT application and snapshots; no Membership/invoice/token/email/IAM role; terminal cannot overwrite; expiry commit survives409; failure rolls all invitation/application rows back. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-04; RiskWorkflowTests.InvitationTraceabilityTerminalDecisionsAndRollback |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-05 — Free Membership approval

| Field | Value |
|---|---|
| Test Case ID | CM-I-05 |
| Requirement /Function /Feature | Only authoritative zero applicable fee permits ACTIVE; eligibility revalidation/concurrency. |
| Class Name /Function or Method | RiskWorkflowTests.FreeApprovalEligibilityFeePolicyAndConcurrentDecisions |
| Function/Module | Free Membership approval |
| Objective /Test Requirement | Only authoritative zero applicable fee permits ACTIVE; eligibility revalidation/concurrency. |
| Test Case Description | Free Membership approval grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG/API; controlled authoritative Billing policy. |
| Inputs /Test Data | AA own Tenant; complete SUBMITTED application; ACTIVE Company/same Tenant tier; fee0/1/ambiguous/unavailable; missing evidence. |
| Role/Service Identity | SYSTEM AA@own Tenant |
| Endpoint where applicable | POST /api/association/tenants/{tenantId}/membership-applications/{applicationId}/approve |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Approve with zero policy<br>2. repeat and race approvals<br>3. change Company/tier/evidence before review<br>4. inject missing/ambiguous policy. |
| Expected Result | Atomic APPROVED application+ACTIVE Membership+starts At/activated At+history/Outbox; one membership relationship; policy error never free; failed approval no writes. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-05; RiskWorkflowTests.FreeApprovalEligibilityFeePolicyAndConcurrentDecisions |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-06 — Paid approval and original obligation recovery

| Field | Value |
|---|---|
| Test Case ID | CM-I-06 |
| Requirement /Function /Feature | Invoice creation is not payment; durable pending state; stable application/due idempotency and trust. |
| Class Name /Function or Method | RiskWorkflowTests.PaidApprovalProvisioningRecoveryAuthorizationAndTraceability |
| Function/Module | Paid approval and original obligation recovery |
| Objective /Test Requirement | Invoice creation is not payment; durable pending state; stable application/due idempotency and trust. |
| Test Case Description | Paid approval and original obligation recovery grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG/API; production Billing client with controlled trust host. |
| Inputs /Test Data | fee1; future UTC due; 201/200 create; timeout/lost response; by-source404/found/conflict; 409/422/auth; stale/foreign actor. |
| Role/Service Identity | SYSTEM AA@own Tenant; Company service JWT for Billing |
| Endpoint where applicable | Approval API; POST /api/association/tenants/{tenantId}/memberships/{membershipId}/billing-invoice/retry |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Approve paid application<br>2. verify PENDING_FEE<br>3. simulate postcommit HTTP failure<br>4. retry by-source with original persisted application obligation/due<br>5. reject conflicting invoice metadata, caller financial fields and stale/foreign requests. |
| Expected Result | APPROVED+PENDING_FEE remains durable; only external invoice UUID stored; no activation from create; found invoice avoids second POST; 404uses original command; errors never free; invitation provenance retained. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-06; RiskWorkflowTests.PaidApprovalProvisioningRecoveryAuthorizationAndTraceability |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-07 — PAID Inbox transaction/correlation

| Field | Value |
|---|---|
| Test Case ID | CM-I-07 |
| Requirement /Function /Feature | Exact paid correlation; duplicate/replay/concurrent events and crash safety. |
| Class Name /Function or Method | RiskWorkflowTests.PaidInboxAtomicityCorrelationIdempotencyAndRecovery |
| Function/Module | PAID Inbox transaction/correlation |
| Objective /Test Requirement | Exact paid correlation; duplicate/replay/concurrent events and crash safety. |
| Test Case Description | PAID Inbox transaction/correlation grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned real PG and trusted internal port; no public fake event API. |
| Inputs /Test Data | Valid v1 Invoice PAID; wrong invoice/source/tenant/payer/payee/type/version/time; non-PAID/refund; duplicate/distinct event IDs. |
| Role/Service Identity | Verified Billing internal event; no forged human AA |
| Endpoint where applicable | N/A internal BillingInvoiceStatusHandler |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Invoke trusted application port<br>2. concurrently replay event<br>3. compare activation timestamp/history/outbox<br>4. send each mismatch<br>5. inject after SQL failure<br>6. repair late invoice correlation and retry<br>7. try stale member write. |
| Expected Result | Only matched PAID activates PENDING_FEE once; Inbox+Membership+history+Outbox atomic; no duplicate effect; invalid/non-PAID/refund never activate/cancel; failed correlation safe recoverable; microsecond comparison exact. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-07; RiskWorkflowTests.PaidInboxAtomicityCorrelationIdempotencyAndRecovery |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-08 — Lifecycle and change requests

| Field | Value |
|---|---|
| Test Case ID | CM-I-08 |
| Requirement /Function /Feature | AA/BO governance; closed transitions; one pending request; free-only administrative tier changes. |
| Class Name /Function or Method | RiskWorkflowTests.MembershipLifecycleChangeRequestsAndFinancialTierBoundary |
| Function/Module | Lifecycle and change requests |
| Objective /Test Requirement | AA/BO governance; closed transitions; one pending request; free-only administrative tier changes. |
| Test Case Description | Lifecycle and change requests grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG; two actual APIhosts share test-only IAM authority; controlled Billing. |
| Inputs /Test Data | ACTIVE/SUSPENDED/EXPIRED/PENDING_FEE/CANCELLED; elapsed/unelapsed term; upgrade/downgrade/leave/reactivate; free/paid/ambiguous tiers; stale versions. |
| Role/Service Identity | SYSTEM AA@own Tenant; SYSTEM BO@own Company |
| Endpoint where applicable | Tenant memberships suspend/expire/cancel and change-request review; Company change-request create/cancel |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Perform explicit lifecycle actions<br>2. owner creates/cancels request<br>3. AA reviews/rejects<br>4. attempt foreign roles/terminal requests<br>5. approve free-to-free change<br>6. test paid/recalculation deferred<br>7. race cross-host lifecycle/primary/request commands. |
| Expected Result | Only allowed actor/state/version; one concurrent winner; history retained; reactivation preserves original term/activation; financially dependent request stays PENDING with safe error; no renewal/proration/refund. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-08; RiskWorkflowTests.MembershipLifecycleChangeRequestsAndFinancialTierBoundary |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-09 — Contacts/tags/units/participation/offers

| Field | Value |
|---|---|
| Test Case ID | CM-I-09 |
| Requirement /Function /Feature | Tenant/Company IDOR, atomic primary, parent versions, hierarchy/history/effective visibility. |
| Class Name /Function or Method | RiskWorkflowTests.MembershipContactsTagsUnitsOffersAndScopedManagement |
| Function/Module | Contacts/tags/units/participation/offers |
| Objective /Test Requirement | Tenant/Company IDOR, atomic primary, parent versions, hierarchy/history/effective visibility. |
| Test Case Description | Contacts/tags/units/participation/offers grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG/API; scoped controlled IAM; catalogs/membership seeded perworkflow. |
| Inputs /Test Data | Two Tenants/Companies; foreign children; duplicate tag assignment; self/cycle/inactive ancestors; ACTIVE/non ACTIVE member; UTC offer period. |
| Role/Service Identity | SYSTEM AA@own Tenant; SYSTEM BO@own Company; foreign/CUSTOM/UNIT negatives |
| Endpoint where applicable | Tenant membership contacts/tags; organization-unit types/units/memberships; Company member-offers |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Switch primary contacts concurrently<br>2. CRUD/search/state tags and duplicate assignment<br>3. CRUD unit Types/hierarchy and reject cycles<br>4. join/leave/rejoin and compare histories<br>5. owner publish/schedule/expire/archive offers<br>6. check Pagination/roles. |
| Expected Result | One primary; Company master contacts unchanged; same Tenantassign only/idempotent; validactivehierarchy; fulljoin/leave history; nonactiveparticipation false; only own ACTIVE member creates visibleinformationaloffer; no commerce. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-09; RiskWorkflowTests.MembershipContactsTagsUnitsOffersAndScopedManagement |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-10 — IAM HTTP/JWT/headers/API contract

| Field | Value |
|---|---|
| Test Case ID | CM-I-10 |
| Requirement /Function /Feature | Invalid token never leaves service; live session/permission fail closed; safe errors/egress/Swagger/health. |
| Class Name /Function or Method | RiskWorkflowTests.HttpAuthorizationDestinationSwaggerAndLiveness |
| Function/Module | IAM HTTP/JWT/headers/API contract |
| Objective /Test Requirement | Invalid token never leaves service; live session/permission fail closed; safe errors/egress/Swagger/health. |
| Test Case Description | IAM HTTP/JWT/headers/API contract grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned PG/API; actual identity adapter with controlled HTTP handler and generatedpublictrust. |
| Inputs /Test Data | Generated actual RS256 JWT; invalid signature; inactive/mismatched/revoked IAM; redirect/wrong destination/timeout/malformed role; spoofed headers; oversized description/413 exception. |
| Role/Service Identity | All approved roles and invalid/anonymous/spoofed context negatives |
| Endpoint where applicable | Business APIauthorization; /health/live; /swagger/v1/swagger.json |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Call actual Company API with signed controlled identities<br>2. assert local rejection before IAM<br>3. remove identity after success<br>4. try foreign scopes/SYSTEM/CUSTOM/UNIT and spoofed headers<br>5. test safe input/error response<br>6. inspect Swagger bearer and health. |
| Expected Result | 401invalid/expired/revoked/anonymous; 403wrongscope/unverifiedemail; 503missingtrust/dependency/malformedevidence; noheader grant/cachefallback; safe413REQUEST_TOO_LARGE; 110 paths145ops; healthlive200. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-10; RiskWorkflowTests.HttpAuthorizationDestinationSwaggerAndLiveness |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-11 — Company → Billing secured HTTP contract

| Field | Value |
|---|---|
| Test Case ID | CM-I-11 |
| Requirement /Function /Feature | Three scopes and service identity; five-field wire contract; policy/invoice/retry errors. |
| Class Name /Function or Method | RiskWorkflowTests.TrustedRs256BillingHttpPolicyInvoiceAndFailureSemantics |
| Function/Module | Company → Billing secured HTTP contract |
| Objective /Test Requirement | Three scopes and service identity; five-field wire contract; policy/invoice/retry errors. |
| Test Case Description | Company → Billing secured HTTP contract grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Controlled trusted Billing HTTP host; owned Company PG forapproval; not deployed Billing/Mo Mo. |
| Inputs /Test Data | Ephemeral RSA and trusted Billing-compatible host; wrong signature/kid/issuer/aud/lifetime/scope/tenant; controlled HTTP statuses; redirect/bad base URL/timeout/cancellation. |
| Role/Service Identity | RS256 Company service=company-membership-service; exact one Billing scope |
| Endpoint where applicable | GET internalmembership-fee-policy; POST internalmembership-fee-invoices; GET internalby-source |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Controlled IAM/Billing/Tenant ports as described; no deployed IAM, MoMo or public SMTP requirement. |
| Detailed Procedure | 1. Use unchanged production Company signer/client for policy/create/read<br>2. assert exact v1 fields<br>3. check host rejects forged service JWT/headers<br>4. run free/paid real Company approval against host<br>5. test original source/due recovery and failure mapping. |
| Expected Result | Exactscopes; no AAimpersonation/user-tokenforwarding; onlyapproved HTTPSdestination; credentialmissingfailsbefore HTTP; ambiguity409/422/503 neverfree; equivalentinvoicecorrelationstable. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-11; RiskWorkflowTests.TrustedRs256BillingHttpPolicyInvoiceAndFailureSemantics |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Controlledauthority/evidence; notdeployed IAM/Tenant/human UAT; explicitdeferredproductlimits§13. |

### CM-I-12 — Actual Billing Outbox → broker → Company PAID

| Field | Value |
|---|---|
| Test Case ID | CM-I-12 |
| Requirement /Function /Feature | Real application binaries, Inbox durability, manual ACK after commit, idempotent replay. |
| Class Name /Function or Method | RabbitMqWorkflows.BillingOutboxToCompanyPaidActivation_DuplicateAndCommitBarrier |
| Function/Module | Actual Billing Outbox → broker → Company PAID |
| Objective /Test Requirement | Real application binaries, Inbox durability, manual ACK after commit, idempotent replay. |
| Test Case Description | Actual Billing Outbox → broker → Company PAID grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Docker; official Rabbit MQ4.3.4; Companycurrentimage; read-only Billingimage/probe; separate application DBroles. |
| Inputs /Test Data | Read-only Billing Phase 7 image+compiled migration/seed probe; two isolated databases; legitimate PAID financial Outbox; Company PENDING_FEE; duplicate event ID. |
| Role/Service Identity | Native authorized Billing publisher; Company consumer runtime; bootstrap separated |
| Endpoint where applicable | N/A broker flow; /health/live/ready |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Docker; official RabbitMQ 4.3.4; current Company image / read-only Billing image and probe; ephemeral users; exact generated CA consent for CM-I-14; no Internet payment. |
| Detailed Procedure | 1. Run canonical Compose with ephemeral users<br>2. start actual Billing publisher<br>3. wait Company ACTIVE<br>4. assert one Inbox/history/outbox<br>5. requeue original Billing Outbox event<br>6. block Company row transaction before commit<br>7. check broker unacknowledged count, then release the lock. |
| Expected Result | Realpublisher delivery accepted; one ACTIVATEDhistory/Company Outbox; activated Atunchangedonduplicate; before commit no Inbox/activation/ACK; after commit queuesempty and ACTIVE. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-12; RabbitMqWorkflows.BillingOutboxToCompanyPaidActivation_DuplicateAndCommitBarrier |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Realcontrolledlocalruntimes/broker; notProductionAMQPSorreal MoMotransaction; Billingread-only; testCA/privatekeysremoved. |

### CM-I-13 — Producer/type/version/DLQ/retry

| Field | Value |
|---|---|
| Test Case ID | CM-I-13 |
| Requirement /Function /Feature | No unauthorized/poison activation; bounded durable correlation recovery. |
| Class Name /Function or Method | RabbitMqWorkflows.NonPaidPoisonProducerDlqAndDurableCorrelationRetry |
| Function/Module | Producer/type/version/DLQ/retry |
| Objective /Test Requirement | No unauthorized/poison activation; bounded durable correlation recovery. |
| Test Case Description | Producer/type/version/DLQ/retry grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Owned real broker/two DBruntimes; nativeproducer users; actualconsumer/worker. |
| Inputs /Test Data | PARTIALLY_PAID; untrusted native user; forged producer; version2; bad JSON/UUID/type; late invoice UUID; post SQL intake failure. |
| Role/Service Identity | Authorized Billing publisher and explicit untrusted test producer |
| Endpoint where applicable | N/A broker flow |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Docker; official RabbitMQ 4.3.4; current Company image / read-only Billing image and probe; ephemeral users; exact generated CA consent for CM-I-14; no Internet payment. |
| Detailed Procedure | 1. Publish realnon-PAID<br>2. inject six invalid envelopes/users<br>3. inspect DLQ/no history<br>4. temporarily remove invoice correlation<br>5. restore correlation and restart Company<br>6. inject before Inbox insert SQL failure<br>7. verify one delayed broker redelivery then DLQ. |
| Expected Result | Non PAIDpending; invalidenvelopes DLQ; wrongproducerrejected; committed FAILEDInboxownsbouned8retry/backoff; restartrecoversoneactivation; uncommittedintake never ACK; TLS/plaintextoptionsfail closed Production. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-13; RabbitMqWorkflows.NonPaidPoisonProducerDlqAndDurableCorrelationRetry |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Realcontrolledlocalruntimes/broker; notProductionAMQPSorreal MoMotransaction; Billingread-only; testCA/privatekeysremoved. |

### CM-I-14 — AMQPS/ACL/Docker/outage/recovery

| Field | Value |
|---|---|
| Test Case ID | CM-I-14 |
| Requirement /Function /Feature | Native certificate/name/revocation validation; least privilege; runtime/readiness/resiliency. |
| Class Name /Function or Method | RabbitMqWorkflows.CanonicalComposeDockerOutageReadinessRecoveryAndVolumePersistence |
| Function/Module | AMQPS/ACL/Docker/outage/recovery |
| Objective /Test Requirement | Native certificate/name/revocation validation; least privilege; runtime/readiness/resiliency. |
| Test Case Description | AMQPS/ACL/Docker/outage/recovery grouped representative workflow; positive/negative/boundary variations run inside one automated case. |
| Test Level /Test Type | Integration/System; Functional/Validation/Security/Integration; relevant persistence/concurrency/idempotency/runtime assertions grouped |
| Type N/A/B | N=Normal, A=Abnormal, B=Boundary; grouped N/A/B assertions (not N/A meaning not-applicable). |
| Preconditions | Docker+real PG; generatedpublic CA requires Current User OS consent; Companycurrentimage andread-only Billingruntime/probe. |
| Inputs /Test Data | Ephemeral CA/leaf SAN company-test.local/signedloopback CRL; untrusted CA/wrong hostname; Production plaintext; restricted runtime/publisher; broker stop/restart/volume. |
| Role/Service Identity | Restricted Company consumer runtime and Billing publisher; no administrator runtime |
| Endpoint where applicable | /health/live; /health/ready; /swagger/v1/swagger.json |
| Database prerequisite | Owned isolated real PostgreSQL; Company existing two migrations; per-case generated Company/Tenant/application/catalog data. Broker cases use a separate Billing database through a read-only compiled probe. |
| Broker/external prerequisite | Docker; official RabbitMQ 4.3.4; current Company image / read-only Billing image and probe; ephemeral users; exact generated CA consent for CM-I-14; no Internet payment. |
| Detailed Procedure | 1. Trust exact test CA via OS consent<br>2. deliver PAID through Production consumer+PG<br>3. assert duplicate/poison<br>4. attempt foreign exchange/queue/bind/publish operations and assert 403 denial<br>5. reject wrong CA/name/plaintext<br>6. cleanup CA/key<br>7. run Compose health/UID/DNS<br>8. stop broker and publish<br>9. restart/recreate broker with its named volume<br>10. check Prod Swagger/schema. |
| Expected Result | Valid TLSonly; noaccept-anycallback; restricted ACLdeniesforeignresources; CA/keyremoved; app UID1654HTTP 8080; live200/ready503duringoutage; noactivationuntilrecovery; ready200queued PAID; volume/topologydurable; Production Swagger404; schemaunchanged. |
| Actual Result | Passed:all mapped workflowassertions completed in fresh Phase 8fullrun; observed outcomes equal ExpectedResult; no fail/skip. |
| Status /Round 1 | PASSED (technical execution mapped to curated case); official Round 1 Date / Tester `<TBD>` |
| Round 2 /Round 3 | N/A /N/A; no additional formal rounds claimed |
| ExecutedDate /TechnicalVerificationDate | `<TBD>` official /2026-10-04 technical; exact TRX times in §6 |
| CreatedBy /ExecutedBy | `<TBD>` /`<TBD>` |
| Related Automated Test | AUT-CM-I-14; RabbitMqWorkflows.CanonicalComposeDockerOutageReadinessRecoveryAndVolumePersistence |
| Evidence | .artifacts/company-membership/phase8/final/phase8_net8.0_20261004164649.trx; tests-final.log; §6 facts / §12 evidence index |
| Defect ID | None verified in current acceptance scope; no invented tracking ID |
| Limitations/Notes | Realcontrolledlocalruntimes/broker; notProductionAMQPSorreal MoMotransaction; Billingread-only; testCA/privatekeysremoved. |

## 11. Statistics, traceability and frozen API/persistence inventory

AUTOMATED STATISTICS:19 discovered,19 Passed,0 Failed,0 Skipped; 5 Unit+14 Integration/System. FORMAL REPORT5 CASE STATISTICS:5 Unit+14 non-Unit=19curated cases; 19 Passed technical mappings,0 Failed,0N/Acase status. This is not human acceptance. Formal technical success%=Passed/(Passed+Failed)*100=19/19*100=100%; excluded/not performed human Acceptance is N/A. This percentage is successful execution, NOT source/requirement coverage.

Test Coverage=N/A (no approved requirement denominator/numeric code coverage measurement). LOC=N/A, KLOC=N/A, normal cases/KLOC norm=N/A, lack of test cases=N/A. N/A/B type scalars are not separately counted; each formal case is grouped. No fabricated formal Round 2/3.

| Requirement/feature | Formal IDs /automated workflows | Actual /evidence | Limitations |
|---|---|---|---|
| Membership/application evidence and lifecycle | CM-U-01 /AUT-CM-U-01 /MembershipLifecycleAndApplicationEvidence | Passed; fresh TRX/§6/§12 | Pure/controlled ports; not UAT |
| Fee policy and financial correlation | CM-U-02 /AUT-CM-U-02 /FeePolicyAndFinancialCorrelationFailClosed | Passed; fresh TRX/§6/§12 | Pure/controlled ports; not UAT |
| Trusted Company service JWT | CM-U-03 /AUT-CM-U-03 /TrustedBillingSignerScopesRotationAndFailClosed | Passed; fresh TRX/§6/§12 | Pure/controlled ports; not UAT |
| IAM JWT, actor/input and architecture boundary | CM-U-04 /AUT-CM-U-04 /ActorValidationLegalVisibilityAndDependencyBoundaries | Passed; fresh TRX/§6/§12 | Pure/controlled ports; not UAT |
| Hierarchy and effective Member Offer visibility | CM-U-05 /AUT-CM-U-05 /OrganizationHierarchyAndActiveOfferEligibility | Passed; fresh TRX/§6/§12 | Pure/controlled ports; not UAT |
| Frozen persistence baseline | CM-I-01 /AUT-CM-I-01 /PersistenceSchemaConstraintsConcurrencyAndMigrationCompatibility | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Registration verification and global Company profile | CM-I-02 /AUT-CM-I-02 /RegistrationDecisionAtomicityAndCompanyProfilePrivacy | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Tier/benefit/requirement and application review | CM-I-03 /AUT-CM-I-03 /MembershipApplicationSnapshotsEvidenceReviewAndTenantIsolation | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Membership invitation → linked application | CM-I-04 /AUT-CM-I-04 /InvitationTraceabilityTerminalDecisionsAndRollback | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Free Membership approval | CM-I-05 /AUT-CM-I-05 /FreeApprovalEligibilityFeePolicyAndConcurrentDecisions | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Paid approval and original obligation recovery | CM-I-06 /AUT-CM-I-06 /PaidApprovalProvisioningRecoveryAuthorizationAndTraceability | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| PAID Inbox transaction/correlation | CM-I-07 /AUT-CM-I-07 /PaidInboxAtomicityCorrelationIdempotencyAndRecovery | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Lifecycle and change requests | CM-I-08 /AUT-CM-I-08 /MembershipLifecycleChangeRequestsAndFinancialTierBoundary | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Contacts/tags/units/participation/offers | CM-I-09 /AUT-CM-I-09 /MembershipContactsTagsUnitsOffersAndScopedManagement | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| IAM HTTP/JWT/headers/API contract | CM-I-10 /AUT-CM-I-10 /HttpAuthorizationDestinationSwaggerAndLiveness | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Company → Billing secured HTTP contract | CM-I-11 /AUT-CM-I-11 /TrustedRs256BillingHttpPolicyInvoiceAndFailureSemantics | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Actual Billing Outbox → broker → Company PAID | CM-I-12 /AUT-CM-I-12 /BillingOutboxToCompanyPaidActivation_DuplicateAndCommitBarrier | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| Producer/type/version/DLQ/retry | CM-I-13 /AUT-CM-I-13 /NonPaidPoisonProducerDlqAndDurableCorrelationRetry | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |
| AMQPS/ACL/Docker/outage/recovery | CM-I-14 /AUT-CM-I-14 /CanonicalComposeDockerOutageReadinessRecoveryAndVolumePersistence | Passed; fresh TRX/§6/§12 | Controlled local integration; external production not verified |

### Business tables and named columns (frozen EF snapshot matched physical aggregate)

| Table | Business columns | Named columns |
|---|---:|---|
| BusinessRegistration | 11 | registration_id, applicant_account_id, company_id, created_at, decision_reason, reviewed_at, reviewed_by_account_id, status, submitted_at, updated_at, version |
| BusinessRegistrationDocument | 8 | document_id, checksum_sha256, content_type, document_type, file_name, object_key, registration_id, uploaded_at |
| BusinessRegistrationHistory | 7 | history_id, changed_at, changed_by_account_id, from_status, reason, registration_id, to_status |
| Company | 14 | company_id, company_size, created_at, description, display_name, founded_date, legal_name, logo_object_key, status, tax_id, updated_at, verified_at, version, website_url |
| CompanyCapability | 8 | capability_id, company_id, created_at, description, name, status, updated_at, visibility_level |
| CompanyContact | 9 | company_contact_id, company_id, contact_type, created_at, is_primary, label, updated_at, value, visibility_level |
| CompanyIndustry | 3 | company_id, industry_id, is_primary |
| CompanyMarket | 6 | company_market_id, company_id, is_primary, market_code, market_name, market_type |
| CompanyRepresentative | 8 | representative_id, account_id, company_id, created_at, full_name_snapshot, is_primary, position_title, status |
| CompanyVisibilityPolicy | 5 | visibility_policy_id, company_id, resource_type, updated_at, visibility_level |
| InboxMessage | 13 | event_id, aggregate_id, aggregate_type, event_type, last_error, occurred_at, payload, payload_version, processed_at, producer_service, received_at, retry_count, status |
| Industry | 5 | industry_id, code, name, parent_industry_id, status |
| MemberOffer | 10 | member_offer_id, created_at, created_by_account_id, description, membership_id, status, title, updated_at, valid_from, valid_to |
| Membership | 14 | membership_id, activated_at, billing_invoice_id, company_id, created_at, ends_at, source_id, source_type, starts_at, status, tenant_id, tier_id, updated_at, version |
| MembershipApplication | 15 | application_id, approved_tier_id, company_id, created_at, decision_reason, invitation_id, requested_tier_id, reviewed_at, reviewed_by_account_id, status, submitted_at, submitted_by_account_id, tenant_id, updated_at, version |
| MembershipApplicationDocument | 8 | document_id, application_id, application_requirement_id, checksum_sha256, document_type, file_name, object_key, uploaded_at |
| MembershipApplicationRequirement | 11 | application_requirement_id, application_id, completed_at, created_at, is_required_snapshot, requirement_code_snapshot, requirement_id, requirement_name_snapshot, requirement_type_snapshot, response_text, updated_at |
| MembershipChangeRequest | 10 | change_request_id, created_at, membership_id, reason, request_type, requested_by_account_id, requested_tier_id, reviewed_at, reviewed_by_account_id, status |
| MembershipContact | 9 | membership_contact_id, account_id, created_at, email, full_name, is_primary, membership_id, phone, position_title |
| MembershipHistory | 10 | history_id, changed_by_account_id, event_type, from_status, from_tier_id, membership_id, occurred_at, reason, to_status, to_tier_id |
| MembershipInformationRequest | 8 | information_request_id, application_id, message, requested_at, requested_by_account_id, responded_at, response_message, status |
| MembershipInvitation | 10 | invitation_id, company_id, created_at, expires_at, invited_by_account_id, proposed_tier_id, responded_at, responded_by_account_id, status, tenant_id |
| MembershipRequirement | 12 | membership_requirement_id, code, created_at, description, is_required, name, requirement_type, sort_order, status, tenant_id, updated_at, version |
| MembershipTag | 8 | membership_tag_id, created_at, description, name, status, tenant_id, updated_at, version |
| MembershipTagAssignment | 4 | membership_id, membership_tag_id, assigned_at, assigned_by_account_id |
| MembershipTier | 8 | tier_id, code, created_at, description, name, status, tenant_id, updated_at |
| MembershipTierBenefit | 5 | tier_benefit_id, benefit_name, description, sort_order, tier_id |
| OrganizationUnit | 8 | organization_unit_id, created_at, description, name, parent_unit_id, status, tenant_id, unit_type_id |
| OrganizationUnitMembership | 5 | organization_unit_id, membership_id, joined_at, left_at, status |
| OrganizationUnitType | 6 | unit_type_id, code, description, name, status, tenant_id |
| OutboxMessage | 11 | event_id, aggregate_id, aggregate_type, event_type, last_error, occurred_at, payload, payload_version, published_at, retry_count, status |
| ProductService | 9 | product_service_id, category_text, company_id, created_at, description, name, status, updated_at, visibility_level |
| TOTAL | **278 across32tables** | EF history table excluded |

### Final REST inventory —110 paths/145 operations

Methods sharing one path count as separate operations. GET /api/system/info and Company public-profile are public; protected API uses IAM Bearer and actor rules in §3. Health and Swagger are runtime infrastructure routes outside this inventory. No generic send/payment/event relay endpoint exists.

| Exact route | Methods | Authorization family |
|---|---|---|
| /api/admin/business-registrations | GET | SYSTEM SA@PLATFORM |
| /api/admin/business-registrations/{registrationId} | GET | SYSTEM SA@PLATFORM |
| /api/admin/business-registrations/{registrationId}/approve | POST | SYSTEM SA@PLATFORM |
| /api/admin/business-registrations/{registrationId}/documents | GET | SYSTEM SA@PLATFORM |
| /api/admin/business-registrations/{registrationId}/history | GET | SYSTEM SA@PLATFORM |
| /api/admin/business-registrations/{registrationId}/reject | POST | SYSTEM SA@PLATFORM |
| /api/admin/business-registrations/{registrationId}/request-more-info | POST | SYSTEM SA@PLATFORM |
| /api/admin/business-registrations/{registrationId}/start-review | POST | SYSTEM SA@PLATFORM |
| /api/association/tenants/{tenantId}/membership-applications | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-applications/{applicationId} | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-applications/{applicationId}/approve | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-applications/{applicationId}/reject | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-applications/{applicationId}/request-more-info | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-invitations | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-invitations/{invitationId} | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-invitations/{invitationId}/cancel | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-requirements | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-requirements/{requirementId} | GET, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-requirements/{requirementId}/activate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-requirements/{requirementId}/deactivate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId} | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/billing-invoice/retry | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/cancel | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/change-requests | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/change-requests/{requestId} | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/change-requests/{requestId}/approve | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/change-requests/{requestId}/reject | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/contacts | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/contacts/{contactId} | DELETE, GET, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/expire | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/history | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/offers | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/suspend | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/tags | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/memberships/{membershipId}/tags/{tagId} | DELETE, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tags | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tags/{tagId} | GET, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tags/{tagId}/activate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tags/{tagId}/deactivate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tiers | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tiers/{tierId} | GET, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tiers/{tierId}/activate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tiers/{tierId}/benefits | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tiers/{tierId}/benefits/{benefitId} | DELETE, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/membership-tiers/{tierId}/deactivate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units/{id} | GET, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units/{id}/activate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units/{id}/archive | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units/{id}/deactivate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units/{id}/memberships | GET | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units/{id}/memberships/{membershipId}/join | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/units/{id}/memberships/{membershipId}/leave | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/unit-types | GET, POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/unit-types/{id} | GET, PUT | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/unit-types/{id}/activate | POST | SYSTEM AA@exact TENANT |
| /api/association/tenants/{tenantId}/unit-types/{id}/deactivate | POST | SYSTEM AA@exact TENANT |
| /api/business-registrations | POST | Verified Applicant; own registration where applicable |
| /api/business-registrations/{registrationId} | GET, PUT | Verified Applicant; own registration where applicable |
| /api/business-registrations/{registrationId}/documents | GET, POST | Verified Applicant; own registration where applicable |
| /api/business-registrations/{registrationId}/history | GET | Verified Applicant; own registration where applicable |
| /api/business-registrations/{registrationId}/resubmit | POST | Verified Applicant; own registration where applicable |
| /api/business-registrations/{registrationId}/submit | POST | Verified Applicant; own registration where applicable |
| /api/companies/{companyId} | GET, PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/associations/{tenantId}/membership-options | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/capabilities | GET, POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/capabilities/{id} | PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/capabilities/{id}/archive | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/contacts | GET, POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/contacts/{id} | DELETE, PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/industries | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/industries/{industryId} | DELETE, PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/markets | GET, POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/markets/{id} | DELETE, PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/membership-applications | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/membership-invitations | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/membership-invitations/{invitationId} | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/membership-invitations/{invitationId}/accept | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/membership-invitations/{invitationId}/decline | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId} | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/change-requests | GET, POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/change-requests/{requestId} | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/change-requests/{requestId}/cancel | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/contacts | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/offers | GET, POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/offers/{id} | GET, PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/offers/{id}/activate | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/offers/{id}/deactivate | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/memberships/{membershipId}/offers/{id}/expire | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/products-services | GET, POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/products-services/{id} | PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/products-services/{id}/archive | POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/public-profile | GET | Anonymous; safe projection/system metadata |
| /api/companies/{companyId}/representatives | GET, POST | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/representatives/{id} | DELETE, PUT | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/visibility-policies | GET | SYSTEM BO@exact COMPANY |
| /api/companies/{companyId}/visibility-policies/{resourceType} | DELETE, PUT | SYSTEM BO@exact COMPANY |
| /api/industries | GET | Verified Applicant; own registration where applicable |
| /api/membership-applications/{applicationId} | GET, PUT | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/documents | GET, POST | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/documents/{documentId} | PUT | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/information-requests | GET | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/information-requests/{requestId}/respond | POST | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/requirements | GET | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/requirements/{applicationRequirementId}/response | PUT | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/resubmit | POST | SYSTEM BO@application COMPANY |
| /api/membership-applications/{applicationId}/submit | POST | SYSTEM BO@application COMPANY |
| /api/system/info | GET | Anonymous; safe projection/system metadata |

## 12. Evidence index, reproduction, Git and preservation

Evidence files are ignored verification artifacts, not commit candidates. Facts needed for Office generation are reproduced in this Markdown; rawTRX/JSON is a reproducibility index, not a missing technical source.

| Evidence under .artifacts/company-membership/phase8/ unless stated | Fact/result represented |
|---|---|
| git-preflight.json; candidate-classification.json; checkpoint-secret-scan.json; checkpoint-staged-paths.txt | Initial 155 = 14 modified+141 untracked; 117 source / 30 test / 5 canonical docs / 3 Company Compose files; LOCAL_ONLY; no actual secrets or unrelatedcandidates |
| checkpoint-publication.json | Checkpoint 3b8d48775f6cdf2fad23c61631799545f79111df; feat(company-membership): complete implementation through phase7; pushed; remote equal; upstreamorigin/feature/implementation_CompanyMembershipService |
| restore-final.log; build-final.log | Fresh restore PASS; 0 errors/0 warnings |
| final/*.trx; test-counts.json; test-inventory.json; formal-cases.json | 19 full unfiltered Passed; 5 Unit / 14 Integration; curated 5 + 14 cases; runner timestamps in §6 |
| tests-final.log; RabbitMqWorkflows existingassertions | Real Billing Outbox/Company Inbox; PAID one effect; manual ACK commit barrier; DLQ/retry/outage/recovery; AMQPS/ACL; DockerUID1654 |
| database.json; ef-apply.log; schema-inventory.json | PostgreSQL18.4, application role,32/278/2; two existing migrations; 39FK35 CHECK0external |
| ef-final.log | No changes since last migration; tooling externally configured |
| runtime.json; failure-result.json; swagger.json; endpoint-inventory.json; production-swagger.log | HTTPS5102/live/ready/UI/JSON200; DBdownlive200ready503; anonymous 401 / missing trust 503; 110/145; Production 404 |
| docker-build.log; image-identity.txt; image-scan.json | FreshcurrentCompanybuild; app UID 1654HTTP 8080; official resolved base digests; published files, no private material |
| security-result.json; checkpoint-secret-scan.json; cleanup-result.json | TLS/auth/secret/foreign database/prohibitedproductscan; transient CA/key/test resources cleaned |
| company-before.json; billing-before.json; iam-before.txt; preservation-result.json | Fresh read-only Billing 409 hashes/status/branch/HEAD; IAM tree / outside Company; frozen model unchanged |
| final-publication.json; final-staged-paths.txt; final-status.txt | Final Phase 8 commit message/SHA; remote SHA equals local; upstream verified; no force-push; final Company working tree clean |

Reproduce from Company worktree (supply infrastructure values externally; no secret shown):

~~~powershell
dotnet restore services/company-membership-service/BizConnect.CompanyMembership.sln
dotnet build services/company-membership-service/BizConnect.CompanyMembership.sln --no-restore
dotnet test services/company-membership-service/BizConnect.CompanyMembership.sln --no-build --logger trx
# Run EF tool8.0.11 with external ConnectionStrings__DefaultConnection:
.artifacts/company-membership/tools/dotnet-ef.exe migrations has-pending-model-changes --project services/company-membership-service/src/BizConnect.CompanyMembership.Infrastructure --startup-project services/company-membership-service/src/BizConnect.CompanyMembership.API --no-build
# Operator migration only against deliberately selected ownDB/applicationcredentials:
.artifacts/company-membership/tools/dotnet-ef.exe database update --project services/company-membership-service/src/BizConnect.CompanyMembership.Infrastructure --startup-project services/company-membership-service/src/BizConnect.CompanyMembership.API --no-build
docker build -f services/company-membership-service/Dockerfile -t bizconnect-company-phase7:20261004 .
~~~

Physical verification SQL aggregates information_schema.tables/columns(public BASE TABLE excluding __EFMigrationsHistory),__EFMigrationsHistory IDs and pg_constraint(contypef/c, public namespace, RESTRICT FK). Actual application identity current_user/current_database; external FK scan excludes Tenant/account/Billing IDs. Owned fixture scripts bootstrap an application NOSUPERUSER role and apply only existing migrations; not permission to recreate developer database.

Git publication is explicitly authorized for Phase 8:reviewed checkpoint then final Phase 8 commit, push without force, remote ancestry check before each publication. No branch switch/reset/clean/stash/merge/rebase/pull. Billing branch feature/implementation_BillingPaymentService/HEAD 3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788 remains 148 pending=14 modified+134 untracked,0 staged,409 hashes unchanged. IAM actual audited ref and working tree preserved. Final Company: no staged/uncommitted/untracked intended files; ignored generated evidence retained only for reproducibility.

## 13. Defects, blockers, limitations and release conclusion

Open Defects: None verified in current acceptance scope. This does not mean unimplemented/deferred platform capabilities were tested or production certified. No invented defect IDs.

Resolved Defects / Historical Blockers: earlier Membership invitation/application provenance and primary contact constraints were aligned by existing migration 2; original Billing policy contract blocker resolved by authoritative internal policy; PostgreSQL 100ns/.NET versus microsecond comparison defect fixed in Phase 6 and regressed; Phase 7 test-only cross-host signer mismatch fixed by shared ephemeral IAM test authority. Phase 8 checkpoint review removed whitespace-only findings without semantic/model change. No new production redesign.

Current Blockers: none for implemented-scope technical acceptance after the fresh checks and final publication gates pass. Manual deployed IAM/admin operations require valid external public trust/live session; missing trust returns safe 503. Production credentials/certificates/runtime were not provided.

Environmental Issues: initial checkpoint push approval review could not execute due usage limit; resolved on resumed authorized turn and checkpoint SHA verified remotely. EF tool initially lacked external ConnectionStrings in parent shell; re-run with nonconnecting tooling placeholder verified NONE (not a schema defect). Windows controlled AMQPS requires exact ephemeral CA OS trust consent; this is not a TLS bypass. Fresh Docker build used official resolved pinned base digests in an ignored canonical-equivalent Dockerfile copy; no production Dockerfile change. Intermediate diagnostic/failed/aborted executions are not current results or invented formal rounds.

Deferred Work: production IAM/runtime destination deployment; production AMQPS rollout; Tenant validation contract; Company Outbox publishing/IAM role consumer; binary storage/legal re-verification/directory context; renewal fee; proration/recalculation; refund→Membership; Event Fee / Platform Subscription. Company does not own real MoMo provider execution; no real transaction claimed.

Human Sign-off: NOT PERFORMED; Official Tester/Test Date/Reviewer/Approver/UAT date/issue date/personnel remain `<TBD>`. Git author identity is not evidence of official test personnel.

Technical release decision: **READY FOR CURRENT IMPLEMENTED SERVICE SCOPE**, contingent on deploying external trusted IAM/Billing/broker/DB configuration for the enabled workflows. Controlled tests prove implementation behavior; they do not certify the whole platform or unsupplied production infrastructure.

## 14. REPORT 5 GENERATION INSTRUCTION

Use this Markdown as the authoritative Company & Membership technical and test-data source together with Report5_Test Documentation.docx, Report5_Unit Test.xls and Report5_Test Report.xlsx to generate the three final Report 5 artifacts. Do not reread source code or reverse engineer missing data.

Preserve original template structure and field meanings. Use CURRENT AUTHORITATIVE RESULT, not historical totals. Preserve `<TBD>` for unknown administrative/human values and N/A for not applicable/not performed. Do not claim human UAT/sign-off. Populate Unit workbook from the five curated formal Unit cases; populate other Test Report workbook from the fourteen curated formal non-Unit cases. Automated discovery count is evidence, not a rule requiring one formal case per helper/private method. API/broker/System subsets are already within Integration/System and must not be double-counted.

Use the detailed procedures/inputs/expected/actual/status/rounds/evidence mappings recorded here. Normal/Abnormal/Boundary grouped types may map to N/A/B as the template permits; do not manufacture scalar-case totals or execution rounds. Round 2/3 remain N/A. Do not invent LOC/KLOC, norm/lack-of-cases, numeric coverage, defect IDs or personnel. Do not expose credentials or generated keys/tokens. Git final SHA is a post-commit publication identity. When using only this Markdown, preserve its literal SHA as `<TBD>`; the exact published SHA is supplied separately after commit. Never substitute an unrelated or historical SHA.

Self-sufficiency check: all requested metadata fields, scope/strategy/levels/tools/personnel/environment/milestones, current counts,19-test inventory,5+14curated cases, rounds/statistics/traceability/evidence/defects/limits/release conclusion and generation rules are present. Technical inputs/contract/state/security/schema/API/results are included in the Markdown itself; raw evidence is a reproducibility reference, not required to infer outcomes. If a template requests a field absent here, use `<TBD>`/N/A rather than guessing. Actual visual template layout was not validated and Office files were not generated in this task.
