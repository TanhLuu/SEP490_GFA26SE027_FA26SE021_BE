# Chạy Backend lần đầu sau khi clone

Dành cho **Windows, PowerShell, Development**. Thực hiện từ trên xuống; chỉ cần thiết lập một lần trên mỗi máy. Không dùng bộ khóa Development trên server.

## 1. Chuẩn bị

- Visual Studio 2022 với ASP.NET, **.NET SDK 8**, **Python 3.12**, PostgreSQL 18 đang chạy tại `localhost:5432`.
- Có lệnh `psql` trong PATH; thường nằm trong `C:\Program Files\PostgreSQL\18\bin`.
- Mở terminal tại **thư mục Backend vừa clone**, không phải `C:\Windows\System32`:

```powershell
cd E:\Project\SEP490\SEP490_GFA26SE027_FA26SE021_BE # Đổi theo máy bạn
$repo = (Get-Location).Path
$services = [ordered]@{
    'iam'='IAM'; 'platform-tenant'='PlatformTenant'
    'company-membership'='CompanyMembership'; 'community-event'='CommunityEvent'
    'b2b-networking'='B2BNetworking'; 'billing-payment'='BillingPayment'
    'notification'='Notification'; 'insights-audit'='InsightsAudit'
}
```

## 2. Database và connection string

Ví dụ dưới dùng user `postgres` cho **local**. Nhập mật khẩu PostgreSQL trên máy bạn, không phải mật khẩu tài khoản BizConnect. Nếu đã có database, giữ dữ liệu hiện có.

```powershell
$pgPassword = Read-Host 'Mật khẩu PostgreSQL của user postgres' -AsSecureString
$pgPlain = [System.Net.NetworkCredential]::new('', $pgPassword).Password
$databases = @($services.Keys | ForEach-Object { $_.Replace('-', '_') + '_db' }) + 'ai_db'
$env:PGPASSWORD = $pgPlain
try {
    foreach ($db in $databases) {
        $exists = & psql -h localhost -p 5432 -U postgres -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$db'"
        if ($LASTEXITCODE -ne 0) { throw 'Không kết nối được PostgreSQL.' }
        if ($exists -ne '1') {
            & psql -h localhost -p 5432 -U postgres -d postgres -c "CREATE DATABASE $db"
            if ($LASTEXITCODE -ne 0) { throw "Không tạo được $db" }
        }
    }
} finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }
foreach ($s in $services.GetEnumerator()) {
    $db = $s.Key.Replace('-', '_') + '_db'
    $api = "services/$($s.Key)-service/src/BizConnect.$($s.Value).API/BizConnect.$($s.Value).API.csproj"
    $connection = [System.Data.Common.DbConnectionStringBuilder]::new()
    foreach ($entry in @{Host='127.0.0.1';Port=5432;Database=$db;Username='postgres';Password=$pgPlain}.GetEnumerator()) { $connection[$entry.Key] = $entry.Value }
    @{ 'ConnectionStrings:DefaultConnection'=$connection.ConnectionString } |
        ConvertTo-Json -Compress | dotnet user-secrets set --project $api
    if ($LASTEXITCODE -ne 0) { throw "Không lưu được cấu hình $($s.Key)" }
}
$connection = $null; $pgPlain = $null; $pgPassword.Dispose()
```

Cấu hình nằm trong **user-secrets riêng từng máy**, không cần sửa/push `appsettings`. Nếu dùng user DB riêng cho mỗi service, thay `Username`/mật khẩu đúng của service đó; phải có quyền truy cập DB và áp migration.

## 3. Khóa xác thực và kết nối giữa các service

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Configure-LocalDevelopment.ps1
```

Script thiết lập RSA/JWT, trust giữa các service, MFA encryption, SMTP credential encryption và kết nối AI. Chấp nhận cửa sổ tin cậy chứng chỉ HTTPS. Script **không tạo SA, không tạo bảng, không chạy service**.

Khóa được lưu ngoài Git trong `%LOCALAPPDATA%\BizConnect\DevelopmentInfrastructure` và `%LOCALAPPDATA%\BizConnect\IAM\DevelopmentKeys`; AI dùng `ai.environment.json`. Không xóa/tạo lại khóa sau khi đã lưu SMTP password, MFA hoặc API key. User-secrets không đi theo Git.

## 4. Cài AI và áp migration hiện có

```powershell
py -3.12 -m venv services/ai-service/.venv
services/ai-service/.venv/Scripts/python.exe -m pip install -e './services/ai-service[dev]'
services/ai-service/.venv/Scripts/python.exe services/ai-service/scripts/generate_grpc.py
dotnet tool install dotnet-ef --tool-path .artifacts/ef-local --version 8.0.11
```

Nếu tool đã tồn tại thì bỏ qua lệnh install. **Dừng các service trước khi áp migration.** Lệnh dưới cập nhật schema theo repo, không reset/drop DB; không cần tạo migration mới.

```powershell
foreach ($s in $services.GetEnumerator()) {
    $base = "services/$($s.Key)-service/src/BizConnect.$($s.Value)"
    $raw = dotnet user-secrets list --json --project "$base.API/BizConnect.$($s.Value).API.csproj" | Where-Object { $_ -notmatch '^\s*//' } | Out-String
    if ($LASTEXITCODE -ne 0) { throw 'Không đọc được connection string.' }
    $env:ConnectionStrings__DefaultConnection = ($raw | ConvertFrom-Json).'ConnectionStrings:DefaultConnection'
    try {
        & ./.artifacts/ef-local/dotnet-ef.exe database update --connection $env:ConnectionStrings__DefaultConnection --project "$base.Infrastructure" --startup-project "$base.API"
        if ($LASTEXITCODE -ne 0) { throw "Migration lỗi: $($s.Key)" }
    } finally { Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue; $raw = $null }
}
dotnet run --project services/insights-audit-service/src/BizConnect.InsightsAudit.API --launch-profile https -- database-migrate
if ($LASTEXITCODE -ne 0) { throw 'Chưa khởi tạo được danh mục chỉ số Insights.' }
$aiConfig = Join-Path $env:LOCALAPPDATA 'BizConnect/DevelopmentInfrastructure/ai.environment.json'
$cfg = Get-Content $aiConfig -Raw | ConvertFrom-Json
$env:ConnectionStrings__DefaultConnection = $cfg.ConnectionStrings__DefaultConnection
Push-Location services/ai-service
try {
    & ./.venv/Scripts/python.exe -m alembic upgrade head
    if ($LASTEXITCODE -ne 0) { throw 'Migration AI lỗi.' }
} finally { Pop-Location; Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue; $cfg = $null }
```

**User DB riêng:** script bước 3 lấy login Platform để tạo URL AI. Sửa `ConnectionStrings__DefaultConnection` trong `ai.environment.json` thành `postgresql+asyncpg://ai_user:<PASSWORD_DA_URL_ENCODE>@127.0.0.1:5432/ai_db` trước khi migrate/chạy AI.

## 4b. Schema riêng theo hiệp hội

Dữ liệu của mỗi hiệp hội nằm trong **schema riêng `t_<mã hiệp hội bỏ gạch>`** trong 4 DB: `community_event_db`, `company_membership_db`, `ai_db`, `notification_db`. Không tạo DB mới cho từng hiệp hội. Các DB còn lại (b2b, billing, platform, insights) dùng bảng chung có cột `tenant_id` và RLS; `iam_db` không chia theo hiệp hội.

**Bước 3 đã bật sẵn chế độ này:** `TenantSchemas:Mode = Isolated` cho Community, Company, Notification; `AI_TENANT_SCHEMAS_MODE = Isolated` cho AI; Platform tin cậy và được bật quyền tạo schema (`PlatformIntegration:*Storage:Enabled`). Nếu máy bạn đã chạy bước 3 **trước khi** pull phần này, chạy lại bước 3 rồi restart toàn bộ service, kể cả AI. Giá trị `TenantSchemas:Mode` đã đặt sẵn trên máy (ví dụ `Shared`) được giữ nguyên.

**Schema được tạo khi nào:** không phải lúc gửi đơn đăng ký, mà khi hiệp hội được **kích hoạt** (SA duyệt → thanh toán gói nền tảng → Platform kích hoạt). Trước khi kích hoạt, Platform gọi `POST api/internal/tenant-storage/{tenantId}` tới 4 service; mỗi service tạo schema, chạy migration của schema và ghi trạng thái **READY**. Hiệp hội chỉ chuyển ACTIVE khi cả 4 nơi READY. Kích hoạt sau thanh toán cần RabbitMQ cho luồng Billing → Platform (mục 7).

**Hiệp hội đã có từ trước (tạo khi còn chế độ `Shared`):** dữ liệu đang ở schema `public`. Sau khi bật `Isolated`, chuyển dữ liệu sang schema riêng bằng lệnh `cutover` của từng service. **Sao lưu DB trước**, chạy lúc không có người thao tác, xem trước bằng `--dry-run`. Lệnh chép dữ liệu, không xóa bản trong `public`.

```powershell
foreach ($s in @(@('company-membership','CompanyMembership'), @('community-event','CommunityEvent'), @('notification','Notification'))) {
    $api = "services/$($s[0])-service/src/BizConnect.$($s[1]).API"
    dotnet run --project $api --launch-profile https -- tenant-schemas status
    dotnet run --project $api --launch-profile https -- tenant-schemas cutover --dry-run
    # Kiểm tra kết quả dry-run rồi mới chạy thật:
    # dotnet run --project $api --launch-profile https -- tenant-schemas cutover
}
# AI: nạp cấu hình AI rồi chạy cùng các lệnh (status | cutover [--dry-run] | upgrade).
$cfg = Get-Content (Join-Path $env:LOCALAPPDATA 'BizConnect/DevelopmentInfrastructure/ai.environment.json') -Raw | ConvertFrom-Json
$cfg.PSObject.Properties | ForEach-Object { Set-Item "Env:$($_.Name)" ([string]$_.Value) }
Push-Location services/ai-service
try { ./.venv/Scripts/python.exe -m app.db.tenant_storage status; ./.venv/Scripts/python.exe -m app.db.tenant_storage cutover --dry-run }
finally { Pop-Location; $cfg.PSObject.Properties | ForEach-Object { Remove-Item "Env:$($_.Name)" -ErrorAction SilentlyContinue }; $cfg = $null }
```

`tenant-schemas upgrade` áp migration mới của schema hiệp hội cho mọi hiệp hội đã READY; chạy sau khi pull có migration mới trong `AssociationMigrations` (hoặc `app/migrations_association` của AI).

**Kiểm tra:** SA mở chi tiết hiệp hội → panel **"Lưu trữ"** xem trạng thái từng service và bấm tạo lại nếu lỗi. Hoặc truy vấn sổ đăng ký, ví dụ trong `company_membership_db`:

```sql
SELECT tenant_id, schema_name, status FROM public.membership_tenant_schemas;
-- community_event_db: community_tenant_schemas; ai_db: ai_tenant_schemas; notification_db: notification_tenant_schemas
```

Bảng không tồn tại: chưa áp migration bước 4. Bảng rỗng: đang `Shared` hoặc chưa có hiệp hội ACTIVE.

## 5. Cấu hình bổ sung AI khi dùng matching/API key

Bootstrap hiện **chưa tự tạo** signer B2B → AI và khóa mã hóa API key AI. Đoạn sau bổ sung trên máy local, giữ khóa cũ; không in secret. Chạy tại Backend root sau bước 4:

<details>
<summary>Mở lệnh thiết lập AI bổ sung (chạy một lần)</summary>

```powershell
@'
import os, json, base64, subprocess, xml.etree.ElementTree as ET
from pathlib import Path
from cryptography.hazmat.primitives import serialization as ser
from cryptography.hazmat.primitives.asymmetric import rsa
root = Path(os.environ['LOCALAPPDATA'])/'BizConnect/DevelopmentInfrastructure'
config = root/'ai.environment.json'; ai = json.loads(config.read_text(encoding='utf-8-sig'))
project = Path('services/b2b-networking-service/src/BizConnect.B2BNetworking.API/BizConnect.B2BNetworking.API.csproj')
secret_id = ET.parse(project).find('.//UserSecretsId').text
secret_file = Path(os.environ['APPDATA'])/'Microsoft/UserSecrets'/secret_id/'secrets.json'
existing = json.loads(secret_file.read_text(encoding='utf-8-sig')) if secret_file.exists() else {}
private = root/'keys/b2b-ai.private.pem'; public = root/'keys/b2b-ai.public.pem'
material = existing.get('AiServiceAuthentication:PrivateKeyPem')
if material is None and private.exists(): material = private.read_text()
if material is None and public.exists(): raise SystemExit('Thiếu private key cũ; không tự đổi khóa.')
key = ser.load_pem_private_key(material.encode(), None) if material else rsa.generate_private_key(public_exponent=65537, key_size=2048)
pub = key.public_key().public_bytes(ser.Encoding.PEM, ser.PublicFormat.SubjectPublicKeyInfo).decode()
if public.exists() and public.read_text() != pub: raise SystemExit('Khóa cũ không khớp; kiểm tra trước khi tiếp tục.')
pem = key.private_bytes(ser.Encoding.PEM, ser.PrivateFormat.PKCS8, ser.NoEncryption()).decode()
if not private.exists(): private.write_text(pem)
if not public.exists(): public.write_text(pub)
kid = existing.get('AiServiceAuthentication:KeyId', 'b2b-ai-development-v1')
ring = json.loads(ai['AI_IAM_TRUSTED_KEYS_JSON'])
if any(x['kid'] == kid and Path(x['public_key_path']) != public for x in ring): raise SystemExit('Key ID trùng; không ghi đè trust.')
if not any(x['kid'] == kid for x in ring): ring.append({'kid':kid, 'public_key_path':str(public)})
ai['AI_IAM_TRUSTED_KEYS_JSON'] = json.dumps(ring)
ai['AI_ALLOWED_SERVICE_SUBJECTS'] = ','.join(dict.fromkeys(ai['AI_ALLOWED_SERVICE_SUBJECTS'].split(',')+['b2b-networking-service']))
if not ai.get('AI_CREDENTIAL_CURRENT_KEY_VERSION'):
    if ai.get('AI_CREDENTIAL_KEYS_JSON'): raise SystemExit('Cần giữ version của encryption key cũ.')
    ai['AI_CREDENTIAL_CURRENT_KEY_VERSION'] = 'development-v1'
    ai['AI_CREDENTIAL_KEYS_JSON'] = json.dumps({'development-v1':base64.b64encode(os.urandom(32)).decode()})
values = {'AiServiceAuthentication:Issuer':ai['AI_IAM_ISSUER'], 'AiServiceAuthentication:Audience':ai['AI_IAM_AUDIENCE'], 'AiServiceAuthentication:KeyId':kid, 'AiServiceAuthentication:PrivateKeyPem':pem, 'AiMatching:BaseUrl':'http://localhost:5901/', 'AiMatching:AllowedAuthority':'localhost:5901', 'AiMatching:AllowLocalHttp':'true'}
subprocess.run(['dotnet','user-secrets','set','--project',str(project)],input=json.dumps(values),text=True,stdout=subprocess.DEVNULL,check=True)
config.write_text(json.dumps(ai,indent=2))
print('AI local configuration saved; no secrets printed.')
'@ | services/ai-service/.venv/Scripts/python.exe -
```

</details>

## 6. Tạo SA và chạy Backend

Tạo SA lần đầu theo [SUPER-ADMIN-BOOTSTRAP.md — bước 2](SUPER-ADMIN-BOOTSTRAP.md#2-tạo-super-admin-đầu-tiên). Bạn nhập email/mật khẩu tại terminal. Lần login đầu phải đổi mật khẩu và thiết lập MFA. **Không chạy seed để tạo SA.**

Trong Visual Studio: mở từng `.sln`, chọn project API làm Startup Project, profile **https**, environment **Development**. Hoặc mỗi terminal chạy một lệnh:

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service IAM
# Đổi IAM thành PlatformTenant, CompanyMembership, CommunityEvent, B2BNetworking,
# BillingPayment, Notification, InsightsAudit, Gateway để chạy các service còn lại.
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Ai.ps1
```

Chạy IAM trước, tiếp theo các service nghiệp vụ/AI, rồi Gateway. **Không chạy thêm instance bằng terminal khi service đó đã chạy trong VS.**

| Service | HTTPS | HTTP | Database |
|---|---:|---:|---|
| Gateway | 5000 | 5001 | — |
| IAM | 5100 | 5101 | iam_db |
| PlatformTenant | 5200 | 5201 | platform_tenant_db |
| CompanyMembership | 5300 | 5301 | company_membership_db |
| CommunityEvent | 5400 | 5401 | community_event_db |
| B2BNetworking | 5500 | 5501 | b2b_networking_db |
| BillingPayment | 5600 | 5601 | billing_payment_db |
| Notification | 5700 | 5701 | notification_db |
| InsightsAudit | 5800 | 5801 | insights_audit_db |
| AI | gRPC 5900, HTTP Development | API 5901 | ai_db |

## 7. Thiết lập nghiệp vụ và lỗi thường gặp

- **Email:** SA cấu hình SMTP global, kích hoạt SMTP và mẫu/phiên bản email cần dùng. Khóa encryption có rồi không có nghĩa SMTP đã được cấu hình.
- **AI:** SA thêm provider/model, kiểm tra kết nối và gán vào gói. Ollama local thường dùng `http://localhost:11434/v1`; Docker phải publish port 11434.
- **Thanh toán:** cấu hình kênh/tài khoản nhận tiền tương ứng; không có cấu hình thì chưa thực hiện được thanh toán thật.
- **RabbitMQ:** không bắt buộc để khởi động mặc định. Muốn luồng Billing phát event → Company nhận event hoạt động đầy đủ, cấu hình section `RabbitMQ` ở hai service, tài khoản riêng/vhost, `Company: RabbitMQ:BillingPublisherUser` đúng user của Billing, và bật `Billing: Workers:Outbox:Enabled`. Không dùng `guest`.

| Lỗi | Cách xử lý |
|---|---|
| RSA/public key thiếu, MFA/SMTP encryption unavailable | Chạy lại bước 3, đúng Development, rồi restart service. Không xóa khóa cũ. |
| `password authentication failed` | Sai login DB/user-secrets trên máy này; kiểm tra bước 2. |
| `relation ... does not exist` | Áp migration bước 4 vào đúng DB. |
| `address already in use` | Stop instance cũ của đúng service; không đổi port ngẫu nhiên. |
| AI admin 503 / matching chưa cấu hình | AI đã chạy bằng `Start-Ai.ps1`, migration đã áp; matching cần bước 5. |
| Service chạy nhưng dependency 503 | Kiểm tra service đích đã chạy, HTTPS certificate và host/port ở bảng trên. |
| Tạo hiệp hội mới nhưng không có schema `t_...` | Hiệp hội chưa ACTIVE (chờ SA duyệt/thanh toán), hoặc máy còn chế độ `Shared`; xem mục 4b, chạy lại bước 3 và restart. |
| `503 TENANT_STORAGE_UNAVAILABLE` sau khi bật `Isolated` | Hiệp hội cũ chưa chuyển dữ liệu; chạy `tenant-schemas cutover` (mục 4b) hoặc bấm tạo lại ở panel "Lưu trữ". |

Kiểm tra `/health/ready` trên từng service (AI: `http://localhost:5901/health/ready`). `200` xác nhận readiness theo các dependency được service kiểm tra, không thay cho test toàn bộ luồng nghiệp vụ. Chỉ dùng `/health` chưa đủ xác nhận DB sẵn sàng.
