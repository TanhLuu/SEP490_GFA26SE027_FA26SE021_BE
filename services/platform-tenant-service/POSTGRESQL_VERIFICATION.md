Latest follow-up: [TenantCode collision/retry verification](TENANT_CODE_VERIFICATION.md)
records the application-level race reproduction, targeted bounded retry and final regression.
The historical PT-Fix 5 generator-retry NOT_VERIFIED entry below is superseded by that report.
No schema/index/Outbox change is part of this follow-up.

# PT-Fix 6B — Outbox claim/lease verification

Verification date: 2026-10-04 (Asia/Bangkok). Scope: PlatformTenant only.
This section supersedes the historical PT-Fix 5 Outbox claiming limitation below.
No IAM/Billing source or business rules were changed in PT-Fix 6B.

## Implementation and applied migration

`20261003132802_AddOutboxClaimLease` was actually applied to the authorized LOCAL/TEST
`platform_tenant_db_test`. Public migration history now contains seven migrations.
Up adds exactly `claim_token uuid NULL` and `lease_until timestamptz NULL`;
historical migrations and all five PT-Fix 4B implementation extensions are retained.
No extra index or PROCESSING status is added. ClaimToken is also an EF concurrency token.
Central Database Design synchronization remains pending despite approval to implement these two fields.

The claim statement is parameterized (`@...` below denotes bound parameters, not string concatenation):

```sql
SELECT * FROM outbox_messages
WHERE event_type IN (@prepare, @activate)
  AND (status = 'PENDING' OR (status = 'FAILED' AND next_attempt_at IS NOT NULL))
  AND retry_count < @maxRetryCount
  AND (next_attempt_at IS NULL OR next_attempt_at <= @now)
  AND (claim_token IS NULL OR lease_until <= @now)
ORDER BY occurred_at, event_id
LIMIT @batchSize
FOR UPDATE SKIP LOCKED;
```

Transaction boundary: BEGIN → select/lock eligible rows → persist fresh ClaimToken and
LeaseUntil → COMMIT → IAM call → atomic completion. Returned entities are detached.
No DB transaction/row lock crosses the IAM call. Each completion is one atomic UPDATE
with `WHERE event_id = @eventId AND claim_token = @claimToken`; true means Completed,
false means ClaimLost/no write. Published/transient/terminal completion clears both claim fields.

`OutboxProcessor:LeaseSeconds=30`, `PlatformIntegration:TimeoutSeconds=10`, safety margin=5 seconds.
Validation requires lease > deadline + margin and lease <=3600. BatchSize=20 bounds the
cycle; the dispatcher claims ONE immediately before each call, not 20 leases awaiting
sequential dispatch. There is no renewal. Insufficient remaining lease budget prevents
starting the call. Completion-write failure and caller cancellation preserve a recoverable lease.

## Positive PostgreSQL evidence

The final expanded run passed 33/33 PostgreSQL tests, including nine new claim/upgrade
scenarios. There were zero failed or skipped tests. A separate final read-only public
catalog audit also passed after all mutating tests finished.

| Scenario | Evidence / result |
|---|---|
| One message, two workers | PASS: independent scopes rendezvous before actual SKIP LOCKED statements; union=1, intersection empty |
| Ten messages, two batches of five | PASS: union=10, intersection empty, all tokens distinct and durable |
| Real SKIP LOCKED | PASS: another connection holds FOR UPDATE on one row; claim returns the other row within timeout |
| Eligibility A–H | PASS: PENDING, due transient and expired claim selected; future retry, terminal, PUBLISHED, exhausted and live lease excluded; non-IAM event excluded |
| Crash before completion | PASS (simulated): abandon persisted claim, fresh scope before expiry gets none; at expiry gets same EventId/new token |
| Stale completion | PASS: old published/transient/terminal updates each affect zero rows; new owner publishes, fields clear; old owner still cannot overwrite |
| Two actual dispatchers | PASS: thread-safe blocking fake observes exactly one IAM command; other dispatcher attempts zero; max concurrent calls=1 |
| No network-time lock | PASS: CurrentTransaction=null and an independent connection successfully takes FOR UPDATE NOWAIT during blocked fake IAM call |
| Remote success then local crash | PASS (simulated): omit completion, advance clock, fresh dispatcher sends same CommandId; real response classifier accepts AlreadyApplied and publishes |
| Durable PT-05 retry/terminal/exhaustion | PASS: PostgreSQL characterization rerun; claims clear on failure, due scheduling/limit/terminal distinctions preserved |
| Additive upgrade with existing row | PASS: six-to-seven upgrade preserves IDs, payload, status, RetryCount, LastError and NextAttemptAt; both new fields null |
| Transient → new token → terminal | PASS: IAM unavailable clears claims and schedules +5s; before due excluded; retry gets a new token/same CommandId; ROLE_ALREADY_ASSIGNED clears claims and is excluded even with limit=100 |
| Physical schema | PASS: all mapped tables/columns/types/nullability/PK/FK/indexes match; claim columns nullable, payloads jsonb, PT-Fix 4B fields retained |

These tests use the real PostgreSQL fixture; they are not SQLite simulations of locking.
Barrier tests coordinate two separate connections before their claim statements execute.
The actual-dispatcher test uses independent service scopes against the same test schema.
All mutating fixtures create their own random schema; cleanup removes only that owned schema.
The additive-upgrade fixture starts at migration six in its own new schema, inserts a synthetic
existing row, then applies migration seven. It never downgrades the public schema.

## Final regression results

| Check | Result |
|---|---|
| dotnet restore | PASS |
| dotnet build --no-restore | PASS: 0 warnings, 0 errors |
| Unit tests | PASS: 181/181, 0 failed, 0 skipped |
| Regular integration tests | PASS: 105/105, 0 failed, 0 skipped |
| All PostgreSQL-specific tests | PASS: 33/33, 0 failed, 0 skipped |
| dotnet format --verify-no-changes --no-restore | PASS |
| dotnet ef migrations has-pending-model-changes --no-build | PASS: no model drift |
| Final cleanup/catalog audit | PASS: separate read-only rerun; 7 applied migrations, 24 owned tables plus history, 0 residual test schemas |

Temporary synthetic test schemas/data were removed by their owning fixtures; rerunning tests
recreates them. No existing public data was deleted and no production database was accessed.

Full commands are in the reproduction section of the historical report below. Apply the
new migration before the read-only public physical audit; verify the environment targets
only the authorized LOCAL/TEST database before running EF database update. No credentials
are stored in this report. API/OpenAPI contract tests also reject claimToken/leaseUntil exposure;
payload tests assert these are absent from integration commands.

## Direct answers and delivery guarantees

| Question | Answer |
|---|---|
| Can two workers normally claim the same EventId while its lease is live? | NO; real PostgreSQL exclusive-claim tests pass |
| Is a DB transaction held across IAM? | NO |
| Does a crash before completion lose the message? | NO; lease expiry permits retry, subject to the existing retry/terminal eligibility rules |
| Can a stale token overwrite a replacement owner? | NO; all completion paths are fenced |
| Can remote success + local crash cause redelivery? | YES; same CommandId/EventId |
| Is exactly-once delivery guaranteed? | NO |
| Is IAM idempotency still required? | YES |
| Is there a migration? | YES; only the two nullable claim/lease columns |
| Was IAM or Billing source modified? | NO |

## Deployment and remaining limitations

Stop/disable and drain all OLD dispatchers → apply migration → deploy claim-aware workers
with validated settings → enable dispatch. Mixed-version deployment is NOT safe.
See [schema decisions](PLATFORM_TENANT_SCHEMA_DECISIONS.md) for the approved extension boundary.

- At-least-once delivery remains. Token replacement fences database writes, not remote
  execution. Clocks must be synchronized; arbitrary pauses/clock skew/uncertain remote
  outcomes may outlast the lease and lead to redelivery. No lease renewal or exactly-once claim.
- NOT_VERIFIED: real process kill/restart, real IAM server/network fault injection, production
  load/index performance, production migration/rollout and mixed-version operation.
  Crash tests deliberately abandon a durable claim and use fresh scopes/controlled time.
- Existing status/occurred_at index was inspected and retained. No performance redesign
  or new index is authorized or needed for the tested correctness guarantee.
- SQLite fallback is for ordinary characterization only; it does not establish multi-instance
  exclusivity. The production guarantee is the Npgsql path tested here.
- Separate PT-Fix 4B architecture questions remain open; neither those fields nor paid-future
  business rules were changed. All prior regression scenarios remain in the PostgreSQL suite.

## PT-Fix 6B file inventory

All paths below are within `services/platform-tenant-service/`; pre-existing unrelated edits are preserved.

- Domain: `Entities/OutboxMessage.cs`.
- Application: `Abstractions/IOutboxMessageRepository.cs`.
- Infrastructure: `DependencyInjection.cs`, `Identity/IamIntegrationOptions.cs`,
  `Identity/IamOutboxDispatcher.cs`, `Persistence/Repositories/OutboxMessageRepository.cs`,
  `Persistence/Configurations/OutboxMessageConfiguration.cs`,
  `Persistence/Migrations/20261003132802_AddOutboxClaimLease.cs`, its `.Designer.cs`,
  and `PlatformTenantDbContextModelSnapshot.cs`.
- API: `appsettings.json` (lease configuration only).
- Unit tests: `DependencyInjectionTests.cs`, `IamOutboxDispatcherTests.cs`.
- Integration tests: `ContractAuditTests.cs`, `TenantActivationApiTests.cs`,
  `OutboxPersistenceCharacterizationTests.cs`, `PostgreSqlQueryTests.cs`,
  `PostgreSqlPhysicalSchemaTests.cs`, `PostgreSqlOutboxClaimTests.cs`, `PostgreSqlTestDatabase.cs`.
- Documentation: `README.md`, `PLATFORM_TENANT_SCHEMA_DECISIONS.md`, `POSTGRESQL_VERIFICATION.md`.

---

# PT-Fix 5 — historical PostgreSQL verification (before PT-Fix 6B)

The following is the preserved historical baseline, not the current Outbox claiming result.

Verification date: 2026-10-03 (Asia/Bangkok). This report covers PlatformTenant only.
No IAM/Billing code, runtime business rules, EF mappings, snapshots or migrations were changed.

## Environment and safety

- Actual server: PostgreSQL 18.1, x86_64 Windows.
- Database: `platform_tenant_db_test`, explicitly authorized LOCAL/TEST.
- Connection comes only from `ConnectionStrings__DefaultConnection`; credentials are not logged or stored.
- Public schema was inspected read-only, including actual PostgreSQL catalogs and migration history.
- Mutating tests use a fresh randomly named `ptfix5_<guid>` schema in the same test database,
  applying the existing six migrations there. Each factory only drops the exact schema it created.
  No public data cleanup, TRUNCATE, DROP DATABASE or adoption of existing schemas occurs.
- These are genuine Npgsql/PostgreSQL tests, not SQLite tests relabeled as PostgreSQL.
  SQLite coverage remains unchanged and runs separately.
- Test classes share a nonparallel collection to avoid unrelated schema DDL racing catalog inspection.
  Concurrency scenarios themselves use separate simultaneous connections and a barrier at the contested SQL lock.

## Migrations and physical schema

The public database contains exactly these six applied PlatformTenant migrations; no pending migration:

1. `20260930170109_AddPlatformPlanCatalog`
2. `20260930181939_AddAssociationRegistrationWorkflow`
3. `20260930184932_AddTenantOnboardingCore`
4. `20261001064202_AddTenantActivationIntegration`
5. `20261001072035_AddTenantOperationsAndSupport`
6. `20261001125133_AddSubscriptionLifecycle`

The already-current public schema was not migrated again. The test-owned schemas exercise actual
migration application, not SQL generation alone. No migration file was created or changed.

Physical audit compares every mapped column/type/nullability, PK, FK/delete action, mapped index
and normalized filter expression against actual PostgreSQL metadata. The result is 24 owned tables
(25 including the infrastructure-only `__EFMigrationsHistory`), 24 business PKs and 25 internal FKs.
All 25 FKs use RESTRICT. No public foreign tables or external-schema FK targets were found.

Owned tables verified:

```text
tenants, tenant_profiles, tenant_branding, tenant_settings
platform_plans, plan_versions, feature_definitions, plan_version_features
quota_definitions, plan_version_quotas
tenant_subscriptions, tenant_feature_overrides, tenant_quota_overrides
tenant_status_history, tenant_usage_snapshots
support_requests, support_access_grants
inbox_messages, outbox_messages
association_registrations, association_registration_documents
association_registration_information_requests, association_registration_history
```

Important physical types verified:

| Columns | Actual PostgreSQL type |
|---|---|
| Mapped UUID identifiers | uuid |
| Mapped timestamps | timestamp with time zone |
| plan_versions.price_amount | numeric(18,2) |
| Quota limits and usage values | numeric(20,4) |
| plan_versions.currency | character(3) |
| Version concurrency tokens | bigint |
| Inbox/Outbox payload | jsonb |
| tenant_subscriptions.operation | character varying(30) |
| tenant_subscriptions.cancel_at_period_end | boolean |
| tenant_subscriptions.cancellation_reason | character varying(2000) |
| tenant_subscriptions.cancelled_at; outbox_messages.next_attempt_at | timestamp with time zone |

All five PT-Fix 4B fields are **IMPLEMENTATION_EXTENSION_PRESENT**, not newly approved Database Design.
Architecture/database-document synchronization remains pending; see [schema decisions](PLATFORM_TENANT_SCHEMA_DECISIONS.md).

Unique indexes verified include catalog codes, `(plan_id, version_no)`, tenant code,
`(tenant_id, setting_key)`, Inbox/Outbox event PKs, and these actual partial indexes:

| Index | Actual predicate (normalized) |
|---|---|
| ux_association_registrations_approved_tenant_id | approved_tenant_id IS NOT NULL |
| ux_association_registration_information_requests_one_open | status = 'OPEN' |
| ux_tenant_subscriptions_invoice | billing_invoice_id IS NOT NULL |
| ux_tenant_subscriptions_pending | status = 'PENDING_PAYMENT' |

PostgreSQL truncates the explicit long information-request listing index name to
`ix_association_registration_information_requests_registration_s` (63 ASCII characters).
The index exists with the intended columns; this is recorded, not renamed or treated as missing.

## Executed verification matrix

| Area | Evidence / expected outcome |
|---|---|
| PlanVersion concurrency | Two HTTP successor creates reach real FOR UPDATE; one 201, one 409; one successor, predecessor ends exactly at successor start |
| PlanVersion rollback | Real FK failure during successor persistence rolls back predecessor close; no partial successor |
| Approval concurrency | Two HTTP approvals return the same tenant; one tenant/profile/initial term/initial tenant history, one approval history transition, one invoice and one Prepare outbox |
| Approval rollback | Controlled failure after SaveChanges, before commit; registration remains UNDER_REVIEW and all aggregate/outbox writes roll back |
| Inbox/payment | Concurrent same EventId is idempotent; same invoice/distinct events does not duplicate tenant history; different invoice conflicts; changed semantic payload for same EventId conflicts |
| JSONB normalization | EF-persisted versioned Inbox/Outbox payload survives fresh reload; reordered/whitespace-varied payment payload does not create a false conflict |
| Pending subscription | Concurrent HTTP renew/change-plan: one 201, one 409; direct persistence bypass also rejected by PostgreSQL unique index |
| Feature / quota override | Both calls reach tenant FOR UPDATE; one overlapping creation commits, one conflicts; only one row persists |
| Lifecycle | Historical suspend/start-closing scenario retired. Closing/reopen guards are covered by focused API tests; concurrent real PostgreSQL lifecycle verification remains NOT_VERIFIED for the revised flow. |
| Optimistic concurrency | Stale registration context throws DbUpdateConcurrencyException wrapped as ConflictException; API handler maps conflict to 409 |
| Tenant code | Controlled duplicate code rejected by physical unique constraint; generator collision/retry path NOT_VERIFIED (generator not modified) |
| TenantSetting | Concurrent preference updates create one BOOLEAN setting; direct duplicate key rejected by PostgreSQL; effective flags match saved preference |
| Support/export | Existing support/grant/export/lifecycle smoke executes on PostgreSQL |
| Subscription lifecycle | Fresh reload preserves explicit CANCELLED vs natural EXPIRED, reason, operation, pending cancellation and paid future readiness |
| Late cancellation | CancelledAt stays planned EndsAt while UpdatedAt is the later worker time |
| Outbox transient | FAILED/date survives scope change; not picked before due time; picked when due and below limit |
| Outbox terminal | ROLE_ALREADY_ASSIGNED persists FAILED/null; fresh scope with higher limit still excludes it |
| Outbox exhausted | FAILED/date retained at limit; raising limit allows selection only when due |
| CLOSED tenant | Paid future and scheduled-cancel terms are skipped by worker; tenant never becomes operational |

FOR UPDATE evidence is collected by a test-only EF command interceptor **after** PostgreSQL executes
the commands; tests also synchronize both contenders before executing the contested lock.
No connection strings, SQL parameter values or real payloads are recorded.

## Outbox multi-instance caveat

**MULTI_INSTANCE_DUPLICATE_DELIVERY_POSSIBLE** is reproduced: two independent scopes can both
select the same due EventId. The query has no FOR UPDATE SKIP LOCKED, claim token, lease or equivalent.
The characterization test passes because it asserts this limitation; it is **not** a claim that
exclusive claiming passed. NextAttemptAt does not provide exclusivity. At-least-once downstream
idempotency is still required. No dispatcher/worker redesign was made.

## Query sanity and cross-database boundary

Executed registration, tenant, subscription and support page SQL contains LIMIT/OFFSET.
The existing plan-list endpoint is an unpaged array: its executed SQL has no LIMIT. It is not
reported as server-side pagination PASS; no new paging API or refactor was introduced.
Read query source uses AsNoTracking in the inspected repositories.

Source audit finds only the PlatformTenant default connection / design-time factory for database
access; IAM integration is through its client boundary, not another database. All inspected FKs
target owned tables in public. External account IDs and BillingInvoiceId have no external-database FK.

## Reproduction

Configure the environment connection through the local secret mechanism; never paste it into source.
The PostgreSQL fixture refuses any database other than the explicitly authorized `platform_tenant_db_test`.
It requires CREATE SCHEMA privileges for test isolation; it does not drop/recreate the database.

```powershell
dotnet restore services/platform-tenant-service/BizConnect.PlatformTenant.sln
dotnet build services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-restore
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-build --filter "Category!=PostgreSql"
if ([string]::IsNullOrWhiteSpace($env:ConnectionStrings__DefaultConnection)) { throw "PostgreSQL verification connection is missing" }
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/BizConnect.PlatformTenant.IntegrationTests.csproj --no-build --filter "Category=PostgreSql"
dotnet format services/platform-tenant-service/BizConnect.PlatformTenant.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --startup-project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --context PlatformTenantDbContext --no-build
```

Without a connection, PostgreSQL-specific facts are explicitly skipped, never reported as PostgreSQL PASS.
CI/release verification must require the environment and actually run the PostgreSql category.

## Remaining decisions and limits

- Architecture approval of the five implementation extensions and paid-future representation remains open.
- Outbox exclusive multi-instance claiming is absent; downstream idempotency remains mandatory.
- Tenant-code uniqueness is verified; randomized generator retry is NOT_VERIFIED.
- These bounded concurrency scenarios are not a load test, real process-crash recovery test,
  real IAM/Billing integration, or object-storage verification.
- Test harness fixes only: PostgreSQL JSONB cast for the normalization fixture, PostgreSQL
  identifier truncation in catalog comparison, string-enum HTTP request serialization, and
  serialization of test-schema DDL versus metadata audits. No runtime correctness fix was needed.

## Final verification run

| Check | Final result |
|---|---|
| Restore | PASS |
| Build | PASS — 0 warnings, 0 errors |
| Unit tests | PASS — 173/173, 0 failed, 0 skipped |
| Regular integration tests (Category!=PostgreSql) | PASS — 105/105, 0 failed, 0 skipped |
| PostgreSQL-specific tests (Category=PostgreSql) | PASS — 24/24, 0 failed, 0 skipped |
| dotnet format --verify-no-changes | PASS |
| EF has-pending-model-changes | PASS — no changes since last migration |
| Runtime source hash comparison before/after PT-Fix 5 | Unchanged, including EF mapping and migration/snapshot files |
| Final cleanup inspection | 0 ptfix5 test schemas remain; public still has 24 owned tables plus migration history |

All areas in the executed matrix passed their stated assertions. This does not override
the explicit NOT_VERIFIED generator-retry case or the reproduced multi-instance Outbox limitation.
Temporary synthetic test schemas/data were removed; they can be recreated by rerunning the suite.
Existing public data was not deleted. No production data was read for payload tests.

Files added: this report; PostgreSqlTestDatabase.cs; PostgreSqlPhysicalSchemaTests.cs;
PostgreSqlCharacterizationTests.cs; PostgreSqlConcurrencyTests.cs; PostgreSqlQueryTests.cs.
Files extended: README.md; PlatformTenantWebApplicationFactory.cs; SubscriptionApiTests.cs
(provider-specific JSONB cast in test setup); AssociationRegistrationApiTests.cs
(assert the underlying optimistic concurrency exception). Existing changes from earlier phases were preserved.
