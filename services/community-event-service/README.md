# CommunityEvent Service

- Responsibility: Communities and event lifecycle.
- Database: `community_event_db` (exclusive ownership).
- Technology: .NET 8, ASP.NET Core controllers, EF Core 8, PostgreSQL 18.
- Status: Phases 1–7 Community-side implemented, including CQRS, QR check-in, Attendance, offline sync and human-reviewed Event Planning. Production AI transport remains deferred.
- Current schema: **24 business tables, 23 internal foreign keys**, excluding `__EFMigrationsHistory`.

Phase 8 final PostgreSQL verification is complete on **PostgreSQL 18.1 (Windows x64)**.
**253/253 tests PASS**: 120 unit + 117 regular integration + 16 PostgreSQL integration.
No production code, public API, business rules, schema or migrations changed.
See [PHASE8-POSTGRESQL-VERIFICATION-REPORT.md](PHASE8-POSTGRESQL-VERIFICATION-REPORT.md)
for physical catalog evidence, race results, transaction mechanisms and remaining limits.

Phase 6.5A adds logical CQRS with MediatR for Content and Survey. See
[PHASE6.5A-REPORT.md](PHASE6.5A-REPORT.md) for verification and the changed-file manifest.
Phase 6.5B completes Voting, Event/Registration, Billing notice handlers and Check-in/Attendance.
See [PHASE6.5B-REPORT.md](PHASE6.5B-REPORT.md) for the current verification and manifest.

Phase 6.5C audits the complete CQRS architecture and removes superseded provisional
Company/Membership and synchronous Billing interfaces. See
[PHASE6.5C-REPORT.md](PHASE6.5C-REPORT.md) for the current audit and verification.
QR request, command and token receipt diagnostic strings redact secrets; JSON stays unchanged.
This is defense in depth for string logging, not permission to serialize/destructure payloads.

All eight business controllers inject only `ISender`. Requests and handlers live together
under `Application/{Feature}/{Commands,Queries}/{UseCase}/`. API registers MediatR
by scanning only the Application assembly. Existing DTOs, authorization, domain validation
and repository abstractions remain the contract. No production pipeline behaviors, generic
transaction/retry behavior, notifications, separate databases or projections are added.

Article lifecycle handlers append Outbox and save the aggregate in one existing unit of work.
Survey handlers preflight detached snapshots and call membership before acquiring the root
lock; locked callbacks recheck lifecycle/audience and commit the entire aggregate.
Results retain the root lock for a consistent snapshot but do not call SaveChanges.
No schema or public API changes are part of this refactor.

Voting open resolves eligibility before the root-lock transaction, then rechecks the draft
and atomically persists eligibility/participation plus OPEN. Cast keeps participation and
ballot writes together. Voting results use the same lock without SaveChanges.
Registration and check-in retain the Event root transaction and database uniqueness guards.
`AttendanceRecorder` shares insertion/duplicate handling across QR, manual and offline commands.
Billing commands share `EventFeeInboxProcessor` for envelope validation, Inbox deduplication
and the registration transaction; individual handlers apply each existing notice kind.
The four kinds remain invoice-created, payment-verified, invoice-rejected and payment-failed.
Invoice-created does not confirm a paid registration; verified payment does.
There is still no production Billing transport or public payment-confirmation endpoint.
A future authenticated transport must map its envelope into the matching Application command
and call ISender with its cancellation token. Notice Kind must match the command type.

## Layers

Domain contains domain code only, with no framework dependencies.
Application references Domain. Infrastructure references Application and Domain.
API composes Application and Infrastructure.
UnitTests reference Domain and Application; IntegrationTests reference API and Infrastructure.
No project or database dependencies on other services are permitted.

## Local commands

Run from this service directory:

```powershell
dotnet restore BizConnect.CommunityEvent.sln
dotnet build BizConnect.CommunityEvent.sln --no-restore
dotnet test BizConnect.CommunityEvent.sln --no-build
dotnet run --project src/BizConnect.CommunityEvent.API -- --environment Development --urls http://localhost:5103
```

Endpoints: anonymous `/health` (process liveness), anonymous `/health/ready`
(both integration tables accessible), authenticated `/api/system/info`, and
`/swagger` (Development only). Swagger includes a Bearer security definition.
Tests require no running PostgreSQL database. SQLite verifies relational persistence;
Npgsql verifies model metadata and generated migration SQL without opening a connection.
Set `ConnectionStrings__DefaultConnection` through environment variables or a secret store.
No credentials are committed, including in Development.
No startup database creation or migrations run. HTTPS redirection is opt-in via
`HttpsRedirection__Enabled=true` when TLS is configured.

## Phase 1 configuration and identity

Required environment variables:

- `ConnectionStrings__DefaultConnection`: PostgreSQL connection for this service's own
  `community_event_db`. Use a dedicated database role with no access to other service databases.
- `Jwt__Issuer`, `Jwt__Audience`: exact trusted issuer and resource audience.
- `Jwt__SigningKey`: externally supplied HS256 key with at least 32 UTF-8 bytes.
  Use secret storage and coordinate rotation with IAM. This service never issues tokens.

Startup fails closed when required JWT settings are missing. Issuer, audience,
signature, HS256 algorithm, expiration and lifetime are validated (30-second clock skew).
All controller endpoints require authentication by fallback policy.

Inspection found no implemented IAM token convention in the repository. The explicit
consumer claim contract below must be agreed with IAM before production integration;
it is not a claim that IAM already issues these fields. Inbound claim mapping is disabled.

| Raw claim | Meaning |
| --- | --- |
| `sub` | AccountId UUID |
| `role` | Single role, e.g. ASSOCIATION_ADMIN, CUSTOM, BUSINESS_OWNER |
| `tenant_id` | TenantId UUID |
| `unit_id` | Optional UnitId UUID |
| `company_id` | Optional CompanyId UUID |
| `permission` | Repeated exact permission codes |
| `scope_type` | TENANT or UNIT for CUSTOM staff |

`ICurrentActor` reads authenticated claims only. Invalid, empty, missing or duplicate
scalar claims produce absent values; request bodies never supply trusted identity.
`ICommunityAccessAuthorizer.EnsureTenantPermission` requires a valid account and matching
tenant. ASSOCIATION_ADMIN receives an explicit administrative baseline for its tenant.
CUSTOM staff need an explicit known permission and matching TENANT/UNIT scope. UNIT
staff must receive a non-null matching resource unit. Unknown permissions are denied.
BUSINESS_OWNER and SUPER_ADMIN never implicitly receive association administrative access.

Consumer identifiers (no local Permission table or IAM seed edits):
`COMMUNITY_CONTENT_READ`, `COMMUNITY_CONTENT_MANAGE`,
`COMMUNITY_SURVEY_READ`, `COMMUNITY_SURVEY_MANAGE`, `COMMUNITY_SURVEY_RESPOND`,
`COMMUNITY_VOTING_READ`, `COMMUNITY_VOTING_MANAGE`, `COMMUNITY_VOTING_CAST`,
`COMMUNITY_EVENT_READ`, `COMMUNITY_EVENT_MANAGE`, `COMMUNITY_EVENT_REGISTER`,
`COMMUNITY_EVENT_CHECKIN`, `COMMUNITY_EVENT_ATTENDANCE_READ`, `COMMUNITY_EVENT_AI_PLAN`.
The transitional admin baseline excludes RESPOND, CAST and REGISTER: those need future
company/eligibility checks. Tenant claims do not establish tenant activity or entitlement.
Future resource handlers must load authoritative resource ownership and pass its tenant/unit;
the authorizer cannot establish resource ownership from a caller-supplied ID alone.
Business-owner interactions will additionally require validated company/membership context.

## Integration persistence

Migration: `20261005150654_AddCommunityEventIntegrationCore`.
This unchanged Phase 1 migration creates the first **2** application tables:
`inbox_messages` and `outbox_messages`, with no foreign keys.
Phase 2 adds four content tables and Phase 3 adds seven Survey tables; the current total is
**13**, excluding `__EFMigrationsHistory`.
Both have UUID EventId primary keys, required versioned JSONB payloads, UTC timestamptz,
bounded varchar metadata, status checks, retry count default 0 and the requested
(status, received_at)/(status, occurred_at) indexes. Outbox persists `published_at`.

Domain factories validate envelopes and normalize timestamps to UTC. Failed messages
can complete on retry. PROCESSED/PUBLISHED are terminal; repeat completion keeps the
first completion time. MarkFailed increments RetryCount and accepts sanitized diagnostics.
Inbox/Outbox have no PROCESSING status, Version, NextAttemptAt, ClaimToken, LeaseUntil, ClaimedBy,
ProcessingToken, retry scheduler, transport publisher or hosted dispatcher.
`IntegrationPayload.Serialize` accepts explicit JSON event documents, never EF object graphs.

`IInboxRepository.ReceiveAsync` atomically inserts PENDING using PostgreSQL
`ON CONFLICT (event_id) DO NOTHING`. It returns false for an existing EventId, including
pending/failed messages, so duplicate delivery must not execute side effects again.
It neither commits a caller-owned transaction nor flushes unrelated tracked changes.
`FindAsync` loads a tracked message for MarkProcessed/MarkFailed and unit-of-work saving.
EventId uniquely identifies an immutable event; semantic duplicate/conflict inspection
and controlled recovery of failed/pending inbox messages belong to a future real consumer.

When consumers are introduced, begin a transaction on the shared DbContext, receive,
apply local mutations, mark processed, append output events and save/commit together.
On duplicate, skip side effects. Never commit receipt and then perform unguarded side
effects outside that transaction. Failure recording after rollback requires its own
explicit recovery design; Phase 1 provides persistence primitives, not a consumer loop.

`IOutboxRepository.Append` only tracks an event; `ICommunityUnitOfWork` is the same scoped
DbContext, so business changes and events can commit atomically. GetUnpublishedAsync
orders PENDING/FAILED messages and limits batches to 1–100 at the database.
Retrieval is **not an exclusive claim**. Future dispatchers must verify PostgreSQL
transactional locking (e.g. FOR UPDATE SKIP LOCKED) before multi-instance operation.
MarkPublished is called only after real transport acknowledgement. Delivery remains
at least once, so downstream consumers must be idempotent. SQLite tests do not prove
PostgreSQL locking, JSONB semantics or multi-instance behavior; timestamp ordering in
this repository is a PostgreSQL query, not a portable SQLite dispatcher implementation.

## Other foundations and external boundaries

`PageRequest` defaults to 20, caps size at 100 and validates offset overflow; future
queries must apply Skip/Take in SQL. `IVersionedEntity` opts future business entities
into a BIGINT concurrency token named version. SaveChanges initializes/increments it;
the loaded original version participates in the update predicate. Detached updates must
set the client's expected original version explicitly. Inbox/Outbox do not implement it.

ProblemDetails maps validation/authentication/authorization/not-found/conflict or
concurrency/external-unavailable/unexpected failures to 400/401/403/404/409/503/500.
Responses carry a server traceId and generic titles; exceptions are not exposed.
The custom handler logs status and trace only, and raw framework exception logging is
disabled. Do not enable EF sensitive-data logging or log JWTs, credentials or payloads.

Current external boundaries are feature-specific: IContentMembershipBoundary,
IVotingFeatureGate/IVotingEligibilityProvider/IVotingMembershipResolver,
IEventParticipantBoundary and IEventFeeConfigurationBoundary. Default adapters fail closed.
The unreferenced Phase 1 ICompanyMembershipContextService/MembershipContext and synchronous
IBillingIntegration were removed in Phase 6.5C after these paths replaced their responsibilities.
Billing invoice requests use Outbox; verified notices use trusted integration Commands.
Billing still owns amounts, rules, invoices, payment verification and refunds.

Phase 7 activates IAiEventPlanningClient with a registered unavailable adapter (503).
EventPlanProposal is a bounded Application DTO; proposals cannot mutate or publish Events.
See [PHASE7-REPORT.md](PHASE7-REPORT.md) for Community-side verification and transport blockers.
Production external transports remain deferred; no external DB queries or source entity
copies are present.

## Verification commands

Run in this directory, with a .NET 8-compatible EF CLI installed:

```powershell
dotnet restore BizConnect.CommunityEvent.sln
dotnet build BizConnect.CommunityEvent.sln --no-restore
dotnet test tests/BizConnect.CommunityEvent.UnitTests --no-build
dotnet test tests/BizConnect.CommunityEvent.IntegrationTests --no-build
dotnet format BizConnect.CommunityEvent.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project src/BizConnect.CommunityEvent.Infrastructure --startup-project src/BizConnect.CommunityEvent.API --no-build
```

The design-time factory permits migration generation/model checks without credentials.
For an explicitly configured development database only, review the generated SQL and run:

```powershell
dotnet ef database update --project src/BizConnect.CommunityEvent.Infrastructure --startup-project src/BizConnect.CommunityEvent.API
```

Never auto-apply migrations on production startup.

## Documentation decisions and deferred work

- **ARTICLE_HISTORY_DECISION_REQUIRED** (Phase 1 decision A): current persistence supports
  DRAFT/PUBLISHED/ARCHIVED only. Full editable published-content history and unpublish
  need a database/product decision. No ArticleHistory, ArticleVersion, UNPUBLISHED,
  history JSON or Outbox-as-business-history was added. Published/archived editing returns 409.
- **ANONYMOUS_SURVEY_DUPLICATE_PREVENTION_DECISION_REQUIRED** (Phase 1 decision B):
  canonical persistence has no participation/token mechanism. Anonymous submissions
  are not guaranteed exactly once; no hidden respondent identity is retained.
- **DOCUMENTATION_DECISION_REQUIRED C:** TARGETED Event visibility lacks EventAudience.
- **D:** Both Outbox.PublishedAt and Article.PublishedAt are implemented and persisted.
- **UNIT_CONTENT_OWNERSHIP_DECISION_REQUIRED:** the authorizer still supports TENANT/UNIT.
  Article has no canonical unit owner representation; all Phase 2 management operations
  therefore deny UNIT-scoped staff (403). An ORGANIZATION_UNIT audience is a recipient,
  never ownership. No speculative organization_unit_id column was added.

Implementation stops at Phase 3. Voting, Event, registration, QR, attendance,
offline sync, fees, AI-planning and notification delivery transport remain deferred.

## Phase 2: Community Content

Migration `20261005153834_AddCommunityContent` adds only:

| Table | Keys and constraints |
| --- | --- |
| content_categories | UUID CategoryId; unique (tenant_id, name), case-sensitive; ACTIVE/INACTIVE. No Version or UpdatedAt. |
| articles | UUID ArticleId; optional CategoryId; BIGINT Version concurrency token; persisted PublishedAt; DRAFT/PUBLISHED/ARCHIVED and PUBLIC/MEMBERS_ONLY/TARGETED checks. |
| article_audiences | UUID ArticleAudienceId; ArticleId; unique (article_id, audience_type, audience_id); exact ACCOUNT/COMPANY/MEMBERSHIP_TIER/ORGANIZATION_UNIT types. |
| article_media | UUID ArticleMediaId; ArticleId; IMAGE/FILE/VIDEO_LINK metadata and SortOrder default 0; no binary data. |

Exactly **3 internal FKs** exist: Article -> ContentCategory (RESTRICT), ArticleAudience
-> Article and ArticleMedia -> Article (explicit CASCADE for dependent cleanup).
There are no delete endpoints for categories/articles; controlled draft updates may
replace child rows. No external identifier has a database FK or a shadow entity.
Deactivating a category never deletes articles or removes historical CategoryId.
New/reassigned categories must be ACTIVE in the same tenant. An unchanged historical
reference remains valid after the category becomes inactive.

### Management endpoints

All routes below require JWT and the correct tenant. Reads require
`COMMUNITY_CONTENT_READ`; writes require `COMMUNITY_CONTENT_MANAGE`.
ASSOCIATION_ADMIN has the existing baseline; CUSTOM staff require the explicit
permission and TENANT scope. UNIT scope is denied pending the ownership decision.
BUSINESS_OWNER/SUPER_ADMIN never gain management permission implicitly.
Wrong tenant scope returns 403 before lookup; unknown IDs in an authorized tenant
return generic 404, even when the ID exists in another tenant.

| Method | Route |
| --- | --- |
| POST, GET | /api/tenants/{tenantId}/content/categories |
| GET, PUT | /api/tenants/{tenantId}/content/categories/{categoryId} |
| POST | /api/tenants/{tenantId}/content/categories/{categoryId}/deactivate |
| POST, GET | /api/tenants/{tenantId}/articles |
| GET, PUT | /api/tenants/{tenantId}/articles/{articleId} |
| POST | /api/tenants/{tenantId}/articles/{articleId}/publish |
| POST | /api/tenants/{tenantId}/articles/{articleId}/archive |

Category POST/PUT accepts `{ "name": "News", "description": null }`.
Create defaults ACTIVE; duplicate names in the same tenant return 409, backed by
the database unique index. Identical names in different tenants are allowed.

Article create accepts only editable data:

```json
{
  "categoryId": null,
  "title": "Community update",
  "summary": "A short summary",
  "body": "Article content",
  "visibility": "PUBLIC",
  "audiences": [],
  "media": [
    { "mediaType": "FILE", "fileName": "agenda.pdf", "objectKey": "tenant/agenda.pdf", "sortOrder": 0 }
  ]
}
```

AuthorAccountId comes from ICurrentActor.AccountId; TenantId comes from the authorized
route. Client-supplied server fields are not part of the input DTO and cannot override
IDs, author, timestamps, lifecycle or Version. Responses are DTOs, never EF entities.
Create returns DRAFT, Version 1 and no PublishedAt.

PUT accepts `{ "version": 1, "content": { ...editable fields above... } }`.
Collections are full replacements; omitted/null audiences or media mean empty.
An unchanged audience target keeps its row identity. Changing TARGETED to PUBLIC
or MEMBERS_ONLY removes targets atomically; supplying audiences with either
non-targeted visibility is invalid (400). TARGETED always requires 1–200 unique valid
audiences. Media is limited to 50 entries. Title is limited to 300 characters,
body to 1,000,000 and summary to 10,000 at the application/domain boundary.

Publish/archive accept `{ "version": 1 }`, using the latest returned Version.
Only DRAFT -> PUBLISHED and PUBLISHED -> ARCHIVED are allowed. Publish records UTC
PublishedAt; archive preserves it. Update/publish/archive use the loaded and expected
Version in EF's concurrency predicate, then increment once per aggregate mutation.
Child-only updates also contend on Article.Version. Stale versions, repeated transitions,
draft archive and all edits after publishing return 409. Article opts into the existing
save-time version strategy explicitly, keeping Domain independent of Application.

Create + initial audience/media, update + child replacement, publish + Outbox, and
archive + Outbox each use one shared scoped DbContext and one SaveChanges transaction.
An exception rolls back all persisted changes. No synchronous external delivery occurs
inside this transaction. Tests inject failures after real SQL inserts to verify rollback.

### Consumer reads and visibility

| Method | Route |
| --- | --- |
| GET | /api/tenants/{tenantId}/content/feed |
| GET | /api/tenants/{tenantId}/content/feed/{articleId} |

Anonymous public browsing is **not enabled**. A valid authenticated account can read
PUBLISHED/PUBLIC content without active membership, including another tenant's public
content. DRAFT and ARCHIVED are hidden from consumer listing/detail. Ineligible or
unknown detail requests return generic 404 without identifying another tenant's content.
Management access uses management endpoints and never impersonates a business member.

- MEMBERS_ONLY requires authoritative active membership in the requested tenant.
- TARGETED needs at least one match. ACCOUNT uses authenticated AccountId.
  COMPANY requires matching claimed CompanyId **and** upstream-verified account/company
  association, usable company and active tenant membership. MEMBERSHIP_TIER and
  ORGANIZATION_UNIT require active membership plus a verified matching tier/unit.
- A matching ACCOUNT target can authorize without a membership lookup. Unverified JWT
  tenant/company/tier/unit values never prove eligibility for the other target types.
- Unknown/unavailable membership verification fails closed with generic 503.

Article lists accept bounded `page`/`pageSize` (1-based, default 20, maximum 100),
`status`, `visibility`, `categoryId`, `publishedFrom`, `publishedTo` (inclusive UTC bounds).
Consumer status can only be PUBLISHED. Categories use bounded page/pageSize.
Tenant, publication status, filters and reader eligibility are translated to SQL **before**
COUNT/OFFSET/LIMIT. Summaries omit body/media/audience graphs; detail loads the graph.
Stable ordering uses CreatedAt descending then ArticleId.

A mixed consumer list requests upstream verification if its filtered candidate set contains
membership-dependent content; an unavailable dependency returns 503 for the list.
`?visibility=PUBLIC` works independently of that dependency. No post-page in-memory
filtering or unbounded article loading is used.

### Company/Membership boundary and media

`IContentMembershipBoundary` is an Application contract with no transport-generated types.
Its production default, `UnavailableContentMembershipBoundary`, always throws dependency
unavailable when called. This is a fail-closed placeholder, not fake success.
No authoritative API/event contract was available to implement a real connector.
Positive test fakes live only in test projects.

A future authenticated connector must implement:

- `ValidateAudienceAsync`: validate ACCOUNT tenant eligibility, COMPANY usability and
  active tenant membership, or tier/unit ownership by the tenant. Create, draft update
  and publish revalidate every target; false returns 400, unavailable returns 503.
- `ResolveReaderAsync`: validate account-to-company association and active membership,
  returning a tenant/account/company-bound context and verified tier/unit IDs. The
  service rejects mismatched contexts with 503. Connector timeouts/transport errors must
  become ExternalDependencyUnavailableException without exposing remote details.

No database from another service is queried. No Company/Membership projection table is
introduced. Until the connector is implemented, PUBLIC flows and management of
MEMBERS_ONLY work; TARGETED writes and membership-dependent reads return 503.

Media is metadata only. IMAGE/FILE require a bounded relative object key without URL,
query string, traversal or data/base64 scheme; VIDEO_LINK requires an absolute HTTPS
URL without credentials and cannot carry ObjectKey. FileName/ObjectKey/ExternalUrl
limits are 255/500/1000; SortOrder is nonnegative. The service does not fetch video URLs,
store file bytes, upload files, issue signed URLs or claim that an object exists.
Object existence/access validation and binary upload transport require future storage
integration. Clients must render Body/Title/Summary as untrusted content rather than
inserting unsanitized HTML.

### Content Outbox contract

`CommunityArticlePublished` and `CommunityArticleArchived` use PayloadVersion 1,
AggregateType Article and AggregateId ArticleId. The bounded JSON payload contains only
`eventId`, `tenantId`, `articleId`, `occurredAt` (UTC), `articleVersion`.
No body, media secret, private URL or business history is embedded. Events remain PENDING
until a real transport publishes them; Phase 2 adds no dispatcher or notification transport.

### Phase 2 verification scope

The suite covers authenticated HTTP behavior, tenant isolation, target eligibility,
real EF optimistic concurrency, database unique indexes, SQL-side pagination,
and rollback after outbox/child insert failures. SQLite uses a test-only UTC-ticks
converter for timestamps; production Npgsql continues to map timestamptz.
Npgsql model checks confirm six tables, three internal FKs, four new migration tables
and no drift. These checks do **not** claim a real PostgreSQL migration apply.
See PHASE2-REPORT.md for executed commands, exact results and the file manifest.

## Docker

See the Phase 3 Survey section below for the additional APIs and design decisions.

Run from the repository root:

```powershell
docker build -f services/community-event-service/Dockerfile -t bizconnect-community-event .
```

The build context is the repository root to include Directory.Build.props.
The image builds only this service and listens on port 8080.
The root .dockerignore controls this build context.

## Phase 3: Survey

Migration `20261005200225_AddCommunitySurveys` adds exactly seven tables:
`surveys`, `survey_audiences`, `survey_questions`, `survey_options`,
`survey_responses`, `survey_answers`, `survey_answer_options`.
Current model: **13 application/business tables**, **11 internal FKs** (3 Content + 8 Survey).
Historical Phase 1/2 migrations remain unchanged. There are no external FKs, foreign
service database queries, copied membership entities or extra participation/token tables.

Survey is opinion collection, not Voting: no quorum, winner, majority, legal decision,
eligibility snapshot or secret-ballot semantics are implemented.

### Lifecycle and questionnaire

- Create produces DRAFT; CreatedByAccountId comes from the authenticated actor and
  TenantId from the authorized route. Server identifiers/timestamps/status are not trusted input.
- DRAFT may replace title, description, anonymity, audience and the complete questionnaire.
  Child IDs are regenerated on replacement; fetch the latest participation DTO before answering.
- DRAFT -> OPEN requires at least one valid audience, one question and at least two
  usable, distinct option labels for each choice question. Empty draft structures are allowed.
- OPEN -> CLOSED is the only close transition. DRAFT/OPEN -> CANCELLED is allowed.
  CLOSED/CANCELLED cannot reopen and all configuration is immutable after OPEN.
  No hard-delete or response-edit endpoint exists; cancellation retains prior responses.
- Times are UTC. Opening fills a missing OpensAt with current UTC; preconfigured OpensAt
  is retained. Responses/available listing use the half-open window
  `OpensAt <= now < ClosesAt`, ignoring a missing bound. A manually OPEN survey with
  future OpensAt is not yet available. Close records current UTC unless ClosesAt already
  represents an earlier expired cutoff. There is no automatic scheduler.

Survey deliberately has no Version or UpdatedAt. Mutation/submit/results transactions
lock the tenant-filtered PostgreSQL Survey row with FOR UPDATE before reading its child
structure and rechecking lifecycle. This serializes draft edits against open, and submissions
against close/cancel. The lock is held until SaveChanges/commit; errors roll back.
No optimistic version or stale-draft-edit guarantee is invented: two valid sequential
draft edits apply in lock acquisition order. Real PostgreSQL multi-instance behavior
has not been verified in this phase.

Question types are SINGLE_CHOICE, MULTIPLE_CHOICE, TEXT, NUMBER, RATING.
Only choice questions can have relational SurveyOption rows; each OptionText is at most
500 characters. Questions are limited to 100 per survey, options to 100 per question,
audiences to 200, question text to 5,000 characters, and answer text to 10,000.
SortOrder is nonnegative. These request/domain bounds add no columns.

### Audiences and access

ALL_MEMBERS has a null AudienceId and cannot be mixed with narrower targets.
MEMBERSHIP_TIER, ORGANIZATION_UNIT and COMPANY require nonempty external IDs; multiple
narrow targets combine with OR. ACCOUNT is not a Survey audience.
Duplicate targets in one request are rejected; no unique SurveyAudience index is added.

The existing `IContentMembershipBoundary` is reused:

- Configuring/opening narrow audiences verifies tenant ownership or company usability
  and membership through ValidateAudienceAsync. ALL_MEMBERS requires no external target lookup.
- Participant access resolves authoritative account/company association, company usability,
  active membership in the requested tenant, and verified tier/unit IDs.
- Company and tier/unit JWT claims alone are insufficient. Invalid/unavailable external
  context fails closed. The production boundary still returns 503 until a real connector exists.

Management reads use COMMUNITY_SURVEY_READ; mutations use COMMUNITY_SURVEY_MANAGE.
Association Admin has the existing tenant baseline; CUSTOM staff need explicit permission
and TENANT scope. UNIT-only management is denied (403), including management reads:
SurveyAudience ORGANIZATION_UNIT represents recipients, not ownership.

Participant access is separate: BUSINESS_OWNER has baseline respond eligibility;
CUSTOM/ASSOCIATION_ADMIN need explicit COMMUNITY_SURVEY_RESPOND. All participants must
have valid account/company claims in the route tenant plus verified usable company,
active membership and an audience match. Management permission alone does not grant
participant access. SUPER_ADMIN/unknown roles do not gain implicit participation.

Wrong permission/tenant/eligibility returns 403. Unknown IDs in the authorized scope
return generic 404. Participation detail hides non-available surveys; response submission
hides DRAFT/CANCELLED and returns 409 for CLOSED/out-of-window surveys. Dependency
unavailability returns sanitized 503; invalid answers return 400.

### APIs and input shapes

All endpoints require JWT; there is no anonymous browsing/submission bypass.

| Method | Route | Purpose |
| --- | --- | --- |
| POST, GET | /api/tenants/{tenantId}/surveys | Create DRAFT / management list |
| GET, PUT | /api/tenants/{tenantId}/surveys/{surveyId} | Management detail / replace DRAFT configuration |
| POST | /api/tenants/{tenantId}/surveys/{surveyId}/open | Open manually |
| POST | /api/tenants/{tenantId}/surveys/{surveyId}/close | Close |
| POST | /api/tenants/{tenantId}/surveys/{surveyId}/cancel | Cancel without deleting responses |
| GET | /api/tenants/{tenantId}/surveys/{surveyId}/results | Management aggregates |
| GET | /api/tenants/{tenantId}/surveys/available | Eligible OPEN surveys within window |
| GET | /api/tenants/{tenantId}/surveys/{surveyId}/participation | Participant questionnaire with QuestionId/OptionId |
| POST | /api/tenants/{tenantId}/surveys/{surveyId}/responses | Submit an immutable response |

Example create/update body:

```json
{
  "title": "Member feedback",
  "description": null,
  "anonymousResponse": true,
  "opensAt": null,
  "closesAt": null,
  "audiences": [{ "audienceType": "ALL_MEMBERS", "audienceId": null }],
  "questions": [
    {
      "questionText": "Preferred format?",
      "questionType": "SINGLE_CHOICE",
      "isRequired": true,
      "sortOrder": 0,
      "options": [
        { "optionText": "Online", "sortOrder": 0 },
        { "optionText": "In person", "sortOrder": 1 }
      ]
    }
  ]
}
```

Submit accepts only `answers`; each entry has `questionId`, optional `textValue`,
`numberValue`, and `optionIds` from the participant questionnaire.
The request optionIds array is normalized into relational SurveyAnswerOption rows,
never persisted as JSON/string arrays. Client AccountId/CompanyId/ResponseId/SubmittedAt
cannot override authenticated/verified context or server-generated values.

Management listing supports status and page/pageSize. Available listing applies tenant,
OPEN/window and audience predicates in SQL before COUNT/OFFSET/LIMIT. Page defaults
to 1, size to 20, maximum 100. Summary DTOs do not load response or questionnaire graphs.
No EF entities are exposed by the API.

### Answers, atomicity and relational integrity

Every required question needs one valid answer. Optional questions may be omitted entirely;
no empty answer rows are generated for them. Supplied question IDs must belong to the
survey, and option IDs to the answered question. Duplicate questions/options are rejected.

- TEXT: nonblank text, no number or selections.
- NUMBER/RATING: number only, within numeric(20,4) representability. More than four
  significant fractional places is rejected rather than silently rounded.
- SINGLE_CHOICE: exactly one option, no scalar value.
- MULTIPLE_CHOICE: at least one distinct option when answered, no scalar value.
- RATING has no invented 1–5 range; it accepts the same numeric representation as NUMBER.

SurveyResponse + SurveyAnswer + SurveyAnswerOption are committed in the same transaction.
Validation completes before adding the response graph. Tests also inject a database failure
after selection insertion and verify that no partial response/answer/selection survives.
SurveyAnswer has unique (response_id, question_id); SurveyAnswerOption has composite PK
(answer_id, option_id). There is no response-per-account/company unique index.

Draft audience/question/option FKs use explicit dependent cleanup. All relationships touching
submitted response history use RESTRICT: SurveyResponse -> Survey, SurveyAnswer -> Response
and Question, SurveyAnswerOption -> Answer and Option. No normal API deletes submitted data.

### Anonymous privacy, duplicates and results

Eligibility is verified before submission even when AnonymousResponse=true. The factory
sets both AccountId and CompanyId to null; identity is not copied into answers, metadata,
hashes, hidden tokens, logs or Outbox. No Survey integration event is invented.
Submission receipts include only generated ResponseId and SubmittedAt.

Both anonymous and non-anonymous repeat submissions are currently accepted. This is not
an exactly-one-response guarantee or an authoritative decision that repeats are desirable;
the canonical schema has no concurrency-safe participation registry. No pre-check is
presented as a deduplication guarantee.

Management results aggregate in SQL: total response count, answered count by question,
numeric/rating count and average, option counts and percentages. Option percentage uses
responses that answered that question as denominator; it is null if none answered.
MULTIPLE_CHOICE percentages may total more than 100%. Averages are returned as nullable
double values; original numeric answers remain numeric(20,4). Results transactions use
the same root lock for a consistent snapshot relative to normal submission operations.

Results contain no respondent AccountId/CompanyId, response IDs, submission timestamps
or identity mapping, including for non-anonymous surveys. Raw TEXT responses are not
exposed in Phase 3; TEXT answered counts are supported. No participant-results endpoint,
CSV export, participation rate, winner, quorum or majority is supplied.

### Survey decisions and verification

The prior ARTICLE_HISTORY_DECISION_REQUIRED and UNIT_CONTENT_OWNERSHIP_DECISION_REQUIRED
remain open. Survey adds:

- **ANONYMOUS_SURVEY_DUPLICATE_PREVENTION_DECISION_REQUIRED**: no canonical anonymous
  participation/token mechanism; do not retain hidden identity to work around it.
- **SURVEY_RESPONSE_DUPLICATE_POLICY_DECISION_REQUIRED**: multiple vs one response policy
  and concurrency-safe enforcement need an authoritative decision.
- **UNIT_SURVEY_OWNERSHIP_DECISION_REQUIRED**: no unit owner column; deny UNIT management
  instead of treating audience as ownership.
- **SURVEY_RATING_RANGE_DECISION_REQUIRED**: no authoritative rating bounds.
- **SURVEY_PARTICIPATION_RATE_DEPENDENCY**: no eligibility snapshot or authoritative
  denominator API; participation percentage is not computed.

Event TARGETED/EventAudience remains deferred. Phase 3 added no Voting/Event, eligibility snapshot,
anonymous token, export package or object-storage feature was added.

Phase 3 adds exactly **18 tests: 8 unit + 10 integration**, organized as business flows.
Existing 119 tests are retained; final total is 137 (73 unit, 64 integration).
SQLite verifies relational operations and rollback; Npgsql verifies model/migration
shape and drift. **POSTGRESQL_REAL_APPLY = NOT_VERIFIED**. See PHASE3-REPORT.md for
executed verification, historical migration hashes and the Phase 3 file manifest.

## Phase 4: Voting

Voting records internal activity; results are not a legal procedure or legal approval.
This phase adds exactly `voting_sessions`, `voting_options`, `vote_eligibilities`,
`vote_participations` and `ballots`. The total is **18 business tables / 16 internal FKs**.
No Event, registration, QR, billing or AI planning implementation is included.

### Feature, authorization and authoritative boundaries

Every Voting operation requires `IVotingFeatureGate.IsEnabledAsync(tenantId)`.
Disabled returns 403; unavailable returns 503. Default production implementations of
`IVotingFeatureGate`, `IVotingEligibilityProvider` and `IVotingMembershipResolver`
fail closed with 503. Real transport adapters must be registered when authoritative
contracts are available. Only tests register enabled/membership fakes. No external
database is queried and no external identifier has a database FK.

Management reads require COMMUNITY_VOTING_READ; mutations require COMMUNITY_VOTING_MANAGE.
Same-tenant AssociationAdmin uses the existing admin baseline. CUSTOM needs TENANT scope
and explicit permission; UNIT-only management is denied because no unit owner exists.
BusinessOwner cannot manage. Every request must match the tenant claim and route.

Participants require authenticated account/company representation. BusinessOwner needs
no management permission. CUSTOM/AssociationAdmin additionally needs explicit
COMMUNITY_VOTING_CAST; management role alone is insufficient. Unknown/SuperAdmin roles
are denied. `IVotingMembershipResolver` verifies that this account represents a
MembershipId in this tenant for the authenticated company. A missing representation
is 403; an unavailable or mismatched boundary response is 503. Mapping does not rerun
tier/active-membership eligibility rules. A future adapter must preserve that distinction.

### Lifecycle, configuration and snapshot

Explicit operations: DRAFT -> OPEN -> CLOSED; DRAFT/OPEN -> CANCELLED. No reopen,
hard-delete or scheduler. DRAFT PUT replaces configuration and options; after OPEN
all configuration is immutable. At least two nonblank options are required to OPEN;
ballots select exactly one. Request limits are 100 options, 250 title characters,
500 option characters, and 100 IDs per transient criteria category.

OpensAt must precede ClosesAt; voting accepts `[OpensAt, ClosesAt)`. Management may
OPEN ahead of the scheduled window. Explicit CLOSE records actual UTC ClosedAt,
preserving the configured ClosesAt. Cancel preserves all historical records.

OPEN accepts transient `membershipTierIds` and `organizationUnitIds`; it never accepts
a trusted client list of MembershipIds. Criteria are forwarded to the authoritative
provider, which must return its complete eligible membership set for the tenant.
The boundary owns criteria interpretation; it must reject unsupported/ambiguous
filters instead of broadening eligibility. Empty criteria request the provider's
default eligible set. Criteria are not saved in a column, table, Outbox or LastError.

Opening validates DRAFT/options, calls the provider **outside** the database transaction,
copies/deduplicates its response, then starts a short transaction and locks/rechecks
the session. A transient configuration comparison rejects a DRAFT edit that happened
during resolution. Empty membership IDs from the provider are rejected with 503.
A successful authoritative empty set is permitted (zero eligible, zero turnout).

One VoteEligibility and one initially unvoted VoteParticipation are inserted per unique
MembershipId. Their creation, actual UTC EligibilitySnapshottedAt and OPEN commit
together. Any persistence failure rolls back all of them. Concurrent OPEN has one
successful operation and a 409 loser. The snapshot never updates automatically when
upstream membership changes. Casting uses this persisted snapshot, not a new eligibility
provider call. Reliable current representation is still required.

### One membership, one ballot and privacy

PostgreSQL mutation transactions lock the tenant-scoped session with `FOR UPDATE`.
This serializes OPEN/edit/close/cancel/cast and results for that session. External
feature, eligibility and representation calls happen before the lock. This coarse
lock favors correctness; throughput for a heavily contested session is a future
measurement concern, not a claim of high-volume concurrency performance.

Casting checks snapshot membership, OPEN/time window and option ownership, then uses:

```sql
UPDATE vote_participations
SET has_voted = true, voted_at = @now
WHERE vote_eligibility_id = @eligibility AND has_voted = false;
```

Exactly one affected row is required; otherwise the request returns 409. EF ExecuteUpdate
performs this conditional transition, followed by Ballot insertion and SaveChanges in
the **same transaction**. A failed Ballot insert rolls HasVoted/VotedAt back. No Version
column or identity-based Ballot unique constraint is added. Database unique guards are
VoteEligibility(session, membership) and VoteParticipation(eligibility).

Ballot contains only BallotId, VotingSessionId, VotingOptionId and SubmittedAt.
VoteParticipation contains eligibility, HasVoted and VotedAt, never a selected option.
No identity-choice join, audit, hidden metadata or Outbox event is created. A cast
receipt contains only accepted/votedAt. Participation exposes eligible/hasVoted and
the session's available option list, with no selected option, MembershipId or BallotId.
There is no "my selected choice" endpoint. This is structural separation; the canonical
timestamps are retained, so the schema does not claim cryptographic ballot anonymity.

Options use cascade only for owned DRAFT replacement. All eligibility, participation
and ballot history relationships use RESTRICT. No API deletes sessions or vote history.

### Results and publication

SQL counts snapshot eligibility and groups Ballots by VotingOptionId. No ballot list or
identity is loaded to calculate results. The session lock keeps denominator/counts
consistent with normal OPEN/cast operations. Results are computed, never persisted.
Turnout = ballots / eligible * 100; option percentage = option ballots / all ballots * 100.
Both return 0 for a zero denominator. Decisions use exact decimal comparisons before
any display rounding:

- NONE: aggregate counts/percentages only; decision is null.
- HIGHEST_VOTES: all top options are returned; `isTie=true` for multiple leaders.
- SIMPLE_MAJORITY: strictly more than 50% of ballots cast.
- SUPERMAJORITY_PERCENT: at least ThresholdPercent of ballots cast. Threshold is
  required, > 0 and <= 100, with at most two decimal places (`numeric(5,2)`). Other
  rules require a null threshold. No option qualifies when zero ballots exist.

Authorized management can read aggregates, including while OPEN. Participants cannot
read live counts. INTERNAL_ONLY can never be published and PublishedAt stays null.
PUBLISHED_AFTER_CLOSE requires CLOSED plus explicit publish, which sets actual UTC
PublishedAt once. The authenticated participant result endpoint additionally requires
feature enablement, same-tenant representation and membership in the persisted snapshot.
Before publication it returns 404; it is not an anonymous public endpoint.

### Voting API

Base: `/api/tenants/{tenantId}/voting-sessions` (13 operations).

| Method | Suffix | Purpose |
| --- | --- | --- |
| POST / GET | collection | Create DRAFT / management page |
| GET / PUT | `/{sessionId}` | Detail / replace DRAFT configuration |
| POST | `/{sessionId}/open` | Resolve criteria and persist snapshot |
| POST | `/{sessionId}/close` | Close explicitly |
| POST | `/{sessionId}/cancel` | Cancel while preserving history |
| POST | `/{sessionId}/publish-results` | Publish permitted CLOSED results |
| GET | `/{sessionId}/results` | Management aggregates |
| GET | `/available` | Participant's eligible OPEN sessions in window |
| GET | `/{sessionId}/participation` | Eligibility, participation flag and option list |
| POST | `/{sessionId}/votes` | Single `{ "votingOptionId": "..." }` selection |
| GET | `/{sessionId}/published-results` | Published aggregates for eligible participant |

Create/PUT accept title, description, opensAt, closesAt, resultVisibility, decisionRule,
thresholdPercent and options (`optionText`, `sortOrder`). Server-generated IDs, tenant,
creator, status and lifecycle timestamps cannot be supplied as trusted input. Option IDs
are regenerated on DRAFT replacement. OPEN requires a JSON criteria object (`{}` is valid).
Routes use DTOs, never EF entities. Management/available pages filter in SQL before
count/offset/limit; defaults page=1/pageSize=20, maximum pageSize=100.

ProblemDetails: 400 invalid configuration/option; 401 unauthenticated; 403 permission,
scope, feature-disabled or missing eligibility; 404 invisible/missing resource or
unpublished results; 409 lifecycle/frozen/already-voted/concurrent-open; 503 unavailable
boundary; sanitized 500 for unexpected errors. No SQL, private context or stack trace
is included in responses or application exception logs.

### Voting decisions and verification

All Phase 1–3 decisions above remain open. Added:

- **VOTING_ELIGIBILITY_CRITERIA_PERSISTENCE_DECISION_REQUIRED**: canonical schema stores
  snapshot membership, but not the criteria that produced it. No extra persistence invented.
- **UNIT_VOTING_OWNERSHIP_DECISION_REQUIRED**: no unit ownership representation; UNIT-only
  management fails closed.
- **VOTING_SUPERMAJORITY_RANGE_DECISION_REQUIRED**: the supplied percentage range is
  > 0 and <= 100; whether product requires > 50 needs an authoritative decision.

Phase 4 adds **18 tests: 8 unit + 10 integration** to 137 existing tests. The SQLite
concurrency tests use separate connections and synchronize requests before database
transactions; they check one winner for concurrent OPEN and same-membership casts.
Failure injection checks rollback after Participation and Ballot insertion. Npgsql
model/migration checks verify schema and drift without applying a real database.

`POSTGRESQL_REAL_APPLY = NOT_VERIFIED`

`ONE_MEMBERSHIP_ONE_BALLOT_POSTGRESQL_CONCURRENCY = NOT_VERIFIED`

See [PHASE4-REPORT.md](PHASE4-REPORT.md) for executed checks, final totals and file manifest.
At the end of Phase 4, real authoritative connectors, PostgreSQL apply/concurrency
verification and Event work were deferred. Phase 5 Event implementation follows below.

## Phase 5: Event, Schedule, Registration and Event Fee boundary

Phase 5 adds exactly `events`, `event_schedule_items` and `event_registrations` with
two internal FKs, for **21 tables / 18 internal FKs** excluding migration history.
The new migration is `20261006065644_AddCommunityEvents`. All earlier migrations
remain unchanged. There are no Invoice/Payment copies, EventAudience, fee/currency
columns, UnitId, explicit mode, QR, attendance or offline tables.

### Event configuration and lifecycle

Explicit transitions: DRAFT -> PUBLISHED -> OPEN -> CLOSED -> COMPLETED.
DRAFT/PUBLISHED/OPEN/CLOSED may be CANCELLED. No reopen or hard-delete API exists.
PUBLISHED means visible but not accepting registrations; OPEN enables registrations
subject to the UTC window; CLOSED stops new registrations; COMPLETED requires the
configured EndsAt to have passed. There is no automatic lifecycle scheduler.

StartsAt < EndsAt; capacity is positive or null (unlimited). If configured,
RegistrationOpensAt < RegistrationClosesAt <= StartsAt. RegistrationOpensAt alone
must also precede StartsAt. Missing window bounds mean no additional bound on that
side, but registration always stops at StartsAt. The window is start-inclusive and
end-exclusive. Time values are normalized to UTC.

VenueName/AddressText and OnlineUrl may coexist; there is no persisted ONLINE/OFFLINE/
HYBRID mode. OnlineUrl, if present, must be absolute HTTP(S), at most 1000 characters;
VenueName is at most 200; Title at most 250. Location fields may be omitted.

Schedule items have their own title/description/start/end/order, must have positive
duration and fit inside the Event period. Up to 200 schedule items may be submitted
per aggregate write. Overlaps are permitted because no no-overlap policy is specified.
Detail sorts by SortOrder, StartsAt, then ScheduleItemId. DRAFT PUT replaces the agenda
and regenerates its item IDs; invalid replacement leaves the stored agenda intact.

Conservative edit policy: **all configuration and agenda changes are DRAFT-only**.
PUBLISHED/OPEN/CLOSED updates return 409, including apparently harmless edits, until
safe post-publication mutation rules are approved. CANCELLED/COMPLETED are read-only.
Event.Version and EventRegistration.Version use the existing EF optimistic concurrency
foundation; successful row mutations increment Version. Requests with stale Version
return 409. Schedule items have no independent Version.

### Visibility, authorization and identity

Management uses COMMUNITY_EVENT_READ or COMMUNITY_EVENT_MANAGE. Same-tenant
AssociationAdmin has the existing baseline; CUSTOM needs TENANT scope and explicit
permission. UNIT-only management is 403: Event has no unit ownership representation.
BusinessOwner cannot manage. Creator always comes from authenticated AccountId.

The Phase 5 participant policy is authenticated, same-tenant account plus a trusted
usable Company context, including for PUBLIC reads/registration. No anonymous catalog
or anonymous registration is introduced. BusinessOwner may participate; CUSTOM and
AssociationAdmin need explicit COMMUNITY_EVENT_REGISTER. Management role alone does
not confer participation. Unknown/SuperAdmin roles are denied by default.

`IEventParticipantBoundary.ResolveAsync` must verify the account's representation of
the supplied company and return matching tenant/account/company identifiers, usable
company, and authoritative active MembershipId when available. A future adapter must
not merely echo unverified claims. Missing/invalid company yields 403; unavailable or
mismatched/malformed boundary context yields 503. Production default fails closed.

- PUBLIC requires usable Company, not Membership; persisted MembershipId is null.
- MEMBERS_ONLY reads/register require active Membership in this tenant; registration
  stores the authoritative external MembershipId.
- TARGETED is accepted only as DRAFT configuration. Publish/open fail closed (409),
  registration is denied (403), and participant lists/details hide it. No invented
  target representation, ArticleAudience reuse or JSON workaround exists.

Participant listing shows visible non-DRAFT records, including closed/completed/
cancelled events for history. It is a visible catalog, not a promise registration is
currently open. Predicates, count and pagination run in SQL. Registration endpoints
enforce OPEN/time separately. `/registrations/me` requires the same authenticated
account and verified company; another company cannot read the record even with the
same account. Existing registration read/cancel does not require membership to remain
active, but does require usable Company context. Management registrations paginate in
SQL with an optional canonical status filter. No speculative company-name search exists.

### Registration and concurrency-safe capacity

`POST /registrations` accepts no business body. Account/company/membership/status/
invoice/time supplied by a client cannot override trusted values. Registration states:

- Free with capacity: CONFIRMED; BillingInvoiceId remains null; no Billing call/event.
- Paid with capacity: PENDING_PAYMENT plus exactly one invoice-request Outbox row.
- Full event: WAITLISTED, including paid events; no invoice requested for waitlist.
- CONFIRMED/PENDING_PAYMENT/WAITLISTED can become CANCELLED under the cancellation policy.
- REJECTED is retained in the canonical schema but has no invented management workflow.

**PENDING_PAYMENT reserves capacity**, together with CONFIRMED. This conservative
policy avoids a later payment exceeding capacity. Pending reservations have no automatic
expiry in this phase; failed/rejected billing requests retain the reservation until
participant cancellation or a later approved policy. Capacity null means unlimited.

PostgreSQL transactions acquire a tenant-scoped Event row `FOR UPDATE` before duplicate
lookup, occupied-seat count and registration insertion. Cancel, lifecycle changes and
Billing handlers use that same root lock. This serializes the seat decision; it is not
an unlocked count-then-insert. The DB unique `(event_id, account_id)` is the final
duplicate guard. Duplicate requests return 409, including attempts to re-register a
cancelled row. There is no retry with a new identity, revival or second row.

Event.Version changes only when Event itself changes; registration rows have their own
Version. Capacity transactions do not add a synthetic Event mutation. External Company
resolution and paid publish configuration checks occur outside DB transactions, followed
by local state/Version rechecks. No synchronous Billing/Notification network call occurs
while the registration transaction holds a lock.

### Event Fee integration contract v1 (service-owned proposal)

No authoritative Billing transport/contract implementation was found in this repository.
Phase 1's unused synchronous IBillingIntegration was removed in Phase 6.5C.
Phase 5 supplies an Outbox request and application Inbox handling;
production wire format, transport authentication and delivery/retry remain integration
dependencies. Tests dispatch the Billing Application Commands via ISender using fresh DI scopes.

Paid publish requires `IEventFeeConfigurationBoundary.HasValidConfigurationAsync(tenant,
eventId)`: true permits publish, false gives 409, unavailable gives 503. Default adapter
returns 503. Billing owns the fee rule/amount/currency, keyed by Event. A valid check is
not a permanent fee guarantee; Billing can reject a later request deterministically.

Outbox type **EventFeeInvoiceRequested**, PayloadVersion=1, AggregateType=EventRegistration,
AggregateId=RegistrationId. Its JSON payload contains:

| Field | Meaning |
| --- | --- |
| EventId | Business Event source reference, not the envelope delivery ID |
| RegistrationId | Stable registration obligation reference |
| TenantId, AccountId, CompanyId | Authorized registration context |
| SourceReference, IdempotencyKey | Both equal RegistrationId |
| OccurredAt | UTC RegisteredAt |
| PayloadVersion | 1 |

No amount/currency is sent. A transport retry must reuse this row/message and the same
RegistrationId business key; Billing must deduplicate obligations by this stable key
even if deliveries are redriven. Registration and request commit together; injected
failure after Outbox INSERT rolls back both. Without a dispatcher, the row stays
PENDING. No production publisher or successful delivery is simulated.

`EventFeeHandler.HandleAsync(EventFeeNotice)` is **application-only**, with no HTTP
controller. The future consumer must authenticate/authorize Billing before invocation,
validate its envelope, and use one DI scope per delivery. A caller-supplied producer
string is not authentication. The handler consumes/marks Inbox itself atomically;
the adapter must not precommit a separate PENDING receipt through another consumer.

The v1 notice contains IntegrationEventId (delivery ID), Kind, PayloadVersion=1,
TenantId, business EventId, RegistrationId, AccountId, CompanyId, nullable BillingInvoiceId,
and OccurredAt. Handler validates exact context and invoice references. Supported kinds:

| Kind | Effect |
| --- | --- |
| EventFeeInvoiceCreated | Store BillingInvoiceId; keep PENDING_PAYMENT. Same invoice is idempotent. A late invoice may correlate cancelled history without reviving it. |
| EventFeePaymentVerified | Matching invoice plus PENDING_PAYMENT may become CONFIRMED. Seat is already reserved; occupied count must remain within capacity. |
| EventFeeInvoiceRejected | Require no invoice reference; retain pending/cancelled state, record processed Inbox for reconciliation; no amount fallback or REJECTED registration. |
| EventFeePaymentFailed | Validate matching invoice; do not confirm or downgrade a confirmed registration; retain canonical state. |

Invoice-created is not proof of payment. Verified notice before invoice correlation
fails with a conflict and no persisted receipt/state change, so the authenticated
consumer can retry after invoice-created. Wrong context/reference is rejected without
partial effects. No client redirect, success flag or `/mark-paid` endpoint can confirm.

Each valid delivery locks its Event, checks the Inbox PK and applies registration plus
PROCESSED receipt in one transaction. Same delivery ID with identical structured payload
is a no-op; ID reuse with different context/payload is a conflict. Comparison tolerates
jsonb property ordering. Different delivery IDs for the same invoice/payment do not
repeat the registration transition or increase Version. Inbox PK remains the final
guard against collisions across aggregates. No Inbox schema changes are made.

Late verified payment after registration/Event cancellation is recorded for Billing
reconciliation but never reactivates registration. Payment after a COMPLETED Event is
rejected for explicit reconciliation rather than inventing a retroactive lifecycle.
Payment/refund/cancellation transport beyond these local notice contracts is deferred.

### Cancellation, refund and waitlist limits

Participant cancellation is allowed before StartsAt, or after Event cancellation, but
not for COMPLETED Events. It requires current Registration.Version and sets actual UTC
CancelledAt, preserving the row and invoice reference. Repeated/stale cancellation is
409. Cancelling Event sets its status only; it retains registrations and blocks new
registrations/payment confirmation. Historical registration statuses are not bulk rewritten.

CommunityEvent does not refund, change invoice state or emit an invented refund event.
No approved refund/cancellation Billing contract exists yet; operational reconciliation
is needed for pending/paid obligations when registration/Event is cancelled. An already
queued invoice request is not silently removed or marked published. There is no automatic
waitlist promotion or background expiry. A released seat does not choose a waitlisted
participant by an invented ordering policy.

### Event API and errors

Base `/api/tenants/{tenantId}/events`, 14 operations:

| Method | Suffix | Purpose |
| --- | --- | --- |
| POST / GET | collection | Create DRAFT / management page |
| GET / PUT | /{eventId} | Authorized detail / replace DRAFT config |
| POST | /{eventId}/publish, /open, /close, /cancel, /complete | Explicit lifecycle with Version |
| GET | /available | Participant's visible catalog |
| POST | /{eventId}/registrations | Register current participant, no trusted body |
| GET | /{eventId}/registrations/me | Own registration |
| POST | /{eventId}/registrations/me/cancel | Cancel own registration with Version |
| GET | /{eventId}/registrations | Management page with optional status filter |

Create receives EventConfiguration fields directly (title, startsAt, endsAt, visibility,
paymentRequired, capacity, registrationOpensAt/ClosesAt, description, venueName, addressText,
onlineUrl and schedule). No IDs, creator, timestamps, Version or status are create input.
PUT is `{ "version": 1, "configuration": { ...editable fields... } }`.
Lifecycle/cancel requests are `{ "version": 1 }`. Responses are explicit DTOs; schedule
items do not expose EF navigations. Pagination defaults 1/20 and caps pageSize at 100.

ProblemDetails keeps 400 invalid structure/time/schedule, 401 unauthenticated,
403 permission/context/eligibility, 404 invisible/missing, 409 lifecycle/version/duplicate,
503 unavailable Company/Membership/Billing and sanitized 500 for unexpected failures.
No payment credentials or raw remote error text is exposed.

### Phase 5 decisions and verification

All prior decisions remain open. Phase 5 explicitly records:

- **TARGETED_EVENT_AUDIENCE_DECISION_REQUIRED**: no canonical target representation.
- **UNIT_EVENT_OWNERSHIP_DECISION_REQUIRED**: no resource unit owner.
- **EVENT_MODE_REPRESENTATION_DECISION_REQUIRED**: physical/online details do not store mode.
- **EVENT_PENDING_PAYMENT_CAPACITY_DECISION_REQUIRED**: pending reserves a seat locally,
  without expiry until an authoritative policy is supplied.
- **EVENT_PAYMENT_FAILURE_STATE_DECISION_REQUIRED**: retain PENDING_PAYMENT; never infer
  CONFIRMED or REJECTED from failure. Billing owns retry/reconciliation decisions.
- **EVENT_WAITLIST_PROMOTION_DECISION_REQUIRED**: no promotion algorithm chosen.

Phase 5 adds **18 tests (8 unit + 10 integration)** to 155 existing tests. Concurrent
duplicate/capacity characterization uses separate SQLite connections with synchronized
requests, not an in-memory list or process mutex. Npgsql metadata verifies migration,
canonical schema and EF drift. Historical migrations remain unchanged.
Final verification: **89/89 unit + 84/84 integration = 173/173 PASS**, restore/build/format
PASS (build 0 warnings/errors), and no EF model drift.

`POSTGRESQL_REAL_APPLY = NOT_VERIFIED`

`POSTGRESQL_EVENT_REGISTRATION_CONCURRENCY = NOT_VERIFIED`

See [PHASE5-REPORT.md](PHASE5-REPORT.md) for final counts, executed verification, manifest
and direct confirmations. QR/check-in, Attendance, offline operations, AI planning,
B2B event networking and Notification transport are not implemented in Phase 5.

## Phase 6: QR check-in, Attendance and offline sync

Migration `20261006073916_AddCommunityEventCheckIn` adds exactly `checkin_tokens`,
`attendances` and `offline_checkin_operations`: **24 business tables, 23 internal FKs**.
No Event/Registration columns, external entity copies or 25th table are added. All five
new FKs use RESTRICT to preserve history. Previous migrations remain unchanged.

### Registration-scoped QR and secret handling

CheckInToken belongs to EventRegistration, not Event. There is no shared Event QR,
networking/business-card QR, authentication QR, payment capability or profile access.
**EVENT_QR_MODEL_DECISION_REQUIRED** remains open if product wants one shared Event QR.

Issuance uses `RandomNumberGenerator.GetBytes(32)` (256-bit entropy). The one-time response
contains `ceci1.` plus 64 hexadecimal characters and expiresAt. No real token examples
are stored in docs. Prefix is case-sensitive; hexadecimal case is normalized by decoding
to the same 32 raw bytes. SHA-256 hashes these raw bytes, not caller whitespace or an
unvalidated string. Input is exactly 70 characters, with no whitespace trimming.

Persistence contains only the 32-byte TokenHash (`bytea`) and canonical metadata.
TokenHash has a unique index and binary equality lookup; QR lookup does not scan tokens
or fetch all attendance. Issuance responses have Cache-Control no-store. No endpoint
returns an old plaintext token or hash, and no token value enters Inbox/Outbox/logs.
Plaintext is returned only on issuance; clients render the QR themselves. Retries of
issuance generate a fresh secret and revoke predecessors, not replay an old secret.

Reissue locks the Event, revokes prior unrevoked registration tokens and inserts a new
hash in one transaction. Token rows are never overwritten/deleted. The schema permits
multiple historical tokens and has **no unique RegistrationId or filtered active-token
index**. Application issuance is serialized; **ACTIVE_CHECKIN_TOKEN_CARDINALITY_DECISION_REQUIRED**
records that schema-level active cardinality is not separately enforced.

IssuedAt is actual UTC; issuance may happen before StartsAt for an eligible registration.
Default ExpiresAt is Event.EndsAt, inclusive, matching the check-in window. Revoked tokens
are immediately invalid; expiry after EndsAt is invalid. No background rotation exists.
Event cancellation invalidates tokens through local Event state without bulk revocation.

### Authorization and eligibility

**CHECKIN_REGISTRATION_STATUS_POLICY = CONFIRMED_ONLY**. PENDING_PAYMENT, WAITLISTED,
CANCELLED and REJECTED cannot create Attendance. Event must be PUBLISHED, OPEN or CLOSED;
DRAFT/CANCELLED/COMPLETED cannot accept new check-ins. CLOSED means registration closed,
not check-in closed; local Event period still governs check-in.

**CHECKIN_TIME_WINDOW_DECISION_REQUIRED**: current baseline is inclusive
`StartsAt <= serverNow <= EndsAt` for QR/manual. There is no early/late grace or new
check-in window column. Token validation, registration relation/status and Event/time
are rechecked under the same Event lock used by cancellation and Phase 5 mutations.

Management issuance/revoke, manual and offline require COMMUNITY_EVENT_CHECKIN;
attendance/list-with-check-in-state requires COMMUNITY_EVENT_ATTENDANCE_READ. Reuse
same-tenant AssociationAdmin baseline and CUSTOM TENANT + explicit permission. UNIT-only
fails closed under UNIT_EVENT_OWNERSHIP_DECISION_REQUIRED; BusinessOwner cannot manual,
offline-sync or view management attendance data.

Participants can issue only their own registration token and read their own status.
Authenticated BusinessOwner has this baseline; CUSTOM/AssociationAdmin needs explicit
EVENT_REGISTER for participant flow. Ownership compares local registration AccountId/
CompanyId with validated JWT context. Core check-in does not call Company/Membership/
Billing: it relies on CONFIRMED local registration and trusted authentication claims,
not QR possession as identity. A future requirement to revalidate live Company status
would require a separate policy rather than adding a network call silently.

QR may be scanned by authorized staff for the Event or by the authenticated owner of
the token's registration. Another participant possessing the token cannot use it to
check in someone else. Manual stores the current staff AccountId, never a body identity.
QR and OFFLINE_SYNC always store CheckedInByAccountId=null. DeviceId is a logical label,
not authentication. No private Company/contact lookup or networking feature is added.

### Attendance concurrency and errors

Registration must belong to the route Event; tenant is checked on the Event. One row
per `(EventId, RegistrationId)` is enforced by a unique database index. QR/manual/offline
take the same PostgreSQL Event row lock, check eligibility, and insert atomically.
Repeat valid requests return `accepted=true`, original checkedInAt and `duplicate=true`.
Eligibility/token checks still precede duplicate lookup: revoked/expired/cancelled
requests are not accepted merely because historical Attendance exists.

The repository also handles the exact attendance unique violation through a savepoint,
rolls back the failed insert and reads the winner. Only PostgreSQL SQLSTATE 23505 with
`ux_attendances_event_registration`, or the precise SQLite unique columns, is recognized.
Other database errors propagate normally. Tests bypass the pre-check to exercise this
constraint recovery path. Offline PK collisions map to conflict, not an Attendance
duplicate. No normal API deletes Attendance or historical tokens/operations.

Unknown/revoked/expired tokens share generic 403 responses; malformed format is generic
400. Wrong resource/ownership never returns registration details. Lifecycle/window
conflicts use 409, unauthenticated 401, invisible/missing resources 404, unexpected
database failures sanitized 500. No raw exception/token/hash is logged. There was no
existing rate-limiter convention to reuse; no custom distributed limiter was invented.

### Offline sync and persistence limits

The endpoint accepts **one operation per request**, not an unbounded batch. Fields:
clientOperationId, registrationId, deviceId (at most 150 characters), clientCheckedInAt.
Client cannot supply Result, ReceivedAt, AttendanceId or staff identity. ClientOperationId
is the PK. Same ID + same semantic payload returns the original result/ReceivedAt,
including a retry after the Event ends. Same ID with changed Event/Registration/device/
timestamp returns 409 and does not overwrite history.

Timestamps are normalized to UTC microsecond precision for PostgreSQL timestamptz
compatibility; equivalent offsets/sub-microsecond representations compare consistently.
Device IDs compare exactly (case and whitespace are not silently rewritten).

An eligible operation inserts OFFLINE_SYNC Attendance plus ACCEPTED operation in one
transaction. If Attendance already exists, only a DUPLICATE operation is persisted.
Fault injection after operation INSERT verifies rollback of both rows even though the
Attendance INSERT ran earlier in the transaction. REJECTED persists no new Attendance.

Representative persisted rejection: pending/cancelled registration; cancelled/completed
Event; wrong Event relation to an existing registration in the same tenant; out-of-window
time; whitespace-only device. A mismatched Event/Registration reference is retained only
as a REJECTED operation; it is never an Attendance relation. Both canonical FKs still
refer to existing records. Missing/cross-tenant registration returns 404 with no operation;
null/oversized device or empty IDs returns 400 with no operation because canonical columns/
FKs cannot safely represent them. No raw payload/reason stack or extra table is created.

**OFFLINE_ATTENDANCE_TIMESTAMP_POLICY**: accepted clientCheckedInAt becomes Attendance.CheckedInAt;
ReceivedAt uses actual server UTC. Client timestamp is evidence supplied by an authorized
staff client, not strong trusted time. Both client time and server receipt must fall in
the Event period under the current conservative policy. No clock-skew/grace setting was
found, so there is no arbitrary minute/hour tolerance; a client time later than receipt
but still in the Event window is not independently attested or skew-rejected.

**OFFLINE_LATE_SYNC_DECISION_REQUIRED**: new operations received after EndsAt or after
COMPLETED are REJECTED, even if client time was inside the Event window. This explicitly
defers late-sync acceptance until a bounded policy is approved; there is no unlimited
late-sync retention/acceptance assumption. Valid retries still return persisted results.

### Check-in APIs

Base `/api/tenants/{tenantId}/events/{eventId}`; nine new operations:

| Method | Suffix | Access |
| --- | --- | --- |
| POST | /registrations/me/checkin-token | Own registration, issue/reissue |
| POST | /registrations/{registrationId}/checkin-token | Authorized staff issue/reissue |
| POST | /registrations/{registrationId}/checkin-tokens/{tokenId}/revoke | Authorized staff; token ID is not a secret |
| POST | /check-in/qr | Body token; staff or owner, no trusted identity fields |
| POST | /registrations/{registrationId}/check-in/manual | Staff; actor ID from authentication |
| POST | /check-in/offline-sync | Staff; single operation |
| GET | /attendance | Private paginated list, optional method filter |
| GET | /attendance/registrations | Private page of registrations + check-in state |
| GET | /registrations/me/attendance | Own status, no token/hash |

Registration/check-in listing supports status, checkedIn, accountId and companyId filters
with server-side LEFT JOIN, count, offset and limit. Page default 1/20, maximum size 100.
No EF entities, contact enrichment, tokens or hashes are exposed. No lightweight streaming
export pattern exists here; export is deferred without a package table/object storage.

### Phase 6 verification and remaining decisions

Phase 6 adds **18 tests: 8 unit + 10 integration**, to the 173-test baseline. Domain/unit
checks cover crypto/lifecycle/eligibility/authorization/timestamps/semantic retries;
relational tests cover actual duplicate constraints and races instead of mock DB guards.
Earlier schema inventory assertions are scoped to their historical phase and current
audit verifies 24 tables/23 FKs. All Phase 1–5 documentation decisions remain open.
Final verification: **97/97 unit + 94/94 integration = 191/191 PASS**; restore/build/format
PASS, build 0 warnings/errors, no EF model drift.

`POSTGRESQL_REAL_APPLY = NOT_VERIFIED`

`POSTGRESQL_CHECKIN_CONCURRENCY = NOT_VERIFIED`

`POSTGRESQL_OFFLINE_IDEMPOTENCY = NOT_VERIFIED`

`QR_PERFORMANCE_ACCEPTANCE = NOT_VERIFIED`

SQLite concurrency is test-provider characterization, not PostgreSQL proof or p95/load
acceptance. See [PHASE6-REPORT.md](PHASE6-REPORT.md) for executed checks and manifest.
No AI planning, B2B networking, Notification transport or post-event analytics is included.

## Phase 7 — AI Event Planning (Community side)

Phase 7 supersedes the historical AI deferral statements above only for Community-side
orchestration. Production AI generation remains unavailable. See [PHASE7-REPORT.md](PHASE7-REPORT.md).
The schema remains **24 business tables / 23 internal FKs**, with no new migration.

| Operation | Endpoint | Authorization | Effect |
| --- | --- | --- | --- |
| Generate | POST /api/tenants/{tenantId}/event-planning/proposals | COMMUNITY_EVENT_AI_PLAN | Validated advisory proposal; no database write |
| Confirm | POST /api/tenants/{tenantId}/event-planning/confirm | COMMUNITY_EVENT_AI_PLAN + COMMUNITY_EVENT_MANAGE | One canonical Event DRAFT and its schedule |

Both controllers dispatch through ISender to Application handlers. Admin in the matching
tenant has the existing baseline permissions. CUSTOM staff must have TENANT scope and
explicit permissions. UNIT-only staff fail closed because Event Unit ownership is absent.
Route tenant and authenticated actor are authoritative; body identity, roles, permissions
and arbitrary headers cannot grant access. Confirmation needs normal Event management
permission as well as planning permission, so this workflow cannot bypass Create Event.

Generate accepts this product-level body:

```json
{
  "goal": "Build relationships between members",
  "format": "Workshop",
  "preferredStartsAt": "2026-12-01T09:00:00+07:00",
  "preferredEndsAt": "2026-12-01T12:00:00+07:00",
  "expectedAttendees": 40,
  "constraints": ["Keep sessions interactive"]
}
```

Goal is required, max 2,000 characters; optional format max 100. Constraints: at most
20 nonblank strings, each max 500. ExpectedAttendees must be positive when supplied.
The optional preferred period is either omitted or supplied as both endpoints with
start < end. Lengths are checked before trimming; strings are trimmed and dates normalized
to UTC. Structured context contains only route TenantId and these normalized fields.
No actor identity, JWT, QR token, private Survey/Ballot data, credentials, company
composition, B2B data or raw system prompt is added. Format stays human text.

Proposal fields: Title (required, max 250), Description (required, max 10,000), Topics
(max 20 x 500), Agenda (max 50 structured items), TargetAudience (max 20 x 500),
Checklist (max 50 x 500), Risks (max 20 x 1,000). All collections must be present;
empty collections are allowed. Entries must be nonblank. Agenda title max 250,
optional nonblank description max 2,000; optional start/end are paired and ordered.
AI output is untrusted: malformed or oversized output is rejected as 503 without silent
truncation. Responses expose only these product fields, without provider envelopes,
model details, prompts, token budget or chain-of-thought.

The client retains the proposal for human review and editing. Generate never creates
an Event or schedule, publishes, opens registration, reserves seats, invokes Billing,
appends Outbox, sends invitations or notifications. AI has no database access.

Confirm takes `{ "event": { ...existing EventConfiguration fields... } }`.
Title, description, visibility, venue/address/URL, capacity, registration period, event
period, PaymentRequired and Schedule are explicit human-reviewed canonical choices.
No proposal ID, AI-origin claim or byte-for-byte match is required. The human may edit
or discard all suggestions; confirmation also works when generation is unavailable.
Unknown advisory fields are not mapped to persistence or silently appended to Description.
ExpectedAttendees never supplies Capacity automatically; TargetAudience never supplies
Visibility or authoritative eligibility. The human must select these values explicitly.

CreateEventCommandHandler and ConfirmEventPlanProposalCommandHandler share EventDraftCreator,
which enforces existing EVENT_MANAGE authorization and Event.Create invariants.
Schedule items use existing EventScheduleInput title/description/start/end/sort order.
All existing schedule rules, event bounds, registration window, capacity, URL and
visibility rules are reused. Event plus schedule persists through the existing repository
SaveChanges transaction. Confirmation returns the existing EventDto with status DRAFT,
201 and a Location for the existing Get Event endpoint. Confirm never calls AI.
There is no nested MediatR Send or handler-to-handler composition.

TARGETED DRAFT remains possible, while publish/open still fail closed pending approved
audience representation. PaymentRequired persists only the existing boolean; fees,
invoices, payments and refunds remain Billing-owned and are not triggered by draft creation.
No proposal, topics, checklist, risks or audience suggestions are stored.

Generate holds no DB write transaction across the dependency call. The adapter receives
the request CancellationToken; caller cancellation propagates. Unavailable, timeout,
dependency cancellation and invalid output map to sanitized 503. The unavailable adapter
is the only production implementation; no fabricated endpoint, provider fallback,
hardcoded proposal or automatic retry exists. No authoritative budget status contract
exists, so no speculative 429 mapping is introduced. An eventual real transport must
use agreed authentication, bounded timeout and sanitized errors.

Confirm follows existing Create Event behavior: it is not idempotent. Repeated explicit
confirmations can create multiple drafts; clients should avoid duplicate submissions
and reconcile uncertain outcomes rather than automatically retrying. No idempotency
schema was added. No pipeline retries either command. Planning DTO/command diagnostic
strings redact content; logging must not serialize/destructure request or proposal bodies.

Production decisions:

- `AI_EVENT_PLANNING_TRANSPORT = DEFERRED`
- `AI_SERVICE_EVENT_PLANNING_CONTRACT_REQUIRED`: AI Service is not initialized and
  contracts/api has no Event Planning API or service authentication contract.
- `EVENT_PLAN_PROPOSAL_PERSISTENCE_DEFERRED`: client retains the current review session.
- `EVENT_PLAN_ADVISORY_FIELDS_NOT_PERSISTED`: future history/advisory storage needs a product/schema decision.
- `SMART_EVENT_PLANNING_CONTEXT = DEFERRED` / `SMART_EVENT_PLANNING_CONTEXT_DEFERRED`:
  optional Company/Membership and B2B enrichment omitted; not required for basic MVP.
- `AI_PLAN_ENTITLEMENT_INTEGRATION_DEFERRED`: permission-based MVP policy; no guessed
  subscription tiers, Billing-derived entitlement or invented Platform gate.

All earlier decisions remain open. Tests use a fake AI client only in test projects.
Phase 7 adds 8 unit + 8 integration tests: **120 unit + 117 integration = 237 PASS**,
including all 221 prior cases. Production AI E2E and real PostgreSQL concurrency are
not verified by this phase.

## Phase 8 — final PostgreSQL verification

This section supersedes earlier historical NOT_VERIFIED statements for the PostgreSQL
functional cases actually exercised here. It does not close earlier product/integration
decisions or claim load/performance acceptance.

The repository has a shared PostgreSQL 18 Compose service but no .NET Testcontainers
convention. Verification used installed PostgreSQL **18.1** in a new disposable native
cluster for each run, bound to loopback on an allocated port. No shared development or
production database was migrated, truncated or dropped. SCRAM credentials, role and
database name are generated per run, never committed or printed.

From repository root on Windows, after restoring the solution:

```powershell
dotnet restore services/community-event-service/BizConnect.CommunityEvent.sln
# PostgreSQL-only verification; pg_ctl must be on PATH, or supply -PostgresBin.
powershell -NoProfile -ExecutionPolicy Bypass -File services/community-event-service/scripts/verify-postgres.ps1
# Full regression, including the real PostgreSQL layer:
powershell -NoProfile -ExecutionPolicy Bypass -File services/community-event-service/scripts/verify-postgres.ps1 -TestFilter FullyQualifiedName~BizConnect.CommunityEvent
# Fast suite, without PostgreSQL:
dotnet test services/community-event-service/BizConnect.CommunityEvent.sln --filter "Category!=PostgreSQL"
```

The local script scopes ExecutionPolicy to its process; it does not change machine policy.
It starts a new cluster, runs tests, stops it and removes only its checked, uniquely named
temporary directory. It requires permission to launch native PostgreSQL processes.
Credentials are passed through the child environment; the temporary password file is
removed after initdb.

Alternatively provision a dedicated **empty** test database and set
`COMMUNITYEVENT_POSTGRES_TEST_CONNECTION` securely in the test process environment,
then run `dotnet test ... --filter "Category=PostgreSQL"`. Database name must match
`communityevent_test_[32 lowercase hex characters]`. The fixture checks this before
connecting, then rejects any non-empty database before migration. It never drops or
cleans an externally supplied database. Repeated runs need a fresh empty database.
Without the variable, PostgreSQL facts explicitly skip as NOT_VERIFIED; skipped tests
are not verification. The recorded Phase 8 full run had zero skipped tests.

One nonparallel collection applies the six existing migrations from empty, without
EnsureCreated or manual SQL fixes. Test aggregates use unique tenant/resource IDs and
all assertions scope business rows to those IDs. Catalog queries verify actual tables,
FKs/delete actions, indexes/PKs and PostgreSQL types, including UUID external IDs, JSONB,
BYTEA, TIMESTAMPTZ, NUMERIC(20,4), NUMERIC(5,2), BIGINT, BOOLEAN, VARCHAR and TEXT.
Structured JSON and UTC timestamps round-trip through real PostgreSQL.

Concurrent operations use two independent scoped contexts/connections and a test-only
SQL interceptor gate before FOR UPDATE (or the Attendance INSERT for the final unique
guard). Gates have bounded waits and no random sleeps. HTTP tests retain Controller ->
ISender -> Handler -> production Npgsql repositories. Trusted Billing commands dispatch
through ISender in separate scopes. Fakes replace only unavailable external dependencies.

Production transaction mechanisms remain unchanged:

- Voting uses a VotingSession FOR UPDATE lock in READ COMMITTED, then a conditional
  HasVoted=false UPDATE and Ballot insert in the same transaction. Different memberships
  both succeed, but the existing session root lock serializes their critical sections.
- Registration/capacity and Billing processing lock the Event row; occupied seats include
  PENDING_PAYMENT. Registration + invoice-request Outbox and Billing Inbox + state change
  commit atomically. Existing unique keys and Version checks remain in force.
- Attendance uses the Event lock plus UNIQUE(EventId, RegistrationId). A savepoint handles
  the specific PostgreSQL 23505 by rollback and reading the winning row. A direct concurrent
  repository test exercises this guard without relying on the Event pre-check.
- Offline sync uses the Event lock, ClientOperationId PK and semantic-payload comparison.
  Exact retries return the original result; changed payload receives 409 without overwrite.

Physical delete audit: 16 RESTRICT FKs protect history, while seven existing structural
child FKs use CASCADE (article audiences/media, survey audiences/questions/options,
voting options, event schedule). No delete behavior was changed.

| Status | Result |
| --- | --- |
| POSTGRESQL_VERSION_TESTED | 18.1, Windows x64 |
| POSTGRESQL_REAL_APPLY | VERIFIED |
| POSTGRESQL_SCHEMA | VERIFIED: 24 business tables, 23 internal FKs, 0 external FKs |
| POSTGRESQL_VOTING_CONCURRENCY | VERIFIED |
| POSTGRESQL_EVENT_REGISTRATION_CONCURRENCY | VERIFIED |
| POSTGRESQL_BILLING_IDEMPOTENCY | VERIFIED |
| POSTGRESQL_ATTENDANCE_CONCURRENCY | VERIFIED |
| POSTGRESQL_CHECKIN_CONCURRENCY | VERIFIED |
| POSTGRESQL_OFFLINE_IDEMPOTENCY | VERIFIED |
| AI_EVENT_PLANNING_TRANSPORT | DEFERRED; production AI E2E NOT_VERIFIED |
| QR_PERFORMANCE_ACCEPTANCE | NOT_VERIFIED; no load test/p95 claim |

The 237 Phase 7 cases all remain present and pass. Sixteen new PostgreSQL facts give
253 total cases (120 unit, 133 integration including the PostgreSQL layer). Build has
0 warnings/errors, format verification passes, and EF reports no pending model changes.
No migration was added or edited. Stop at Phase 8.

