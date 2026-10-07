# Phase 1 implementation report

Date: 2026-10-07 (Asia/Bangkok). Scope: services/b2b-networking-service only.
Phase 1 implementation and the required checks are complete. Production readiness
still depends on absent IAM/producer contracts and real PostgreSQL verification.
No Phase 2 work was started.

## Inspection evidence

No AGENTS.md or Directory.Packages.props was present in this checkout. Packages use
explicit per-project versions under the existing net8.0 Directory.Build.props.
B2B, IAM, Platform/Tenant, Company/Membership and Community/Event were skeletons:
empty business layers/contexts, system info, liveness and two foundational tests.
contracts/api/README.md and contracts/events/README.md explicitly reserve space for
future contracts. No producer event, JWT issuance/claim implementation, IAM permission
catalog, MediatR convention or reliable outbox transport existed to reuse.

Therefore the code does not claim an authoritative JWT/event contract. Authentication
requires explicit trusted configuration and is disabled by default; projection
production ingress and outbox publishing remain unregistered.

## Required implementation and quality results

| # | Item | Result |
| --- | --- | --- |
| 1 | Project structure | Existing solution, API/Application/Domain/Infrastructure and UnitTests/IntegrationTests retained; no solution/project restructuring. |
| 2 | Packages | MediatR 12.5.0; JwtBearer 8.0.11; EF Design 8.0.11 (PrivateAssets all); EF Relational 8.0.11; Extensions.Diagnostics.HealthChecks 8.0.11; test-only EF Sqlite 8.0.11. Existing EF Core 8.0.11, Npgsql 8.0.8, Swashbuckle 6.6.2 and xUnit conventions retained. |
| 3 | CQRS/MediatR | One AddMediatR call scans Application. Two query handlers and four projection command handlers. CompaniesController injects ISender. |
| 4 | Dependency direction | API composes Application + Infrastructure; Infrastructure references Application + Domain; Application references Domain; Domain has no framework/package dependencies. No other-service project references. |
| 5 | JWT/current actor | Strict issuer/audience/signature/lifetime validation when enabled. No guessed claim names. Configured verified mappings read only an authenticated ClaimsPrincipal. Account/company UUID validation; ambiguous identity claims denied; no identity headers/body. IAM_JWT_CONTRACT_DEPENDENCY remains. |
| 6 | Authorization | BUSINESS_OWNER @ COMPANY requires ACTIVE membership in route tenant. Missing identity 401; no eligible membership 403. Association admin/custom tenant staff fail closed with B2B_PERMISSION_CATALOG_DEPENDENCY until IAM defines permission/scoped-role contract. No invented roles/permissions. |
| 7 | DbContext/configuration | B2BNetworkingDbContext + ProjectionModel map PostgreSQL canonical types/keys/indexes/lengths/defaults. Runtime rejects any database name other than b2b_networking_db. Own-db readiness only. |
| 8 | Migration | Exactly one business migration: 20261007071147_InitialB2BNetworkingFoundation; designer and model snapshot generated with the installed dotnet-ef 9.0.7 against EF runtime 8.0.11. |
| 9 | Tables | Exactly six business tables: CompanySearchProjection, CompanyIndustryProjection, CompanyCapabilityProjection, CompanyMembershipProjection, InboxMessage, OutboxMessage. Standard EF migration history is tooling metadata. |
| 10 | Internal FK count | 0, checked on Npgsql model and migration CreateTable operations. |
| 11 | External FK count | 0; no external navigations, database joins or direct external database queries. |
| 12 | CompanySearchProjection | CompanyId PK; required DisplayName varchar(255), ProfileVisibility varchar(40), Status varchar(20), SourceVersion bigint, UpdatedAt timestamptz; nullable Description text and LogoObjectKey varchar(500). Canonical ACTIVE/SUSPENDED/DEACTIVATED validated. |
| 13 | CompanyIndustryProjection | Composite CompanyId/IndustryId PK, IndustryName varchar(200), IsPrimary boolean. No version or FK. Atomic replace, bounded to 100 distinct industry IDs. |
| 14 | CompanyCapabilityProjection | CapabilityId PK, CompanyId, Name varchar(200), Description text, VisibilityLevel varchar(40), Status varchar(20), SourceVersion bigint, UpdatedAt timestamptz. CompanyId/Status indexes. Private/unapproved contents redacted; versioned archived marker prevents stale resurrection. |
| 15 | CompanyMembershipProjection | MembershipId PK, TenantId, CompanyId, nullable TierId, Status varchar(30), SourceVersion bigint, UpdatedAt timestamptz. TenantId/CompanyId indexes. No fee/payment/CRM copy. Only ACTIVE grants local eligibility. |
| 16 | SourceVersion | Source owns version. Higher applies; equal/lower ignored. Domain Apply methods enforce this for all three versioned projections. |
| 17 | Inbox/idempotency | EventId PK guard, canonical envelope/jsonb/UTC fields, PENDING/PROCESSED/FAILED schema. Synchronous processing atomically inserts + mutates + marks PROCESSED; duplicate returns Duplicate. Rollback and redelivery on failure; bounded PostgreSQL conflict retries. Exact transaction boundary below. |
| 18 | Outbox | Canonical persistence plus staged Add, pending/failed bounded reads, mark-published and mark-failed, retry count and safe error code. No production events, dispatcher, publisher, lease columns or fake transport. |
| 19 | Production transport | COMPANY_MEMBERSHIP_PROJECTION_TRANSPORT = DEFERRED. Commands are trusted internal use cases, not exposed mutations. Tests invoke ISender directly with synthetic envelopes. Outbox transport is also deferred. |
| 20 | Directory endpoints | GET /api/tenants/{tenantId}/b2b/companies and GET /api/tenants/{tenantId}/b2b/companies/{companyId}. Both use ISender; no public write endpoints. |
| 21 | Visibility | Caller and target ACTIVE memberships in same tenant; ACTIVE companies only; PUBLIC and eligible MEMBERS_ONLY; owning company can see own PRIVATE/CONNECTED_ONLY; other-company CONNECTED_ONLY denied; unknown values denied. Same capability visibility in keyword/ID filtering and response. Invisible details 404. |
| 22 | Pagination/filtering | page=1/pageSize=20 defaults, max 100, negative/zero/overflow rejected. Keyword/industry/capability filters, count, stable DisplayName+CompanyId ordering and page slice database-side. Bounded page enrichment only. No region/AI/ranking/cursor. |
| 23 | ProblemDetails | Central mapping of RequestFailure statuses, including 400/401/403/404/409/503; sanitized unexpected 500. Bearer challenges/status pages also emit ProblemDetails. Safe application code/trace ID; no SQL, secrets, stack or payload in responses. |
| 24 | Health/readiness | /health is independent process liveness; /health/ready checks only own-db connectivity and returns 503 if unavailable. No IAM/Company calls. Development Swagger has JWT Bearer and only read-only discovery. |
| 25 | Unit tests | 8 new cohesive Facts; all PASS. Original DI test retained: 9 total unit tests. |
| 26 | Integration tests | 10 new cohesive Facts; all PASS. Original health test retained and extended with unavailable-db readiness: 11 total integration tests. |
| 27 | Total tests | 18 new + 2 retained = 20; 20 PASS, 0 failed, 0 skipped. |
| 28 | Restore/build | dotnet restore PASS; dotnet build --no-restore PASS, 0 warnings, 0 errors. Explicit EF Relational pin resolves the 8.0.8/8.0.11 transitive assembly conflict within B2B only. |
| 29 | Format | dotnet format applied; dotnet format --verify-no-changes --no-restore PASS (exit 0). |
| 30 | EF model drift | dotnet ef migrations has-pending-model-changes --no-build PASS: no changes since last migration. Npgsql model/migration audit also passes. |
| 31 | PostgreSQL real verification | POSTGRESQL_REAL_APPLY = NOT_VERIFIED; POSTGRESQL_PROJECTION_IDEMPOTENCY = NOT_VERIFIED. SQLite results do not establish PostgreSQL apply, concurrency or transport correctness. |
| 32 | Deferred decisions | All decisions listed below; no schema extension attempts to close them. |
| 33 | Files changed | Complete inventory below; all changes remain inside services/b2b-networking-service. |

## Exact transaction and concurrency boundary

The trusted command must use a dedicated scoped context without pending changes or
an existing transaction. Processor opens SERIALIZABLE, checks committed Inbox EventId,
inserts PENDING Inbox and saves to acquire the PK guard, invokes the projection
repository, sets PROCESSED/ProcessedAt, saves and commits. Industry deletion save and
insertion are part of this same transaction. There is no separately durable PENDING
queue or failure worker in this implementation.

Any ordinary failure rolls back both Inbox and projection and clears tracking.
The future source transport must redeliver. PostgreSQL serialization, deadlock and
unique violations trigger rollback/disposal, tracking clear and a committed Inbox
lookup; an existing EventId returns Duplicate, otherwise the whole transaction is
retried, up to three attempts. Exhaustion returns a sanitized concurrency 409.
SourceVersion checks are repeated on each fresh retry, avoiding stale semantic
overwrites. Sequential duplicate/stale behavior and rollback were exercised with
SQLite; PostgreSQL concurrent transaction semantics remain explicitly NOT_VERIFIED.

An industry command replaces an entire bounded set atomically but cannot decide
which different event is newest. Inbox deduplicates EventId, not industry set order.
No additional industry SourceVersion column, company-version coupling or invented
producer protocol was added.

Outbox Add stages data for a caller-owned business transaction. Reads/mark methods
provide a future transport boundary, not a multi-instance dispatch guarantee.
No IOutboxPublisher implementation or hosted dispatcher is registered. Test outbox
events are synthetic; production projection handlers emit none.

## Test coverage and limits

Unit coverage: missing trusted identity, higher company version, equal/stale company,
equal/stale capability and archive state, membership scope/eligibility and association
denial, fail-closed visibility, pagination bounds/overflow, handler inbox delegation.

Integration coverage: boot/health/readiness/Swagger, rejected unsigned context and
invalid issuer/audience/signature/expiration/missing account, atomic company+Inbox,
duplicate EventId, newer/equal/stale projection, capability redaction + membership
versions + industry replacement + outbox state, SQL-side filtering/pagination,
tenant/profile/capability visibility, exact Npgsql six-table model/migration/no drift,
rollback/redelivery and sanitized 400/500 ProblemDetails.

Synthetic test contracts are isolated in test files. SQLite executes real relational
transactions and HTTP requests; Npgsql audit generates migration SQL without a live
database. The sandbox first denied Windows Event Log access during ASP.NET test-host
startup. The required test command was rerun with user-approved unrestricted access
and all tests passed. No production code workaround for that environment was added.

## Deferred decisions

| Decision | Status/reason |
| --- | --- |
| IAM_JWT_CONTRACT_DEPENDENCY | IAM has no token issuer or scoped claim contract. Default Jwt.Enabled=false and ActorContract.Verified=false; no production mapping is claimed. |
| B2B_PERMISSION_CATALOG_DEPENDENCY | No IAM catalog exists. Association/admin/custom TENANT authorization denied until a real permission and scope contract exists. |
| COMPANY_MEMBERSHIP_PROJECTION_TRANSPORT | DEFERRED; contracts directories and producer service are skeletons. No public ingress, broker or fabricated production event. |
| COMPANY_INDUSTRY_PROJECTION_ORDERING_DECISION_REQUIRED | Industry schema lacks SourceVersion; only atomic bounded replace and EventId deduplication are possible. |
| COMPANY_REGION_SEARCH_PROJECTION_DECISION_REQUIRED | No canonical region field; no region filter implemented. |
| CROSS_ASSOCIATION_DISCOVERY_POLICY_DEFERRED | Same-tenant active membership remains mandatory even for PUBLIC. |
| OUTBOX_MULTI_INSTANCE_DISPATCH_DECISION_REQUIRED | No transport, lease/claim columns or agreed multi-instance dispatch protocol; no dispatcher enabled. |
| POSTGRESQL_REAL_APPLY | NOT_VERIFIED. |
| POSTGRESQL_PROJECTION_IDEMPOTENCY | NOT_VERIFIED on real PostgreSQL. |

Local visibility literals PUBLIC/MEMBERS_ONLY/PRIVATE/CONNECTED_ONLY and membership
ACTIVE are policy inputs, not invented producer contracts. A future adapter must
verify/map authoritative source semantics before production ingress is enabled.
Unknown source visibility denies access and private capability descriptions/names
are never retained without an authoritative producer grant.

## Direct answers

| Câu hỏi | Trả lời |
| --- | --- |
| CQRS + MediatR có được dùng ngay từ Phase 1 không? | CÓ. |
| Business controllers có dùng ISender không? | CÓ — CompaniesController. |
| Commands/Queries/Handlers có nằm Application không? | CÓ. |
| Application có phụ thuộc ASP.NET/Infrastructure không? | KHÔNG. |
| B2B có query trực tiếp company_membership_db không? | KHÔNG. |
| Projection có phải Company source of truth không? | KHÔNG. |
| B2B có ghi ngược Company master không? | KHÔNG. |
| Có tạo Company/Product/Capability master trong B2B không? | KHÔNG. |
| Có tạo MemberOffer trong B2B không? | KHÔNG. |
| Duplicate Inbox EventId có apply projection hai lần không? | KHÔNG; sequential integration test PASS, PostgreSQL concurrency chưa xác minh. |
| Stale SourceVersion có overwrite dữ liệu mới không? | KHÔNG. |
| CONNECTED_ONLY có bị giả định connected khi chưa có Connection table không? | KHÔNG. |
| Có cross-database FK không? | KHÔNG. |
| Có đúng 6 business tables sau Phase 1 không? | CÓ trong Npgsql model và migration; chưa apply PostgreSQL thật. |
| Có BusinessNeed/Connection/Message/Meeting table chưa? | KHÔNG. |
| Production projection transport có bị fake nếu contract chưa tồn tại không? | KHÔNG — DEFERRED. |

## File inventory

Paths are relative to this service:

- `PHASE1-REPORT.md`
- `README.md`
- `src/BizConnect.B2BNetworking.API/BizConnect.B2BNetworking.API.csproj`
- `src/BizConnect.B2BNetworking.API/Controllers/CompaniesController.cs`
- `src/BizConnect.B2BNetworking.API/Errors/ApiExceptionHandler.cs`
- `src/BizConnect.B2BNetworking.API/Program.cs`
- `src/BizConnect.B2BNetworking.API/Security/AuthenticationSetup.cs`
- `src/BizConnect.B2BNetworking.API/appsettings.json`
- `src/BizConnect.B2BNetworking.Application/Abstractions.cs`
- `src/BizConnect.B2BNetworking.Application/BizConnect.B2BNetworking.Application.csproj`
- `src/BizConnect.B2BNetworking.Application/DependencyInjection.cs`
- `src/BizConnect.B2BNetworking.Application/Discovery.cs`
- `src/BizConnect.B2BNetworking.Application/ProjectionCommands.cs`
- `src/BizConnect.B2BNetworking.Domain/Messages.cs`
- `src/BizConnect.B2BNetworking.Domain/Projections.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/BizConnect.B2BNetworking.Infrastructure.csproj`
- `src/BizConnect.B2BNetworking.Infrastructure/DependencyInjection.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/B2BNetworkingDbContext.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/CompanyDirectoryRepository.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/DatabaseReadinessCheck.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/DesignTimeDbContextFactory.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/IntegrationEventProcessor.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007071147_InitialB2BNetworkingFoundation.Designer.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007071147_InitialB2BNetworkingFoundation.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/B2BNetworkingDbContextModelSnapshot.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/OutboxRepository.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/ProjectionModel.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/ProjectionRepository.cs`
- `tests/BizConnect.B2BNetworking.IntegrationTests/BizConnect.B2BNetworking.IntegrationTests.csproj`
- `tests/BizConnect.B2BNetworking.IntegrationTests/FoundationFactory.cs`
- `tests/BizConnect.B2BNetworking.IntegrationTests/FoundationTests.cs`
- `tests/BizConnect.B2BNetworking.IntegrationTests/HealthTests.cs`
- `tests/BizConnect.B2BNetworking.UnitTests/FoundationTests.cs`

Only Phase 1 is implemented. Work stops here.
