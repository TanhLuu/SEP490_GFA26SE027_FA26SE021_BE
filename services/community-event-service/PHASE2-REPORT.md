# Community & Event — Phase 2 report

Ngày xác minh: 2026-10-05. Hoàn tất phạm vi Community Content và dừng ở Phase 2.
Baseline Phase 1 được inspect trước khi sửa; các thay đổi chưa commit của Phase 1
được giữ nguyên. Không có AGENTS.md trong repository.

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Files changed | Manifest cuối báo cáo được so với hash baseline đầu Phase 2, không gộp nhầm thay đổi Phase 1 đang chưa commit. Toàn bộ nằm trong services/community-event-service. |
| 2 | Domain entities | ContentCategory, Article, ArticleAudience, ArticleMedia; private setters, factory/behavior, UTC và validation. Không thêm entity của service khác. |
| 3 | API endpoints | 5 operation category, 6 operation article management, 2 operation consumer feed. Route đầy đủ trong README và Swagger runtime. |
| 4 | Category | Create ACTIVE; update metadata; deactivate INACTIVE; không hard-delete; unique (TenantId, Name) phân biệt hoa/thường; duplicate cùng tenant 409, khác tenant được phép; không Version/UpdatedAt. |
| 5 | Lifecycle | Create DRAFT; DRAFT -> PUBLISHED ghi PublishedAt; PUBLISHED -> ARCHIVED giữ PublishedAt; chỉ DRAFT được edit. Invalid transition/stale version 409. |
| 6 | Visibility | PUBLIC/MEMBERS_ONLY không có audience; TARGETED bắt buộc audience hợp lệ. PUBLIC vẫn yêu cầu authenticated account theo baseline, không cần membership. |
| 7 | Audience | Đúng ACCOUNT/COMPANY/MEMBERSHIP_TIER/ORGANIZATION_UNIT; unique target trong Article; external validation khi create/update/publish; thay visibility/targets trong cùng transaction, không orphan. |
| 8 | Media | IMAGE/FILE dùng object key; VIDEO_LINK dùng HTTPS URL, không ObjectKey; giới hạn 255/500/1000 và SortOrder không âm. Metadata-only, không bytes/base64 hoặc upload giả. |
| 9 | Authorization TENANT/UNIT | Admin đúng tenant có baseline; CUSTOM cần permission + TENANT scope; UNIT content management trả 403 vì thiếu ownership representation. Không thay nền tảng TENANT/UNIT Phase 1. BusinessOwner/SuperAdmin không tự có quyền quản trị. |
| 10 | Consumer checks | Chỉ PUBLISHED; active membership cho MEMBERS_ONLY; TARGETED phải match ít nhất một target. Account dùng trusted JWT identity; company/tier/unit cần authoritative context. Ineligible/missing detail 404; dependency unavailable 503. |
| 11 | Integration boundary | IContentMembershipBoundary không phụ thuộc generated transport types. Default production UnavailableContentMembershipBoundary luôn fail closed. Positive fake chỉ nằm trong tests. Không có external DB query. |
| 12 | Outbox | CommunityArticlePublished và CommunityArticleArchived, PayloadVersion 1. Payload chỉ eventId/tenantId/articleId/occurredAt/articleVersion. Không body/media/secret, không coi Outbox là history. Event vẫn PENDING. |
| 13 | Transactions | Cùng scoped DbContext + một SaveChanges transaction cho create/children, draft update/replace, publish/Outbox, archive/Outbox. Test inject lỗi sau SQL INSERT xác minh rollback. |
| 14 | Migration | 20261005153834_AddCommunityContent. Chỉ thêm 4 bảng và constraints/indexes. Hai file historical AddCommunityEventIntegrationCore được kiểm tra SHA256: UNCHANGED. |
| 15 | Table count | Đúng 6 bảng trong model/migration, không tính __EFMigrationsHistory. PostgreSQL physical apply chưa xác minh. |
| 16 | Internal FKs | Đúng 3: articles.category_id -> content_categories (RESTRICT); article_audiences.article_id -> articles và article_media.article_id -> articles (explicit CASCADE cho dependent records). Không có external FK. |
| 17 | Unit tests | **65/65 PASS**, failed 0, skipped 0. Baseline 22 được giữ; thêm 43 case. |
| 18 | Integration tests | **54/54 PASS**, failed 0, skipped 0. Baseline 23 được giữ (model assertion cập nhật theo phạm vi Phase 1); thêm 31 case. |
| 19 | Restore/build/format | Restore PASS; build PASS, **0 warnings, 0 errors**; dotnet format --verify-no-changes PASS; git diff --check PASS. |
| 20 | EF model drift | PASS — No changes have been made to the model since the last migration. |
| 21 | PostgreSQL | **POSTGRESQL_REAL_APPLY = NOT_VERIFIED**. Không có cấu hình kết nối PostgreSQL local/test được cung cấp; không hard-code credential hoặc apply tự động. |
| 22 | Documentation decisions | ARTICLE_HISTORY_DECISION_REQUIRED và UNIT_CONTENT_OWNERSHIP_DECISION_REQUIRED. Anonymous Survey eligibility/token và EventAudience tiếp tục deferred. |
| 23 | Deferred | Phase 3 và mọi Survey/Voting/Event/registration/fee/QR/attendance/offline/AI/notification delivery; published-content editing, unpublish/history, UNIT ownership và binary storage upload chờ quyết định/contract tương ứng. |

## API và concurrency contract

- Category: POST/GET collection, GET/PUT item, POST deactivate tại
  /api/tenants/{tenantId}/content/categories.
- Management Article: POST/GET collection, GET/PUT item, POST publish/archive tại
  /api/tenants/{tenantId}/articles.
- Consumer: GET collection/detail tại /api/tenants/{tenantId}/content/feed.
- PUT Article nhận { version, content }; publish/archive nhận { version }.
  Create không nhận server-owned identity/timestamps/version như trusted input.
- Article.Version là BIGINT EF concurrency token, khởi tạo 1 và tăng tại SaveChanges.
  Expected version được dùng trong UPDATE predicate; cả child-only update cũng tranh chấp
  trên aggregate version. Không last-write-wins.
- Read permission COMMUNITY_CONTENT_READ; write permission COMMUNITY_CONTENT_MANAGE.
  Management scope sai trả 403 trước lookup. ID khác tenant gửi qua route hợp lệ trả generic
  404, không xác nhận resource tồn tại ở tenant khác.
- Consumer list SQL lọc tenant, status, visibility, eligibility trước COUNT/OFFSET/LIMIT.
  Summary không tải body/media graph. Category list cũng bounded.

## Kết quả xác minh và giới hạn

Đã chạy:

```text
dotnet restore BizConnect.CommunityEvent.sln
dotnet build BizConnect.CommunityEvent.sln --no-restore
dotnet test BizConnect.CommunityEvent.sln --no-build --no-restore --logger "trx;LogFilePrefix=phase2" --verbosity quiet
dotnet format BizConnect.CommunityEvent.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project src/BizConnect.CommunityEvent.Infrastructure --startup-project src/BizConnect.CommunityEvent.API --no-build
git diff --check
```

Tổng: **119 tests PASS**. TRX nằm trong TestResults của hai test project (git-ignored).
Restore ban đầu bị sandbox từ chối đọc NuGet.Config của người dùng; restore ngoài sandbox
đã được chấp thuận và hoàn tất, không đổi config hoặc thêm package của service khác.
EF CLI dùng design-time factory sau thông báo không tạo application host khi thiếu JWT
configuration; kiểm tra model kết thúc exit 0. Không dùng credential giả cho production.

HTTP tests dùng JWT ký thật và SQLite relational database; converter UTC ticks chỉ ở
test provider để SQLite hỗ trợ timestamp ordering. PostgreSQL schema/model/migration SQL
được kiểm tra với Npgsql; kết quả này không chứng minh PostgreSQL real apply hoặc multi-instance
locking. Phase 1 không bị thêm dispatcher, claim fields hoặc PROCESSING state.

Tests bao phủ duplicate category và unique indexes thật, spoofed author/tenant input,
cross-tenant category/article, inactive category, audience/media validation và replacement,
PublishedAt round-trip, stale request 409, hai EF context tranh chấp, rollback khi outbox/child
đã insert, hidden DRAFT/ARCHIVED, allow/deny của mọi loại audience, member eligibility,
boundary production thiếu connector trả 503, SQL pagination/projection và OpenAPI routes.

## Quyết định còn mở và behavior fail closed

**ARTICLE_HISTORY_DECISION_REQUIRED**: canonical persistence chỉ hỗ trợ
DRAFT/PUBLISHED/ARCHIVED. Không có persistence cho full editable published-content history
hoặc unpublish. Không thêm ArticleHistory/ArticleVersion/UNPUBLISHED và không serialize
history vào JSON/Outbox.

**UNIT_CONTENT_OWNERSHIP_DECISION_REQUIRED**: Article không có unit owner column.
ArticleAudience ORGANIZATION_UNIT chỉ là recipient. UNIT staff không được quản cả tenant;
Phase 2 từ chối các management operation của UNIT staff cho tới khi có ownership decision.

Company/Membership connector thật chưa có authoritative contract để triển khai. Vì vậy:
PUBLIC flow và quản trị MEMBERS_ONLY chạy được; TARGETED writes và membership-dependent
consumer reads trả 503 trong production cho tới khi connector được cấu hình.
Một ACCOUNT target đã được xác minh trước đó có thể match authenticated AccountId trực tiếp.
Mixed feed chứa membership-dependent candidates trả 503 nếu dependency unavailable;
filter visibility=PUBLIC vẫn hoạt động độc lập. Không bật anonymous-public browsing.

ObjectKey chỉ được kiểm tra cú pháp metadata; không có upload endpoint hoặc xác nhận
object tồn tại. Binary storage/access validation là integration riêng chưa triển khai.

## Files changed relative to Phase 1

- `PHASE2-REPORT.md`
- `README.md`
- `src/BizConnect.CommunityEvent.API/Controllers/ArticlesController.cs`
- `src/BizConnect.CommunityEvent.API/Controllers/ContentCategoriesController.cs`
- `src/BizConnect.CommunityEvent.API/Controllers/ContentFeedController.cs`
- `src/BizConnect.CommunityEvent.API/Foundation.cs`
- `src/BizConnect.CommunityEvent.Application/Content/ContentContracts.cs`
- `src/BizConnect.CommunityEvent.Application/Content/ContentMembershipBoundary.cs`
- `src/BizConnect.CommunityEvent.Application/Content/ContentService.cs`
- `src/BizConnect.CommunityEvent.Application/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Domain/Content/Article.cs`
- `src/BizConnect.CommunityEvent.Domain/Content/ArticleAudience.cs`
- `src/BizConnect.CommunityEvent.Domain/Content/ArticleMedia.cs`
- `src/BizConnect.CommunityEvent.Domain/Content/ContentCategory.cs`
- `src/BizConnect.CommunityEvent.Domain/Content/ContentRules.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/CommunityEventDbContext.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/ArticleAudienceConfiguration.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/ArticleConfiguration.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/ArticleMediaConfiguration.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/ContentCategoryConfiguration.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/ContentRepository.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005153834_AddCommunityContent.Designer.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005153834_AddCommunityContent.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/CommunityEventDbContextModelSnapshot.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentApiTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentPersistenceTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/PersistenceTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/ContentDomainTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/ContentServiceTests.cs`

## Xác nhận trực tiếp

- Có query database service khác không? **KHÔNG**.
- Có cross-database FK không? **KHÔNG**.
- Business table count sau Phase 2 có đúng 6 không? **CÓ**, theo model/migration; PostgreSQL physical apply chưa verify.
- Article có persist PublishedAt không? **CÓ**.
- Article có optimistic concurrency Version không? **CÓ**.
- TARGETED có bắt buộc ArticleAudience không? **CÓ**.
- PUBLIC/MEMBERS_ONLY có tạo audience giả không? **KHÔNG**.
- AuthorAccountId có lấy từ authenticated actor không? **CÓ**.
- Binary file có lưu trong PostgreSQL không? **KHÔNG**.
- Có tạo ArticleHistory/UNPUBLISHED speculative schema không? **KHÔNG**.
- Có implement Survey/Voting/Event sớm không? **KHÔNG**.
