# Business Hardening / private gRPC reconciliation

Business/security baseline: `17631f6cc580d737998288ba8ca85078742665ad`, integrated over `46fb37e1ad84670283a0ee6c2538fcebee05613c`. This change adds private transport adapters; public Web/Mobile REST contracts and the Billing RabbitMQ authority remain unchanged. The original uncommitted gRPC checkout is preserved separately.

## Transport contract

A configured gRPC adapter tries gRPC first. REST fallback is restricted to `UNAVAILABLE`, `DEADLINE_EXCEEDED`, or `UNIMPLEMENTED`. Authorization, validation, conflict, resource exhaustion, malformed responses, and application rejection never trigger fallback. A missing optional AI gRPC address deliberately selects the existing REST transport. Invalid configured destinations fail closed.

Both transports use the existing authenticated application handlers/services, tenant/company binding and idempotency identities. A per-call channel reuses the injected `HttpClient` without disposing it; its deadline uses that client's configured timeout and receives the caller cancellation token. A fallback is a separate attempt with that same timeout, not a shared total deadline. Mutation fallback can repeat an already processed command after a timeout: existing command IDs, lifecycle versions, invoice source IDs, snapshot revisions and notification request IDs provide deduplication; these IDs are never regenerated during fallback.

Private RPC failures use protocol status codes and owned safe error codes. These are not literal HTTP responses. Billing additionally carries the original safe HTTP status in an `http-status` trailer so the Company adapter preserves its existing 400/409/422 contract; authentication remains a terminal dependency rejection. Service-specific application error handling remains authoritative. Scoped IAM permission denial may cause another authorized IAM scope query, but never a REST retry of that denial.

## Converted clients and remaining REST inventory

`DUAL` = intentional temporary REST fallback; `REST ONLY` = preserved existing internal integration, not a converted client; `PUBLIC` = browser/mobile REST contract also used by a backend with the same user token. Relative paths below are resolved against the existing destination configuration. Parameter placeholders denote actual route/query values, not new routes.

| Caller | Target / client | gRPC operation(s) | Remaining HTTP call(s) | Classification | Authorization / equivalence |
| --- | --- | --- | --- | --- | --- |
| Platform | IAM / PlatformMachineClient | Prepare/Activate/RevokeAssociationAdminAccess | POST `/api/internal/platform-tenant/access` | DUAL | Dedicated RS256 Platform JWT, `iam.tenant-access.manage`, exact tenant; same command/account/tenant/action/lifecycle version |
| Platform | IAM / API Authentication.IamUserClient | None | GET `/api/accounts/me`, `/api/accounts/me/permissions?scopeType=PLATFORM`, `?scopeType=TENANT&scopeId={tenant}` | PUBLIC, REST ONLY | Original end-user RS256/live session and scoped authorization |
| Platform | AI / AiEntitlementClient | SyncEntitlements | PUT `/internal/ai/entitlements` | DUAL, opt-in | Fixed Platform subject, dedicated trusted key ID; same immutable snapshot/revision/interval and correlation |
| Platform | Billing / InvoiceOutboxDispatcher, BillingInvoiceEvents, InitialSubscriptionPayment | Server contract exists; these callers remain REST | POST `/api/internal/billing/platform-subscription-invoices`; GET `/api/internal/billing/platform-subscription-invoices/by-source/{subscription}` with existing tenant query; POST to that source's `/payment-intents` | REST ONLY | Original source-scoped Platform credentials and applicant ownership; financial state comes from Billing events |
| Company | IAM / IamHttpIdentity | GetAccountProfile, GetEffectivePermissions | GET `/api/accounts/me`, `/api/accounts/me/permissions?scopeType={scope}&scopeId={id}` | DUAL / public contract | Same end-user Bearer token, account/status/verification/role-count/scope checks |
| Company | IAM / IamCompanyOwnerClient | AssignCompanyOwnerAccess | POST `/api/internal/company/owner-access` | DUAL when UseGrpc=true; otherwise REST ONLY | Dedicated Company JWT/company binding; same command/action/version and validated assignment state |
| Company | IAM / IamCompanyOwnerLookup | None | POST `/api/internal/company/owner-lookup` | REST ONLY | Dedicated owner-lookup trust/tenant and requested company allowlist; hardening retained |
| Company | Billing / BillingMembershipFeeClient | GetMembershipFeePolicy, CreateMembershipFeeInvoice, GetMembershipFeeInvoiceBySource | GET `/api/internal/billing/membership-fee-policy`; POST `/api/internal/billing/membership-fee-invoices`; GET `/api/internal/billing/membership-fee-invoices/by-source/{obligation}?tenantId={tenant}` | DUAL | Existing purpose-specific credentials; shared strict policy/invoice parser, status enum, tenant/source/payer/payee/dueAt correlation |
| Company | AI / AiMembershipProjectionClient | SyncCompanyMembership | PUT `/internal/ai/company-memberships` | DUAL, opt-in | Company service identity; same company/membership versions and complete projection fields |
| Company | Notification / NotificationMembershipInvitationClient | DeliverMembershipInvitationEmail | POST `/api/internal/company/membership-invitation-email` | DUAL | Separate Company trust; MEMBERSHIP_INVITATION only; same request ID per invitation/owner, correlation, recipient and variables |
| IAM | Notification / NotificationEmailSender | DeliverEmail | POST `/api/internal/email-deliveries` | DUAL | IAM trust, three original IAM templates, stable request/recipient/variables; SENT is accepted, FAILED/PENDING are not |
| Community | IAM / IamUserClient | GetAccountProfile, GetEffectivePermissions, GetCompanyAccess | GET `/api/accounts/me`, `/api/accounts/me/company-access`, `/api/accounts/me/permissions` for existing TENANT/PLATFORM scopes | DUAL / public contract | Same token/live session and role/scope projection; no claims supplied by caller headers |
| Community | IAM / CompanyMembershipClient | ValidateAccountTargets | POST `/api/internal/community/tenants/{tenant}/account-targets/validate` | DUAL | Dedicated Community trust and exact tenant; bounded nonempty UUID set |
| Community | Platform / PlatformVotingClient | GetVotingCapability | GET `/api/internal/community/tenants/{tenant}/capabilities/voting` | DUAL | Same Community trust/tenant, capability code, enabled flag and evaluated timestamp |
| Community | Company / CompanyMembershipClient | GetMembershipContext, ValidateMembershipTargets, CheckVotingEligibility | GET `/api/internal/community/tenants/{tenant}/companies/{company}/membership-context`; POST `/api/internal/community/tenants/{tenant}/targets/validate`, `/voting-eligibility` | DUAL | Same tenant/company, valid bounded target IDs, authoritative membership eligibility |
| Community | Company / CompanyMembershipClient | None for existing public reads | GET `/api/companies/{company}`, `/api/companies/{company}/memberships?page={page}&pageSize=100` | PUBLIC, REST ONLY | Original user's company authorization; paging and returned company IDs validated |
| Community | AI / AiEventPlanningClient | ProposeEventPlan | POST `/internal/ai/events/plan` | DUAL, opt-in | Same signed service token/correlation/idempotency, optional attendees and shared complete proposal validator; human confirmation still required |
| B2B | IAM / IamUserAuthority | GetAccountProfile, GetCompanyAccess, GetEffectivePermissions | GET `/api/accounts/me`, `/api/accounts/me/company-access`, `/api/accounts/me/permissions?scopeType=TENANT&scopeId={tenant}` | DUAL / public contract | Same original signed token, live identity and scoped role/permission validation |
| B2B | IAM / RepresentationVerifier | VerifyRepresentation | GET `/api/internal/b2b/companies/{company}/accounts/{account}/representation` | DUAL | Dedicated B2B trust, same company/account representation checks |
| B2B | Platform / MemberReferralFeatureGate | GetMemberReferralCapability | GET `/api/internal/b2b/tenants/{tenant}/capabilities/member-referral` | DUAL | Dedicated B2B trust, exact tenant/capability and effective timestamp |
| B2B | Company / CompanyAuthority | GetCompanySnapshot, GetCompanyPage | GET `/api/internal/b2b/companies/{company}` and `/api/internal/b2b/companies?size=100&after={id}` | DUAL | Same B2B service trust, company identity, bounded keyset pages and eligibility |
| Notification | IAM / IamNotificationIdentity | None | GET `/api/accounts/me`, `/api/accounts/me/permissions?scopeType=PLATFORM` | PUBLIC, REST ONLY | Original end-user/session validation; not a converted client |
| Billing | IAM / IamBillingIdentityVerifier | GetAccountProfile, GetEffectivePermissions | GET `/api/accounts/me`, `/api/accounts/me/permissions?scopeType={scope}&scopeId={id}` | DUAL / public contract | Same RS256 identity, account verification, exact requested scope and SYSTEM/CUSTOM validation |
| Insights | IAM / IamUserAuthority | GetAccountProfile, GetEffectivePermissions | GET `/api/accounts/me`, `/api/accounts/me/permissions` for TENANT/PLATFORM | DUAL / public contract | Same user token/live session and exact read scope |
| Insights | IAM, Platform, Company, Community, B2B, Billing / OwnerProjectionSync | GetDailySnapshots, GetEvidencePage | GET each owner's `/api/internal/insights/snapshot?start={start}&end={end}` and `/evidence?channel={channel}&size=100&after={id}`, with `tenantId` when scoped | DUAL | Dedicated Insights RS256 read scope; same tenant or permitted PLATFORM selector, bounded paging and owner source validation |
| Insights | Company / AiEngagementAnalyzer | GetEngagementMembership | GET `/api/internal/insights/engagement/{company}?tenantId={tenant}` | DUAL | Exact tenant only; PLATFORM cannot widen authority; same company/membership snapshot |
| Insights | Community / AiEngagementAnalyzer | GetEngagementActivity | GET `/api/internal/insights/engagement/{company}?tenantId={tenant}&start={start}&end={end}` | DUAL | Exact tenant/company/window; same bounded activity counts and capture timestamps |
| Insights | AI / AiEngagementAnalyzer | AnalyzeEngagementRisk | POST `/internal/ai/engagement/risk` | DUAL, opt-in | Fixed Insights caller/key pin, exact `ai.engagement.analyze` scope and signed tenant/company binding when present; same body-derived idempotency and result validation |

External provider HTTP remains intentionally separate: Billing MoMo/VNPAY provider calls, AI configured model/provider HTTP calls are not internal REST fallbacks. Notification SMTP delivery is not HTTP. No stale/dead executable internal REST dependency was proven; retained REST-only callers above are intentional, not discarded routes.

## Private transport configuration

.NET destinations preserve their existing `BaseUrl`, exact allowed authorities where configured, HTTPS requirements, redirect restrictions and explicitly gated local Development exceptions. gRPC requires HTTP/2 support at those private addresses; there is no new hardcoded destination or public Gateway route.

AI has a distinct gRPC listener. It is disabled by default (`AI_GRPC_ENABLED=false`), port `AI_GRPC_PORT=50051`. Enabling it in Production requires external `AI_GRPC_TLS_CERT_PATH` and `AI_GRPC_TLS_KEY_PATH`; Development plaintext requires explicit `AI_GRPC_ALLOW_DEVELOPMENT_HTTP=true`. No certificate/private key is checked in.

Callers configure the separate AI gRPC address and exact authority with:

- Platform: `AiEntitlement:GrpcBaseUrl` / `AiEntitlement:AllowedGrpcAuthority`.
- Company: `AiContext:GrpcBaseUrl` / `AiContext:AllowedGrpcAuthority`.
- Community: `AiPlanning:GrpcBaseUrl` / `AiPlanning:AllowedGrpcAuthority`.
- Insights: `OwnerSync:ai-service:GrpcBaseUrl` / `OwnerSync:ai-service:AllowedGrpcAuthority`.

Absent addresses retain the existing private REST deployment. A configured address still requires the original caller credentials and receiver trust ring/pins. TLS, HTTP/2 listeners and key provisioning are deployment prerequisites, not migrations.

## Security and business guarantees

- AI awaits every asynchronous authentication rejection before executing a handler. Signature, issuer, audience, kid, expiry, service identity, fixed caller/pin, required scope, signed tenant and optional company binding are validated according to the equivalent REST operation. Correlation/idempotency metadata cannot be replaced by request body fields.
- Notification has separate IAM and Company authentication policies and RPC methods; IAM cannot send MEMBERSHIP_INVITATION through its whitelist. `Accepted` is true only for SENT; stable durable FAILED/PENDING attempts remain visible without pretending delivery succeeded.
- Company membership invoices retain strict status validation. Synchronous invoice responses cannot activate membership. PENDING_FEE to ACTIVE still requires the existing trusted Billing PAID event, matching source/invoice/tenant/company/state and stale-event guards.
- Business Registration real legal-file/checksum requirements, ACTIVE-only name/owner-email lookup, required documents and scoped upload/download remain the Hardening implementation.
- Private `/api/internal`, `/internal/ai`, and gRPC `bizconnect.*` service method paths are blocked by the public Gateway. Web/Mobile continue using unchanged REST APIs.
- Financial amounts/line quantities in private invoice protos use invariant decimal strings; optional paging and attendees distinguish absent fields from explicit zero. No database model/migration is changed.

## Verification and generation

Use each independent .NET solution's Release build and the existing test projects. Added `GrpcReconciliationTests` exercise transport mapping and terminal rejections with real protobuf framing; existing unit test HTTP doubles explicitly return gRPC UNAVAILABLE before testing REST fallback. IAM's PlatformTenantAccessTests additionally exercise authenticated gRPC lifecycle processing.

AI generation command from `services/ai-service`: `python scripts/generate_grpc.py`. The generation test regenerates into a temporary directory and compares the checked-in Python output byte-for-byte. Generated Python files are pinned to LF with a directory-local `.gitattributes`, including Windows checkouts with `core.autocrlf=true`. Run `python -m pytest tests/test_grpc_service.py`; this uses actual grpc.aio calls with controlled CQRS handlers and no database/provider.

Verification evidence is ignored under `.artifacts/hardening-grpc-reconcile/`: Release logs, TRX/XML, original source hash snapshot, port manifest and PostgreSQL rollback harness. The local PostgreSQL harness uses only existing public-schema databases, blocks DDL and outer COMMIT, translates logical transactions to savepoints, rolls back the outer transaction and compares table-data/schema fingerprints. It is verification tooling, not a replacement production/test database initializer.

Focused tests do not claim a live nine-service TLS deployment or external provider E2E. No service deployment, schema change, authoritative merge or push is part of this reconciliation.
