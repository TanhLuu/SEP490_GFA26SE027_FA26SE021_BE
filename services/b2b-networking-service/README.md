# B2B Networking Service — Phases 1–4

Phase 1 provides CQRS discovery, local projections and reliable persistence foundations.
The original .NET 8 solution, four layers and two test projects are retained.
Phase 2 adds BusinessNeed, BusinessNeedScope, owner lifecycle and controlled discovery.
Phase 3 adds Association-owned TradeOpportunity, normalized Requirements, Company
invitations and personal SavedOpportunity bookmarks. Company/Membership master data
remain outside this service's implemented scope. Phase 4 adds referrals and
explicit Company connections with provenance and history; Messaging and later
phases remain unimplemented.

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
inventory is **16 / 26 business tables** after `AddIntroductionsAndConnections`:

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
| TradeOpportunity | TradeOpportunityId | Association-owned opportunity |
| TradeOpportunityRequirement | RequirementId | Normalized human-review criteria |
| OpportunityInvitation | OpportunityInvitationId | Association invitation and Company response |
| SavedOpportunity | SavedOpportunityId | Account/Company bookmark |
| BusinessIntroduction | IntroductionId | Human referral and recipient response |
| Connection | ConnectionId | Unique canonical Company relationship |
| ConnectionContext | ConnectionContextId | Multiple authorized provenance contexts |
| ConnectionHistory | ConnectionHistoryId | Append-only lifecycle business history |

There are seven internal FKs: BusinessNeedScope → BusinessNeed,
TradeOpportunityRequirement → TradeOpportunity, and OpportunityInvitation →
TradeOpportunity, BusinessIntroduction → BusinessNeed/TradeOpportunity, and
ConnectionContext/ConnectionHistory → Connection. All use restrictive deletion. There are zero external FKs;
SavedOpportunity.ObjectId has no FK because it is polymorphic. PostgreSQL mappings include uuid,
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
company discovery, Business Need owner mutations/reads, Opportunity management/discovery,
invitation response, bookmarks, referrals, connections and own interaction history, alongside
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

Phase 4 adds 8 unit and 10 integration tests to the retained 56-test baseline:
33 unit + 41 integration = **74 total**, all passing. Tests use isolated SQLite, signed synthetic
JWTs and Application commands; schema/drift/migration SQL audit uses the real Npgsql model without opening
a PostgreSQL connection. Liveness/readiness also cover an unavailable database.
On Windows the test host may require normal user access to ASP.NET Data Protection
and the Windows Event Log; the sandbox run required an approved unrestricted rerun.

`POSTGRESQL_REAL_APPLY = NOT_VERIFIED`.
`POSTGRESQL_PROJECTION_IDEMPOTENCY = NOT_VERIFIED`.
`POSTGRESQL_TRADE_OPPORTUNITY_CONCURRENCY = NOT_VERIFIED`.
`POSTGRESQL_INVITATION_CONCURRENCY = NOT_VERIFIED`.
`POSTGRESQL_CONNECTION_PAIR_CONCURRENCY = NOT_VERIFIED`.
`POSTGRESQL_CONNECTION_VERSION_CONCURRENCY = NOT_VERIFIED`.

See [PHASE4-REPORT.md](PHASE4-REPORT.md) for current results and the file manifest.
[PHASE3-REPORT.md](PHASE3-REPORT.md) preserves Phase-3 results.
[PHASE2-REPORT.md](PHASE2-REPORT.md) and [PHASE1-REPORT.md](PHASE1-REPORT.md)
preserve historical results.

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

- OPPORTUNITY_INTEREST_REPRESENTATION_DECISION_REQUIRED
- SAVED_COMPANY_REPRESENTATION_DECISION_REQUIRED
- TRADE_OPPORTUNITY_CONCURRENCY_DECISION_REQUIRED
- TRADE_OPPORTUNITY_EXPIRY_MATERIALIZATION_DECISION_REQUIRED
- OPPORTUNITY_INVITATION_EXPIRY_DECISION_REQUIRED
- MEMBER_REFERRAL_FEATURE_GATE_DEPENDENCY
- INTRODUCTION_MUTUAL_CONSENT_DECISION_REQUIRED
- INTRODUCTION_EXPIRY_POLICY_DECISION_REQUIRED
- EVENT_CONNECTION_CONTEXT_VERIFICATION_DEFERRED
- AI_CONNECTION_SOURCE_REPRESENTATION_DECISION_REQUIRED
- QR_CONNECTION_SOURCE_REPRESENTATION_DECISION_REQUIRED
- CROSS_ASSOCIATION_CONNECTION_POLICY_DEFERRED
- CONNECTION_BLOCK_OWNERSHIP_AND_UNBLOCK_DECISION_REQUIRED
- CONNECTION_REOPEN_POLICY_DECISION_REQUIRED
- CONNECTION_CONTEXT_DUPLICATE_RACE_DECISION_REQUIRED
- CONNECTED_CONTACT_DISCLOSURE_CONTRACT_REQUIRED
- CONNECTION_ANTI_SPAM_POLICY_DECISION_REQUIRED
- B2B_INTERACTION_HISTORY = PARTIAL_PHASE4

## Trade Opportunities — Phase 3

An Association owns each opportunity by TenantId. CreatedByAccountId and invitation
InvitedByAccountId come from the trusted current Association actor. SourceType is
EXTERNAL_BUYER, TRADE_FAIR, PARTNER_ORG or OTHER; the external party is context,
not an authenticated actor. ExternalPartyName is an optional public name, max 255.
Do not submit private contact details, bank information, credentials, negotiated
prices or contract dossiers. Title is trimmed/required/max 250; Description is
trimmed/required/max 20,000; control characters other than ordinary whitespace are
rejected. Text remains plain descriptive data and is never evaluated as executable rules.

Create produces DRAFT. DRAFT → OPEN requires valid fields and a future ValidUntil
when present. OPEN → CLOSED ends an opened opportunity; DRAFT/OPEN → CANCELLED
abandons it. Only DRAFT/OPEN can update fields and atomically replace requirements.
CLOSED, CANCELLED and EXPIRED are terminal. There is no hard-delete endpoint.
There is no Version, ValidFrom or optimistic concurrency field on TradeOpportunity.
SERIALIZABLE transactions recheck state; PostgreSQL serialization/deadlock conflicts
return sanitized 409 without automatic retry. Real concurrent races remain unverified.

Requirements are separate rows: INDUSTRY, CAPABILITY, MARKET, CERTIFICATION or OTHER,
required trimmed text up to 10,000, and IsMandatory (default false). Lists are bounded
to 100; exact duplicates after trimming normalize. No minimum requirement count is
invented. Replacement retains unchanged row IDs and explicitly deletes deselected
children, in the same transaction as the parent and Outbox.

Business discovery requires an ACTIVE local Company and ACTIVE membership in the
opportunity Tenant. MEMBERS_ONLY includes eligible members. INVITED_ONLY additionally
requires that Company's PENDING or ACCEPTED invitation; DECLINED/CANCELLED/EXPIRED
does not grant discovery. Both require OPEN and absent ValidUntil or now < ValidUntil.
Missing/invisible detail returns the same 404. Tenant routes do not widen access.
At expiry, reads hide the opportunity without changing persisted OPEN/PENDING
statuses. There is no expiry worker or invitation expiry column.

Only an authorized manager of the owner Tenant can invite an ACTIVE Company with
ACTIVE membership there, while the opportunity is effectively OPEN. Invitations
start PENDING. The unique opportunity/company pair and sanitized duplicate 409
prevent a second invitation, including after a historical response. Only the invited
Company's BUSINESS_OWNER can accept/decline PENDING while still eligible and the
opportunity remains available; RespondedAt records that response. A manager may
cancel only PENDING. Own invitation history returns bounded invitation metadata;
it does not reveal hidden opportunity contents. Accepting creates no Connection.

Management conceptually requires an Association Admin or appropriately permitted
Staff at the exact Tenant. Production `DeferredAssociationOpportunityAccess` denies
wrong scope/Tenant/Business Owner and returns `B2B_PERMISSION_CATALOG_DEPENDENCY`
for an otherwise scoped actor until IAM supplies its real catalog. It never guesses
staff roles or permission strings. The accepting manager adapter exists only in tests.
Production JWT remains disabled/unverified by default; projection transport and
Outbox publishing remain deferred.

Tenant routes under `/api/tenants/{tenantId}/b2b/opportunities`:

- POST base; PUT /{id}; POST /{id}/open, /close, /cancel.
- POST /{id}/invitations; POST /{id}/invitations/{invitationId}/cancel.
- GET /management and /management/{id}: own Tenant history; status/sourceType/visibility/keyword filters.
- GET base and /{id}: eligible business discovery; keyword/sourceType filters.

Company routes:

- GET `/api/companies/{companyId}/b2b/opportunity-invitations`: own Company history.
- POST the same base /{invitationId}/accept or /decline.
- POST/GET `/api/companies/{companyId}/b2b/saved-opportunities`; DELETE /{savedOpportunityId}.

SavedOpportunity is a bookmark owned by both trusted AccountId and CompanyId, unique
on AccountId/CompanyId/ObjectType/ObjectId. Only BUSINESS_NEED and TRADE_OPPORTUNITY
are supported. Saving checks current normal discovery visibility; private, missing,
expired or otherwise invisible objects fail with the same 404. Business Needs use
the existing explicit-scope policy with an eligible scope, never anonymous/global
PUBLIC discovery. Listing rechecks that policy in SQL, omits no-longer-visible
bookmarks and exposes only the visible count/page/title. Another account in the
same Company cannot list/remove the bookmark. Unsave deletes only the bookmark.
GET filtering/count/order/Skip/Take execute in the database; page size defaults to
20, max 100, with stable ID ordering after timestamps.

Bookmarks and accepted invitations do not implement unsolicited expression of
interest or capability submissions. No OpportunityInterest table is invented;
**FR-128 is not fully implemented**. COMPANY ObjectType and SavedCompany are absent,
so the saved-company requirement also awaits a schema decision.

Phase 3 stages locally owned `BizConnect.B2BNetworking.TradeOpportunity{Created,
Updated,Opened,Closed,Cancelled}.v1` and `OpportunityInvitation{Created,Responded,
Cancelled}.v1` events. PayloadVersion is 1. Opportunity payload contains ID, TenantId,
Status, UpdatedAt; invitation payload contains invitation/opportunity/company IDs,
Status, RespondedAt. Descriptions/private contact data are excluded. Parent,
requirements/invitation and PENDING Outbox commit together or roll back together.
Bookmark changes have no invented integration event. No broker/publisher is registered.

## Introductions and Connections — Phase 4

Association send requires the trusted manager of the route Tenant and two distinct
ACTIVE Companies with ACTIVE membership there. The Introduction stores ASSOCIATION
and IntroducerId=TenantId. Business send additionally resolves the authoritative
member-referral feature gate before opening a transaction and requires the trusted
BUSINESS_OWNER's introducing Company and both parties to be eligible in that Tenant.
It stores BUSINESS and IntroducerId=current Company. The real gate/catalog contracts
are absent, so production fails closed; accepting adapters exist only in tests.
SYSTEM_SUGGESTION remains an enum without a public AI send/proposal workflow.

Send creates SENT. Only ToCompany's BUSINESS_OWNER can change SENT to ACCEPTED or
DECLINED. Neither action creates a Connection. There is no per-party consent,
expiry timestamp, TenantId, creator account, Version or response timestamp in the
Introduction schema; mutual-consent/expiry policies remain deferred.
Related Need/Opportunity IDs are optional; if supplied, both parties and the Business
introducer must have current discovery visibility in the selected Tenant. A related
Need must belong to one party. Private context never grants access.
Message and History Reason are optional, trimmed/max 4,000, reject non-whitespace
control characters and are not logged. They must not contain contact/bank/payment/
contract dossiers.

Connection requests require the trusted BUSINESS_OWNER and a distinct ACTIVE target.
CompanyPair orders UUID "N" strings using ordinal comparison, so A→B and B→A produce
one physical UNIQUE(CompanyAId,CompanyBId) pair. Request persists PENDING/Version=0,
one Context, initial History (null → PENDING with account and optional request
Reason), and PENDING Outbox in one SERIALIZABLE transaction. No external call occurs
inside it. Reason is stored in History, never a Connection column.

Only the non-requesting participant can accept/decline PENDING. Accept sets
CONNECTED/ConnectedAt; decline sets DECLINED. Either participant can close CONNECTED
(CLOSED/ClosedAt) or block PENDING/CONNECTED. Each requires ExpectedVersion, increments
the EF optimistic Version and atomically appends History/Outbox. Stale writes and
database conflicts return safe 409 without automatic retry. BLOCKED/DECLINED/CLOSED
are terminal; no reopen, unblock, parent DELETE, Conversation or Meeting is introduced.

| Context | Validation |
| --- | --- |
| DIRECT | SourceRefId null; both ACTIVE members in selected Tenant |
| BUSINESS_NEED | Required reference, effective Phase-2 discoverable Need in Tenant; target owns Need |
| TRADE_OPPORTUNITY | Required reference, same Tenant, OPEN/effective, requester visibility; target eligible |
| INTRODUCTION | Required ACCEPTED referral, exact pair; Association Tenant matches; related objects rechecked |
| EVENT | Required reference; authoritative verifier before transaction; proof binds Event/Tenant/pair; explicit cross-association proof to waive shared membership |

Production EVENT returns 503 until a real verifier contract exists. Other contexts
never grant cross-association access merely because a Need is PUBLIC. Business
referrals have no stored Tenant; introduction provenance rechecks the selected Tenant
rather than reconstructing an unstored original Tenant. No AI/QR/BUSINESS_CARD source.

Existing PENDING pair returns 409 CONNECTION_PAIR_ALREADY_PENDING with no context,
requester/state/version/history reset. Existing CONNECTED pair receives a new valid
Context and returns the same relationship. Exact Connection/Tenant/SourceType/
SourceRefId duplicates are omitted sequentially. Context-only additions change
neither Version nor lifecycle History/Outbox. No speculative unique context index;
parallel duplicate characterization remains deferred.

Company routes under `/api/companies/{companyId}/b2b`:

- POST/GET /introductions; GET /introductions/{id}; POST /introductions/{id}/accept or /decline.
- POST/GET /connections; GET /connections/{id} with contextPage/contextPageSize.
- POST /connections/{id}/accept, /decline, /close, /block with ExpectedVersion and optional Reason.
- GET /connections/{id}/history; GET /interactions.

Association send: POST `/api/tenants/{tenantId}/b2b/introductions`.
Introduction/Connection lists support status; all list/history routes are bounded.
Introduction reads require From/To or the introducing Business Company; Connection
detail/context/history require a Company participant. Context DTOs carry provenance
metadata without fetching hidden source bodies.

Interaction history combines existing Introduction, Connection request, Context
and History rows using SQL UNION ALL/filter/count/order/pagination. No new table.
Introduction entry shows current status at CreatedAt because no response timestamp
exists. Meetings/outcomes remain absent: FR-139 is PARTIAL_PHASE4.
No contact columns are cloned; FR-138 awaits Company contact-disclosure contract.
No anti-spam quota/cooldown thresholds are invented; FR-136 remains incomplete,
with self/pair/scope guards enforced.

Local v1 events: BusinessIntroductionSent/Responded and
ConnectionRequested/Connected/Declined/Closed/Blocked, prefixed
`BizConnect.B2BNetworking.` and suffixed `.v1`.
Introduction payload contains IntroductionId/Status; Connection payload contains
ConnectionId/Status/Version. No full Message/Reason/private Company data.
Outbox dispatch and production IAM/projection integration remain deferred.
