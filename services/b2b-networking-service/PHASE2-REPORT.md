# Phase 2 implementation report

Date: 2026-10-07 (Asia/Bangkok). Scope: services/b2b-networking-service only.
Implemented Business Need, Business Need Scope, owner lifecycle and controlled
discovery. Phase 3 has not started. PostgreSQL real verification and production
IAM/projection transport dependencies remain deferred.

## Results required by the request

| # | Item | Result |
| --- | --- | --- |
| 1 | Files changed | 22 Phase-2 files in this service; manifest below. Phase-1 changes were already present and uncommitted when Phase 2 began; those unrelated baseline files are excluded from this phase's manifest. No other service or shared contracts changed. |
| 2 | New migration | Exactly one: 20261007073454_AddBusinessNeeds. Adds only BusinessNeed and BusinessNeedScope. Initial Phase-1 migration/designer remain byte-for-byte unchanged. |
| 3 | BusinessNeed mapping | Exactly 13 canonical columns: UUID BusinessNeedId PK, CompanyId, CreatedByAccountId; Title varchar(250), Description text, NeedType/Visibility varchar(40), Status varchar(20); nullable ValidFrom/ValidUntil timestamptz; CreatedAt/UpdatedAt timestamptz; Version bigint default 0, optimistic concurrency token. No direct TenantId or speculative fields. |
| 4 | BusinessNeedScope mapping | Exactly BusinessNeedId UUID, TenantId UUID, AddedAt timestamptz. Composite PK BusinessNeedId+TenantId. One required FK to BusinessNeed, Restrict deletion. |
| 5 | Final table count | 8 / 26 business tables in Npgsql model and complete migration chain; no ninth business table. Live PostgreSQL apply NOT_VERIFIED. |
| 6 | Internal FK count | Exactly 1: BusinessNeedScope.BusinessNeedId → BusinessNeed.BusinessNeedId. |
| 7 | External FK count | 0. Company/account/tenant IDs remain external references. No cross-database queries. |
| 8 | CQRS commands | CreateBusinessNeedCommand, UpdateBusinessNeedCommand, ActivateBusinessNeedCommand, PauseBusinessNeedCommand, CloseBusinessNeedCommand. All handlers in Application; scanned by the original single AddMediatR registration. |
| 9 | CQRS queries | GetBusinessNeedQuery (owner or tenant context), GetMyBusinessNeedsQuery, SearchBusinessNeedsQuery. Handlers in Application. No nested Send or handler-to-handler calls. |
| 10 | Controllers/endpoints | Owner create/update/activate/pause/close/list/detail and tenant search/detail. Both business controllers inject ISender. No DbContext/repository in controllers, no delete endpoint. OpenAPI documents canonical values, ExpectedVersion and pagination. |
| 11 | Ownership authorization | Trusted nonempty AccountId and BUSINESS_OWNER at COMPANY scope with actor CompanyId matching route. CreatedByAccountId comes from actor only. Wrong route company/role 403; missing identity 401; need belonging to another company under own route is 404. |
| 12 | Company eligibility | Every mutation requires an existing ACTIVE local CompanySearchProjection. Missing/SUSPENDED/DEACTIVATED denied. Discovery excludes inactive owner companies and requires active caller company. Historical owner reads remain available subject to owner authorization. |
| 13 | Membership/scope eligibility | Create/update scope sets and all scopes on activation require ACTIVE membership for every owner-company tenant, checked in one bounded database query. Empty IDs rejected; duplicates normalize; raw lists bounded to 100. Discovery requires current ACTIVE owner and caller memberships in the exact matching tenant. No external network call. |
| 14 | Visibility behavior | PRIVATE is owner endpoint only and never normal discovery, even for owner. ASSOCIATION_SCOPED requires at least one eligible explicit scope. Unknown values rejected. No implicit association staff private reads or mutations. |
| 15 | Cross-association | CROSS_ASSOCIATION_OPT_IN persists with at least one explicit scope; discovery still requires that exact scope and both memberships. Never global. Decision required below. |
| 16 | PUBLIC | Persists with zero or explicit scopes. Owner can read it. Other companies discover it only through an explicit eligible tenant scope; unscoped PUBLIC is undiscoverable. No anonymous/global bypass. |
| 17 | Lifecycle | Create DRAFT/Version 0. DRAFT→ACTIVE; ACTIVE→PAUSED; PAUSED→ACTIVE; DRAFT/ACTIVE/PAUSED→CLOSED. DRAFT/ACTIVE/PAUSED editable. CLOSED/EXPIRED terminal. No hard delete or automatic reopening. Close retains scopes. |
| 18 | Validity/expiry | ValidFrom < ValidUntil when both supplied; timestamps normalized to UTC. Discovery start inclusive/end exclusive at injected IClock. Activation rejects elapsed ValidUntil; future start can activate but stays hidden until effective. No read-side status updates or new expiry worker. |
| 19 | Optimistic concurrency | Mandatory nonnegative ExpectedVersion in update/lifecycle DTOs; domain checks before mutation; Version increments and EF update WHERE includes original version. Stale writes and EF/PostgreSQL serialization/deadlock conflicts map to sanitized 409. |
| 20 | Scope transaction | Need/scopes updated in one SERIALIZABLE local transaction. Keep unchanged scopes/AddedAt; explicitly remove deselected rows; add missing rows; increment parent Version. No cascade-based business deletion. |
| 21 | Outbox transaction | Five intentional B2B-owned v1 event types with a minimal local payload. Exactly one PENDING event per successful mutation, committed in same transaction as Need/scopes. Failure rolls all three back. No publisher/dispatcher, external calls or fake Published state. |
| 22 | Discovery/search/pagination | Database predicates for active status, effective window, visibility, scope, company and memberships. Keyword Title/Description, needType and optional companyId. Owner also filters status. Database count/order/offset/limit, CreatedAt descending then BusinessNeedId. Page 1/size 20 defaults; max 100. GET has no side effects. |
| 23 | Unit tests added | 8 cohesive Facts: canonical input/normalization, ownership, scope+company eligibility, private/scoped visibility, PUBLIC/opt-in control, lifecycle/terminal states, stale expected version, effective/expired window. All PASS. |
| 24 | Integration tests added | 10 cohesive Facts: trusted atomic creation, invalid/ineligible/inactive/unauthorized + forced outbox rollback, activation/membership recheck/outbox, atomic scope replacement + stale/EF token conflict, pause/close/history, historical owner reads, effective discovery/owner eligibility, scoped visibility/tenant boundaries, SQL-side search/pagination/OpenAPI, exact schema/migration audit. All PASS. |
| 25 | Final totals | 17 unit + 21 integration = 38 PASS, 0 failed, 0 skipped. Phase-2 adds 18; all 20 baseline tests retained and passing. |
| 26 | Restore/build | dotnet restore PASS; dotnet build --no-restore PASS, 0 warnings/0 errors. No packages added in Phase 2. |
| 27 | Format | dotnet format applied; --verify-no-changes --no-restore PASS, exit 0. |
| 28 | EF drift | migrations has-pending-model-changes --no-build PASS: no model changes since last migration. Npgsql model audit also passes. |
| 29 | PostgreSQL real status | POSTGRESQL_REAL_APPLY = NOT_VERIFIED; POSTGRESQL_PROJECTION_IDEMPOTENCY = NOT_VERIFIED; POSTGRESQL_BUSINESS_NEED_CONCURRENCY = NOT_VERIFIED. |
| 30 | Production auth | Unchanged fail closed/deferred: Jwt.Enabled=false and ActorContract.Verified=false by default. No header impersonation or IAM contract invention. Tests use explicitly synthetic trusted JWT mappings. |
| 31 | Projection transport | COMPANY_MEMBERSHIP_PROJECTION_TRANSPORT = DEFERRED. Existing local projections are used; no synchronous external database lookup or fabricated ingress. Inbox/source-version behavior unchanged. |
| 32 | Deferred decisions | All Phase-1 decisions preserved and four Phase-2 decisions added below. No schema expansion to bypass them. |
| 33 | Files manifest | Complete Phase-2 inventory below. PHASE1-REPORT.md remains the historical Phase-1 report. |

## Canonical schema and ownership evidence

Final inventory: CompanySearchProjection, CompanyIndustryProjection,
CompanyCapabilityProjection, CompanyMembershipProjection, InboxMessage, OutboxMessage,
BusinessNeed, BusinessNeedScope. The Npgsql audit verifies exactly eight entities,
one internal FK, zero external FKs, canonical keys/columns/types/lengths, Version
default and concurrency mapping, two migrations and no model drift. EF migration
history is tooling metadata, not a business table.

No TenantId on BusinessNeed; associations are explicitly represented by child scopes.
No Region, budget, price, currency, commercial contract/order/payment, JSON audience,
matching, MemberOffer or later-phase business entities were added. The request chooses
scopes; the server never infers all memberships as scopes.

Phase-1 migration SHA256 values before and after Phase-2 format/generation matched:

- 61FB23D9DE0FCA37DF07DF406DB87259CB8E867CB428914E7F3B4225B568A8A1
- ACC818D6B30775A8E9A3FE3FD08B55E3F3D52DE05A830F633D6B2AF044C72A0B

The shared model snapshot is updated normally for the new migration. Phase-1 Inbox,
Outbox and projection schema are unchanged.

## Atomic mutation boundary

The command authenticates exact company ownership from ICurrentActor, then enters a
dedicated scoped context's SERIALIZABLE transaction. Inside it all required company
and membership checks read the service's own projections. Create validates/normalizes
the explicit set, creates DRAFT plus children, and stages the created event. Update
loads the tracked parent/scopes, checks ExpectedVersion, validates fields/scopes and
membership, changes only editable fields, preserves retained AddedAt and stages the
updated event. Activation revalidates scope eligibility and validity; pause/close
apply their explicit transitions. Every mutation requires active owner Company.

One SaveChanges and commit persist Need, scopes and PENDING Outbox together. Removed
scope children are explicitly marked Deleted while the parent FK remains Restrict.
No BusinessNeed is removed in normal lifecycle. The in-memory DTO is returned only
after commit succeeds.

On failure the transaction rolls back and tracking clears. A database concurrency
exception, PostgreSQL serialization failure or deadlock becomes NEED_VERSION_CONFLICT
(409), without automatically retrying a user mutation. Domain stale version is also
409; invalid fields/lifecycle are 400; ownership/eligibility 403; unavailable/invisible
resources 404. Existing ProblemDetails sanitization handles unexpected 500 and
authentication challenges. No SQL/constraint name/stack is exposed.

A forced test-only Outbox insert failure proves both initial create and scope update
roll back parent, children and event. A stale HTTP update proves no state/event
overwrite. Two separately tracked SQLite snapshots exercise EF's original-version
guard. None of these establish live PostgreSQL SSI/concurrency verification.

## Locally owned producer contracts

Phase 2 intentionally defines these local event types, without editing shared
contracts or inventing transport:

| EventType | When |
| --- | --- |
| BizConnect.B2BNetworking.BusinessNeedCreated.v1 | Successful DRAFT creation |
| BizConnect.B2BNetworking.BusinessNeedUpdated.v1 | Successful fields/scope update |
| BizConnect.B2BNetworking.BusinessNeedActivated.v1 | DRAFT/PAUSED to ACTIVE |
| BizConnect.B2BNetworking.BusinessNeedPaused.v1 | ACTIVE to PAUSED |
| BizConnect.B2BNetworking.BusinessNeedClosed.v1 | Nonterminal to CLOSED |

PayloadVersion is 1. BusinessNeedChangedV1 has BusinessNeedId, CompanyId, Version,
Status, Visibility, UpdatedAt, serialized with these property names. No description,
creator account, secrets or arbitrary request object is serialized. AggregateType is
BusinessNeed, AggregateId is its UUID, OccurredAt is the committed mutation's UpdatedAt.
Rows remain PENDING: IOutboxPublisher and dispatcher are still not registered.
Consumers/dispatch/multi-instance claiming are deferred, with no contract claim
about an existing external consumer.

## API surface

| Method | Route | Use |
| --- | --- | --- |
| POST | /api/companies/{companyId}/b2b/needs | Create DRAFT; 201 with owner-detail Location |
| PUT | /api/companies/{companyId}/b2b/needs/{businessNeedId} | Update fields and desired scopes; ExpectedVersion required |
| POST | /api/companies/{companyId}/b2b/needs/{businessNeedId}/activate | Activate DRAFT/PAUSED |
| POST | /api/companies/{companyId}/b2b/needs/{businessNeedId}/pause | Pause ACTIVE |
| POST | /api/companies/{companyId}/b2b/needs/{businessNeedId}/close | Close without deletion |
| GET | /api/companies/{companyId}/b2b/needs | Owner list, including DRAFT/PAUSED/CLOSED/EXPIRED |
| GET | /api/companies/{companyId}/b2b/needs/{businessNeedId} | Owner detail |
| GET | /api/tenants/{tenantId}/b2b/needs | Eligible tenant discovery |
| GET | /api/tenants/{tenantId}/b2b/needs/{businessNeedId} | Discoverable detail; uniform 404 for missing/invisible |

Create DTO has no authoritative creator, ownership, Status or Version fields.
Update/lifecycle require nullable-with-Required ExpectedVersion, so an omitted value
does not silently become 0. Create/PUT map field input to domain details; all controllers
send through ISender. Application remains independent of ASP.NET/EF/Infrastructure.

Owner queries permit historical reads even if Company is no longer active, subject
to exact owner authorization; mutation still denies. Tenant queries verify caller
ACTIVE membership and active company and return only ACTIVE/effective non-private
needs with an explicit matching scope and eligible owner membership/company.
A caller without tenant membership gets 403 before item lookup; after caller scope
authorization, missing/invisible item detail uses the same BUSINESS_NEED_NOT_FOUND
404. No PRIVATE exception exists in normal discovery, even for the owning company.

## Verification commands

Run from this service directory:

~~~powershell
dotnet restore BizConnect.B2BNetworking.sln
dotnet build BizConnect.B2BNetworking.sln --no-restore
dotnet test BizConnect.B2BNetworking.sln --no-build --no-restore
dotnet format BizConnect.B2BNetworking.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --no-build --project src/BizConnect.B2BNetworking.Infrastructure --startup-project src/BizConnect.B2BNetworking.Infrastructure
~~~

All commands passed. Tests ran with previously approved Windows user access to avoid
the Phase-1 sandbox Event Log restriction. Tests use SQLite relational transactions,
synthetic signed tokens and an injected fixed UTC clock. A test-only model customizer
converts only BusinessNeed/BusinessNeedScope timestamps to UTC ticks for SQLite
comparisons/order; production mappings and Npgsql audit retain timestamptz.

Phase-1 tests were not removed. Its six-table model audit now isolates the six
foundation entities and selects its original migration, while a new Phase-2 audit
asserts total eight tables and one FK. Its Swagger assertion now permits the intended
Business Need POST endpoints while still checking projection mutation absence.
Remaining Phase-1 tests and canonical projections/Inbox/Outbox behavior remain intact.

## Deferred decisions

Preserved Phase 1:

- IAM_JWT_CONTRACT_DEPENDENCY
- B2B_PERMISSION_CATALOG_DEPENDENCY
- COMPANY_MEMBERSHIP_PROJECTION_TRANSPORT = DEFERRED
- COMPANY_INDUSTRY_PROJECTION_ORDERING_DECISION_REQUIRED
- COMPANY_REGION_SEARCH_PROJECTION_DECISION_REQUIRED
- CROSS_ASSOCIATION_DISCOVERY_POLICY_DEFERRED
- OUTBOX_MULTI_INSTANCE_DISPATCH_DECISION_REQUIRED

Added Phase 2:

- CROSS_ASSOCIATION_NEED_DISCOVERY_DECISION_REQUIRED: opt-in is not global visibility;
  only explicit eligible scopes work until controlled Platform/Event policy exists.
- BUSINESS_NEED_PUBLIC_DISCOVERY_DECISION_REQUIRED: PUBLIC does not bypass scopes;
  anonymous/global discovery is not enabled.
- BUSINESS_NEED_EXPIRY_MATERIALIZATION_DECISION_REQUIRED: expiry is evaluated for reads;
  no polling worker, scheduler or automatic persisted EXPIRED transition exists.
- ASSOCIATION_BUSINESS_NEED_MANAGEMENT_DECISION_REQUIRED: no association staff ownership,
  private access or management read permission is invented.

Real PostgreSQL apply/projection idempotency/Business Need concurrency stay NOT_VERIFIED.
No schema additions solve these deferred decisions.

## Direct answers

| Câu hỏi | Trả lời |
| --- | --- |
| Có đúng 8 business tables không? | CÓ trong Npgsql model và migration chain; apply PostgreSQL thật chưa xác minh. |
| Có đúng 1 internal FK không? | CÓ. |
| Có cross-database FK không? | KHÔNG. |
| BusinessNeed có TenantId trực tiếp không? | KHÔNG. |
| Một Need có thể scope nhiều Association không? | CÓ. |
| CreatedByAccountId có lấy từ request body không? | KHÔNG — lấy từ trusted actor. |
| BUSINESS_OWNER có thể sửa Need của Company khác không? | KHÔNG. |
| ASSOCIATION_SCOPED có yêu cầu eligible Membership không? | CÓ, mọi scope. |
| PRIVATE có xuất hiện trong normal discovery không? | KHÔNG, kể cả owner. |
| CROSS_ASSOCIATION_OPT_IN có bị coi là global visibility không? | KHÔNG. |
| PUBLIC có tự bypass controlled cross-association policy không? | KHÔNG. |
| Need hết ValidUntil có còn normal discovery không? | KHÔNG. |
| Có background expiry worker mới không? | KHÔNG. |
| Có optimistic concurrency bằng Version không? | CÓ. |
| Stale update có overwrite dữ liệu mới không? | KHÔNG. |
| Close có hard-delete BusinessNeed không? | KHÔNG. |
| BusinessNeed + Scope update có atomic không? | CÓ, cùng cả Outbox. |
| Có query company_membership_db không? | KHÔNG. |
| Có tạo TradeOpportunity/Connection/Message/Meeting không? | KHÔNG. |
| Có triển khai AI matching chưa? | KHÔNG. |
| Existing Phase-1 tests có tiếp tục PASS không? | CÓ — cả 20 baseline tests. |

## Phase-2 changed files manifest

Paths are relative to services/b2b-networking-service:

- `PHASE2-REPORT.md`
- `README.md`
- `src/BizConnect.B2BNetworking.API/BusinessNeedOpenApi.cs`
- `src/BizConnect.B2BNetworking.API/Controllers/BusinessNeedsController.cs`
- `src/BizConnect.B2BNetworking.API/Program.cs`
- `src/BizConnect.B2BNetworking.Application/BusinessNeeds/Abstractions.cs`
- `src/BizConnect.B2BNetworking.Application/BusinessNeeds/Commands.cs`
- `src/BizConnect.B2BNetworking.Application/BusinessNeeds/Queries.cs`
- `src/BizConnect.B2BNetworking.Application/DependencyInjection.cs`
- `src/BizConnect.B2BNetworking.Domain/BusinessNeed.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/DependencyInjection.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/B2BNetworkingDbContext.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/BusinessNeedModel.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/BusinessNeedRepository.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/BusinessNeedUnitOfWork.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007073454_AddBusinessNeeds.Designer.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007073454_AddBusinessNeeds.cs`
- `src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/B2BNetworkingDbContextModelSnapshot.cs`
- `tests/BizConnect.B2BNetworking.IntegrationTests/BusinessNeedTests.cs`
- `tests/BizConnect.B2BNetworking.IntegrationTests/FoundationFactory.cs`
- `tests/BizConnect.B2BNetworking.IntegrationTests/FoundationTests.cs`
- `tests/BizConnect.B2BNetworking.UnitTests/BusinessNeedTests.cs`

PHASE 2 complete. Work stops here; Phase 3 is not started.
