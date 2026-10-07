# Community & Event — Phase 3 Survey report

Ngày xác minh: **2026-10-06**, Asia/Bangkok. Đã hoàn tất phạm vi Phase 3 và dừng tại đây.
Baseline Phase 1/2 đã được inspect và lưu hash trước khi sửa; không rewrite solution
hoặc sửa service khác. Không tìm thấy AGENTS.md trong repository.

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Files changed | Manifest phía dưới được so với baseline đầu Phase 3. Tất cả thuộc services/community-event-service; không sửa contracts/service khác. |
| 2 | Entities mới | Survey, SurveyAudience, SurveyQuestion, SurveyOption, SurveyResponse, SurveyAnswer, SurveyAnswerOption. |
| 3 | Lifecycle | DRAFT -> OPEN -> CLOSED; DRAFT/OPEN -> CANCELLED. Không reopen/hard-delete. Manual lifecycle, không scheduler. OPEN cần audience/question/choice options hợp lệ. |
| 4 | Audience | ALL_MEMBERS có AudienceId=null và không mix narrow targets; MEMBERSHIP_TIER/ORGANIZATION_UNIT/COMPANY cần ID hợp lệ. Narrow targets OR; reject duplicate trong request, không thêm unique SurveyAudience. |
| 5 | Question/Option | SINGLE_CHOICE/MULTIPLE_CHOICE có relational options; TEXT/NUMBER/RATING không có options. Choice cần ít nhất hai option có label khác nhau trước OPEN. |
| 6 | Freeze | Chỉ DRAFT được replace configuration/children; sau OPEN mọi update trả 409. PostgreSQL root-row lock giữ đến commit để tuần tự hóa update/open/close/cancel/submit. Không thêm Version/UpdatedAt. |
| 7 | Participant eligibility | Authenticated account/company đúng tenant; BUSINESS_OWNER hoặc association actor có explicit SURVEY_RESPOND; authoritative active membership + usable company + audience match. Management permission không tự cấp participation. |
| 8 | Anonymous | Verify eligibility trước submit; AccountId và CompanyId được đặt null trước persistence. Không lưu hidden identity/hash/token/metadata hoặc Outbox. Results không expose respondent identity. |
| 9 | Duplicate limitation | Cho phép repeat submissions cho cả anonymous và non-anonymous; không tuyên bố one-response/exactly-once. Không thêm unique SurveyId+AccountId/CompanyId hoặc participation table. |
| 10 | Answer validation | Required/optional, scalar vs choice, numeric(20,4), no invented rating range, đúng Survey/Question/Option, không duplicate answer/selection. Invalid answer 400 generic. |
| 11 | Atomicity | Response + Answer + AnswerOption cùng transaction. Có test lỗi sau SQL selection INSERT và xác minh rollback sạch cả ba bảng. Response immutable sau submit. |
| 12 | Results | SQL aggregates: total responses, answered count, option counts/percentages, NUMBER/RATING count + average. Không load toàn bộ responses vào memory; không trả raw text/identity. |
| 13 | Participation rate | Không tính vì chưa có authoritative eligible denominator. SURVEY_PARTICIPATION_RATE_DEPENDENCY còn mở. Option percentage dùng answered-response count của question, không phải participation rate. |
| 14 | TENANT/UNIT | Admin baseline và CUSTOM TENANT + permission được quản; UNIT-only bị 403 vì không có owner representation. ORGANIZATION_UNIT audience không được dùng làm ownership. |
| 15 | Company/Membership | Reuse IContentMembershipBoundary từ Phase 2. Unavailable production adapter trả 503; test fake chỉ ở test project. Không query database khác. |
| 16 | API | 11 operations: create/list/get/update/open/close/cancel/results/available/participation/submit. Routes trong README và Swagger runtime. |
| 17 | Migration | 20261005200225_AddCommunitySurveys; chỉ thêm bảy Survey tables và keys/checks/indexes/internal FKs. |
| 18 | Table count | **13** business/application tables theo model/migration, không tính __EFMigrationsHistory. Physical PostgreSQL apply chưa verify. |
| 19 | Internal FK count | **8 mới**, tổng **11** (3 Content + 8 Survey). Không external FK. |
| 20 | Phase 3 unit tests added | **8** flow tests. |
| 21 | Phase 3 integration tests added | **10** flow tests. |
| 22 | Total Phase 3 tests added | **18**, đúng khoảng 15–20 yêu cầu. Không tạo hàng chục theory case riêng. |
| 23 | Final UnitTests | **73/73 PASS** = 65 existing + 8 mới; failed 0, skipped 0. |
| 24 | Final IntegrationTests | **64/64 PASS** = 54 existing + 10 mới; failed 0, skipped 0. |
| 25 | Restore/build/format | Restore PASS; build PASS, **0 warnings / 0 errors**; dotnet format --verify-no-changes PASS; git diff --check PASS. |
| 26 | EF drift | PASS: No changes have been made to the model since the last migration. |
| 27 | PostgreSQL verification | **POSTGRESQL_REAL_APPLY = NOT_VERIFIED**. Không có configured local/test connection; không hard-code credential hoặc auto-apply. |
| 28 | Documentation decisions | Giữ hai decision Content; thêm/ghi rõ năm decision Survey bên dưới. EventAudience vẫn deferred. |
| 29 | Deferred to Phase 4/later | Voting/Event và mọi flow liên quan, anonymous participation/token mechanism, one-response enforcement, authoritative rating bounds, denominator integration, UNIT ownership, export/raw-text access. |

## API và behavior

Base route: /api/tenants/{tenantId}/surveys.

- POST/GET collection: create DRAFT, management listing.
- GET/PUT /{surveyId}: detail và thay thế toàn bộ DRAFT configuration.
- POST /{surveyId}/open, /close, /cancel: lifecycle.
- GET /{surveyId}/results: management aggregates.
- GET /available: eligible OPEN surveys, lọc window/audience ở SQL trước pagination.
- GET /{surveyId}/participation: questionnaire cho participant.
- POST /{surveyId}/responses: một response hoàn chỉnh, immutable.

Create/PUT nhận editable survey fields và cấu trúc audience/question/options. Không nhận
trusted SurveyId/TenantId/CreatedByAccountId/CreatedAt/Status. Submit chỉ nhận answers;
AccountId/CompanyId lấy từ validated actor/context, IDs và SubmittedAt do server tạo.
Không expose EF entities. Lifecycle endpoints không cần client Version vì schema không có.

Management dùng COMMUNITY_SURVEY_READ/MANAGE. Participant có policy riêng:
BusinessOwner có baseline respond; CUSTOM/AssociationAdmin cần explicit
COMMUNITY_SURVEY_RESPOND. Mọi participant cần tenant claim đúng route, company/account
hợp lệ và authoritative active membership/company context. SuperAdmin/unknown role không
tự được tham gia. Dependency unavailable trả 503, không fallback sang JWT membership claims.

Questionnaire immutable sau OPEN; response window là [OpensAt, ClosesAt).
OpensAt thiếu được điền khi open, thời điểm tương lai được giữ và chưa cho submit.
Close ghi current UTC hoặc giữ cutoff đã hết hạn sớm hơn. Cancel không xóa history.
DRAFT/CANCELLED bị ẩn khỏi participant; submit CLOSED/ngoài window trả 409.

Không có Outbox event Survey vì chưa có actual consumer contract. Inbox/Outbox Phase 1
không bị dùng làm registry participation hoặc business history.

## Schema và transaction

Bảy table mới:

1. surveys
2. survey_audiences
3. survey_questions
4. survey_options
5. survey_responses
6. survey_answers
7. survey_answer_options

SurveyAnswer unique (response_id, question_id). SurveyAnswerOption composite PK
(answer_id, option_id). NumberValue numeric(20,4). Timestamps UTC/timestamptz.
Không Version/UpdatedAt/OrganizationUnitId owner trên Survey, không MembershipId,
EligibilityId hoặc anonymous token field trên SurveyResponse.

Tám FKs mới: Audience -> Survey; Question -> Survey; Option -> Question; Response -> Survey;
Answer -> Response; Answer -> Question; AnswerOption -> Answer; AnswerOption -> Option.
Draft child cleanup dùng explicit CASCADE; mọi FK đụng submitted response history dùng
RESTRICT để không vô tình xóa history. Không có hard-delete API.

Update/lifecycle/submit/results dùng tenant-filtered FOR UPDATE trên Survey trong transaction.
SaveChanges và commit diễn ra sau validation; exception rollback. Lock không thay thế
client-side stale-edit version: canonical Survey không có Version, nên hai edit DRAFT hợp lệ
được áp dụng theo thứ tự lock. Thực thi lock đa instance trên PostgreSQL thật chưa verify.

Create aggregate dùng một EF SaveChanges transaction. Submit không thêm response graph
trước khi toàn bộ answer đã được validate. Không có transport delivery trong transaction.

## Results và privacy

Result trả total responses, answered count theo question, numeric count/average và option
count/percentage. Denominator của option percentage là số response trả lời question đó;
zero denominator trả null. MULTIPLE_CHOICE có thể cộng vượt 100%. Average là nullable
double từ SQL aggregation; dữ liệu gốc lưu decimal numeric(20,4).

TEXT chỉ có answered count; chưa expose raw text. Cả anonymous và non-anonymous results
đều không trả respondent identity, response IDs hoặc timestamp từng submission.
Anonymous factory giữ AccountId/CompanyId null, không inject identity vào answer text
hay metadata; không tạo log actor-to-anonymous-response hoặc Survey Outbox.

Repeat submissions hiện được chấp nhận và test explicitly hai lần anonymous submit.
Không bảo đảm unique respondent hoặc exactly-one-response; không tự giữ hash/identity
ẩn để workaround schema.

## Test accounting và verification

| Suite | Existing | Phase 3 added | Final | Kết quả |
| --- | ---: | ---: | ---: | --- |
| UnitTests | 65 | 8 | 73 | PASS |
| IntegrationTests | 54 | 10 | 64 | PASS |
| Tổng | 119 | 18 | 137 | PASS |

8 unit tests gộp lifecycle/window, open prerequisites, audience rules, options/freeze,
mixed answer validation, anonymous model, management authorization và eligibility.
10 integration tests gộp trusted identity/tenant scope, lifecycle, invalid open,
draft replacement/freeze, bốn loại audience + fail-closed production boundary,
mixed response persistence, rollback, anonymous privacy/repeats, aggregation và schema/OpenAPI.

Existing Content schema audit được giới hạn đúng sáu Phase 1/2 entities khi model lớn lên;
test mới audit toàn bộ 13 tables/11 FKs. Không bỏ các assertion Content cũ.
Test fixture chỉ thêm tùy chọn Survey permission; default của các test Phase 1/2 giữ nguyên.

Đã chạy:

```text
dotnet restore BizConnect.CommunityEvent.sln
dotnet build BizConnect.CommunityEvent.sln --no-restore
dotnet test BizConnect.CommunityEvent.sln --no-restore --logger "trx;LogFilePrefix=phase3" --verbosity quiet
dotnet format BizConnect.CommunityEvent.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project src/BizConnect.CommunityEvent.Infrastructure --startup-project src/BizConnect.CommunityEvent.API --no-build
git diff --check
```

TRX nằm trong TestResults (git-ignored). SQLite kiểm tra relational operations/rollback
với test-only UTC ticks converter; Npgsql kiểm tra model/migration. Không dùng SQLite
để tuyên bố PostgreSQL real apply/locking PASS. EF CLI dùng design-time factory sau
thông báo thiếu JWT host configuration; command hoàn tất exit 0 và no model changes.

SHA256 đối chiếu baseline: cả .cs và .Designer.cs của AddCommunityEventIntegrationCore
và AddCommunityContent đều **UNCHANGED**.

## Documentation decisions

- ARTICLE_HISTORY_DECISION_REQUIRED — giữ từ Phase 2.
- UNIT_CONTENT_OWNERSHIP_DECISION_REQUIRED — giữ từ Phase 2.
- ANONYMOUS_SURVEY_DUPLICATE_PREVENTION_DECISION_REQUIRED — chưa có participation/token persistence.
- SURVEY_RESPONSE_DUPLICATE_POLICY_DECISION_REQUIRED — chưa có authoritative one-vs-multiple policy.
- UNIT_SURVEY_OWNERSHIP_DECISION_REQUIRED — thiếu unit ownership representation; không coi audience là owner.
- SURVEY_RATING_RANGE_DECISION_REQUIRED — không tự đặt 1–5 hoặc range khác.
- SURVEY_PARTICIPATION_RATE_DEPENDENCY — thiếu authoritative eligible denominator; không tính participation rate.
- Event TARGETED/EventAudience vẫn deferred.

Không đóng các decision bằng speculative schema. Không tạo Voting/Event/export-package
hay anonymous eligibility/token table.

## Files changed relative to Phase 2

- `PHASE3-REPORT.md`
- `README.md`
- `src/BizConnect.CommunityEvent.API/Controllers/SurveysController.cs`
- `src/BizConnect.CommunityEvent.API/Foundation.cs`
- `src/BizConnect.CommunityEvent.Application/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/SurveyAccess.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/SurveyContracts.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/SurveyService.cs`
- `src/BizConnect.CommunityEvent.Domain/Surveys/Survey.cs`
- `src/BizConnect.CommunityEvent.Domain/Surveys/SurveyResponse.cs`
- `src/BizConnect.CommunityEvent.Domain/Surveys/SurveyStructure.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/CommunityEventDbContext.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/SurveyConfigurations.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005200225_AddCommunitySurveys.Designer.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005200225_AddCommunitySurveys.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/CommunityEventDbContextModelSnapshot.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/SurveyRepository.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentPersistenceTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/SurveyFlowTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/SurveyTests.cs`

## Xác nhận trực tiếp

- Có query database service khác không? **KHÔNG**.
- Có cross-database FK không? **KHÔNG**.
- Sau Phase 3 có đúng 13 business tables không? **CÓ**, theo model/migration; physical PostgreSQL apply chưa verify.
- Survey có bị dùng thay Voting không? **KHÔNG**.
- Anonymous response có persist AccountId/CompanyId không? **KHÔNG**.
- Anonymous result có expose identity không? **KHÔNG**.
- Có tuyên bố anonymous one-response guarantee không? **KHÔNG**.
- Có tự thêm anonymous eligibility/token table không? **KHÔNG**.
- SurveyAnswer có unique ResponseId + QuestionId không? **CÓ**.
- Choice options có lưu JSON/string array không? **KHÔNG**, lưu relational rows.
- UNIT-only staff có tự được nâng lên tenant-wide management không? **KHÔNG**.
- Phase 3 có khoảng 15–20 test mới không? **CÓ**, đúng 18 test mới.
- Có implement Voting/Event sớm không? **KHÔNG**.
