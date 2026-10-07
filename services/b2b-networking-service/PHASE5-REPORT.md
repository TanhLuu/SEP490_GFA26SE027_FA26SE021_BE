# PHASE 5 — Private Messaging and Functional Realtime

Completed 2026-10-07. Only services/b2b-networking-service/ changed.
Canonical messaging scope implemented; Phase 6 not started.
92 tests pass. Functional realtime is verified with synthetic signed JWTs in the
test host; production IAM/storage contracts, p95 and real PostgreSQL remain deferred.

## 1. Files changed

Domain messaging entities/policies; Application commands/queries and storage/realtime
interfaces; Infrastructure persistence/SignalR; API routes/auth mapping/OpenAPI;
one migration/snapshot, tests/fixtures, README/configuration and this report.
Full relative-path manifest in item 45. Baseline working tree was clean.

## 2. Migration

One new migration: 20261007085428_AddB2BMessaging.
Creates only Conversation, Message, MessageAttachment and MessageReceipt, five
restrictive internal FKs, unique ConnectionId, receipt composite PK and canonical
Message conversation/time index. Down removes those four tables in dependency order.
All eight prior migration/designer SHA-256 hashes match the pre-Phase-5 baseline.
No old migration modified, startup auto-apply or actual PostgreSQL apply performed.

## 3. Conversation mapping

Six columns: ConversationId UUID PK, ConnectionId UUID required/unique/FK,
CompanyAId/CompanyBId UUID required external references, Status varchar(20) required,
CreatedAt timestamptz required. ACTIVE/ARCHIVED/CLOSED canonical statuses.
No TenantId, LastMessageAt, unread count, creator or Version.

## 4. Message mapping

Ten canonical columns: MessageId UUID PK, ConversationId UUID required FK,
SenderAccountId/SenderCompanyId UUID required trusted external IDs,
MessageType varchar(20) required, Content nullable text, ReplyToMessageId nullable UUID
self FK, SentAt required timestamptz, EditedAt/DeletedAt nullable timestamptz.
Index ConversationId/SentAt. No content hash/search/FTS/embedding or speculative fields.

## 5. MessageAttachment mapping

Seven columns: MessageAttachmentId UUID PK, MessageId UUID required FK,
FileName varchar(255), ObjectKey varchar(500), ContentType varchar(120),
FileSizeBytes bigint, ChecksumSha256 varchar(64), all required.
Only metadata persisted; no PostgreSQL binary. No checksum unique index.

## 6. MessageReceipt mapping

Four columns: MessageId UUID required FK, RecipientAccountId UUID required external
reference, DeliveredAt/ReadAt nullable timestamptz. Composite PK below.
No Company-level receipt uniqueness, unread counter or invented account FK.

## 7. Final table count

Exactly **20 / 26 business tables**, baseline sixteen plus the four canonical additions.
EF migration history is tooling metadata, not business table twenty-one.
No Meeting, Outcome, BusinessCard, MessageReport, participant/reaction/edit-history,
UnreadCounter or AI table.

## 8. Internal FK count

Exactly **12**: existing seven retained; new Conversation → Connection,
Message → Conversation, Message.ReplyToMessageId → Message,
MessageAttachment → Message and MessageReceipt → Message.
All Restrict, including the self-reply FK.

## 9. External FK count

Exactly **0**. Sender/recipient/Company references are UUID identities only.
No FK to projection masters or another service database; no cross-database query.

## 10. Conversation.ConnectionId uniqueness

Physical unique index IX_Conversation_ConnectionId enforces at most one Conversation.
Open pre-check returns existing authorized row. PostgreSQL unique race maps to safe
409 CONVERSATION_ALREADY_EXISTS; no raw DB constraint text.
Real concurrent PostgreSQL uniqueness remains NOT_VERIFIED.

## 11. Message self-reply FK

Nullable internal ReplyToMessageId FK to Message, restrictive delete.
Application also requires the referenced Message to be inside the SAME Conversation.
Missing/cross-conversation replies share MESSAGE_REPLY_NOT_VISIBLE validation code,
without revealing another chat's content/existence.

## 12. Receipt composite PK

PK(MessageId,RecipientAccountId). Derived trusted current Account supplies recipient ID.
Different accounts in the same recipient Company keep independent read/delivery state.
No body-selected RecipientAccountId and no unique(MessageId,CompanyId).

## 13. OpenConversation behavior

OpenConversationCommand requires trusted BUSINESS_OWNER/current COMPANY scope.
Connection lookup is participant-filtered; parent must be CONNECTED.
Creates ACTIVE and copies canonical CompanyA/B from Connection; repeat returns existing.
GetConversationByConnectionQuery is read-only and returns 404 before explicit open.
Connection acceptance still creates no Conversation, including legacy connected rows.

## 14. Connection-status gating

Send checks participant-owned Conversation, exact copied pair, ACTIVE status and
CONNECTED parent both before storage I/O and again within local transaction.
Rechecks use a fresh AsNoTracking joined relationship snapshot, so pre-verification
EF identity-map state cannot hide a Connection/Conversation close during storage I/O.
CLOSED/BLOCKED/DECLINED/PENDING parent never permits new sends even if Conversation
was accidentally left ACTIVE. Hub subscription also checks live state/pair.

## 15. Conversation close behavior

NetworkingMutations calls IMessagingRepository.CloseByConnectionAsync directly on
close/block in the existing local Connection transaction. No nested mediator send.
Existing Conversation becomes CLOSED atomically with Version/History/Outbox; failure
rolls all back. No conversation/message hard delete. Phase-4 semantics retained.

## 16. SendMessage behavior

Four new commands: OpenConversationCommand, SendMessageCommand,
MarkMessageDeliveredCommand, MarkMessageReadCommand.
Five queries: GetConversationQuery, GetConversationByConnectionQuery,
GetMessagesQuery, GetUnreadMessageCountQuery, GetAttachmentAccessQuery.
All handlers in Application; controllers map to ISender only.
TEXT commits Message plus metadata Outbox. FILE commits Message, verified attachment
metadata plus Outbox together. Attachment/Outbox failure leaves no partial Message.
After commit, publisher runs through the interface, outside transaction.

## 17. MessageType rules

Canonical TEXT/SYSTEM/FILE. Public send only TEXT/FILE.
TEXT needs non-whitespace Content, no uploads. FILE requires one or more verified
upload IDs and may have caption/null Content. SYSTEM is rejected; no fake server
message generation use case introduced.
MESSAGE_CONTENT_LIMIT_SOURCE = CONFIGURABLE_IMPLEMENTATION_GUARDRAIL.
No authoritative numeric content/upload limit found. Messaging configuration defaults:
MaxContentCharacters=10,000 UTF-16 characters; MaxAttachments=5;
MaxAttachmentBytes=10 MiB; AccessLifetimeSeconds=300 (configuration maximum 900).
They bound implementation payload/enrichment/private-link lifetime, not canonical SRS
business limits. Startup validates configuration; OpenAPI reflects configured send bounds.
Content rejects non-whitespace controls; text is never evaluated/executed.

## 18. Sender identity protection

SenderAccountId/CompanyId come solely from validated trusted actor at COMPANY scope.
DTO contains message type/content/reply/upload IDs, no authoritative sender identity.
Injected sender body fields cannot alter stored sender.
Association/Staff/SuperAdmin cannot send on behalf of a business.

## 19. Reply validation

Repository fetches reply by both MessageId and the authorized ConversationId.
Application rejects null result using the same code for missing/foreign reference.
No cross-conversation content lookup. Reply never broadens visibility.

## 20. Attachment storage integration status

Repo/contracts/Notification/Company/shared sources contain no usable upload/private
storage verification/download contract.
IPrivateMessageAttachmentStore is the explicit Application boundary.
Production DeferredPrivateMessageAttachmentStore returns controlled 503.
MESSAGE_ATTACHMENT_STORAGE = DEFERRED.
Test fixture alone provides registered upload ownership/metadata; no local filesystem,
fake production object store, public bucket or invented external transport.

## 21. Attachment metadata/security policy

API sends UploadIds, never authoritative ObjectKey/name/type/checksum.
Verifier runs before transaction after participant authorization and must prove object
existence, exact upload/account/Company ownership, integrity and allowed metadata.
Application checks returned IDs/owners/count and configured size. Domain validates
bounded safe file/key, MIME shape, positive size and exactly 64 hex checksum;
checksum normalizes lowercase. B2B cannot compute unavailable binary checksum.
MIME comes from verified storage, never extension/client allowlisting.
MESSAGE_ATTACHMENT_LIMIT_POLICY_DECISION_REQUIRED: real size/count/MIME policy absent.
Invalid proof/metadata or persistence fails atomically.

## 22. Download authorization

GetAttachmentAccessQuery checks current trusted Company participant, attachment/message
relationship and non-deleted Message before asking storage for private access.
History access remains allowed after close/block. ObjectKey stays internal.
Result must be absolute HTTPS without user-info, expire after now and no later than
configured requested lifetime. Invalid access result/unavailable store returns 503.
No permanent public link; ownership/integrity/link signature remain trusted provider
responsibilities, which are not claimed verified in production.

## 23. Receipt Delivered semantics

Only opposite participant Company's authenticated Account can ACK the Message.
Create receipt if absent, set DeliveredAt once; repeat preserves timestamp.
Sender Company cannot ACK own Message, even through another account.
WebSocket push attempt alone never creates DeliveredAt.

## 24. Receipt Read semantics

Creates delivery/read together when absent; preserves DeliveredAt if already present.
ReadAt set only once; read time is max(now,DeliveredAt), so clock regression cannot
produce ReadAt earlier than delivery. Sequential retries are no-ops.
Composite key is final duplicate guard; PostgreSQL receipt/serialization conflicts
map safely to 409, with no unverified concurrent guarantee or automatic retry.

## 25. Unread count

GetUnreadMessageCountQuery counts in SQL across own Company Conversations:
opposite-Company, non-deleted Messages without current Account's non-null ReadAt.
Delivery alone does not reduce unread. Reading for Account A does not reduce B's count.
No UnreadCounter table. History shows only own receipt state, no unrelated account
receipt IDs or sender-wide arbitrary receipt summary.

## 26. Participant-only privacy

Trusted BUSINESS_OWNER + matching current Company required. Own Conversation filter
checks CompanyA/B; same Tenant membership alone never grants chat content.
Unrelated detail/history/attachment reads are hidden/404; wrong route actor context
is forbidden. Connection close retains participant historical read/ACK access.
GetMessages uses database count/order/Skip/Take, defaults size20/max100, SentAt DESC/
MessageId stable ordering; attachment/own-receipt enrichment only for bounded page.

## 27. Association/SuperAdmin access behavior

HTTP read/send and Hub subscribe reject Association Admin, Staff and SUPER_ADMIN
role-only access. No admin shortcut, generic support read route or tenant broadcast.
Realtime group is one Conversation, never all Companies of a Tenant.

## 28. Reporting/support exception status

PRIVATE_MESSAGE_REPORTING_ACCESS_MECHANISM_DEFERRED.
No MessageReport/ModerationCase/SupportAccess table or blanket access invented.
FR-156 reporting/support exception flow is not claimed complete.

## 29. Message retention status

MESSAGE_RETENTION_POLICY_DECISION_REQUIRED. No authoritative duration/TTL found.
No purge/background deletion. Historical Message rows survive close/block.
Future DeletedAt hides Content and all attachment metadata/access conservatively;
non-deleted history remains readable to participants.

## 30. Edit/delete status

MESSAGE_EDIT_DELETE_POLICY_DECISION_REQUIRED.
No edit/delete endpoints, hard deletion or edit-history table.
EditedAt/DeletedAt are mapped nullable and null for new send.
ARCHIVED remains canonical without fabricated per-user workflow:
CONVERSATION_ARCHIVE_POLICY_DECISION_REQUIRED.

## 31. Realtime implementation

ASP.NET Core SignalR, /hubs/b2b-messages. Infrastructure owns B2BMessagesHub,
SignalRMessagePublisher and sanitized failure diagnostics.
Application depends only on IRealtimeMessagePublisher/IRealtimeDeliveryDiagnostics;
no HubContext/SignalR package/reference in Application/Domain.
Infrastructure uses Microsoft.AspNetCore.App framework reference; no new NuGet package.
Subscribe/Unsubscribe are transport controls, not message persistence endpoints.
Hub subscription frame guard is 4 KiB implementation limit; message send uses HTTP.

## 32. Realtime subscription authorization

Same JwtBearer issuer/audience/signature/lifetime and verified claim mappings as HTTP.
PrincipalCurrentActor maps the actual Hub authenticated principal through the same
ActorContract, avoiding reliance on transient HTTP context during Hub invocation.
Subscribe checks current account/role/company, participant Conversation, canonical pair
and live CONNECTED/ACTIVE state before group join.
Browser access_token recognized only on Hub path; close-on-authentication-expiration
enabled. Default production Jwt disabled/ActorContract unverified remains fail closed.
ASP.NET logging stays at configured Warning; do not enable token/payload request logs.

## 33. Realtime functional test result

REALTIME_MESSAGE_FUNCTIONAL = VERIFIED.
Actual test-host SignalR WebSocket JSON handshake and Subscribe:
authenticated recipient joined, persisted message pushed as MessageSent DTO;
unrelated Company and all tested admin roles rejected; safe payload has no key.
Test publisher asserts transaction absent and Message committed before transport.
Forced push failure leaves second successful Message accessible from history.
No receipt created by transport send. This is synthetic-auth functional proof only.

## 34. Realtime p95 status

REALTIME_MESSAGE_P95 = NOT_VERIFIED.
No load test, benchmark, p95<300ms or ordinary API performance acceptance claimed.
Transport is process-local; reconnect replay/backplane/durable retry/exactly-once
reliability is deferred under REALTIME_RELIABLE_DELIVERY_DECISION_REQUIRED.
Client recovers using paged history and deduplicates MessageId; reconnect itself never
persists a new Message. No automatic resend command or fake reliable dispatcher.

## 35. Outbox privacy behavior

One locally owned BizConnect.B2BNetworking.B2BMessageSent.v1, PayloadVersion1,
MessageSentV1: MessageId, ConversationId, SenderCompanyId, RecipientCompanyId, SentAt.
PENDING, atomic with send. No Content/ObjectKey/signed URL/credential/private dossier.
No analytics/audit/AI/Notification content export or database call.
Realtime authorized DTO may carry Content; generic integration Outbox may not.
Push failure logs only MessageId/ConversationId, never exception payload or private text.
Outbox dispatch remains deferred.

## 36. Unit tests added/result

Eight Facts: connected participant open; live send gating; public type/content/file
rules; same-conversation reply; idempotent monotonic receipts; unread semantics;
no admin/Company spoofing; deferred storage/metadata/config guards.
41 unit PASS, zero skipped.

## 37. Integration tests added/result

Ten Facts: explicit one-conversation open; non-connected/reject/admin-free acceptance;
trusted TEXT and Outbox rollback/privacy; FILE verifier/ownership/metadata failure,
Connection close during verification/
download bounds; participant pagination/privacy/future deletion; same-chat reply;
per-account delivery/read retries; account-specific unread/privacy; close/block atomic
rollback and stale-ACTIVE send guard; schema plus functional SignalR/subscribe
authorization/post-commit push failure.
51 integration PASS, zero skipped. Test-only storage/SQL fault controls are registered
only by FoundationFactory, never production.

## 38. Final test totals

92/92 PASS: 41 unit + 51 integration. Added18; all baseline74 retained/pass.
No test removed/skipped. Earlier schema tests select their own phase subset;
all previous lifecycle/visibility/canonical pair/multi-context/Version cases still run.
SQLite timestamp conversion remains fixture-only; Npgsql model/migration uses real
provider metadata without connecting to a real database.
Windows test host used the approved unrestricted command for Event Log access.

## 39. Build

dotnet restore PASS, up to date.
dotnet build --no-restore PASS: 0 warnings / 0 errors.

## 40. Format

dotnet format applied; --verify-no-changes --no-restore PASS (exit0).
Previous migration/designer hashes remain identical.

## 41. EF drift

dotnet ef migrations has-pending-model-changes --no-build PASS.
“No changes have been made to the model since the last migration.”
Schema test also verifies no drift and generates Npgsql migration SQL.

## 42. PostgreSQL status

POSTGRESQL_REAL_APPLY = NOT_VERIFIED.
POSTGRESQL_CONVERSATION_UNIQUENESS = NOT_VERIFIED.
POSTGRESQL_MESSAGE_RECEIPT_CONCURRENCY = NOT_VERIFIED.
POSTGRESQL_MESSAGE_ORDERING = NOT_VERIFIED.
All retained projection/opportunity/invitation/connection PostgreSQL statuses remain
NOT_VERIFIED. SQLite or SQL-generation results do not prove live PostgreSQL races/order.

## 43. Production auth/storage status

Jwt disabled by default; claim contracts unverified; Hub does not weaken either.
Association catalog, projection transport, member-referral/Event/contact interfaces
and Outbox/Notification transport remain deferred.
Private FILE verification/access default controlled503, with no fake production store.
TEXT/HTTP/SignalR use trusted participant boundary once authoritative JWT/Company
projections are configured. Functional synthetic test is not production integration proof.

## 44. Deferred decisions

All Phase-1–4 decisions retained:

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

Phase-5 additions:

- CONVERSATION_ARCHIVE_POLICY_DECISION_REQUIRED
- MESSAGE_ATTACHMENT_STORAGE = DEFERRED
- MESSAGE_ATTACHMENT_LIMIT_POLICY_DECISION_REQUIRED
- MESSAGE_EDIT_DELETE_POLICY_DECISION_REQUIRED
- PRIVATE_MESSAGE_REPORTING_ACCESS_MECHANISM_DEFERRED
- MESSAGE_RETENTION_POLICY_DECISION_REQUIRED
- REALTIME_MESSAGE_P95 = NOT_VERIFIED
- REALTIME_RELIABLE_DELIVERY_DECISION_REQUIRED

FR-128, saved-company and earlier consent/contact/anti-spam gaps are not completed
by introducing private chat. No decision is bypassed with extra table/column.

## 45. Files changed manifest

Paths relative to services/b2b-networking-service/:

| Path | Change |
| --- | --- |
| README.md | Current schema/chat/realtime/security/verification |
| PHASE5-REPORT.md | This report |
| src/BizConnect.B2BNetworking.Domain/Messaging.cs | Four entities and message/receipt policies |
| src/BizConnect.B2BNetworking.Application/Messaging/Abstractions.cs | DTOs/storage/realtime/repository/UoW boundaries, configurable guards |
| src/BizConnect.B2BNetworking.Application/Messaging/Commands.cs | Four commands and transactional send/open/ACK |
| src/BizConnect.B2BNetworking.Application/Messaging/Handlers.cs | Four command handlers |
| src/BizConnect.B2BNetworking.Application/Messaging/Queries.cs | Five query handlers |
| src/BizConnect.B2BNetworking.Application/DependencyInjection.cs | Messaging helpers/default store |
| src/BizConnect.B2BNetworking.Application/Networking/Commands.cs | Atomic Conversation close on Connection close/block |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MessagingModel.cs | Four-table canonical mapping |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MessagingRepository.cs | Scoped history/unread/receipt/attachment persistence |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/MessagingUnitOfWork.cs | Serializable messaging commit/rollback/safe conflicts |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/B2BNetworkingDbContext.cs | Four DbSets/mapping |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007085428_AddB2BMessaging.cs | New migration |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/20261007085428_AddB2BMessaging.Designer.cs | New migration metadata |
| src/BizConnect.B2BNetworking.Infrastructure/Persistence/Migrations/B2BNetworkingDbContextModelSnapshot.cs | Expanded snapshot |
| src/BizConnect.B2BNetworking.Infrastructure/Realtime/B2BMessagesHub.cs | Authorized Hub, publisher, sanitized diagnostics |
| src/BizConnect.B2BNetworking.Infrastructure/DependencyInjection.cs | Persistence/SignalR/config registrations |
| src/BizConnect.B2BNetworking.Infrastructure/BizConnect.B2BNetworking.Infrastructure.csproj | ASP.NET shared framework reference |
| src/BizConnect.B2BNetworking.API/Controllers/MessagingController.cs | ISender chat/message/ACK/download APIs |
| src/BizConnect.B2BNetworking.API/MessagingOpenApi.cs | Canonical types and configured bounds |
| src/BizConnect.B2BNetworking.API/Security/AuthenticationSetup.cs | Shared principal actor mapping and scoped Hub token handling |
| src/BizConnect.B2BNetworking.API/Program.cs | Hub route/expiry, OpenAPI/current phase title |
| src/BizConnect.B2BNetworking.API/appsettings.json | Explicit implementation guard defaults |
| tests/BizConnect.B2BNetworking.UnitTests/MessagingTests.cs | Eight new Facts |
| tests/BizConnect.B2BNetworking.IntegrationTests/MessagingTests.cs | Ten new Facts, actual SignalR WebSocket |
| tests/BizConnect.B2BNetworking.IntegrationTests/MessagingFixtures.cs | Test-only verified store/publisher controls/schema subset |
| tests/BizConnect.B2BNetworking.IntegrationTests/FoundationFactory.cs | Explicit fixture flags/accounts/metadata failure/timestamp converters |
| tests/BizConnect.B2BNetworking.IntegrationTests/BusinessNeedTests.cs | Historical Phase-2 schema subset |
| tests/BizConnect.B2BNetworking.IntegrationTests/OpportunityTests.cs | Historical Phase-3 schema/migration subset |
| tests/BizConnect.B2BNetworking.IntegrationTests/NetworkingTests.cs | Historical Phase-4 schema/migration subset |

## Trả lời trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Có đúng 20 business tables không? | CÓ. |
| Có đúng 12 internal FKs không? | CÓ. |
| Có external/cross-database FK không? | KHÔNG. |
| Một Connection có thể có 2 Conversation không? | KHÔNG. |
| PENDING Connection có mở Conversation được không? | KHÔNG. |
| Chỉ participant Companies được đọc chat không? | CÓ. |
| Association Admin có mặc định đọc private chat không? | KHÔNG. |
| SUPER_ADMIN có mặc định đọc private chat không? | KHÔNG. |
| SenderAccountId có lấy từ body không? | KHÔNG. |
| SenderCompanyId có lấy từ body không? | KHÔNG. |
| Client có gửi SYSTEM message được không? | KHÔNG. |
| Reply có được trỏ sang Conversation khác không? | KHÔNG. |
| FILE message có được persist với arbitrary ObjectKey chưa verify không? | KHÔNG. |
| PostgreSQL có lưu binary attachment không? | KHÔNG. |
| Public DTO có expose raw ObjectKey không? | KHÔNG. |
| MessageReceipt có composite PK không? | CÓ. |
| Sender có tự đánh dấu receipt cho message của mình không? | KHÔNG. |
| MarkRead có đảm bảo DeliveredAt không null không? | CÓ. |
| Retry delivery/read có tạo duplicate receipt không? | KHÔNG. |
| Có UnreadCounter table không? | KHÔNG. |
| Connection CLOSED/BLOCKED có gửi message mới được không? | KHÔNG. |
| Historical message có bị hard-delete khi Connection close không? | KHÔNG. |
| Private message content có đi vào analytics/audit Outbox không? | KHÔNG. |
| Realtime group có cho arbitrary Company join không? | KHÔNG. |
| Realtime push failure có rollback Message đã commit không? | KHÔNG. |
| Có claim realtime p95<300ms từ functional test không? | KHÔNG. |
| Có tạo Meeting/Outcome/BusinessCard chưa? | KHÔNG. |
| Existing 74 tests có tiếp tục PASS không? | CÓ. |

Dừng tại Phase 5; không bắt đầu Phase 6.
