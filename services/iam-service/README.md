# IAM Service

[Hướng dẫn test login và MFA bằng Swagger](docs/IAM-SWAGGER-RUNBOOK.md).

- Responsibility: Identity, authentication, sessions, MFA, roles, permissions and scoped authorization.
- Database: `iam_db` (exclusive ownership).
- Technology: .NET 8, ASP.NET Core controllers, EF Core 8, PostgreSQL 18.
- Status: Implemented, including transport-neutral Outbox/Inbox and operational hardening. The [testing report source](docs/testing/IAM-TEST-REPORT-SOURCE.md) records validation; [integration and operations](#integration-and-operations) describes transport limitations.

## Layers

Domain contains domain code only, with no framework dependencies.
Application references Domain. Infrastructure references Application and Domain.
API composes Application and Infrastructure.
UnitTests reference Domain and Application; IntegrationTests reference API and Infrastructure.
No project or database dependencies on other services are permitted.

## Local commands

Run from this service directory:

```powershell
dotnet restore BizConnect.IAM.sln
dotnet build BizConnect.IAM.sln --no-restore
# Set IAM_TEST_DB_CONNECTION before running the full suite (see below).
dotnet test BizConnect.IAM.sln --no-build
dotnet run --project src/BizConnect.IAM.API --launch-profile BizConnect.IAM.API
```

Endpoints: `/health`, `/api/system/info`, and `/swagger` (Development only).
The health endpoint is a process liveness check and does not check PostgreSQL.
The full test suite requires real PostgreSQL. Health/system, domain and offline model tests do not.
Configure the connection, RSA keys and MFA encryption key before starting the API (see below).
Set `ConnectionStrings__DefaultConnection` through environment variables or a secret store.
No startup database creation or migrations run. HTTPS redirection is opt-in via
`HttpsRedirection__Enabled=true` when TLS is configured.

## Local Development

Profile `https` trong `Properties/launchSettings.json` chạy Development với các URL cố định:

| Mục đích | URL |
| --- | --- |
| Direct API / debug backend | https://localhost:5100 |
| Swagger | https://localhost:5100/swagger/index.html |
| HTTPS local / Gateway downstream | https://localhost:5100 |
| Gateway cho Web/Mobile | http://localhost:5001/iam |
| Docker host IAM (Compose) | http://localhost:5101 |
| Docker internal IAM | http://iam-service:8080 |

Visual Studio mở `https://localhost:5100/swagger/index.html` khi F5 với profile này. OpenAPI JSON: `https://localhost:5100/swagger/v1/swagger.json`. HTTPS dùng ASP.NET Core development certificate mặc định; nếu máy chưa trust, chạy `dotnet dev-certs https --trust`. Không export/commit certificate hoặc private key. Kiểm tra `GET https://localhost:5100/health` và `GET https://localhost:5100/api/system/info`.

Gateway local dùng `DownstreamScheme=https`, target `localhost:5100`; public route `/iam/{everything}` không đổi. Compose ghi đè scheme thành HTTP và target thành `iam-service:8080`, port publish giữ `5101:8080`. Chạy IAM local hoặc Docker từng mode một vì cùng dùng host port5100. FE dùng Gateway; direct IAM dành cho backend development/debugging. `GlobalConfiguration:BaseUrl` mô tả URL Gateway; lệnh chạy Gateway phải bind `--urls http://localhost:5001`.

`Jwt:Issuer` Development là `https://localhost:5100`, một định danh để ký/validate token, không phải cấu hình listener hoặc target Gateway. Đổi issuer local làm token phát hành với issuer cũ không còn hợp lệ; login lại. Environment/user-secrets có thể override issuer, cần dùng cùng giá trị cho bên ký và validate.

## Shared Development SUPER_ADMIN

Chỉ dùng cho **local development / team demo**, đúng credential demo được yêu cầu trong task:

- Email: `tienanhhaha@gmail.com`
- Password lần seed đầu: `Admin@123`
- Display name: `BizConnect Development Super Admin`
- Environment: **Development only**. **DO NOT USE THESE CREDENTIALS IN STAGING OR PRODUCTION.**

`appsettings.Development.json` bật `DevelopmentSuperAdmin:Enabled=true`. Startup chạy canonical authorization seeder, secure `BootstrapSuperAdmin`, rồi `DevelopmentSuperAdminStartup`. Startup và seeder đều kiểm tra `IHostEnvironment.IsDevelopment()` trước khi truy cập database. Production/Staging/Testing không seed dù flag bật. Test fixture mặc định tắt flag; focused tests chủ động bật riêng. Có thể tắt ở máy local bằng `DevelopmentSuperAdmin__Enabled=false`.

Lần đầu tạo account BOOTSTRAP, ACTIVE, email verified, AccountSecurityState và PasswordCredential; trusted grant service cấp SYSTEM `SUPER_ADMIN`, PLATFORM/NULL, ACTIVE, nguồn BOOTSTRAP. Account graph và grant dùng cùng transaction dưới RBAC advisory lock; không tạo verification token, TOTP secret hoặc migration. AccountId/GrantSourceId cố định trong cột sẵn có nhận diện nguồn seed. Email có sẵn từ nguồn khác hoặc graph không hợp lệ gây startup conflict; không tự nâng/khôi phục quyền.

Exception 9 ký tự chỉ nằm trong **initial adaptive hash Development** tạo bằng `AccountPasswordHasher` (Identity PBKDF2 V3, 210,000 iterations). Seeder chỉ lưu hash, không có plaintext password trong runtime config/source seeder. Policy canonical vẫn tối thiểu 10 ký tự cho register, change/reset-password và secure bootstrap; login vốn kiểm chứng hash, không áp lại policy tạo mật khẩu. Authentication code không đổi.

Account ở lại `iam_db` khi dừng API. Restart không tạo duplicate, không ghi lại credential/stamp/MFA/sessions. Nếu đổi password, dùng password mới; seed không reset về credential demo ban đầu. Database Development đã seed không được tái sử dụng cho Staging/Production: guard ngăn tạo mới, không xóa account có sẵn. Secure `BootstrapSuperAdmin` vẫn là cơ chế thật cho môi trường triển khai.

MFA vẫn bắt buộc: login đầu trả `MFA_ENROLLMENT_REQUIRED` và challenge; challenge không phải privileged Bearer. Gọi `/api/auth/mfa/enroll/totp/setup` với `challengeToken`, thêm TOTP vào authenticator, rồi `/api/auth/mfa/enroll/totp/confirm` với `challengeToken`, `factorId`, `code` để nhận full token pair. Login sau trả `MFA_REQUIRED`. Không hard-code TOTP secret. Shared account cũng chia sẻ factor sau enrollment; demo team quản lý authenticator/recovery codes ngoài Git hoặc dùng account riêng.

Swagger local giữ **HTTPS** `https://localhost:5100/swagger/index.html` theo yêu cầu port mới nhất.

## Development Seed Data

**DEVELOPMENT ONLY — NEVER PRODUCTION.** Không dùng các credential/database demo ở Staging/Production.

`DevelopmentDataSeeder` chỉ chạy khi **IsDevelopment() và DevelopmentSeed:Enabled=true**. Flag bật trong `appsettings.Development.json`; tắt bằng `DevelopmentSeed__Enabled=false`. Production/Staging/Testing luôn no-op dù flag=true; test fixture mặc định opt out, focused tests chọn Development và opt in.

| Account | Initial status | Verified | Role | Initial Development password | Purpose |
| --- | --- | --- | --- | --- | --- |
| tienanhhaha@gmail.com | ACTIVE | Yes | SUPER_ADMIN | Admin@123 | Admin hiện có, mandatory MFA; seeder riêng không đổi |
| dev.active1@example.test | ACTIVE | Yes | None | TestPass123! | Login/profile/password/session/refresh/logout, admin target |
| dev.active2@example.test | ACTIVE | Yes | None | TestPass123! | Ownership / IDOR, foreign-account session |
| dev.pending@example.test | PENDING_VERIFICATION | No | None | TestPass123! | Unverified login rejection |
| dev.locked@example.test | LOCKED | Yes | None | TestPass123! | Explicit administrative lock |
| dev.suspended@example.test | SUSPENDED | Yes | None | TestPass123! | Suspend/reactivate |
| dev.deactivated@example.test | DEACTIVATED | Yes | None | TestPass123! | Deactivated login rejection; không public reactivate |

| Account | Deterministic AccountId |
| --- | --- |
| tienanhhaha@gmail.com | 937e418b-8ec5-45c1-ae30-f7e6de49d3c1 (admin seeder hiện có) |
| dev.active1@example.test | 10000000-0000-0000-0000-000000000001 |
| dev.active2@example.test | 10000000-0000-0000-0000-000000000002 |
| dev.pending@example.test | 10000000-0000-0000-0000-000000000003 |
| dev.locked@example.test | 10000000-0000-0000-0000-000000000004 |
| dev.suspended@example.test | 10000000-0000-0000-0000-000000000005 |
| dev.deactivated@example.test | 10000000-0000-0000-0000-000000000006 |

Sáu user chỉ có **Account + AccountSecurityState + PasswordCredential**. `creation_source=BOOTSTRAP` vì operator tạo demo identities; không phải self-registration/invitation, không thêm enum/schema. Hai bảng con dùng AccountId làm PK/FK theo model hiện có. SecurityStamp là nonce mới sinh, không phải seed entity ID. Password được canonical policy validate và hash bằng production `IPasswordHasher`/AccountPasswordHasher (Identity PBKDF2 V3, salt mới); không fake/SHA-256 password hoặc log hash/password.

**Create-missing-only:** đúng ID/email/source thì no-op, giữ password/displayName/status/stamp/MFA/sessions/devices. Email case-insensitive thuộc account khác, ID bị nguồn khác sử dụng hoặc graph thiếu credential/security state thì fail closed với thông báo Development; không adopt/repair/nâng quyền. Sáu graph dùng cùng transaction và advisory lock bootstrap hiện có; concurrent starts chỉ tạo một bộ, failure rollback. Không DELETE/TRUNCATE/drop/reset DB. Seeder general không chạm shared SUPER_ADMIN.

Không seed role/grant/SYSTEM/CUSTOM role/external scope giả. ASSOCIATION_ADMIN/BUSINESS_OWNER phải đến từ authoritative domain workflows. Không seed Device, Session, RefreshToken, MfaFactor, MfaRecoveryCode, AccountActionToken, AccessInvitation, Inbox/Outbox hoặc raw token/OTP: chúng phát sinh qua API thật.

Startup: **DB/schema đã migrate** → AuthorizationSeedStartup → secure BootstrapSuperAdminStartup → DevelopmentSuperAdminStartup → DevelopmentDataStartup → API phục vụ request. AuthenticationStartup kiểm tra keys trước đó; OutboxWorker giữ pipeline hiện có. Seeder không tự migrate/tạo DB, dùng migration workflow hiện có; không viết database service khác.

### Inspect PostgreSQL safely

Chạy trong `iam_db`, user `iam_user`, schema `public` hoặc schema fixture. Không `SELECT *`/chụp raw hashes, security stamps hay token material.

```sql
-- Account
SELECT account_id, email, display_name, status, email_verified_at IS NOT NULL AS verified,
       creation_source, version FROM account ORDER BY email;
-- Security state (không xuất stamp)
SELECT a.email, s.failed_login_count, s.locked_until, s.last_successful_login_at,
       s.last_failed_login_at FROM account_security_state s JOIN account a USING (account_id);
-- Credential metadata only
SELECT a.email, c.account_id, c.algorithm, c.password_changed_at, c.credential_version,
       c.must_change_password, c.password_hash IS NOT NULL AS has_hash
FROM password_credential c JOIN account a USING (account_id);
-- Sáu demo users không có role; admin hiện có giữ SUPER_ADMIN PLATFORM/NULL
SELECT a.email, r.code, r.role_type, g.target_scope_type, g.target_scope_id,
       g.status, g.grant_source_type
FROM account_role_assignment g JOIN account a USING (account_id) JOIN role r USING (role_id);
-- Các row dưới chỉ xuất hiện sau API thật; không xuất hashes/token
SELECT session_id, account_id, device_id, created_at, idle_expires_at,
       absolute_expires_at, mfa_verified_at, revoked_at FROM session;
SELECT device_id, account_id, device_name, platform, browser, first_seen_at,
       last_seen_at, revoked_at FROM device;
SELECT refresh_token_id, session_id, parent_token_id, issued_at, expires_at,
       consumed_at, revoked_at, reuse_detected_at FROM refresh_token;
SELECT token_id, account_id, purpose, expires_at, consumed_at, invalidated_at
FROM account_action_token;
```

### Swagger quick checks

Mở `https://localhost:5100/swagger/index.html`. Với initial state chưa đổi password/bật optional MFA, POST `/api/auth/login`:

```json
{ "email": "dev.active1@example.test", "password": "TestPass123!" }
```

→ **200 TokenPair**. Copy accessToken vào Authorize, GET `/api/accounts/me` → **200**, GET `/api/admin/accounts` → **403**. Active2 login tương tự; dùng active1 xóa session active2 qua DELETE `/api/accounts/me/sessions/{sessionId}` → **404**. Wrong password → **401 INVALID_CREDENTIALS**.

| Login email (password TestPass123!) | Expected HTTP / code |
| --- | --- |
| dev.pending@example.test | 403 / EMAIL_VERIFICATION_REQUIRED |
| dev.locked@example.test | 403 / ACCOUNT_LOCKED |
| dev.suspended@example.test | 403 / ACCOUNT_SUSPENDED |
| dev.deactivated@example.test | 403 / ACCOUNT_DEACTIVATED |

`dev.locked` là Account.status LOCKED, không seeded failed-login count/locked_until; temporary lockout là cơ chế khác. Pending không có fake verification token, gửi email thật vẫn cần delivery adapter hợp lệ.

Admin management: login SUPER_ADMIN, hoàn tất MFA theo [Swagger runbook](docs/IAM-SWAGGER-RUNBOOK.md), GET `/api/admin/accounts/{accountId}` lấy version, POST `/api/admin/accounts/{accountId}/reactivate` cho SUSPENDED/legacy LOCKED hoặc DEACTIVATED đã xác minh email, với `{ "version": <version mới nhất> }`. Không nhập reason; `/lock` và `/unlock` đã bỏ. Dùng active1 thử password/profile/status; restart giữ thay đổi, không khôi phục initial state trong bảng.

### Convention for future service seeders

Tách reference/system seed khỏi demo seed; Development-only + explicit flag; IDs cố định được document; dataset nhỏ, quan hệ local hợp lệ; create-missing-only, atomic/concurrency/startup-safe; không destructive reset, cross-database writes hoặc production secrets. Chỉ seed external relationships khi authoritative Development IDs của service sở hữu đã có. Tokens/sessions/MFA phát sinh qua flow thật. Task này chỉ implement IAM.

## Reset-password delivery ownership and current status

Email adapter **IMPLEMENTED, disabled until operator configuration**. IAM `AccountLifecycleService` xử lý forgot-password: normalize email, eligibility/cooldown; tạo 32 random bytes qua `SecureTokenService`, lưu SHA-256 `token_hash` trong AccountActionToken/PASSWORD_RESET, expiry mặc định 30 phút, invalidate token cũ. Sau commit đưa raw token tạm trong memory, account ID và expiry tới `NotificationEmailSender`. Response 202 không trả token; Outbox `PasswordResetRequested` chỉ có event/account metadata, không chứa token/reset link.

Runtime DI dùng `NotificationEmailSender` cho cả account và staff invitation, qua authenticated private Notification HTTP. `NotificationEmail:Enabled=false` mặc định chỉ warning NOT_CONFIGURED không chứa email/token. `CapturingSender` chỉ dùng memory trong test; Swagger không có captured reset link. Delivery failure sau commit được sanitize/swallow; không raw-token retry queue; request lại sau cooldown khi adapter hoạt động.

IAM reset-password validate policy, consume single-use atomically với expiry/invalidation checks, đổi adaptive credential, rotate stamp, invalidate reset tokens và revoke sessions/refresh tokens trong transaction. Notification không đổi password/security state.

Notification triển khai runtime SMTP administration, encrypted credentials, template versions, private producer authentication và durable attempts. [Integration/config/action URL runbook](../../docs/IAM-NOTIFICATION-EMAIL-INTEGRATION.md) liệt kê config keys, template mapping, replay và failure semantics.

Provider, templates và attempt status thuộc Notification. Secrets thuộc environment/deployment secret store, không appsettings/Git. Local MailKit→TCP SMTP acceptance đã kiểm chứng; external SMTP/mailbox NOT VERIFIED. Web verify/reset dùng query `token`; invitation cần separate Web recipient-route fix trong runbook. Không tự tạo Mobile deep links.

## Local Development Secrets

Development tự tạo và lưu RSA key ngoài repository khi cả `Jwt:PrivateKeyPath` và `Jwt:PublicKeyPath` chưa cấu hình; restart dùng lại cùng key. Nếu đã cấu hình path thì vẫn dùng và kiểm tra pair hiện có. Production tiếp tục yêu cầu provision key rõ ràng. Xem [Development RSA và JWKS](docs/DEVELOPMENT-RSA-JWKS.md). Database và MFA encryption vẫn cần cấu hình riêng; `dotnet test` không cấu hình máy developer.

Project API có `UserSecretsId` cố định `bizconnect-iam-api-local-development`. Khi chạy **Development**, `WebApplication.CreateBuilder` nạp appsettings → appsettings.Development → user-secrets → environment → command-line; provider sau ghi đè provider trước. User-secrets chỉ dành cho máy local, không phải vault production. Không commit key/password/token.

| Configuration key | Required / validation | Local source / sensitivity |
| --- | --- | --- |
| `Jwt:Issuer` | Nonblank | appsettings.Development; non-secret |
| `Jwt:Audience` | Nonblank | appsettings.Development; non-secret |
| `Jwt:KeyId` | Nonblank; gắn với signing/verification key | appsettings.Development; non-secret |
| `Jwt:PrivateKeyPath` | Optional trong Development khi cả hai path trống; còn lại cần file PEM đọc được, có RSA private key, ít nhất2048-bit | Absolute path trong user-secrets; **nội dung file là secret** |
| `Jwt:PublicKeyPath` | Optional trong Development khi cả hai path trống; còn lại cần file PEM đọc được, RSA ít nhất2048-bit và matching private key | Absolute path trong user-secrets; public key không bí mật |
| `Jwt:AccessTokenLifetime` | Optional default `00:15:00`; >0 và ≤`01:00:00` | Development config; non-secret |
| `Jwt:ClockSkew` | Optional default `00:00:30`; ≥0 và ≤`00:01:00` | Development config; non-secret |
| `MfaEncryption:ActiveKeyVersion` | Required; phải trỏ tới entry trong Keys | User-secrets; version non-secret |
| `MfaEncryption:Keys:<version>` | Required active entry; mọi entry Base64 decode đúng32 bytes; version nonblank, ≤50 chars | User-secrets; **AES-256 key là secret** |
| `ConnectionStrings:DefaultConnection` | PostgreSQL iam_db/iam_user; mật khẩu local đúng | User-secrets; **connection có password là secret** |

JWT implementation nhận **đường dẫn file PEM**, không nhận PEM text/Base64 qua `Jwt:PrivateKeyPem` hoặc `Jwt:PublicKeyPem` (những keys đó không tồn tại). Loader kiểm tra private key ký được, public/private matching, không log material. PKCS#8 private PEM và SubjectPublicKeyInfo public PEM được hỗ trợ. `Totp` options đã có defaults hợp lệ: issuer BizConnect,6 digits/30s, past/future window0–1, challenge >0≤10m, recent-MFA >0≤30m, setup >0≤1h, recovery count1–20; không cần override nếu dùng defaults.

Các lệnh cấu hình RSA thủ công dưới đây là tùy chọn trong Development. Chạy **từ services/iam-service** nếu cần dùng một RSA key pair đã provision ở ngoài repository. Dùng path absolute; không paste multiline PEM vào user-secrets vì options nhận path. Các giá trị bên dưới là placeholders, phải thay ở máy local:

```powershell
$iamApiProject = 'src/BizConnect.IAM.API/BizConnect.IAM.API.csproj'
dotnet user-secrets set 'Jwt:PrivateKeyPath' '<ABSOLUTE_DEVELOPMENT_RSA_PRIVATE_PEM_PATH>' --project $iamApiProject
dotnet user-secrets set 'Jwt:PublicKeyPath' '<ABSOLUTE_DEVELOPMENT_RSA_PUBLIC_PEM_PATH>' --project $iamApiProject
dotnet user-secrets set 'MfaEncryption:ActiveKeyVersion' 'development-v1' --project $iamApiProject
dotnet user-secrets set 'MfaEncryption:Keys:development-v1' '<YOUR_MFA_ENCRYPTION_KEY_BASE64_32_BYTES>' --project $iamApiProject
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' 'Host=127.0.0.1;Port=5432;Database=iam_db;Username=iam_user;Password=<YOUR_LOCAL_IAM_DB_PASSWORD>' --project $iamApiProject

# Non-secret JWT settings đã có trong appsettings.Development.json.
# Chỉ dùng các dòng sau nếu muốn override tại máy này:
dotnet user-secrets set 'Jwt:Issuer' 'https://localhost:5100' --project $iamApiProject
dotnet user-secrets set 'Jwt:Audience' 'bizconnect.local' --project $iamApiProject
dotnet user-secrets set 'Jwt:KeyId' 'iam-development-v1' --project $iamApiProject
dotnet user-secrets set 'Jwt:AccessTokenLifetime' '00:15:00' --project $iamApiProject
dotnet user-secrets set 'Jwt:ClockSkew' '00:00:30' --project $iamApiProject

dotnet run --project $iamApiProject --launch-profile BizConnect.IAM.API
```

Nếu cần generate pair mới, OpenSSL example (PowerShell, không ghi keys vào repository; không ghi đè pair cũ):

```powershell
$iamDevKeyDirectory = Join-Path $env:LOCALAPPDATA 'BizConnect/IAM/DevelopmentKeys'
New-Item -ItemType Directory -Force $iamDevKeyDirectory | Out-Null
$iamDevPrivatePath = Join-Path $iamDevKeyDirectory 'jwt-private.pem'
$iamDevPublicPath = Join-Path $iamDevKeyDirectory 'jwt-public.pem'
if ((Test-Path -LiteralPath $iamDevPrivatePath) -or (Test-Path -LiteralPath $iamDevPublicPath)) {
    throw 'Key files already exist; preserve them and configure their paths.'
}
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out $iamDevPrivatePath
if ($LASTEXITCODE -ne 0) { throw 'RSA private key generation failed.' }
openssl pkey -in $iamDevPrivatePath -pubout -out $iamDevPublicPath
if ($LASTEXITCODE -ne 0) { throw 'RSA public key generation failed.' }
dotnet user-secrets set 'Jwt:PrivateKeyPath' $iamDevPrivatePath --project $iamApiProject
dotnet user-secrets set 'Jwt:PublicKeyPath' $iamDevPublicPath --project $iamApiProject
```

AES key phải do CSPRNG sinh32 bytes và Base64 encode, không dùng password. Giữ nguyên key/version qua các lần restart; giữ keys cũ khi rotation để giải mã factor đã persist. Không tự regenerate lúc startup. Giới hạn quyền đọc key files cho local account. Không chạy `dotnet user-secrets list` để chụp/in secrets trong báo cáo.

Environment là phương án thay thế với tên chính xác `Jwt__Issuer`, `Jwt__Audience`, `Jwt__KeyId`, `Jwt__PrivateKeyPath`, `Jwt__PublicKeyPath`, `Jwt__AccessTokenLifetime`, `Jwt__ClockSkew`, `MfaEncryption__ActiveKeyVersion`, `MfaEncryption__Keys__development-v1` và `ConnectionStrings__DefaultConnection`. Với tên chứa dấu `-`, dùng `Set-Item Env:MfaEncryption__Keys__development-v1 '<YOUR_MFA_ENCRYPTION_KEY>'`. **Đóng toàn bộ Visual Studio và mở lại sau khi thay environment ở User/Machine scope**; IDE đang chạy không tự reload environment. `$env:` chỉ ảnh hưởng process PowerShell và các process con, không cấu hình một Visual Studio đang mở. `IAM_TEST_DB_CONNECTION` chỉ dành cho fixture test, API không dùng nó làm connection string.

Khởi động thành công rồi kiểm tra `/health`, `/health/live`, `/health/ready`, `/swagger` và `/swagger/v1/swagger.json`. API không tự migrate. Nếu chỉ có lỗi `JWT configuration is invalid`, kiểm tra issuer/audience/key ID và bounds trước; lỗi RSA riêng nghĩa là file/path/PEM/strength/matching không hợp lệ; lỗi MFA encryption nghĩa là key ring/version chưa đúng. Không log keys/password/tokens để debug. Login smoke cần account ACTIVE và email verified với credential đã biết; khi chưa có confidential email adapter thì không thể hoàn tất public verification chỉ qua Swagger, không dùng backdoor/SQL bypass.

## Docker

Run from the repository root:

```powershell
docker build -f services/iam-service/Dockerfile -t bizconnect-iam .
```

The build context is the repository root to include Directory.Build.props.
The image builds only this service and listens on port 8080.
The root .dockerignore controls this build context.

## Persistence

IAM exclusively owns these 17 business tables in `iam_db`:

`account`, `account_security_state`, `password_credential`, `account_action_token`,
`device`, `session`, `refresh_token`, `mfa_factor`, `mfa_recovery_code`,
`role`, `permission`, `permission_scope`, `role_permission`,
`account_role_assignment`, `access_invitation`, `inbox_message`, `outbox_message`.

`__EFMigrationsHistory` is an additional technical table. External scope UUIDs
have no foreign keys or navigation properties to other services.
All 23 internal foreign keys use restrictive deletion. Enums use varchar plus
database CHECK constraints. No application business data is seeded.

Passwords/tokens/recovery codes have hash-only fields. TOTP has ciphertext and
key-version fields; its ciphertext format contains the AES-GCM encryption
envelope (version/nonce/tag/ciphertext). Session has no JWT field. These are storage
contracts enforced by password/action-token hashing, login/session authentication
and encrypted TOTP storage.

Account, Role, AccountRoleAssignment and AccessInvitation use bigint `version`
concurrency tokens. Tracked SaveChanges initializes new versions to zero and
increments modified versions from their original value. Direct SQL and
ExecuteUpdate do not run this logic; future bulk updates must explicitly implement
the same version predicate/increment. Use UTC DateTimeOffset values (offset zero);
PostgreSQL preserves the instant, not the source timezone.

## Migrations

Run from `services/iam-service`. Set the connection string in the current process
or through a secret store; never commit real passwords or secrets.

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=5432;Database=iam_db;Username=iam_user;Password=<YOUR_LOCAL_IAM_DB_PASSWORD>"
dotnet tool restore
dotnet restore BizConnect.IAM.sln
dotnet ef migrations list --project src/BizConnect.IAM.Infrastructure --startup-project src/BizConnect.IAM.Infrastructure
dotnet ef migrations script --project src/BizConnect.IAM.Infrastructure --startup-project src/BizConnect.IAM.Infrastructure
```

The local tool manifest pins dotnet-ef 8.0.11. The Infrastructure design-time
factory reads only `ConnectionStrings__DefaultConnection`; using Infrastructure
as the startup project avoids adding EF Design to API.

Before the first update, inspect existing tables with a PostgreSQL client:

```sql
SELECT tablename FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename;
```

If public contains unexpected existing tables, stop and reconcile the schema;
do not drop tables or recreate the database. For an empty public schema, apply:

```powershell
dotnet ef database update --project src/BizConnect.IAM.Infrastructure --startup-project src/BizConnect.IAM.Infrastructure
```

No migration is applied during API startup. The initial migration contains
explicit Up/Down SQL for `ux_account_email_lower`. Keep that expression index
when modifying Account in future migrations; it is not represented as a normal
case-sensitive EF index. Role uniqueness and ACTIVE assignment uniqueness use
PostgreSQL `NULLS NOT DISTINCT`; assignments also use a nonvolatile status filter.

## Persistence tests

Use the local PostgreSQL server (target deployment: PostgreSQL 18).
The fixture reads `IAM_TEST_DB_CONNECTION`, falling back to
`ConnectionStrings__DefaultConnection`. Do not embed credentials in test source.

```powershell
$env:IAM_TEST_DB_CONNECTION = $env:ConnectionStrings__DefaultConnection
dotnet build BizConnect.IAM.sln --no-restore
dotnet test BizConnect.IAM.sln --no-build
dotnet test tests/BizConnect.IAM.IntegrationTests --no-build --filter "Category=Persistence"
```

Each fixture creates a unique `iam_test_<guid>` schema inside `iam_db`, applies
migrations using Search Path and a schema-local migration history, then drops
only its own schema during cleanup. It never deletes public or drops iam_db.
The configured IAM user needs CREATE SCHEMA permission. A connectivity,
authentication or privilege failure fails tests explicitly; tests are not skipped.
Each fixture uses a bounded pool isolated by its unique SearchPath and clears only that pool during cleanup.
Setup/cleanup retry Windows socket AddressAlreadyInUse at most three times (1/2/4 seconds); SQL,
authentication failures and test assertions are not retried or hidden. EF's migration existence probe opens
an unpooled connection, so bounded setup retry also covers transient socket exhaustion during repeated suites.
The rollback-migration test uses another isolated schema.

For development without a database, the following runs only the offline tests;
passing it does **not** establish persistence readiness:

```powershell
dotnet test BizConnect.IAM.sln --no-build --filter "Category!=Persistence"
```

## Account lifecycle

Public endpoints:

| Method/path | Success | Purpose |
| --- | --- | --- |
| POST /api/auth/register | 201 | Pending global account, credential, security state, verification token |
| POST /api/auth/verify-email | 204 | Consume verification token and activate a pending account |
| POST /api/auth/resend-verification | 202 | Generic response; eligible pending account receives a replacement |
| POST /api/auth/forgot-password | 202 | Generic response; verified ACTIVE/LOCKED account receives reset instructions |
| POST /api/auth/reset-password | 204 | Consume reset token and replace credential |

Registration accepts email, password, displayName and optional phone. Unknown
JSON fields are rejected; callers cannot request roles/admin/scope fields.
The response includes only accountId, normalized email, displayName and status.
Email uses Trim/ToLowerInvariant plus pragmatic MailAddress validation.
Passwords are never trimmed. Registration creates no roles, devices or sessions.
Duplicate registration returns 409 EMAIL_ALREADY_REGISTERED; the lower(email)
unique index remains authoritative even when concurrent prechecks both pass.

Password storage uses Microsoft's PasswordHasher with IdentityV3 PBKDF2, random
salt and configurable work factor (default 210,000 iterations). This is an adaptive
one-way hash, never plaintext or reversible encryption. The credential algorithm
identifier is ASPNETCORE_IDENTITY_PBKDF2_V3; verification preserves rehash-needed.
No Identity persistence, UserManager or SignInManager is registered.

Action tokens are 32 random bytes (256 bits), encoded as 43 URL-safe Base64
characters. Only SHA-256 of the encoded raw token is stored. Verification/reset
accept a token in the POST body, never an accountId. Tokens are strict single-use:
replay, expiry, invalidation, wrong purpose and ineligible accounts all return
400 INVALID_ACTION_TOKEN. Verification activates only PENDING_VERIFICATION.
Password reset never changes account status, including LOCKED.

Credential changes increment credential_version, rotate security_stamp, invalidate
other usable reset tokens, revoke sessions and associated unrevoked refresh
tokens at one timestamp, and persist a safe outbox event in one transaction.
Account row locks serialize security workflows; conditional token updates require
exactly one affected row. Login, refresh, revocation and session validation
coordinate with the same account-security lock.

GetMyProfile, UpdateMyProfile and ChangePassword are exposed through authenticated
account endpoints. AccountId comes from validated JWT context. No anonymous
profile/change-password endpoints exist. Editable profile fields are displayName
and phone; no email/status/role/security edits are permitted.

Outbox events: AccountRegistered, AccountEmailVerified, PasswordResetRequested,
PasswordResetCompleted, PasswordChanged. Payloads contain only eventId, accountId,
occurredAt, eventVersion. The dispatcher is described below.

### Delivery boundary

IAccountActionMessageSender receives raw tokens in memory after commit. The registered
NotificationEmailSender sends one authenticated private request when externally configured;
otherwise it emits a safe transport-not-configured warning. Provider failure does not undo committed data,
and provider exception text is not logged because it might contain secret URLs.
After cooldown, resend/forgot-password can replace an undelivered token.
There is no durable raw-token retry queue, debug token endpoint or token response.
Integration tests inject a capturing sender to finish complete verify/reset flows.

### Configuration and errors

Options bind from these sections; environment variables use double underscores:

| Section/key | Default |
| --- | --- |
| PasswordPolicy:MinimumLength / MaximumLength | 10 / 128 |
| PasswordPolicy:RequireUppercase / RequireLowercase / RequireDigit | true |
| PasswordPolicy:RequireNonAlphanumeric | true |
| PasswordHashing:IterationCount | 210000 |
| AccountActionTokens:EmailVerificationLifetime | 1.00:00:00 |
| AccountActionTokens:PasswordResetLifetime | 00:30:00 |
| AccountActionTokens:RequestCooldown | 00:01:00 |
| AuthRateLimit:PermitLimit / WindowSeconds | 20 / 60 |

Security options are validated at startup. TimeProvider.System is injectable.
Built-in fixed-window rate limiting covers all five public auth endpoints with a
shared per-connection-IP budget and no queue. This is process-local protection;
distributed enforcement remains deployment work; explicitly configured trusted proxies are supported.
Untrusted forwarded headers are not used to choose the rate-limit key.
Forgot/resend return identical 202 bodies for unknown/ineligible/cooldown cases,
including invalid email strings. This does not promise identical timing.
Registration intentionally returns conflict and can reveal existing registration,
as required by its contract.

Errors use ProblemDetails with stable code and traceId: validation/token errors
400, duplicate/concurrency conflicts 409, safe internal profile not-found 404,
unexpected errors 500, throttling 429. No SQL/provider messages, stack traces,
password/hash/token/stamp are returned. Malformed or unknown JSON fields receive
a sanitized VALIDATION_ERROR. Auth requests have a 16 KiB request-body limit.
Do not enable request-body logging or EF sensitive-data logging for these flows.

Run the full PostgreSQL suite using the existing environment variable instructions
above. The retained tests cover concurrency, rollback, safe outbox/logs, API/OpenAPI,
canonical validation and persistence invariants, as mapped in the final testing report source.
RBAC management is implemented below; events dispatch through an explicit publisher port.

## Authentication

Register and verify email, then POST `/api/auth/login` with `email`, `password`
and optional `device: { identifier, name, platform, browser }`. Only verified ACTIVE
accounts can log in. Unknown email and wrong password return the same 401
`INVALID_CREDENTIALS`; unknown email performs verification against an in-memory
dummy hash. Correct passwords can receive 403 account-state errors or 423
`ACCOUNT_TEMPORARILY_LOCKED`. Account status LOCKED is independent of temporary
abuse protection. Five failed attempts lock for 15 minutes by default; concurrent
failures cannot lose increments. A successful login clears failures. A hash upgrade
rehashes the same password without changing credential version, stamp, password
change date or existing sessions.

Successful login returns `tokenType`, `accessToken`, `accessTokenExpiresAt`,
`refreshToken`, `refreshTokenExpiresAt`, and `sessionId`. It creates a new server
session and commits security state, optional device, refresh hash and outbox together.
Responses carrying tokens use `Cache-Control: no-store`. Raw credentials are held
only in memory and returned to the requesting client. Token issuance is a distinct
step after password/state checks. Required MFA verification gates completion.

### JWT and keys

Access JWTs use RS256 and a configured `kid`. Minimal claims are `sub` (account),
`sid` (session), `jti` (unique token), `sst` (security-stamp identifier), `iat`, `nbf`,
`exp`, `iss`, `aud`, and `amr=pwd`. They contain no roles or permission graph.
The stamp is necessarily readable in the required signed JWT claim: JWT is signed,
not encrypted. It is never a standalone DTO property, management response field,
log value or outbox field. JWTs are never persisted in the database.

The API checks signature, issuer, audience, required expiry/not-before, RS256,
expected key ID and lifetime with 30 seconds of skew. It then checks PostgreSQL
on **every authenticated request**: verified ACTIVE account, current stamp, matching
session owner, no revocation, both session deadlines, and a valid owned device if
present. No security-state cache delays revocation. Invalid state gives generic
401 `UNAUTHORIZED`; parsing/DB internals never appear in responses.

Configure private and public PEM paths externally. Startup fails for missing or
invalid keys, mismatched keys, RSA below 2048 bits, or invalid security options.
Generate a local development pair (OpenSSL example, from this service directory):

```powershell
New-Item -ItemType Directory -Force .secrets | Out-Null
openssl genrsa -out .secrets/iam-jwt-private.pem 3072
openssl rsa -in .secrets/iam-jwt-private.pem -pubout -out .secrets/iam-jwt-public.pem
$env:Jwt__Issuer = 'https://localhost:5100'
$env:Jwt__Audience = 'bizconnect-api'
$env:Jwt__KeyId = 'iam-local-1'
$env:Jwt__PrivateKeyPath = (Resolve-Path .secrets/iam-jwt-private.pem).Path
$env:Jwt__PublicKeyPath = (Resolve-Path .secrets/iam-jwt-public.pem).Path
$env:Jwt__AccessTokenLifetime = '00:15:00'
$env:Jwt__ClockSkew = '00:00:30'
$env:Session__IdleTimeout = '00:30:00'
$env:Session__AbsoluteLifetime = '7.00:00:00'
$env:Session__ActivityUpdateInterval = '00:05:00'
$env:RefreshToken__Lifetime = '7.00:00:00'
$env:LoginSecurity__MaxFailedAttempts = '5'
$env:LoginSecurity__LockoutDuration = '00:15:00'
```

These durations are development defaults. Issuer/audience/key ID have no implicit
defaults. Use deployment secrets with restricted file permissions for production;
never reuse a test/development private key. `.secrets/` is Git-ignored and excluded
from Docker contexts. The service does not automatically generate keys or expose a
JWKS endpoint. Integration tests generate disposable RSA keys in memory, so OpenSSL
and developer PEM files are not test dependencies. Infrastructure migration commands
do not require API signing keys.

### Sessions, devices and refresh

Sessions have a 30-minute idle timeout and 7-day absolute lifetime by default.
Activity extends idle expiry at most once per five minutes, capped at absolute
expiry. Expired sessions cannot be revived. Absolute expiry never extends. Password
login without MFA leaves `mfa_verified_at` null, `mfa=false` and `amr=pwd`.
Request IP comes only from ASP.NET connection context. Configure explicit trusted
proxies before accepting forwarded headers in a gateway deployment.

A client device identifier is an optional logical opaque string, not hardware
identity. Only SHA-256 of the exact string is stored. Reuse is scoped to the account;
safe descriptive fields and last-seen time update on successful login. Without an
identifier, session device is null. A revoked identifier cannot log in again; use a
new logical identifier to establish a new device. Names/platform/browser are only
informational and must be rendered as text by clients.

POST `/api/auth/refresh` with `{ "refreshToken": "<opaque-token>" }` does not require
an access token. Tokens contain 32 CSPRNG bytes encoded as 43 Base64Url characters;
only SHA-256 of the encoded value reaches PostgreSQL. Expiry is the lesser of the
configured seven-day lifetime and session absolute expiry. Every refresh atomically
consumes its parent, inserts a child with `parent_token_id`, and issues a new JWT.

**Clients must serialize refresh requests.** Reusing a consumed token records an
incident and revokes its entire session and all remaining refresh tokens in the
same transaction. Under concurrent refresh, one request initially wins and the
loser triggers revocation; even the winner's successor becomes unusable. This is
intentional strict reuse handling. Invalid tokens/state return generic 401
`INVALID_REFRESH_TOKEN`. Session is the family revocation boundary; no new table
or migration was needed.

### Authenticated endpoints

Send `Authorization: Bearer <access-token>`. Swagger's Authorize control accepts
the JWT with its HTTP bearer scheme; protected operations carry security metadata.

| Method/path | Behavior |
| --- | --- |
| GET /api/accounts/me | Current account's safe profile |
| PATCH /api/accounts/me | Update displayName and phone only |
| POST /api/accounts/me/change-password | Validate currentPassword, apply newPassword, revoke all sessions; 204 |
| POST /api/auth/logout | Revoke current session and its refresh tokens; 204 |
| POST /api/auth/logout-all | Revoke all own sessions, including current; 204 |
| GET /api/accounts/me/sessions | Own safe session metadata with computed isCurrent |
| DELETE /api/accounts/me/sessions/{id} | Revoke own session and refresh tokens; 204 |
| GET /api/accounts/me/devices | Own safe device metadata |
| DELETE /api/accounts/me/devices/{id} | Revoke own device and every related session/token; 204 |

Controllers obtain account/session IDs through `ICurrentAccount` from validated
claims. Foreign resources return 404 `RESOURCE_NOT_FOUND`. DTOs never expose token
hashes or device identifier hashes. Password change/reset rotates the security
stamp and revokes all sessions; clients must log in again. Logout is idempotent in
the application; a repeated HTTP call using the revoked JWT returns 401, since the
credential is no longer valid. Revocation does not interrupt a request whose
authentication already completed, but all subsequent authentication checks reject it.

Authentication middleware precedes authorization. No role policies or permissive
credentialed CORS policy are added. Login has a separate per-IP limit of 10/minute,
refresh 30/minute, configured by `AuthenticationRateLimit__LoginPermitLimit`,
`AuthenticationRateLimit__RefreshPermitLimit`, `AuthenticationRateLimit__WindowSeconds`.
The shared public-auth budget protects forgot/resend/reset.
Personal endpoints do not inherit the strict login policy. All limits are local to
one process; production multi-instance deployments need coordinated enforcement.

Safe transactional outbox events: AccountLoggedIn, AccountTemporarilyLocked,
SessionRevoked, AllSessionsRevoked, DeviceRevoked, RefreshTokenReuseDetected. Payloads
contain IDs, timestamps, version and reason codes only. No event is emitted for each
ordinary password typo. Notification delivery remains an explicitly unconfigured external adapter.

Run the full restore/build/test commands above with `IAM_TEST_DB_CONNECTION` set.
Tests use real PostgreSQL schemas, ephemeral RSA, and an injectable clock; concurrency,
expiry, lockout, rollback, JWT rejection and ownership tests need no wall-clock sleeps.
See the [testing report source](docs/testing/IAM-TEST-REPORT-SOURCE.md) for verification results.

## TOTP MFA and recovery

TOTP uses Otp.NET 1.4.1, HMAC-SHA1, six digits and a 30-second period. Authenticator
applications supporting standard `otpauth://totp` URIs can scan a frontend-rendered
QR code or accept the manual Base32 key. No QR generation package or secret-reading
debug endpoint exists. The allowed clock window defaults to one previous/current/
one future step. Synchronize device and server clocks.

### Key configuration and storage

TOTP secrets contain 20 CSPRNG bytes. AES-256-GCM encrypts them with a fresh 12-byte
nonce and a 16-byte tag. The binary envelope is byte 0 = format version 1, bytes
1–12 = nonce, bytes 13–28 = tag, remaining bytes = ciphertext. UTF-8 AAD is exactly
`BizConnect:IAM:MFA:{factorId:D}:{accountId:D}`. Swapping account/factor ciphertext,
changing a tag or using the wrong key fails decryption and returns only a generic
server error. Decrypted byte buffers are cleared after use.

Provide keys through environment/deployment secrets, never source or database:

```powershell
$env:MfaEncryption__ActiveKeyVersion = 'v1'
$env:MfaEncryption__Keys__v1 = '<base64-encoded-32-byte-secret-from-your-secret-store>'
$env:Totp__Issuer = 'BizConnect'
$env:Totp__MfaChallengeLifetime = '00:05:00'
$env:Totp__RecentMfaLifetime = '00:10:00'
$env:Totp__SetupLifetime = '00:15:00'
$env:Totp__RecoveryCodeCount = '10'
$env:MfaRateLimit__PermitLimit = '5'
$env:MfaRateLimit__WindowSeconds = '60'
```

The placeholder is not a usable key. Generate 32 random bytes once using a secure
tool, store them in the deployment secret store, and retain that key across restarts.
Missing/invalid Base64, wrong length or missing active version fails startup in all
environments. Tests inject ephemeral AES keys and do not use developer keys.
`encryption_key_version` selects the key for decryption. To rotate, configure the
new key and active version **while retaining all old versions needed by existing
factors**. New setups use the active key; existing factors remain decryptable using
their stored version. Automatic re-encryption is not implemented. Losing old keys
makes their TOTP secrets unrecoverable; retain deployment key backups securely.

### Voluntary enrollment and login

1. Log in normally, then POST `/api/accounts/me/mfa/totp/setup` with currentPassword.
2. Receive factorId/manualKey/otpauthUri once. Only encrypted secret is persisted.
   Setup revokes stale pending setups; it rejects an existing ACTIVE factor.
3. POST `/api/accounts/me/mfa/totp/confirm` with factorId/code.
4. Confirmation activates the factor, returns ten recovery codes once and
   `requiresReauthentication=true`, rotates the stamp and revokes every session.
5. Log in again. Password verification now returns `authenticationStatus=MFA_REQUIRED`,
   mfaChallengeToken, challengeExpiresAt and availableMethods. No access/refresh token.
6. POST `/api/auth/mfa/verify` with challengeToken/code, or `/api/auth/mfa/recovery`
   with challengeToken/recoveryCode. Success returns the normal token pair.

The confirmation code's timestep is already consumed. Wait for the next accepted
step before TOTP login, or use a recovery code. The matched step's UTC start is
stored in `last_used_at`; a conditional database update accepts only a strictly
newer step. Concurrent same-step requests cannot both succeed.

### Restricted challenges and administrative policy

Challenges use RS256 with the existing RSA key but audience
`{Jwt:Audience}.MfaChallenge`, purpose MFA_VERIFY or MFA_ENROLL, sub/sid/sst/jti/iat/
nbf/exp/iss/aud claims, and no role or secret claims. Validation requires exact
purpose, signature, algorithm, key ID, audience and expiry with zero challenge skew.
Normal bearer authentication rejects their audience. Normal access JWTs cannot be
used as challenges. Neither challenge value nor access JWT is stored in the DB.

A pending Session has only the five-minute challenge lifetime, null mfa_verified_at
and no refresh token. Successful verification atomically promotes **that same session**
once, applies normal idle/absolute lifetimes and only then creates refresh/access
tokens. Account status, current stamp, revocation, device and both expiries are
rechecked under the shared account lock. Invalid codes record last_mfa_failure_at;
no refresh token is created and last_successful_login_at is not overwritten by failure.

Mandatory policy reads existing effective ACTIVE assignments and ACTIVE SYSTEM roles:
SUPER_ADMIN and ASSOCIATION_ADMIN require MFA; BUSINESS_OWNER alone does not.
Custom role names, future/expired/revoked assignments and inactive roles do not count.
The authorization seeder installs the role/permission catalog described below;
it never seeds account assignments.

Without an active factor, a mandatory account receives MFA_ENROLLMENT_REQUIRED with
an MFA_ENROLL challenge. POST `/api/auth/mfa/enroll/totp/setup` with challengeToken,
then `/api/auth/mfa/enroll/totp/confirm` with challengeToken/factorId/code. Confirmation
returns `{ tokens, recoveryCodes }`, rotates the stamp, revokes other sessions and
promotes only the pending enrollment session. Tokens carry the new stamp. This
flow never grants a password-only session before enrollment is complete.

### Recovery, replacement and management

Recovery codes each contain 128 random bits, encoded as eight four-character hex
groups. Normalization trims surrounding whitespace, removes hyphens and uppercases
invariantly, then SHA-256 is stored. Codes require password login plus MFA_VERIFY
challenge, are atomically single-use and cannot bypass account status. Unused codes
have no default expiration until regeneration/factor revocation expires them.

| Protected endpoint under /api/accounts/me/mfa | Behavior |
| --- | --- |
| GET | Enabled/type/verifiedAt/remaining count/requiredByPolicy only |
| POST /reverify, body code | Consume fresh TOTP and update current session MFA time; 204 |
| POST /recovery-codes/regenerate, body currentPassword | Require recent MFA; expire old unused codes and return new codes once |
| POST /totp/reset, body currentPassword | Require recent MFA; return a pending replacement setup, retaining old active factor |
| POST /totp/reset/confirm, body factorId/code | Require recent MFA; activate replacement/revoke old factor and old codes atomically, return new codes, revoke sessions |
| DELETE /totp, body currentPassword | Require recent MFA; reject mandatory policy, otherwise revoke factor/codes/sessions and return 204 |

Recent MFA defaults to ten minutes, based on server-side session evidence. Recovery
login supplies recent MFA for replacing a lost authenticator. Expired recency requires
TOTP step-up or a fresh recovery login. Recovery regeneration alone preserves the
stamp/session. Enable/reset/disable changes the stamp and requires login again.
Reset interruption leaves the old active factor intact. There is at most one active
TOTP factor; account locks serialize setup, confirmation, reset, disable and login.
Setup responses expire after 15 minutes and cannot be retrieved again; restart setup
if lost. No new schema field/table/migration is needed.

JWTs represent password-only as `mfa=false, amr=pwd`; TOTP login as `mfa=true,
amr=[pwd,otp]`; recovery login as `mfa=true, amr=[pwd,recovery]`. A claimed true MFA
requires non-null Session.mfa_verified_at. Refresh preserves the server's verified
MFA state with `amr=[pwd,mfa]`: the approved schema does not persist whether OTP or
recovery originally completed the session, so refresh does not invent that detail.
No global MFA requirement is imposed on ordinary nonprivileged access.

All MFA endpoints use no-store responses and a configurable shared per-connection-IP
fixed-window budget (five/minute by default). Getting another challenge does not
reset this budget. Normal profile calls do not inherit it. Production distributed
enforcement remains deployment work. No bodies/codes/secrets/URIs/keys/challenges
are logged. Outbox events contain only IDs/timestamps/version/method for MfaEnabled,
MfaDisabled, MfaResetCompleted, MfaRecoveryCodesRegenerated, MfaRecoveryCodeUsed and
MfaMandatoryEnrollmentCompleted. Events commit with their associated security changes.

Use the existing full restore/build/test commands and IAM_TEST_DB_CONNECTION. Tests
exercise real PostgreSQL, ephemeral RSA/AES, injected time and Otp.NET-generated test
codes. See the [testing report source](docs/testing/IAM-TEST-REPORT-SOURCE.md) for current results and coverage.

## Scoped RBAC

Role ownership describes who manages a definition. Assignment scope describes where
an account can use it. These are distinct:

| System role | Definition owner | Assignment target | MFA required |
| --- | --- | --- | --- |
| SUPER_ADMIN | PLATFORM, null ID | PLATFORM, null ID | Yes |
| ASSOCIATION_ADMIN | PLATFORM, null ID | TENANT, required ID | Yes |
| BUSINESS_OWNER | PLATFORM, null ID | COMPANY, required ID | No, unless another policy requires it |

Only these three system roles exist. Public APIs cannot create, rename, deactivate,
change permissions on, grant or revoke a system role. Custom roles are TENANT-owned only, with a required owner UUID. UNIT is an assignment target, never a role
owner. Custom codes are trimmed, uppercased, at most 100 characters from A–Z, 0–9 and
underscore. All three system codes are reserved globally. Codes and owner/type are
immutable after creation. Names are required/max 150; descriptions max 2,000.

### Catalog and seed

The transactional startup seeder is enabled by default (`AuthorizationSeed:Enabled`).
It requires the existing migration to have been applied; startup does not migrate.
It adds missing canonical roles, permissions and system mappings idempotently under
a PostgreSQL advisory transaction lock. Structurally inconsistent canonical data
fails startup, including inactive canonical records or incompatible scope metadata.
Custom definitions, custom mappings and account assignments are preserved. The seed
does not create an account or bootstrap administrator. Tests of older phases explicitly
disable startup seed to retain their isolated fixtures; RBAC tests enable it.

P = PLATFORM, T = TENANT, U = UNIT, C = COMPANY:

| Permission code | Allowed scopes | Custom delegation (product policy) |
| --- | --- | --- |
| iam.permissions.read | P,T,C | Yes |
| iam.roles.read | P,T,C | Yes |
| iam.roles.manage | T | No; SYSTEM SA/AA only |
| iam.role_permissions.manage | T | No; SYSTEM SA/AA only |
| iam.role_assignments.read | P,T,U,C | Yes |
| iam.role_assignments.manage | T,U | Yes |
| iam.access_invitations.read | T,U | Yes |
| iam.access_invitations.manage | T,U | Yes |
| iam.accounts.read | P | No |
| iam.accounts.manage | P | No |
| iam.sessions.force_revoke | P | No |

Definition management is reserved to SYSTEM SUPER_ADMIN at any Tenant and ASSOCIATION_ADMIN at its own Tenant. CUSTOM staff cannot write definitions or RolePermission mappings, even with legacy mappings. The runtime evaluator suppresses those paths and delegation rejects the two definition permissions. Existing persisted catalog flags and SYSTEM seeder mappings remain compatible: the runtime product rule is stricter than the legacy IsCustomAssignable metadata. Scoped custom-delegation catalogs omit the two permissions (six at TENANT); PLATFORM catalog remains eleven. Authorized Association managers retain scoped assignment/invitation management.

SUPER_ADMIN maps to all eleven; ASSOCIATION_ADMIN maps to the first eight. BUSINESS_OWNER retains only iam.permissions.read, iam.roles.read and iam.role_assignments.read at its Company, with no custom RBAC or staff management. Permissions have stable service-prefixed codes and ServiceName metadata.
The evaluator is not restricted to IAM codes, allowing future service-owned catalogs.
PermissionScope limits the targets at which each permission can operate; RolePermission
maps a role to permissions. Catalog APIs are read-only. Tenant/company readers see
active, assignable, compatible entries; authorized platform readers can inspect the
whole catalog. Invitation/account-administration permissions support the workflows below.

### Evaluation, inheritance and delegation

`IScopedAuthorizationService` checks the current active, verified account, its own
unrevoked/unexpired session and device, effective ACTIVE assignments (`from <= now`,
`expires > now`), active role, active permission, mapping and target PermissionScope.
Authorization uses live database reads, with no Redis/cache or JWT role claims. The
HTTP bearer layer also verifies signature, issuer/audience, lifetime and current
security stamp. Application services enforce authorization themselves.

PLATFORM requires null scope ID; TENANT/UNIT/COMPANY require a nonempty UUID. Tenant
authority covers the exact tenant and a child unit only when an authoritative
`IScopeRelationshipValidator` verifies it. Company authority covers only the exact
company. Neither tenant nor company implies authority over the other. A valid direct
unit assignment covers exactly that unit, never siblings or its parent tenant.
Production currently uses `UnverifiedScopeRelationshipValidator`, which always
returns false. Consequently tenant-to-unit inheritance and creation of tenant-role
unit assignments fail closed until an authoritative relationship contract is available. Existing
validated direct unit grants can still authorize the exact unit. No Association
database is queried and request fields cannot establish the relationship.

Only a structurally valid SUPER_ADMIN platform assignment has cross-scope coverage.
It still needs an active RolePermission, supported target scope and MFA. No blanket
administrator bypass exists. Effective mandatory admin roles require a completed
server-side MFA session for RBAC, and an account cannot simultaneously hold another active role.
BUSINESS_OWNER alone does not impose mandatory MFA.

Delegating a permission requires role-permission management plus possession of that
permission at the role owner's scope. Every delegated permission must be active,
custom-assignable and scope-compatible; existing active assignment target types are
also checked. Replacing the list is atomic, including an empty list. Duplicate codes
are rejected. Public assignment requires management authority at both owner and
target, a compatible active custom role, an eligible active verified account, and
possession of every delegated permission at owner and target. This also prevents
self-assignment of a more powerful pre-existing role. Reactivation rechecks delegation.

### Public endpoints

All require Bearer authentication, emit no-store responses and use safe DTOs:

| Method / path | Purpose |
| --- | --- |
| POST /api/roles | Create custom role; 201 |
| GET /api/roles?ownerScopeType=TENANT&ownerScopeId=UUID | Paginated definitions in an explicit owner scope |
| GET /api/roles/{id} | Scoped role detail |
| PATCH /api/roles/{id} | Update name/description with version |
| POST /api/roles/{id}/deactivate | Soft deactivate with version |
| POST /api/roles/{id}/activate | Reactivate with version/delegation checks |
| GET /api/roles/{id}/permissions | Read role mapping |
| PUT /api/roles/{id}/permissions | Replace permissionCodes with version |
| GET /api/permissions?scopeType=TENANT&scopeId=UUID | Authorized permission catalog |
| POST /api/role-assignments | Grant a custom role; 201 |
| GET /api/role-assignments?scopeType=TENANT&scopeId=UUID | Scoped assignments; optional accountId, roleId, status |
| POST /api/role-assignments/{id}/revoke | Revoke with version and optional reason |
| GET /api/accounts/me/permissions?scopeType=TENANT&scopeId=UUID | Effective role codes/types, sorted permission codes and server MFA state |

List pagination uses `page` (default 1), `pageSize` (default 20, maximum 100), and returns
`items`, `pageNumber`, `pageSize`, `total`. Scope type query parameters are required;
the ID must match the type. JSON enums accept documented names; unknown members and
undefined values are rejected. Protected modifications require the last returned
`version`; stale requests return 409 CONCURRENCY_CONFLICT. Revocation preserves the
row, timestamp, actor and bounded reason (max 500, no control characters). Dates are
normalized to UTC; expiry must be later than effectiveFrom and now. Future assignments
are allowed but grant no authority until effective. At most one ACTIVE assignment exists per account globally, including future-effective rows. Before a new grant, an elapsed expiresAt transitions the old row to EXPIRED in the same transaction; otherwise revoke it explicitly. History is retained.

Example create body:

```json
{ "code": "FINANCE_STAFF", "name": "Finance staff", "ownerScopeType": "TENANT", "ownerScopeId": "11111111-1111-1111-1111-111111111111" }
```

Permission replacement: `{ "version": 0, "permissionCodes": ["iam.roles.read"] }`.
Assignment body includes `accountId`, `roleId`, `targetScopeType`, `targetScopeId`,
and optional `effectiveFrom`, `expiresAt`. Its source is always MANUAL; clients cannot
provide grant source, role type, audit actor or timestamps. Cross-scope IDs return
safe 404; unauthorized scopes return 403; unauthenticated calls return 401. Validation
returns 400; duplicates return 409 ROLE_CODE_ALREADY_EXISTS or
ROLE_ALREADY_ASSIGNED. Missing/stale versions cannot overwrite changes.

The effective-permission endpoint returns an empty set when the account has no
effective authority in the requested scope. Revoke/deactivate/remove mappings or
deactivate a permission and the next request with the same still-valid JWT reflects
the change. It is not a global assignment inventory.

### Trusted system assignments and atomic audit

`ISystemRoleAssignmentService` is a DI application port for trusted bootstrap/domain
integration only; it has no HTTP endpoint. It accepts only BOOTSTRAP or DOMAIN_EVENT
sources, validates the system role and exact target shape, and treats matching
repeated active grants as idempotent. Different source/expiry details conflict.
Granting or revoking SUPER_ADMIN/ASSOCIATION_ADMIN rotates the security stamp and
revokes all sessions/refresh tokens atomically, forcing the next login through MFA
enrollment/challenge. BUSINESS_OWNER/custom changes rely on live reevaluation and
do not unnecessarily revoke sessions. No bootstrap credentials or default account
are shipped.

RBAC writes serialize with a database advisory transaction lock, then take any needed
target account lock. This prevents concurrent delegation checks/writes from bypassing
version or uniqueness rules across instances. This deliberately coarse lock favors
correctness; optimize only with measured contention. Each write and Outbox event
commit or roll back together. Events are CustomRoleCreated, CustomRoleUpdated,
CustomRoleDeactivated, CustomRoleActivated, RolePermissionsChanged,
RoleAssignmentGranted, RoleAssignmentRevoked, SystemRoleAssignmentGranted and
SystemRoleAssignmentRevoked. Payloads contain only relevant IDs, codes, scopes,
dates/source/reason and actor where applicable, never credentials or token material.
An opt-in publisher worker dispatches these events without changing business tables or migrations.

Run the existing build and full PostgreSQL test commands; see
[testing report source](docs/testing/IAM-TEST-REPORT-SOURCE.md) for verified counts and results. The report covers
scope/MFA/delegation/concurrency tests and API flows using real login, RSA and MFA.

## One active role and Association RBAC

Every Account has **at most one ACTIVE AccountRoleAssignment globally**, SYSTEM or CUSTOM, across all scopes. `ux_account_role_assignment_one_active` is `UNIQUE(account_id) WHERE status = 'ACTIVE'`; application checks return **409 ROLE_ALREADY_ASSIGNED**, and PostgreSQL guards concurrent/direct writes. Revoked/expired history remains; expiry is normalized before replacement, never with NOW() in an index. Trusted retries with the same source/role/scope/dates are idempotent; different grants conflict, with no automatic revocation.

CUSTOM owner is **TENANT only**. SUPER_ADMIN manages any Tenant-owned role using permission/delegation checks and MFA; ASSOCIATION_ADMIN manages only its own Tenant. Assign staff at that TENANT or a UNIT authoritatively belonging to it. The production relationship adapter still fails closed. BUSINESS_OWNER remains SYSTEM @ COMPANY with read authority only, no custom-role/staff management. No fourth SYSTEM role is added.

AccessInvitation is Association Staff onboarding, separate from Company & Membership's MembershipInvitation. Acceptance rechecks zero active roles atomically with consumption/grant. Existing SUPER_ADMIN, ASSOCIATION_ADMIN, BUSINESS_OWNER or CUSTOM staff receives ROLE_ALREADY_ASSIGNED; retry of the already accepted invitation remains idempotent.

Migration `20261002093627_OneActiveRoleAssociationRbac` adds the global index, narrows role-owner/invitation constraints and removes obsolete Company management permission mappings/scopes. The initial migration is unchanged, business table count remains17. Stop old API instances before applying the migration and restart with the updated catalog. Run the usual EF database update with the local iam_user connection. Existing incompatible data blocks migration, without automatic cleanup. Inspect first:

```sql
SELECT a.account_id, a.assignment_id, r.code, a.target_scope_type, a.target_scope_id
FROM account_role_assignment a JOIN role r USING (role_id)
WHERE a.status = 'ACTIVE' AND a.account_id IN
 (SELECT account_id FROM account_role_assignment WHERE status = 'ACTIVE' GROUP BY account_id HAVING count(*) > 1);
SELECT role_id, code, owner_scope_type, owner_scope_id FROM role
WHERE role_type = 'CUSTOM' AND owner_scope_type <> 'TENANT';
SELECT invitation_id, role_id, status FROM access_invitation WHERE target_scope_type = 'COMPANY';
```

If conflicts exist, the owner must explicitly select the valid authority and revoke/expire the others through a reviewed reconciliation; never delete assignments or arbitrarily choose a winner. Legacy Company role/invitation rows require an explicit archival/mapping decision before migration; do not invent Tenant ownership.

## Staff invitations, account administration and bootstrap

AccessInvitation grants Association Staff access to the owning TENANT or a verified child UNIT only. COMPANY targets are rejected. MembershipInvitation belongs to Company & Membership and does not grant IAM staff authority. Only active
CUSTOM roles can be invited; SYSTEM roles and PLATFORM targets are rejected.
Create/resend require target `iam.access_invitations.manage`, owner/target
`iam.role_assignments.manage`, and authority to delegate each permission under the
scoped authorization rules. Production Unit relationships remain fail-closed because the owning service is still a scaffold.

| Method/path | Authentication and behavior |
| --- | --- |
| POST /api/access-invitations | Scoped manager; inviteeEmail, roleId, targetScopeType, targetScopeId; 201 |
| GET /api/access-invitations | Scoped read; required targetScopeType/targetScopeId, optional status/inviteeEmail/page/pageSize |
| GET /api/access-invitations/{id} | Scoped read; safe detail, cross-scope IDs hidden |
| POST /api/access-invitations/{id}/cancel | Scoped manage; version required, PENDING only |
| POST /api/access-invitations/{id}/resend | Scoped delegation rechecked; version required; creates a new row, 201 |
| POST /api/access-invitations/inspect | Anonymous token possession; minimal usable metadata |
| POST /api/access-invitations/accept | Authenticated active verified account; token and matching email |
| POST /api/access-invitations/accept/register | Anonymous token, password, displayName, optional phone; 201 |

Tokens reuse the existing CSPRNG: 32 random bytes, Base64Url (43 characters), SHA-256
of the encoded raw token stored in token_hash. Raw tokens are never persisted, queued
in Outbox or logged. They are sent only after commit through
IAccessInvitationMessageSender. The registered NotificationEmailSender uses the authenticated
private delivery contract; disabled/missing configuration logs NOT_CONFIGURED. Delivery failure leaves
the committed invitation intact; recover using resend after cooldown. No raw token
is returned by the management API. Tests capture delivery through a fake sender.

AccessInvitation:Lifetime defaults to 7 days; AccessInvitation:ResendCooldown to
5 minutes. Startup validates positive lifetime (maximum 30 days) and nonnegative
cooldown shorter than lifetime. InvitationRateLimit defaults to 20 requests per
60 seconds, shared per connection IP across inspect, accept/register and accept.
Set PermitLimit/WindowSeconds through configuration. Responses are no-store.

An unexpired PENDING invitation with the same normalized email, role and target
conflicts. Sending an invitation creates neither account nor assignment. Acceptance
rechecks role status, scope relationship, inviter active/verified status and current
permission/delegation authority. The inviter need not remain logged in: MFA/session
was required for issuance/resend, while acceptance evaluates their live account
assignments using the same scope and effective-path rules.

Existing users must authenticate with the invited email. New-user acceptance fixes
email/role/scope from the invitation, uses the existing password policy/hasher, creates
ACTIVE verified INVITATION account/security state/credential and a CUSTOM assignment,
and consumes the invitation atomically. It creates no extra verification token or
login session. Existing accounts, including pending verification accounts, are never
overwritten; sign in or finish normal verification/recovery first.

Assignments record INVITATION source and invitation ID. Conditional status/version/
expiry updates and the shared RBAC transaction lock prevent double grants. An
already accepted invitation retried by the same authenticated account returns its
original assignment ID without restoring revoked access. Register retries after
consumption receive generic INVITATION_INVALID. Cancel preserves history; resend
cancels the old row, retains its hash, and creates a new row/token with the current
sender as inviter. Old tokens cease working. Expiry is checked directly, independent
of cleanup jobs. Historical PENDING rows may therefore be expired by time without a
status update.

### Platform account administration

All routes below require PLATFORM permission and mandatory admin MFA. List/detail
require iam.accounts.read; state changes iam.accounts.manage; force logout
requires iam.sessions.force_revoke. Tenant/company permissions cannot grant these.

GET /api/admin/accounts supports search (email/display name), status, creationSource,
emailVerified, page and pageSize (default 20, maximum 100). GET /api/admin/accounts/{id}
returns safe account/security summaries. Neither returns password hashes, stamps,
MFA/recovery secrets, token hashes or device hashes. No password-setting API exists.

POST /api/admin/accounts/{id}/suspend, /reactivate, /lock, /unlock and /deactivate
require `{ "version": 0, "reason": "Security review" }` with the current version.
Reason is required, maximum 500 characters, no control characters. Stale versions
return CONCURRENCY_CONFLICT. Transitions:

| Action | Allowed origin | Destination |
| --- | --- | --- |
| suspend | ACTIVE, LOCKED | SUSPENDED |
| lock | ACTIVE | LOCKED |
| reactivate | SUSPENDED, verified email | ACTIVE |
| unlock | LOCKED, verified email | ACTIVE |
| deactivate | ACTIVE, LOCKED, SUSPENDED, PENDING_VERIFICATION | DEACTIVATED |

DEACTIVATED is terminal in this baseline. All changes rotate the security stamp,
update timestamps and revoke sessions/refresh tokens atomically. Reactivate/unlock
clear failed-login count and temporary locked_until, but create no session. The
administrative LOCKED status is distinct from temporary failed-login lockout.
Credentials, MFA, assignments and history are retained. Reasons live in safe Outbox
audit payloads; session revoke reasons are stable codes.

POST /api/admin/accounts/{id}/sessions/revoke requires reason; version is unnecessary.
It returns accountId, revokedSessionCount and occurredAt; it changes no account status,
password, MFA or assignment. New login remains possible. It revokes all unrevoked
session/token rows; the returned count includes sessions that were still time-valid.

Self suspend/lock/deactivate is rejected. Before disabling or trusted-revoking a
usable SUPER_ADMIN, at least one other active verified account with an effective
canonical PLATFORM/null SUPER_ADMIN assignment must remain. The shared PostgreSQL
RBAC advisory transaction lock serializes this guard with state and system-role
changes across processes. Two concurrent disables cannot remove the last usable
administrator. The last-admin error takes precedence over self-state error when
both apply. This guard does not depend on an administrator already having a TOTP
factor, so mandatory enrollment remains a valid recovery path.

### First-Run SUPER_ADMIN Bootstrap

Bootstrap mặc định **disabled**, không có email/password mặc định và không có public bootstrap endpoint. Giữ `UserSecretsId= bizconnect-iam-api-local-development` hiện tại. Từ thư mục `services/iam-service`, cấu hình operator inputs ngoài Git:

| Configuration key | Sensitivity |
| --- | --- |
| `BootstrapSuperAdmin:Enabled` | Non-secret, mặc định false |
| `BootstrapSuperAdmin:Email` | Non-secret operator identity, không có giá trị mặc định |
| `BootstrapSuperAdmin:InitialPassword` | **Secret**, không có giá trị mặc định |
| `BootstrapSuperAdmin:DisplayName` | Non-secret profile, canonical validation |

```powershell
$iamApiProject = 'src/BizConnect.IAM.API/BizConnect.IAM.API.csproj'
dotnet user-secrets set 'BootstrapSuperAdmin:Email' '<YOUR_SUPER_ADMIN_EMAIL>' --project $iamApiProject
dotnet user-secrets set 'BootstrapSuperAdmin:InitialPassword' '<YOUR_STRONG_INITIAL_PASSWORD>' --project $iamApiProject
dotnet user-secrets set 'BootstrapSuperAdmin:DisplayName' '<YOUR_NAME>' --project $iamApiProject
dotnet user-secrets set 'BootstrapSuperAdmin:Enabled' 'true' --project $iamApiProject
dotnet run --project $iamApiProject --launch-profile BizConnect.IAM.API
```

Các giá trị trên chỉ là placeholders. Deployment có thể dùng environment keys `BootstrapSuperAdmin__Enabled`, `BootstrapSuperAdmin__Email`, `BootstrapSuperAdmin__InitialPassword`, `BootstrapSuperAdmin__DisplayName` từ secret provider. Environment có ưu tiên cao hơn user-secrets; không đưa password thật vào source, launchSettings, appsettings, Dockerfile hoặc migration. Không in `user-secrets list`.

Startup reuse/await canonical catalog seed trước provisioning. Trong một transaction giữ PostgreSQL RBAC advisory lock chung với grant/revoke/admin state changes, bootstrap kiểm tra **bất kỳ** usable SUPER_ADMIN nào: Account ACTIVE và email verified; SYSTEM SUPER_ADMIN ACTIVE, owner PLATFORM/NULL; assignment ACTIVE, chưa revoked, đã effective, chưa expired, target PLATFORM/NULL. MFA factor chưa tồn tại vẫn tính là admin đã tồn tại. Nếu có admin hợp lệ, toàn bộ creation inputs được bỏ qua: không tạo thêm account khi đổi email, không reset credential, không thay MFA/session/assignment. Không cần giữ cấu hình bootstrap để account tiếp tục hoạt động.

Nếu chưa có admin và bootstrap disabled, không tạo account, log cảnh báo an toàn. Nếu database không truy cập được khi bootstrap disabled, availability check log cảnh báo và giữ health/readiness reporting; bootstrap enabled luôn fail closed khi database/seed/config lỗi. Nếu enabled, canonical email/profile/password validators được dùng (policy mặc định 10–128, ASCII uppercase/lowercase/digit và non-whitespace special; không trim password). Email đã thuộc **bất kỳ Account nào** sẽ bị từ chối, không tự promote/reset/overwrite tài khoản tự đăng ký.

Provisioning tạo Account BOOTSTRAP, ACTIVE, EmailVerifiedAt; AccountSecurityState; PasswordCredential chỉ chứa salted adaptive Identity PBKDF2-V3 hash; trusted assignment service reuse SYSTEM SUPER_ADMIN tại PLATFORM/NULL, ACTIVE, source BOOTSTRAP và Outbox audit không có credential. Account/credential/state/grant/events cùng commit hoặc rollback, kể cả failure sau flush. Không verification token/email delivery hoặc TOTP seed nào được tạo trong bootstrap; không thêm bảng/migration.

Direct API `https://localhost:5100`, Swagger `https://localhost:5100/swagger/index.html`. `POST /api/auth/login` với credential operator trả `MFA_ENROLLMENT_REQUIRED` khi chưa có factor; challenge không dùng như privileged Bearer. Gọi `/api/auth/mfa/enroll/totp/setup` rồi `/api/auth/mfa/enroll/totp/confirm` với OTP đúng mới nhận full token pair. SUPER_ADMIN tiếp tục bắt buộc MFA. Không có first-login password-change gate hiện tại, nên `MustChangePassword=false`; **đổi initial password ngay sau khi hoàn tất MFA** qua `/api/accounts/me/change-password`, rồi login/MFA lại.

Sau khi provisioning và login/MFA thành công, dọn initialization inputs (database là source of truth):

```powershell
dotnet user-secrets set 'BootstrapSuperAdmin:Enabled' 'false' --project $iamApiProject
dotnet user-secrets remove 'BootstrapSuperAdmin:InitialPassword' --project $iamApiProject
dotnet user-secrets remove 'BootstrapSuperAdmin:Email' --project $iamApiProject
dotnet user-secrets remove 'BootstrapSuperAdmin:DisplayName' --project $iamApiProject
```

Nếu dùng environment/deployment secret provider, tắt/remove các keys tương ứng ở provider đó; user-secrets không ghi đè environment. Restart sau cleanup; Account và assignment trong iam_db được giữ nguyên. Không có "adopt existing account" mặc định. Ba automated bootstrap workflows dùng isolated schemas và password sinh tại runtime; không phải credential của local admin.

### Events, errors and remaining integration

Atomic Outbox events include AccessInvitationCreated/Resent/Cancelled/Accepted,
InvitedAccountCreated, RoleAssignmentGranted, AccountSuspended/Reactivated/Deactivated, AccountSessionsForceRevoked and SuperAdminBootstrapped. Payloads
contain IDs, scope, action, time, source or bounded reason; no token/password/hash,
security stamp or MFA secret. Transport-neutral dispatch is implemented; the actual broker publisher
still requires a deployment transport decision. The separate confidential Notification HTTP adapter is implemented.
IAM never accesses another service database.

Safe errors include INVITATION_INVALID, INVITATION_ALREADY_PENDING,
INVITATION_NO_LONGER_AUTHORIZED, INVITATION_EMAIL_MISMATCH, INVITATION_ROLE_INVALID,
INVITATION_RESEND_COOLDOWN, ACCOUNT_ALREADY_EXISTS_USE_SIGN_IN,
EXISTING_ACCOUNT_REQUIRES_SIGN_IN_OR_VERIFICATION, INVALID_ACCOUNT_STATE_TRANSITION,
ACCOUNT_NOT_VERIFIED, ADMIN_REASON_REQUIRED, CANNOT_CHANGE_OWN_ADMIN_STATE,
LAST_SUPER_ADMIN_PROTECTED and existing authorization/concurrency codes. Public
invalid/expired/cancelled tokens share INVITATION_INVALID. No public by-email
invitation enumeration exists. Swagger documents request/response DTOs, auth,
permission/scope requirements and status codes without secret examples.

Web supports SUPER_ADMIN, ASSOCIATION_ADMIN, BUSINESS_OWNER and Association custom staff. Business has no role-management or staff-invitation screens; phone remains optional contact, email is identity/verification/reset, MFA is TOTP.
Mobile targets BUSINESS_OWNER only; the other four categories are not targeted.
This is a client/product-surface rule, not a backend authorization mechanism. IAM never authorizes by User-Agent or client headers.

## Integration and operations

Repository discovery classified gRPC as **C. NOT SPECIFIED**. No `.proto`, gRPC package,
HTTP/2 convention, service-authentication mechanism or selected broker exists in repository configuration.
Public APIs remain REST. Platform/Tenant owns tenant IDs; Company/Membership owns company/unit IDs.
The latter has no authoritative relationship endpoint, so `UnverifiedScopeRelationshipValidator` continues to deny inherited UNIT access.
There are no cross-service project references or direct database reads.

Versioned contracts and adapter requirements are in [contracts/events/iam/v1](../../contracts/events/iam/v1/README.md).
`IntegrationEnvelope` carries eventId, eventType, payloadVersion, producerService, aggregateType,
aggregateId, occurredAt, correlationId, causationId and an explicit safe payload. Wire JSON uses camelCase.
Tracing lives in reserved `_integration` JSON metadata in existing Outbox rows; retry scheduling uses `_dispatch`.
Neither reserved object enters the business payload sent to consumers. Historical rows get a stable EventId-derived correlation ID.

`OutboxWorker` creates a scoped dispatcher each poll. PostgreSQL `FOR UPDATE SKIP LOCKED` holds claimed
rows through transport acceptance and local commit. Other workers skip those rows. **Delivery is at least once**:
if acceptance succeeds but commit fails, the same eventId can be delivered again. Consumers must deduplicate.
Successful sends become PUBLISHED with published_at only after the publisher acknowledges acceptance.
Failures become FAILED with bounded exponential retry deadlines in JSON, a safe constant last_error and incremented retry_count.
Exhausted rows remain FAILED for operator review; there is no automatic reset/replay endpoint.
Shutdown cancellation rolls back the batch without recording a false failure. Earlier accepted rows in that batch can be redelivered.
The transport must honor cancellation and the configured send timeout to bound lock duration.

No production broker was selected. `Messaging:Enabled=false` intentionally keeps pending events and does not gate readiness.
Enabling it without an actually configured publisher makes readiness fail; the default adapter never sends or marks events published.
Replace `IIntegrationEventPublisher` only with an adapter that waits for durable transport acceptance and accurately reports configuration usability.
Notification and Insights/Audit have no existing consumers to connect; safe IAM events are available for their future adapters.
Raw verification/reset/invitation secrets remain in confidential post-commit sender ports, never ordinary integration events.

`IIntegrationEventReceiver` is an internal port with no public HTTP route. A future transport adapter must authenticate
the producer using broker credentials/ACLs or an equivalent trusted service identity before calling it. Copying the envelope's
producer into the authenticated-producer argument is prohibited. Only four V1 contracts are supported:

| Event | Authenticated producer | Fixed role/target |
| --- | --- | --- |
| AssociationAdminAccessGrantedV1 | platform-tenant-service | ASSOCIATION_ADMIN / TENANT |
| AssociationAdminAccessRevokedV1 | platform-tenant-service | revoke exact account/tenant |
| BusinessOwnerAccessGrantedV1 | company-membership-service | BUSINESS_OWNER / COMPANY |
| BusinessOwnerAccessRevokedV1 | company-membership-service | revoke exact account/company |

Payloads contain accountId plus tenantId or companyId only. Arbitrary role/scope/permission fields, unknown versions,
wrong producer identities, empty UUIDs and oversized payloads fail before business processing. Inbox eventId is the deduplication key.
Same-ID changes to type, producer, version, aggregate, time or material payload are rejected; object property order does not matter.
The shared RBAC transaction lock serializes first deliveries as well as duplicates. Role effects, session/stamp changes,
outgoing events and PROCESSED status commit together. Handler failure rolls back its savepoint before storing a sanitized FAILED row.
Retries are bounded by MaxRetryCount. Inbox retries are driven by the authenticated adapter, not an automatic public replay API.

### Operational configuration

All values are validated. Environment keys use `__` in place of `:`.

| Key | Default | Meaning |
| --- | --- | --- |
| Messaging:Enabled | false | Enable dispatcher; requires a real publisher for readiness |
| Messaging:PollingInterval | 00:00:05 | Delay between polls |
| Messaging:BatchSize | 20 | At most 100 locked rows per batch |
| Messaging:MaxRetryCount | 5 | Failed-attempt budget for Outbox and Inbox |
| Messaging:BaseRetryDelay | 00:00:10 | Initial Outbox retry delay |
| Messaging:MaxRetryDelay | 00:10:00 | Exponential backoff cap |
| Messaging:PublishTimeout | 00:00:10 | Per-send cancellation deadline |
| Messaging:MaxPayloadBytes | 65536 | Maximum integration payload UTF-8 bytes |
| Cors:AllowedOrigins | empty array | Explicit HTTP(S) origins; no wildcard or credentialed CORS |
| ForwardedHeaders:KnownProxies | empty array | Explicit IP addresses; one trusted forwarding hop |

Forwarding is disabled when the proxy list is empty. Configured proxies may supply X-Forwarded-For/Proto;
X-Forwarded-Host is never enabled. Configure the actual gateway/proxy peer addresses for deployment.
Process-local fixed-window rate limits remain on registration/verification/reset, login, refresh,
MFA and invitation endpoints. Multiple replicas need gateway-level rate enforcement as an operational deployment concern.

`X-Correlation-ID` accepts 1–64 ASCII letters/digits or `-_.`; otherwise IAM generates one.
It is returned, placed in a structured log scope and ProblemDetails, and captured in outgoing events.
Incoming eventId becomes outgoing causationId. Neither value supplies authorization.
All responses set `Cache-Control: no-store`, `Pragma: no-cache`, `X-Content-Type-Options: nosniff`
and `Referrer-Policy: no-referrer`. No authentication body or bearer-header logging is enabled.

| Endpoint | Dependency policy |
| --- | --- |
| GET /health | Compatible process liveness, no DB access |
| GET /health/live | Process liveness, no DB access |
| GET /health/ready | PostgreSQL, exact applied migrations/model compatibility, table/column accessibility, RSA/MFA configuration and enabled publisher configuration |

Readiness is read-only, never migrates, and returns only Healthy/Unhealthy with 200/503; provider diagnostics stay private.
Invalid mandatory signing/encryption configuration also fails startup. No gRPC dependency is enabled.

### Developer documentation policy

XML comments document important ports, security services and operational contracts. Inline comments explain
hashing versus encryption, lock/conditional-update races, transaction atomicity, external ownership and failure behavior.
Trivial assignments and obvious DTO properties are intentionally uncommented. Comments must never contain real secrets,
credentials, token examples or old commented-out implementations. Keep comments aligned with behavior when changing these paths.

The final API, frontend and testing documents are linked below and describe the current contract.

## Documentation

- [Swagger API Testing Guide](docs/IAM-SWAGGER-TEST-GUIDE.md)
- [Frontend Integration Guide](docs/IAM-FE-INTEGRATION.md)
- [Testing Report Source](docs/testing/IAM-TEST-REPORT-SOURCE.md)

Lean test suite: 35 tests (8 Unit, 12 Infrastructure, 11 API/System, 4 Messaging), all passing, 0 failed, 0 skipped. Infrastructure includes 10 PostgreSQL workflows and 2 pure crypto adapter tests; MFA/RBAC persistence is also verified inside HTTP workflows. Baseline 48/48 passed before consolidation to 32; first-run bootstrap adds only 3 grouped workflows. The testing report source retains 6 Unit and 8 non-Unit representative cases (14 total), with bootstrap coverage in Account Administration. Restart an already-open IDE to inherit the IAM_TEST_DB_CONNECTION user environment.

Password defaults: 10–128 characters, ASCII uppercase/lowercase/digit and a non-whitespace special character, never trimmed. Session/device lists accept page/pageSize (1/20 defaults, maximum pageSize 100) and return paginated arrays. The final documents above describe the current contract.
