# Rà soát điểm danh sự kiện và code BE — 18/10/2026

## Luồng sau khi sửa

1. AA/nhân sự có quyền mở mã QR của sự kiện trên Web. Mã được ký và đổi mỗi 30 giây.
2. Business có đăng ký CONFIRMED mở sự kiện trên Mobile, chọn **Quét QR tại sự kiện** và cho phép dùng camera.
3. Mobile kiểm tra định dạng và sự kiện trước khi gửi. Backend xác minh chữ ký, thời hạn mã, tenant, tài khoản/công ty sở hữu đăng ký, trạng thái công ty/hội viên, đăng ký và giờ diễn ra sự kiện.
4. Quét lặp không tạo thêm điểm danh. Web Business xem hướng dẫn dùng Mobile, tải lại trạng thái và xem thời điểm đã điểm danh.
5. Từ chối quyền camera có hướng dẫn cấp lại quyền trong Cài đặt. Không lưu/ghi log mã quét. QR danh thiếp cá nhân thuộc chức năng giao thương, vẫn giữ.

## Đã gỡ và đồng bộ

- Gỡ bốn endpoint phát, thu hồi và quét QR cá nhân; xóa ba command/handler tương ứng.
- Xóa CheckInToken, DTO/hàm tạo mã cá nhân, thao tác repository, DbSet và EF configuration.
- Web: xóa nút xuất trình QR cá nhân và form AA quét mã cá nhân; giữ màn hiển thị QR sự kiện, danh sách tham dự và hỗ trợ điểm danh thủ công.
- Mobile: xóa CheckInQrCubit, model/API/widget xuất trình QR cá nhân. Nút camera chỉ có trong thời gian sự kiện và khi đăng ký đã xác nhận.
- Sửa integration test cạnh tranh để dùng QR sự kiện; không bỏ kiểm tra chống trùng.
- Đồng bộ contract tại BE/Web/Mobile, tài liệu sự kiện và danh sách loại trừ của seed.
- Chuyển UnconfiguredBillingCallCredentials từ production sang private stub trong BillingContractTests: chỉ test sử dụng, không có đăng ký DI hoặc caller production.

## DB và runtime đã kiểm tra

- Migration: `20261018034556_RemoveAttendeeCheckInTokens`. Chỉ xóa bảng `checkin_tokens`.
- Trước khi chạy đã xác nhận không có migration Community Event khác đang chờ, sao lưu bảng dưới dạng pg_dump custom và kiểm tra archive bằng pg_restore --list.
- Áp script idempotent dưới role `community_event_user` vào DB hiện hữu `community_event_db`.
- Trước/sau đều có **2 attendances, 5 event_registrations**. Một token cá nhân cũ được loại bỏ cùng bảng. Lịch sử điểm danh giữ nguyên.
- Snapshot khớp model; migration cũ giữ để bảo toàn lịch sử EF. Down chỉ tạo lại schema bảng, không khôi phục token đã xóa; có archive trước thay đổi trong `.artifacts/event-venue-only/checkin_tokens-before-removal.dump`.
- Đã nạp lại riêng Community Event. Swagger đang chạy không còn đường dẫn chứa `checkin-token` hoặc `/check-in/qr`, vẫn có `/check-in/venue` và `/check-in/venue-code`. `/health/ready` trả HTTP 200. Khóa ký QR local hợp lệ (không in khóa).

## Phạm vi rà soát code BE

Quét tham chiếu kiểu và private method trên **1.446 file C# production** của 8 service .NET và Gateway; bỏ bin/obj, generated code, migration và test. Quét AST/import của **103 file module Python production** trong AI, có tính các module `__init__`.

- Các kiểu ít tham chiếu chủ yếu là MVC controller, MediatR handler, validator, EF configuration, EF design-time factory, Program và lớp chứa extension method. Đã kiểm tra cơ chế đăng ký/khám phá; không xóa chỉ vì không có chỗ gọi trực tiếp tên lớp.
- Không tìm thấy private method chỉ xuất hiện đúng một lần theo phép quét tên toàn source. Không tìm thấy module AI production không được import sau khi tính các package initializer. Đây là kiểm tra ứng viên, không phải chứng minh mọi hàm đều được thực thi.
- Đã xác nhận và chuyển một test stub ra khỏi production như trên. Không phát hiện thêm kiểu có thể kết luận an toàn là code chết bằng lần rà này.
- API nội bộ/gRPC, worker và entity lịch sử không bị xóa chỉ vì Web không gọi. Ví dụ `check-in/offline-sync` hiện không có caller Web/Mobile tìm thấy, nhưng vẫn là API nhân sự có kiểm tra quyền, lưu lịch sử và có integration workflow; lần này giữ, không coi là phần của QR cá nhân.
- Kết quả quét chi tiết nằm trong `.artifacts/event-venue-only/backend-reference-audit.json` và `ai-import-audit.json`. Không thể khẳng định toàn BE không còn bất kỳ code chết nào chỉ từ quét tĩnh; chưa thực hiện kiểm thử runtime mọi luồng của cả hệ thống.

## Kiểm chứng

| Kiểm tra | Kết quả |
| --- | --- |
| Community Event unit test Release | 111/111 đạt |
| Community Event IntegrationTests build Release | Đạt, 0 warning/0 error; không chạy test tạo DB riêng |
| Company IntegrationTests build Release | Đạt, 0 warning/0 error; không chạy test tạo DB riêng |
| Web TypeScript `tsc -b --noEmit` | Đạt |
| Web ESLint `src/features/event tests/features/community.test.tsx` | Đạt |
| Web Vitest community + venueQr | 32/32 đạt |
| Web Vite build | Đạt; cảnh báo chunk lớn hơn 500 kB |
| Mobile analyze lib test | Không có lỗi |
| Mobile community test sau bổ sung ca biên | 24/24 đạt |
| Mobile toàn bộ test sau thay đổi cuối | 210/210 đạt |
| Seed Python AST syntax | Đạt; không chạy seed ghi dữ liệu |
| Swagger runtime / readiness / schema DB | Đạt như mô tả trên |

Lệnh chính (chạy từ repo tương ứng):

```text
dotnet test services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/BizConnect.CommunityEvent.UnitTests.csproj --configuration Release --artifacts-path .artifacts/event-venue-only/build --nologo --verbosity quiet
dotnet build services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/BizConnect.CommunityEvent.IntegrationTests.csproj --configuration Release --artifacts-path .artifacts/event-venue-only/build --nologo --verbosity quiet
dotnet build services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/BizConnect.CompanyMembership.IntegrationTests.csproj --configuration Release --artifacts-path .artifacts/event-venue-only/build --nologo --verbosity quiet
node node_modules/typescript/bin/tsc -b --noEmit
node node_modules/eslint/bin/eslint.js src/features/event tests/features/community.test.tsx
node node_modules/vitest/vitest.mjs run tests/features/community.test.tsx tests/features/venueQr.test.tsx
node node_modules/vite/bin/vite.js build
flutter analyze lib test
flutter test --reporter expanded
```

Chưa thử camera thật trên thiết bị Android, chưa kiểm tra tích hợp xuyên service bằng tài khoản thật. Repo Mobile không có thư mục iOS trong workspace này. Không chạy lại toàn bộ test Web ở đợt QR; kết quả các bài ngoài phạm vi không được tính vào 32 test đạt. Script `scripts/verify.ps1` được nhắc trong lịch sử không còn tồn tại ở checkout hiện tại, nên không báo đã chạy.

## File thay đổi trong đợt này

BE (đường dẫn tính từ `services/community-event-service/`):

- `src/BizConnect.CommunityEvent.API/Controllers/CheckInController.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/CheckInAccess.cs`, `CheckInContracts.cs`, `Commands/VenueCheckIn/VenueCheckInCommand.cs`
- Xóa `Commands/IssueCheckInToken/IssueCheckInTokenCommand.cs`, `Commands/QrCheckIn/QrCheckInCommand.cs`, `Commands/RevokeCheckInToken/RevokeCheckInTokenCommand.cs` trong thư mục CheckIn nói trên.
- `src/BizConnect.CommunityEvent.Domain/CheckIn/CheckInModels.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/CheckInRepository.cs`, `CommunityEventDbContext.cs`, `Configurations/CheckInConfigurations.cs`, snapshot và hai file migration mới.
- `tests/BizConnect.CommunityEvent.UnitTests/VenueCheckInTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs`, `PostgresVerificationTests.cs`

BE khác: `services/company-membership-service/src/BizConnect.CompanyMembership.Infrastructure/Business/BillingMembershipFeeClient.cs`, `tests/BizConnect.CompanyMembership.IntegrationTests/BillingContractTests.cs`; `tools/development/seed_local_complete.py`, `contracts/api/voting-event-lifecycle.md`, `docs/BIEU-QUYET-VA-SU-KIEN.md` và báo cáo này.

Web: `src/features/event/pages/EventMemberPages.tsx`, `EventAdminPages.tsx`, `api/eventApi.ts`, `model/contracts.ts`, `tests/features/community.test.tsx`, hai contract `voting-event-lifecycle.md` và `realtime-notifications-checkin-payments.md`.

Mobile: `lib/features/event/presentation/pages/event_pages.dart`, `presentation/bloc/venue_check_in_cubit.dart`; xóa `presentation/bloc/check_in_qr_cubit.dart`; `data/event_repository.dart`, `domain/event_models.dart`, `test/features/community/community_participation_test.dart` và hai contract tương ứng.

Không commit/push; giữ nguyên các thay đổi khác đang có trong workspace.
