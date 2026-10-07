# Community & Event — Phase 1 report

Ngày kiểm tra: 2026-10-05. Đã dừng ở Phase 1.

| Hạng mục | Kết quả |
| --- | --- |
| 1. Skeleton trước khi sửa | Solution .NET 8 gồm 6 project, Domain rỗng, Application chỉ có DI, Infrastructure có DbContext rỗng và Npgsql, API có health/system info/Swagger, 1 unit test và 1 health integration test. Chưa có entity/migration/authentication/authorization. Không tìm thấy AGENTS.md trong repository. |
| 2. Projects/layers | Giữ nguyên Domain, Application, Infrastructure, API, UnitTests, IntegrationTests và solution hiện có. |
| 3. Authentication | JWT resource server, HS256; kiểm tra issuer, audience, signature/algorithm và lifetime; fallback yêu cầu authentication. Cấu hình bắt buộc từ environment/secret store, không issue token. |
| 4. Current actor | ICurrentActor/ClaimsCurrentActor đọc sub, role, tenant_id, unit_id, company_id, permission và scope_type từ authenticated principal. UUID sai/thiếu/rỗng hoặc scalar claim trùng không được tin cậy. |
| 5. Authorization | ICommunityAccessAuthorizer kiểm tra tenant + permission + optional unit. Admin có baseline trong tenant của mình; CUSTOM cần explicit permission và scope; BusinessOwner/SuperAdmin không có quyền quản trị mặc định. Ownership cụ thể do phase có resource bổ sung. |
| 6. Permission identifiers | 14 consumer constants COMMUNITY_* trong CommunityPermissions; danh sách đầy đủ và baseline trong README. Không tạo Permission table hoặc sửa IAM seed. |
| 7. External dependencies | ICompanyMembershipContextService, IBillingIntegration, IAiEventPlanningClient; interface provisional, không có fake production implementation và chưa đăng ký DI. Không thay contracts vì chưa có authoritative contract để tái sử dụng. |
| 8. Inbox | Entity có Receive/MarkProcessed/MarkFailed; EventId PK; PostgreSQL ON CONFLICT DO NOTHING trả false khi duplicate; FindAsync và unit of work phục vụ cập nhật trạng thái. UTC, JSONB, index/status check đúng scope. |
| 9. Outbox | CreatePending/MarkPublished/MarkFailed; Append chỉ track trong cùng DbContext; PublishedAt được persist; query PENDING/FAILED có giới hạn. Không có publisher/dispatcher/no-op hoặc claim schema. |
| 10. Migration | 20261005150654_AddCommunityEventIntegrationCore và model snapshot. |
| 11. Table count | Đúng 2 table dự kiến: inbox_messages, outbox_messages; không tính __EFMigrationsHistory. Model và migration được test. |
| 12. Tests | Unit: 22/22 PASS. Integration: 23/23 PASS. Tổng 45, failed 0, skipped 0. Test JWT thật, HTTP, SQLite persistence/rollback và Npgsql model/migration SQL. |
| 13. Restore/build | Restore PASS; build PASS, 0 warnings và 0 errors. |
| 14. Format | dotnet format --verify-no-changes --no-restore PASS; git diff --check PASS. |
| 15. EF drift | has-pending-model-changes PASS: No changes have been made to the model since the last migration. |
| 16. Files changed | Danh sách bên dưới; toàn bộ nằm trong services/community-event-service. Không sửa service khác hoặc root configuration. |
| 17. PostgreSQL real apply | **NOT_VERIFIED**. Không có biến kết nối database được cung cấp; không apply lên database bất kỳ. SQLite/Npgsql model tests không thay thế kiểm chứng PostgreSQL thật. |
| 18. Documentation decisions | A/B/C được đánh dấu DOCUMENTATION_DECISION_REQUIRED trong README: ArticleHistory, anonymous Survey eligibility/token, EventAudience. Outbox.PublishedAt đã giữ; Article.PublishedAt phải giữ ở phase sau. UNIT ownership còn phụ thuộc representation chính thức. |
| 19. Deferred | Phase 2 Content APIs và các phase sau Survey/Voting/Event/registration/QR/attendance/offline sync/fee/AI flow. Consumer recovery, transport, locking đa instance và connector thật chờ contract/verification riêng. |

## Xác nhận trực tiếp

- CommunityEvent query database service khác? **KHÔNG**.
- External IDs có cross-database FK? **KHÔNG**.
- Phase 1 có đúng 2 application/business tables? **CÓ**, theo model/migration; physical apply chưa verify.
- Inbox có EventId primary-key idempotency? **CÓ**.
- Outbox có PublishedAt? **CÓ**, có test persist.
- Có thêm NextAttemptAt/ClaimToken/LeaseUntil? **KHÔNG**; cũng không có ClaimedBy, ProcessingToken hoặc PROCESSING.
- Có fake production IAM/Company/Billing/AI? **KHÔNG**.
- Association Staff hỗ trợ TENANT/UNIT scope? **CÓ**; resource ownership sẽ được nối ở phase có resource.
- Có implement Event/Survey/Voting sớm? **KHÔNG**.

## Lưu ý vận hành

Repository hiện chưa có IAM token convention hay transport contract triển khai sẵn.
Claim names trong README là consumer contract cần được thống nhất với IAM trước khi
tích hợp thật. JWT tenant claim không chứng minh Tenant ACTIVE.

EF CLI trên máy là 9.0.7, runtime EF của service là 8.0.18. Lệnh model check đã thành công.
CLI có thông báo không tạo được application host do thiếu JWT configuration, sau đó dùng
design-time factory và hoàn tất kiểm tra không cần database/credential.

Integration tests dùng ephemeral Data Protection và tắt logging providers trong test host,
để không phụ thuộc Windows Event Log hoặc key storage của máy.
TRX được tạo trong TestResults (git-ignored), không đưa artifact build vào source.

README mô tả transaction protocol, giới hạn query/claiming, pagination, BIGINT concurrency,
error mapping, secret configuration và lệnh chạy lại kiểm tra.

## Files changed

- `PHASE1-REPORT.md`
- `README.md`
- `src/BizConnect.CommunityEvent.API/BizConnect.CommunityEvent.API.csproj`
- `src/BizConnect.CommunityEvent.API/CommunityEventDesignTimeFactory.cs`
- `src/BizConnect.CommunityEvent.API/Foundation.cs`
- `src/BizConnect.CommunityEvent.API/Program.cs`
- `src/BizConnect.CommunityEvent.API/appsettings.Development.json`
- `src/BizConnect.CommunityEvent.Application/Common/Primitives.cs`
- `src/BizConnect.CommunityEvent.Application/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Application/External/ExternalBoundaries.cs`
- `src/BizConnect.CommunityEvent.Application/Integration/Contracts.cs`
- `src/BizConnect.CommunityEvent.Application/Integration/IntegrationPayload.cs`
- `src/BizConnect.CommunityEvent.Application/Security/CommunityAccessAuthorizer.cs`
- `src/BizConnect.CommunityEvent.Application/Security/CommunityPermissions.cs`
- `src/BizConnect.CommunityEvent.Application/Security/CurrentActor.cs`
- `src/BizConnect.CommunityEvent.Domain/Integration/InboxMessage.cs`
- `src/BizConnect.CommunityEvent.Domain/Integration/MessageData.cs`
- `src/BizConnect.CommunityEvent.Domain/Integration/OutboxMessage.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/BizConnect.CommunityEvent.Infrastructure.csproj`
- `src/BizConnect.CommunityEvent.Infrastructure/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/CommunityEventDbContext.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/InboxMessageConfiguration.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/OutboxMessageConfiguration.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/IntegrationRepository.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005150654_AddCommunityEventIntegrationCore.Designer.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005150654_AddCommunityEventIntegrationCore.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/CommunityEventDbContextModelSnapshot.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ApiTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/BizConnect.CommunityEvent.IntegrationTests.csproj`
- `tests/BizConnect.CommunityEvent.IntegrationTests/HealthTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/PersistenceTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/FoundationTests.cs`
