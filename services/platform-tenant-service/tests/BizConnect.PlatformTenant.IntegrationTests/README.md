# BizConnect.PlatformTenant.IntegrationTests

Bộ kiểm thử cho hành vi hiện có trong service. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Yêu cầu và chạy

Cần .NET 8 SDK và Docker Engine chạy Linux containers. Testcontainers tự tạo PostgreSQL riêng từ pgvector/pgvector:pg18, port ngẫu nhiên và role integration_app NOSUPERUSER NOBYPASSRLS. Không cần demo data hoặc hệ thống Compose đang chạy.

Từ root backend:

```powershell
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln -c Release
```

Chỉ chạy project integration và lưu kết quả:

```powershell
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/BizConnect.PlatformTenant.IntegrationTests.csproj -c Release --logger "trx;LogFileName=platform-tenant-service.trx"
```

## Phạm vi thật và giả

Giữ JwtBearer và IamUserClient thật; fake HTTP IAM trả role/permission đúng tenant. Biên provision storage các service khác là fake có ghi nhận lời gọi. Dùng handler payment/provision thật và kiểm tra DB/outbox. Code yêu cầu cả TENANT_SUPPORT_READ và TENANT_SUPPORT_CREATE để reply/resolve; khác mô tả READ đơn lẻ. Trigger append-only luôn bật khi ứng dụng chạy; fixture chỉ dùng session_replication_role=replica ở kết nối admin container khi dọn dữ liệu.

Mỗi collection có container riêng; test trong cùng collection chạy tuần tự và dọn dữ liệu trước mỗi ca. Mỗi host/fake được tạo lại cho ca đó. Các project có thể chạy song song vì không dùng port cố định hay tài nguyên chung ngoài Docker. Fixture chỉ dọn container do nó tạo.

## Các ca

- StaffWithSupportPermissions_CanReplyAndResolve: staff có READ + CREATE trả lời/đóng support; kiểm tra messages và status trong SQL.
- StaffWithoutSupportRead_CannotReply: thiếu READ bị từ chối.
- SupportReadAlone_DoesNotGrantReplyPermission: READ đơn lẻ chưa đủ quyền trả lời.
- SuperAdmin_CannotUseAssociationSupportApi: SA bị chặn ở API support hiệp hội.
- DuplicateSubdomain_IsRejectedWithoutChange: subdomain trùng không thay dữ liệu.
- ReservedSubdomain_IsRejected: subdomain thuộc danh sách reserved bị chặn.
- InitialPlanWithoutApprovedLegalDossier_IsRejected: trả LEGAL_VERIFICATION_REQUIRED.
- VerifiedPayment_ProvisionsStorageBeforeActivatingTenant: payment đưa tenant sang PROVISIONING; storage được gọi trước ACTIVE và activation outbox.

## Thêm ca

Đặt test hành vi dưới Features/<Feature>. Dùng collection/fixture hiện có, seed dữ liệu hợp lệ theo migration và luật handler; gửi request qua WebApplicationFactory hoặc mediator cho bước worker. Đọc lại trạng thái bằng scope mới/AsNoTracking hoặc SQL để kiểm tra side effects. Fake chỉ biên service ngoài. Nếu phát hiện bug product, giữ code test, ghi Skip và mô tả expected/actual; không sửa product trong bộ test này.
