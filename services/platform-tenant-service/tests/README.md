# Chạy test Platform Tenant

Test có truy cập DB dùng PostgreSQL, cùng loại với môi trường chạy thật. Không còn SQLite hoặc cú pháp SQL giả lập.

- Database `platform_tenant_db_test` phải có sẵn. Tài khoản test cần quyền tạo schema trong database này.
- Mỗi test dùng schema ngẫu nhiên `ptfix5_<guid>`, rồi tự xóa đúng schema đó khi kết thúc.
- Factory API tạo bảng theo model PostgreSQL để từng kịch bản tự tạo dữ liệu. Test migration chạy chuỗi migration thật riêng, gồm dữ liệu danh mục của migration.
- Không có connection string: các test cần PostgreSQL được đánh dấu bỏ qua, không được coi là đã đạt.
- Connection string trỏ DB khác bị chặn trước khi kết nối. Không dùng thông tin DB production.

Từ thư mục gốc BE, chạy PowerShell:

```powershell
$platformTestConnection = Read-Host 'Connection string của platform_tenant_db_test' -AsSecureString
$previousPlatformTestConnection = $env:ConnectionStrings__DefaultConnection
try {
    $env:ConnectionStrings__DefaultConnection = [System.Net.NetworkCredential]::new('', $platformTestConnection).Password
    dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests -c Release
} finally {
    $env:ConnectionStrings__DefaultConnection = $previousPlatformTestConnection
    $platformTestConnection.Dispose()
}
```

Không nhập credential vào file source hoặc commit connection string. Test host tắt worker nền; các biên IAM/Billing dùng fake, không tạo thanh toán thật.
