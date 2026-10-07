# Community & Event — Phase 6.5A report

Xác minh ngày **2026-10-06**, Asia/Bangkok. Hoàn thành refactor Content và Survey sang
CQRS + MediatR; dừng tại Phase 6.5A. Chỉ sửa `services/community-event-service/`.
Baseline: **97 unit + 94 integration = 191 tests**, 24 business tables, 23 internal FKs.
Kết quả: **104 unit + 100 integration = 204 PASS**, không failed/skipped.

## Kết quả theo yêu cầu

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Package/configuration | MediatR **12.5.0**, PackageReference trực tiếp trong Application; API dùng dependency bắc cầu. Repo không có central package management hay MediatR version convention trước đó. Giữ convention pin version trong csproj. API Program đăng ký bằng đúng Application assembly. |
| 2 | CQRS structure | Content và Surveys có Commands/Queries riêng; mỗi thư mục use case chứa request và handler cụ thể. Tổng 24 request/handler pairs. |
| 3 | Pipeline behaviors | Không thêm production behavior. Giữ domain validation, exception middleware và explicit transactions. Không logging payload, generic retry/transaction behavior, notification hoặc domain event mới. DispatchProbe chỉ thuộc integration tests. |
| 4 | Content commands | 7 commands; danh sách bên dưới. |
| 5 | Content queries | 6 queries; có GetAvailableArticleQuery cho feed detail vốn đã tồn tại. Không thêm endpoint. |
| 6 | Survey commands | 6 commands, gồm một SubmitSurveyResponseCommand atomic. |
| 7 | Survey queries | 5 queries, gồm participation và results. |
| 8 | Controllers | ArticlesController, ContentCategoriesController, ContentFeedController, SurveysController chỉ inject ISender và Send request. HTTP signature, route, DTO, CreatedAtAction giữ nguyên. |
| 9 | Old services | Xóa ContentService/SurveyService vì orchestration đã chuyển hết vào handlers. Giữ authorizer, SurveyAccess, boundaries/repositories; tách ContentPreparation và SurveyAudienceValidation cho logic dùng chung. Không handler nào gọi old service. |
| 10 | Transactions | Article + Outbox dùng một SaveChanges. Survey response + answers + options dùng một root-lock transaction. Membership calls nằm ngoài transaction; khóa lại và kiểm tra domain/audience trước commit. Results dùng cùng root lock nhưng không SaveChanges. |
| 11 | Authorization | Application handlers gọi authorizer hoặc SurveyAccess/ContentPreparation; trusted actor qua ICurrentActor. Management tenant/scope/permission, consumer visibility và fail-closed boundaries giữ nguyên. |
| 12 | Cancellation | Controller Send nhận request CT; handlers chuyển CT xuống repository, boundary, UoW và EF/transaction calls. Không CancellationToken.None trong Content/Survey production flows. |
| 13 | CQRS tests mới | **13 = 7 unit + 6 integration**. Bốn Content service tests cũ chuyển sang gọi handlers, giữ các assertions nghiệp vụ. |
| 14 | Final UnitTests | **104/104 PASS** = 97 existing + 7 mới. |
| 15 | Final IntegrationTests | **100/100 PASS** = 94 existing + 6 mới. |
| 16 | Restore/build | PASS; build **0 warnings / 0 errors**. Restore sandbox gặp lỗi quyền đọc user NuGet.Config; chạy lại với quyền được duyệt thành công. |
| 17 | Format | dotnet format --verify-no-changes --no-restore PASS; git diff --check PASS. |
| 18 | EF drift | PASS: No changes have been made to the model since the last migration. |
| 19 | Migration created? | **NO**. Migrations, designers, snapshot, DbContext và EF configurations giữ nguyên SHA256. |
| 20 | Public API changed? | **NO**. Toàn bộ runtime Swagger JSON khớp fingerprint ghi trước refactor; endpoint regression tests PASS. |
| 21 | Business behavior changed? | **NO** về lifecycle, visibility, authorization, anonymous privacy, duplicate limitations và Outbox contract. Điều chỉnh kỹ thuật transaction được mô tả bên dưới. |
| 22 | Files changed | Manifest cuối báo cáo, so với SHA256 baseline đầu Phase 6.5A; không dùng Git baseline vì working tree có thay đổi các phase trước chưa commit. |
| 23 | Remaining work | Voting/Event/Check-in vẫn dùng services hiện tại. Việc chuyển chúng sang CQRS dành cho task sau; không thực hiện ở phase này. |

[MediatR 12.5.0 package documentation](https://www.nuget.org/packages/MediatR/12.5.0)
xác nhận hỗ trợ .NET 8 và API đăng ký theo assembly. Không thêm FluentValidation
hoặc package DI extension riêng.

## Use cases

**Content commands:** `CreateContentCategoryCommand`, `UpdateContentCategoryCommand`, `DeactivateContentCategoryCommand`, `CreateArticleCommand`, `UpdateArticleCommand`, `PublishArticleCommand`, `ArchiveArticleCommand`.

**Content queries:** `GetContentCategoriesQuery`, `GetContentCategoryQuery`, `GetArticlesQuery`, `GetArticleQuery`, `GetAvailableArticlesQuery`, `GetAvailableArticleQuery`.

**Survey commands:** `CreateSurveyCommand`, `UpdateSurveyCommand`, `OpenSurveyCommand`, `CloseSurveyCommand`, `CancelSurveyCommand`, `SubmitSurveyResponseCommand`.

**Survey queries:** `GetSurveyQuery`, `GetSurveysQuery`, `GetAvailableSurveysQuery`, `GetSurveyParticipationQuery`, `GetSurveyResultsQuery`.

Request chỉ chứa route/query/body values; không nhận ClaimsPrincipal, HttpContext,
IActionResult hay trusted actor identity từ controller. Route TenantId vẫn phải được
application authorization/repository scoping kiểm tra. Không thêm read/write database,
entity projection riêng, generic repository hay nested Send trong một business transaction.

## Transaction audit

Content create/update vẫn lưu media/audience cùng Article aggregate. Publish/archive
append một bounded Outbox event rồi gọi một UoW SaveChanges; không chia thành nhiều
commands. Validation membership hoàn tất trước khi SaveChanges mở transaction.

Survey FindAsync trả detached snapshot cho preflight. Update kiểm tra lifecycle và
request bằng domain trước khi validate audience bên ngoài transaction, rồi áp dụng lại
request trên aggregate được khóa. Open kiểm tra readiness và validate audience ngoài
transaction; dưới khóa, domain kiểm tra readiness lần nữa và so sánh audience đã validate.
Nếu draft bị sửa sang audience khác trong lúc gọi upstream, command trả conflict và
rollback; không tự retry hoặc mở survey cho audience chưa được xác minh.

Submit kiểm tra actor/trạng thái trước lời gọi membership, resolve eligibility ngoài
transaction, rồi kiểm tra lại trạng thái, time window, audience và answers dưới root lock.
Response, answers và answer options vẫn được thêm/commit trong một lần gọi repository.
Anonymous identities vẫn null; receipts/results không thêm identity hay raw answer data.

Results giữ root lock để snapshot nhất quán với submit; WithReadLockAsync không gọi
SaveChanges, kể cả scope đang track một mutation không liên quan. Không blanket
TransactionBehavior, không transaction qua network, không nested transactions mới.

## Tests và bằng chứng

Bảy unit tests mới:

- Query Article read-only, draft bị ẩn khỏi feed, published được đọc, wrong tenant bị deny.
- CreateArticle truyền cancellation đến repository lookup và commit.
- Query giữ server-side pagination abstraction, giới hạn 1–100 và không commit.
- Submit resolve ngoài lock, truyền cancellation, stage một anonymous response aggregate.
- Submit fail closed khi wrong tenant/upstream unavailable, invalid answers và close trong lúc resolve.
- Open từ chối audience bị đổi trong lúc upstream validation.
- Results dùng read lock, không mutation/commit.

Sáu integration tests mới:

- Runtime OpenAPI giữ nguyên fingerprint trước refactor.
- Architecture: bốn controllers chỉ ISender; 24 requests có đúng handler trong Application; không dependency ASP.NET/EF/Infrastructure/API.
- HTTP create/read/list/feed thực sự đi qua MediatR pipeline; giữ JSON, Location, pagination và cancellation.
- Publish rollback sau INSERT Outbox, sau đó một lần submit hợp lệ commit Article + Outbox.
- Survey rollback sau INSERT option; submit hợp lệ persist anonymous aggregate; results không expose identity, không phát SQL write hoặc flush pending tracked mutation.
- Permission, lifecycle và dependency errors giữ ProblemDetails 403/409/503.

Các integration flows còn xác nhận membership boundary không có CurrentTransaction.
Publish/create behavior cũng được bảo vệ bởi bốn unit tests cũ đã chuyển sang handlers.

OpenAPI SHA256, chuẩn hóa CRLF sang LF:
`8DC883C46025AA5EBFF921EA3CC48D0A72A05FF88ABFF01E9B78FDCA44366011`.
Fingerprint được đo từ API Phase 6 đang chạy trước khi đổi controllers/DI, sau đó
được khóa trong CqrsContractTests.

Lệnh đã chạy từ workspace root:

```powershell
dotnet restore services/community-event-service/BizConnect.CommunityEvent.sln
dotnet build services/community-event-service/BizConnect.CommunityEvent.sln --no-restore
dotnet test services/community-event-service/BizConnect.CommunityEvent.sln --no-build --no-restore --logger "trx;LogFilePrefix=phase65a"
dotnet format services/community-event-service/BizConnect.CommunityEvent.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure --startup-project services/community-event-service/src/BizConnect.CommunityEvent.API --no-build
```

TRX nằm trong TestResults của hai test projects (generated/ignored).
EF CLI báo host thiếu cấu hình JWT, sau đó dùng design-time factory thành công;
exit code 0 và không model drift. Không đổi cấu hình production để chạy kiểm tra.
Schema vẫn **24 business tables / 23 internal foreign keys**; không đổi columns/indexes.
PostgreSQL thực tế apply/row-lock concurrency **NOT_VERIFIED** trong lần chạy này;
relational tests dùng SQLite, model/drift dùng Npgsql. Không suy diễn SQLite PASS thành
PostgreSQL concurrency PASS.

## Xác nhận trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Community/Survey controllers dùng ISender? | CÓ |
| Command/Query handlers nằm Application? | CÓ |
| Application phụ thuộc ASP.NET Controller/HttpContext? | KHÔNG |
| Commands tách khỏi Queries? | CÓ |
| Tạo read/write database riêng? | KHÔNG |
| Tạo migration? | KHÔNG |
| Đổi schema? | KHÔNG |
| Đổi public API contract? | KHÔNG |
| Đổi business rule? | KHÔNG |
| Existing tests Phase 1–6 còn PASS? | CÓ, đủ 191 regression cases |

## Files changed

Paths tương đối từ service root. Các file model/mapping/migration và implementation
Voting/Event/Check-in không có trong manifest; chúng không thay đổi.
ContentHandlerTests.cs là rename/adaptation của ContentServiceTests.cs và thêm ba tests.

### Added

- `PHASE6.5A-REPORT.md`
- `src/BizConnect.CommunityEvent.Application/Content/Commands/ArchiveArticle/ArchiveArticleCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Commands/CreateArticle/CreateArticleCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Commands/CreateContentCategory/CreateContentCategoryCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Commands/DeactivateContentCategory/DeactivateContentCategoryCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Commands/PublishArticle/PublishArticleCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Commands/UpdateArticle/UpdateArticleCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Commands/UpdateContentCategory/UpdateContentCategoryCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Content/ContentPreparation.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Queries/GetArticle/GetArticleQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Queries/GetArticles/GetArticlesQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Queries/GetAvailableArticle/GetAvailableArticleQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Queries/GetAvailableArticles/GetAvailableArticlesQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Queries/GetContentCategories/GetContentCategoriesQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Content/Queries/GetContentCategory/GetContentCategoryQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Commands/CancelSurvey/CancelSurveyCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Commands/CloseSurvey/CloseSurveyCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Commands/CreateSurvey/CreateSurveyCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Commands/OpenSurvey/OpenSurveyCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Commands/SubmitSurveyResponse/SubmitSurveyResponseCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Commands/UpdateSurvey/UpdateSurveyCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Queries/GetAvailableSurveys/GetAvailableSurveysQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Queries/GetSurvey/GetSurveyQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Queries/GetSurveyParticipation/GetSurveyParticipationQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Queries/GetSurveyResults/GetSurveyResultsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/Queries/GetSurveys/GetSurveysQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/SurveyAudienceValidation.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/CqrsContractTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/CqrsDispatchTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/ContentHandlerTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/SurveyHandlerTests.cs`

### Modified

- `README.md`
- `src/BizConnect.CommunityEvent.API/Controllers/ArticlesController.cs`
- `src/BizConnect.CommunityEvent.API/Controllers/ContentCategoriesController.cs`
- `src/BizConnect.CommunityEvent.API/Controllers/ContentFeedController.cs`
- `src/BizConnect.CommunityEvent.API/Controllers/SurveysController.cs`
- `src/BizConnect.CommunityEvent.API/Program.cs`
- `src/BizConnect.CommunityEvent.Application/BizConnect.CommunityEvent.Application.csproj`
- `src/BizConnect.CommunityEvent.Application/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/SurveyContracts.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/SurveyRepository.cs`

### Removed / renamed source

- `src/BizConnect.CommunityEvent.Application/Content/ContentService.cs`
- `src/BizConnect.CommunityEvent.Application/Surveys/SurveyService.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/ContentServiceTests.cs`
