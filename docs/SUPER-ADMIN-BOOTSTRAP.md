# Hướng dẫn chạy lần đầu và tạo Super Admin

Hướng dẫn dành cho local Development trên Windows/PowerShell. Tạo Super Admin (SA)
bằng lệnh quản trị một lần; chạy IAM bình thường không tự tạo SA.

## 1. Chuẩn bị

- Có .NET SDK 8 và Node.js/npm phù hợp với repo Web.
- PostgreSQL local đang chạy tại `localhost:5432`.
- `iam_db` đã tồn tại và có schema/migration hiện tại của IAM.
- IAM đã có `ConnectionStrings:DefaultConnection` trỏ đúng `iam_db` trong cấu hình
  Development hoặc user-secrets. User-secrets là cấu hình riêng từng máy, không đi theo Git.
- Dừng IAM đang chạy trong Visual Studio trước khi build/bootstrap để tránh khóa file.

Trên máy vừa được dọn dữ liệu, schema và lịch sử migration đã được giữ lại;
không cần tạo lại database hoặc chạy lại migration chỉ để tạo SA. Các tài khoản cũ
đã bị xóa. Máy mới vẫn phải chuẩn bị database/schema/config của chính máy đó.

Mở PowerShell tại Backend root:

```powershell
cd E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE
dotnet --version
```

Nếu chưa có chứng chỉ HTTPS Development được tin cậy:

```powershell
dotnet dev-certs https --trust
```

## 2. Tạo Super Admin đầu tiên

Copy toàn bộ đoạn sau vào PowerShell tại Backend root. Nhập email của bạn, tên hiển
thị và mật khẩu tạm mạnh, duy nhất khi được hỏi. Mật khẩu được nhập ẩn và không đưa
vào command arguments hoặc file source.

Policy mặc định: **10–128 ký tự**, có chữ hoa ASCII, chữ thường ASCII, chữ số và
ký tự đặc biệt không phải khoảng trắng. Không dùng lại mật khẩu cá nhân.

```powershell
$iamApiProject = 'services/iam-service/src/BizConnect.IAM.API/BizConnect.IAM.API.csproj'
$operatorEmail = Read-Host 'Email Super Admin'
$operatorName = Read-Host 'Tên hiển thị'
$operatorPassword = Read-Host 'Mật khẩu tạm mạnh, duy nhất' -AsSecureString
$previousAspnetEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousDotnetEnvironment = $env:DOTNET_ENVIRONMENT

try {
    $bootstrapValues = @{
        'BootstrapSuperAdmin:Enabled' = 'true'
        'BootstrapSuperAdmin:Email' = $operatorEmail
        'BootstrapSuperAdmin:DisplayName' = $operatorName
        'BootstrapSuperAdmin:InitialPassword' = [System.Net.NetworkCredential]::new('', $operatorPassword).Password
    }
    $bootstrapValues | ConvertTo-Json -Compress | dotnet user-secrets set --project $iamApiProject
    if ($LASTEXITCODE -ne 0) { throw 'Không lưu được bootstrap secrets.' }
    $bootstrapValues = $null

    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:DOTNET_ENVIRONMENT = 'Development'
    dotnet run --project $iamApiProject -c Release --no-launch-profile -- --bootstrap-super-admin
    if ($LASTEXITCODE -ne 0) { throw 'Bootstrap chưa thành công. Xem mục xử lý lỗi bên dưới.' }
} finally {
    $bootstrapValues = $null
    $operatorPassword.Dispose()
    Remove-Variable operatorPassword -ErrorAction SilentlyContinue

    dotnet user-secrets set 'BootstrapSuperAdmin:Enabled' 'false' --project $iamApiProject
    dotnet user-secrets remove 'BootstrapSuperAdmin:InitialPassword' --project $iamApiProject
    dotnet user-secrets remove 'BootstrapSuperAdmin:Email' --project $iamApiProject
    dotnet user-secrets remove 'BootstrapSuperAdmin:DisplayName' --project $iamApiProject

    $env:ASPNETCORE_ENVIRONMENT = $previousAspnetEnvironment
    $env:DOTNET_ENVIRONMENT = $previousDotnetEnvironment
}
```

Tạo mới thành công sẽ có dòng:

```text
SUPER_ADMIN created. Change the initial password at login and complete MFA. Remove bootstrap secrets and disable bootstrap now.
```

Nếu báo `SUPER_ADMIN already exists`, hệ thống không tạo thêm account và không đổi
mật khẩu account hiện có. Dùng tài khoản đã tạo; không xóa DB để chạy lại bootstrap.

Bootstrap tự tạo danh mục role/permission chuẩn và tài khoản role `SUPER_ADMIN`,
scope `PLATFORM`. Lệnh không mở port, không chạy worker/demo seed, không gửi email
và không tự chạy migration. Mật khẩu tạm chính là mật khẩu bạn vừa nhập.

`finally` tắt bootstrap và gỡ secret kể cả khi lệnh thất bại. Nếu đóng/kill PowerShell
đột ngột, chạy lại bốn lệnh `dotnet user-secrets` trong phần dọn dẹp. User-secrets
không mã hóa trên đĩa; chỉ dùng Development và bảo vệ tài khoản Windows.

## 3. Khởi động IAM, Gateway và Web

Mở **hai terminal riêng**, đều tại Backend root; mỗi lệnh giữ terminal tiếp tục chạy.
Nếu dùng Visual Studio, chọn profile `https` tương ứng và không chạy thêm instance
bằng terminal trên cùng port.

Terminal IAM:

```powershell
dotnet run --project services/iam-service/src/BizConnect.IAM.API/BizConnect.IAM.API.csproj -c Release --launch-profile https
```

Terminal Gateway:

```powershell
dotnet run --project gateway/src/BizConnect.Gateway/BizConnect.Gateway.csproj -c Release --launch-profile https
```

Terminal Web:

```powershell
cd E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_FE_WEB
npm ci
npm run dev
```

`npm ci` dùng khi cài lần đầu hoặc đồng bộ dependencies theo lockfile. Mở đúng URL
Vite in trong terminal, thường là `http://localhost:5173`; port bận thì URL có thể khác.

| Thành phần | HTTPS | HTTP |
| --- | --- | --- |
| IAM | 5100 | 5101 |
| Gateway | 5000 | 5001 |

Vite mặc định proxy API sang `https://localhost:5000`. Nếu có override trong
`.env.local`, kiểm tra `VITE_DEV_GATEWAY_PROXY_TARGET` trỏ đúng Gateway local.

IAM/Gateway/Web phục vụ luồng đăng nhập. Để dùng các màn quản trị, chạy thêm service
phụ trách: Platform cho hiệp hội/gói, Company cho doanh nghiệp, Notification cho email,
Insights cho báo cáo, Billing cho thanh toán và AI cho quản trị AI.
Không chạy đồng thời hai instance của cùng một service.

## 4. Đăng nhập lần đầu

1. Trên Web, nhập email và mật khẩu tạm đã chọn ở bước 2.
2. Tại màn **Đổi mật khẩu lần đầu**, đặt mật khẩu mới khác mật khẩu tạm.
3. Đăng nhập lại bằng mật khẩu mới.
4. Thiết lập MFA: quét QR bằng ứng dụng xác thực như Microsoft Authenticator hoặc
   Google Authenticator, rồi nhập mã TOTP từ ứng dụng.
5. Lưu các mã khôi phục ở nơi riêng tư và xác nhận theo màn hình Web.
6. Hoàn tất đăng nhập vào khu vực Super Admin.

Mã MFA lấy từ ứng dụng xác thực, không phải email. Bootstrap không gửi email chứa
mật khẩu. Phiên đổi mật khẩu/MFA hết hạn thì đăng nhập lại để bắt đầu phiên mới.

## 5. Cấu hình sau khi dọn dữ liệu

Sau lần dọn local, các cấu hình lưu trong DB và dữ liệu nghiệp vụ đã bị xóa.
Đăng nhập SA rồi cấu hình lại những phần cần dùng:

- SMTP global, mẫu email và phiên bản email đang hoạt động nếu cần gửi email.
- Gói dịch vụ, quyền lợi/hạn mức và danh sách model AI theo gói.
- AI provider/model nếu cần sử dụng AI.
- Hiệp hội và tài khoản quản trị hiệp hội qua chức năng tạo hiệp hội của SA.

Danh mục hệ thống bắt buộc có thể được seed lại bởi startup/bootstrap hiện có;
đây không phải dữ liệu nghiệp vụ demo. Demo seed local đã được tắt qua user-secrets
cho IAM, Notification và Billing trong lần dọn máy này; AI mặc định tắt demo seed.
Máy mới cần kiểm tra riêng các cờ seed, không giả định có user-secrets giống máy này.

## 6. Xử lý lỗi thường gặp

| Thông báo/tình huống | Kiểm tra |
| --- | --- |
| `Bootstrap disabled` | Chạy đủ block bước 2; kiểm tra biến môi trường `BootstrapSuperAdmin__Enabled` có ghi đè user-secrets không. |
| `Bootstrap refused or failed` | Connection string, PostgreSQL, schema/migration IAM, password policy, email trùng hoặc assignment SA đã tồn tại. Không gửi password/token khi nhờ kiểm tra. |
| `ConnectionStrings:DefaultConnection must be configured` | IAM chạy đúng Development và có connection string trên máy này. |
| `relation ... does not exist` | Database thiếu schema; áp dụng migration hiện có trước. Bootstrap không tạo schema. |
| Port đã được sử dụng | Stop instance cũ của đúng service rồi chạy lại; không đổi port ngẫu nhiên. |
| Web gọi API lỗi kết nối | IAM/Gateway đã chạy, profile HTTPS/certificate và proxy Web trỏ đúng Gateway. |
| Tạo SA xong nhưng không nhận email | Bootstrap không gửi email; dùng mật khẩu tạm đã nhập ở bước 2. |

Có assignment SA lịch sử nhưng không còn hợp lệ: bootstrap từ chối; cần recovery
do operator xử lý. Không tự nâng quyền account khác hoặc ghi role/password bằng SQL.

## 7. Super Admin mất cả điện thoại và mã khôi phục

Không có nút trên Web cho trường hợp này. Người có quyền vào máy chủ chạy lệnh sau.

Trên VPS, khi `iam-service` đang chạy:

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
read -r -p 'Email Super Admin: ' SA_EMAIL
docker compose exec iam-service bash /run/demo-config/run dotnet BizConnect.IAM.API.dll --reset-super-admin-mfa "$SA_EMAIL"
```

Trên máy local, mở PowerShell tại Backend root:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project services/iam-service/src/BizConnect.IAM.API/BizConnect.IAM.API.csproj -c Release --no-launch-profile -- --reset-super-admin-mfa (Read-Host 'Email Super Admin')
```

Lệnh gỡ MFA cũ và đăng xuất mọi thiết bị. Mật khẩu **giữ nguyên**. Lệnh được ghi vào nhật ký kiểm toán.
Đăng nhập lại ngay bằng mật khẩu hiện tại, quét mã QR mới và lưu mã khôi phục mới.

| Kết quả | Ý nghĩa |
| --- | --- |
| `MFA removed and every session ended...` | Thành công. |
| `SUPER_ADMIN_NOT_FOUND` | Email không phải của Super Admin. |
| `MFA_NOT_ENABLED` | Tài khoản chưa có MFA; cứ đăng nhập bình thường. |
| `ACCOUNT_NOT_ELIGIBLE` | Tài khoản bị khóa hoặc chưa xác minh email. |

Quên cả mật khẩu: chạy lệnh này rồi dùng "Quên mật khẩu" trên Web.

## Ghi chú triển khai

- Ba SYSTEM roles vẫn là `SUPER_ADMIN`, `ASSOCIATION_ADMIN`, `BUSINESS_OWNER`.
- Password được hash bằng Identity PBKDF2 V3 hiện có, mặc định 210.000 iterations;
  không lưu plaintext trong DB.
- Account mới có `MustChangePassword=true`; chưa cấp token quản trị trước khi hoàn
  tất đổi mật khẩu và MFA.
- `POST /api/auth/initial-password` nhận `{challengeToken,newPassword}`, trả `204`
  khi đổi thành công. Web xử lý challenge trong luồng đăng nhập.
- Bootstrap chỉ tạo SA đầu tiên, không phải chức năng thêm nhiều SA hoặc mời staff.
- Production dùng secret manager và môi trường Production, không dùng user-secrets
  hay bật Development. Cấp đúng `BootstrapSuperAdmin:Enabled`, `Email`, `DisplayName`,
  `InitialPassword`, chạy command rồi tắt/gỡ secret ngay.
- Hướng dẫn này không thực thi bootstrap, không tạo tài khoản và không dọn dữ liệu.
