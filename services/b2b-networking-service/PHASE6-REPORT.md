# Phase 6 report — Meetings

Implemented ONLY Phase 6 in services/b2b-networking-service. Phase 7 has not started.
Verified 2026-10-07. Final inventory: **23/26 business tables, 15 internal FKs,
0 external FKs; 110/110 tests PASS (49 unit + 61 integration)**.
Production participant verification/event linking remains deferred; no PostgreSQL
real application or race verification is claimed.

## 1. Files changed

28 Phase-6 files: new Domain meeting model, Application CQRS/verifier/policies,
Infrastructure mapping/repository/unit of work/migration, API controller/OpenAPI,
test fixtures/tests, README and this report. Exact manifest is section 41.
The working tree already contained uncommitted Phase-5 changes; they were retained.
All Phase-6 modifications are inside the permitted B2B directory.

## 2. Migration

20261007092037_AddB2BMeetings creates exactly Meeting, MeetingHistory,
MeetingParticipant and the three internal restrictive FKs. Only one migration added.
Its companion designer and current model snapshot include the three new models.
Previous five migrations and their designers remain unchanged (SHA256 comparison,
including Phase-5 files captured before implementation). No startup migration/apply.

## 3. Meeting mapping

| Column | PostgreSQL mapping |
| --- | --- |
| MeetingId | uuid required PK |
| ConnectionId | uuid required; FK Connection |
| Title | varchar(250) required |
| Description | text nullable |
| MeetingType | varchar(20) required |
| LocationText | text nullable |
| MeetingUrl | varchar(1000) nullable |
| StartsAt | timestamptz required |
| EndsAt | timestamptz required |
| Status | varchar(20) required |
| CreatedByAccountId | uuid required external reference |
| CreatedAt | timestamptz required |
| Version | bigint required default0 concurrency token |

Exactly 13 columns. No EventId/TenantId/CreatedByCompanyId/timezone/extra timestamps.
No speculative unique index.

## 4. MeetingParticipant mapping

| Column | PostgreSQL mapping |
| --- | --- |
| MeetingParticipantId | uuid required PK |
| MeetingId | uuid required; FK Meeting |
| CompanyId | uuid required external reference |
| AccountId | uuid required external reference |
| ResponseStatus | varchar(20) required |
| RespondedAt | timestamptz nullable |

Exactly six columns. PENDING/ACCEPTED/DECLINED response values.

## 5. MeetingHistory mapping

| Column | PostgreSQL mapping |
| --- | --- |
| MeetingHistoryId | uuid required PK |
| MeetingId | uuid required; FK Meeting |
| EventType | varchar(30) required |
| Details | text nullable |
| ChangedByAccountId | uuid nullable external reference |
| OccurredAt | timestamptz required |

Exactly six columns. Only CREATED/RESCHEDULED/CONFIRMED/CANCELLED/COMPLETED.
No DECLINED/NO_SHOW history event or speculative history unique index.

## 6. Final table count

Exactly 23 of the target26 business tables, Npgsql model audit PASS.
Existing20 + the three canonical Meeting tables. EF migration bookkeeping is not
a business table. No ConnectionOutcome, OutcomeConfirmation or BusinessCard.

## 7. Internal FK count

Exactly15. The three new FKs are Meeting.ConnectionId→Connection.ConnectionId,
MeetingParticipant.MeetingId→Meeting.MeetingId, MeetingHistory.MeetingId→Meeting.MeetingId.
All existing/new FKs use DeleteBehavior.Restrict.

## 8. External FK count

Zero. Account/Company IDs remain scalar UUID references. No database join, query,
project reference or FK to IAM, Company/Membership, Community/Event or Notification.

## 9. Participant unique constraint

Exactly one participant unique index: (MeetingId,AccountId).
No UNIQUE(MeetingId,CompanyId); multiple accounts from the same Company work.
Duplicate add returns409; SQLite direct duplicate insertion is also rejected.
PostgreSQL constraint/race verification remains NOT_VERIFIED.

## 10. Meeting Version concurrency

Initial0, EF optimistic concurrency token. Reschedule/cancel/complete require
ExpectedVersion. Missing HTTP version400; stale version409 with no overwrite.
Confirmation increments once per true transition. SERIALIZABLE transaction rechecks
meeting/participant state; EF/Npgsql unique/serialization/deadlock errors sanitize to409.
No automatic retry or real PostgreSQL race guarantee is asserted.

## 11. Create Meeting flow

Trusted BUSINESS_OWNER matching route Company; own CONNECTED Connection only.
Validate fields/time; include trusted creator; validate distinct accounts and both
Companies; authoritatively verify every pair outside transaction.
Then reread fresh parent snapshot, revalidate future schedule, insert PROPOSED meeting,
participants, CREATED history and PENDING Outbox in one local transaction.
Forced Outbox failure leaves none of these rows; parent blocked during verification
rejects creation without partial rows.

## 12. Participant account verification

Inspected contracts/api/README.md, contracts/events/README.md and IAM/
CompanyMembership skeleton APIs/DbContexts; no authoritative Account↔Company contract.
IMeetingParticipantVerifier production implementation returns503:
MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY.
Create and add both fail closed. Proposed body IDs are never verification proof.
Tests register an explicit account-company dictionary verifier only through their
factory, rejecting absent/wrong mappings and asserting no transaction during verification.

## 13. Creator participant behavior

CreatedByAccountId derives from actor; no creator identity/status body field.
Creator has its own participant row, trusted CompanyId/AccountId,
ACCEPTED with RespondedAt=CreatedAt. Cannot duplicate the account in invites.

## 14. Accept behavior

Server targets exact actor AccountId + CompanyId participant. PENDING→ACCEPTED,
RespondedAt=current IClock UTC. Actor cannot accept for another account through body.
Terminal meeting responses409. Already responded account409; another pending account
can accept an already CONFIRMED meeting without a second confirmation milestone.

## 15. Decline behavior

Same exact-account check, PENDING→DECLINED with RespondedAt.
Participant retained. No DECLINED history enum, new meeting, outcome or parent transition.

## 16. Confirmation threshold

Both Connection Companies must each have at least one ACCEPTED participant.
Creator/same-side acceptance alone never confirms. A real PROPOSED→CONFIRMED
transition increments Version and commits exactly one CONFIRMED history/Outbox
atomically with the acceptance.

## 17. Multi-participant behavior

Multiple accounts per Company, bounded to100 total as an implementation guard.
Creator-only addition while PROPOSED and before StartsAt; proposed account mapping
verified outside transaction, fresh state/pair/uniqueness checked inside.
New participant PENDING/null. Duplicate409. No participant removal endpoint.
Deterministic sequential accepts of multiple accounts prove transition idempotency;
this is logical provider coverage, not a parallel PostgreSQL race test.

## 18. All-declined behavior

All counterpart declines leave PROPOSED and Version unchanged; no automatic CANCELLED.
Creator may add another verified participant, who can subsequently confirm.
MEETING_ALL_DECLINED_POLICY_DECISION_REQUIRED remains open.

## 19. Reschedule behavior

Creator-only, PROPOSED/CONFIRMED, required ExpectedVersion; validate new future
StartsAt<EndsAt. Type/location/URL immutable in this command.
Increment Version; append exactly one RESCHEDULED history with old/new UTC time metadata.
No speculative proposal/response table or additional history event.

## 20. Reconfirmation behavior

Meeting returns/remains PROPOSED. Every non-creator account resets PENDING/null,
including same-Company accounts, accepted and declined responses.
Creator remains ACCEPTED. Counterpart must accept again; next genuine confirmation
appends another CONFIRMED history. Explicit implementation safety policy,
MEETING_RESCHEDULE_RECONFIRMATION_DECISION_REQUIRED, not an SRS-defined workflow.

## 21. Cancel behavior

Either participant Company owner may cancel PROPOSED/CONFIRMED using current version.
CANCELLED, Version++, canonical history/Outbox atomic. All rows retained.
No DELETE/reopen. Stale/terminal mutation409.

## 22. Complete behavior

Exact invited current account only, CONFIRMED and now>=StartsAt.
ExpectedVersion required; COMPLETED, Version++, history/Outbox atomic.
Does not require EndsAt to pass; does not create ConnectionOutcome/OutcomeConfirmation.

## 23. NO_SHOW status/policy

Canonical status mapped/readable. No public MarkNoShow command or invented NO_SHOW
history event. Terminal guards reject responses/reschedule/cancel/complete/add.
Integration fixture seeds NO_SHOW solely to exercise future canonical terminal rows.
MEETING_NO_SHOW_POLICY_DECISION_REQUIRED remains open.

## 24. ONLINE/OFFLINE validation

ONLINE requires well-formed absolute HTTP(S) URL, host, no embedded credentials,
<=1000 characters. No server URL probing. Location may be null.
OFFLINE requires nonblank LocationText and null MeetingUrl. No HYBRID.
Title nonblank<=250; UTC future start<end on create/reschedule.
Description<=10,000, LocationText<=2,000, participants<=100 and history Details<=1000
are implementation bounds, not authoritative SRS numeric policy. No geocoding.

## 25. Meeting privacy

Detail/list/history belong only to Connection Companies under trusted
BUSINESS_OWNER Company scope. An owner can read its Company's coordination even if
not individually invited; response/complete require exact invited account.
Reschedule/add additionally creator-only; cancel allowed either participant Company.
Association Admin/Staff/SUPER_ADMIN role alone grants nothing; wrong route403,
unrelated own-company detail/history404. Tenant membership adds no access.
No new messaging/SignalR rights are derived from MeetingParticipant.

## 26. Meeting history

Append-only generated fixed summaries/UTC schedule metadata, bounded Details;
no Description, request body or token-bearing MeetingUrl.
GET history ordered OccurredAt then MeetingHistoryId, paged/read-only.
Detail returns canonical meeting and bounded participant identities/responses.
Lists use SQL status/inclusive StartsAt from/to filters, count/order/Skip/Take;
StartsAt/MeetingId order, page1/default20/max100. Repeated reads create no rows.

## 27. Interaction-history enrichment

Existing query now includes MEETING_EVENT milestones from MeetingHistory,
CREATED included once; ResourceId=MeetingId, Status=EventType.
Company authorization plus SQL UNION ALL/count/order/page preserved; no new table
or copied private Description/URL. Introductions/Connections/Meetings implemented.
B2B_INTERACTION_HISTORY = PARTIAL_PHASE6. FR-139 still awaits Phase-7 outcomes.

## 28. Event-link requirement status

EVENT_MEETING_LINK = DEFERRED.
Meeting has no canonical EventId/window/context column or link table.
ConnectionContext(EVENT) proves origin only; ambiguous multiple contexts cannot
represent a Meeting-specific link. No SourceRefId workaround.
EVENT_MEETING_LINK_REPRESENTATION_DECISION_REQUIRED. FR-155 is not fully complete.

## 29. Event verification status

EVENT_MEETING_PARTICIPATION_VERIFICATION = DEFERRED.
CommunityEvent service/contracts remain skeletons without authoritative both-side
attendance/networking-window proof. No fake production verifier or external DB query.

## 30. Connection-close meeting behavior

Closed/blocked parent prevents new meetings; does not mass-cancel existing meetings.
Existing scheduling/history retained/readable; lifecycle remains independent.
CONNECTION_CLOSE_MEETING_POLICY_DECISION_REQUIRED remains open.
Phase-5 close/block chat behavior and sending's active-parent guard remain intact.

## 31. Outbox transaction behavior

B2B-owned local v1 events: BizConnect.B2BNetworking.MeetingProposed,
MeetingConfirmed, MeetingRescheduled, MeetingCancelled, MeetingCompleted (suffix .v1).
MeetingChangedV1 metadata contains MeetingId, ConnectionId, Status, Version,
StartsAt, EndsAt; no private Description/MeetingUrl or account dossier.
History/state/participants/event commit together; failure rolls back everything.
PENDING/PublishedAt=null; no dispatcher, broker invention or fabricated publish success.
No external verifier/Notification call inside transaction.

## 32. Unit tests added/result

Eight Facts: type/time/UTC/text validation; connected actor authorization;
participant Company/deferred verifier; own pending response/canonical history;
both-side confirmation; reschedule/reset/reconfirmation; completion/terminal lifecycle;
stale version no overwrite. **49 unit PASS**, zero failed/skipped.

## 33. Integration tests added/result

Ten Facts: create atomic/creator/add/privacy Outbox/OpenAPI; mapping/dependency/
Outbox rollback/fresh-parent checks; threshold/additional accepts; all-declined recovery;
reschedule from both states/reset/reconfirm/stale; cancel/missing-version/NO_SHOW/
terminal retention; timed exact-account complete/no outcome; actor/admin privacy;
interaction/paging/pure history/closed parent retention; exact schema/migration/unique.
**61 integration PASS**, zero failed/skipped. Verifier, clock and SQL faults test-only.
Existing real SignalR WebSocket functional regression remains PASS.

## 34. Total tests

**110/110 PASS =49 unit +61 integration**. Added18, baseline92 retained/pass.
No tests removed, disabled or skipped. Historical phase schema audits explicitly
exclude future Meeting entities/migration; new audit checks the full23-table model.
SQLite time conversion is test-only; PostgreSQL mapping remains timestamptz.

## 35. Build

dotnet restore services/b2b-networking-service/BizConnect.B2BNetworking.sln: PASS.
dotnet build same solution --no-restore: PASS, **0 warnings /0 errors**.
No new package/framework dependencies. Application/Domain remain framework independent.

## 36. Format

dotnet format same solution --verify-no-changes --no-restore: PASS, exit0.
Applied formatter before final build/tests. git diff --check: PASS.
Git LF/CRLF checkout notices do not constitute build/format failures.

## 37. EF drift

dotnet ef migrations has-pending-model-changes --no-build, project/startup
BizConnect.B2BNetworking.Infrastructure: PASS, no model changes since migration.
Npgsql schema test also checks HasPendingModelChanges=false and migration SQL.

## 38. PostgreSQL status

| Check | Status |
| --- | --- |
| POSTGRESQL_REAL_APPLY | NOT_VERIFIED |
| POSTGRESQL_MEETING_VERSION_CONCURRENCY | NOT_VERIFIED |
| POSTGRESQL_MEETING_CONFIRMATION_CONCURRENCY | NOT_VERIFIED |
| POSTGRESQL_PARTICIPANT_UNIQUENESS | NOT_VERIFIED |

No real PostgreSQL connection/apply/race exercised. SQLite functional/uniqueness and
Npgsql metadata/SQL inspection do not imply real provider race verification.
All prior PostgreSQL statuses in README remain NOT_VERIFIED.

## 39. Production auth/integration status

JWT default disabled, actor claim contract unverified; no role/permission invention.
IAM_JWT_CONTRACT_DEPENDENCY and B2B_PERMISSION_CATALOG_DEPENDENCY remain.
Company/Membership projection transport, event/referral contracts, private FILE storage,
Outbox dispatch and support access remain fail closed/deferred as documented previously.
Meeting account verification default503; test synthetic auth/verifier is not production.
REALTIME_MESSAGE_FUNCTIONAL=VERIFIED; REALTIME_MESSAGE_P95=NOT_VERIFIED unchanged.

## 40. Deferred decisions

All prior decisions remain in [README.md](README.md#deferred-decisions) and unchanged
PHASE1–5 reports. Historical PARTIAL_PHASE4 is superseded by PARTIAL_PHASE6,
without claiming complete FR-139.

- MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY
- MEETING_ALL_DECLINED_POLICY_DECISION_REQUIRED
- MEETING_PARTICIPANT_REMOVAL_POLICY_DECISION_REQUIRED
- MEETING_RESCHEDULE_RECONFIRMATION_DECISION_REQUIRED
- MEETING_NO_SHOW_POLICY_DECISION_REQUIRED
- EVENT_MEETING_LINK_REPRESENTATION_DECISION_REQUIRED
- EVENT_MEETING_LINK = DEFERRED
- EVENT_MEETING_PARTICIPATION_VERIFICATION = DEFERRED
- CONNECTION_CLOSE_MEETING_POLICY_DECISION_REQUIRED
- B2B_INTERACTION_HISTORY = PARTIAL_PHASE6

No extra table/column used to resolve an unapproved policy.

## 41. Files changed manifest

Paths relative to services/b2b-networking-service. This lists Phase-6 changes only;
uncommitted pre-existing Phase-5 changes elsewhere in this directory are preserved.

| File | Change |
| --- | --- |
| README.md | Current inventory/verification/deferred decisions and meeting behavior |
| PHASE6-REPORT.md | New verification report |
| src/BizConnect.B2BNetworking.Domain/Meetings.cs | New canonical entities/validation/lifecycle |
| src/BizConnect.B2BNetworking.Application/Meetings/Abstractions.cs | New verifier/policies/repository/UoW/views/event |
| src/BizConnect.B2BNetworking.Application/Meetings/Commands.cs | New atomic create/respond/reschedule/cancel/complete/add |
| src/BizConnect.B2BNetworking.Application/Meetings/Handlers.cs | New command handlers |
| src/BizConnect.B2BNetworking.Application/Meetings/Queries.cs | New pure private queries |
| src/BizConnect.B2BNetworking.Application/DependencyInjection.cs | Meeting mutations/deferred verifier registrations |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MeetingModel.cs | New exact mappings/FKs/unique/token |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MeetingRepository.cs | New authorized reads/fresh parent/SQL paging |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MeetingUnitOfWork.cs | New SERIALIZABLE atomic writes/safe conflicts |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/NetworkingRepository.cs | Meeting milestones in existing SQL interactions |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/B2BNetworkingDbContext.cs | Three DbSets/model registration |
| src/BizConnect.B2BNetworking.Infrastructure/DependencyInjection.cs | Meeting persistence registrations |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007092037_AddB2BMeetings.cs | New three-table migration |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007092037_AddB2BMeetings.Designer.cs | New migration metadata |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/B2BNetworkingDbContextModelSnapshot.cs | Current23-table snapshot |
| src/BizConnect.B2BNetworking.API/Controllers/MeetingsController.cs | New ISender-only routes/required version inputs |
| src/BizConnect.B2BNetworking.API/MeetingOpenApi.cs | New enums/bounds documentation |
| src/BizConnect.B2BNetworking.API/Program.cs | Schema filter/current phase title |
| tests/BizConnect.B2BNetworking.UnitTests/MeetingTests.cs | Eight new unit Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/MeetingTests.cs | Ten new integration Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/MeetingFixtures.cs | Test-only mapping verifier/phase type set |
| tests/BizConnect.B2BNetworking.IntegrationTests/FoundationFactory.cs | Opt-in meeting verifier/SQLite time conversion |
| tests/BizConnect.B2BNetworking.IntegrationTests/BusinessNeedTests.cs | Preserve historical phase schema subset |
| tests/BizConnect.B2BNetworking.IntegrationTests/OpportunityTests.cs | Preserve historical model/migration subset |
| tests/BizConnect.B2BNetworking.IntegrationTests/NetworkingTests.cs | Preserve historical model/migration subset |
| tests/BizConnect.B2BNetworking.IntegrationTests/MessagingTests.cs | Preserve Phase-5 schema subset and realtime test |

## Trả lời trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Có đúng23 business tables không? | CÓ. |
| Có đúng15 internal FKs không? | CÓ. |
| Có external/cross-database FK không? | KHÔNG. |
| Meeting có EventId column không? | KHÔNG. |
| Meeting có Version concurrency không? | CÓ. |
| Meeting chỉ tạo trên CONNECTED Connection không? | CÓ. |
| Third Company có thể tham gia Meeting không? | KHÔNG. |
| AccountId participant có được trust trực tiếp từ body không? | KHÔNG. |
| Creator có Participant row không? | CÓ. |
| Creator participant bắt đầu ACCEPTED không? | CÓ. |
| Meeting có confirm chỉ vì creator accept không? | KHÔNG. |
| CONFIRMED yêu cầu hai Connection Companies đều có accepted participant không? | CÓ. |
| Một participant decline có luôn auto-cancel Meeting không? | KHÔNG. |
| Reschedule CONFIRMED yêu cầu counterpart xác nhận lại không? | CÓ, conservative Phase-6 policy. |
| Stale ExpectedVersion có overwrite schedule/status mới hơn không? | KHÔNG. |
| CANCELLED Meeting có bị hard-delete không? | KHÔNG. |
| COMPLETED Meeting có tự tạo ConnectionOutcome không? | KHÔNG. |
| Có MarkNoShow public command tự bịa không? | KHÔNG. |
| ONLINE có yêu cầu MeetingUrl không? | CÓ. |
| OFFLINE có yêu cầu LocationText không? | CÓ. |
| Association Admin có mặc định đọc private Meeting không? | KHÔNG. |
| Có query community_event_db không? | KHÔNG. |
| Có claim FR-155 fully complete khi chưa có canonical Event link không? | KHÔNG. |
| Interaction history đã có Meeting chưa? | CÓ. |
| Interaction history đã complete toàn bộ chưa? | KHÔNG, còn Outcome Phase7. |
| Có tạo Outcome/Confirmation/BusinessCard tables chưa? | KHÔNG. |
| Existing92 tests có tiếp tục PASS không? | CÓ. |

**DỪNG tại Phase 6. Không bắt đầu Phase 7.**

