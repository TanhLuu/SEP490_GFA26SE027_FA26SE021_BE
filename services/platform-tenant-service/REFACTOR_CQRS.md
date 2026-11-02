# Refactor CQRS — PlatformTenant

Nhánh `refactor/cqrs-codex`, base `7ad85739`. Không đổi entity, migration, snapshot, route/HTTP method, JSON, gRPC hoặc event contract. Không sửa file chung hoặc service của Claude. `docs/` và `ops/` được giữ nguyên.

## Cấu trúc (hai cấp)

```text
Application/
  Abstractions/ {Messaging}
  Common/
  Features/ {AdminPlatformCatalog, AdminSubscriptions, AdminSupportRequests, AdminTenants, AiAdministration, AiEntitlements, AssociationRegistrations, AssociationSupport, AssociationVerification, B2B, BillingInbox, Community, CompanySupport, InitialSubscriptionPayments, Insights, OutboxDelivery, PagedLists, PlatformCatalog, PlatformPlans, SupportConversations, TenantAccess, TenantAvailability, TenantChangeRequests, TenantFeatureSettings, TenantOperations, TenantProvisioning, TenantSites, TenantStorage, TenantSubscriptions, TenantSupportRequests, TenantUsage, TenantWorkspace}
  IntegrationEvents/
Infrastructure/
  External/
  Messaging/
  Persistence/ {Configurations, Migrations, Stores}
```

## Thay đổi chính

- Chuyển nghiệp vụ xác minh pháp lý, treo/khôi phục hiệp hội, cấu hình chức năng/hạn mức, danh mục gói, mua/gia hạn/hủy/kích hoạt gói, hỗ trợ, hồ sơ/thương hiệu và khởi tạo hiệp hội vào handler.
- Tách `SubscriptionRepository`, `PlatformCatalogRepository`, `TenantActivationRepository`, `TenantWorkspaceRepository`, `SupportRepository`, `SupportConversationRepository` thành các port nhỏ và store chỉ truy vấn/lưu. Khóa hàng, advisory lock, transaction, lỗi unique/concurrency vẫn ở store.
- AI entitlement được tính trong command vì có cấp revision PostgreSQL. Các query capability và phân trang không ghi dữ liệu. Giữ READ COMMITTED, advisory lock và các SHARE lock trước khi lấy clock/đọc dữ liệu cấp quyền AI.
- Controller/gRPC/BackgroundService gọi MediatR. Inbox/outbox transport tiếp tục sở hữu claim, retry và ack tại Infrastructure/Messaging qua port IntegrationEvents; không đưa DbContext vào handler.
- Bỏ port/service nghiệp vụ đã không còn nơi dùng, request/handler chuyển tiếp trùng, `.gitkeep` và thư mục nguồn rỗng; sửa tên store và namespace theo đường dẫn. Định dạng C# có kiểm tra token trước/sau giống nhau.
- Service Application đã bỏ: `AiAdministrationService`, `AssociationRegistrationService`, `AssociationSupportService`, `CompanySupportService`, `PlatformCatalogService`, `SubscriptionService`, `SupportConversationService`, `SupportService`, `TenantBrandingImageService`, `TenantChangeRequestService`, `TenantOnboardingService`, `TenantOperationsService`, `TenantProvisioningService`, `TenantWorkspaceService`. Bỏ thêm ingress cũ `PlatformSubscriptionPaymentHandler` không có consumer; Billing ingress gửi `ProcessVerifiedPaymentCommand`.
- Store ports: `IActivationSessionStore`, `IAiEntitlementStore`, `IAssociationRegistrationStore`, `ICatalogWriteStore`, `IFeatureCatalogStore`, `IInitialPaymentStore`, `IInsightsStore`, `IManagedTenantStore`, `IPlanCatalogStore`, `IPlatformListStore`, `IProvisioningMaintenanceStore`, `IQuotaCatalogStore`, `ISubscriptionDetailStore`, `ISubscriptionMaintenanceStore`, `ISubscriptionReadStore`, `ISubscriptionSessionStore`, `ISubscriptionWriteStore`, `ISupportAttachmentStore`, `ISupportMessageStore`, `ISupportRequestStore`, `ISupportWriteStore`, `ITenantActivationStore`, `ITenantAvailabilityStore`, `ITenantChangeRequestStore`, `ITenantPolicyStore`, `ITenantSiteStore`, `ITenantSiteWriteStore`, `ITenantStore`, `ITenantWorkspaceStore`.

## Kiểm thử

| Kiểm tra | Kết quả |
| --- | --- |
| Build Release | Thành công |
| Unit | 319/319; không skip |
| Integration toàn repository | 49/49 (46 .NET + 3 AI); Platform 7/7 |
| API khởi tạo và chống truy cập SA ẩn danh | IT-PLATFORM-003 đạt, có validate DI graph |
| Assembly | 154 request / 154 binding; không thiếu/trùng handler hoặc constructor phụ thuộc lớp cụ thể ngoài TimeProvider |
| EF has-pending-model-changes | Không có thay đổi |
| Test metadata, route attributes, entity/migration/snapshot | So với base, giữ nguyên |

Ca hồi quy hỗ trợ PostgreSQL vẫn chứng minh được replay bền vững, chống nội dung khác dùng chung khóa, version cũ không tạo thêm event, lỗi outbox rollback cả trạng thái/version/message và phải mở lại yêu cầu trước khi trả lời.

### Những điều Claude cần biết về test

Giữ nguyên mọi ID, `[Fact]/[Theory]/[InlineData]/[UnitCase]`, Pre/Input/Return/Exception/Log và các file `*Tests.More.cs`. Test gọi handler thật; fake chỉ cung cấp truy vấn/lưu trong bộ nhớ. Số 316 trong prompt là mốc cũ, baseline hiện có 319 ca nên không bỏ regression mới.

Khi thay fake cũ bằng port lưu trữ thật sự, cần chỉnh dữ liệu dựng fixture trước đây bỏ qua quy tắc production:

- FN-015-02/UTCID22: hai phiên bản gói dùng hai khoảng hiệu lực nối tiếp; vẫn kiểm tra tự tăng VersionNo từ 1 lên 2.
- FN-014-01/UTCID01,04,06,10,12,17: gửi revision thực của hồ sơ/branding hoặc `DateTimeOffset.MinValue` khi chưa có branding; replace/delete dùng UpdatedAt mới sau lần ghi trước.
- FN-018-04/UTCID01 và FN-018-05/UTCID01: dùng `request.Version` của fixture; gọi domain trực tiếp để dựng trạng thái không tự tăng version như handler.
- Nhóm FN-012-03 CompleteProvisioning: fixture bắt đầu bằng kỳ đã thanh toán, còn PENDING_PAYMENT để handler kích hoạt. Ca kiểm tra domain Activate hai lần giữ fixture ACTIVE. Metadata cũ UTCID11 vẫn ghi kỳ ACTIVE ở phần Pre, trong khi luồng production kích hoạt kỳ pending đã thanh toán; không đổi metadata theo yêu cầu, cần lưu ý khi đối chiếu tài liệu.
- Bốn ca phân trang/tìm kiếm sai FN-011-01/UTCID03,04,05,06 chuyển từ gọi store với DbContext null sang query handler với fake; cùng input và ngoại lệ.

Không hạ kiểm tra chồng lấn, revision hoặc trạng thái production để làm test xanh. Không thêm/bớt ca và không khẳng định độ bao phủ từ số ca đạt.

## Bằng chứng và giới hạn

`E:/Project/SEP490/outputs/cqrs-refactor-20261102/`: `platform/tests/platform.trx`, `final-verified/integration/summary.json`, `request-audit-platform.json`, `model-PlatformTenantDbContext.log`, `invariants.json`, `format-platform-tenant-service.json`.

Lượt đầu của vòng cuối phát hiện ba port chưa đăng ký DI; đã sửa và chạy lại toàn bộ integration đạt. Cảnh báo EF1002 nằm ở file chung `building-blocks/Tenancy/TenantSchemas.cs`, không sửa ngoài phạm vi. Không chạy browser/đăng nhập UI hoặc benchmark. Kiểm thử dùng DB fixture riêng, không thay DB ứng dụng.

Commit xem `git log -- services/platform-tenant-service`; không merge/push. Không còn việc bắt buộc phải sửa file chung.
