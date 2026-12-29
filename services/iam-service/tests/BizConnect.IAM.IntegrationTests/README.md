# BizConnect.IAM.IntegrationTests

Bộ kiểm thử cho hành vi hiện có trong service. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Yêu cầu và chạy

Cần .NET 8 SDK và Docker Engine chạy Linux containers. Testcontainers tự tạo PostgreSQL riêng từ pgvector/pgvector:pg18, port ngẫu nhiên và role integration_app NOSUPERUSER NOBYPASSRLS. Không cần demo data hoặc hệ thống Compose đang chạy.

Từ root backend:

```powershell
dotnet test services/iam-service/BizConnect.IAM.sln -c Release
```

Chỉ chạy project integration và lưu kết quả:

```powershell
dotnet test services/iam-service/tests/BizConnect.IAM.IntegrationTests/BizConnect.IAM.IntegrationTests.csproj -c Release --logger "trx;LogFileName=iam-service.trx"
```

## Phạm vi thật và giả

JWT/session/password verifier, authentication/authorization, MediatR, EF Core và migration đều thật. RSA tạo trong bộ test; clock có thể tiến 15 phút. Query hỗ trợ dùng machine JWT ký bằng khóa test. Các client gửi email và biên service ngoài được thay bằng fixture; không gọi SMTP live.

Mỗi collection có container riêng; test trong cùng collection chạy tuần tự và dọn dữ liệu trước mỗi ca. Mỗi host/fake được tạo lại cho ca đó. Các project có thể chạy song song vì không dùng port cố định hay tài nguyên chung ngoài Docker. Fixture chỉ dọn container do nó tạo.

## Các ca

- FiveWrongPasswords_PersistLockout_AndUnlockAfterFifteenMinutes: sai mật khẩu 5 lần lưu lockout; mật khẩu đúng vẫn bị chặn; sau 15 phút đăng nhập được.
- UnverifiedEmail_IsRejectedWithoutSession: trả EMAIL_VERIFICATION_REQUIRED, không tạo session.
- AdministrationAccount_IsRefusedOnBusinessMobileBeforeMfa: trả WEB_ONLY_ACCOUNT trước MFA/session.
- CustomStaff_ReceivesEnrollmentChallengeWithoutRefreshToken: trả MFA_ENROLLMENT_REQUIRED và pending session; không cấp refresh token.
- ReusedRefreshToken_RevokesSessionAndDescendants: replay revoke token chain/session; bearer thật từ chối access token con.
- SupportRecipients_IncludeAdminAndAuthorizedStaff_ExcludeForeignOrUnprivilegedStaff: AA và staff có TENANT_SUPPORT_READ được nhận; loại staff thiếu quyền/tenant khác.

## Thêm ca

Đặt test hành vi dưới Features/<Feature>. Dùng collection/fixture hiện có, seed dữ liệu hợp lệ theo migration và luật handler; gửi request qua WebApplicationFactory hoặc mediator cho bước worker. Đọc lại trạng thái bằng scope mới/AsNoTracking hoặc SQL để kiểm tra side effects. Fake chỉ biên service ngoài. Nếu phát hiện bug product, giữ code test, ghi Skip và mô tả expected/actual; không sửa product trong bộ test này.
