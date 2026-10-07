# Phase 8 — final PostgreSQL verification

Date: 2026-10-07. **COMPLETE. Stop at Phase 8.**
Scope: Community & Event test infrastructure and documentation only.
**Real PostgreSQL 18.1 was used; no SQLite result is substituted for PostgreSQL evidence.**

## Final status

| Status | Result |
| --- | --- |
| POSTGRESQL_VERSION_TESTED | PostgreSQL 18.1 on x86_64-windows, compiled by msvc-19.44.35221, 64-bit |
| POSTGRESQL_REAL_APPLY | VERIFIED |
| POSTGRESQL_SCHEMA | VERIFIED |
| POSTGRESQL_VOTING_CONCURRENCY | VERIFIED |
| POSTGRESQL_EVENT_REGISTRATION_CONCURRENCY | VERIFIED |
| POSTGRESQL_BILLING_IDEMPOTENCY | VERIFIED |
| POSTGRESQL_ATTENDANCE_CONCURRENCY | VERIFIED |
| POSTGRESQL_CHECKIN_CONCURRENCY | VERIFIED |
| POSTGRESQL_OFFLINE_IDEMPOTENCY | VERIFIED |
| QR_PERFORMANCE_ACCEPTANCE | NOT_VERIFIED |
| AI_EVENT_PLANNING_TRANSPORT | DEFERRED |
| Production AI Event Planning E2E | NOT_VERIFIED |

## Requested verification report

| # | Item | Result / evidence |
| --- | --- | --- |
| 1 | PostgreSQL version | 18.1, Windows x64, actual server version recorded in schema test output |
| 2 | Environment | New native disposable PostgreSQL cluster and empty database per runner invocation; repository has shared Compose postgres:18, no .NET Testcontainers convention; Docker daemon unavailable |
| 3 | Connection safety | Generated test role/password, allocated loopback port, random database name; fixture accepts only communityevent_test_<32 lowercase hex> and rejects non-empty DB; no arbitrary drop |
| 4 | Migrations | Six existing migration IDs listed below; exact history matched against loaded migrations |
| 5 | Empty DB apply | PASS via Database.MigrateAsync; no EnsureCreated, manual SQL schema fix or pending migration |
| 6 | Business table count | 24 physical public tables, excluding __EFMigrationsHistory |
| 7 | Internal FK count | 23 physical PostgreSQL constraints |
| 8 | External FK count | 0; every target belongs to the same public table inventory; zero foreign tables/foreign servers |
| 9 | Physical types | UUID, TIMESTAMPTZ, JSONB, BYTEA, NUMERIC(20,4), NUMERIC(5,2), BIGINT, BOOLEAN, VARCHAR/TEXT verified from pg_attribute/format_type |
| 10 | Unique/index audit | All requested critical indexes/PKs verified from pg_indexes and pg_constraint; token hash collision actually rejected by PostgreSQL 23505 |
| 11 | Delete behavior | 16 RESTRICT history FKs and seven canonical structural CASCADE FKs; no behavior changes |
| 12 | Concurrent Voting OPEN | One success + sanitized 409; one OPEN session, valid snapshot timestamp, two distinct eligibilities and two participation rows from deduplicated input |
| 13 | Same-membership CastVote | One success + 409, one Ballot and HasVoted/VotedAt consistent; injected Ballot insert failure rolls back the participation update too |
| 14 | Different memberships | Both concurrent requests succeed and persist two ballots; current session lock serializes critical sections, no independence/performance claim beyond successful semantics |
| 15 | Duplicate registration | Same Account/Event produces exactly one registration and one sanitized 409, no raw unique-error 500 |
| 16 | Free capacity | Capacity=1, two eligible accounts -> one CONFIRMED and one WAITLISTED |
| 17 | Paid capacity | Capacity=1 -> one PENDING_PAYMENT holding the seat, one WAITLISTED, exactly one invoice-request Outbox |
| 18 | Registration + Outbox | Injected failure after Outbox INSERT rolls back Registration and Outbox; subsequent valid operation commits both |
| 19 | Billing Inbox deduplication | Concurrent identical InvoiceCreated and PaymentVerified deliveries each create one Inbox receipt and one corresponding state/version transition |
| 20 | Competing payments | Different valid payment EventIds for same registration/invoice both complete idempotently; CONFIRMED final state, stable Version, one registration/seat |
| 21 | Concurrent QR | Exactly one Attendance; one winning receipt, one duplicate receipt with the same checked-in timestamp |
| 22 | QR vs Manual | Exactly one Attendance with winning method, one duplicate receipt; separate direct concurrent repository inserts prove the DB unique/savepoint guard without root-lock pre-check |
| 23 | Offline vs online | One Attendance; persisted offline ACCEPTED/DUPLICATE agrees with the winning method |
| 24 | Offline ClientOperationId | Concurrent and sequential same-payload retries return identical original receipt, one operation, one attendance |
| 25 | Conflicting offline payload | Same ID/different device races -> one success + 409; original device/result retained, changed retry rejected, original retry stable |
| 26 | TokenHash uniqueness | Actual duplicate BYTEA hash insert receives SQLSTATE 23505 with ux_checkin_tokens_token_hash; only one row remains |
| 27 | JSONB round-trip | Nested object, decimal, boolean, mixed array and null preserved through real Inbox and Outbox JSONB |
| 28 | TIMESTAMPTZ | UTC Event.StartsAt persisted/read with equal instant and zero offset |
| 29 | CQRS regression | Existing architecture/DI/dispatch/OpenAPI tests PASS; production controller/handler/repository source unchanged |
| 30 | AI regression | All Phase 7 cases PASS: default 503, fake Generate no write, Confirm DRAFT; no proposal persistence or AI transport added |
| 31 | New PostgreSQL tests | 16 facts, zero new unit tests |
| 32 | Final UnitTests | 120/120 PASS |
| 33 | Regular IntegrationTests | 117/117 PASS |
| 34 | PostgreSQL IntegrationTests | 16/16 PASS |
| 35 | Total | 253/253 PASS, zero failures/skips in full run; all 237 baseline case names retained |
| 36 | Build | PASS, 0 warnings / 0 errors |
| 37 | Format | dotnet format --verify-no-changes PASS |
| 38 | EF drift | No changes since last migration; exit 0 |
| 39 | Migration created? | NO; no existing migration edited |
| 40 | Public API changed? | NO |
| 41 | Business behavior changed? | NO; no production defect requiring a fix found |
| 42 | Remaining limits | Production AI E2E deferred; QR p95/load performance not verified; no new deployment/load/transport claim |
| 43 | Files changed | Seven files: two existing test helpers, three new verification files, README and this report; manifest below |

## Environment and safeguards

Read-only repository inspection found `deploy/docker-compose.yml` using postgres:18
for a shared development server. No Testcontainers package/convention was present.
Rather than run against that shared server, the runner uses installed native PostgreSQL
binaries (pg_ctl on PATH or explicit PostgresBin).

Each invocation creates a uniquely owned temporary cluster, generated SCRAM credentials,
a loopback listener on an allocated port and `communityevent_test_<GUID-N>` database.
The connection is passed only through `COMMUNITYEVENT_POSTGRES_TEST_CONNECTION`;
passwords/connection strings are not printed. A short-lived initdb password file is
removed after initialization. The runner restores environment variables, stops its
own server, checks the absolute temp path and generated directory-name pattern, and
only then removes that owned cluster directory. All completed runs stopped/cleaned up.

The fixture first validates the exact safe database-name pattern, then queries for
existing non-system relations. Non-empty databases fail before any migration; nothing
is dropped or truncated. The fixture never calls EnsureDeleted or deletes an externally
provided database. Supplied connections must point to a caller-provisioned dedicated
empty test database, and subsequent runs require another empty database.

A nonparallel xUnit collection owns migration setup once per suite. Aggregate/tenant IDs
are unique, state assertions use those IDs, and no cross-test cleanup runs. The existing
fast SQLite layer is retained and explicitly separate. Absent configuration skips only
the new PostgreSQL facts with a NOT_VERIFIED reason; such skips are never claimed as PASS.
The recorded full run had all PostgreSQL tests executed, zero skips.

Initial sandbox execution could not create PostgreSQL's restricted token (initdb error 87).
The authorized runner was executed outside that sandbox; PostgreSQL started successfully.
Windows script ExecutionPolicy bypass was process-scoped, not a machine-policy change.

## Migration and physical catalog evidence

Applied migration history, in order:

1. `20261005150654_AddCommunityEventIntegrationCore`
2. `20261005153834_AddCommunityContent`
3. `20261005200225_AddCommunitySurveys`
4. `20261005203814_AddCommunityVoting`
5. `20261006065644_AddCommunityEvents`
6. `20261006073916_AddCommunityEventCheckIn`

The fixture establishes that the database has no user tables/views/sequences before
MigrateAsync. History matches all six loaded migration IDs; pending migration list is empty.
Physical inventory is queried from pg_tables, not inferred solely from EF:

```text
article_audiences         article_media          articles
attendances               ballots                checkin_tokens
content_categories        event_registrations    event_schedule_items
events                    inbox_messages         offline_checkin_operations
outbox_messages           survey_answer_options  survey_answers
survey_audiences          survey_options         survey_questions
survey_responses          surveys                vote_eligibilities
vote_participations       voting_options         voting_sessions
```

pg_constraint + pg_class + pg_namespace establish 23 internal FK targets. There are
zero foreign tables and zero foreign servers. External tenant, account, company,
membership and Billing invoice references are verified as UUID columns, not FK targets.

Physical type examples:

| Column | PostgreSQL type |
| --- | --- |
| checkin_tokens.token_hash | bytea |
| inbox_messages.payload / outbox_messages.payload | jsonb |
| survey_answers.number_value | numeric(20,4) |
| voting_sessions.threshold_percent | numeric(5,2) |
| events.version | bigint |
| events.event_id / tenant_id / created_by_account_id | uuid |
| event_registrations.account_id / company_id / membership_id / billing_invoice_id | uuid |
| vote_eligibilities.membership_id | uuid |
| events.starts_at | timestamp with time zone |
| events.payment_required | boolean |
| events.title / description | character varying(250) / text |

Critical physical unique indexes:

- `ux_article_audiences_article_type_target`: article_id, audience_type, audience_id.
- `ux_survey_answers_response_question`: response_id, question_id.
- `ux_vote_eligibilities_session_membership`: voting_session_id, membership_id.
- `ux_vote_participations_eligibility`: vote_eligibility_id.
- `ux_event_registrations_event_account`: event_id, account_id.
- `ux_checkin_tokens_token_hash`: token_hash.
- `ux_attendances_event_registration`: event_id, registration_id.

PKs: SurveyAnswerOption(answer_id, option_id), OfflineCheckInOperation(client_operation_id),
InboxMessage(event_id). Index definitions and ordered key columns come from PostgreSQL
metadata, not just application validation.

Delete audit: seven CASCADE relationships own disposable structure
(article audiences/media; survey audiences/questions/options; voting options; event schedule).
All other 16 FKs are RESTRICT, including historical EventRegistration, CheckInToken,
Attendance, offline operations, Voting eligibility/participation/Ballot and Survey
response/answer relationships. The first audit assertion incorrectly assumed every FK
was RESTRICT; it was corrected to match the established canonical distinction after
inspection. No schema/migration defect was found or hidden with a SQL fix.

## Concurrency and transaction mechanisms

The test-only interceptor gates two operations immediately before the actual PostgreSQL
FOR UPDATE statement on separate scoped connections. Both must reach the gate within
20 seconds. Direct Attendance insert competition gates its INSERT instead. Assertions
check both arrivals and separate EF connection IDs. There are no arbitrary sleeps,
retries, production test hooks or hundreds of repetitions.

The tested server reports **READ COMMITTED**. Repositories use BeginTransactionAsync
without a SERIALIZABLE override:

- Voting locks the VotingSession row FOR UPDATE. OPEN rechecks DRAFT and configuration
  after the external eligibility call, then inserts eligibility and participation together.
  CastVote conditionally updates HasVoted=false, requires exactly one affected row,
  adds Ballot and commits in that transaction. A deterministic insert failure proves
  rollback also undoes the conditional UPDATE. Different memberships both succeed;
  the current session root lock serializes the critical sections. No throughput claim.
- Registration locks the Event row FOR UPDATE before duplicate/occupied-count checks.
  PENDING_PAYMENT and CONFIRMED both occupy seats. Registration and invoice-request
  Outbox share SaveChanges and commit. The same row lock protects Billing Inbox receipt
  lookup/insertion and registration state; Inbox PK guards delivery identity.
  Different delivery IDs cannot repeat an already completed payment transition.
- Attendance uses Event FOR UPDATE and UNIQUE(event_id, registration_id). InsertAttendanceAsync
  creates a savepoint, catches only the specific attendance 23505, rolls back to the
  savepoint, detaches the losing insert and reads the winning row. This was exercised
  directly by concurrent repository transactions, without relying on the application
  pre-check or root lock. The losing transaction remains usable and commits its result.
- Offline operations combine Event locking, the ClientOperationId PK and comparison of
  normalized timestamp/event/registration/device. Original receipts survive retries;
  changed payload gets conflict instead of last-write-wins.
- Existing Event/Registration optimistic Version tokens remain unchanged. The Billing
  test checks versions advance once for invoice correlation and once for confirmation,
  with no extra increment from duplicate payments.

Representative HTTP conflicts are 409 with no SQLSTATE, Npgsql/DbUpdateException, SQL,
constraint name or stack trace in the body. Attendance duplicate semantics return the
existing receipt. Intentional transaction fault injection returns sanitized 500 as expected;
normal concurrency cases do not return 500. Token collision is tested directly at DB
level; no plaintext QR token is logged.

## Tests and execution evidence

Sixteen PostgreSQL facts:

1. EmptyDatabaseMigrationsPhysicalInventoryForeignKeysAndDeleteRules
2. PhysicalTypesJsonbAndUtcTimestampRoundTrip
3. CriticalPhysicalUniqueKeysAndTokenHashAreEnforced
4. ConcurrentVotingOpenCommitsExactlyOneSnapshot
5. SameMembershipConcurrentVotesCommitOneBallotAndFailureRollsBackParticipation
6. DifferentMembershipsBothVoteSuccessfully
7. DuplicateAccountRegistrationReturnsSanitizedConflict
8. FreeCapacityOneNeverOversubscribes
9. PaidPendingPaymentHoldsOneSeatAndCreatesOneOutbox
10. PaidRegistrationAndOutboxRollbackTogetherOnInsertFailure
11. BillingInboxDuplicateAndCompetingPaymentDeliveriesAreIdempotent
12. ConcurrentQrCreatesOneAttendanceAndStableDuplicateReceipt
13. QrManualRaceAndDatabaseUniqueGuardKeepOneAttendance
14. OfflineOnlineRaceRecordsDeterministicOfflineOutcome
15. SameOfflineOperationConcurrentAndSequentialRetriesHaveOneEffect
16. ConflictingOfflinePayloadCannotOverwriteWinner

Full-run artifacts (ignored TestResults directories):

- Unit: `tests/BizConnect.CommunityEvent.UnitTests/TestResults/phase8_net8.0_20261007022506.trx`
  — 120 passed, zero failed/skipped.
- Integration: `tests/BizConnect.CommunityEvent.IntegrationTests/TestResults/phase8_net8.0_20261007022552.trx`
  — 133 passed, comprising 117 regular + 16 PostgreSQL, zero failed/skipped.
- Earlier isolated PostgreSQL run: `phase8_net8.0_20261007022318.trx` — 16/16 PASS.
- Follow-up physical type audit after adding explicit external-ID UUID assertions:
  `phase8_net8.0_20261007022703.trx` — 1/1 PASS on another fresh PostgreSQL database.

TRX name comparison to Phase 7: all 120 old unit cases and 117 old integration cases
retained and passed; missing cases = 0. New tests = 16; final distinct total = 253.
No production source changed between these runs.

Executed from repository root:

```powershell
dotnet restore services/community-event-service/BizConnect.CommunityEvent.sln --verbosity quiet
dotnet build services/community-event-service/BizConnect.CommunityEvent.sln --no-restore --verbosity quiet
powershell -NoProfile -ExecutionPolicy Bypass -File services/community-event-service/scripts/verify-postgres.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File services/community-event-service/scripts/verify-postgres.ps1 -TestFilter FullyQualifiedName~BizConnect.CommunityEvent
dotnet format services/community-event-service/BizConnect.CommunityEvent.sln --verify-no-changes --no-restore --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure --startup-project services/community-event-service/src/BizConnect.CommunityEvent.API --no-build
```

Restore/build/format PASS. Build: 0 warnings/errors. EF drift exit 0 with
“No changes have been made to the model since the last migration.”
EF first reports the existing missing-JWT host configuration diagnostic, then correctly
uses the design-time factory; that is not a migration apply failure.
Runtime migration apply was separately executed against PostgreSQL by the fixture.

Phase-start SHA256 audit: all **168 production files under src/** remain unchanged,
including API, Application, Domain, Infrastructure, mappings, six migrations and snapshot.
No package/project file was changed. Existing CQRS/OpenAPI and Phase 7 AI regression
tests pass. No AI Service or other service/contract/deployment file was edited.

## File manifest (Phase 8 delta only)

Modified:

- `README.md`: current verification status, reproducible setup and remaining limits.
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs`: optional actual
  Npgsql context/interceptors; retain SQLite default; test fault matching supports both
  PostgreSQL unquoted and SQLite quoted identifiers.
- `tests/BizConnect.CommunityEvent.IntegrationTests/TestVotingBoundary.cs`: per-account
  membership mapping for independent-member concurrency.

Added:

- `scripts/verify-postgres.ps1`: isolated native PostgreSQL runner and ownership-checked cleanup.
- `tests/BizConnect.CommunityEvent.IntegrationTests/PostgresFixture.cs`: safe migration
  fixture, explicit configuration skip, collection isolation and SQL race gate.
- `tests/BizConnect.CommunityEvent.IntegrationTests/PostgresVerificationTests.cs`: 16 facts.
- `PHASE8-POSTGRESQL-VERIFICATION-REPORT.md`: this report.

Earlier uncommitted phases are not counted in this manifest.

## Trả lời trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Đã dùng PostgreSQL thật? | CÓ, 18.1 |
| Migrations apply từ database trống? | CÓ |
| Đúng 24 business tables vật lý? | CÓ |
| Đúng 23 internal FKs? | CÓ |
| Có external/cross-database FK? | KHÔNG |
| Concurrent Voting OPEN tạo duplicate snapshot? | KHÔNG |
| Một Membership tạo hai Ballot concurrent? | KHÔNG |
| Hai Membership khác nhau vote thành công? | CÓ; critical section hiện được session lock tuần tự hóa |
| Same Account có hai registration cùng Event? | KHÔNG |
| Free Event vượt capacity khi concurrent? | KHÔNG |
| PENDING_PAYMENT giữ chỗ concurrency-safe? | CÓ |
| Registration + Billing Outbox atomic? | CÓ |
| Duplicate Billing Inbox event apply hai lần? | KHÔNG |
| QR concurrent tạo hai Attendance? | KHÔNG |
| QR/Manual race tạo hai Attendance? | KHÔNG |
| Offline/online race tạo hai Attendance? | KHÔNG |
| Same ClientOperationId tạo duplicate effect? | KHÔNG |
| Same ID khác payload overwrite operation cũ? | KHÔNG |
| PostgreSQL enforce TokenHash uniqueness? | CÓ |
| JSONB verify trên PostgreSQL thật? | CÓ |
| Thêm migration? | KHÔNG |
| Đổi public API? | KHÔNG |
| Đổi business rules? | KHÔNG |
| Production AI Event Planning E2E đã verify? | KHÔNG, transport vẫn DEFERRED |
| QR performance p95 đã verify? | KHÔNG; không chạy load test |

All earlier product and integration decisions remain in force. These are functional,
relational and concurrency checks on the stated PostgreSQL environment, not a load
acceptance result or production-deployment certification. No further feature work follows.
