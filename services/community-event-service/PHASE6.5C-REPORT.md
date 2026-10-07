# Community & Event — Phase 6.5C audit

Ngày hoàn tất: **2026-10-07**, Asia/Bangkok (ngày phía client).
Chỉ cleanup/audit trong `services/community-event-service/`; dừng tại Phase 6.5C.
Không triển khai AI Event Planning.

Baseline **110 unit + 106 integration = 216 PASS**.
Final **112 unit + 109 integration = 221 PASS**, 0 failed/skipped.
Đối chiếu TRX theo tên test xác nhận đủ **216 cases cũ tồn tại và PASS**.
Thêm **5 tests**; không xóa hoặc sửa business regression tests.

## Kết quả theo yêu cầu

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Controllers audited | 8 controllers: 7 business và System metadata; health/readiness map trong Program. |
| 2 | Direct dependencies | Cả 7 business controllers chỉ ISender; không service/repository/DbContext. |
| 3 | Old orchestration removed | ContentService, SurveyService, VotingService, EventService, CheckInService và EventFeeHandler đã xóa ở A/B; không còn path cũ để xóa thêm. |
| 4 | Reusable services retained | Access/authorization, visibility/eligibility, calculators, token utilities, AttendanceRecorder, EventFeeInboxProcessor, boundary/repository abstractions; có responsibility/caller rõ. |
| 5 | Classification | **38 Commands / 25 Queries**, 63 handlers. Không phát hiện phân loại sai hoặc query mutate state. |
| 6 | Duplicates | Không có duplicate semantics cần merge; management/consumer/available/published-results khác quyền và visibility. |
| 7 | MediatR DI | Một AddMediatR, scan đúng Application assembly; runtime resolve đúng một handler cho mỗi request. Không manual registration song song. |
| 8 | Pipeline | Không production behaviors; không global transaction/retry/logging behavior. Test probes chỉ trong tests. |
| 9 | Sensitive logging | Không serialize payload để log; API error logger chỉ status/trace. Đã sửa diagnostic ToString của QR request/command/receipt để che plaintext. |
| 10 | Voting privacy | Ballot không identity/eligibility/participation IDs; participation không selected option; results chỉ aggregation. |
| 11 | Anonymous Survey | Persist AccountId/CompanyId=null khi anonymous; results không identity/raw text; không hidden identity token/hash hoặc exactly-one claim. |
| 12 | QR security | Persist hash-only; plaintext receipt/no-store giữ nguyên. ToString redacted, JSON/record semantics không đổi. |
| 13 | Billing boundary | Invoice-created không confirm; trusted verified payment matching invoice mới confirm. Không public mark-paid/provider secrets/payment entity copy. |
| 14 | External DB boundary | Chỉ CommunityEventDbContext/DefaultConnection; không project/DB reference service khác hoặc cross-database FK. |
| 15 | Nested MediatR | Không ISender/IMediator/Send trong Application handlers; không handler-to-handler dependency/call. |
| 16 | Transactions | Critical atomic flows giữ nguyên; không thay repository/UoW implementation. |
| 17 | External calls | Membership/eligibility/fee checks trước root-lock transaction; callbacks không network call. |
| 18 | Cancellation | CT truyền từ controller/handler xuống boundaries/repositories/EF/transactions; không CancellationToken.None trong normal production path. |
| 19 | Pagination | List queries filter/count/order/Skip/Take/projection trong DB trước materialization. PageRequest vẫn 1–100 và overflow guard. |
| 20 | Dead code removed | ICompanyMembershipContextService, MembershipContext, IBillingIntegration: không caller/implementation/DI; đã được feature boundaries và Billing Outbox/Commands thay thế. |
| 21 | Tests added | **2 unit + 3 integration = 5**; không thêm architecture-testing package. |
| 22 | UnitTests | **112/112 PASS** = 110 baseline + 2. |
| 23 | IntegrationTests | **109/109 PASS** = 106 baseline + 3. |
| 24 | Build | Restore/build PASS; **0 warnings / 0 errors**. |
| 25 | Format | dotnet format --verify-no-changes PASS; git diff --check PASS. |
| 26 | EF drift | PASS: No changes have been made to the model since the last migration. |
| 27 | Migration created? | **NO**. |
| 28 | Public API changed? | **NO**; OpenAPI fingerprint và JSON/endpoint regressions PASS. |
| 29 | Business behavior changed? | **NO**; chỉ bỏ dead abstractions và sửa diagnostic representation của QR secrets. |
| 30 | Limitations | Production external transports/authenticated Billing ingress vẫn deferred. Redacted ToString không bảo vệ arbitrary JSON/destructuring logging; policy vẫn cấm payload logs. AI extension giữ unregistered. |
| 31 | PostgreSQL | **NOT_VERIFIED** cho live apply/concurrency; không claim SQLite là PostgreSQL PASS. |
| 32 | Files changed | **7 files**, manifest cuối báo cáo; baseline SHA256 đầu Phase 6.5C. |

## Controllers, dependencies và classification

| Controller/endpoint | Phân loại | Kết luận |
| --- | --- | --- |
| ArticlesController | Business | ISender only |
| ContentCategoriesController | Business | ISender only |
| ContentFeedController | Business | ISender only |
| SurveysController | Business | ISender only |
| VotingSessionsController | Business | ISender only |
| EventsController | Business, gồm registration | ISender only |
| CheckInController | Business, gồm token/attendance/offline | ISender only |
| SystemController /api/system/info | Infrastructure metadata | Không dependency, không cần MediatR |
| /health, /health/ready | Infrastructure | MapHealthChecks; không tạo HealthQuery |
| Swagger | Infrastructure | Giữ setup hiện có |

Không có nhóm C: controller gọi old business orchestration service.
Test mới tự discover controllers, kiểm tra csproj graph và compiled assembly dependencies:
Domain không reference project khác; Application chỉ Domain; Infrastructure chỉ Application
và Domain; API compose Application/Infrastructure. Application không ASP.NET/EF/Npgsql/
protobuf/generated transport/API/Infrastructure dependency. Không đổi project files/packages.

| Feature | Commands | Queries |
| --- | ---: | ---: |
| Content | 7 | 6 |
| Survey | 6 | 5 |
| Voting | 7 | 6 |
| Event + registration + Billing | 13 | 5 |
| Check-in + attendance | 5 | 3 |
| Total | **38** | **25** |

Queries không SaveChanges, Outbox append, status/timestamp mutation. Survey/Voting results
dùng root read lock không SaveChanges. Một số single-aggregate repository reads vẫn tracking
cho persistence dùng chung; query handlers không sửa/commit objects. Không rewrite repository
chỉ vì tracking. Không merge management/feed, internal/published results, available/management
lists hoặc attendance/registration lists: chúng khác security/filter/response semantics.

Runtime DI test resolve đủ 63 request/handler pairs, đúng một instance registration mỗi
contract, không production pipeline. Reference scan thấy handler names chỉ tại declaration
không phải dead code: assembly scanning và runtime dispatch dùng chúng.

## Dead code và reusable components

Xóa ba declarations trong ExternalBoundaries.cs:

- ICompanyMembershipContextService: không caller/implementation/DI. Responsibilities hiện
  do IContentMembershipBoundary, IVotingEligibilityProvider/IVotingMembershipResolver và
  IEventParticipantBoundary đảm nhận.
- MembershipContext: chỉ interface vừa xóa dùng; các feature đã có context contracts riêng.
- IBillingIntegration: synchronous invoice proposal không được dùng; hiện dùng fee boundary,
  EventFeeMessages Outbox và Billing Commands/Inbox.

Giữ CommunityAccessAuthorizer/ICurrentActor, ContentPreparation/ContentReadPolicy,
SurveyAccess/SurveyAudienceValidation, VotingAccess/VotingResultCalculator, EventAccess,
CheckInAccess/CheckInPolicy/CheckInSecrets, AttendanceRecorder, EventFeeMessages và
EventFeeInboxProcessor. Chúng cung cấp shared auth/context/validation/calculation/token/
transaction support, không phải endpoint orchestration path thứ hai.

Giữ unavailable production boundary adapters fail closed, repository/UoW/Inbox/Outbox
contracts và IVersionedEntity vì DbContext dùng concurrency convention.
Giữ IAiEventPlanningClient/EventPlanProposal như deferred extension point có purpose rõ,
không registration/implementation và không khả năng mutate/publish Event. Không triển khai AI.
Không phát hiện dead mappings/validators/DI khác cần xóa. Không sửa historical reports;
README được cập nhật để không tiếp tục hướng dẫn dùng interfaces đã lỗi thời.

## Logging, privacy và error mapping

Production explicit logger là ApiExceptionHandler với Status/TraceId, không exception object,
message, JWT hoặc request body. Program suppress raw ExceptionHandlerMiddleware logging;
JWT IncludeErrorDetails=false. Không EnableSensitiveDataLogging, HTTP payload logging
middleware hoặc MediatR logging behavior.

**Finding đã sửa:** compiler-generated ToString của QrRequest/TokenReceipt chứa Token;
QrCheckInCommand có thể render request lồng nhau. Cả ba nay trả chuỗi redacted. Record
equality/copy, properties và JSON serialization giữ nguyên. Đây là phòng vệ diagnostic
strings, không cho phép serialize/destructure sensitive payloads trong logging tương lai.

Test HTTP mới bật logging Trace và thu formatted messages/structured fields: invalid QR
trả 400, có sanitized ApiExceptionHandler log (tránh assertion trên collection rỗng),
không QR secret/JWT/raw validation exception trong captured messages hoặc response.
Không thêm production pipeline. CheckInToken vẫn chỉ persist TokenHash; hash không expose
trong receipt/attendance DTOs. Plaintext chỉ có trong request memory và issuance receipt.

Voting cần membership identity tạm trong authorize/cast, nhưng không persisted/logged cùng
selected option. Ballot không AccountId, CompanyId, MembershipId, VoteEligibilityId,
VoteParticipationId. Participation có Eligible/HasVoted và public session options, không
selected option của membership. Results chỉ SQL aggregates, không identity-choice join.

SurveyResponse.Submit vẫn set AccountId/CompanyId=null khi anonymous. Results không raw
identity/text; không identity hash/token hoặc exactly-one anonymous-response claim. Không
pipeline capture actor-to-response relation. Domain/privacy regression tests giữ nguyên.

Billing notice có identity correlation cần thiết cho invoice/registration validation,
nhưng không provider secret/credential/payment transaction copy. Inbox persistence giữ
existing integration contract, không log notice. Không public mark-paid endpoint hoặc client
success flag dùng làm proof. MediatR không tự xác thực nguồn; future Billing adapter vẫn
phải authenticate transport trước dispatch. Invoice-created không confirm; verified matching
invoice mới confirm paid registration, cancelled state không hồi sinh.

Error mapping 400/401/403/404/409/503/500 không đổi. Handlers trả DTO/application exceptions,
không IActionResult/ProblemDetails. API/Foundation.cs và Program.cs giữ nguyên SHA256.
Không external DbContext/connection string/project reference hoặc cross-database FK.

## Transaction, external call và cancellation audit

| Flow | Existing invariant giữ nguyên |
| --- | --- |
| Publish/Archive Article | Aggregate + bounded Outbox event trong một shared UoW SaveChanges |
| Survey submit | Root lock + response/answers/options trong một commit |
| Survey update/open | Detached preflight/membership ngoài lock; locked domain/audience recheck |
| Open Voting | Resolve eligibility ngoài lock; recheck DRAFT/config; snapshot + participation + OPEN cùng commit |
| Cast Vote | Conditional HasVoted update và Ballot insert cùng session transaction |
| Event lifecycle/update | Event lock + Version; schedule aggregate atomic |
| Register paid | Trusted context ngoài lock; capacity + registration + invoice Outbox bên trong; PENDING_PAYMENT giữ chỗ |
| Billing notice | Dedup/context checks + business state + processed Inbox cùng Event transaction |
| QR/manual | Event lock + domain validation + unique(EventId,RegistrationId); savepoint duplicate recovery giữ nguyên |
| Offline sync | Attendance + operation cùng outer transaction; semantic retry, conflicting payload và late rejection giữ nguyên |
| Survey/Voting results | Consistent root read lock, không SaveChanges |

Không thay những implementations đã đúng. Không handler inject ISender/IMediator hoặc
handler khác, không production direct Handle call/nested Send. Eligibility/participant/fee
configuration calls trước transaction; locked callbacks không network call. Billing Inbox
xử lý local state, không gọi network transport trong transaction.

Controller/handler CT truyền đến access, boundaries, repository, EF async, begin/commit/
savepoint operations. Không CancellationToken.None trong normal production code.
Synchronous domain factories/calculators không cần thêm token.

Đã inspect ContentRepository, SurveyRepository, VotingRepository, EventRepository và
CheckInRepository: predicates/tenant visibility trước SQL count/page; projection và
materialization sau Skip/Take. Không ToList rồi paginate in memory. SQL GroupBy/Count/Average
giữ nguyên. Questionnaire/options là bounded aggregate collections, không large listing.

## Verification

Năm tests mới:

1. Unit: QR diagnostic strings/copies redacted và JSON roundtrip không đổi.
2. Unit: Voting privacy surface, obsolete services/boundaries absent, AI extension deferred.
3. Integration: csproj/assembly dependency graph và tự discover toàn bộ controllers.
4. Integration: runtime DI đúng một handler cho mỗi trong 63 requests, không pipeline.
5. Integration: actual QR HTTP request/captured Trace logs không lộ secrets.

Existing A/B architecture tests còn kiểm tra handler-to-handler/nested mediator dependencies.
Toàn bộ 216 baseline test names được đối chiếu với final TRX, không bỏ business coverage.

Lệnh đã PASS từ workspace root:

```powershell
dotnet restore services/community-event-service/BizConnect.CommunityEvent.sln
dotnet build services/community-event-service/BizConnect.CommunityEvent.sln --no-restore
dotnet test services/community-event-service/BizConnect.CommunityEvent.sln --no-build --no-restore --logger "trx;LogFilePrefix=phase65c"
dotnet format services/community-event-service/BizConnect.CommunityEvent.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure --startup-project services/community-event-service/src/BizConnect.CommunityEvent.API --no-build
```

TRX trong TestResults hai projects, prefix phase65c (generated/ignored); timestamp filename
dùng execution-host clock. Ngày đầu báo cáo dùng client context.
EF báo host thiếu JWT rồi fallback design-time factory thành công: exit 0, no drift.
Không hard-code credentials/thay security config để kiểm chứng.

OpenAPI fingerprint vẫn:
`8DC883C46025AA5EBFF921EA3CC48D0A72A05FF88ABFF01E9B78FDCA44366011`.

SHA256 audit xác nhận **75 files** thuộc Domain, Infrastructure, API và project files giữ
nguyên, gồm repositories/mappings/migrations/snapshot/DbContext. Vẫn **24 business tables /
23 internal FKs**, không đổi columns/indexes/constraints. PostgreSQL live apply/concurrency
**NOT_VERIFIED**; SQLite regression và Npgsql model/drift không chứng minh PostgreSQL races.

## Xác nhận trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Tất cả business controllers qua ISender? | CÓ |
| Business controller inject DbContext/repository trực tiếp? | KHÔNG |
| Old orchestration path song song CQRS? | KHÔNG |
| Application phụ thuộc API/Infrastructure? | KHÔNG |
| Handler gọi Handler khác trực tiếp? | KHÔNG |
| Nested Send chia atomic transaction? | KHÔNG |
| Logging pipeline log raw QR token? | KHÔNG |
| Logging lộ anonymous Survey identity? | KHÔNG trong current implementation |
| Voting expose MembershipId -> selected VotingOption? | KHÔNG |
| Query database service khác? | KHÔNG |
| Invoice-created confirm paid registration? | KHÔNG |
| Trusted verified-payment integration mới confirm paid registration? | CÓ |
| Đổi 24 tables / 23 FKs? | KHÔNG |
| Migration mới? | KHÔNG |
| Public API change? | KHÔNG |
| Business-rule change? | KHÔNG |

## Files changed

Paths tương đối từ service root; delta theo SHA256 baseline đầu phase, không gộp thay đổi
chưa commit của phases trước.

Modified:

- `README.md`
- `src/BizConnect.CommunityEvent.Application/External/ExternalBoundaries.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/CheckInContracts.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Commands/QrCheckIn/QrCheckInCommand.cs`

Added:

- `PHASE6.5C-REPORT.md`
- `tests/BizConnect.CommunityEvent.UnitTests/CqrsCleanupTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/CqrsCleanupAuditTests.cs`
