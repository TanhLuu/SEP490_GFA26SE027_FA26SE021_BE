# BizConnect.IAM.UnitTests

Unit test cho tầng **Application** (và quy tắc **Domain** nếu có) của IAM service. Mọi phụ thuộc bên ngoài là fake trong bộ nhớ: không dùng database, mạng, file hay đồng hồ thật. Đây là bộ mẫu để các service khác làm theo.

## Cấu trúc: soi gương Application

Mỗi handler thuộc phạm vi nghiệp vụ chính (`*CommandHandler` / `*QueryHandler`) có **đúng một** file test, nằm ở thư mục tương ứng:

```
src/BizConnect.IAM.Application/Features/Accounts/Commands/ChangePassword/ChangePasswordCommandHandler.cs
tests/BizConnect.IAM.UnitTests/Features/Accounts/Commands/ChangePassword/ChangePasswordCommandHandlerTests.cs
```

| Thư mục | Chứa gì |
|---|---|
| `Common/` | Fake và harness dùng chung, không chứa test |
| `Domain/` | Test quy tắc trong `Domain/Rules` (IAM hiện không có) |
| `Features/<Feature>/<Commands\|Queries>/<UseCase>/` | `<Handler>Tests.cs` của đúng handler đó |

Test cho phần dùng chung của một feature (catalog, rules dùng cho nhiều handler) đặt ở `Features/<Feature>/` (IAM hiện không có).

## Quy ước

- **Class:** `public sealed class <Handler>Tests`; namespace trùng thư mục: `BizConnect.IAM.UnitTests.Features.Accounts.Commands.ChangePassword`.
- **Tên test:** câu ngắn mô tả hành vi, PascalCase, không tiền tố: `ChangesPassword`, `CurrentPasswordMustMatch`, `UnknownAccountIsNotFound`, `HundredCompaniesAreAccepted`.
- **Không** ghi tên tài liệu báo cáo, mã chức năng (FN-…), UTCID hay chú thích kiểu "Report" trong code test.
- `[Fact]` cho một ca; `[Theory]` + `[InlineData]` khi chỉ đổi giá trị đầu vào (ví dụ biên phân trang).
- Mỗi test theo Arrange / Act / Assert, ngăn bằng dòng trống; một hành vi mỗi test.
- Lỗi nghiệp vụ kiểm tra bằng mã lỗi, kèm kiểm tra không có thay đổi phụ khi cần:
  ```csharp
  await Expect.Failure(() => Change(id, "Wrong1!x", "NewPass2@"), "CURRENT_PASSWORD_INVALID");
  ```
- Mỗi handler tối thiểu: 1 ca thành công + các ca lỗi chính (quyền, không tìm thấy, dữ liệu sai) + ca biên khi handler có giới hạn (độ dài, số lượng, thời hạn). Số ca không thấp hơn 50 ca / 1.000 dòng code của file handler.
- Helper dựng handler đặt `private` trong class test, đặt tên theo hành động: `Change(...)`, `Provision(...)`, `Lookup(...)`.
- Thời gian luôn lấy từ `FixedClock` (mốc `FixedClock.T0`); không dùng `DateTime.Now`, `Task.Delay`, dữ liệu ngẫu nhiên ảnh hưởng kết quả.

## Fake dùng chung (`Common/`)

| Lớp | Dùng khi |
|---|---|
| `IamHarness` | Đủ fake + tùy chọn mặc định để dựng mọi handler (`AccountActions()`, `SessionActions()`, `MfaActions()`…) |
| `InMemoryAccounts` | Tài khoản; `Seed(...)` tạo tài khoản mật khẩu `Password1!` |
| `InMemoryAuthentication` | Phiên, thiết bị, refresh token; `OpenSession(...)` |
| `InMemoryAuthorizationStore` | Vai trò, phân quyền; `SeedSystem`, `SeedCustom`, `Assign` |
| `FakeAuthorization` | Chỉ cho phép quyền đã `Allow(...)`; `Roles` cho quyền hiệu lực |
| `FakeLedger`, `FakeLookups`, `FakeRoleGrants` | Lệnh cấp quyền từ service khác (inbox, phát lại, cấp/thu hồi vai trò) |
| `AuthFlow` | Đăng nhập / làm mới token qua handler thật |
| `MfaFlow` | Tài khoản đã đăng nhập + các handler MFA; mã TOTP hợp lệ `123456` |
| `AssociationWorld` | Hiệp hội T1, quản trị `aa@hiephoi.vn`, vai trò `CONTENT_EDITOR` |

Fake riêng cho một handler (ví dụ reader chỉ dùng một chỗ) khai báo `private sealed class` ngay trong file test đó. Thêm tính năng cho fake dùng chung thì giữ nguyên hành vi mặc định để test cũ không đổi.

## File mẫu nên đọc trước

- `Features/Accounts/Commands/ChangePassword/ChangePasswordCommandHandlerTests.cs`: handler đơn giản.
- `Features/Authorization/Commands/PlatformTenantAccess/PlatformTenantAccessCommandHandlerTests.cs`: nhiều trạng thái, phát lại lệnh, xung đột.

## Chạy

```powershell
dotnet test services/iam-service/tests/BizConnect.IAM.UnitTests
```

## Thêm handler mới

1. Tạo thư mục test trùng đường dẫn handler, thêm `<Handler>Tests.cs`.
2. Viết ca thành công, các ca lỗi chính, ca biên.
3. Chạy `dotnet test`; build không được có cảnh báo mới.

## Chạy riêng nghiệp vụ chính

Chạy `dotnet test -c Release` để kiểm tra 114 ca trên 41 handler. Mỗi ca có nhãn `Type` gồm N (hợp lệ), A (bất thường) hoặc B (giá trị biên).

Nhãn `[Trait("Scope", "Core")]` áp dụng cho cả lớp test của một handler. Phạm vi gồm vòng đời tài khoản, phiên đăng nhập, MFA, phân quyền và nhân sự. Giữ cả lệnh nội bộ nếu lệnh trực tiếp cấp hoặc thu hồi quyền. Ba truy vấn được chọn kiểm tra quyền doanh nghiệp, quyền trong hiệp hội và giới hạn quyền được giao cho nhân sự.

Các truy vấn tra cứu, cung cấp dữ liệu cho dịch vụ khác và thao tác khởi tạo hệ thống nằm ngoài phạm vi bộ Unit Test này. Khi bổ sung ca mới, kiểm tra cả kết quả trả về và tác động lên trạng thái trong fake, nhất là khi yêu cầu bị từ chối. Thời điểm trong kịch bản lấy từ `FixedClock`. Ngày thực thi lấy từ kết quả chạy test.
