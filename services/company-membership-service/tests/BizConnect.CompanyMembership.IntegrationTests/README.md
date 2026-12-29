# BizConnect.CompanyMembership.IntegrationTests

Bộ test kiểm tra HTTP pipeline, dữ liệu PostgreSQL theo schema hiệp hội, quyền truy cập và quy tắc mua gói/rút đơn. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Môi trường và lệnh chạy

Cần .NET 8 SDK và Docker Engine hỗ trợ Linux containers. Testcontainers tạo PostgreSQL riêng từ image `pgvector/pgvector:pg18`, áp dụng migration và provision schema `t_<tenantId>` thật. Không sử dụng database dev.

```powershell
dotnet test services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/BizConnect.CompanyMembership.IntegrationTests.csproj -c Release --logger "trx;LogFileName=company-integration.trx"
```

## Phạm vi thật và giả

| Thành phần | Cách kiểm chứng |
|---|---|
| HTTP, middleware, authentication handler, BusinessActor, MediatR và EF Core | Pipeline ứng dụng thật qua WebApplicationFactory. |
| PostgreSQL, migration và tenant schema | Database riêng; provisioner và schema registry thật. |
| IAM | Fake account/scope lookup chỉ cấp role cho đúng loại scope và đúng tenant/company đã đăng ký. |
| Platform tenant state và quota | Fake các biên service ngoài. |
| Billing | Fake invoice client; đếm số lần tạo hóa đơn để kiểm tra guard và replay. |
| Worker nền, RabbitMQ và Redis | Không chạy trong test host; giữ database startup và system seed startup. |

## Các nhóm kiểm thử

- **TenantSchemaIsolationTests — 2 ca:** hai tenant thấy đúng danh sách riêng; admin A bị từ chối khi yêu cầu danh sách B.
- **PackagePurchaseRuleTests — 3 ca:** chặn mua khi có purchase PENDING; chặn khi đã trả trước kỳ tương lai; cùng ClientRequestId dùng lại purchase và invoice.
- **StaffAuthorizationTests — 2 ca:** staff CUSTOM không được duyệt; admin A không được duyệt đơn thuộc tenant B.
- **ApplicationWithdrawTests — 4 ca:** rút đơn SUBMITTED; từ chối owner công ty khác; từ chối version cũ; từ chối đơn APPROVED.

Các ca bị từ chối kiểm tra mã lỗi JSON chính xác và trạng thái database sau request. Ca mua gói replay giữ purchase PENDING, không gia hạn hội viên khi chưa có bằng chứng thanh toán, và chỉ tạo một invoice qua fake Billing.

## Thêm test

Kế thừa `CompanyMembershipTestBase`. Collection dùng chung container và chạy tuần tự. Provision tenant trước khi seed bảng hiệp hội, đăng ký account bằng `TestIamIdentity`, rồi gửi request qua `Client`. Đọc lại bằng service scope mới trong `TenantData.ForTenant(...)`.

Test schema isolation kiểm tra routing dữ liệu theo schema và quyền scope; không thay thế kiểm thử RLS trực tiếp bằng role không có quyền bỏ qua RLS. Các kết nối IAM/Platform/Billing thật và luồng giao nhận RabbitMQ giữa service cần bộ test riêng.
