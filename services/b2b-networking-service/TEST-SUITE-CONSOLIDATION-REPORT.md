# TEST SUITE CONSOLIDATION REPORT

Ngày xác nhận: 2026-10-07. Phạm vi: `services/b2b-networking-service/`.

## 1. Kết quả

**162 → 18 automated tests; 18/18 PASS, 0 failed, 0 skipped.**

| Suite | Trước | Sau | Passed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| Unit | 65 | 4 | 4 | 0 |
| Integration workflows | 81 | 8 | 8 | 0 |
| Real PostgreSQL | 16 | 6 | 6 | 0 |
| Tổng | 162 | 18 | 18 | 0 |

PostgreSQL tests vẫn ở folder `IntegrationTests/PostgreSql`, cùng Integration test project.
Vì vậy output assembly là **Unit 4/4 + Integration assembly 14/14**;
14 được tách thành 8 workflow + 6 PostgreSQL qua namespace và Category=PostgresVerification.

Đã xác nhận bằng `dotnet test --list-tests` và kết quả thực thi/TRX, không suy ra từ số file.
Không còn Theory/InlineData nhân số case, Skip, Ignore hoặc test cũ bị comment out.
Các method test cũ đã bị xóa; assertion cần thiết được viết lại/gộp thành scenario.
Một assertion lỗi sẽ fail toàn scenario và chỉ rõ vị trí assertion.

## 2. Exact final test names và features của 18 tests

### Unit — exactly 4

| ID | Exact test name | Critical coverage |
| --- | --- | --- |
| U1 | BusinessNeed_Policies_And_Lifecycle_AreEnforced | Canonical NeedType/Visibility, owner đúng Company, ACTIVE projection và từng membership scope, effective window, PRIVATE/scoped/public/cross-association fail-closed, DRAFT→ACTIVE→PAUSED→ACTIVE→CLOSED, terminal rejection, stale ExpectedVersion không đổi fields/scopes. |
| U2 | Connection_Pair_Lifecycle_And_ContextPolicies_AreEnforced | Pair A↔B canonical, self/empty rejection; DIRECT/Need/Opportunity/Introduction/Event reference shape; production Event/association dependency fail-closed; không tự tạo AI/QR source; recipient/requester/unrelated authorization; CONNECTED/DECLINED/CLOSED/BLOCKED, stale version, reusable pair không reset state. |
| U3 | Messaging_Privacy_And_ReceiptPolicies_AreEnforced | Connected participant authorization, cả Association Admin/SUPER_ADMIN bị từ chối; TEXT/FILE/SYSTEM validation; reply cùng conversation; receipts idempotent, Read implies Delivered, monotonic timestamps, unread; attachment dependency fail-closed. |
| U4 | Meeting_Outcome_Qr_AndAiSafetyPolicies_AreEnforced | ONLINE/OFFLINE, connected identity, cả hai Company acceptance, stale version, reschedule/terminal; canonical outcomes và bilateral responses; CSPRNG/SHA-256 hash-only card, revoke/expiry, QR request chỉ PENDING; AI tenant/candidate filtering, revalidation, advisory workflow không mutation, explanation không thay rank/score. |

U4 dùng ba nhóm assertion helpers `MeetingPolicies`, `OutcomeCardPolicies`,
`MatchingPolicies`; các helper không mang test attribute và không được runner discover.
Privacy của message đối với analytics/AI còn được chứng minh bằng dữ liệu riêng tư thật
trong I6/I8, thay vì chỉ kiểm tra hình dạng DTO ở Unit layer.

### Integration — exactly 8

| ID | Exact test name | Critical coverage |
| --- | --- | --- |
| I1 | BusinessNeed_FullFlow_CreateActivateDiscoverUpdateClose | Trusted Company/Membership → DRAFT + deduplicated scope → activate → eligible discovery/wrong Tenant invisibility → scope update/version → stale conflict → close/disappear. Fault Outbox rollback giữ Need/scope/version trước mutation; chỉ successful changes có pending Outbox. |
| I2 | TradeOpportunity_FullFlow_InvitationBookmarkAndVisibility | Association tạo Opportunity + Requirement; OPEN/MEMBERS_ONLY; INVITED_ONLY trước/sau invite, wrong owner, accept/decline, duplicate invitation; bookmarks cho cả Need/Opportunity và duplicate; không tự Connection, bookmark không đổi lifecycle và không có OpportunityInterest table. |
| I3 | Introduction_AndConnection_FullFlow | Association introduction/accept không tạo Connection; explicit request với atomic Context/History/Outbox rollback; canonical pair, target accept/version; reuse reverse pair và thêm DIRECT/Need/Opportunity contexts; wrong tenant/Company, EVENT 503, AI/QR source rejection; stale close, close/block terminal; không tự Conversation. |
| I4 | Messaging_FullFlow_PrivateChatReplyReceiptUnreadAndRealtime | Một connected pair mở cùng logical Conversation, trusted TEXT sender, fake trusted FILE verifier, reply và actual cross-conversation reference rejection; participant-only history, admin/unrelated denial; delivered/read/unread/account isolation; real SignalR WebSocket authorized subscribe/push sau commit; Connection close chặn send nhưng giữ historical read. |
| I5 | Meeting_FullLifecycle_CreateAcceptRescheduleComplete | Cùng Meeting: creator ACCEPTED/counterpart PENDING → CONFIRMED một history → reschedule/version/PROPOSED → counterpart re-confirm → complete sau StartsAt; retained history, stale/terminal rejection, admin/unrelated denial; không tự Outcome. |
| I6 | Outcome_Confirmation_AndInteractionHistory_FullFlow | Participant reports nhiều outcomes; counterpart CONFIRMED/ACKNOWLEDGED/DISPUTED, duplicate per Company, unrelated denial, atomic rollback, reporter response độc lập; Connection không đổi; interaction history gồm Introduction/Connection/Meeting/Outcome metadata và không chứa private message/summary/comment/description. |
| I7 | BusinessCard_Qr_FullFlow_IssueResolveRevoke_NoSideEffects | Issue trả token, persisted SHA-256 khác plaintext; list không trả lại token; resolve đúng whitelist 5 fields, không account/hash/object key/token; scan không mutation, self-request denied, explicit request PENDING với DIRECT provenance; không Meeting/Outcome; revoke/expiry fail. |
| I8 | AiMatchingBoundary_AuthorizationPrivacyRevalidationAndFailClosed | Need owner/exact Tenant và Opportunity exact Association authorization trước AI; chỉ ACTIVE Company + ACTIVE membership vào request; foreign/inactive/unknown/stale kết quả bị loại, candidate mất ACTIVE trong lúc AI phải bị loại sau fresh read; valid rank/score giữ nguyên, explanation DEFERRED; private graph/QR không vào request/response/read queries; business snapshot không đổi; production deferred adapter trả controlled 503 AI_B2B_MATCHING_CONTRACT_REQUIRED. |

I4 tạo một conversation thứ hai chỉ để có message reference thực sự thuộc conversation khác.
Các bước open/send/FILE/reply/receipt/unread/SignalR/close/history đều chạy trên cặp chính.

### Real PostgreSQL — exactly 6

| ID | Exact test name | Critical coverage |
| --- | --- | --- |
| P1 | Postgres_MigrationsAndCatalog_AreCanonical | Empty DB → 7 migrations → repeat no-op; exactly 26 canonical tables, 17 internal RESTRICT FKs, 0 external; migration history, composite PKs, physical uuid/timestamptz/jsonb/bytea/bigint and critical indexes/uniques. Running server phải là PostgreSQL 18.x. |
| P2 | Postgres_ProjectionInboxAndBusinessNeedConcurrency_AreSafe | Concurrent duplicate Inbox EventId; higher SourceVersion wins/stale/equal ignored cho Company/Capability/Membership; Inbox+projection rollback; cùng ExpectedVersion Need có một winner, Version tăng một; Need/scope/Outbox rollback sau physical writes. |
| P3 | Postgres_OpportunityAndConnectionUniqueness_AreSafe | Concurrent invitation/bookmark unique; A→B/B→A một canonical Connection, Context/History/Outbox consistency và rollback; Connection lifecycle/version một winner; giữ characterization no-Version Opportunity và ConnectionContext duplicate decision. |
| P4 | Postgres_MessagingConcurrencyAndPrivacy_AreSafe | Concurrent OpenConversation một row; real message persistence và participant-only read/admin/unrelated denial; concurrent Delivered/Read một receipt, explicit retry và clock regression không đảo timestamps. |
| P5 | Postgres_MeetingAndOutcomeConcurrency_AreSafe | Duplicate MeetingParticipant, simultaneous accept một semantic CONFIRMED/history, Meeting version race một committed winner; duplicate OutcomeConfirmation một Company có một row, Company counterpart độc lập; multiple outcomes. |
| P6 | Postgres_QrHashJsonbAndTransactionalRollback_AreSafe | Physical BYTEA và enforced unique hash; SHA-256 lookup/expiry/revoke, không plaintext persisted; nested Inbox/Outbox JSONB semantic roundtrip; UTC TIMESTAMPTZ roundtrip; real Meeting/Participant/History, Outcome và Card + Outbox fault rollback không partial state. |

Các race/rollback có database mới độc lập để invariant không phụ thuộc dữ liệu từ case trước.
Đây là các nhóm assertion trong sáu Facts, không phải test cũ bị ẩn hoặc skip.

## 3. Mapping coverage cũ → consolidated tests

| Old coverage area | New coverage |
| --- | --- |
| Foundation Company/Capability/Membership source versions, Inbox idempotency và projection rollback | P2; trusted projection setup và tenant isolation trong I1/I2/I8 |
| BusinessNeed policy/lifecycle/authorization/persistence/discovery | U1 + I1 + P2 |
| Opportunity requirements/visibility/invitations/bookmarks | I2 + P3; exact tenant AI boundary trong I8 |
| Introduction/pair/context/lifecycle/history | U2 + I3 + P3; introduction metadata trong I6 |
| Messaging privacy/types/replies/receipts/unread/SignalR | U3 + I4 + P4; analytics/AI private-content exclusion trong I6/I8 |
| Meeting policies/create/confirm/reschedule/complete/history | U4 + I5 + P5/P6 |
| Outcomes/confirmation/interaction history | U4 + I6 + P5/P6 |
| Card/token/hash/resolve/explicit request | U4 + I7 + P1/P6 |
| Matching authorization/candidate/privacy/rank/advisory/deferred | U4 + I8; production AI 503 cũng còn trong P4 |
| Per-phase EF schema/model/migration checks | P1 physical final catalog; EF drift CLI, no schema snapshot alteration |

## 4. Critical concurrency và rollback

| Invariant | Test | Evidence retained |
| --- | --- | --- |
| Need ExpectedVersion | P2 | Một 200 winner + một 409; Version/outbox increment đúng một |
| OpportunityInvitation/SavedOpportunity | P3 | Một committed row và sanitized conflict |
| Canonical Connection A→B/B→A | P3 | Một pair/context/history/outbox |
| Connection lifecycle/version | P3 | Một transition/history/version; deferred context characterization vẫn giữ |
| Conversation unique ConnectionId | P4 | Một conversation với hai independent writers |
| MessageReceipt | P4 | Một composite-key row, DeliveredAt ≤ ReadAt, explicit retry, monotonic time |
| Meeting participant/confirmation/version | P5 | Physical unique participant; một CONFIRMED transition/history; một version winner |
| OutcomeConfirmation | P5 | Unique cùng outcome/Company; Company khác vẫn có response riêng |
| QR hash | P6 | BYTEA unique constraint enforced bằng real insert |
| Atomic writes | P2/P3/P6 | Fault sau SQL writes trước commit; business/children/history/outbox hoặc Inbox/projection cùng rollback |

`SaveRaceGate` giữ bounded synchronization và kiểm tra hai PostgreSQL backend IDs khác nhau,
cùng isolation của production UoW. Không dùng timing/sleep để tạo race.
Late COMMIT conflict regression của ConnectionContext và READ COMMITTED duplicate
characterization vẫn thuộc P3; không thêm unique constraint để thay quyết định hiện tại.

## 5. Privacy/security, schema và SignalR

- Private chat chỉ participant; Association Admin và SUPER_ADMIN không tự đọc chat:
  U3/I4/P4. Sender lấy từ trusted actor trong I4.
- I8 seed Message.Content, Meeting.Description, Outcome.Summary, confirmation comment,
  attachment key, BusinessCard token/hash và private profile key. Captured AI request/
  response không chứa marker; SQL không đọc các private graph tables.
- I6 kiểm tra interaction metadata không chứa chat content hay private descriptions/summaries.
- I7 resolve chỉ trả businessCardId/companyId/displayName/positionTitle/companyDisplayName;
  plaintext chỉ issue response, không list/resolve/outbox; P6 xác nhận real hash persistence.
- P1 đọc information_schema/pg_constraint/pg_index: exact canonical inventory ngăn table 27,
  17 FKs đều trỏ bảng nội bộ public với RESTRICT, không external FK; 7 migrations đúng thứ tự.
- I4 dùng TestServer WebSocket với SignalR JSON handshake/Subscribe, real hub/publisher.
  Test publisher guard kiểm tra transaction đã kết thúc và message đã persisted trước push.
  Unrelated/admin subscribe bị error; authorized participant nhận đúng MessageSent payload.
  **Functional coverage; realtime p95 = NOT_VERIFIED.**
- Production AI adapter vẫn deferred: I8 assert HTTP 503 và exact controlled code
  `AI_B2B_MATCHING_CONTRACT_REQUIRED`. Không invent URL/provider/contract hoặc gọi AI thật.

## 6. Coverage chủ động loại bỏ

Không bảo toàn mọi assertion implementation detail của 162 cases.
Đã bỏ standalone DI registration/reflection, health/readiness/Swagger checks,
exhaustive paging/search permutations, per-validator/per-property/per-HTTP-status cases,
per-phase schema/table counts (6/8/12/16/20/23) và duplicate physical-type/index checks
ở SQLite/model layer. Những đường guard critical vẫn được kiểm tra trong workflow.

Không còn exhaustive Opportunity requirements replacement, every cancellation/expiry
permutation, every staff/permission combination, all fake transport/attachment fault modes,
AI timeout/malformed response permutations hoặc every query pagination scenario ở Integration.
Các canonical policy Unit guards và critical privacy, tenant, uniqueness, lifecycle,
rollback/concurrency assertions trong bảng trên được giữ.

Tradeoff: ít case độc lập hơn nên failure ở bước đầu workflow ngăn assertions bước sau.
Không tuyên bố mọi branch/error path của suite cũ vẫn được execute.

## 7. Old files actually removed

Tương đối dưới `tests/`:

- `BizConnect.B2BNetworking.UnitTests/FoundationTests.cs`
- `BizConnect.B2BNetworking.UnitTests/DependencyInjectionTests.cs`
- `BizConnect.B2BNetworking.UnitTests/OpportunityTests.cs`
- `BizConnect.B2BNetworking.UnitTests/MeetingTests.cs`
- `BizConnect.B2BNetworking.UnitTests/OutcomeCardTests.cs`
- `BizConnect.B2BNetworking.UnitTests/MatchingTests.cs`
- `BizConnect.B2BNetworking.IntegrationTests/FoundationTests.cs`
- `BizConnect.B2BNetworking.IntegrationTests/HealthTests.cs`

Thêm helper schema không còn dùng đã xóa:
`BizConnect.B2BNetworking.IntegrationTests/OutcomeCardFixtures.cs`.
`MeetingTestSchema` và `MessagingTestSchema` đã xóa khỏi retained fixtures.
Không giữ bản copy test cũ trong test projects.

## 8. Files retained/rewritten và manifest của task

| Location | Files | Change |
| --- | --- | --- |
| UnitTests | BusinessNeedTests.cs, NetworkingTests.cs, MessagingTests.cs | Rewrite/gộp thành 3 policy Facts |
| UnitTests | MeetingOutcomeQrAiPolicyTests.cs | New file: 1 Fact + merged assertion helpers |
| IntegrationTests | BusinessNeedTests.cs, OpportunityTests.cs, NetworkingTests.cs, MessagingTests.cs, MeetingTests.cs, MatchingTests.cs | Rewrite thành 6 workflows |
| IntegrationTests | OutcomeCardTests.cs | Rewrite thành 2 workflows |
| IntegrationTests/PostgreSql | PostgresCatalogTests.cs | 3 schema tests → 1 canonical catalog Fact, cùng database |
| IntegrationTests/PostgreSql | PostgresPersistenceTests.cs | 13 persistence tests → 5 cohesive Facts; critical gates/races giữ |
| IntegrationTests | MeetingFixtures.cs, MessagingFixtures.cs | Remove unused per-phase schema helper classes |
| tests | 8 test files + 1 schema-only helper file listed above | Delete |
| service root | README.md | Current suite/count/category instructions; Phase 9 historical evidence retained |
| service root | TEST-SUITE-CONSOLIDATION-REPORT.md | This report |

Unchanged shared fixtures: FoundationFactory.cs, MatchingFixtures.cs,
PostgreSql/PostgresFixture.cs, PostgreSql/PostgresCases.cs.
Test projects/dependencies unchanged; PostgreSQL folder/category structure unchanged.
Ignored evidence files: `.artifacts/test-consolidation/production-source-baseline.json`,
`production-source-audit.json`, PostgreSQL catalog/environment artifacts và final TRX.

## 9. Validation và reproducible evidence

Commands từ service root:

~~~powershell
dotnet restore BizConnect.B2BNetworking.sln
dotnet build BizConnect.B2BNetworking.sln --no-restore
dotnet test BizConnect.B2BNetworking.sln --no-build --no-restore --list-tests
dotnet test BizConnect.B2BNetworking.sln --no-build --no-restore --logger "trx;LogFileName=consolidation-final.trx"
dotnet format BizConnect.B2BNetworking.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --no-build --project src/BizConnect.B2BNetworking.Infrastructure --startup-project src/BizConnect.B2BNetworking.Infrastructure
~~~

| Check | Final result |
| --- | --- |
| Restore | PASS |
| Build | PASS, 0 warnings / 0 errors |
| Discovery | Exactly 4 Unit + 8 Integration + 6 PostgreSQL = 18 |
| Full execution | PASS: 4/4 Unit + 14/14 Integration assembly; all 6 real PG scenarios passed |
| Skipped / failed / not executed | 0 / 0 / 0 |
| Format verify | PASS, exit 0 |
| EF model drift | NONE: "No changes have been made to the model since the last migration." |
| Production source hash | 128 files checked; 0 changed, 0 added, 0 removed relative to task-entry baseline |
| Migrations | Existing 7; no new migration, migration/snapshot hashes unchanged |
| Physical schema | Exactly 26 tables / 17 internal FKs / 0 external FKs |

Final runner duration: Unit 111 ms; Integration assembly 33 s.
TRX: `tests/BizConnect.B2BNetworking.UnitTests/TestResults/consolidation-final.trx`
và `tests/BizConnect.B2BNetworking.IntegrationTests/TestResults/consolidation-final.trx`.
These are ignored local artifacts. Earlier failed draft runs were test-data/compilation/
formatting issues corrected within tests; no production defect required a source change.

**Real server:** PostgreSQL **18.1** on x86_64-windows, compiled by msvc-19.44.35221, 64-bit.
Fixture queried SHOW server_version/SELECT version() on the running temporary cluster.
Npgsql/EF real provider, generated disposable databases, all seven migrations from empty;
không SQLite substitute cho P1–P6, không silent skip khi PostgreSQL unavailable.
Sanitized metadata: `.artifacts/postgres/environment.json`, `catalog-schema.json`,
`catalog-columns-indexes.json`. No production database/credentials used.

## 10. Production/source và deferred decisions

**Production source changes trong task này: NONE.** So sánh checksum toàn bộ
`src/` (excluding bin/obj) tại đầu task với sau task, gồm source, project/config files,
migrations và model snapshot. Các thay đổi Phase 5–9 có sẵn trong working tree là baseline,
không được revert hoặc coi là thay đổi của consolidation. Không sửa behavior/rule,
endpoint, feature, CQRS/MediatR/SignalR hoặc PostgreSQL mappings.

| Decision/status | Giữ nguyên |
| --- | --- |
| AI production matching contract | DEFERRED |
| AI E2E | DEFERRED |
| realtime p95 | NOT_VERIFIED |
| Event Meeting link | DEFERRED |
| QR provenance | DEFERRED |
| FR-140 taxonomy | PARTIAL |
| ConnectionContext duplicate race decision | OPEN |
| TradeOpportunity no-Version concurrency decision | OPEN |

## 11. Required direct answers

| Question | Answer |
| --- | --- |
| Previous total tests? | 162 |
| Final total tests? | 18 |
| Unit tests? | 4 |
| Integration tests? | 8 |
| PostgreSQL tests? | 6 |
| Any skipped tests? | KHÔNG |
| Are old redundant tests actually removed? | CÓ |
| Are tests merely disabled? | KHÔNG |
| Real PostgreSQL coverage retained? | CÓ |
| PostgreSQL migration/catalog verification retained? | CÓ — P1 |
| BusinessNeed concurrency retained? | CÓ — P2 |
| Canonical Connection pair race retained? | CÓ — P3 |
| Messaging privacy retained? | CÓ — U3/I4/P4 |
| SignalR functional test retained? | CÓ — I4 |
| Meeting concurrency retained? | CÓ — P5 |
| OutcomeConfirmation concurrency retained? | CÓ — P5 |
| QR hash security retained? | CÓ — U4/I7/P1/P6 |
| AI privacy/fail-closed coverage retained? | CÓ — U4/I8 |
| Schema still exactly 26 tables / 17 FKs? | CÓ, 0 external FKs |
| New migration created? | KHÔNG |
| Production business behavior changed? | KHÔNG |
| 18/18 tests pass? | CÓ |

Stop condition hoàn tất. Không thêm feature hoặc phase mới.

