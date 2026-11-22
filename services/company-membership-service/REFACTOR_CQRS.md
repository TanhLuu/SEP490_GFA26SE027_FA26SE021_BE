# Refactor CQRS — CompanyMembership

Nhánh `refactor/cqrs-codex`, base `7ad85739`. Chỉ sửa service này; giữ nguyên route, HTTP method, mã lỗi, JSON, gRPC và event contract. Không thay entity, migration hoặc snapshot; không tạo/cập nhật dữ liệu ứng dụng.

## Cấu trúc (hai cấp)

```text
Application/
  Abstractions/ {Messaging}
  Behaviors/
  Common/
  Features/ {AiAssistant, AiAssistantAccount, AiContext, Applications, B2B, Community, Companies, CompanyOwnership, Documents, Industries, Insights, Knowledge, MemberProfiles, MembershipAllowances, MembershipBilling, MembershipCatalog, MembershipInvitations, MembershipMaintenance, MembershipNotices, MembershipPackages, MembershipPromotions, MembershipQuota, MembershipReminders, Memberships, PublicLanding, Registrations, TenantUsage, Verification}
  IntegrationEvents/
Infrastructure/
  External/
  Messaging/
  Persistence/ {AssociationMigrations, Configurations, Migrations, SeedData, Stores}
```

## Thay đổi

- Chuyển logic nghiệp vụ từ service vào handler. Request, handler và quy tắc dùng chung nằm trong feature; không giữ service nghiệp vụ trong production Application.
- Entry point HTTP/gRPC/worker gọi MediatR. Store lo truy vấn/lưu, khóa và giao dịch. Quy tắc đầu vào, chuyển trạng thái, hạn mức và projection nghiệp vụ thuộc Application; giữ thứ tự khóa, kiểm tra, idempotency và I/O.
- Tách port lưu trữ theo nghiệp vụ. Giữ các kiểm tra kỹ thuật của storage về schema, ranh giới tenant và unique/concurrency để bảo vệ dữ liệu.
- Bỏ `.gitkeep`, thư mục nguồn rỗng, request/handler chuyển tiếp bị trùng và private member không dùng. Định dạng C# đã được so token trước/sau, không đổi biểu thức hoặc literal. Lớp bọc tên cũ chỉ tồn tại trong test, gọi handler thật.
- Service đã bỏ: `AssociationKnowledgeService`, `CompanyProfileService`, `CompanySuspensionService`, `CompanyVerificationService`, `DocumentTypeCatalogService`, `IndustryCatalogService`, `MemberProfileService`, `MembershipAllowanceService`, `MembershipApplicationService`, `MembershipApprovalService`, `MembershipCatalogService`, `MembershipInvitationService`, `MembershipLeaveService`, `MembershipLifecycleService`, `MembershipPackageService`, `MembershipPromotionService`, `MembershipReminderService`, `RegistrationService`.
- Store ports sau tách: `IB2BSnapshotStore`, `ICompanyDataStore`, `ICompanyDirectoryStore`, `ICompanyQueryStore`, `IInsightsStore`, `IKnowledgeDocumentStore`, `IMembershipMaintenanceStore`, `IMembershipStore`, `IPublicLandingStore`, `IRegistrationStore`, `IReminderScanStore`, `IVerificationStore`.

## Kiểm thử

| Kiểm tra | Kết quả |
| --- | --- |
| Build Release | Thành công |
| Unit | 321/321, không skip |
| Integration toàn repository | 49/49 (46 .NET + 3 AI), service này 6/6 |
| Assembly | 173 request, không thiếu/trùng handler; constructor chỉ nhận interface hoặc TimeProvider |
| EF pending model | Không có thay đổi |
| Test metadata / route attributes | So với base, giữ nguyên |

Số unit trong prompt là mốc cũ; giữ số ca thực tế của base, gồm regression hiện có. Giữ ID, metadata UnitCase/IT và file partial; chỉ đổi cách gọi, fake hoặc lớp bọc handler. Không thêm ca hình thức để tăng số lượng.

Artifact: `E:/Project/SEP490/outputs/cqrs-refactor-20261102/` (`company/tests/*.trx`, `final-verified/integration/summary.json`, `request-audit-company.json`, `model-*.log`, `invariants.json`). Integration dùng PostgreSQL fixture riêng. Chưa chạy UI hoặc đăng nhập ứng dụng.

Cảnh báo EF1002 hiện có ở `building-blocks/Tenancy/TenantSchemas.cs`; file chung không thay đổi. EF Company dùng design-time factory khi host thiếu PersonalData keys; không tạo keys hay kết nối DB ứng dụng.

Commit xem `git log -- services/company-membership-service`. Không merge/push; không có thay đổi bắt buộc nào ở file chung.
