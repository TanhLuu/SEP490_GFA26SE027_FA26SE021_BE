# PHASE 9 — Final PostgreSQL verification and handoff

**VERIFIED 2026-10-07: real PostgreSQL18.1, 26/26 physical business tables, 17 internal RESTRICT FKs, 0 external FKs, 162/162 tests PASS. No new migration or feature.** Two verified production exception/transaction defects were fixed in Infrastructure. Product/integration/performance decisions remain separately deferred.

## 1. Environment and safety

Windows x64; Docker executable exists but daemon was unavailable. No repository Testcontainers convention was found. Used installed PostgreSQL binaries discovered through environment/installation/PATH to initialize a **private temporary cluster**, bound to127.0.0.1 on an ephemeral port. Username/password were randomly generated for this test instance; SCRAM authentication. Password initialization file is removed after initdb, credentials stay out of diagnostics/reports. No production credentials or existing development database was used.

Running server queries, not binary assumptions:

- SHOW server_version: **18.1**.
- SELECT version(): **PostgreSQL 18.1 on x86_64-windows, compiled by msvc-19.44.35221, 64-bit**.
- EF Core8.0.11; Npgsql EF provider8.0.8; actual Npgsql8.0.4 from restored assets.

One server per xUnit collection; each test gets a fresh b2b_verification_<32hexUUID> database and direct real Npgsql/EF options. Fixture verifies empty public catalog before migration. Cleanup requires exact name regex, the fixture's own in-memory database ownership set and matching connection database. It never drops arbitrary configured databases/schemas or calls EnsureDeleted. Supplied test admin configuration is accepted only for localhost/postgres; it is used solely to create/drop owned generated databases. Existing production Database-name guard is unchanged; HTTP test factory replaces DbContext options only for generated verification databases.

Fixture closes pools, drops its owned databases and stops/deletes its generated cluster after the collection. Directory deletion verifies an absolute path below the temp root with the generated cluster prefix. Startup/process/gate/race waits are bounded; PostgreSQL unavailable **fails**, never silently skips. Interrupted fixture debugging directories were also explicitly removed; final run left no verification cluster behind.

## 2. Migrations and immutable schema

Actual repository inventory: **7 migrations**, all applied to empty PostgreSQL databases, exactly once in __EFMigrationsHistory:

- 20261007071147_InitialB2BNetworkingFoundation
- 20261007073454_AddBusinessNeeds
- 20261007075901_AddTradeOpportunities
- 20261007082539_AddIntroductionsAndConnections
- 20261007085428_AddB2BMessaging
- 20261007092037_AddB2BMeetings
- 20261007101307_AddOutcomesAndBusinessCards

Repeat Database.MigrateAsync succeeds as a no-op; applied inventory stays exactly7. No manual table DDL or alternate model converter makes catalog tests pass. Database creation is test infrastructure; all business schema DDL comes from migrations.

**Phase9 added0 migrations,0 tables,0 columns,0 FKs,0 indexes.** Source SHA256 comparison confirms every existing migration/designer/snapshot unchanged from Phase-9 entry. Snapshot SHA256 remains5A3F2945E3880B3EB1861344596BBF6AC2348CF6A1E2DF2C55601F7AF613E1C2. No canonical defect requiring a schema decision was found.

## 3. Physical tables

Queried information_schema.tables for public BASE TABLE, excluding __EFMigrationsHistory. Exact business inventory: **26**.

| # | Physical table |
| --- | --- |
| 1 | CompanySearchProjection |
| 2 | CompanyIndustryProjection |
| 3 | CompanyCapabilityProjection |
| 4 | CompanyMembershipProjection |
| 5 | BusinessNeed |
| 6 | BusinessNeedScope |
| 7 | TradeOpportunity |
| 8 | TradeOpportunityRequirement |
| 9 | OpportunityInvitation |
| 10 | SavedOpportunity |
| 11 | BusinessIntroduction |
| 12 | Connection |
| 13 | ConnectionContext |
| 14 | ConnectionHistory |
| 15 | Conversation |
| 16 | Message |
| 17 | MessageAttachment |
| 18 | MessageReceipt |
| 19 | Meeting |
| 20 | MeetingParticipant |
| 21 | MeetingHistory |
| 22 | ConnectionOutcome |
| 23 | OutcomeConfirmation |
| 24 | BusinessCard |
| 25 | InboxMessage |
| 26 | OutboxMessage |

No Recommendation/Feedback/AI run table, Company/Membership master, Event, Billing, Contract, Deal, Order or commercial payment entity was added.

## 4. Physical foreign keys

Queried pg_constraint, pg_class/pg_namespace and ordered child/parent attributes directly. **17 internal FKs,0 external-schema/service FKs.** Every parent is one of the26 public B2B tables. Actual delete action is RESTRICT (pg_catalog confdeltype=r); no CASCADE assumption or schema rewrite.

| Child table | Child column | Parent table | Parent column | Delete |
| --- | --- | --- | --- | --- |
| BusinessNeedScope | BusinessNeedId | BusinessNeed | BusinessNeedId | RESTRICT |
| TradeOpportunityRequirement | TradeOpportunityId | TradeOpportunity | TradeOpportunityId | RESTRICT |
| OpportunityInvitation | TradeOpportunityId | TradeOpportunity | TradeOpportunityId | RESTRICT |
| BusinessIntroduction | BusinessNeedId | BusinessNeed | BusinessNeedId | RESTRICT |
| BusinessIntroduction | TradeOpportunityId | TradeOpportunity | TradeOpportunityId | RESTRICT |
| ConnectionContext | ConnectionId | Connection | ConnectionId | RESTRICT |
| ConnectionHistory | ConnectionId | Connection | ConnectionId | RESTRICT |
| Conversation | ConnectionId | Connection | ConnectionId | RESTRICT |
| Message | ConversationId | Conversation | ConversationId | RESTRICT |
| Message | ReplyToMessageId | Message | MessageId | RESTRICT |
| MessageAttachment | MessageId | Message | MessageId | RESTRICT |
| MessageReceipt | MessageId | Message | MessageId | RESTRICT |
| Meeting | ConnectionId | Connection | ConnectionId | RESTRICT |
| MeetingParticipant | MeetingId | Meeting | MeetingId | RESTRICT |
| MeetingHistory | MeetingId | Meeting | MeetingId | RESTRICT |
| ConnectionOutcome | ConnectionId | Connection | ConnectionId | RESTRICT |
| OutcomeConfirmation | ConnectionOutcomeId | ConnectionOutcome | ConnectionOutcomeId | RESTRICT |

## 5. PKs, uniqueness, indexes and physical types

Catalog queries use index key columns/ordinality and uniqueness flags, not invented index names. Composite PKs verified: CompanyIndustryProjection(CompanyId,IndustryId), BusinessNeedScope(BusinessNeedId,TenantId), MessageReceipt(MessageId,RecipientAccountId). Normal UUID keys remain intact.

Physical unique semantics verified:

| Table | Unique key |
| --- | --- |
| OpportunityInvitation | TradeOpportunityId,CompanyId |
| SavedOpportunity | AccountId,CompanyId,ObjectType,ObjectId |
| Connection | CompanyAId,CompanyBId |
| Conversation | ConnectionId |
| MessageReceipt | MessageId,RecipientAccountId (PK) |
| MeetingParticipant | MeetingId,AccountId |
| OutcomeConfirmation | ConnectionOutcomeId,CompanyId |
| BusinessCard | QrTokenHash |

ConnectionHistory(ConnectionId,OccurredAt), Message(ConversationId,SentAt) and Connection(Status) indexes physically verified. The original CompanyCapabilityProjection uses **separate CompanyId and Status indexes**, CompanyMembershipProjection separate TenantId and CompanyId, InboxMessage separate Status and ReceivedAt, OutboxMessage separate Status and OccurredAt. These are actual mappings/migrations, unlike compound examples in the request; assumptions were corrected instead of modifying schema. No semantic unique context constraint exists. No unique(ConnectionId) on ConnectionOutcome; multiple outcomes physically persist for the same connection.

| Representative columns | Physical type/bound |
| --- | --- |
| CompanySearchProjection.CompanyId | uuid |
| BusinessNeed.CreatedAt, TradeOpportunity.ValidUntil, Connection.RequestedAt | timestamp with time zone |
| Message.SentAt, Meeting.StartsAt, BusinessCard.IssuedAt | timestamp with time zone |
| InboxMessage.OccurredAt, OutboxMessage.OccurredAt | timestamp with time zone |
| InboxMessage.Payload, OutboxMessage.Payload | jsonb |
| BusinessNeed.Version, CompanySearchProjection.SourceVersion, MessageAttachment.FileSizeBytes | bigint |
| InboxMessage.PayloadVersion, OutboxMessage.RetryCount | integer |
| CompanyIndustryProjection.IsPrimary, Requirement.IsMandatory | boolean |
| BusinessCard.QrTokenHash | bytea |
| CompanySearchProjection.DisplayName | varchar255 |
| TradeOpportunity.Title, Meeting.Title | varchar250 |
| Conversation.Status | varchar20 |
| MessageAttachment.FileName | varchar255 |
| Meeting.MeetingUrl | varchar1000 |
| BusinessCard.DisplayName/PositionTitle | varchar150 |

JSONB roundtrip verifies semantic nested object, array, boolean and numeric values from payloads containing string data; no JSON whitespace/string-format assumption. UTC DateTimeOffset values roundtrip through real timestamptz at PostgreSQL-supported precision. Actual hash bytes roundtrip through bytea; plaintext→SHA256→lookup resolves the correct ACTIVE card, expired/revoked resolve404. No plaintext token column, Inbox/Outbox token payload or test/report token dump.

## 6. Deterministic races and actual mechanisms

Each synchronized race uses **two independent DbContexts/Npgsql connections**, verified by two distinct backend process IDs in SaveRaceGate. Gate uses TaskCompletionSource with RunContinuationsAsynchronously. Most races release immediately before first SaveChanges; the context COMMIT regression instead gates after both physical saves and before either commit, forcing the late serialization failure path. Bound30seconds at gate and60seconds per paired operation; no Thread.Sleep/Task.Delay timing guesses.

Production UnitOfWorks and Inbox processor use explicit **SERIALIZABLE**, recorded at the gate. Direct context characterization uses explicit READ COMMITTED, also recorded. No SELECT FOR UPDATE mechanism is claimed. Version tokens are present only where canonical mappings already have them. API conflicts are checked for absence of raw SQLSTATE, constraint names and provider stack traces.

| Scenario | Actual protection/isolation | Executed result |
| --- | --- | --- |
| Projection duplicate EventId | SERIALIZABLE; Inbox EventId PK; existing max3 processing attempts | One Processed +one Duplicate, one initial projection effect; no error escape. |
| SourceVersion Company/Capability/Membership | SERIALIZABLE projection processor; SourceVersionPolicy incoming>stored | 10 then9 then10 retains10; same-version values do not overwrite. |
| Need pause vs close, sameExpectedVersion1 | SERIALIZABLE +Version concurrency token | One200 +one409; Version2; one committed Outbox event. |
| Duplicate OpportunityInvitation | SERIALIZABLE predicate check +unique(OpportunityId,CompanyId) | One200 +one409; one invitation/Outbox. |
| Duplicate SavedOpportunity | SERIALIZABLE visibility/duplicate check +unique(AccountId,CompanyId,ObjectType,ObjectId) | One201 +one409; one bookmark. |
| Opportunity close vs cancel | SERIALIZABLE row update; no Version property | One200 +one409; one terminal state/Outbox. Characterization only; stale sequential edits unresolved. |
| Connection A→B vs B→A | SERIALIZABLE +canonical UUID pair +unique(CompanyAId,CompanyBId) | One200 +one409; one pair, one Context, one PENDING History and Outbox. |
| Connection accept vs decline, Version0 | SERIALIZABLE +Version concurrency token | One200 +one409; Version1, one committed transition History/Outbox. |
| Duplicate context check then insert | SERIALIZABLE predicate dependency, no semantic unique constraint | Application/UoW200 +409 and one context; public HTTP race also200 +409. |
| Direct duplicate context inserts | Two explicit READ COMMITTED transactions, same save gate; no semantic uniqueness | Both commit duplicate semantics. Decision retained; no constraint added. |
| OpenConversation same connection | SERIALIZABLE parent/absence check +unique(ConnectionId) | One200 +one409; one Conversation. Existing result is returned on later opens. |
| Message delivered/read ACK | SERIALIZABLE +composite PK(MessageId,RecipientAccountId) | One200 +one409; explicit read retry succeeds. One receipt, DeliveredAt<=ReadAt, older subsequent ACK does not regress. |
| Add same Meeting participant | SERIALIZABLE parent/count check +unique(MeetingId,AccountId) | One200 +one409; one additional account row. |
| Two eligible Meeting acceptance operations | SERIALIZABLE +Meeting Version concurrency token | One200 +one409; CONFIRMED Version1, exactly one CONFIRMED History/Outbox. Losing accept is a conflict; no automatic retry. |
| Meeting reschedule vs cancel, Version1 | SERIALIZABLE +Version concurrency token | One200 +one409; Version2, only committed lifecycle History/Outbox. |
| Outcome duplicate response from same Company | SERIALIZABLE predicate check +unique(OutcomeId,CompanyId) | One201 +one409. Different Company may separately respond; two distinct Company rows coexist. |
| Duplicate BusinessCard hash | SERIALIZABLE OutcomeAndCard UoW; unique bytea QrTokenHash | Duplicate rejected as safe409 BUSINESS_CARD_ISSUANCE_CONFLICT; one original Card. |

All race rows above passed. Pair/receipt/participant/response invariants rely on existing physical constraints and serializable transaction checks. Ordinary business commands have **no new automatic retry**. Inbox alone retains its existing max3 retry mechanism; race verifies duplicate EventId semantic effect.

The Meeting confirmation test has accepted creator plus two eligible opposite-Company pending accounts, either of whose acceptance can confirm. One commits, one conflicts; it does not claim both simultaneous requests succeed. History/outbox/version correspond only to committed state.

CONNECTION_CONTEXT_DUPLICATE_RACE_DECISION_REQUIRED remains: the forced current SERIALIZABLE application/UoW race commits one context, while synchronized independent READ COMMITTED direct writers can both commit duplicate semantics. No global semantic uniqueness guarantee is manufactured.

TRADE_OPPORTUNITY_CONCURRENCY_DECISION_REQUIRED remains: overlapping close/cancel is protected by current SERIALIZABLE writes, but Opportunity has no ExpectedVersion; stale sequential update semantics remain a product/design decision. No Version or migration added.

## 7. Transactions, privacy and actual defects

Test-only FailAfterSave throws **after real PostgreSQL writes complete but before UnitOfWork commit**, proving rollback by fresh independent reads:

| Case | Atomic rollback verified |
| --- | --- |
| Inbox/projection | Inbox initially inserted, projection physically saved, callback fails; neither intended projection nor Inbox PROCESSED row remains |
| Need update | Title/Version, old/new scopes and Outbox all revert; no partial replacement set |
| Connection request | Losing/failed Connection, Context, History and Outbox leave no partial second pair |
| Meeting create | Meeting, both Participants, CREATED History and Outbox absent after fault |
| Outcome report | Outcome and Outbox absent after fault |
| Card issue | Card and Outbox absent after fault |

JSONB Inbox/Outbox roundtrip and successful business-flow Outbox rows remain persisted appropriately. Outbox stays PENDING/PublishedAt null. No broker publication or transport completion is faked.

Real PostgreSQL-backed HTTP privacy case permits participant message read and denies unrelated Company404/Association Admin403. Authentication/ownership/permission tests use explicit **synthetic test contracts**, not claims of production IAM completion. Test factory disables logging providers for these PostgreSQL HTTP hosts; reports/catalog artifacts contain only metadata/version/results, not Message.Content, attachment keys, meeting details, outcome comments, token/hash bytes, JWT or connection credentials.

Two production code defects, classB (fixable without schema changes), were demonstrated:

1. Npgsql execution strategy wrapped serialization failures as InvalidOperationException→DbUpdateException→PostgresException; old lookup inspected only outer/one-inner and missed them. Racing public operations returned500; Inbox duplicate delivery did not execute its intended retry. Shared PostgresFailure.Find walks the exception chain; existing conflict/retry policies and safe codes remain unchanged.
2. A serializable conflict may be raised at COMMIT, with Npgsql transaction already completed. Calling RollbackAsync then raised a completed-transaction exception and masked the original conflict. Shared cleanup uses Npgsql transaction disposal, which rolls back pending work and tolerates already completed work; other provider rollback behavior remains. Real UoW plus HTTP duplicate-context regressions verify safe409 and one committed context. This follows [Npgsql8.0.4 transaction source](https://github.com/npgsql/npgsql/blob/v8.0.4/src/Npgsql/NpgsqlTransaction.cs).

Only Infrastructure's seven existing UnitOfWork/processor implementations plus the shared helper changed in production. No endpoint, command, query, actor policy, isolation level, retry count, canonical mapping or business feature changed.

## 8. Exact tests and quality gates

Added **16 nontrivial PostgreSQL Facts**:3 catalog/migration and13 persistence tests grouping equivalent scenarios. Existing146 remain present and passed.

| Suite | Final result |
| --- | --- |
| Unit | 65/65 PASS |
| Existing Integration | 81/81 PASS |
| PostgreSQL Verification | 16/16 PASS |
| Full Integration project | 97/97 PASS |
| Full B2B solution | **162/162 PASS;0 skipped,0 failed** |

Executed restore/build, baseline-only146 tests, targeted PostgreSQL16 tests and full162 regression with TRX artifacts. Initial real-race failures above were corrected; final complete suite passed. No silent PostgreSQL skip and no only-targeted acceptance.

~~~powershell
dotnet restore services/b2b-networking-service/BizConnect.B2BNetworking.sln
dotnet build services/b2b-networking-service/BizConnect.B2BNetworking.sln --no-restore
dotnet test services/b2b-networking-service/BizConnect.B2BNetworking.sln --no-build --no-restore --filter "Category!=PostgresVerification"
dotnet test services/b2b-networking-service/BizConnect.B2BNetworking.sln --no-build --no-restore --filter "Category=PostgresVerification"
dotnet test services/b2b-networking-service/BizConnect.B2BNetworking.sln --no-build --no-restore --logger trx
dotnet format services/b2b-networking-service/BizConnect.B2BNetworking.sln --verify-no-changes --no-restore
~~~

Restore PASS; build PASS **0 warnings/0 errors**; format PASS exit0; git diff --check PASS. Windows test/cluster setup used approved test execution; no production credentials. EF drift command from service root:

~~~powershell
dotnet ef migrations has-pending-model-changes --no-build --project src/BizConnect.B2BNetworking.Infrastructure --startup-project src/BizConnect.B2BNetworking.Infrastructure
~~~

PASS: **No changes have been made to the model since the last migration.** Migration/snapshot checksums unchanged.

Portable script scripts/verify-postgres.ps1 defaults to full tests/build/format/drift; -PostgresOnly filters real tests. Optional B2B_POSTGRES_BIN controls portable binary discovery; optional B2B_POSTGRES_TEST_ADMIN identifies an explicitly provided disposable localhost/postgres server. Secrets are never printed/embedded. Script syntax parsed successfully; its underlying commands were executed in the final validation. Missing prerequisites fail; no claims of PostgreSQL verification until suite passes.

Sanitized environment and catalog evidence: .artifacts/postgres/environment.json, catalog-schema.json, catalog-columns-indexes.json. Full test TRX files reside under UnitTests/TestResults and IntegrationTests/TestResults (ignored runtime artifacts). No private application data is exported.

## 9. Verified / deferred matrix and final scope

| Status | Items |
| --- | --- |
| VERIFIED | POSTGRESQL_REAL_APPLY; POSTGRESQL_SCHEMA_CATALOG; POSTGRESQL_PROJECTION_IDEMPOTENCY; POSTGRESQL_BUSINESS_NEED_CONCURRENCY |
| VERIFIED | POSTGRESQL_INVITATION_UNIQUENESS; POSTGRESQL_SAVED_OPPORTUNITY_UNIQUENESS; POSTGRESQL_CONNECTION_PAIR_CONCURRENCY; POSTGRESQL_CONNECTION_VERSION_CONCURRENCY |
| VERIFIED | POSTGRESQL_CONVERSATION_UNIQUENESS; POSTGRESQL_MESSAGE_RECEIPT_CONCURRENCY; POSTGRESQL_MEETING_CONCURRENCY; POSTGRESQL_OUTCOME_CONFIRMATION_CONCURRENCY |
| VERIFIED | POSTGRESQL_QR_HASH_UNIQUENESS; POSTGRESQL_JSONB_TIMESTAMPTZ; representative atomic rollback; REALTIME_MESSAGE_FUNCTIONAL |
| NOT_VERIFIED | REALTIME_MESSAGE_P95; API/QR/AI performance/load NFRs; AI_B2B_MATCHING_E2E; concurrent message ordering/outcome-report append races not covered by this suite |
| PARTIAL | Unversioned Opportunity concurrency characterization; FR140_OUTCOME_MILESTONE_ALIGNMENT |
| DEFERRED | AI_B2B_MATCHING_TRANSPORT; AI_B2B_MATCHING_CONTRACT_REQUIRED; AI_MATCH_CANDIDATE_PROJECTION_SYNC; explanation/feedback persistence and idempotency contract |
| DEFERRED | EVENT_MEETING_LINK; QR_CONNECTION_PROVENANCE; prior ownership/permission/projection transports and product-policy decisions |
| DECISION_REQUIRED | CONNECTION_CONTEXT_DUPLICATE_RACE_DECISION_REQUIRED; TRADE_OPPORTUNITY_CONCURRENCY_DECISION_REQUIRED; RECOMMENDATION_FEEDBACK_PERSISTENCE_DECISION_REQUIRED |

All prior product decisions in PHASE1–PHASE8 reports remain unless the specific PostgreSQL verification status above was actually exercised. No cross-association, interest/bookmark representation, contact disclosure, anti-spam, retention or source-provenance policy was redesigned.

Architecture retained: Controller→ISender→Application Handler; no Controller DbContext, nested MediatR atomic orchestration or Application API/Infrastructure dependency introduced. Application/Domain/API source hashes unchanged during Phase9; only declared Infrastructure defect fixes. No cross-database query/FK. Canonical tables confirm service does not own Company/Membership masters, Event, Billing, AI recommendations, Contract/Deal/Order or B2B commercial payment. Journey remains Need/Opportunity→Introduction/Connection→Messaging/Meeting→Outcome plus BusinessCard QR.

Persistence correctness verification is complete within this scope; this report does not claim every SRS/product/integration/performance requirement is complete.

## 10. Phase-9-only files manifest

Relative paths under services/b2b-networking-service/. Existing uncommitted Phase5–8 work is retained; git status includes it separately.

| File | Phase9 change |
| --- | --- |
| README.md | Final verification, current statuses/totals and reproduction |
| PHASE9-POSTGRESQL-VERIFICATION-REPORT.md | This final report |
| scripts/verify-postgres.ps1 | Safe portable verification command wrapper |
| tests/BizConnect.B2BNetworking.IntegrationTests/FoundationFactory.cs | Optional Npgsql connection/interceptors; no SQLite converter on PG path; suppress PG HTTP logs |
| tests/BizConnect.B2BNetworking.IntegrationTests/PostgreSql/PostgresFixture.cs | Temporary server, generated database guard, real migrations, bounded save/fault gates |
| tests/BizConnect.B2BNetworking.IntegrationTests/PostgreSql/PostgresCases.cs | Synthetic auth/world and public race helpers/backend/isolation assertions |
| tests/BizConnect.B2BNetworking.IntegrationTests/PostgreSql/PostgresCatalogTests.cs |3 physical catalog/migration Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/PostgreSql/PostgresPersistenceTests.cs |13 grouped persistence/race/rollback/privacy Facts |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/PostgresFailure.cs | New shared nested-exception lookup/completed transaction-safe cleanup |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/BusinessNeedUnitOfWork.cs | Use shared lookup/cleanup |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/OpportunityUnitOfWork.cs | Use shared lookup/cleanup |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/NetworkingUnitOfWork.cs | Use shared lookup/cleanup |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MessagingUnitOfWork.cs | Use shared lookup/cleanup |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MeetingUnitOfWork.cs | Use shared lookup/cleanup |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/OutcomeAndCardUnitOfWork.cs | Use shared lookup/cleanup |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/IntegrationEventProcessor.cs | Recognize wrapped transient/duplicate failures and preserve intended retry |

No changes outside B2B, no other service/shared contract edits, no new packages/project/schema changes, no Phase10 work.

## 11. Required direct answers

| Question | Answer |
| --- | --- |
| Real PostgreSQL executed? | CÓ. |
| Actual PostgreSQL version? | 18.1 — PostgreSQL 18.1 on x86_64-windows, compiled by msvc-19.44.35221, 64-bit. |
| Database started empty? | CÓ; catalog checked before each migration apply. |
| All migrations applied from empty? | CÓ; all7. |
| New Phase-9 migration? | KHÔNG. |
| Exactly26 business tables physically present? | CÓ; excludes __EFMigrationsHistory. |
| Exactly17 internal FKs physically present? | CÓ; all RESTRICT. |
| Any external/cross-database FK? | KHÔNG. |
| JSONB physically verified? | CÓ; catalog and semantic roundtrip. |
| TIMESTAMPTZ physically verified? | CÓ; catalog and UTC roundtrip. |
| BYTEA QrTokenHash physically verified? | CÓ; catalog and byte[] lookup/uniqueness. |
| Critical UNIQUE constraints physically verified? | CÓ. |
| SourceVersion stale event protection verified on PostgreSQL? | CÓ; Company, Capability and Membership. |
| Inbox duplicate EventId verified on PostgreSQL? | CÓ; synchronized independent connections. |
| BusinessNeed stale Version race verified? | CÓ. |
| Duplicate OpportunityInvitation race verified? | CÓ. |
| Duplicate SavedOpportunity race verified? | CÓ. |
| A→B/B→A concurrent Connection creates one pair? | CÓ. |
| Connection lifecycle race has one committed winner? | CÓ. |
| Concurrent Conversation open creates one Conversation? | CÓ. |
| MessageReceipt concurrent ACK keeps one row? | CÓ; losing conflict is explicitly retried for read completion. |
| Meeting participant/confirmation concurrency verified? | CÓ; plus lifecycle Version race. |
| OutcomeConfirmation duplicate race verified? | CÓ; different Company responses remain independent. |
| BusinessCard duplicate hash protected by PostgreSQL? | CÓ. |
| Plaintext QR token persisted? | KHÔNG. |
| Outbox/transaction rollback representative cases verified? | CÓ; failures after physical writes before commit. |
| Private message content leaked to report/log? | KHÔNG; no private values or tokens dumped. |
| AI production matching implemented in Phase9? | KHÔNG; controlled503 preserved. |
| AI real E2E verified? | KHÔNG; NOT_VERIFIED / DEFERRED. |
| Realtime functional remains verified? | CÓ; retained SignalR tests PASS. |
| Realtime p95 verified? | KHÔNG; NOT_VERIFIED. |
| Existing146 tests still pass? | CÓ; all retained. |
| EF model drift? | KHÔNG. |
| B2B service requires another feature phase after successful Phase9? | KHÔNG, unless a new requirement or approved defect fix appears. |

**DỪNG service B2B sau Phase9 thành công. Không triển khai Phase10, deferred AI contract hay product-policy gaps.**
