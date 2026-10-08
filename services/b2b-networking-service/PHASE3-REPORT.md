# PHASE 3 — Trade Opportunities, Invitations, Bookmarks

Completed 2026-10-07. Scope: only `services/b2b-networking-service/`.
Phase 3 is complete within the canonical schema and documented deferred contracts.
Phase 4 is not started. Production integration/auth enablement and real PostgreSQL
verification remain deferred; FR-128 is not fully implemented.

## 1. Files changed

Domain aggregates/policies, Application commands/queries/handlers and actor boundary,
Infrastructure mapping/repository/transaction adapter, API controllers/OpenAPI, one
new migration/snapshot, test fixtures/schema audits, README and this report.
The complete relative-path manifest appears in item 38. Existing migrations are unchanged.

## 2. Migration

`20261007075901_AddTradeOpportunities` adds exactly four tables, two restrictive
internal FKs and the two canonical unique indexes. Down drops only these four
tables in dependency order. Npgsql migration SQL is generated/asserted in tests
without connecting to PostgreSQL. No startup auto-apply.
SHA-256 for the four Phase-1/2 migration/designer files matches the pre-change baseline:
initial 61FB23D9DE0FCA37DF07DF406DB87259CB8E867CB428914E7F3B4225B568A8A1,
initial designer ACC818D6B30775A8E9A3FE3FD08B55E3F3D52DE05A830F633D6B2AF044C72A0B,
Phase 2 4340B27B3C19B64B919B0B37E4017CF773ED1A72EE0A250ADEF5D2C7070B64AD,
Phase-2 designer A025749BA67E4BEC702403D67B8F25FEF15387C52058597BBBFBC6D0BAAA3D8C.

## 3. TradeOpportunity schema/mapping

12 canonical columns: UUID PK TradeOpportunityId; required external UUID TenantId
and trusted CreatedByAccountId; required Title varchar(250), Description text,
SourceType varchar(40), Visibility varchar(30), Status varchar(20);
nullable ExternalPartyName varchar(255), ValidUntil timestamptz;
required CreatedAt/UpdatedAt timestamptz.
No Version, ValidFrom, buyer identity, commercial/contact fields or requirement JSON.
Source types: EXTERNAL_BUYER, TRADE_FAIR, PARTNER_ORG, OTHER.
Visibility: INVITED_ONLY, MEMBERS_ONLY.
Statuses: DRAFT, OPEN, CLOSED, CANCELLED, EXPIRED.
Unknown values fail validation. Description is trimmed, bounded to 20,000 and rejects
non-whitespace control characters. ExternalPartyName is an optional public name,
not a private dossier. Text is data; no executable rule parsing or AI occurs.

## 4. TradeOpportunityRequirement schema/mapping

Five columns: RequirementId UUID PK, TradeOpportunityId UUID FK, RequirementType
varchar(40), RequirementText text, IsMandatory boolean default false, all required.
Types: INDUSTRY, CAPABILITY, MARKET, CERTIFICATION, OTHER.
Lists max 100, text required/trimmed/max 10,000. Exact normalized duplicates collapse.
Criteria support human review; IsMandatory does not automatically enforce eligibility.

## 5. OpportunityInvitation schema/mapping

Seven canonical columns: UUID PK OpportunityInvitationId, required UUID
TradeOpportunityId/CompanyId/InvitedByAccountId, required Status varchar(20),
required InvitedAt timestamptz, nullable RespondedAt timestamptz.
Statuses: PENDING, ACCEPTED, DECLINED, EXPIRED, CANCELLED.
Company/account IDs are external references; no expiry/version column is added.

## 6. SavedOpportunity schema/mapping

Six required columns: UUID PK SavedOpportunityId, UUID AccountId/CompanyId/ObjectId,
ObjectType varchar(30), SavedAt timestamptz.
ObjectType permits only BUSINESS_NEED and TRADE_OPPORTUNITY.
Account and Company come from the trusted actor/context, not body-authoritative IDs.
ObjectId is checked by Application through current visibility queries.

## 7. Final table count

Exactly **12 / 26** business tables. Phase 1 six, Phase 2 two, Phase 3 four.
EF migration history is tooling metadata and not a business table.
No thirteenth table, interest/application table, Connection or later-phase entity exists.

## 8. Internal FK count

Exactly **3**: BusinessNeedScope → BusinessNeed (retained),
TradeOpportunityRequirement → TradeOpportunity and OpportunityInvitation →
TradeOpportunity. All Restrict. Parent hard deletion is not exposed.

## 9. External FK count

Exactly **0**. No cross-database FK, query or write.
SavedOpportunity.ObjectId deliberately has no FK.

## 10. Unique constraints

OpportunityInvitation: TradeOpportunityId + CompanyId.
SavedOpportunity: AccountId + CompanyId + ObjectType + ObjectId.
Existing keys/indexes remain. Requirements have no invented uniqueness constraint.

## 11. CQRS Commands

11 new Application requests with handlers:
CreateTradeOpportunityCommand, UpdateTradeOpportunityCommand,
OpenTradeOpportunityCommand, CloseTradeOpportunityCommand,
CancelTradeOpportunityCommand, InviteCompanyToOpportunityCommand,
AcceptOpportunityInvitationCommand, DeclineOpportunityInvitationCommand,
CancelOpportunityInvitationCommand, SaveOpportunityCommand,
RemoveSavedOpportunityCommand.
Controllers use ISender; handlers invoke the shared Application mutation helper.
There are no nested mediator sends, direct controller DbContext writes or external calls.

## 12. CQRS Queries

Five requests/handlers: GetTradeOpportunitiesQuery, GetTradeOpportunityQuery
(explicit management or business detail mode), SearchAvailableTradeOpportunitiesQuery,
GetMyOpportunityInvitationsQuery, GetSavedOpportunitiesQuery.
Management filters status/sourceType/visibility/keyword; discovery keyword/sourceType;
saved list objectType. Invalid canonical filters/page values return 400.
Counts, visibility, filtering, stable ordering, Skip/Take run in SQL.
Default size 20, maximum 100. Requirement enrichment is limited to the result page.
GETs have no mutations or event publication.

## 13. Association authorization

IAssociationOpportunityAccess is the explicit boundary for a trusted Association
Admin or appropriately permitted Staff in the exact resource Tenant.
Production DeferredAssociationOpportunityAccess rejects missing identity, wrong
Tenant/scope and BUSINESS_OWNER, then fails closed with 503
B2B_PERMISSION_CATALOG_DEPENDENCY when IAM's catalog cannot be proven.
No role/permission string is guessed in production. The synthetic accepting
Admin/Staff permission adapter is registered only by the test fixture.
TenantId comes from route/resource; creator/inviter ID comes from trusted actor.

## 14. Business authorization

BUSINESS_OWNER at COMPANY scope with nonempty trusted account/company identity.
Route Company must match the trusted Company. Discovery and invitation responses
also require ACTIVE local Company and ACTIVE membership in the owner Tenant.
Membership is never inferred from token alone. Own bookmark reads/removals require
both Account and Company. Historical own invitation metadata does not reveal
hidden opportunity bodies; a response still checks current eligibility/availability.

## 15. Opportunity lifecycle

Create DRAFT. DRAFT → OPEN after structural validation and future ValidUntil.
OPEN → CLOSED. DRAFT/OPEN → CANCELLED. DRAFT/OPEN can update.
CLOSED/CANCELLED/EXPIRED are terminal. Closing a DRAFT is rejected.
No parent hard delete and no automatic matching or invitation generation.

## 16. Effective expiry behavior

OPEN and (ValidUntil absent or injected UTC now < ValidUntil) is effective.
At equality/after expiry, discovery, detail, save/list visibility and invite/respond
deny availability. Status may remain OPEN and invitation PENDING.
Queries do not write EXPIRED or create an expiry worker. Management retains history.

## 17. Opportunity concurrency status

No optimistic field/token or Version column. A SERIALIZABLE local transaction
reads state and commits parent/children/events. EF unexpected affected-row conflicts,
PostgreSQL serialization/deadlock and uniqueness failures map to safe 409;
there is no automatic mutation retry. This is not a claim of verified PostgreSQL
race behavior. TRADE_OPPORTUNITY_CONCURRENCY_DECISION_REQUIRED remains open.

## 18. Requirement update transaction

Domain validates the whole replacement before mutating. Unchanged requirement IDs
remain; removed children are explicitly Deleted with orphan auto-deletion disabled;
new application-assigned UUID children are explicitly Added when change detection
discovers them. Parent update, child replacement and staged Outbox share one commit.
Injected Outbox failure proves rollback of the entire replacement/create on SQLite.

## 19. MEMBERS_ONLY visibility

Requires effective OPEN, ACTIVE caller Company and ACTIVE membership in that same
opportunity Tenant. Another Tenant route or token does not broaden access.
Association management is separately authorized.

## 20. INVITED_ONLY visibility

Same eligibility plus a matching invitation for the caller Company with status
PENDING or ACCEPTED. Uninvited, DECLINED, CANCELLED and EXPIRED do not grant normal
discovery. There is no all-Tenant fallback.

## 21. Invite flow

Trusted owner-Tenant manager, effective OPEN parent, ACTIVE target Company and
ACTIVE target membership in that Tenant. Creates PENDING invitation with trusted
InvitedByAccountId and clock InvitedAt. Invitation + Outbox commit together.
Manager cancellation changes only PENDING → CANCELLED; history is retained.

## 22. Accept/decline flow

Only invited Company's BUSINESS_OWNER. Invitation must be PENDING, parent effectively
OPEN and current Company/membership eligible. Changes to ACCEPTED/DECLINED and sets
RespondedAt. Invitation + Outbox atomic. Another Company's invitation returns 404;
wrong route context is forbidden. No Connection, capability submission or interest row.

## 23. Duplicate invite handling

Pre-check returns stable 409 DUPLICATE_OPPORTUNITY_INVITATION. PostgreSQL unique-index
violation on the canonical pair maps to the same safe code; historical pair still
cannot be reinvited as a second row. No raw DB text is returned.
Real PostgreSQL parallel duplicate verification is NOT_VERIFIED.

## 24. SavedOpportunity behavior

Bookmarks only. Save validates the referenced object and its current discovery
visibility; nonexistent/private/invisible returns SAVED_OBJECT_NOT_VISIBLE (404).
Canonical unique tuple enforces one own bookmark; duplicate 409. Another account
even in the same Company cannot list/remove it. Unsave deletes only the bookmark,
without modifying the referenced object, invitation, lifecycle or interest.

## 25. Bookmark visibility enforcement

Save/list use the same underlying rules: effective visible TradeOpportunity, or
Phase-2 normal BusinessNeed discovery via at least one explicit eligible scope.
PRIVATE BusinessNeeds are excluded even for their owner through bookmark discovery.
No anonymous/global PUBLIC rule is introduced.
Listing SQL filters invisible bookmarks before count/page/title projection. Hidden,
closed, paused or expired objects therefore reveal neither metadata/title nor count.
Own bookmark removal remains available after the referenced object is hidden.

## 26. Interest requirement status

OPPORTUNITY_INTEREST_REPRESENTATION_DECISION_REQUIRED.
No OpportunityInterest/Application/Submission entity, table, payload hack or endpoint.
Bookmark is not interest; accepted invitation is not unsolicited interest or a
capability submission. **FR-128 is not fully implemented.**

## 27. Saved-company requirement status

SAVED_COMPANY_REPRESENTATION_DECISION_REQUIRED.
No COMPANY ObjectType and no SavedCompany table. The saved-company requirement
is not claimed complete.

## 28. Outbox transaction behavior

Locally owned v1 event types under BizConnect.B2BNetworking:
TradeOpportunityCreated/Updated/Opened/Closed/Cancelled.v1 and
OpportunityInvitationCreated/Responded/Cancelled.v1 (each with full namespace prefix).
PayloadVersion 1. OpportunityChangedV1: TradeOpportunityId, TenantId, Status, UpdatedAt.
InvitationChangedV1: OpportunityInvitationId, TradeOpportunityId, CompanyId, Status,
RespondedAt. No descriptions/private contact fields. One PENDING event per successful
opportunity/invitation mutation; same transaction as business rows, rollback on failure.
Bookmark mutations add no invented producer contract. No fake publication, broker,
dispatcher, consumer or lease fields.

## 29. Unit tests added/result

Eight new Facts: create validation/canonical schema; deferred Association access;
lifecycle/terminals; requirement normalization/validation-before-mutation;
MEMBERS_ONLY; INVITED_ONLY; invitation response ownership/state; bookmark canonical
types and absence of interest semantics. **25 unit tests PASS**, zero skipped.

## 30. Integration tests added/result

Ten new Facts cover trusted create/manager boundaries, failure rollback and requirement
replacement, lifecycle/history, eligible members/pagination, invited-only response
visibility, target eligibility/duplicate invite, response authorization/rollback,
bookmark visibility/ownership/unsave, effective expiry without read writes, and
canonical Npgsql schema/migration/no drift/no future-phase tables.
**31 integration tests PASS**, zero skipped. SQLite persistence is isolated per factory.
Test-only timestamp converters and IAM adapter never affect production mappings.

## 31. Total tests

**56/56 PASS: 25 unit + 31 integration.** Original 38 tests continue PASS.
Existing schema assertions identify their Phase-1/2 subsets in the now-expanded
model; no original test was deleted or disabled.
Test host uses the approved unrestricted Windows run for Event Log access.

## 32. Build

dotnet restore: PASS, up-to-date.
dotnet build --no-restore: PASS, **0 warnings / 0 errors**.
No new package, other service reference, architecture layer or integration added.

## 33. Format

dotnet format applied; dotnet format --verify-no-changes --no-restore: PASS (exit 0).
Previous migration/designer hashes remain identical.

## 34. EF drift

dotnet ef migrations has-pending-model-changes --no-build: PASS.
“No changes have been made to the model since the last migration.”
Npgsql schema/migration assertions also run with the real provider model.

## 35. PostgreSQL status

POSTGRESQL_REAL_APPLY = NOT_VERIFIED.
POSTGRESQL_PROJECTION_IDEMPOTENCY = NOT_VERIFIED (retained).
POSTGRESQL_TRADE_OPPORTUNITY_CONCURRENCY = NOT_VERIFIED.
POSTGRESQL_INVITATION_CONCURRENCY = NOT_VERIFIED.
SQLite and SQL-generation results are not evidence of a live PostgreSQL run.

## 36. Production auth/integration status

IAM_JWT_CONTRACT_DEPENDENCY and B2B_PERMISSION_CATALOG_DEPENDENCY remain.
JWT is disabled by default; trusted actor mappings remain unverified unless explicitly
configured with authoritative IAM definitions. Association management still fails
closed even with an otherwise scoped token while its permission catalog is absent.
COMPANY_MEMBERSHIP_PROJECTION_TRANSPORT = DEFERRED. Local eligibility fails closed
when projections are absent. No external service modified, database accessed, sample
production membership seeded, authentication weakened or broker contract invented.
Outbox dispatch remains deferred.

## 37. Deferred decisions

All Phase-1/2 decisions preserved:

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

Phase-3 additions:

- OPPORTUNITY_INTEREST_REPRESENTATION_DECISION_REQUIRED
- SAVED_COMPANY_REPRESENTATION_DECISION_REQUIRED
- TRADE_OPPORTUNITY_CONCURRENCY_DECISION_REQUIRED
- TRADE_OPPORTUNITY_EXPIRY_MATERIALIZATION_DECISION_REQUIRED
- OPPORTUNITY_INVITATION_EXPIRY_DECISION_REQUIRED

## 38. Files changed manifest

All paths relative to services/b2b-networking-service/:

| Path | Change |
| --- | --- |
| README.md | Current ownership, schema, routes, gaps and verification |
| PHASE3-REPORT.md | This report |
| src/BizConnect.B2BNetworking.Domain/TradeOpportunity.cs | Four entities, canonical policies/lifecycle |
| src/BizConnect.B2BNetworking.Application/DependencyInjection.cs | Mutation helper and deferred access registration |
| src/BizConnect.B2BNetworking.Application/Opportunities/Abstractions.cs | Auth/repository/transaction interfaces, views and local event contracts |
| src/BizConnect.B2BNetworking.Application/Opportunities/Commands.cs | Eleven requests and shared mutation logic |
| src/BizConnect.B2BNetworking.Application/Opportunities/Handlers.cs | Eleven command handlers |
| src/BizConnect.B2BNetworking.Application/Opportunities/Queries.cs | Five queries/handlers and validation |
| src/BizConnect.B2BNetworking.Infrastructure/DependencyInjection.cs | Repository/UoW registrations |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/B2BNetworkingDbContext.cs | Four DbSets and mapping |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/BusinessNeedRepository.cs | Reusable existing discovery predicate for bookmarks |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/TradeOpportunityModel.cs | Canonical four-table mappings |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/OpportunityRepository.cs | SQL visibility and bounded queries |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/OpportunityUnitOfWork.cs | Atomic SERIALIZABLE persistence/conflict mapping |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007075901_AddTradeOpportunities.cs | New migration |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007075901_AddTradeOpportunities.Designer.cs | New migration metadata |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/B2BNetworkingDbContextModelSnapshot.cs | Expanded snapshot |
| src/BizConnect.B2BNetworking.API/Controllers/TradeOpportunitiesController.cs | Manager, business discovery, invitation and bookmark ISender controllers |
| src/BizConnect.B2BNetworking.API/OpportunityOpenApi.cs | Canonical enums, bounds, bookmark/criteria semantics |
| src/BizConnect.B2BNetworking.API/Program.cs | Schema filter registration and current API title |
| tests/BizConnect.B2BNetworking.UnitTests/OpportunityTests.cs | Eight new unit Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/OpportunityTests.cs | Ten new integration Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/FoundationFactory.cs | Test-only manager adapter/timestamp converters |
| tests/BizConnect.B2BNetworking.IntegrationTests/FoundationTests.cs | Keep original foundation schema assertion scoped to its six tables |
| tests/BizConnect.B2BNetworking.IntegrationTests/BusinessNeedTests.cs | Keep original Phase-2 schema/migration assertions scoped to that phase |

## Trả lời trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Có đúng 12 business tables không? | CÓ. |
| Có đúng 3 internal FKs không? | CÓ. |
| Có cross-database FK không? | KHÔNG. |
| TradeOpportunity có Version column không? | KHÔNG. |
| Có tự thêm optimistic concurrency field không? | KHÔNG. |
| External buyer có trở thành top-level actor không? | KHÔNG. |
| Association actor có phải người tạo Opportunity không? | CÓ; production vẫn fail closed khi chưa xác minh IAM. |
| BUSINESS_OWNER có tự tạo Association TradeOpportunity không? | KHÔNG. |
| Requirements có nằm trong JSON không? | KHÔNG. |
| INVITED_ONLY có hiển thị cho toàn bộ Tenant không? | KHÔNG. |
| MEMBERS_ONLY có yêu cầu ACTIVE Membership cùng Tenant không? | CÓ. |
| Duplicate Company invitation có tạo hai rows không? | KHÔNG; unique constraint bảo vệ. |
| Accept invitation có tự tạo Connection không? | KHÔNG. |
| AI có tự gửi invitation không? | KHÔNG. |
| SavedOpportunity có FK tới polymorphic object không? | KHÔNG. |
| Bookmark có được coi là expression of interest không? | KHÔNG. |
| Có tạo OpportunityInterest table không? | KHÔNG. |
| FR-128 có được claim fully implemented không? | KHÔNG. |
| Có thêm COMPANY ObjectType vào SavedOpportunity không? | KHÔNG. |
| Có tạo Phase-4 Connection tables chưa? | KHÔNG. |
| Existing 38 tests có tiếp tục PASS không? | CÓ. |

Dừng tại Phase 3.

