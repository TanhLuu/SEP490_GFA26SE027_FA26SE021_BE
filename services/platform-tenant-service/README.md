# Platform & Tenant Service

Owns platform plans and immutable plan-version snapshots, association registration,
tenant onboarding/workspace/lifecycle, subscription terms, effective entitlements,
usage snapshots and scoped support. Association creation is managed exclusively by Super Admin.

Domain → Application → Infrastructure → API; .NET 8, EF Core, PostgreSQL.
Only `platform_tenant_db` is owned here. No IAM/Billing/other-service database access.

Database schema currently contains known implementation extensions awaiting
architecture-document synchronization. These are not yet approved canonical fields;
see [PlatformTenant Schema Decisions](PLATFORM_TENANT_SCHEMA_DECISIONS.md)
for the retained fields, current invariants, characterization evidence and required decisions.

## Run and verify

From repository root, configure connection/JWT settings through environment or secret store:

```powershell
dotnet restore services/platform-tenant-service/BizConnect.PlatformTenant.sln
dotnet build services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-restore
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-build
dotnet ef database update --project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --startup-project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure
dotnet run --project services/platform-tenant-service/src/BizConnect.PlatformTenant.API -- --environment Development --urls http://localhost:5201
```

Swagger: `http://localhost:5201/swagger` (Development only).
Gateway routes prepend `/platform-tenant`. Health: `/health/live`, `/health/ready`, `/health`.
Readiness includes the owned database. No automatic migration or production data seeding.

Development uses `Jwt:UseJwks=true` to fetch public RSA metadata directly from IAM
at `https://localhost:5100/.well-known/jwks.json`. Start IAM first; no manual public
PEM is required. Production retains explicit static PEM trust by default. See
[Development RSA and JWKS](../iam-service/docs/DEVELOPMENT-RSA-JWKS.md).

### Regression tests

Current test counts must be read from the runner. The suite verifies managed establishment,
retired review routes, assigned-account isolation, payment/provisioning and tenant operations.
There is one regression suite, with no separate Full/Critical mode.

The suite needs an isolated PostgreSQL connection supplied externally through
`ConnectionStrings__DefaultConnection`, pointing to `platform_tenant_db_test`.
PostgreSQL workflows create/drop only their random test schemas.
Missing PostgreSQL skips those tests; skipped tests do not constitute verification.
See [PostgreSQL verification prerequisites](POSTGRESQL_VERIFICATION.md).

```powershell
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln
```

The retained workflows cover lifecycle, authorization and concurrency risks:

| Existing workflow (test method) | Cases | Risk covered |
| --- | ---: | --- |
| Retired_registration_review_and_self_submission_routes_are_not_exposed_even_to_super_admin | 1 | Legacy submission/review API removal |
| TrustedPaymentAndProvisioning_ActivateTenantAndScopedWorkspaceSafely | 1 | Verified payment, preparation gating, activation/replay, scope |
| PurchasedPlanUsageLifecycleSupport_PreserveTenantHistoryAndScope | 1 | Suspension/reactivation/closure, invalid transitions, history, scope |
| RegistrationThroughFutureTerm_EndToEndPreservesHistoryAndIsolation | 3 | Initial/renew/change plan, effective dates, immutable terms, isolation |
| PendingCancellation_AllowsReplacementAndClosingBlocksNewChanges | 1 | Cancellation/replacement and closing tenant restrictions |
| PreferenceToggle_IsLazyAndDoesNotChangePlatformEntitlement | 1 | Feature preference versus actual platform entitlement |
| CustomStaff_MustHavePermissionAndMatchingTrustedScope | 3 | Delegated permission, own tenant and cross-tenant denial |
| ExistingMutations_RequireTheirOwnPermission_NotReadPermission | 1 | Read permission cannot authorize protected mutations |
| ProtectedSystemEndpoint_RejectsUnauthenticatedRequest | 1 | Anonymous protected API denial |
| Initial_plan_selection_concurrent_requests_create_one_subscription_and_invoice_request | 1 | Concurrent assigned-administrator plan selection |
| TwoActualDispatchers_OneRemoteCall_NoTransactionOrRowLockAcrossIam | 1 | Exclusive claims, one controlled IAM call, network-time lock boundary |

Current identity, payment and deployment contract: [Platform / IAM / Billing](../../docs/PLATFORM-IAM-BILLING-CONTRACT.md). The original 15 workflows are retained; the current suite adds three broad operational access workflows (18 cases total). A real local three-service HTTPS/RabbitMQ proof accompanies this implementation; controlled unit fixtures alone are not an E2E claim.

## Configuration

| Key (environment uses double underscores) | Purpose/default |
|---|---|
| ConnectionStrings:DefaultConnection | Required PostgreSQL connection; never committed |
| Jwt:Issuer / Audience / KeyId / IamBaseUrl | External IAM RS256 trust and live HTTPS authority |
| Jwt:UseJwks / PublicKeyPem | Development: JWKS from trusted IAM; default false: explicit public PEM |
| Algorithm | RS256 only; no shared user signing secret |
| User authority | Live IAM profile and scoped permissions; signed role/tenant claims ignored |
| Jwt:SuperAdminRole | SUPER_ADMIN |
| PlatformIntegration:IamBaseUrl / BillingBaseUrl / TimeoutSeconds / Enabled | HTTPS machine endpoints / 10 seconds / false |
| OutboxProcessor:Enabled | false; controls IAM dispatcher only |
| OutboxProcessor:BatchSize / PollingDelaySeconds | 20 / 10 |
| OutboxProcessor:LeaseSeconds | 30; must exceed IAM request timeout + 5 seconds; maximum 3600 |
| OutboxProcessor:MaxRetryCount / BaseRetryDelaySeconds / MaxRetryDelaySeconds | 8 / 5 / 900; bounded exponential retry |
| SubscriptionTransition:Enabled | false; controls effective-time term transitions |
| SubscriptionTransition:PollingSeconds / BatchSize | 30 / 50; bounds 1..3600 / 1..500 |
| HttpsRedirection:Enabled | false; enable with configured TLS |

Initial provisioning starts the first subscription period at activation time. Renewal/change
periods preserve planned dates and require both verified payment and effective time.
Worker delay can leave no current subscription temporarily; query handlers do not activate terms.
AutoRenew remains false; automatic renewal invoice scheduling is not implemented.
END_OF_TERM cancellation does not refund.

## API and QA documentation

- [PT-Fix 5 PostgreSQL verification and safe reproduction](POSTGRESQL_VERIFICATION.md)

- [Frontend contract](../../contracts/api/PLATFORM_TENANT_API_FOR_FE.md)
- [Swagger test guide and 40 representative Report 5 cases](PLATFORM_TENANT_SWAGGER_TEST_GUIDE.md)
- [OpenAPI snapshot](../../contracts/api/platform-tenant.openapi.json)
- [Invoice-request event contract](../../contracts/events/billing/PlatformSubscriptionInvoiceRequested.v1.md)

Refresh the OpenAPI snapshot from the running Development Swagger endpoint
`/swagger/v1/swagger.json`; review the contract before replacing the snapshot.
Registration/support array routes remain compatible; paged alternatives are available.
New subscription list endpoints always use the paged envelope.

## Release dependencies

### Managed association and IAM delivery

Managed creation persists an internal APPROVED record, its PENDING tenant/profile/history,
and an AssociationAdminAccessPreparationRequested outbox event. The assigned administrator
is the record's SubmittedByAccountId. IAM provisioning occurs before the local transaction;
the existing clientRequestId fences retries. No plan is selected by SA.
The assigned administrator selects an initial plan afterward, creating exactly one
PENDING_PAYMENT subscription and invoice-request outbox event. This does not activate the tenant.

Verified payment only records/validates payment and starts PROVISIONING; it never creates
Prepare. Complete provisioning requires a PUBLISHED Prepare before activating tenant and
subscription and atomically adding one Activation request. Delivery reuses the persisted
EventId as CommandId; duplicate delivery relies on IAM's AlreadyApplied/idempotency contract.
Preparation is not activation; PlatformTenant does not make an IAM role usable itself.

IAM delivery classification:

- Succeeded or AlreadyApplied: PUBLISHED with PublishedAt.
- Unavailable, DeadlineExceeded, non-caller Cancelled, or typed dependency unavailable:
  FAILED with NextAttemptAt, bounded exponential retry and incremented RetryCount.
- Response-level business rejection (including ROLE_ALREADY_ASSIGNED): terminal FAILED,
  NextAttemptAt null. The due-message query excludes these rows regardless of retry limit.
  Records are retained; no role/account mutation or automatic retry is attempted.
- Unknown response codes or unclassified failures: fail closed for operational review.
  The current contract has no business retryability flag; no semantics are inferred.
  LastError/logs retain a bounded safe error code and local diagnostic, never IAM free text,
  remote stack traces or credentials. Invalid/missing codes use IAM_REJECTION_UNSPECIFIED.

Managed-creation HTTP success means the local transaction committed; asynchronous Prepare delivery has its own acknowledgement.
A later delivery failure does not retroactively change the committed creation response.
Provisioning completion remains blocked until preparation is actually PUBLISHED.

PT-Fix 6B adds PostgreSQL exclusive claiming: a short `FOR UPDATE SKIP LOCKED` transaction
persists ClaimToken/LeaseUntil before IAM is called. Each cycle is bounded by BatchSize,
but claims one message immediately before each call. Completion requires the current token;
abandoned leases can be reclaimed with the original CommandId. No DB lock spans the network.
This remains at-least-once delivery; IAM idempotency is mandatory, including AlreadyApplied.
Stop/drain old workers, apply `AddOutboxClaimLease`, deploy claim-aware workers, then enable
dispatch. Mixed-version workers are unsafe. See [schema decisions](PLATFORM_TENANT_SCHEMA_DECISIONS.md)
and [real PostgreSQL verification](POSTGRESQL_VERIFICATION.md) for evidence and limitations.

**Operational reconciliation required for legacy approved data:** approval retries and
payment deliberately do not backfill a missing Prepare. Before rollout, inspect approved
registrations and linked tenants lacking a preparation event, and retained terminal or
retry-exhausted failures. Any recovery must explicitly validate account/tenant linkage and
IAM idempotency; do not mark a failure PUBLISHED to bypass readiness. FAILED rows with null
NextAttemptAt are now terminal and require review, not automatic scheduling. No startup
backfill, reconciliation API, legacy-data rewrite, or production data changes are included.

### External dependencies

- Registration create/submit verify the authenticated applicant through IAM `api/accounts/me`; mismatched/inactive/unverified accounts deny and unavailable dependencies fail closed.
- IAM preparation/activation/revocation and Billing invoice/status event transports are implemented. Enable external trust, workers, normal-role migrations and broker/destination settings according to the canonical contract; defaults do not enable integration.
- Original physical schema evidence in POSTGRESQL_VERIFICATION.md remains historical; this task adds no migration.
- Refund/reconciliation, proration, automatic renewal scheduling, restart-after-expiry
  automation and cross-service export are not implemented here. Manual paid renewal after expiry is available.
- Legacy large array endpoints should be retired through an agreed versioning change;
  use paged routes for new frontend work.

Do not label the service production-ready until real dependency/database verification is complete.

# AI access projection

Provider-backed AI access uses the explicit Platform `AI_ACCESS` feature, ordered private snapshots and an operator reconciliation job. See [AI entitlement sync](docs/AI-ENTITLEMENT-SYNC.md) for credentials, migrations, validity and cadence. No Billing-derived rights or token quota mapping is introduced.

Tenant data-export functionality has been removed. Association visual colors use the existing branding storage; authenticated GET /api/associations/{tenantId}/colors returns only colors for ACTIVE associations.
