# B2B Networking Service — Phases 1–2

Phase 1 provides CQRS discovery, local projections and reliable persistence foundations.
The original .NET 8 solution, four layers and two test projects are retained.
Phase 2 adds BusinessNeed, BusinessNeedScope, owner lifecycle and controlled discovery.
No Phase 3 workflows or Company/Membership master data are implemented.

## Architecture

API controllers send queries through MediatR `ISender`. Commands, queries, handlers,
actor/repository/event-processing abstractions and pagination belong to Application.
Application references only Domain and framework-independent packages. Infrastructure
implements PostgreSQL persistence and composes with Application and Domain; API composes
both. Domain has no package or service dependencies. Handlers are scanned once from
the Application assembly. There is no application-service orchestration layer.

## Database and projection ownership

Only this service writes `b2b_networking_db`. Runtime configuration rejects another
database name. No queries, project references or foreign keys access another service's
database. Account, tenant, company, membership, tier, industry and capability IDs are
external UUID references.

The initial migration, `InitialB2BNetworkingFoundation`, creates the six foundation
tables. `AddBusinessNeeds` adds only BusinessNeed and BusinessNeedScope. Current
inventory is **8 / 26 business tables**:

| Table | Key | Purpose |
| --- | --- | --- |
| CompanySearchProjection | CompanyId | Derived discovery profile |
| CompanyIndustryProjection | CompanyId + IndustryId | Derived industry set |
| CompanyCapabilityProjection | CapabilityId | Derived permitted capability data |
| CompanyMembershipProjection | MembershipId | Minimal tenant eligibility |
| InboxMessage | EventId | Integration idempotency |
| OutboxMessage | EventId | Pending outbound persistence |
| BusinessNeed | BusinessNeedId | Business-owned need and lifecycle |
| BusinessNeedScope | BusinessNeedId + TenantId | Explicit association scopes |

There is one internal FK, BusinessNeedScope.BusinessNeedId → BusinessNeed.BusinessNeedId,
with restrictive deletion, and zero external FKs. PostgreSQL mappings include uuid,
bigint, timestamptz, jsonb, canonical lengths, defaults and indexes. No region,
industry version, lease or speculative business columns are added. EF's migration
history is tooling metadata, not an additional business table.
Company & Membership remains authoritative; projections never write back to it.
Company/Product/Capability/Industry/Membership masters and MemberOffer are absent.

## Authentication and authorization boundary

**IAM in this checkout is a skeleton. No authoritative JWT claims or B2B permission
catalog exist. Production authentication is disabled by default.**

The JWT adapter validates issuer, audience, signature, expiration and signed tokens
when enabled. It disables inbound claim renaming and token error details. Configure
`Jwt:Enabled`, `Jwt:Issuer`, `Jwt:Audience`, and trusted HTTPS `Jwt:Authority`
(or an issuer-approved `Jwt:SigningKey`, at least 32 UTF-8 bytes, supplied as a secret).
No issuer, audience, claim names or signing secrets are guessed or seeded.

Before enabling discovery, confirm IAM's actual scoped token contract and set
`ActorContract:Verified=true` with its exact claim mappings:

- `AccountIdClaim`
- `RoleClaim`
- `ScopeTypeClaim`
- `TenantIdClaim`
- `CompanyIdClaim`
- `PermissionClaim`

These are configuration keys, not invented JWT claim names. Missing or unverified
mappings do not produce a trusted actor. Account/company IDs must be nonempty UUIDs;
ambiguous identity/role/scope claims fail closed. Arbitrary identity headers, body
fields and route IDs cannot provide an actor identity. The test-only `test.*` claims
and signing key are synthetic and never production defaults.

The local authorization policy accepts BUSINESS_OWNER at COMPANY scope with an
ACTIVE projected membership in the requested tenant. Other roles, including
ASSOCIATION_ADMIN and custom TENANT roles, fail closed with
`B2B_PERMISSION_CATALOG_DEPENDENCY` until IAM defines the required permission and
scoped role contract. No new IAM roles or permissions are created.

## Trusted projection boundary

`COMPANY_MEMBERSHIP_PROJECTION_TRANSPORT = DEFERRED`.

Both contract directories are placeholders and Company & Membership contains no
producer events. There is no production HTTP mutation endpoint, broker consumer,
fake producer or sample projection seed. Internal Application commands can be invoked
through MediatR by tests; a future trusted adapter must validate/map the authoritative
producer contract before invoking them. Transport DTOs never enter Domain.

Each command runs in a dedicated scoped DbContext and a SERIALIZABLE transaction:
insert PENDING Inbox (EventId uniqueness guard), apply projection mutation, mark
PROCESSED, save, commit. Industry deletion and replacement are within this same
transaction. On failure everything rolls back; no PENDING/FAILED row is separately
committed by this synchronous implementation. The source transport must redeliver a
failed event. On PostgreSQL serialization/deadlock/unique conflicts the processor rolls
back, clears tracking, checks the committed EventId and retries up to three attempts.
Duplicate EventId returns Duplicate without a second effect; exhausted concurrency
maps to a sanitized 409. Real PostgreSQL races remain unverified.

For company, capability and membership projections only a higher source version
applies; equal/lower versions have no semantic effect. B2B never allocates a source
version. Unknown membership status is retained as source data but grants no eligibility.
Industry replacement is bounded to 100 distinct industries; no SourceVersion is
invented and different events can still arrive out of order.

Capability PRIVATE/CONNECTED_ONLY/unknown visibility is stored as an ARCHIVED,
redacted marker with only required identity/version metadata and no private contents.
This prevents an older public update from resurrecting content. Producer permission
to retain private capability content is absent. A future adapter must map its actual
visibility/status literals to the local policy.

Outbox supports staged insertion (caller commits with its mutation), bounded pending
reads, published/failed state transitions, retry count and sanitized errors.
There is no dispatcher or publisher registration, no claim/lease columns, and no
production business events in Phase 1. Dispatch and multi-instance claiming are deferred.

## Read-only discovery

- `GET /api/tenants/{tenantId}/b2b/companies`
- `GET /api/tenants/{tenantId}/b2b/companies/{companyId}`

Filters: `keyword`, `industryId`, `capabilityId`, `capabilityKeyword`, `page`,
`pageSize`. Defaults are page 1 and size 20; maximum size is 100. Invalid or
overflowing pagination returns 400. Responses contain items, page, pageSize and
totalCount. Filtering/count/ordering/offset/limit execute in the database.
Only enrichment for the bounded result page is assembled in memory.
Order is DisplayName then CompanyId. Keywords search display name, description,
industry name and visible capability name; no region, ranking or AI search exists.

The caller and every discoverable target must have ACTIVE membership in the same
tenant. Non-ACTIVE companies are excluded. Local visibility policy permits PUBLIC,
and MEMBERS_ONLY for an eligible member. PRIVATE and CONNECTED_ONLY profiles are
available only to the owning company; another company cannot establish a connection
in Phase 1. Unknown visibility denies even owner access. Capability filters and
response contents use the same permitted capability policy. Invisible/missing detail
returns 404. PUBLIC never bypasses tenant isolation.

Visibility literals and ACTIVE eligibility are local policy inputs, not claimed
authoritative producer contracts. Production transport stays disabled until those
semantics are agreed.

## Operations and errors

`/health` is process liveness independent of all external systems.
`/health/ready` checks connectivity to this service's database only and returns 503
when unavailable. It does not prove migrations or integrations are deployed.
Swagger/OpenAPI is available in Development, includes JWT Bearer, and exposes only
company discovery, Business Need owner mutations/reads and tenant discovery, alongside
the original system information endpoint. Canonical need values, ExpectedVersion and
bounded pagination are documented in OpenAPI; integration operations remain hidden.

Central ProblemDetails handles application 400/401/403/404/409/503 failures and
sanitized unexpected 500 responses. Authentication/status code pages return
ProblemDetails too. Errors contain a safe code and trace ID without SQL, credentials,
tokens, payloads or stack traces. Projection logs contain event ID/type; application
failure logs contain code/trace ID. EF sensitive-data logging is not enabled.
HTTPS redirection remains opt-in with `HttpsRedirection:Enabled` when TLS is configured.
Startup does not create or migrate the database.

## Verification

Run from this service directory:

~~~powershell
dotnet restore BizConnect.B2BNetworking.sln
dotnet build BizConnect.B2BNetworking.sln --no-restore
dotnet test BizConnect.B2BNetworking.sln --no-build --no-restore
dotnet format BizConnect.B2BNetworking.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --no-build --project src/BizConnect.B2BNetworking.Infrastructure --startup-project src/BizConnect.B2BNetworking.Infrastructure
~~~

Phase 2 adds 8 unit and 10 integration tests to the retained 20-test baseline:
17 unit + 21 integration = **38 total**. Tests use isolated SQLite, signed synthetic
JWTs and Application commands; schema/drift/migration SQL audit uses the real Npgsql model without opening
a PostgreSQL connection. Liveness/readiness also cover an unavailable database.
On Windows the test host may require normal user access to ASP.NET Data Protection
and the Windows Event Log; the sandbox run required an approved unrestricted rerun.

`POSTGRESQL_REAL_APPLY = NOT_VERIFIED`.
`POSTGRESQL_PROJECTION_IDEMPOTENCY = NOT_VERIFIED`.

See [PHASE2-REPORT.md](PHASE2-REPORT.md) for current results, transaction details and
the Phase-2 file manifest. [PHASE1-REPORT.md](PHASE1-REPORT.md) preserves historical
Phase-1 results.

## Business Needs — Phase 2

BusinessNeed is owned by the business Company, with trusted CreatedByAccountId from
the authenticated BUSINESS_OWNER at COMPANY scope. Request bodies cannot establish
ownership or choose creation Status/Version. All mutations require an existing ACTIVE
CompanySearchProjection. Every explicitly selected scope, and every scope on activation,
requires ACTIVE local CompanyMembershipProjection for the owner. There are no network
calls or queries against another service's database.

Canonical NeedType: BUY, FIND_PARTNER, FIND_SUPPLIER, DISTRIBUTION, SERVICE, OTHER.
Visibility: PRIVATE, ASSOCIATION_SCOPED, CROSS_ASSOCIATION_OPT_IN, PUBLIC.
Status: DRAFT, ACTIVE, PAUSED, CLOSED, EXPIRED. Unknown values are rejected.
Title is required, trimmed and at most 250 characters. Description is required/trimmed
and has no invented small application limit; standard server request limits apply.
Do not put bank details, negotiated prices, contract/payment or fulfillment information
in a BusinessNeed description. There are no commercial columns or entities.

Creation produces DRAFT, Version 0. DRAFT or PAUSED can activate; ACTIVE can pause;
DRAFT/ACTIVE/PAUSED can close. CLOSED/EXPIRED are terminal. DRAFT/ACTIVE/PAUSED may
update fields and replace scopes; close never deletes the need or its scopes.
Mutation input must include a nonnegative ExpectedVersion matching the latest read.
Each successful update/activate/pause/close increments Version, an EF optimistic
concurrency token, and refreshes UpdatedAt. Stale/racing writes return sanitized 409.

ASSOCIATION_SCOPED and CROSS_ASSOCIATION_OPT_IN need at least one explicit scope.
PRIVATE and PUBLIC may have zero scopes. Scope IDs cannot be empty, duplicates
normalize, and raw scope lists are bounded to 100 entries. No automatic tenant scopes
are invented. Scope replacement keeps unchanged AddedAt values, adds missing rows and
removes deselected rows in the same transaction as Need and Outbox.

PRIVATE is available only through authenticated owner endpoints and never normal
discovery, even for the owner. Other visibility values require a matching explicit
tenant scope, ACTIVE caller and owner memberships in that tenant, and ACTIVE caller
and owner Company projections. PUBLIC without scopes is owner-visible but undiscoverable.
Opt-in and PUBLIC do not grant global/anonymous access. Association staff have no
automatic private read or business mutation rights.

Discovery includes only persisted ACTIVE needs effective at the injected UTC clock:
ValidFrom absent or <= now, and ValidUntil absent or now < ValidUntil.
When both exist, ValidFrom must be earlier than ValidUntil. Activation refuses an
elapsed ValidUntil but can activate a future-start need that stays hidden until its
start. Reads do not mutate expired status. No expiry scheduler/worker is introduced;
elapsed ACTIVE rows remain owner-readable and excluded from discovery.

Owner routes under `/api/companies/{companyId}/b2b/needs`:

- POST base: create (201).
- GET base: owner list; status, needType, keyword, page/pageSize filters.
- GET /{businessNeedId}: owner detail, including historical states.
- PUT /{businessNeedId}: update fields/scopes with ExpectedVersion.
- POST /{businessNeedId}/activate, /pause, /close: lifecycle with ExpectedVersion.

Tenant routes under `/api/tenants/{tenantId}/b2b/needs`:

- GET base: discovery; keyword, needType, companyId, page/pageSize filters.
- GET /{businessNeedId}: discoverable detail; missing/invisible both return the same 404.

Keyword searches Title/Description in the database. Count/filter/order/page execute
server-side, ordered by CreatedAt descending then BusinessNeedId, before bounded
scope enrichment. Defaults/max page size match Phase 1. GETs have no writes or side
effects. Tests alone use a SQLite UTC-tick converter for Business Need timestamp
comparison/order; production mapping remains PostgreSQL timestamptz.

Each mutation has one SERIALIZABLE local transaction: eligibility reads, Need/scopes
change, staged Outbox event, SaveChanges, commit. Any failure rolls back all three.
EF concurrency and PostgreSQL serialization/deadlock conflicts map to 409 without
an automatic mutation retry. The restrictive FK is retained; deselected children are
explicitly removed, without cascading or hard-deleting their parent.

Local B2B-owned event contracts intentionally defined for Phase 2:

- `BizConnect.B2BNetworking.BusinessNeedCreated.v1`
- `BizConnect.B2BNetworking.BusinessNeedUpdated.v1`
- `BizConnect.B2BNetworking.BusinessNeedActivated.v1`
- `BizConnect.B2BNetworking.BusinessNeedPaused.v1`
- `BizConnect.B2BNetworking.BusinessNeedClosed.v1`

Each has PayloadVersion 1 and the locally owned BusinessNeedChangedV1 payload:
BusinessNeedId, CompanyId, Version, Status, Visibility, UpdatedAt (JSON property names
match these .NET names). Payloads omit descriptions and creator identity. Each successful
mutation stages exactly one PENDING row atomically; no publisher/consumer transport
or fake Published state is introduced. Outbox dispatch remains deferred.

## Deferred decisions

- IAM_JWT_CONTRACT_DEPENDENCY
- B2B_PERMISSION_CATALOG_DEPENDENCY
- COMPANY_MEMBERSHIP_PROJECTION_TRANSPORT = DEFERRED
- COMPANY_INDUSTRY_PROJECTION_ORDERING_DECISION_REQUIRED
- COMPANY_REGION_SEARCH_PROJECTION_DECISION_REQUIRED
- CROSS_ASSOCIATION_DISCOVERY_POLICY_DEFERRED
- OUTBOX_MULTI_INSTANCE_DISPATCH_DECISION_REQUIRED
- CROSS_ASSOCIATION_NEED_DISCOVERY_DECISION_REQUIRED
- BUSINESS_NEED_PUBLIC_DISCOVERY_DECISION_REQUIRED
- BUSINESS_NEED_EXPIRY_MATERIALIZATION_DECISION_REQUIRED
- ASSOCIATION_BUSINESS_NEED_MANAGEMENT_DECISION_REQUIRED

No Phase 3 implementation is included.

