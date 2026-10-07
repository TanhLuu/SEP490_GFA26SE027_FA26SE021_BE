# PHASE 4 — Introductions and Connections

Completed 2026-10-07, within services/b2b-networking-service/ only.
Four canonical tables added; Phase 5 not started. Production IAM, member-referral
feature gate, Event verification, contact disclosure and transport remain deferred.
This report describes Phase-4 changes relative to the existing Phase-3 working tree.
The earlier uncommitted Phase-3 files were retained.

## 1. Files changed

Domain Networking aggregates/policies; Application requests, handlers and integration
boundaries; Infrastructure model/repository/transaction; API and OpenAPI;
one new migration/snapshot; tests/fixture; README and this report. Item 45 lists
the Phase-4 manifest. No service outside B2B was modified.

## 2. Migration

Exactly one new migration: 20261007082539_AddIntroductionsAndConnections.
Up adds BusinessIntroduction, Connection, ConnectionContext and ConnectionHistory,
four restrictive internal FKs, canonical pair unique index, status/history indexes
and normal FK indexes. Down drops only these new tables in dependency order.
No previous migration/designer is edited. Phase-1/2 migration SHA-256 hashes remain
identical to the baseline; the existing Phase-3 migration/designer was retained.
The snapshot reflects the expanded model. No startup auto-apply or live DB migration.

## 3. BusinessIntroduction mapping

Ten canonical columns: IntroductionId UUID PK; required IntroducerType varchar(30);
nullable IntroducerId UUID; required FromCompanyId/ToCompanyId UUID;
nullable BusinessNeedId/TradeOpportunityId UUID with internal Restrict FKs;
nullable Message text; required Status varchar(20), CreatedAt timestamptz.
No TenantId, creator account, response dates, expiry or Version.
Canonical types ASSOCIATION, BUSINESS, SYSTEM_SUGGESTION; canonical statuses
PROPOSED, SENT, ACCEPTED, DECLINED, EXPIRED. Human send supports ASSOCIATION/BUSINESS
and starts SENT; no public client-selected status/type or arbitrary IntroducerId.

## 4. Connection mapping

Nine canonical columns: ConnectionId UUID PK; required CompanyAId/CompanyBId/
RequestedByCompanyId UUID, Status varchar(20), RequestedAt timestamptz;
nullable ConnectedAt/ClosedAt timestamptz; Version bigint required default 0.
Version is an EF concurrency token. UNIQUE(CompanyAId,CompanyBId) and Status index.
Zero FKs from Connection; Companies are external identities, not projection parents.
No TenantId, Reason, block/decline actor or source columns.

## 5. ConnectionContext mapping

Six columns: ConnectionContextId UUID PK, ConnectionId UUID required internal FK,
TenantId UUID nullable, SourceType varchar(30) required, SourceRefId UUID nullable,
CreatedAt timestamptz required. SourceType only BUSINESS_NEED, TRADE_OPPORTUNITY,
INTRODUCTION, EVENT, DIRECT. No speculative semantic unique index.
SourceRefId is polymorphic provenance without FK.

## 6. ConnectionHistory mapping

Seven columns: ConnectionHistoryId UUID PK, ConnectionId UUID required internal FK,
FromStatus varchar(20) nullable, ToStatus varchar(20) required,
ChangedByAccountId UUID nullable, Reason text nullable, OccurredAt timestamptz required.
Composite ConnectionId/OccurredAt index. Application append-only; no edit/delete API.
Trusted human mutations populate ChangedByAccountId.

## 7. Final table count

Exactly **16 / 26 business tables**. Existing twelve plus the four above.
EF migrations history is tooling metadata, not table seventeen.
No Message/Conversation/Meeting/Outcome/BusinessCard/AI/Interest/spam table.

## 8. Internal FK count

Exactly **7**: retained NeedScope → Need, OpportunityRequirement → Opportunity,
OpportunityInvitation → Opportunity; new Introduction → Need,
Introduction → Opportunity, Context → Connection, History → Connection.
All Restrict. No public hard deletion of historical parents.

## 9. External FK count

Exactly **0**. No external database queried.
Introducer/Company/Tenant/account IDs are references only; SourceRefId has no FK.

## 10. Unique pair constraint

One physical unique index IX_Connection_CompanyAId_CompanyBId.
Application normalizes the pair before query/create; the database guards reversed/
parallel pair duplication. PostgreSQL pair unique violation maps to safe 409
CONNECTION_PAIR_CONFLICT, never a raw constraint or SQL error.
Real parallel PostgreSQL behavior remains NOT_VERIFIED.

## 11. Introduction Commands/Queries

SendAssociationIntroductionCommand, SendBusinessIntroductionCommand,
AcceptBusinessIntroductionCommand, DeclineBusinessIntroductionCommand;
GetIntroductionQuery and GetIntroductionsQuery.
Company reads include From/To or the introducing BUSINESS Company only.
No Association management read bypass is added.

## 12. Connection Commands/Queries

RequestConnectionCommand, AcceptConnectionCommand, DeclineConnectionCommand,
CloseConnectionCommand, BlockConnectionCommand.
GetConnectionQuery, GetConnectionsQuery, GetConnectionHistoryQuery,
GetB2BInteractionHistoryQuery. Existing CONNECTED request flow handles context addition,
so no unnecessary AddConnectionContextCommand.
All nine commands and six queries/handlers belong to Application.
Controllers map requests to ISender; no controller DbContext or nested MediatR Send.

## 13. Association introduction authorization

Separate IAssociationIntroductionAccess boundary. Trusted account, exact Tenant and
TENANT scope required; BUSINESS_OWNER/wrong Tenant fail. Production
DeferredAssociationIntroductionAccess returns B2B_PERMISSION_CATALOG_DEPENDENCY
until real IAM manager roles/permissions can be verified; no guessed production catalog.
Only the explicit test adapter accepts synthetic Admin/permitted Staff.
Send requires both ACTIVE Companies and ACTIVE memberships in the route Tenant.
IntroducerType=ASSOCIATION, IntroducerId=route TenantId.

## 14. Business referral authorization/feature gate

Trusted BUSINESS_OWNER owns the introducing Company/context. IMemberReferralFeatureGate
is resolved before the DB transaction. Contracts/platform contain no authoritative
member-referral entitlement, so production returns 503
MEMBER_REFERRAL_FEATURE_GATE_DEPENDENCY.
Tests can explicitly enable the synthetic gate; the gate asserts no transaction is open.
Enabled send checks ACTIVE introducing/from/to Companies and memberships in selected
Tenant. IntroducerType=BUSINESS, IntroducerId=trusted Company. No feature flag table,
hard-coded enabled production flag or body-authoritative introducer identity.

## 15. Introduction lifecycle

Authorized human send creates SENT. Only ToCompany BUSINESS_OWNER may respond:
SENT → ACCEPTED or DECLINED. Wrong recipient is not visible (404); repeated response
returns 409. Recipient Company must still be ACTIVE.
No automatic Connection, Context, chat or referral proposal/AI generation.
Canonical PROPOSED/EXPIRED remain reserved, without invented transitions/scheduler.

## 16. Introduction consent gap

INTRODUCTION_MUTUAL_CONSENT_DECISION_REQUIRED. One status cannot represent both
parties' independent consent. Recipient acceptance is not claimed mutual consent.
No Participant/Response table added. No response timestamp can be fabricated.
INTRODUCTION_EXPIRY_POLICY_DECISION_REQUIRED: no ExpiresAt or arbitrary expiry policy.

## 17. Canonical Company pair

One CompanyPair.Create helper compares lowercase standard UUID N-format strings
ordinally and assigns the smaller to A. Same rule for both directions/caller culture.
Empty/self pair returns validation error. Pair storage order is never client-controlled.

## 18. Connection request flow

Authenticate Company owner → normalize/validate pair and context shape → resolve
EVENT proof if applicable before transaction → SERIALIZABLE transaction rechecks
local eligibility and provenance → look up pair.
New pair writes PENDING Version 0, Context, null→PENDING History and Outbox atomically.
Existing PENDING returns stable 409; CONNECTED accepts validated new provenance;
terminal pair rejects reopen. No external HTTP/gRPC call held inside transaction.

## 19. Request reason persistence

Optional Reason is trimmed, max 4,000 and rejects non-whitespace control characters.
It is stored in initial ConnectionHistory.Reason with FromStatus=null, ToStatus=PENDING.
Later lifecycle Reason is stored in the new History row. It is never a Connection
column, canonical Outbox reason store or logged full message.
Do not submit contract/payment/bank/negotiated-price/private contact dossiers.

## 20. Connection lifecycle

PENDING → CONNECTED/DECLINED: non-requesting participant only.
CONNECTED → CLOSED: either participant; set ClosedAt.
PENDING/CONNECTED → BLOCKED: either participant.
Accept sets ConnectedAt. Every successful transition increments Version and
appends History + Outbox in the same commit.
No Conversation/Meeting creation or admin impersonation shortcut.

## 21. Block behavior

BLOCKED is terminal for requests/lifecycle. History records trusted changing account
and optional Reason, without inventing BlockedByCompanyId.
CONNECTION_BLOCK_OWNERSHIP_AND_UNBLOCK_DECISION_REQUIRED.
No unblock or ownership reconstruction from absent metadata.

## 22. Reconnect behavior

DECLINED/BLOCKED/CLOSED cannot create a second pair or silently reopen.
Request returns 409 CONNECTION_REOPEN_POLICY_REQUIRED.
CONNECTION_REOPEN_POLICY_DECISION_REQUIRED remains.
Contexts/history are retained after closing/blocking.

## 23. Version concurrency

ExpectedVersion is required/nonnegative in HTTP lifecycle DTOs.
Domain compares the expected value before mutation and increments Version on success.
EF includes the original Version in update predicates. Stale/affected-row conflicts
return 409 CONNECTION_VERSION_CONFLICT. PostgreSQL serialization/deadlock maps to
safe state conflict; no automatic retry or last-write-wins.
SQLite verifies stale sequential reads; live PostgreSQL races are NOT_VERIFIED.
Context-only additions deliberately do not increment lifecycle Version.

## 24. ConnectionContext validation per source

Reusable Application ConnectionContextValidator, with existing repository visibility:

| Source | Policy |
| --- | --- |
| DIRECT | Null reference; both ACTIVE Companies and ACTIVE memberships in selected Tenant |
| BUSINESS_NEED | Required ID, effective Phase-2 discoverable Need in Tenant for requester; target must own Need |
| TRADE_OPPORTUNITY | Required ID, owner Tenant matches, OPEN/effective, requester visible; target eligible in Tenant |
| INTRODUCTION | Required ACCEPTED referral, exact canonical party pair; ASSOCIATION introducer Tenant matches; related Need/Opportunity visibility rechecked |
| EVENT | Required ID; proof binds Event/Tenant/pair; explicit cross-association permission before shared membership can be waived |

Introduction send validates optional related objects to both parties and Business
introducer; Need owner must be one referred party. No private/hidden provenance bypass.
Business Introduction has no persisted Tenant: provenance checks selected Tenant,
not an invented reconstruction of the original referral Tenant.
DIRECT/unknown AI/QR/reference mismatch returns 400; hidden/missing object returns 404.

## 25. Multi-context behavior

Already CONNECTED: validate current provenance, check exact ConnectionId/TenantId/
SourceType/SourceRefId tuple, add only if absent, return the existing relationship.
No new Connection, requester reset, Version/status change, lifecycle History or event
for a context-only addition. Sequential repeat is idempotent.
Already PENDING: 409 CONNECTION_PAIR_ALREADY_PENDING, with no added context or reset.
No speculative context unique index; CONNECTION_CONTEXT_DUPLICATE_RACE_DECISION_REQUIRED.
PostgreSQL parallel semantic-context characterization remains deferred.

## 26. EVENT context status

Community & Event is a skeleton without a participation/context permission contract.
IEventConnectionVerifier defaults to 503 EVENT_CONNECTION_CONTEXT_VERIFICATION_DEFERRED.
No community_event_db query. Verifier is resolved before transaction; local transaction
rechecks ACTIVE Companies and shared membership unless proof explicitly permits cross-
association. Test-only verifier supplies bound proof and asserts transaction absence.
This proves adapter flow only, not an authoritative production Event policy.

## 27. AI source representation status

AI_CONNECTION_SOURCE_REPRESENTATION_DECISION_REQUIRED.
No AI enum/source column/matching or automatic referral/invitation/connect behavior.

## 28. QR source representation status

QR_CONNECTION_SOURCE_REPRESENTATION_DECISION_REQUIRED.
No QR/BUSINESS_CARD enum, BusinessCard entity or claimed QR provenance.

## 29. Same-association enforcement

Normal sources require ACTIVE local Company projections and ACTIVE memberships for
both participants in the explicitly selected Tenant. Token claims alone prove neither.
Requesting Company must match trusted COMPANY actor context. Self requests prohibited.
No global default connection between arbitrary Companies.

## 30. Cross-association behavior

DIRECT/NEED/OPPORTUNITY/INTRODUCTION requests fail when selected Tenant cannot prove
both memberships. PUBLIC Need does not waive scope. Only an authoritative bound
EVENT proof can explicitly authorize that exception; default verifier is unavailable.
CROSS_ASSOCIATION_CONNECTION_POLICY_DEFERRED remains open.

## 31. ConnectionHistory behavior

Initial request null→PENDING. Each accept/decline/close/block appends prior→next status,
trusted account, sanitized optional Reason and injected UTC timestamp.
No update/delete methods/endpoints for past History. Read requires participant Company;
count/order/Skip/Take execute in SQL with stable timestamp/ID ordering.
Connection/context/history Outbox rollback is tested with injected persistence failure.

## 32. Interaction history behavior

Own Company chronological metadata query over existing Introduction, Connection,
Context and History, using SQL CONCAT/UNION ALL, permission filtering, count and paging.
No InteractionHistory table. Initial request is represented once; transition entries
exclude the initial History row to avoid repeating it.
Introduction entry uses current status at CreatedAt because response time is absent.
No hidden object body retrieval; no other Companies' histories.
B2B_INTERACTION_HISTORY = PARTIAL_PHASE4. FR-139 not fully implemented: Meetings/
Outcomes are future phases. All GETs remain read-only.

## 33. Contact-disclosure status

Company & Membership has no authoritative read/disclosure contract.
CONNECTED_CONTACT_DISCLOSURE_CONTRACT_REQUIRED. No contact fields added to projections,
no contact data cloned or falsely granted by connection status. FR-138 incomplete.
Connection may later supply authorization context to the Company service.

## 34. Anti-spam requirement status

No authoritative threshold/window/quota policy found in contracts/platform services.
CONNECTION_ANTI_SPAM_POLICY_DECISION_REQUIRED. FR-136 not fully implemented.
Self/pair/scope guards enforced; no made-up thresholds, cooldowns, counters or tables.

## 35. Outbox transaction behavior

Locally owned PayloadVersion=1 events under BizConnect.B2BNetworking.*.v1:
BusinessIntroductionSent, BusinessIntroductionResponded, ConnectionRequested,
ConnectionConnected, ConnectionDeclined, ConnectionClosed, ConnectionBlocked.
IntroductionChangedV1 contains IntroductionId/Status.
ConnectionChangedV1 contains ConnectionId/Status/Version.
No Message/Reason/private Company data. One PENDING event per send/response/lifecycle,
same transaction as local mutation; failure rolls back all.
No fake Published state, broker, Notification transport, dispatcher or external call.
Context-only provenance addition has no invented integration event.

## 36. Unit tests added/result

Eight new Facts: canonical pair/self validation; deferred Association/feature/Event
boundaries; recipient introduction lifecycle/no system send; context shape/enums;
Connection terminals/timestamps; participant/requester authorization; stale Version/
sanitized History reason; reusable connected pair/provenance without state reset.
**33 unit PASS, 0 skipped**.

## 37. Integration tests added/result

Ten new Facts: Association/send/context and rollback; three-party Business feature
gate; introduction response/explicit request; atomic connection/context/history/
Outbox and reason; reversed duplicate; recipient acceptance/decline with rollback;
close/block/stale/missing Version/reopen/delete protection; multi-context/privacy/
pagination/read-only interactions; Need/Opportunity visibility/provenance plus deferred
and synthetic Event proof; canonical schema/migration audit.
**41 integration PASS, 0 skipped**. No production fault injection added.
SQLite uses test-only UTC-tick converters; Npgsql schema/migration SQL uses its real
provider model without opening a PostgreSQL connection.

## 38. Final test totals

**74/74 PASS: 33 unit + 41 integration**. Added 18; original 56 remain passing.
No existing test removed/disabled. Earlier phase schema tests remain scoped to their
own table subsets; the Phase-3 no-auto-Connection assertion now checks zero Connection
rows after invitation response, since Connection legitimately exists in Phase 4.

## 39. Build

dotnet restore: PASS, up to date.
dotnet build --no-restore: PASS, **0 warnings / 0 errors**.
No package/project/service references added.

## 40. Format

dotnet format applied. dotnet format --verify-no-changes --no-restore: PASS (exit 0).
Previous migration files preserved.

## 41. EF model drift

dotnet ef migrations has-pending-model-changes --no-build: PASS.
“No changes have been made to the model since the last migration.”
Schema test also asserts no drift and generates the Npgsql migration script.

## 42. PostgreSQL status

POSTGRESQL_REAL_APPLY = NOT_VERIFIED.
POSTGRESQL_CONNECTION_PAIR_CONCURRENCY = NOT_VERIFIED.
POSTGRESQL_CONNECTION_VERSION_CONCURRENCY = NOT_VERIFIED.
Prior projection/opportunity/invitation PostgreSQL statuses remain NOT_VERIFIED.
No SQLite or script result is represented as live PostgreSQL verification.

## 43. Production auth/integration status

Default JWT still disabled and authoritative mappings unverified. Association catalog
still deferred/fail closed. Member referral/Event adapters default unavailable.
Projection transport/Outbox dispatch remain deferred; absent projections deny eligibility.
Contracts/api and contracts/events are placeholders; IAM/Platform/Company/Event APIs
are skeletons without the required authoritative business integrations.
No service outside B2B modified, cross-database query, impersonation header,
production sample membership or fake feature enabled default.
Normal lifecycle/history uses trusted BUSINESS_OWNER Company context only.

## 44. Deferred decisions

Retained Phase-1/2/3:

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

Phase-4 additions:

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

FR-128 and saved-company remain deferred. No decision is bypassed with invented schema.

## 45. Files changed manifest

Paths relative to services/b2b-networking-service/. This is Phase-4 work only;
other Phase-3 dirty/untracked files already present were preserved.

| Path | Change |
| --- | --- |
| README.md | Current sixteen-table behavior, routes, verification and gaps |
| PHASE4-REPORT.md | This report |
| src/BizConnect.B2BNetworking.Domain/Networking.cs | Four canonical entities/pair/text/context/lifecycle policies |
| src/BizConnect.B2BNetworking.Application/Networking/Abstractions.cs | Auth/feature/Event/repository/UoW boundaries, views/events |
| src/BizConnect.B2BNetworking.Application/Networking/ContextValidator.cs | Shared local provenance/eligibility validation |
| src/BizConnect.B2BNetworking.Application/Networking/Commands.cs | Nine requests/mutation logic |
| src/BizConnect.B2BNetworking.Application/Networking/Handlers.cs | Nine command handlers |
| src/BizConnect.B2BNetworking.Application/Networking/Queries.cs | Six queries/handlers and validation |
| src/BizConnect.B2BNetworking.Application/DependencyInjection.cs | New boundaries/helpers registered |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/NetworkingModel.cs | Canonical mappings/FKs/indexes |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/NetworkingRepository.cs | Scoped SQL queries/provenance/history pagination |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/NetworkingUnitOfWork.cs | SERIALIZABLE commit/rollback/conflict mapping |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/B2BNetworkingDbContext.cs | Four DbSets/mapping |
| src/BizConnect.B2BNetworking.Infrastructure/DependencyInjection.cs | Repository/UoW registrations |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007082539_AddIntroductionsAndConnections.cs | New migration |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007082539_AddIntroductionsAndConnections.Designer.cs | New migration metadata |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/B2BNetworkingDbContextModelSnapshot.cs | Expanded snapshot |
| src/BizConnect.B2BNetworking.API/Controllers/NetworkingController.cs | Introduction/Connection/history ISender controllers |
| src/BizConnect.B2BNetworking.API/NetworkingOpenApi.cs | Canonical enums, ExpectedVersion, text bounds/partial-history semantics |
| src/BizConnect.B2BNetworking.API/Program.cs | Schema filter/current phase title |
| tests/BizConnect.B2BNetworking.UnitTests/NetworkingTests.cs | Eight new Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/NetworkingTests.cs | Ten new Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/FoundationFactory.cs | Explicit test-only boundaries/time converters |
| tests/BizConnect.B2BNetworking.IntegrationTests/BusinessNeedTests.cs | Phase-2 schema/migration assertions scoped to its model subset |
| tests/BizConnect.B2BNetworking.IntegrationTests/OpportunityTests.cs | Phase-3 schema subset and no-auto-Connection row assertion |

## Trả lời trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Có đúng 16 business tables không? | CÓ. |
| Có đúng 7 internal FKs không? | CÓ. |
| Có external/cross-database FK không? | KHÔNG. |
| Association introduction có tự tạo Connection không? | KHÔNG. |
| Introduction ACCEPTED có tự biến thành CONNECTED không? | KHÔNG. |
| Member referral có bypass feature gate không? | KHÔNG. |
| SYSTEM_SUGGESTION có tự gửi referral không? | KHÔNG. |
| A→B và B→A có tạo hai Connection không? | KHÔNG. |
| Có UNIQUE canonical Company pair không? | CÓ. |
| Self connection có được phép không? | KHÔNG. |
| Connection request có tạo Context + History atomic không? | CÓ. |
| PENDING requester có thể tự accept request của mình không? | KHÔNG. |
| Accept có tạo Conversation ngay không? | KHÔNG. |
| Stale ExpectedVersion có overwrite Connection mới hơn không? | KHÔNG. |
| Một Connection có hỗ trợ nhiều Context không? | CÓ. |
| SourceRefId có FK polymorphic không? | KHÔNG. |
| EVENT context có query community_event_db không? | KHÔNG. |
| AI source enum có được tự thêm không? | KHÔNG. |
| QR source enum có được tự thêm không? | KHÔNG. |
| Cross-association DIRECT có tự được phép không? | KHÔNG. |
| Contact information có được clone vào B2B projection không? | KHÔNG. |
| Anti-spam threshold có bị tự bịa không? | KHÔNG. |
| Có Conversation/Message/Meeting tables chưa? | KHÔNG. |
| Existing 56 tests có tiếp tục PASS không? | CÓ. |

Dừng tại Phase 4; không bắt đầu Phase 5.
