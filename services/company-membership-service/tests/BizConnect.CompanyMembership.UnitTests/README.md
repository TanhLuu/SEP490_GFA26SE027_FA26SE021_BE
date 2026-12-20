# BizConnect.CompanyMembership.UnitTests

Unit test cho tầng **Application** của Company Membership Service. Các phụ thuộc bên ngoài đều là fake trong bộ nhớ: không dùng database, mạng, file thật hay đồng hồ hệ thống. Thời gian trong kịch bản lấy từ `TestClock` / `TestData.Now`.

## Phạm vi

Chạy `dotnet test -c Release` để kiểm tra 172 ca trên 54 handler. Mỗi ca có nhãn `Type` gồm N (hợp lệ), A (bất thường) hoặc B (giá trị biên).

Các nhóm nghiệp vụ trong bộ đầy đủ:

- Đăng ký doanh nghiệp, tài liệu đăng ký và danh mục loại tài liệu.
- Quản lý hồ sơ doanh nghiệp, trạng thái hoạt động.
- Xác minh doanh nghiệp, yêu cầu thay đổi thông tin và xác minh lại.
- Đơn xin gia nhập, vòng đời hội viên và lời mời tham gia.
- Gói hội viên, mua/gia hạn/đổi/nhận/hủy giao dịch và xem trước gia hạn.
- Khuyến mãi và các ràng buộc sử dụng lại sau khi rời hiệp hội.
- Xử lý sự kiện thanh toán và đối soát giao dịch gói.
- Hạn mức quyền lợi, đăng ký quyền lợi đồng thời và câu hỏi AI Assistant.
- Duy trì kỳ hạn gói và các danh mục loại tài liệu.

Các query đọc đơn giản, tích hợp B2B/Community/Insights, đồng bộ AI context, quản trị kho tri thức AI, outbox dispatch, nhắc hạn/khuyến mãi cấu hình và các handler kỹ thuật khác không thuộc phạm vi bộ test này.

## Cấu trúc: soi gương Application

Mỗi handler được giữ có **đúng một** file test tại đường dẫn tương ứng:

```
src/BizConnect.CompanyMembership.Application/Features/Memberships/Commands/LeaveCompanyMembership/LeaveCompanyMembershipCommandHandler.cs
tests/BizConnect.CompanyMembership.UnitTests/Features/Memberships/Commands/LeaveCompanyMembership/LeaveCompanyMembershipCommandHandlerTests.cs
```

| Thư mục | Chứa gì |
|---|---|
| `Common/` | Fake, world và dữ liệu dùng chung, không chứa test |
| `Features/<Feature>/<Commands\|Queries>/<UseCase>/` | `<Handler>Tests.cs` của đúng handler đó |

## Quy ước

- **Class:** `public sealed class <Handler>Tests`, namespace trùng thư mục test.
- Mỗi lớp gắn nhãn `Scope=Core` và có XML `<summary>` nêu nghiệp vụ/rule được bảo vệ.
- **Tên test:** câu ngắn mô tả hành vi, PascalCase, không tiền tố; không ghi mã báo cáo trong source.
- `[Fact]` cho một ca; `[Theory]` + `[InlineData]` khi chỉ đổi giá trị đầu vào (biên số lượng, thời hạn, trạng thái).
- Mỗi test theo Arrange / Act / Assert; một hành vi chính mỗi test.
- Lỗi nghiệp vụ kiểm tra bằng `Expect.Failure(() => ..., "CODE", status)` kèm kiểm tra trạng thái dữ liệu không đổi khi cần.
- Không dùng `DateTime.Now`, `Task.Delay`, dữ liệu ngẫu nhiên ảnh hưởng kết quả.

## Fake dùng chung (`Common/`)

| Lớp | Dùng khi |
|---|---|
| `FakeCompanyStore` | Store in-memory có transaction rollback và tăng version khi save |
| `TestActor`, `TestData`, `TestClock` | Actor phân quyền, dữ liệu mẫu và đồng hồ cố định |
| `FakeBilling` | Hóa đơn và lời gọi hủy/đọc billing |
| `FakeDocuments` | Lưu tài liệu in-memory có kiểm tra checksum |
| `FakeMemberships`, `FakePlatformQuota`, `FakeTenantValidation` | Port hội viên, hạn mức nền tảng và trạng thái hiệp hội |
| `MembershipPurchaseWorld`, `MembershipApplicationWorld`, `MembershipCatalogWorld`, `MembershipInvitationsWorld`, `MembershipPromotionsWorld`, `MembershipAllowanceWorld`, `VerificationWorld`, `RegistrationWorld`, `CompaniesWorld` | Bộ dựng các cổng/handler cho từng nhóm feature |
| `FakeRegistrations`, `FakeVerifications`, `FakeMaintenance`, `FakeAssistant`, `FakeInvitationDelivery`, `FakeCompanyOwners` | Fake riêng cho từng port |

Fake riêng cho một handler khai báo `private sealed class` ngay trong file test đó.

## Chạy

```powershell
dotnet test services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests -c Release
dotnet test services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests -c Release --filter "Scope=Core"
```

Hai lệnh chạy cùng bộ kiểm thử.

## Thêm handler mới

1. Tạo thư mục test trùng đường dẫn handler, thêm `<Handler>Tests.cs`.
2. Thêm XML summary, nhãn `Scope` phù hợp và các ca thành công, lỗi chính, biên.
3. Chạy `dotnet test -c Release`; build không được có cảnh báo mới.
