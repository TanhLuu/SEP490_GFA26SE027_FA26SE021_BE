# TenantCode collision/retry verification

Date: 2026-10-04 (Asia/Bangkok). Scope: Platform & Tenant Service only.
Real database: authorized LOCAL/TEST `platform_tenant_db_test`, PostgreSQL fixture.
No credentials are stored here. Tests only mutate their own random test schemas.

## Inspection and characterization BEFORE the fix

Production generation was in `TenantRepository.GenerateUniqueTenantIdentityAsync`:
`Guid.NewGuid()` plus the existing domain `TenantCodeGenerator.Generate` algorithm.
It prefers ShortName, otherwise LegalName, normalizes FormD, removes combining marks,
keeps uppercase ASCII letters/digits and collapses other characters to separators.
Empty normalized names use TENANT. The base is truncated to at most 41 characters;
the suffix is the first eight uppercase hex characters of the tenant ID (N format),
joined with a hyphen, for at most 50 characters. There is no database sequence.

The old implementation already tried up to FIVE generated identities when `AnyAsync`
found an existing code. However, this pre-check was not atomic with INSERT. There was
no index-specific PostgreSQL classification or retry after SaveChanges failed:
all DbUpdateException errors became a generic approval ConflictException / HTTP 409.
The entire transaction rolled back, but the losing caller did not get a regenerated code.

The static generator was not injectable. A small `ITenantIdentityGenerator` adapter was
introduced first, with the default implementation using exactly the same GUID/domain
algorithm. No retry behavior was changed for the baseline characterization run.

Executed baseline: **2/2 real PostgreSQL characterization tests PASS**:

1. Existing code detected by pre-check → second code generated → HTTP 200.
2. Two distinct UNDER_REVIEW registrations, separate HTTP approval requests, both given
   code COLLISION. A SaveChanges barrier lets BOTH finish the pre-check before either
   inserts. Result: one HTTP 200, one generic HTTP 409, exactly two generator calls,
   real `23505 / ux_tenants_tenant_code`, one committed approval, no partial loser data.

The second baseline test was named
`ConcurrentCollision_BeforeFix_IsGenericConflictWithoutRetry`. After the observed race
was fixed, that test was changed to require both approvals to succeed with distinct codes;
it is not retained as an assertion that the old bug should still occur.

This is an implementation robustness gap in an existing generated identifier, not a new
business policy. The fix adds bounded recovery for that exact race without changing schema.

## Implementation AFTER the fix

- Algorithm unchanged. The injectable default adapter creates the GUID and calls the
  unchanged domain generator; the test fixture can supply a deterministic implementation.
- **Five generation attempts TOTAL** per approval (initial attempt + at most four retries).
  Pre-check collisions and insert-time collisions share that one budget, not nested 5×5 loops.
- Retry a persistence failure only when DbUpdateException.InnerException is PostgresException
  with ALL of: SqlState=`23505`, TableName=`tenants`, ConstraintName=`ux_tenants_tenant_code`.
- Other unique constraints, FK failures, concurrency failures and arbitrary DB errors do not
  enter TenantCode retry. Existing exception mapping for those failures is retained.
- Each attempt creates a NEW DbContext from the configured options and a NEW transaction.
  It reloads/locks the registration with PostgreSQL FOR UPDATE and rechecks existing approval
  invariants. If already approved by another caller, it returns the existing approval.
- On a failed attempt, the ENTIRE transaction is rolled back with CancellationToken.None,
  then disposed. The context/mutated entity graph is disposed before the next attempt.
  No invalid continuation of an aborted transaction, arbitrary detach, or ChangeTracker.Clear
  is used. No savepoint correctness assumption is required.
- Approval writes remain one atomic unit: registration/history, tenant/history, profile,
  initial subscription, invoice-request outbox and IAM Prepare outbox. No remote call is
  added. Existing approval timing, subscription semantics and Outbox delivery are unchanged.
- Exhaustion returns stable ConflictException / HTTP 409:
  `A unique TenantCode could not be generated after 5 attempts.`
  Cancellation is observed before every attempt and passed through the DB operations.

## Real PostgreSQL test matrix

Tests are in `PostgreSqlTenantCodeTests`; assertions reload state from a fresh scope.

| Scenario | Executed result |
|---|---|
| A: existing code collision | PASS: two generator calls, success, one new approval |
| A2: competitor commits AFTER pre-check | PASS: actual 23505, new context/transaction and code, success on second attempt |
| B: two concurrent approvals collide | PASS: one unique violation, three total generator calls, both HTTP 200, two distinct final codes; replay creates nothing extra |
| C1: every pre-check collides | PASS: exactly five calls, HTTP 409, no approval writes |
| C2: every INSERT collides | PASS: exactly five actual 23505 failures in five distinct contexts/transactions, HTTP 409, no partial approval |
| C3: mixed pre-check and INSERT collisions | PASS: one pre-check collision + four DB collisions; total remains five, rollback |
| D1: subscription pending unique violation | PASS: real 23505 / ux_tenant_subscriptions_pending, one generator call, no retry, rollback |
| D2: tenant PRIMARY KEY violation | PASS: real 23505 / tenants / PK_tenants, one generator call, no retry, rollback |
| D3: FK violation | PASS: real 23503, one generator call, no retry, rollback |

Successful approvals have exactly one profile, subscription, initial tenant history and
APPROVED registration-history entry each, and exactly one invoice plus one Prepare outbox.
Failed approvals remain UNDER_REVIEW, with null ApprovedTenantId, original ReviewedAt/Version
and no APPROVED history. Profile/subscription/outbox counts confirm rollback and no orphans.

The race/exhaustion injector commits controlled competitor tenants from an independent
connection AFTER each pre-check. Those intentional competitor rows/history remain until
fixture cleanup; tests distinguish them from the failed approval's rolled-back data.
The tests do not pretend these controlled competitors are successful onboarding operations.
Unique/FK errors are produced by PostgreSQL itself, not synthesized exceptions.

## Full regression

| Check | Result |
|---|---|
| Restore | PASS |
| Build | PASS: 0 warnings, 0 errors |
| Unit tests | PASS: 184/184, 0 failed, 0 skipped |
| Regular integration tests | PASS: 105/105, 0 failed, 0 skipped |
| All PostgreSQL-specific tests | PASS: 42/42, 0 failed, 0 skipped; includes all nine TenantCode scenarios |
| dotnet format --verify-no-changes | PASS |
| EF has-pending-model-changes | PASS: no changes since last migration |
| Final physical audit and test-schema cleanup | PASS: separate read-only audit, 7 existing migrations, 24 owned tables plus history, 0 residual test schemas |

The fixture-owned synthetic schemas/data were removed and can be recreated by rerunning tests.
Existing public data was not deleted. Production migrations or data were not touched.

Commands (from repository root, secrets supplied through environment):

```powershell
dotnet restore services/platform-tenant-service/BizConnect.PlatformTenant.sln
dotnet build services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-restore
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-build --filter "Category!=PostgreSql"
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests --no-build --filter "Category=PostgreSql"
dotnet format services/platform-tenant-service/BizConnect.PlatformTenant.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --startup-project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --context PlatformTenantDbContext --no-build
```

## Changed files and migration impact

All changes are inside `services/platform-tenant-service/`:

- `src/BizConnect.PlatformTenant.Application/Abstractions/ITenantIdentityGenerator.cs` — injectable identity-generation boundary.
- `src/BizConnect.PlatformTenant.Infrastructure/Persistence/TenantIdentityGenerator.cs` — unchanged production algorithm behind that boundary.
- `src/BizConnect.PlatformTenant.Infrastructure/DependencyInjection.cs` — registers the default generator.
- `src/BizConnect.PlatformTenant.Infrastructure/Persistence/Repositories/TenantRepository.cs` — bounded, classified outer approval retry with fresh contexts/transactions.
- `tests/BizConnect.PlatformTenant.IntegrationTests/PlatformTenantWebApplicationFactory.cs` — optional test generator override.
- `tests/BizConnect.PlatformTenant.IntegrationTests/PostgreSqlTenantCodeTests.cs` — deterministic real-DB collision/error/rollback coverage.
- `tests/BizConnect.PlatformTenant.UnitTests/TenantIdentityGeneratorTests.cs` — default adapter preserves the existing algorithm.
- `TENANT_CODE_VERIFICATION.md`, `POSTGRESQL_VERIFICATION.md` — evidence and status update.

No new migration is created, and the public database is not migrated by this task. The fixture
applies the existing seven migrations only to fresh test-owned schemas. No index, EF mapping,
model snapshot or schema extension is changed. No IAM/Billing, subscription lifecycle, Outbox claiming,
authorization, feature preference, support or PlanVersion implementation is changed.
Before/after SHA-256 comparison of service files confirms only the nine files listed above
were added/changed; no pre-existing file was removed. Historical migrations, snapshot,
all mappings and the domain TenantCodeGenerator are byte-for-byte unchanged.

## Direct answers / limits

- PostgreSQL remains the final uniqueness authority: YES. AnyAsync is only a pre-check.
- TenantCode collisions have bounded retry: YES, five total generation attempts.
- All DbUpdateException errors are retried: NO; only the exact TenantCode constraint is retried.
- Collision exhaustion rolls back the entire approval transaction: YES, verified with real DB errors.
- Migration required: NO.
- NOT_VERIFIED: production load, random collision probability under production distribution,
  process-kill/network-failure recovery. Deterministic collision handling itself is now tested;
  no statistical test of randomness or new cross-service behavior is claimed.

Stop after this verification; no additional feature or schema redesign is included.
