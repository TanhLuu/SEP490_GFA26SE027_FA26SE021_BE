# B2B Networking Service — Phases 1–9

Phase 1 provides CQRS discovery, local projections and reliable persistence foundations.
The original .NET 8 solution, four layers and two test projects are retained.
Phase 2 adds BusinessNeed, BusinessNeedScope, owner lifecycle and controlled discovery.
Phase 3 adds Association-owned TradeOpportunity, normalized Requirements, Company
invitations and personal SavedOpportunity bookmarks. Company/Membership master data
remain outside this service's implemented scope. Phase 4 adds referrals and
explicit Company connections with provenance and history. Phase 5 adds participant-only
messaging, receipts and functional SignalR push. Phase 6 adds private meeting coordination,
account participants, canonical lifecycle history and interaction milestones.
Phase 7 adds high-level outcomes, bilateral responses and secure digital business cards,
completing the 26-table canonical business schema. Phase 8 adds the AI matching
boundary and privacy/tenant hardening; production AI transport remains deferred.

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
inventory is **26 / 26 business tables** after `AddOutcomesAndBusinessCards`:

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
| Conversation | ConversationId; unique ConnectionId | Explicit participant chat |
| Message | MessageId | Private message and same-conversation reply |
| MessageAttachment | MessageAttachmentId | Verified private file metadata |
| MessageReceipt | MessageId + RecipientAccountId | Per-account delivered/read acknowledgement |
| Meeting | MeetingId | Private scheduling on a connected Company pair |
| MeetingParticipant | MeetingParticipantId; unique MeetingId + AccountId | Verified account participation and response |
| MeetingHistory | MeetingHistoryId | Append-only canonical meeting milestones |
| ConnectionOutcome | ConnectionOutcomeId | High-level follow-up reports |
| OutcomeConfirmation | OutcomeConfirmationId; unique ConnectionOutcomeId + CompanyId | Company acknowledgement/confirmation/dispute |
| BusinessCard | BusinessCardId; unique QrTokenHash | Owner-managed digital QR card; hash-only token storage |

There are seventeen internal FKs: BusinessNeedScope → BusinessNeed,
TradeOpportunityRequirement → TradeOpportunity, and OpportunityInvitation →
TradeOpportunity, BusinessIntroduction → BusinessNeed/TradeOpportunity, and
ConnectionContext/ConnectionHistory → Connection, Conversation → Connection,
Message → Conversation, Message.ReplyToMessageId → Message, and
MessageAttachment/MessageReceipt → Message, Meeting → Connection,
MeetingParticipant/MeetingHistory → Meeting, ConnectionOutcome → Connection,
OutcomeConfirmation → ConnectionOutcome. BusinessCard has no FK.
All use restrictive deletion. There are zero external FKs;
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

The consolidated suite has **18 tests: 4 Unit + 8 Integration + 6 real PostgreSQL**.
Phase 9 previously verified 162 tests; redundant cases were subsequently removed or
merged into workflow scenarios without production changes. Integration tests use
isolated SQLite/synthetic JWTs; PostgreSQL scenarios migrate fresh databases and
audit the physical catalog through Npgsql. See
[TEST-SUITE-CONSOLIDATION-REPORT.md](TEST-SUITE-CONSOLIDATION-REPORT.md) for the current suite.
On Windows the test host may require normal user access to ASP.NET Data Protection
and the Windows Event Log; the sandbox run required an approved unrestricted rerun.

`POSTGRESQL_REAL_APPLY = VERIFIED`.
`POSTGRESQL_PROJECTION_IDEMPOTENCY = VERIFIED`.
`POSTGRESQL_TRADE_OPPORTUNITY_CONCURRENCY = PARTIAL`: overlapping SERIALIZABLE lifecycle verified; stale client edits remain a decision.
`POSTGRESQL_INVITATION_CONCURRENCY = VERIFIED`.
`POSTGRESQL_CONNECTION_PAIR_CONCURRENCY = VERIFIED`.
`POSTGRESQL_CONNECTION_VERSION_CONCURRENCY = VERIFIED`.
`POSTGRESQL_CONVERSATION_UNIQUENESS = VERIFIED`.
`POSTGRESQL_MESSAGE_RECEIPT_CONCURRENCY = VERIFIED`.
`POSTGRESQL_MESSAGE_ORDERING = NOT_VERIFIED`.
`POSTGRESQL_MEETING_VERSION_CONCURRENCY = VERIFIED`.
`POSTGRESQL_MEETING_CONFIRMATION_CONCURRENCY = VERIFIED`.
`POSTGRESQL_PARTICIPANT_UNIQUENESS = VERIFIED`.
`POSTGRESQL_OUTCOME_CONFIRMATION_CONCURRENCY = VERIFIED`.
`POSTGRESQL_QR_HASH_UNIQUENESS = VERIFIED`.
`POSTGRESQL_CONNECTION_OUTCOME_CONCURRENCY = NOT_VERIFIED`.

See [PHASE9-POSTGRESQL-VERIFICATION-REPORT.md](PHASE9-POSTGRESQL-VERIFICATION-REPORT.md) for final verification and the file manifest.
[PHASE8-REPORT.md](PHASE8-REPORT.md) preserves Phase-8 boundary results.
[PHASE7-REPORT.md](PHASE7-REPORT.md) preserves Phase-7 results.
[PHASE6-REPORT.md](PHASE6-REPORT.md) preserves Phase-6 results.
[PHASE5-REPORT.md](PHASE5-REPORT.md) preserves Phase-5 results.
[PHASE4-REPORT.md](PHASE4-REPORT.md) preserves Phase-4 results.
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
- B2B_INTERACTION_HISTORY = IMPLEMENTED (canonical B2B-owned scope; prior PARTIAL_PHASE4/PARTIAL_PHASE6 retained in historical reports)
- CONVERSATION_ARCHIVE_POLICY_DECISION_REQUIRED
- MESSAGE_ATTACHMENT_STORAGE = DEFERRED
- MESSAGE_ATTACHMENT_LIMIT_POLICY_DECISION_REQUIRED
- MESSAGE_EDIT_DELETE_POLICY_DECISION_REQUIRED
- PRIVATE_MESSAGE_REPORTING_ACCESS_MECHANISM_DEFERRED
- MESSAGE_RETENTION_POLICY_DECISION_REQUIRED
- REALTIME_MESSAGE_P95 = NOT_VERIFIED
- REALTIME_RELIABLE_DELIVERY_DECISION_REQUIRED
- MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY
- MEETING_ALL_DECLINED_POLICY_DECISION_REQUIRED
- MEETING_PARTICIPANT_REMOVAL_POLICY_DECISION_REQUIRED
- MEETING_RESCHEDULE_RECONFIRMATION_DECISION_REQUIRED
- MEETING_NO_SHOW_POLICY_DECISION_REQUIRED
- EVENT_MEETING_LINK_REPRESENTATION_DECISION_REQUIRED
- EVENT_MEETING_LINK = DEFERRED
- EVENT_MEETING_PARTICIPATION_VERIFICATION = DEFERRED
- CONNECTION_CLOSE_MEETING_POLICY_DECISION_REQUIRED
- OUTCOME_TAXONOMY_ALIGNMENT_DECISION_REQUIRED
- FR140_OUTCOME_MILESTONE_ALIGNMENT = PARTIAL
- BLOCKED_CONNECTION_OUTCOME_POLICY_DECISION_REQUIRED
- OUTCOME_REPORTER_CONFIRMATION_POLICY = OPTIONAL_REPORTER_COUNTERPART_CONFIRMED
- OUTCOME_DISPUTE_COMMENT_POLICY = NONBLANK_BOUNDED_COMMENT_REQUIRED
- ACTIVE_BUSINESS_CARD_CARDINALITY_DECISION_REQUIRED
- BUSINESS_CARD_QR_RATE_LIMIT_POLICY_DECISION_REQUIRED
- BUSINESS_CARD_OWNER_ACCOUNT_STATUS_DEPENDENCY
- BUSINESS_CARD_EXPIRY_MATERIALIZATION = READ_POLICY
- QR_CONNECTION_PROVENANCE = DEFERRED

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
exists. At the Phase-4 baseline, meetings/outcomes were absent (PARTIAL_PHASE4).
Phase 6 added MeetingHistory milestones (PARTIAL_PHASE6). Phase 7 adds outcomes and
confirmation metadata, completing the canonical service-owned interaction components.
No contact columns are cloned; FR-138 awaits Company contact-disclosure contract.
No anti-spam quota/cooldown thresholds are invented; FR-136 remains incomplete,
with self/pair/scope guards enforced.

Local v1 events: BusinessIntroductionSent/Responded and
ConnectionRequested/Connected/Declined/Closed/Blocked, prefixed
`BizConnect.B2BNetworking.` and suffixed `.v1`.
Introduction payload contains IntroductionId/Status; Connection payload contains
ConnectionId/Status/Version. No full Message/Reason/private Company data.
Outbox dispatch and production IAM/projection integration remain deferred.

## Private messaging — Phase 5

Chat opens explicitly through OpenConversationCommand, including legacy CONNECTED
connections. Only a trusted BUSINESS_OWNER in a participant Company may open it.
Conversation copies the canonical pair and starts ACTIVE; UNIQUE(ConnectionId)
allows at most one. Repeated authorized opens return the existing row. Accepting
a Connection still creates no chat. PENDING/DECLINED/BLOCKED/CLOSED cannot open chat.
Close/block closes any existing Conversation within the same Connection transaction,
retains history and never deletes Messages. Sending independently rechecks ACTIVE
Conversation and CONNECTED parent, even if a row was accidentally left ACTIVE.

Only participant Companies may read private history or obtain attachment access,
including after close/block. Association Admin/Staff and SUPER_ADMIN have no default
read/send/subscribe bypass. Same-Tenant membership does not grant chat access.
No report/support mechanism, per-user archive, edit/delete endpoint, retention TTL
or purge worker is invented. FR-156's exception flow remains deferred. Future
DeletedAt rows return null Content and no attachment metadata/access.

TEXT requires non-whitespace Content and no uploads. FILE requires at least one
verified upload ID; optional caption is permitted. SYSTEM is reserved for the server
and rejected by the public command. SenderAccountId/CompanyId always come from
the trusted actor; request bodies have no authoritative sender fields.
ReplyToMessageId must refer to an existing Message in the same Conversation.
Missing/cross-conversation replies return the same validation code.

FILE send resolves IPrivateMessageAttachmentStore before the database transaction,
after local participant authorization, then rechecks live state in the transaction.
Verifier must bind each upload to the exact account/company and supply integrity/
validated MIME/size/name/object-key/checksum metadata. Client ObjectKey/MIME/file
extension is never accepted as verification. Binary stays outside PostgreSQL.
Stored metadata requires bounded safe names/keys, valid MIME shape, positive size
and exactly 64 hex checksum characters (normalized lowercase). No actual file
checksum is computed without its binary.
No real storage/upload/private-download contract exists: production FILE and
authorized download return controlled 503; tests alone register verified fake storage.
Public message/realtime DTOs omit ObjectKey. Download separately authorizes participant
and a non-deleted Message attachment before resolving a bounded private HTTPS link.

MESSAGE_CONTENT_LIMIT_SOURCE = CONFIGURABLE_IMPLEMENTATION_GUARDRAIL.
No authoritative upload/content numeric policy was found. The following are explicit
implementation defaults, chosen to bound payload/enrichment and access lifetime;
they are not SRS-derived business limits:

| Messaging configuration | Default |
| --- | --- |
| MaxContentCharacters | 10,000 UTF-16 characters |
| MaxAttachments | 5 per FILE |
| MaxAttachmentBytes | 10,485,760 (10 MiB) per attachment |
| AccessLifetimeSeconds | 300; configuration maximum 900 |

Configuration is validated at startup. Storage still must enforce its authoritative
MIME/security policy; B2B does not allow files based on a client-supplied type.
Generated access must be HTTPS and expire after now and no later than requested TTL.
There is no permanent public object URL or fake production filesystem storage.

Message/attachment metadata and one metadata-only B2BMessageSent.v1 PENDING Outbox
row commit together. Payload includes MessageId, ConversationId, SenderCompanyId,
RecipientCompanyId, SentAt; no private Content, ObjectKey, signed URL or dossier.
No content is sent to analytics/audit, AI or Notification by default. No broker/
Outbox dispatcher is invented. Attachment/Outbox failure rolls back the whole send.

Delivered/read commands derive RecipientAccountId from the authenticated recipient.
Its Company must be opposite the sender. Sender Company cannot ACK its own message.
Composite PK(MessageId,RecipientAccountId) preserves account-level semantics:
delivery creates DeliveredAt once; read creates delivery if absent, preserves its
original timestamp and sets ReadAt once, with DeliveredAt <= ReadAt even after clock
regression. Sequential retries are idempotent. Push attempt alone never creates a
receipt. Unread counts opposite-Company, non-deleted Messages without the current
Account's read receipt, in SQL; no UnreadCounter table.
History returns only the current Account's receipt state, with no arbitrary account
receipt summaries. Filtering/order/count/Skip/Take are database-side, page size 20
default/max 100, ordered SentAt descending then MessageId. Enrichment is page-bounded.

Company routes under `/api/companies/{companyId}/b2b`:

- POST/GET /connections/{connectionId}/conversation.
- GET /conversations/{conversationId}.
- POST/GET /conversations/{conversationId}/messages.
- POST /conversations/{conversationId}/messages/{messageId}/delivered or /read.
- GET /messages/unread-count.
- GET /attachments/{attachmentId}/access.

SignalR endpoint: `/hubs/b2b-messages`. Subscribe(conversationId) rechecks trusted
BUSINESS_OWNER Company, participant access, pair consistency and live relationship
before adding only that Conversation group. Unsubscribe removes that connection
from its group. Same validated JWT/claim mapping is used; browser access_token is
recognized only on the Hub path, and connections close on JWT expiry. Production
default auth remains disabled/unverified. Keep ASP.NET request logging at its
configured Warning level so bearer query tokens/private payloads are not logged.
Hub receives subscription commands only, with a 4 KiB implementation frame guard;
message content is sent through the authorized HTTP API.

After message commit, Infrastructure SignalRMessagePublisher sends MessageSent
with safe chat DTO to authorized Conversation subscribers. Application depends only
on an interface, not SignalR/HubContext. Publish failure logs IDs only and preserves
the successful send; clients recover from paged history and deduplicate by MessageId.
No automatic delivery ACK, reliable retry, replay/backplane or durability guarantee
is implied. Current transport is per service instance; multi-instance/reconnect
reliability requires REALTIME_RELIABLE_DELIVERY_DECISION_REQUIRED.

REALTIME_MESSAGE_FUNCTIONAL = VERIFIED via authenticated test-host WebSocket:
participant received persisted DTO; outsider/admin subscribe rejected; forced push
failure left Message readable. REALTIME_MESSAGE_P95 = NOT_VERIFIED; no p95/load
acceptance or production IAM/storage/PostgreSQL availability is inferred.

## Meetings — Phase 6

A trusted BUSINESS_OWNER of one Connection Company can create a Meeting only while
its parent is CONNECTED. Creator identity comes from the actor; status starts PROPOSED,
Version 0. Meeting + Participants + CREATED History + PENDING Outbox commit atomically.
Only the three canonical tables are added, with 13/6/6 columns respectively;
Meeting has no EventId, TenantId, timezone, additional lifecycle timestamps or event link.
Account and Company UUIDs have no external FK.

Every participant Account↔Company pair, including the creator, must be authoritatively
verified before the local write transaction. Inspection of contracts/api, contracts/events,
IAM and Company/Membership found skeletons without a mapping contract.
IMeetingParticipantVerifier therefore fails closed with HTTP 503:
MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY. Tests alone supply explicit
account mappings and assert that verification occurs outside the transaction.
After verification, the transaction rechecks fresh parent/state/uniqueness.
No arbitrary body pair is trusted as proof. Both Connection Companies must be represented.

Creator gets an ACCEPTED participant row with RespondedAt = CreatedAt; all others start
PENDING/null. Multiple accounts per Company are supported; the only participant unique
constraint is (MeetingId,AccountId). Detail/list/history access is Company-scoped to the
Connection's two Companies under the trusted BUSINESS_OWNER actor contract.
A Company owner may coordinate/read its Company's meetings even if not individually
invited. Accept/decline/complete additionally require the exact actor's participant row.
Association Admin/Staff and SUPER_ADMIN have no default private read/mutation access.
Meeting participation adds no messaging or SignalR privileges.

Accept/decline identify the current account on the server and only change its own
PENDING response. Decline is account-level; even all counterpart declines leave PROPOSED.
Confirmation requires at least one ACCEPTED participant in each Company. Only a real
PROPOSED→CONFIRMED transition increments Version and appends one CONFIRMED history/event.
Another pending account may accept an already CONFIRMED meeting without another milestone.

Creator alone may add a verified participant while PROPOSED and before StartsAt.
Duplicate account returns 409; no remove endpoint. Creator alone reschedules
PROPOSED/CONFIRMED meetings using required ExpectedVersion. Type/location/URL are
immutable in this command. Both states return/remain PROPOSED, Version increments,
and exactly one RESCHEDULED row is appended. All non-creator accounts reset to
PENDING/null (including same-Company accounts and previous DECLINED responses).
Creator remains ACCEPTED. Counterpart must accept the new schedule; another true
confirmation appends another CONFIRMED row. This is an implementation safety policy,
pending MEETING_RESCHEDULE_RECONFIRMATION_DECISION_REQUIRED, not an explicit SRS workflow.

Either participant Company may cancel PROPOSED/CONFIRMED. Complete requires an invited
current account, CONFIRMED, and now >= StartsAt; no need to wait until EndsAt.
Both require ExpectedVersion, increment Version and retain all participants/history.
COMPLETED/CANCELLED/NO_SHOW are terminal. NO_SHOW is mapped but has no fabricated
public command/history event. No DELETE, automatic outcome, business card, calendar,
reminder, commercial agreement or extra table is introduced.

ONLINE requires a well-formed HTTP(S) URL <=1000 characters with a host and no embedded
credentials; B2B never fetches/probes it. OFFLINE requires LocationText and a null URL.
Title is nonblank <=250, and StartsAt must be future and < EndsAt on create/reschedule.
DateTimeOffset values are normalized UTC using IClock. Additional bounds (Description
10,000 characters; LocationText 2,000; total participants 100) are implementation guards,
not claimed SRS numeric policy. Text is coordination data; avoid commercial/payment
terms and do not log Description or private URL query tokens.

MeetingHistory supports only CREATED/RESCHEDULED/CONFIRMED/CANCELLED/COMPLETED.
Details are bounded to 1000 characters and generated from fixed summaries/UTC schedule
metadata; no request body, Description or MeetingUrl is serialized.
History is paged and ordered OccurredAt then MeetingHistoryId; reads are pure.
Lists filter status and inclusive StartsAt from/to in SQL, ordered StartsAt/MeetingId,
with count/Skip/Take and normal page size 20/max100. Participants are bounded to 100.
Meeting.Version is a bigint default0 EF concurrency token. Stale ExpectedVersion and
PostgreSQL serialization/deadlock/unique/EF concurrency conflicts return sanitized 409.
Response/confirmation and participant/state rechecks use SERIALIZABLE transactions;
real PostgreSQL races and automatic retries are not claimed.

B2B-owned local events use BizConnect.B2BNetworking.MeetingProposed/Confirmed/
Rescheduled/Cancelled/Completed.v1 and MeetingChangedV1 metadata: MeetingId,
ConnectionId, Status, Version, StartsAt, EndsAt. History/state/participant changes and
the event commit together. Failed Outbox writes roll back everything; no published state
or dispatcher success is faked. No Description, URL, account dossier or private text is
exported to Notification/analytics/AI. No Notification database/API call occurs in the
local transaction.

The existing interactions query adds MEETING_EVENT entries from MeetingHistory,
including CREATED exactly once, with ResourceId=MeetingId and Status=EventType.
It keeps Company authorization, SQL UNION ALL/filter/count/stable order/paging.
There is no InteractionHistory table or copied private coordination text.
At the Phase-6 baseline this was PARTIAL_PHASE6. Phase 7 adds Outcome/Confirmation
metadata and reports IMPLEMENTED for canonical B2B-owned FR-139 components.

EVENT_MEETING_LINK = DEFERRED. A ConnectionContext with SourceType=EVENT only proves
Connection origin; it cannot persist which event/window a particular Meeting uses.
No EventId, MeetingEventLink, SourceRefId workaround or Community/Event database query.
No authoritative attendance/window contract exists:
EVENT_MEETING_PARTICIPATION_VERIFICATION = DEFERRED. FR-155 is not fully complete.
Connection close/block prevents new meetings, retains existing meetings/history, and
does not infer bulk cancellation. Existing meeting coordination lifecycle remains
independent; CONNECTION_CLOSE_MEETING_POLICY_DECISION_REQUIRED remains open.
Existing private messaging and its active-parent guard are preserved.

Routes under /api/companies/{companyId}/b2b:

- POST /connections/{connectionId}/meetings (201).
- GET /meetings with status/from/to/page/pageSize.
- GET /meetings/{meetingId} and /meetings/{meetingId}/history.
- POST /meetings/{meetingId}/accept or /decline (actor-derived target).
- POST /meetings/{meetingId}/reschedule with ExpectedVersion/StartsAt/EndsAt.
- POST /meetings/{meetingId}/cancel or /complete with ExpectedVersion.
- POST /meetings/{meetingId}/participants with a proposed AccountId/CompanyId pair.

Controllers only map to ISender; OpenAPI documents canonical enums/bounds and required
version inputs. Missing version is 400; wrong actor context 403; hidden/missing meeting
404; invalid fields/mappings 400; stale/duplicate/lifecycle conflicts 409; unavailable
verification 503. Production JWT/actor/projection/storage boundaries remain unchanged.
REALTIME_MESSAGE_FUNCTIONAL remains VERIFIED; REALTIME_MESSAGE_P95 remains NOT_VERIFIED.
Phase-6 behavior and deferred boundaries remain intact as Phase 7 adds explicit outcomes/cards.

## Outcomes and digital business cards — Phase 7

AddOutcomesAndBusinessCards completes exactly 26/26 canonical business tables and
17 internal FKs, with zero external FKs. New ConnectionOutcome/OutcomeConfirmation
have six columns each; BusinessCard has nine and no FK. No 27th business table,
Account status projection, QR scan history, contact cloning or AI matching is added.
All six earlier migrations/designer files remain unchanged.

ConnectionOutcome is optional high-level follow-up history, with only FOLLOW_UP,
POTENTIAL_PARTNER, INTRODUCED, NOT_SUITABLE, OTHER. Trusted BUSINESS_OWNER of either
Connection Company may report, taking ReportedByCompanyId from current Company context.
CONNECTED/CLOSED are reportable; PENDING/DECLINED/BLOCKED reject with409.
BLOCKED_CONNECTION_OUTCOME_POLICY_DECISION_REQUIRED remains open.
A completed/formal Meeting is not required. Multiple reports per Connection are allowed;
no unique(ConnectionId), update/delete endpoint, extra status/Version or Meeting FK.
Reports and responses never alter Connection, Meeting, OutcomeType or prior Summary.
No Deal/Contract/Revenue/ContractValue/Currency/payment terms are required or stored
as structured outcome fields. Summary/Comment are optional bounded coordination text
(max10,000 characters as an implementation guard), not commercial transaction capture.

The five database types do not exactly represent the SRS milestones "not met/met/
discussing/success/not suitable/stopped"; no invented mapping or new enum.
OUTCOME_TAXONOMY_ALIGNMENT_DECISION_REQUIRED remains and
FR140_OUTCOME_MILESTONE_ALIGNMENT = PARTIAL. Outcome persistence is implemented.

OutcomeConfirmation records CONFIRMED/ACKNOWLEDGED/DISPUTED for a trusted participant
Company. Body CompanyId is not authoritative. The unique(outcome,Company) constraint
permits one append-only response per Company; duplicate409 and no overwrite.
OUTCOME_DISPUTE_COMMENT_POLICY = NONBLANK_BOUNDED_COMMENT_REQUIRED: DISPUTED requires
a nonblank comment as an implementation clarity rule, not a full dispute workflow.
No moderator/resolution/account/Version columns. Responses to existing reports remain
participant-only historical acknowledgements even after a later parent lifecycle change.

OUTCOME_REPORTER_CONFIRMATION_POLICY = OPTIONAL_REPORTER_COUNTERPART_CONFIRMED.
Reporting already represents the reporter's position; no automatic reporter confirmation.
Either Company may explicitly record its one response. Derived IsBilaterallyConfirmed
is true iff the non-reporting Company has CONFIRMED. Reporter-only CONFIRMED does not
suffice; counterpart ACKNOWLEDGED/DISPUTED is false. CounterpartyConfirmationStatus
and confirmations are query DTO data, not new persisted columns.

Private outcome list/detail requires the Connection participant Company/owner scope.
Association Admin/Staff/SUPER_ADMIN do not get implicit private access.
Lists are paged in SQL, ordered ReportedAt then ConnectionOutcomeId, page1/default20/
max100; confirmation enrichment is bounded to the outcome page (at most two per report).
Report/response and metadata Outbox commit atomically under SERIALIZABLE; Outbox errors
roll back everything. PostgreSQL unique/serialization/deadlock/concurrency failures
map to sanitized409; there is no invented optimistic Version or real-provider race claim.
Local ConnectionOutcomeReported.v1/OutcomeConfirmationRecorded.v1 events, prefixed
BizConnect.B2BNetworking., carry IDs/type/status/timestamps and never Summary/Comment.

Existing interaction history adds CONNECTION_OUTCOME (Status=OutcomeType) and
OUTCOME_CONFIRMATION (Status=response status), ResourceId=ConnectionOutcomeId.
SQL UNION ALL authorization/filter/count/order/page remains intact. It now represents
Introductions, Connection lifecycle, Meeting lifecycle, Outcomes and response metadata:
B2B_INTERACTION_HISTORY = IMPLEMENTED for the canonical service-owned FR-139 scope.
No private chat Message.Content, attachment ObjectKey, Meeting.Description,
Outcome.Summary or confirmation Comment is included in generic interactions.

BusinessCard stores only BusinessCardId, CompanyId, OwnerAccountId, DisplayName,
PositionTitle, QrTokenHash, Status, IssuedAt, ExpiresAt. DisplayName trimmed/nonblank<=150,
PositionTitle optional<=150; status ACTIVE/REVOKED. Only trusted BUSINESS_OWNER may issue
or manage own account/company cards; owner/company identity is actor-derived.
Issuance uses the unchanged IMeetingParticipantVerifier to prove Account↔Company before
the transaction. With no authoritative mapping contract, production issuance returns503
MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY. Tests alone provide explicit mappings.
Transaction then rechecks CompanySearchProjection exists/ACTIVE and effective future expiry.
BUSINESS_CARD_OWNER_ACCOUNT_STATUS_DEPENDENCY records the missing authoritative account
status projection/contract; no fabricated live owner-account status check is claimed.

Token generation uses RandomNumberGenerator.GetBytes(32): 256 random bits encoded as
canonical unpadded base64url (43 characters). SHA256 of the UTF8 token string is stored
as required byte[] PostgreSQL BYTEA with a physical unique index.
Plaintext token is returned only in the issuance result, never persisted, logged,
included in Outbox/SignalR or recoverable by normal GET.
The entity and mapping have no plaintext token column. Tests assert exact deterministic
SHA256 equality and inequality to plaintext bytes, not merely a non-null hash.
Database remains final collision guard; issuance conflict is sanitized409 requiring a
fresh explicit issue attempt. There is no automatic collision retry policy in this phase.

Owner GET lists only own canonical card metadata, without token/hash.
Revoke is owner-only ACTIVE→REVOKED, retained row, metadata Outbox atomic; sequential
repeat revoke is a no-op. Expired ACTIVE cards remain stored ACTIVE but cannot resolve
when ExpiresAt<=IClock.UtcNow. BUSINESS_CARD_EXPIRY_MATERIALIZATION = READ_POLICY.
Expiry on issue must be future; no background materializer. Multiple ACTIVE cards may
exist; no owner/company/partial unique constraint:
ACTIVE_BUSINESS_CARD_CARDINALITY_DECISION_REQUIRED.
Rotation is explicit revoke + separate fresh issue; no recovery/rotate endpoint or
combined atomic rotation workflow is claimed.

POST /api/b2b/business-cards/resolve carries qrToken and optional tenantId in the body.
It dispatches ResolveBusinessCardQrQuery, a read-only query despite POST transport.
No token URL/query parameter is required; frontend may render the opaque value as QR.
Anonymous resolution is allowed only for ACTIVE cards with active PUBLIC Company
projection. Result contains card ID, CompanyId, DisplayName, PositionTitle and Company
DisplayName; no owner AccountId, hash/token, contact data, raw projection or logo ObjectKey.
Private/CONNECTED_ONLY profile visibility permits trusted own Company only, consistent
with existing DiscoveryVisibility. MEMBERS_ONLY requires a trusted BUSINESS_OWNER,
explicit tenant scope, active scanner Company and active memberships of both Companies.
Unknown visibility/inactive Company fails closed. Possession never overrides visibility.
CONNECTED_CONTACT_DISCLOSURE_CONTRACT_REQUIRED remains; no email/phone/address cloning.

Malformed/unknown/revoked/expired/hidden tokens return the same sanitized404
BUSINESS_CARD_QR_NOT_FOUND without disclosing why, IDs or hash. Reads do not revoke
expired cards or create Connection/Context/History/Meeting/Outcome/Introduction/Outbox.
QR is possession of a card token, not authentication, identity, physical attendance,
"met", payment authorization or Event check-in. No Event token table/API is reused.
No existing B2B/shared rate-limit policy was found; no business threshold/scan table
is invented. BUSINESS_CARD_QR_RATE_LIMIT_POLICY_DECISION_REQUIRED.
BUSINESS_CARD_QR_LOOKUP_FUNCTIONAL = VERIFIED with synthetic test auth/mapping and SQLite.
BUSINESS_CARD_QR_PERFORMANCE = NOT_VERIFIED.

An authenticated scanner may explicitly POST its Company business-cards/connection-requests
with qrToken/tenantId/reason. QR resolver supplies the target; shared NetworkingMutations
RequestAsync performs the existing Phase-4 DIRECT workflow without nested MediatR Send.
Self-check, active Companies, canonical pair, current same-association scope, blocked/
closed pair rules and explicit target acceptance all remain enforced.
New request stays PENDING; scan alone has no side effect and cannot bypass scope.
Token is validated at request preflight; QR confers no entitlement to the independently
authorized DIRECT workflow. No new QR source enum or card ID in DIRECT.SourceRefId.
QR_CONNECTION_REQUEST = FUNCTIONAL, QR_CONNECTION_PROVENANCE = DEFERRED;
QR_CONNECTION_SOURCE_REPRESENTATION_DECISION_REQUIRED and the AI source decision remain.
FR-137's issue/allowed resolution/explicit-request behavior is functional with test
boundaries; production ownership integration is deferred. FR-141 acknowledgement/
confirmation/dispute is implemented under the documented counterpart rule.
FR-142 source taxonomy is incomplete; FR-140 exact milestone taxonomy remains PARTIAL.

Company routes under /api/companies/{companyId}/b2b:

- POST/GET /connections/{connectionId}/outcomes (create201).
- GET /outcomes/{outcomeId}.
- POST /outcomes/{outcomeId}/responses (create201).
- POST/GET /business-cards (issue201, paged owner metadata).
- POST /business-cards/{cardId}/revoke.
- POST /business-cards/connection-requests (explicit shared DIRECT workflow).

Public POST /api/b2b/business-cards/resolve is read-only. Controllers only map to ISender.
OpenAPI exposes canonical enums and bounds; hash is absent from all API schemas.
No DELETE endpoints, commercial subsystem, AI, calendar, scan recording or Phase8 work.
Production IAM/projection/storage/event-link/meeting-account contracts remain unchanged,
SignalR functional remains VERIFIED and realtime p95 remains NOT_VERIFIED.
PostgreSQL real apply and all outcome/confirmation/hash concurrency checks remain
NOT_VERIFIED. Final PostgreSQL verification has not been run.


## AI matching boundary — Phase 8

Phase 8 implements Application boundaries and privacy/tenant hardening without changing
the canonical schema: **26 tables, 17 internal Restrict FKs, 0 external FKs, 0 new
tables/columns/indexes/migrations**. All seven migrations and the Phase-7 snapshot
are retained. Recommendation persistence and deterministic PostgreSQL lexical FTS
ranking belong to AI Service; B2B implements neither ranking nor a local fallback.
AI results are advisory and never create business state.

Repository inspection found only an uninitialized AI Service README and reserved
contracts/api and contracts/events directories. No usable production matching,
candidate-ingestion, service authentication, explanation, retrieval or idempotency
contract exists. Production IB2BMatchingAiClient always returns sanitized503
AI_B2B_MATCHING_CONTRACT_REQUIRED after B2B authorization/context checks.
Synthetic clients are registered only by tests. No AI URL/provider/model/API-key
configuration or caller JWT/header forwarding was invented.

Both authenticated controllers dispatch Commands through ISender:

- POST /api/companies/{companyId}/b2b/needs/{businessNeedId}/recommendations,
  body: tenantId (required), topK (optional).
- POST /api/tenants/{tenantId}/b2b/opportunities/{opportunityId}/recommendations,
  body: topK (optional).

Unknown input properties are rejected400, including candidate lists, provider/model/
URL/prompt/secret controls and includeExplanation. Need requires trusted BUSINESS_OWNER
of its owning Company, ACTIVE/effective subject and an explicit existing Scope plus
active owner Company and Membership in that Tenant. PRIVATE is denied403.
PUBLIC/CROSS_ASSOCIATION_OPT_IN remain constrained to that one scope; scopes are never
merged. Opportunity requires exact-Tenant Association manager authorization through
the existing boundary (production permission contract still unavailable503) and an
OPEN/effective subject. INVITED_ONLY suggestions go to authorized staff and grant no
Company visibility or invitation. MEMBERS_ONLY uses the same eligible candidate universe.

Candidate SQL filtering occurs before the AI boundary: ACTIVE Company, ACTIVE
Membership in the exact Tenant, PUBLIC/MEMBERS_ONLY profile, and only ACTIVE
PUBLIC/MEMBERS_ONLY capabilities. Missing projections, PRIVATE/CONNECTED_ONLY/unknown
visibility are excluded. Need excludes self and BLOCKED canonical Company pairs;
PENDING/CONNECTED/CLOSED/DECLINED remain informational candidates without reopening.
Opportunity staff have no requester Company pair for relationship filtering.

Context is explicitly whitelisted: Tenant/subject IDs, bounded Title/Description,
NeedType or SourceType, visibility/ValidUntil, opportunity RequirementType/Text/
IsMandatory, candidate CompanyId/DisplayName/allowed Description/current SourceVersion,
industry IDs/names/primary flag and visible capability IDs/name/description.
It excludes chat/history/receipts, attachment keys/URLs, meeting descriptions/URLs/
locations/participants, outcome summaries/comments, card tokens/hashes, logo keys,
private invitation history, external-party name, auth/account secrets, billing and
environment configuration. No private graph is read by the matching repository.

Matching configuration uses validated implementation limits, not invented SRS limits:
MaxCandidates100, DefaultTopK10, MaxTopK20, MaxTextCharacters2000,
MaxRequirements20, MaxIndustriesPerCompany10, MaxCapabilitiesPerCompany10,
TimeoutSeconds30 (allowed1..120). Candidate truncation uses CompanyId order in SQL,
not relevance ranking. Too many opportunity requirements fail400 rather than discard
mandatory requirements; text truncation preserves surrogate pairs. Enrichment performs
bounded per-Company queries; no throughput or p95 claim is made.

After the AI boundary, authorization and subject effectiveness are repeated, candidate
status/membership/visibility/BLOCKED are read again, and the original candidate universe
is intersected with fresh eligibility. Invalid/unknown/foreign/new candidates are
dropped. Safe display context is fresh local data, never AI-supplied display data.
Malformed subject/Tenant envelopes, duplicate IDs/ranks, nonfinite/negative lexical
scores and oversized result lists return502 AI_MATCHING_INVALID_RESPONSE.
Results use fixed AI Rank order and LexicalScore; gaps are preserved after filtering.
Score is not confidence/probability/success likelihood. Explanation generation/retrieval
has no actual contract: ExplanationStatus=DEFERRED, no public explanation text/option.
Uncontracted text in the conceptual result is ignored and cannot change ranks/scores.

The workflow holds no EF transaction during the AI boundary, performs no writes/Outbox
events, and never retries. Timeout is controlled504 AI_MATCHING_TIMEOUT; client
cancellation propagates. Other upstream failures are generic503 AI_MATCHING_UNAVAILABLE
without details. There is no invented idempotency key/fingerprint/caching scheme,
candidate-sync transport, feedback endpoint/persistence or entitlement catalog.
FR-129/FR-181/FR-182 are boundary readiness only, not real matching E2E completion;
FR-130 explanation/feedback remains deferred.

| Decision | Status |
| --- | --- |
| AI_B2B_MATCHING_TRANSPORT | DEFERRED |
| AI_B2B_MATCHING_CONTRACT_REQUIRED | Unresolved; controlled production503 |
| AI_MATCH_CANDIDATE_PROJECTION_SYNC | DEFERRED |
| AI_MATCHING_IDEMPOTENCY | NOT_VERIFIED / CONTRACT_REQUIRED |
| RECOMMENDATION_FEEDBACK_PERSISTENCE_DECISION_REQUIRED | Unresolved; no B2B persistence |
| PRIVATE_NEED_AI_MATCHING_POLICY | DENY |
| AI_MATCHING_EXISTING_CONNECTION_POLICY | EXCLUDE_BLOCKED_KEEP_OTHER_INFORMATIONAL |
| AI_SUBSCRIPTION_ENTITLEMENT | DEFERRED |
| AI_B2B_MATCHING_E2E | NOT_VERIFIED |
| REALTIME_MESSAGE_P95 | NOT_VERIFIED |

All previous deferred decisions remain in force, including production IAM ownership,
permission and projection transports, QR provenance, FR-140 taxonomy alignment and
real PostgreSQL verification. See [PHASE8-REPORT.md](PHASE8-REPORT.md) for the 48-point
report, direct answers and Phase-8-only file manifest. Phase-9 verification follows.


## Final verification status — Phase 9

**PostgreSQL18.1 VERIFIED, 26/26 physical business tables,17 internal RESTRICT FKs,
0 external FKs; all7 migrations apply from empty and repeat as a no-op.**
Server: PostgreSQL18.1 on x86_64-windows, compiled by msvc-19.44.35221,64-bit.
No Phase-9 migration/schema/model changes; migration/snapshot checksums unchanged.

Phase 9 verified 162/162 tests. The current consolidated suite is **18 tests:
4 Unit + 8 Integration + 6 real PostgreSQL, with no skips**. See the
[consolidation report](TEST-SUITE-CONSOLIDATION-REPORT.md) for current runner results.
Tests use a disposable
localhost cluster with random SCRAM credentials and generated b2b_verification_<UUID>
databases. Cleanup requires exact generated name and fixture ownership; no production
or shared development database is reset. Missing PostgreSQL fails rather than skips.
Physical catalog, critical uniqueness/types and representative rollback are verified.
Projection/Inbox/Outbox indexes retain their actual separate-column design.

Races use distinct backend connections, a bounded TaskCompletionSource save gate and
actual SERIALIZABLE production UoWs. Version tokens/physical uniqueness protect their
existing invariants. Two Infrastructure defects were fixed: deeply wrapped Npgsql
conflicts were returning500 instead of409/retry; rollback after rejected COMMIT could
mask the original error. No business feature, endpoint or policy was added.

| Status | Final result |
| --- | --- |
| PostgreSQL migrations/catalog, projection idempotency and JSONB/timestamptz/bytea | VERIFIED |
| Need, invitation, bookmark, Connection pair/version and Conversation races | VERIFIED |
| Receipt, Meeting participant/confirmation/version, OutcomeConfirmation and QR hash | VERIFIED |
| Representative Inbox/projection and business/Outbox rollback | VERIFIED |
| CQRS and SignalR functional | VERIFIED; architecture/baseline retained |
| AI production transport/candidate sync/explanation/feedback | DEFERRED; controlled503 preserved |
| AI real E2E and realtime/API/QR/AI p95/load | NOT_VERIFIED |
| FR140 outcome milestone alignment | PARTIAL |

CONNECTION_CONTEXT_DUPLICATE_RACE_DECISION_REQUIRED remains: SERIALIZABLE application
check-insert commits one context in the race; direct READ COMMITTED writers can both
commit duplicate semantics without a canonical unique constraint.
TRADE_OPPORTUNITY_CONCURRENCY_DECISION_REQUIRED remains: overlapping lifecycle is
protected, but no client ExpectedVersion exists. Ownership/auth/projection transports,
Event links, QR provenance/contact disclosure and prior product decisions stay deferred.
Concurrent message ordering/outcome-report append races and unmeasured performance
NFRs remain unverified. This is persistence verification, not full SRS acceptance.

Run scripts/verify-postgres.ps1 for full build/tests/format/drift, or -PostgresOnly
for the real suite. Category=PostgresVerification selects6 PostgreSQL tests;
Category!=PostgresVerification selects12 Unit/Integration tests. Optional B2B_POSTGRES_BIN
controls binary discovery; B2B_POSTGRES_TEST_ADMIN may supply a disposable localhost/
postgres admin connection without printing credentials. Sanitized catalog/environment
artifacts are under .artifacts/postgres; TRX results are in ignored test directories.
See [PHASE9-POSTGRESQL-VERIFICATION-REPORT.md](PHASE9-POSTGRESQL-VERIFICATION-REPORT.md)
for evidence, direct answers, reproduction commands and the Phase-9 manifest.
**B2B stops after successful Phase9.**
