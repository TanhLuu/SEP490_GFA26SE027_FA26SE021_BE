# Nâng cấp Support đơn giản

Luồng và API: [support-simple-flow](../contracts/api/support-simple-flow.md).

Sau khi cập nhật BE, Web và Mobile, dừng **Platform Tenant** và **IAM**, sao lưu `platform_tenant_db` và `iam_db`, rồi áp migration mới `20261026145800_SimplifySupportWorkflow`.

PowerShell tại gốc BE, dùng EF tool đã cài theo tài liệu cấu hình local:

```powershell
$api = 'services/platform-tenant-service/src/BizConnect.PlatformTenant.API'
$infra = 'services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure'
$raw = dotnet user-secrets list --json --project $api | Where-Object { $_ -notmatch '^\s*//' } | Out-String
if ($LASTEXITCODE -ne 0) { throw 'Không đọc được cấu hình Platform Tenant.' }
$connection = ($raw | ConvertFrom-Json).'ConnectionStrings:DefaultConnection'
if ([string]::IsNullOrWhiteSpace($connection)) { throw 'Thiếu connection string Platform Tenant.' }
$env:ConnectionStrings__DefaultConnection = $connection
try {
    & ./.artifacts/ef-local/dotnet-ef.exe database update --project $infra --startup-project $infra --configuration MigrationSupport
    if ($LASTEXITCODE -ne 0) { throw 'Migration Support bị lỗi.' }
} finally {
    Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue
    $raw = $null
    $connection = $null
}
```

Không reset DB hoặc seed lại. Migration giữ các yêu cầu, lịch sử và ảnh; chuyển dữ liệu phân loại/cấp quyền/đóng cũ vào lịch sử trước khi bỏ cột và bảng. Không cần chạy tenant-schemas upgrade vì Support nằm trong DB Platform Tenant dùng chung. Bản migration cũ giữ nguyên trong Git.

Khởi động lại Platform Tenant, IAM và chạy FE bằng mã mới. IAM tự gỡ quyền TENANT_SUPPORT_CANCEL cùng các mapping cũ khi seed catalog, giữ các quyền khác. Xem ba trạng thái: Chờ xử lý, Đang xử lý, Đã giải quyết. Người gửi có thể mở lại bằng Vẫn cần hỗ trợ; không còn tự đóng hoặc hạn xác nhận.

Down bị chặn để tránh dựng lại dữ liệu/quyền không chính xác. Nếu cần quay lại phiên bản cũ, khôi phục bản sao lưu trước nâng cấp cùng mã nguồn tương ứng.
