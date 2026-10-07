# Phase 7 — AI Event Planning, Community side

Completed: 2026-10-07. Scope: only `services/community-event-service/`.
Community-side implementation and full regression PASS. **Production AI E2E is NOT VERIFIED;
AI_EVENT_PLANNING_TRANSPORT = DEFERRED.** Stop at Phase 7; no real PostgreSQL verification performed.

## Requested implementation report

| # | Item | Result |
| --- | --- | --- |
| 1 | Files changed | 18 files, listed below; phase-only SHA256 delta, excluding earlier uncommitted phases |
| 2 | Commands / handlers | RequestEventPlanProposalCommand + Handler; ConfirmEventPlanProposalCommand + Handler; 65 total request/handler pairs |
| 3 | Endpoints | POST /api/tenants/{tenantId}/event-planning/proposals; POST /api/tenants/{tenantId}/event-planning/confirm |
| 4 | AI abstraction | Existing IAiEventPlanningClient evolved to ProposeAsync(EventPlanningContext, CancellationToken); single product proposal DTO |
| 5 | Production transport | DEFERRED; registered UnavailableAiEventPlanningClient returns sanitized 503; no production fake |
| 6 | Planning input | Goal, optional Format, paired preferred start/end, positive optional ExpectedAttendees, bounded Constraints |
| 7 | Proposal output | Title, Description, Topics, structured Agenda, TargetAudience, Checklist, Risks; no provider metadata |
| 8 | Structured context | Route TenantId + normalized allowlisted input; trimmed strings and UTC dates; no identity/token/private data enrichment |
| 9 | Optional context | Company/Membership and B2B smart context omitted/deferred, not a basic MVP blocker |
| 10 | Authorization | Authenticated matching tenant; Admin baseline or CUSTOM TENANT explicit AI_PLAN; Confirm also EVENT_MANAGE; UNIT staff denied |
| 11 | Generate | Authorize -> validate/normalize -> AI boundary once -> validate untrusted response -> product DTO; no repository dependency/write |
| 12 | Confirm | Authorize AI_PLAN -> shared EventDraftCreator -> authorize EVENT_MANAGE -> Event.Create -> repository atomic Create -> existing EventDto |
| 13 | Human edit | Explicit confirmation with independently reviewed canonical EventConfiguration; no byte equality, AI-origin flag or persisted proposal ID required |
| 14 | AI validation | Required shape, bounded counts/text, paired ordered agenda dates; malformed/oversized result rejects as 503 without truncation |
| 15 | DRAFT rule reuse | Normal CreateEventCommandHandler and Confirm share EventDraftCreator; unchanged Domain Event.Create and EventScheduleItem rules |
| 16 | Agenda mapping | Human supplies canonical Event.Schedule entries; existing factory validates schedule time bounds; schedule and Event persist atomically |
| 17 | Advisory fields | Topics/checklist/risks/audience have no persistence; not silently copied to Description; caller retains proposal |
| 18 | TARGETED | Existing TARGETED DRAFT allowed; publish/open remain 409, no EventAudience or AI eligibility authority |
| 19 | Payment isolation | Only human-selected PaymentRequired bool persisted; no registration, seats, fee amount, Billing, invoice, payment, refund, Outbox or notification |
| 20 | AI error mapping | Unavailable, timeout, non-caller dependency cancellation and invalid output -> sanitized 503; caller cancellation propagates; no invented budget/429 contract |
| 21 | Transaction boundary | Generate has no DB write transaction; Confirm never calls AI and uses existing aggregate SaveChanges transaction |
| 22 | CQRS | Controller injects only ISender; handlers in Application; no nested Send, handler calls, production pipeline or retries |
| 23 | Unit tests added | 8 behavioral tests |
| 24 | Integration tests added | 8 HTTP/persistence/architecture tests |
| 25 | Final unit result | 120/120 PASS; baseline 112 retained |
| 26 | Final integration result | 117/117 PASS; baseline 109 retained |
| 27 | Restore / build / format | PASS; build 0 warnings / 0 errors; format verify no changes PASS |
| 28 | EF drift | No changes since last migration |
| 29 | Migration created | NO |
| 30 | Tables/FKs changed | NO: 24 tables, 23 internal FKs |
| 31 | Public API additions | Two POST operations and four product schemas; existing EventConfiguration/EventDto reused |
| 32 | Breaking existing API changes | NO; entire legacy Swagger fingerprint unchanged after removing only explicitly named Phase 7 additions |
| 33 | Decisions | All earlier decisions retained; five Phase 7 decisions and deferred transport statuses documented below |
| 34 | Remaining production blockers | Authoritative AI Event Planning API/response/error/authentication contract and real transport required; no production AI E2E claim |

## Bounds and contracts

Planning: Goal 1–2,000 nonblank characters; Format optional nonblank max 100;
Constraints optional, max 20 nonblank entries x 500 characters; ExpectedAttendees > 0
when supplied. PreferredStartsAt and PreferredEndsAt are either both absent or both
present with start < end. Bounds apply before trimming to reject oversized input.

Proposal: Title required max 250, Description required max 10,000; Topics max 20 x 500;
TargetAudience max 20 x 500; Checklist max 50 x 500; Risks max 20 x 1,000.
All collections are required and may be empty; individual string entries must be nonblank.
Agenda max 50 items, required title max 250, optional nonblank description max 2,000,
optional paired ordered start/end. No output truncation.

Confirm body is `{ "event": { ...EventConfiguration... } }`. Canonical fields include
title/description, visibility, location, capacity, registration/event dates,
PaymentRequired and Schedule. It does not accept trusted identity or lifecycle status.
The human can change or omit suggestions. Unknown advisory body fields are ignored,
never persisted. ExpectedAttendees is not automatically Capacity; TargetAudience is
not automatically TARGETED. No second Event representation or proposal persistence exists.

Confirm is intentionally as non-idempotent as normal Create Event: two explicit successful
confirm requests can create two drafts. No internal duplicate invocation, automatic
retry, idempotency key or schema was added. Clients must handle uncertain outcomes
without blindly retrying. Generate may be explicitly requested again but is never retried internally.

Application contains no HTTP/provider SDK/generated transport dependency. There is no
network adapter, guessed URL, model, prompt engine, credential, transport timeout setting
or S2S authentication bypass. An actual future adapter must agree these with the AI
contract, propagate cancellation, bound timeout and sanitize remote errors. The current
unavailable adapter makes no network call. No speculative rate/budget status is emitted.

## Contract inspection and decisions

Read-only inspection:
- `services/ai-service/README.md`: “Status: Not initialized yet”; Python/FastAPI skeleton.
- `services/ai-service/app/` and `tests/`: no Event Planning implementation.
- `contracts/api/README.md` and `contracts/events/README.md`: reserved placeholders,
  no transport schema, authentication or budget/rate-limit contract.

No files outside CommunityEvent were modified; no contracts were added to invent ownership.

- `AI_EVENT_PLANNING_TRANSPORT = DEFERRED`
- `AI_SERVICE_EVENT_PLANNING_CONTRACT_REQUIRED`
- `EVENT_PLAN_PROPOSAL_PERSISTENCE_DEFERRED`
- `EVENT_PLAN_ADVISORY_FIELDS_NOT_PERSISTED`
- `SMART_EVENT_PLANNING_CONTEXT = DEFERRED`
- `SMART_EVENT_PLANNING_CONTEXT_DEFERRED`
- `AI_PLAN_ENTITLEMENT_INTEGRATION_DEFERRED`

Permission-based MVP policy applies without guessed subscription plans or Billing-derived
entitlement. Smart context is optional. Proposal history/advisory persistence needs separate
product/schema approval. TARGETED and all previous Event/Billing/security decisions remain open.
Planning records and Commands redact ToString; no body serialization/destructuring logging was added.

## Verification evidence

Commands executed from repository root:

```powershell
dotnet restore services/community-event-service/BizConnect.CommunityEvent.sln --verbosity quiet
dotnet build services/community-event-service/BizConnect.CommunityEvent.sln --no-restore --verbosity quiet
dotnet test services/community-event-service/BizConnect.CommunityEvent.sln --no-restore --logger 'trx;LogFilePrefix=phase7' --verbosity quiet
dotnet format services/community-event-service/BizConnect.CommunityEvent.sln --verify-no-changes --no-restore --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure --startup-project services/community-event-service/src/BizConnect.CommunityEvent.API --no-build
```

Restore initially hit sandbox denial reading user NuGet.Config; rerun with approved
escalation succeeded. No package/project changes. EF emitted the existing missing-JWT
host configuration diagnostic, then used the design-time factory and exited 0:
“No changes have been made to the model since the last migration.” No DB apply/concurrency run.

Build succeeded, 0 warnings/errors. Format verification exit 0.
Full regression: **237/237 PASS**, zero failed/skipped:
- Unit TRX: `tests/BizConnect.CommunityEvent.UnitTests/TestResults/phase7_net8.0_20261007015801.trx`.
- Integration TRX: `tests/BizConnect.CommunityEvent.IntegrationTests/TestResults/phase7_net8.0_20261007015831.trx`.
- Compared TRX test names against Phase 6.5C: **112/112 + 109/109 existing cases retained**;
  no missing names, all pass. Exactly 8 + 8 additional cases.

The current source baseline contained a malformed C# character literal in
CqrsCleanupAuditTests' path normalization (`' / '` and backslash escaping).
The initial build exposed it; repaired using `Replace((char)92, '/')`. No test removed.
Architecture counts updated from 63 to 65 requests/handlers and 8 to 9 total controllers
(including System). The deferred-AI audit now requires exactly the unavailable implementation.
The legacy OpenAPI hash remains
`8DC883C46025AA5EBFF921EA3CC48D0A72A05FF88ABFF01E9B78FDCA44366011`;
the test strips only the two new operations and four new schemas with original formatting
before comparison, rather than replacing the historical expected hash.

Phase-start SHA256 comparison: **60 Domain/Infrastructure/project files unchanged**,
including every model mapping, DbContext, migration and snapshot. Schema integration
asserts 24 entity tables and 23 internal relationships, no planning entity/cross-database
relationship. New flow SQL recorded no foreign database references. No EF drift.

New unit coverage: authorization before AI; representative input rejection; allowlisted
normalized context and redaction; malformed/oversized proposal; unavailable/timeout/
cancellation with no retry; shared canonical draft rules; advisory non-persistence; both
Confirm permissions and TARGETED lifecycle.

New integration coverage: actual ISender dispatch and no-transaction/no-write Generate;
401/403 and explicit TENANT permission; production default 503 and sanitized dependency
failure; bounded product response round-trip; human-edited Confirm with trusted creator
and canonical GET Location; invalid input and injected post-schedule-insert rollback;
Confirm authorization/TARGETED/no-registration/no-Outbox; schema and OpenAPI audit.

`POSTGRESQL_REAL_APPLY = NOT_VERIFIED`
`POSTGRESQL_CHECKIN_CONCURRENCY = NOT_VERIFIED`
`POSTGRESQL_OFFLINE_IDEMPOTENCY = NOT_VERIFIED`
`QR_PERFORMANCE_ACCEPTANCE = NOT_VERIFIED`

SQLite aggregate rollback is tested; it is not evidence of real PostgreSQL concurrency.

## Files changed (Phase 7 only)

Modified:
- `README.md`
- `src/BizConnect.CommunityEvent.Application/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/CreateEvent/CreateEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/External/ExternalBoundaries.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/CqrsCleanupAuditTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/CqrsContractTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/RemainingCqrsDispatchTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/CqrsCleanupTests.cs`

Added:
- `PHASE7-REPORT.md`
- `src/BizConnect.CommunityEvent.API/Controllers/EventPlanningController.cs`
- `src/BizConnect.CommunityEvent.Application/EventPlanning/EventPlanningContracts.cs`
- `src/BizConnect.CommunityEvent.Application/EventPlanning/EventPlanningValidation.cs`
- `src/BizConnect.CommunityEvent.Application/EventPlanning/Commands/RequestEventPlanProposal/RequestEventPlanProposalCommand.cs`
- `src/BizConnect.CommunityEvent.Application/EventPlanning/Commands/ConfirmEventPlanProposal/ConfirmEventPlanProposalCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/EventDraftCreator.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/EventPlanningTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/EventPlanningIntegrationTests.cs`

## Trả lời trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| AI ghi trực tiếp community_event_db? | KHÔNG |
| Generate proposal tạo Event? | KHÔNG |
| Bắt buộc human confirmation trước Event creation trong workflow này? | CÓ |
| Confirm validate lại toàn bộ existing Event rules? | CÓ |
| Confirm tạo status gì? | DRAFT |
| AI tự publish/open? | KHÔNG |
| AI tạo registration? | KHÔNG |
| AI tạo invoice/payment/refund? | KHÔNG |
| Event Fee amount thuộc AI proposal authority? | KHÔNG |
| Proposal persist database? | KHÔNG |
| Thêm table/migration? | KHÔNG |
| Vẫn 24 tables / 23 FKs? | CÓ |
| AI target audience tự tạo TARGETED eligibility? | KHÔNG |
| Company/B2B smart context bắt buộc MVP? | KHÔNG |
| Query database service khác? | KHÔNG |
| Nested MediatR Send gọi CreateEventCommand? | KHÔNG |
| Existing 221 tests tiếp tục PASS? | CÓ |
