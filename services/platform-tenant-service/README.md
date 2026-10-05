# Platform & Tenant Service

Owns platform plans and immutable plan-version snapshots, association registration,
tenant onboarding/workspace/lifecycle, subscription terms, effective entitlements,
usage snapshots, scoped support and export metadata. Phase 7 is the final API baseline.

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
dotnet run --project services/platform-tenant-service/src/BizConnect.PlatformTenant.API -- --environment Development --urls http://localhost:5101
```

Swagger: `http://localhost:5101/swagger` (Development only).
Gateway routes prepend `/platform-tenant`. Health: `/health/live`, `/health/ready`, `/health`.
Readiness includes the owned database. No automatic migration or production data seeding.

### Development versus release regression

The full suite remains available; no test/assertion is removed. `Category=Critical`
selects 18 existing cases across 14 workflows (two theories each have three cases).
Use Critical by default in future phases that do not change Platform/Tenant business
behavior. Use Full for release/deep regression and whenever that behavior changes.

Both modes need an isolated PostgreSQL connection supplied externally through
`ConnectionStrings__DefaultConnection`, pointing to `platform_tenant_db_test`.
Apply the existing migrations to its public schema first: the physical-schema test
is read-only. Other PostgreSQL workflows create/drop only their random test schemas.
Missing PostgreSQL skips those tests; skipped tests do not constitute verification.
See [PostgreSQL verification prerequisites](POSTGRESQL_VERIFICATION.md).

```powershell
# FAST / PHASE REGRESSION: 18 cases
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-build --filter "Category=Critical"
# FULL / RELEASE REGRESSION: all tests (331 at this checkpoint)
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-build
```

Critical selection uses the existing xUnit/VSTest trait filter:

| Existing workflow (test method) | Cases | Risk covered |
| --- | ---: | --- |
| Approve_CreatesPendingTenantAtomicallyAndRetryIsIdempotent | 1 | Atomic tenant/subscription creation, approval replay |
| TrustedPaymentAndProvisioning_ActivateTenantAndScopedWorkspaceSafely | 1 | Verified payment, preparation gating, activation/replay, scope |
| OverridesUsageLifecycleSupportAndExport_PreserveTenantHistoryAndScope | 1 | Suspension/reactivation/closure, invalid transitions, history, scope |
| RegistrationThroughFutureTerm_EndToEndPreservesHistoryAndIsolation | 3 | Initial/renew/change plan, effective dates, immutable terms, isolation |
| PendingCancellation_AllowsReplacementAndSuspensionBlocksNewChanges | 1 | Cancellation/replacement and suspended tenant restrictions |
| PreferenceToggle_IsLazyAndDoesNotChangePlatformEntitlement | 1 | Feature preference versus actual platform entitlement |
| CustomStaff_MustHavePermissionAndMatchingTrustedScope | 3 | Delegated permission, own tenant and cross-tenant denial |
| ExistingMutations_RequireTheirOwnPermission_NotReadPermission | 1 | Read permission cannot authorize protected mutations |
| ProtectedSystemEndpoint_RejectsUnauthenticatedRequest | 1 | Anonymous protected API denial |
| Approval_ConcurrentRequests_ProduceExactlyOneAggregateAndBothOutboxEvents | 1 | Real PostgreSQL concurrent approval and atomic integration facts |
| TwoActualDispatchers_OneRemoteCall_NoTransactionOrRowLockAcrossIam | 1 | Exclusive claims, one controlled IAM call, network-time lock boundary |
| PublicSchema_MatchesMigrationsModelTypesKeysAndIndexes_ReadOnly | 1 | Real PostgreSQL migration/model/physical schema consistency |
| Live_ReturnsOk_WithoutDatabaseConnection | 1 | Process liveness independent of DB availability |
| Ready_ReturnsServiceUnavailable_WhenDatabaseCannotBeReached | 1 | Unavailable dependency readiness |

Controlled IAM adapters in these workflows do not certify live IAM integration.
Cross-service IAM → Platform token compatibility is **NOT VERIFIED / REQUIRES
SEPARATE AUTH CONTRACT REVIEW**: current IAM emits RS256 while Platform uses HS256.

## Configuration

| Key (environment uses double underscores) | Purpose/default |
|---|---|
| ConnectionStrings:DefaultConnection | Required PostgreSQL connection; never committed |
| Jwt:Issuer / Audience / SigningKey | Required runtime token validation configuration |
| Jwt:SigningAlgorithm | HS256 by default |
| Jwt:AccountIdClaim / RoleClaim / TenantIdClaim / PermissionClaim | sub / role / tenant_id / permission |
| Jwt:SuperAdminRole | SUPER_ADMIN |
| TenantDefaults:Timezone / Locale | Asia/Ho_Chi_Minh / vi-VN |
| IamGrpc:Address / TimeoutSeconds | Runtime integration endpoint / 10 seconds |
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

Refresh the OpenAPI snapshot by setting `PLATFORM_TENANT_OPENAPI_OUTPUT` to the local
artifact path and running `ContractAuditTests.PublicContract_ContainsSubscriptionsAndNoTrustedCallbacks`.
Registration/support array routes remain compatible; paged alternatives are available.
New subscription list endpoints always use the paged envelope.

## Release dependencies

### Approval and IAM delivery (PT-04 / PT-05)

Approval atomically persists APPROVED registration/history, its linked PENDING tenant,
profile, PENDING_PAYMENT subscription, tenant history, invoice-request Outbox and
`AssociationAdminAccessPreparationRequested`. The candidate account is the registration's
`SubmittedByAccountId`, not representative contact data. No IAM call occurs in the
transaction. Retrying approval returns the existing result without replacing event IDs.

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

Approval HTTP success means the local transaction committed, not that IAM accepted Prepare.
A later business conflict does not retroactively turn approval into an HTTP 409.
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

- Registration account eligibility is fail-closed. Production DI currently uses
  `DeferredIamAccountService`: create draft and submit return ProblemDetails 503
  until an IAM account-verification adapter is integrated. Authenticated JWTs are
  not proof of verification. Both operations require a matching account ID and
  an existing, active, usable, verified account; negative eligibility returns 403.
  Verified-account fakes are registered only in the test project.

- LOCAL/TEST PostgreSQL physical schema/FK/JSONB/index/concurrency verification is recorded
  in POSTGRESQL_VERIFICATION.md. This does not certify production data, scale or rollout.
- IAM skeleton lacks production Account/Role/TenantAssignment/JWT issuance and preparation/
  activation gRPC server. Resource-server/client boundary and test adapters exist.
- Billing skeleton lacks invoice request transport/payment consumer. Billing Outbox messages
  remain PENDING and never enter the IAM dispatcher.
- Tenant export storage provider: NOT CONFIGURED / integration required. Metadata,
  state machine, storage abstraction and test fake exist.
- Refund/reconciliation, proration, automatic renewal scheduling, restart-after-expiry
  purchase flow and cross-service export are not implemented here.
- Legacy large array endpoints should be retired through an agreed versioning change;
  use paged routes for new frontend work.

Do not label the service production-ready until real dependency/database verification is complete.

