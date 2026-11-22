# PlatformTenant — hoàn tất refactor và xác minh ngày 03/11/2026

Thực hiện trên nhánh `feature/capstone-completion`, trong working tree hiện tại. Chỉ sửa source của `services/platform-tenant-service`; không stage hoặc commit. Các log và công cụ kiểm tra cục bộ nằm ngoài source repository tại `E:/Project/SEP490/outputs/platform-tenant-final-20261103`.

## 1. Dọn phần còn sót

- Xác nhận không còn `PublishSupportNotice` request/handler và `ISupportNoticeTransport` trong source/tests. Worker dùng `DispatchSupportNoticeCommand` của Claude.
- Các exception Application/Common nằm đúng namespace `BizConnect.PlatformTenant.Application.Common`. Kiểm tra toàn bộ namespace theo thư mục đã đạt.
- `SupportRequestStore` và `AssociationSupportStore` trả entity kèm dữ liệu thô qua `SupportRequestData`/`SupportRequestPage`; không gọi `SupportRules.View` hay dựng `SupportRequestResponse`. Mapping nằm tại Application, đã hoàn tất ở lượt trước và giữ nguyên trong lượt này.
- Sửa hai tham chiếu API còn dùng tên cũ:
  - `GetAvailabilityQuery` → `GetAssociationAvailabilityQuery`.
  - `GetPaymentActivityQuery` → `GetTenantPaymentActivityQuery`.
- Giữ nguyên nội dung logic trong `Features/SupportNotifications` và `Features/SubscriptionInvoices`; chỉ dọn using. Đối chiếu cú pháp của mọi khai báo kiểu trong hai feature cho thấy không đổi thân kiểu.

## 2. Bỏ global using và chỉnh ranh giới phụ thuộc

Đã xoá bốn file global using còn lại:

1. `src/BizConnect.PlatformTenant.Infrastructure/Persistence/FeatureImports.cs`.
2. `src/BizConnect.PlatformTenant.API/Security/FeatureImports.cs`.
3. `tests/BizConnect.PlatformTenant.UnitTests/FeatureImports.cs`.
4. `tests/BizConnect.PlatformTenant.IntegrationTests/FeatureImports.cs`.

Application/Common/FeatureImports.cs đã được xoá ở lượt trước. Không còn global using tự viết trong src/tests; các file SDK sinh dưới obj được giữ nguyên. Các file sử dụng namespace bằng using tường minh; đã loại import trùng và import không dùng với tập source/reference được MSBuild phân giải.

Để API không phụ thuộc adapter Infrastructure:

- Chuyển port `ICallerAuthorization` từ `Infrastructure/External` sang `Application/Abstractions/Security`.
- `HttpContextCallerAuthorization` vẫn giữ nguyên logic đọc Authorization header, nhưng hiện thực port Application.
- Hai HTTP client Infrastructure và đăng ký DI tham chiếu port mới.
- Tham chiếu Infrastructure từ API chỉ còn ở Program.cs và database health check. Không controller hoặc authentication adapter nào dùng Infrastructure.Persistence/Stores.

## 3. Cấu trúc

- Tách các file chứa nhiều kiểu public thành file riêng, gồm controller, DTO/helper API, options/event/EF configuration/store Infrastructure và fake hỗ trợ unit test. Không thay thân kiểu, tên/namespace kiểu hoặc test case khi tách file.
- `PlanAiModel` là record định danh catalog AI, được chuyển từ `Domain/Entities` sang `Domain/ValueObjects`; giữ nguyên tên, constructor, hai trường và record equality. Cập nhật using ở nơi sử dụng. Vì đây là value object, Domain/Entities hiện không còn constructor khai báo, hàm hay private setter.
- Audit 861 file C# source: **148 request và 148 handler**, tất cả nằm dưới `Features/<Feature>/{Commands|Queries}/<UseCase>/`.
- Không handler nào inject ISender/IMediator để gửi request nội bộ. Không file nào có nhiều kiểu public ngoài Contracts.cs của feature. Namespace theo đúng đường dẫn.

## 4. Kết quả thực chạy

| Kiểm tra | Kết quả |
|---|---|
| Build API, Release | Thành công, 0 lỗi |
| Build UnitTests, Release | Thành công, 0 lỗi |
| Build IntegrationTests, Release | Thành công, 0 lỗi |
| Unit test, Release | **319/319 passed, 0 failed, 0 skipped** |
| Integration test, Release, PostgreSQL pgvector:pg18 | **7/7 passed, 0 failed, 0 skipped** |
| EF console model check | **HasPendingModelChanges=False** |
| Container integration | Đã tự xoá; số container có label kiểm thử trước/sau đều bằng 0 |
| Metadata UnitCase | 316/316 attribute giữ nguyên; runtime vẫn 319 ca, gồm ba ca không gắn UnitCase |
| Metadata integration | Bảy Fact giữ nguyên, gồm sáu DisplayName IT-PLATFORM và một regression test |
| Migration/designer/snapshot | Hash giữ nguyên so với đầu lượt này |

Integration dùng đúng script `it-full.ps1` do Claude cung cấp. Log ghi `Test Run Successful`, `Total tests: 7`, `Passed: 7`. Container chỉ dùng cho lượt này, có cổng loopback ngẫu nhiên và được script xoá trong finally; không dùng DB ứng dụng đang chạy.

EF dùng console `scratchpad/modelcheck-pt` được cung cấp, không tạo migration mới. Kết quả kiểm tra model không yêu cầu mở kết nối DB.

## 5. Bằng chứng

Thư mục log: `E:/Project/SEP490/outputs/platform-tenant-final-20261103`.

- `api-build.log`, `unit-build.log`, `integration-build.log`.
- `unit-run.log` và `unit/platform-unit.trx` — TRX xác nhận 319 executed/passed.
- `integration-run.log` — kết quả từng ca và tổng 7/7.
- `modelcheck.log` — HasPendingModelChanges=False.
- `structure-audit.json` — errors rỗng.
- `preservation-audit.json` — metadata, thân kiểu của feature Claude và migration không đổi.
- `container-cleanup.json` — không còn container mới.

Artifacts build riêng đặt ở `services/platform-tenant-service/.artifacts/codex-final`, được gitignore. Vị trí nằm trong repository để helper Report5Api.DirectoryFor tìm đúng Directory.Build.props, đồng thời tránh dùng chung bin/obj với Claude. Console model check dùng `.artifacts/codex-final-modelcheck` riêng.

Lệnh build/test chính:

```powershell
$artifacts = 'E:/Project/SEP490/SEP490_GFA26SE027_FA26SE021_BE/services/platform-tenant-service/.artifacts/codex-final'
dotnet build services/platform-tenant-service/src/BizConnect.PlatformTenant.API/BizConnect.PlatformTenant.API.csproj -c Release --artifacts-path $artifacts
dotnet build services/platform-tenant-service/tests/BizConnect.PlatformTenant.UnitTests/BizConnect.PlatformTenant.UnitTests.csproj -c Release --artifacts-path $artifacts
dotnet build services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/BizConnect.PlatformTenant.IntegrationTests.csproj -c Release --artifacts-path $artifacts
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.UnitTests/BizConnect.PlatformTenant.UnitTests.csproj -c Release --artifacts-path $artifacts --no-build --no-restore
```

Khi gọi script integration trong PowerShell, đã truyền các biến môi trường `UseArtifactsOutput=true` và `ArtifactsPath` trỏ cùng thư mục trên để dotnet test bên trong script dùng đúng artifacts. `NuGetAudit=false` chỉ dùng cho quá trình restore/build cục bộ; không đổi cấu hình project.

## 6. Điểm còn lại và giới hạn

Không còn mục bắt buộc nào chưa hoàn tất. Build có thể vẫn hiện các cảnh báo sẵn có: EF1002 trong `building-blocks/Tenancy/TenantSchemas.cs` ngoài phạm vi được phép sửa, và CS9113/CS8603 trong helper unit test. Không sửa logic hoặc assertion để che các cảnh báo này. Các kết quả trên chứng minh build, suite hiện có và EF model; không có tuyên bố tăng coverage hoặc thêm ca kiểm thử.
