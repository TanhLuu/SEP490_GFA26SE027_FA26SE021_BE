# IAM Swagger API Testing Guide

## Prerequisites và local configuration

Cần SDK tương thích net8.0, PostgreSQL local đã có iam_db và application user iam_user, quyền tạo isolated test schema khi chạy test. Không dùng postgres làm application user; không drop/recreate database. Chạy từ services/iam-service.

Khuyến nghị cấu hình bền vững bằng **dotnet user-secrets** của API trước khi chạy Visual Studio: xem [Local Development Secrets](../README.md#local-development-secrets) để biết exact JWT/MFA keys, validators và lệnh PowerShell. JWT nhận **absolute PEM file paths**; private RSA/AES/DB password nằm ngoài Git. Test host tự inject keys không chứng minh API thật đã được cấu hình. `IAM_TEST_DB_CONNECTION` không phải connection setting của API. Khi thay environment User/Machine scope, đóng toàn bộ Visual Studio và mở lại. Block bên dưới là phương án process-environment thay thế; các giá trị env có ưu tiên cao hơn user-secrets.

```powershell
$env:ConnectionStrings__DefaultConnection='Host=127.0.0.1;Port=5432;Database=iam_db;Username=iam_user;Password=<YOUR_LOCAL_IAM_DB_PASSWORD>'
$env:IAM_TEST_DB_CONNECTION=$env:ConnectionStrings__DefaultConnection
$env:Jwt__Issuer='https://localhost:58513'
$env:Jwt__Audience='bizconnect.local'
$env:Jwt__KeyId='local-v1'
$env:Jwt__PrivateKeyPath='<ABSOLUTE_PRIVATE_PEM_PATH>'
$env:Jwt__PublicKeyPath='<ABSOLUTE_PUBLIC_PEM_PATH>'
$env:MfaEncryption__ActiveKeyVersion='local-v1'
Set-Item Env:MfaEncryption__Keys__local-v1 '<BASE64_32_RANDOM_BYTES>'
$env:Messaging__Enabled='false'
$env:BootstrapSuperAdmin__Enabled='false'
dotnet tool restore
dotnet restore BizConnect.IAM.sln
dotnet build BizConnect.IAM.sln --no-restore
dotnet ef migrations has-pending-model-changes --project src/BizConnect.IAM.Infrastructure --startup-project src/BizConnect.IAM.Infrastructure --no-build
dotnet test BizConnect.IAM.sln --no-build
dotnet run --project src/BizConnect.IAM.API --launch-profile BizConnect.IAM.API
```

PowerShell dùng tên environment có dấu `-` bằng Set-Item nếu shell không chấp nhận assignment trực tiếp: `Set-Item Env:MfaEncryption__Keys__local-v1 '<BASE64_32_RANDOM_BYTES>'`. Thay placeholders thật ở máy local, không commit. RSA PEM phải matching, tối thiểu 2048 bit; provision ngoài repository và giới hạn quyền đọc. MFA key là 32 random bytes Base64, không dùng password làm key. Giữ key version cũ để giải mã factor hiện có khi rotation; không regenerate key mỗi startup thật. Automated test tự tạo RSA/AES ephemeral.

API không tự migrate. Kiểm database trước; khi cần áp migration đã review: `dotnet ef database update --project src/BizConnect.IAM.Infrastructure --startup-project src/BizConnect.IAM.Infrastructure`. Hiện đúng 17 business tables + __EFMigrationsHistory, không cần migration mới cho audit này.

Direct IAM Development: `https://localhost:58513`. Swagger: `https://localhost:58513/swagger/index.html`; JSON: `https://localhost:58513/swagger/v1/swagger.json`. Profile cũng giữ HTTP `http://localhost:58514` để Gateway local gọi IAM. HTTPS dùng ASP.NET Core development certificate; nếu chưa trust, chạy `dotnet dev-certs https --trust`, không export/commit certificate. Authorize nhận **JWT thuần** trong HTTP bearer scheme, không nhập tiền tố Bearer lần nữa. Swagger tự gửi header. Logout/rotate/re-auth cần cập nhật Authorize bằng token mới. Test trực tiếp IAM trước khi qua gateway.

Ví dụ không cần Bearer: `GET https://localhost:58513/health`, `GET https://localhost:58513/health/ready`, `GET https://localhost:58513/api/system/info`. Có access JWT hợp lệ: `GET https://localhost:58513/api/accounts/me`.

## Secret delivery và bootstrap

Hiện IAccountActionMessageSender/IAccessInvitationMessageSender production chưa có transport. Register/forgot/resend/invite không trả raw token. **Không thể hoàn tất manual email/invitation flow chỉ qua Swagger khi chưa có confidential delivery adapter**. Không đọc hash rồi cố đảo ngược, không log raw token hoặc thêm debug public endpoint. Automated workflow dùng capturing sender in-memory trong test host; không tồn tại endpoint lấy token cho FE. Muốn manual full flow phải nối adapter email/Notification được cấp quyền hoặc local development delivery riêng có kiểm soát.

Bootstrap SUPER_ADMIN chỉ chọn account đã tồn tại, ACTIVE và verified bằng BootstrapSuperAdmin:Email; không tạo account/password mặc định. Bật AuthorizationSeed:Enabled=true và BootstrapSuperAdmin:Enabled=true có chủ đích, restart một lần, rồi tắt bootstrap. Lần login admin sẽ yêu cầu MFA enrollment. ASSOCIATION_ADMIN/BUSINESS_OWNER cấp bằng trusted internal event; không có nút Swagger để tự cấp SYSTEM role. Test last-admin protection cần chuẩn bị ít nhất hai admin hợp lệ; không sửa trực tiếp hash/seed để bypass workflow.

## Manual sequence

1. GET health/live và health/ready; ready 200 mới xác nhận dependency. system/info chỉ là tiến trình.
2. Register -> lấy verification token qua delivery -> verify -> login; lưu accountId, token pair hoặc MFA challenge.
3. Authorize -> me -> PATCH profile -> sessions/devices; thử pageSize=1 và pageSize=101 (400), resource account khác (404).
4. Refresh một lần, thay token pair; dùng lại token cũ (401, session revoked), login lại.
5. Change password -> JWT cũ 401; forgot/reset -> login password mới; password cũ không còn dùng được.
6. Voluntary MFA setup/confirm -> lưu recovery codes -> login -> verify OTP mới; thử OTP replay và recovery code dùng hai lần. Mandatory admin dùng enroll endpoints trước khi có Bearer.
7. Scope đúng -> permissions -> tạo CUSTOM role -> PUT permission set -> grant account -> me/permissions của staff; đổi target sang tenant/company khác phải bị từ chối.
8. Invite -> inspect -> accept/register hoặc login đúng invitee rồi accept; thử wrong email, resend cooldown/token cũ, cancel. Save invitationId/version mới sau resend.
9. Admin list/detail/version -> suspend/reactivate -> lock/unlock -> force session revoke; kiểm JWT/refresh cũ không dùng được. Thử self-disable và last admin protection. Deactivate cuối cùng.
10. Logout và logout-all; client xóa auth state. Ghi nhận correlationId khi lỗi, không ghi secrets.

Catalog bên dưới mô tả mỗi endpoint, body/response, permission/scope/MFA và dữ liệu cần giữ cho bước kế tiếp. Các bước cần external delivery/role provisioning chưa được cấu hình phải ghi **Blocked by environment**, không báo manual pass.

## Phạm vi và client product rule

Đối chiếu implementation và test ngày 01-10-2026. IAM có 58 controller operations và 3 health routes: **61 endpoints**. Ví dụ là dữ liệu giả; không chứa credential local. Source của contract là controller, application validation và DTO thực tế. Không có Company/Association profile API trong IAM.

**WEB:** SUPER_ADMIN, ASSOCIATION_ADMIN, BUSINESS_OWNER, TENANT custom staff, COMPANY custom staff đều được hỗ trợ.

**MOBILE:** BUSINESS_OWNER ONLY. SUPER_ADMIN, ASSOCIATION_ADMIN, TENANT staff và COMPANY staff không thuộc phạm vi Mobile. Đây là quy tắc bề mặt sản phẩm, không thay backend authorization; không dùng User-Agent/X-Client-Type để cấp quyền. Common auth/profile/session/password/optional MFA và effective permissions có Mobile=YES cho Business Owner. Role/staff/invitation/admin management là Web-only. Một account có nhiều role vẫn được server đánh giá theo quyền hiệu lực.

## Base URL, headers và correlation

Direct IAM local để debug backend: `https://localhost:58513`; Swagger `https://localhost:58513/swagger/index.html` chỉ trong Development. Web/Mobile dùng Ocelot `http://localhost:5000/iam`, ví dụ `GET http://localhost:5000/iam/api/accounts/me`. Gateway local gọi `http://localhost:58514`; Docker gọi `http://iam-service:8080` và publish IAM ra host `http://localhost:5100`. Production FE dùng HTTPS Gateway origin do deployment cấp. Path trong catalog tương đối với base URL.

JSON camelCase; Content-Type application/json. Bearer header chỉ nhận access JWT, không nhận refresh/MFA challenge. Không có X-Tenant-ID/X-Company-ID thay scope query/body. X-Correlation-ID tùy chọn, 1–64 ASCII chữ/số hoặc `-_.`; sai thì server tạo ID mới, luôn trả response header. CORS mặc định không cho cross-origin; cấu hình explicit allowed origins. Forwarded headers chỉ tin proxy IP khai báo. Các response identity đặt Cache-Control no-store, Pragma no-cache, nosniff và no-referrer.

## Login và token lifecycle

Login trả HTTP 200 theo ba nhánh:

| Body | FE tiếp theo |
| --- | --- |
| TokenPair có accessToken/refreshToken | Lưu cặp token, lấy profile, chọn scope và lấy effective permissions |
| authenticationStatus=MFA_REQUIRED | Giữ mfaChallengeToken tạm thời, gọi MFA verify hoặc recovery |
| authenticationStatus=MFA_ENROLLMENT_REQUIRED | enroll/totp/setup rồi confirm, chưa được gọi API Bearer |

TokenPair không có authenticationStatus. Request MFA dùng tên **challengeToken**, lấy từ response **mfaChallengeToken**. Challenge có audience/purpose riêng, không phải access token. Enrollment confirm trả `{tokens,recoveryCodes}`.

JWT RS256 mặc định 15 phút, clock skew 30 giây; kiểm issuer/audience/kid/signature/lifetime. JWT có sub/sid/sst và thông tin phương thức MFA, không có quyền/role/email để FE suy quyền. Server kiểm account, stamp, session, device và MFA hiện tại; JWT chưa hết hạn vẫn có thể bị revoke.

Refresh 256 bit, 43 Base64URL, database lưu hash SHA-256. Refresh mặc định tối đa 7 ngày, không vượt session absolute expiry. Mỗi request consume token cũ, phát cặp mới. Reuse thu hồi session và tất cả hậu duệ, kể cả successor vừa phát cho request cạnh tranh.

FE dùng **single-flight refresh**, kể cả giữa các tab. Thay access/refresh nguyên cặp. Không tự phát lại refresh cũ khi timeout vì request trước có thể đã commit. INVALID_REFRESH_TOKEN => xóa auth và login lại. Không refresh loop trên 403 hoặc lỗi login/MFA. Không có context-selection endpoint; lấy tenant/company IDs từ service sở hữu, gửi scope ở từng request. RefreshRequest chỉ có refreshToken, không nhận scope.

Logout/logout-all 204 => clear token/profile/permission cache. Lặp lại với JWT đã revoke có thể 401; vẫn clear local state. Request đã được xác thực trước thời điểm revoke có thể hoàn tất; lần xác thực sau bị chặn. Logout-all ảnh hưởng mọi session/device.

## Account, session và device

Account status: PENDING_VERIFICATION, ACTIVE, LOCKED, SUSPENDED, DEACTIVATED. Login bình thường cần ACTIVE + verified. Sai email/password đều 401 INVALID_CREDENTIALS. Sau 5 lần sai, credential đúng gặp 423 ACCOUNT_TEMPORARILY_LOCKED trong 15 phút. `Account.status=LOCKED` là khóa hành chính, khác `AccountSecurityState.locked_until` tạm thời. Reset password không mở khóa hành chính. DEACTIVATED hiện không có endpoint phục hồi.

Profile chỉ sửa displayName/phone, không sửa email/status/role/company/association. Password change/reset xoay stamp và revoke mọi session; cần login lại.

Session idle 30 phút, absolute 7 ngày, activity update interval 5 phút; refresh không kéo dài absolute lifetime. Device là identifier logic do client cấp, không chứng minh thiết bị vật lý. Identifier tối đa 512, name 150, platform 50, browser 80; thiếu identifier không tạo device. Device bị revoke làm mọi session liên quan mất hiệu lực; login lại cùng identifier bị DEVICE_REVOKED.

## MFA state machine

SUPER_ADMIN/ASSOCIATION_ADMIN bắt buộc MFA; BUSINESS_OWNER không bắt buộc chỉ vì role. Account tự bật MFA vẫn phải challenge. TOTP SHA1, 6 số ASCII, chu kỳ 30 giây, window ±1. Một time-step đã chấp nhận không thể dùng lại ở challenge/session khác. Sau confirm phải chờ mã mới nếu muốn login/reverify.

Setup hết hạn 15 phút; challenge 5 phút. Có 10 recovery codes, mỗi code 128 bit, lưu hash và dùng một lần. Normalization trim ngoài, bỏ `-`, uppercase; không bỏ whitespace bên trong. Seed AES-GCM encrypted, AAD gắn account/factor. FE hiển thị QR/seed/codes một lần, không log hoặc gửi dịch vụ QR công cộng.

Voluntary: login -> me/mfa/totp/setup(currentPassword) -> confirm(factorId,code) -> recoveryCodes + requiresReauthentication=true -> login lại. Mandatory: login challenge -> enroll/setup -> enroll/confirm -> tokens + recoveryCodes. Reset/regenerate/disable cần recent MFA trong 10 phút, currentPassword khi DTO yêu cầu. Reverify OTP mới để làm mới recent MFA. Reset confirm thay factor/codes, buộc login lại. Regenerate trả requiresReauthentication=false. Disable cấm với mandatory policy; thành công revoke session. Không có admin bypass MFA.

## RBAC, role, permission và scope

Ba SYSTEM definitions đều PLATFORM-owned. SUPER_ADMIN assignment PLATFORM id=null; ASSOCIATION_ADMIN assignment TENANT UUID; BUSINESS_OWNER assignment COMPANY UUID. SYSTEM role immutable qua public CUSTOM-role APIs. SYSTEM role provisioning là bootstrap/event nội bộ.

CUSTOM role chỉ TENANT/COMPANY-owned; mã uppercase ASCII A–Z/0–9/underscore, không trùng SYSTEM. Owner quyết định ai sửa định nghĩa; target scope quyết định nơi dùng quyền. TENANT role gán đúng TENANT hoặc UNIT có bằng chứng quan hệ; COMPANY role chỉ COMPANY đó. Adapter UNIT→TENANT authoritative chưa triển khai, suy quan hệ fail closed. Direct UNIT grant đã hợp lệ có thể đánh giá exact-unit. Không truy database service khác.

Đánh giá live: account/session/MFA, Role ACTIVE, Permission ACTIVE, assignment ACTIVE chưa revoke, effectiveFrom/expiresAt, scope. Tenant A không truy Tenant B, Company A không truy Company B; Tenant authority không tự thành Company authority. Không delegate quyền actor không có; phải custom-assignable và khớp owner/target. SUPER_ADMIN vẫn dùng catalog permission, không tin role claim client.

me/permissions có thể trả mảng rỗng cho scope ngoài quyền; FE cache theo account+scope và reload sau mutation/403. Staff chỉ được thao tác khi có permission cụ thể trong matching scope, không phải mọi staff đều quản lý được.

## Validation và pagination

Password default **10–128**, có ASCII A–Z, a–z, 0–9 và ít nhất một ký tự không phải chữ/số/whitespace. Không trim. Policy chung cho register, invited register, reset, change. Startup cho phép minimum ≥8 nhưng không tắt composition, maximum ≤128 và ≥minimum; test/docs dùng default 10. IdentityV3 PBKDF2 salt riêng, work factor default 210000. Login xác minh credential cũ, không áp composition mới lên mật khẩu cũ.

Valid `BizConnect@2026`. Invalid `abcdefgh` (ngắn/thiếu nhóm), `ABCDEFG1!` (ngắn/thiếu thường), `Abcdefgh!` (ngắn/thiếu số), `Abcdefgh1` (ngắn/thiếu đặc biệt). Whitespace không thay ký tự đặc biệt.

Email trim/lowercase ≤320, cú pháp hợp lệ, unique case-insensitive. DisplayName trim 1–150; phone optional ≤30, không ép định dạng Việt Nam. Unknown JSON fields => 400 VALIDATION_ERROR; body mutation ≤16 KiB. UUID malformed JSON/query => 400; route :guid không match => 404. Unsupported enum bị từ chối, không dùng enum zero như fallback.

Page 1–100000, pageSize 1–100, defaults 1/20. Role/assignment/invitation/admin lists trả `{items,pageNumber,pageSize,total}`. Sessions/devices trả **array có phân trang**, không có total; tải trang kế đến khi array ngắn hơn pageSize. Sắp xếp timestamp giảm dần, UUID tie-breaker; offset pagination có thể dịch trang khi dữ liệu mới tới. Permission/effective-permission/role-permission là tập hữu hạn trong catalog 11 quyền, không phải lịch sử vô hạn.

Version gửi giá trị đọc gần nhất, integer không âm. 409 => reload, không tự replay thay đổi. Force session revoke dùng reason nhưng không kiểm version dù dùng chung AdminActionRequest.

## Main workflows và invitation/admin

1. Register -> confidential verification delivery -> verify -> login; register không tự tạo role.
2. Login đúng nhánh -> profile -> scope từ owning service -> effective permissions -> menu.
3. Web: permissions catalog -> CUSTOM role -> PUT permission set (replace toàn bộ) -> grant account đã ACTIVE verified hoặc create invitation.
4. Inspect invitation -> accountExists=true: login đúng email rồi accept; false: accept/register. Registration chỉ token/password/displayName/phone, không cho chọn email/role/scope. Acceptance không trả JWT, login sau đó. Credential account hiện có không bị ghi đè.
5. Resend sau cooldown 5 phút tạo ID/token mới và vô hiệu bản cũ; lifetime default 7 ngày. Expired/cancelled không accept. Inviter authority được revalidate khi accept, không cần inviter còn login.
6. Admin đọc detail/version, nhập reason rồi suspend/reactivate hoặc lock/unlock. State mutation xoay stamp/revoke session; không self-disable hoặc loại SUPER_ADMIN khả dụng cuối. Force revoke giữ status; deactivate là bước cuối vì không có reactivate từ DEACTIVATED.

## ProblemDetails và error-code reference

```json
{"title":"The request could not be completed.","status":400,"code":"INVALID_EMAIL","traceId":"<trace>","correlationId":"iam-demo-01"}
```

Media type application/problem+json. Không phụ thuộc stack/detail/provider message. Routing/infrastructure lỗi có thể không có code nghiệp vụ: fallback theo HTTP. Rate limits theo IP mỗi instance: public auth 20/min, login 10/min, refresh 30/min, MFA 5/min, invitation anonymous/accept 20/min; chưa distributed.

| HTTP | Actual codes | FE action |
| --- | --- | --- |
| 400 | VALIDATION_ERROR, INVALID_EMAIL, INVALID_DISPLAY_NAME, INVALID_PHONE, INVALID_ACTION_TOKEN, INVALID_DEVICE | Sửa input hoặc lấy token mới |
| 400 | PASSWORD_TOO_SHORT, PASSWORD_TOO_LONG, PASSWORD_REQUIRES_UPPERCASE, PASSWORD_REQUIRES_LOWERCASE, PASSWORD_REQUIRES_DIGIT, PASSWORD_REQUIRES_NON_ALPHANUMERIC | Sửa theo policy |
| 400/401 | CURRENT_PASSWORD_INVALID | Password change trả validation; MFA password check trả unauthorized; nhập lại |
| 401 | UNAUTHORIZED, INVALID_CREDENTIALS, INVALID_REFRESH_TOKEN | Phân biệt protected/login/refresh, không loop |
| 403 | EMAIL_VERIFICATION_REQUIRED, ACCOUNT_LOCKED, ACCOUNT_SUSPENDED, ACCOUNT_DEACTIVATED, DEVICE_REVOKED | Theo luồng account/device |
| 423 | ACCOUNT_TEMPORARILY_LOCKED | Chờ temporary lockout |
| 401 | MFA_CHALLENGE_INVALID, MFA_CHALLENGE_ALREADY_COMPLETED, MFA_INVALID_CODE, MFA_CODE_REPLAYED, MFA_RECOVERY_CODE_INVALID, MFA_NOT_ENABLED, MFA_REAUTHENTICATION_REQUIRED | Challenge/mã mới hoặc reverify |
| 403/409/404 | MFA_REQUIRED, MFA_REQUIRED_BY_POLICY (403); MFA_ALREADY_ENABLED (409); MFA_SETUP_NOT_FOUND (404) | Không bypass policy; đọc lại status/setup |
| 400 | INVALID_ROLE_CODE, RESERVED_ROLE_CODE, INVALID_ROLE_OWNER_SCOPE, INVALID_ASSIGNMENT_SCOPE, INVALID_ROLE_NAME, INVALID_ROLE_DESCRIPTION, INVALID_PERMISSIONS, DUPLICATE_PERMISSION_CODE, PERMISSION_SCOPE_MISMATCH | Sửa role/scope/permission |
| 400 | VERSION_REQUIRED, INVALID_PAGINATION, INVALID_ASSIGNMENT_DATES, INVALID_ASSIGNMENT_STATUS, ROLE_INACTIVE | Sửa request |
| 403 | FORBIDDEN, PERMISSION_NOT_ASSIGNABLE, SYSTEM_ROLE_IMMUTABLE | Dừng thao tác thiếu quyền |
| 404 | RESOURCE_NOT_FOUND, ACCOUNT_NOT_FOUND, INVITATION_NOT_FOUND | Có thể resource bị giấu do scope |
| 409 | CONCURRENCY_CONFLICT, EMAIL_ALREADY_REGISTERED, ROLE_CODE_ALREADY_EXISTS, ROLE_ASSIGNMENT_ALREADY_EXISTS | Reload hoặc dùng account/resource hiện có |
| 400/403 | ACCOUNT_NOT_ELIGIBLE | Kiểm verified/ACTIVE và operation |
| 400/409 | INVITATION_INVALID | Token invalid hoặc cancel/resend state conflict |
| 400 | INVITATION_ROLE_INVALID, INVALID_INVITATION_STATUS | Chọn CUSTOM ACTIVE role/filter |
| 403 | INVITATION_EMAIL_MISMATCH, INVITATION_NO_LONGER_AUTHORIZED | Login đúng invitee hoặc liên hệ inviter |
| 409 | INVITATION_ALREADY_PENDING, INVITATION_RESEND_COOLDOWN, EXISTING_ACCOUNT_REQUIRES_SIGN_IN_OR_VERIFICATION, ACCOUNT_ALREADY_EXISTS_USE_SIGN_IN | Chờ cooldown hoặc login/verify account hiện có |
| 400 | ADMIN_REASON_REQUIRED, INVALID_REVOKE_REASON, INVALID_ACCOUNT_FILTER, ACCOUNT_NOT_VERIFIED | Sửa reason/filter hoặc verify |
| 409 | INVALID_ACCOUNT_STATE_TRANSITION, CANNOT_CHANGE_OWN_ADMIN_STATE, LAST_SUPER_ADMIN_PROTECTED | Không retry tự động |
| 429 | RATE_LIMITED | Backoff, tôn trọng Retry-After nếu có |
| 500 | INTERNAL_ERROR | Thông báo chung, gửi correlationId hỗ trợ |

## FE security và internal integrations

Ưu tiên access token trong memory; mobile refresh trong secure OS storage. Backend hiện trả refresh trong JSON, chưa có HttpOnly-cookie/BFF flow. Browser persistence cần quyết định kiến trúc và chống XSS, không tự giả định endpoint cookie. Không ghi password/token/seed/recovery vào analytics, logs, Redux devtools hoặc URL. Link email token phải chuyển vào POST body và xóa khỏi URL/history sau đọc.

**NOT A FRONTEND API:** Inbox, Outbox, IIntegrationEventReceiver, ISystemRoleAssignmentService và contracts/events/iam/v1. Không có public SYSTEM-role provisioning endpoint. Producer identity do transport xác thực, không tin payload tự khai. At-least-once cần consumer idempotent theo eventId. Trusted events: AssociationAdminAccessGrantedV1/RevokedV1 từ platform-tenant-service; BusinessOwnerAccessGrantedV1/RevokedV1 từ company-membership-service.

Production email/Notification sender và broker publisher chưa có adapter cấu hình. Messaging disabled mặc định; enabled với publisher unconfigured làm readiness fail, không giả mark published. gRPC IAM và external scope-relationship adapter chưa triển khai; suite không chứng minh end-to-end của tám service còn lại.

## Endpoint / role / client matrix

| Method | Endpoint | Permission | Scope | SUPER_ADMIN | ASSOCIATION_ADMIN | BUSINESS_OWNER | TENANT STAFF | COMPANY STAFF | Web | Mobile |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| POST | `/api/access-invitations` | iam.access_invitations.manage + iam.role_assignments.manage + delegated permissions | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| GET | `/api/access-invitations` | iam.access_invitations.read | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| GET | `/api/access-invitations/{id}` | iam.access_invitations.read | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/access-invitations/{id}/cancel` | iam.access_invitations.manage | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/access-invitations/{id}/resend` | iam.access_invitations.manage + iam.role_assignments.manage + delegated permissions | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/access-invitations/inspect` | No invitee permission; valid token; accept requires matching verified account email | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | NO |
| POST | `/api/access-invitations/accept` | No invitee permission; valid token; accept requires matching verified account email | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | YES | YES | YES | YES | YES | YES | NO |
| POST | `/api/access-invitations/accept/register` | No invitee permission; valid token; accept requires matching verified account email | CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation. | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | NO |
| GET | `/api/admin/accounts` | iam.accounts.read | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| GET | `/api/admin/accounts/{id}` | iam.accounts.read | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| POST | `/api/admin/accounts/{id}/suspend` | iam.accounts.manage | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| POST | `/api/admin/accounts/{id}/reactivate` | iam.accounts.manage | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| POST | `/api/admin/accounts/{id}/lock` | iam.accounts.manage | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| POST | `/api/admin/accounts/{id}/unlock` | iam.accounts.manage | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| POST | `/api/admin/accounts/{id}/deactivate` | iam.accounts.manage | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| POST | `/api/admin/accounts/{id}/sessions/revoke` | iam.sessions.force_revoke | PLATFORM, null ID | YES | NO | NO | NO | NO | YES | NO |
| POST | `/api/auth/register` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/verify-email` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/resend-verification` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/forgot-password` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/reset-password` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/login` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/refresh` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/logout` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/logout-all` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| GET | `/api/accounts/me/permissions` | None | Explicit scopeType/scopeId; unauthorized scope may return empty effective permissions | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| GET | `/api/accounts/me` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| PATCH | `/api/accounts/me` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/accounts/me/change-password` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| GET | `/api/accounts/me/sessions` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| DELETE | `/api/accounts/me/sessions/{id}` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| GET | `/api/accounts/me/devices` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| DELETE | `/api/accounts/me/devices/{id}` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/mfa/verify` | None | Purpose-bound MFA challenge | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/mfa/recovery` | None | Purpose-bound MFA challenge | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | YES, BUSINESS_OWNER |
| POST | `/api/auth/mfa/enroll/totp/setup` | None | Purpose-bound MFA challenge | YES | YES | NO, role alone | NO, role alone | NO, role alone | YES | NO |
| POST | `/api/auth/mfa/enroll/totp/confirm` | None | Purpose-bound MFA challenge | YES | YES | NO, role alone | NO, role alone | NO, role alone | YES | NO |
| GET | `/api/accounts/me/mfa` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/accounts/me/mfa/totp/setup` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/accounts/me/mfa/totp/confirm` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/accounts/me/mfa/totp/reset` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/accounts/me/mfa/totp/reset/confirm` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/accounts/me/mfa/recovery-codes/regenerate` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| POST | `/api/accounts/me/mfa/reverify` | None | Own account | YES | YES | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| DELETE | `/api/accounts/me/mfa/totp` | None | Own account | NO | NO | YES | YES | YES | YES | YES, BUSINESS_OWNER |
| GET | `/api/permissions` | iam.permissions.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/role-assignments` | iam.role_assignments.manage + iam.roles.read; delegation checks | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| GET | `/api/role-assignments` | iam.role_assignments.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/role-assignments/{id}/revoke` | iam.role_assignments.manage + iam.roles.read; delegation checks | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/roles` | iam.roles.manage | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| GET | `/api/roles` | iam.roles.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| GET | `/api/roles/{id}` | iam.roles.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| PATCH | `/api/roles/{id}` | iam.roles.manage + iam.roles.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/roles/{id}/deactivate` | iam.roles.manage + iam.roles.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| POST | `/api/roles/{id}/activate` | iam.roles.manage + iam.roles.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| GET | `/api/roles/{id}/permissions` | iam.roles.read | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| PUT | `/api/roles/{id}/permissions` | iam.role_permissions.manage + iam.roles.read; every delegated permission | Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it. | YES | YES, scoped TENANT | YES, scoped COMPANY | YES, if permission assigned in matching TENANT/UNIT | YES, if permission assigned in matching COMPANY | YES | NO |
| GET | `/api/system/info` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | NO |
| GET | `/health` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | NO |
| GET | `/health/live` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | NO |
| GET | `/health/ready` | None | None | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | ANONYMOUS | YES | NO |

## Detailed endpoint contracts (61)

Ví dụ dùng dữ liệu giả; thay UUID và mọi placeholder trước Execute. Field rules và DTO reference phía dưới là một phần của từng contract. Success examples là hình dạng minh họa, không phải token hợp lệ.

### E1 — POST /api/access-invitations

Group: Invitation. Purpose: Thực hiện action được đặt tên trong path, theo permission và state của resource.

Bearer required: True. Permission: iam.access_invitations.manage + iam.role_assignments.manage + delegated permissions. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: CreateInvitationRequest.
```json
{"inviteeEmail":"user@example.test","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111"}
```

Validation: inviteeEmail: Canonical email, max 320; required when creating invitation. roleId: Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. targetScopeType: TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. targetScopeId: Nonempty UUID, exact authorized target. 

Success: HTTP 201, DTO InvitationView.
```json
{"invitationId":"11111111-1111-4111-8111-111111111111","inviterAccountId":"11111111-1111-4111-8111-111111111111","inviteeEmail":"user@example.test","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"PENDING","expiresAt":"2030-01-01T00:00:00Z","createdAt":"2030-01-01T00:00:00Z","acceptedByAccountId":null,"acceptedAt":null,"cancelledAt":null,"version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E2 — GET /api/access-invitations

Group: Invitation. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.access_invitations.read. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- targetScopeType: query, ScopeType, required=True, default=. TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM.
- targetScopeId: query, string, required=True, default=. Nonempty UUID, exact authorized target.
- status: query, AccessInvitationStatus, required=False, default=. Defined enum only.
- inviteeEmail: query, string, required=False, default=. Canonical email, max 320; required when creating invitation.
- page: query, integer, required=False, default=1. Default 1, range 1–100000.
- pageSize: query, integer, required=False, default=20. Default 20, range 1–100.

Request DTO: empty.
No body.

Success: HTTP 200, DTO InvitationViewPage.
```json
{"items":[{"invitationId":"11111111-1111-4111-8111-111111111111","inviterAccountId":"11111111-1111-4111-8111-111111111111","inviteeEmail":"user@example.test","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"PENDING","expiresAt":"2030-01-01T00:00:00Z","createdAt":"2030-01-01T00:00:00Z","acceptedByAccountId":null,"acceptedAt":null,"cancelledAt":null,"version":1}],"pageNumber":1,"pageSize":1,"total":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E3 — GET /api/access-invitations/{id}

Group: Invitation. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.access_invitations.read. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: empty.
No body.

Success: HTTP 200, DTO InvitationView.
```json
{"invitationId":"11111111-1111-4111-8111-111111111111","inviterAccountId":"11111111-1111-4111-8111-111111111111","inviteeEmail":"user@example.test","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"PENDING","expiresAt":"2030-01-01T00:00:00Z","createdAt":"2030-01-01T00:00:00Z","acceptedByAccountId":null,"acceptedAt":null,"cancelledAt":null,"version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E4 — POST /api/access-invitations/{id}/cancel

Group: Invitation. Purpose: Hủy invitation theo version.

Bearer required: True. Permission: iam.access_invitations.manage. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: VersionRequest.
```json
{"version":1}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. 

Success: HTTP 200, DTO InvitationView.
```json
{"invitationId":"11111111-1111-4111-8111-111111111111","inviterAccountId":"11111111-1111-4111-8111-111111111111","inviteeEmail":"user@example.test","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"PENDING","expiresAt":"2030-01-01T00:00:00Z","createdAt":"2030-01-01T00:00:00Z","acceptedByAccountId":null,"acceptedAt":null,"cancelledAt":null,"version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E5 — POST /api/access-invitations/{id}/resend

Group: Invitation. Purpose: Hủy invitation cũ, tạo ID/token mới sau cooldown.

Bearer required: True. Permission: iam.access_invitations.manage + iam.role_assignments.manage + delegated permissions. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: VersionRequest.
```json
{"version":1}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. 

Success: HTTP 201, DTO InvitationView.
```json
{"invitationId":"11111111-1111-4111-8111-111111111111","inviterAccountId":"11111111-1111-4111-8111-111111111111","inviteeEmail":"user@example.test","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"PENDING","expiresAt":"2030-01-01T00:00:00Z","createdAt":"2030-01-01T00:00:00Z","acceptedByAccountId":null,"acceptedAt":null,"cancelledAt":null,"version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E6 — POST /api/access-invitations/inspect

Group: Invitation. Purpose: Đọc metadata tối thiểu bằng valid invitation token.

Bearer required: False. Permission: No invitee permission; valid token; accept requires matching verified account email. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: InvitationTokenRequest.
```json
{"token":"\u003ctoken\u003e"}
```

Validation: token: Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. 

Success: HTTP 200, DTO InvitationInspection.
```json
{"valid":true,"inviteeEmail":"user@example.test","role":{"code":"STAFF_VIEWER","name":"Staff viewer"},"targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","expiresAt":"2030-01-01T00:00:00Z","accountExists":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E7 — POST /api/access-invitations/accept

Group: Invitation. Purpose: Account hiện có nhận invitation đúng email, giữ nguyên credential.

Bearer required: True. Permission: No invitee permission; valid token; accept requires matching verified account email. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: InvitationTokenRequest.
```json
{"token":"\u003ctoken\u003e"}
```

Validation: token: Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. 

Success: HTTP 200, DTO InvitationAcceptance.
```json
{"invitationId":"11111111-1111-4111-8111-111111111111","accountId":"11111111-1111-4111-8111-111111111111","assignmentId":"11111111-1111-4111-8111-111111111111","accountCreated":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E8 — POST /api/access-invitations/accept/register

Group: Invitation. Purpose: Tạo verified account theo invitee email cố định và grant CUSTOM role nguyên tử.

Bearer required: False. Permission: No invitee permission; valid token; accept requires matching verified account email. Scope: CUSTOM role; target TENANT/UNIT/COMPANY fixed in invitation.. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: RegisterInvitationRequest.
```json
{"token":"\u003ctoken\u003e","password":"BizConnect@2026","displayName":"Demo User","phone":null}
```

Validation: token: Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. password: New password: default 10–128, ASCII uppercase/lowercase/digit and non-whitespace special character; never trim. Login verifies existing credential. displayName: Required; trim, 1–150. phone: Optional/null; trim, blank becomes null; max 30. 

Success: HTTP 201, DTO InvitationAcceptance.
```json
{"invitationId":"11111111-1111-4111-8111-111111111111","accountId":"11111111-1111-4111-8111-111111111111","assignmentId":"11111111-1111-4111-8111-111111111111","accountCreated":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Expired/cancelled token => 400 INVITATION_INVALID; wrong email => 403 INVITATION_EMAIL_MISMATCH; stale inviter => 403 INVITATION_NO_LONGER_AUTHORIZED. 

Next step / save: Save invitationId/version; resend replaces ID and token. Accept saves accountId/assignmentId; register acceptance contains no JWT. Raw invitation token comes only from confidential delivery.

### E9 — GET /api/admin/accounts

Group: Account administration. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.accounts.read. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- search: query, string, required=False, default=. Optional trim/lowercase, max 320.
- status: query, AccountStatus, required=False, default=. Defined enum only.
- creationSource: query, AccountCreationSource, required=False, default=. SELF_REGISTRATION/INVITATION/BOOTSTRAP.
- emailVerified: query, boolean, required=False, default=. Optional boolean.
- page: query, integer, required=False, default=1. Default 1, range 1–100000.
- pageSize: query, integer, required=False, default=20. Default 20, range 1–100.

Request DTO: empty.
No body.

Success: HTTP 200, DTO AdminAccountViewPage.
```json
{"items":[{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerified":true,"creationSource":"SELF_REGISTRATION","createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z","version":1,"lastSuccessfulLoginAt":null,"mfaEnabled":true,"activeSessionCount":1}],"pageNumber":1,"pageSize":1,"total":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E10 — GET /api/admin/accounts/{id}

Group: Account administration. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.accounts.read. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: empty.
No body.

Success: HTTP 200, DTO AdminAccountDetail.
```json
{"account":{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerified":true,"creationSource":"SELF_REGISTRATION","createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z","version":1,"lastSuccessfulLoginAt":null,"mfaEnabled":true,"activeSessionCount":1},"failedLoginCount":1,"lockedUntil":null,"lastFailedLoginAt":null,"lastMfaFailureAt":null,"effectiveSystemRoles":["\u003c\u003e"]}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E11 — POST /api/admin/accounts/{id}/suspend

Group: Account administration. Purpose: Đình chỉ ACTIVE/LOCKED account, rotate stamp và revoke sessions.

Bearer required: True. Permission: iam.accounts.manage. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: AdminActionRequest.
```json
{"version":1,"reason":"Authorized local security test"}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. reason: Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. 

Success: HTTP 200, DTO AdminAccountView.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerified":true,"creationSource":"SELF_REGISTRATION","createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z","version":1,"lastSuccessfulLoginAt":null,"mfaEnabled":true,"activeSessionCount":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E12 — POST /api/admin/accounts/{id}/reactivate

Group: Account administration. Purpose: Khôi phục SUSPENDED verified account.

Bearer required: True. Permission: iam.accounts.manage. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: AdminActionRequest.
```json
{"version":1,"reason":"Authorized local security test"}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. reason: Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. 

Success: HTTP 200, DTO AdminAccountView.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerified":true,"creationSource":"SELF_REGISTRATION","createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z","version":1,"lastSuccessfulLoginAt":null,"mfaEnabled":true,"activeSessionCount":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E13 — POST /api/admin/accounts/{id}/lock

Group: Account administration. Purpose: Khóa hành chính ACTIVE account.

Bearer required: True. Permission: iam.accounts.manage. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: AdminActionRequest.
```json
{"version":1,"reason":"Authorized local security test"}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. reason: Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. 

Success: HTTP 200, DTO AdminAccountView.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerified":true,"creationSource":"SELF_REGISTRATION","createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z","version":1,"lastSuccessfulLoginAt":null,"mfaEnabled":true,"activeSessionCount":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E14 — POST /api/admin/accounts/{id}/unlock

Group: Account administration. Purpose: Mở khóa LOCKED verified account.

Bearer required: True. Permission: iam.accounts.manage. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: AdminActionRequest.
```json
{"version":1,"reason":"Authorized local security test"}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. reason: Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. 

Success: HTTP 200, DTO AdminAccountView.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerified":true,"creationSource":"SELF_REGISTRATION","createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z","version":1,"lastSuccessfulLoginAt":null,"mfaEnabled":true,"activeSessionCount":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E15 — POST /api/admin/accounts/{id}/deactivate

Group: Account administration. Purpose: Vô hiệu account, không có public restore từ DEACTIVATED.

Bearer required: True. Permission: iam.accounts.manage. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: AdminActionRequest.
```json
{"version":1,"reason":"Authorized local security test"}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. reason: Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. 

Success: HTTP 200, DTO AdminAccountView.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerified":true,"creationSource":"SELF_REGISTRATION","createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z","version":1,"lastSuccessfulLoginAt":null,"mfaEnabled":true,"activeSessionCount":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E16 — POST /api/admin/accounts/{id}/sessions/revoke

Group: Account administration. Purpose: Thu hồi mọi session của target account, giữ status.

Bearer required: True. Permission: iam.sessions.force_revoke. Scope: PLATFORM, null ID. MFA: Mandatory SUPER_ADMIN MFA.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=NO; TENANT STAFF=NO; COMPANY STAFF=NO. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: AdminActionRequest.
```json
{"version":1,"reason":"Authorized local security test"}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. reason: Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. 

Success: HTTP 200, DTO ForceRevokeResult.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","revokedSessionCount":1,"occurredAt":"2030-01-01T00:00:00Z"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Invalid transition/self-disable/last admin => 409; reason required. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E17 — POST /api/auth/register

Group: Account. Purpose: Đăng ký account PENDING_VERIFICATION, chưa có role.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: RegisterRequest.
```json
{"email":"user@example.test","password":"BizConnect@2026","displayName":"Demo User","phone":null}
```

Validation: email: Required; trim/lowercase, valid email, max 320, no CR/LF. password: New password: default 10–128, ASCII uppercase/lowercase/digit and non-whitespace special character; never trim. Login verifies existing credential. displayName: Required; trim, 1–150. phone: Optional/null; trim, blank becomes null; max 30. 

Success: HTTP 201, DTO RegisteredAccount.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","status":"PENDING_VERIFICATION"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E18 — POST /api/auth/verify-email

Group: Account. Purpose: Xác minh email và kích hoạt account.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: VerifyEmailRequest.
```json
{"token":"\u003ctoken\u003e"}
```

Validation: token: Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. 

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E19 — POST /api/auth/resend-verification

Group: Account. Purpose: Gửi lại hướng dẫn xác minh.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: EmailRequest.
```json
{"email":"user@example.test"}
```

Validation: email: Required; trim/lowercase, valid email, max 320, no CR/LF. 

Success: HTTP 202, DTO empty.
Example: {"message":"If the account is eligible, verification instructions will be sent."}

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E20 — POST /api/auth/forgot-password

Group: Account. Purpose: Gửi reset instructions với response chống dò email.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: EmailRequest.
```json
{"email":"user@example.test"}
```

Validation: email: Required; trim/lowercase, valid email, max 320, no CR/LF. 

Success: HTTP 202, DTO empty.
Example: {"message":"If the account is eligible, password reset instructions will be sent."}

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E21 — POST /api/auth/reset-password

Group: Account. Purpose: Đặt password mới, revoke mọi session.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: ResetPasswordRequest.
```json
{"token":"\u003ctoken\u003e","newPassword":"BizConnect@2026"}
```

Validation: token: Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. newPassword: Required; canonical password policy 10–128, ASCII A–Z/a–z/0–9 plus non-whitespace special character. 

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Clear auth when current session is invalidated; login again.

### E22 — POST /api/auth/login

Group: Account. Purpose: Kiểm mật khẩu và chọn TokenPair hoặc MFA challenge.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: LoginRequest.
```json
{"email":"user@example.test","password":"BizConnect@2026","device":{"identifier":null,"name":null,"platform":null,"browser":null}}
```

Validation: email: Required; trim/lowercase, valid email, max 320, no CR/LF. password: New password: default 10–128, ASCII uppercase/lowercase/digit and non-whitespace special character; never trim. Login verifies existing credential. device: Optional LoginDevice; absent identifier means no device record. 

Success: HTTP 200, DTO TokenPair / MfaChallengeResult.
```json
{"accessToken":"\u003caccessToken\u003e","refreshToken":"\u003crefreshToken\u003e","tokenType":"Bearer","accessTokenExpiresAt":"2030-01-01T00:00:00Z","refreshTokenExpiresAt":"2030-01-01T00:00:00Z","sessionId":"11111111-1111-4111-8111-111111111111"}
```
Alternative 200: {"authenticationStatus":"MFA_REQUIRED","mfaChallengeToken":"<challenge>","challengeExpiresAt":"2030-01-01T00:05:00Z","availableMethods":["TOTP","RECOVERY_CODE"]}. Enrollment uses MFA_ENROLLMENT_REQUIRED and ["TOTP_ENROLLMENT"]. TokenPair has no authenticationStatus.

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Atomically replace accessToken/refreshToken, save expiry/sessionId; login challenge follows MFA flow instead. Never reuse old refresh token.

### E23 — POST /api/auth/refresh

Group: Account. Purpose: Rotate refresh token một lần.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: RefreshRequest.
```json
{"refreshToken":"\u003crefreshToken\u003e"}
```

Validation: refreshToken: Required; 43 Base64URL characters; rotation single-use, reuse revokes session. 

Success: HTTP 200, DTO TokenPair.
```json
{"accessToken":"\u003caccessToken\u003e","refreshToken":"\u003crefreshToken\u003e","tokenType":"Bearer","accessTokenExpiresAt":"2030-01-01T00:00:00Z","refreshTokenExpiresAt":"2030-01-01T00:00:00Z","sessionId":"11111111-1111-4111-8111-111111111111"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Consumed/expired token => 401 INVALID_REFRESH_TOKEN; reuse revokes winner successor too. 

Next step / save: Atomically replace accessToken/refreshToken, save expiry/sessionId; login challenge follows MFA flow instead. Never reuse old refresh token.

### E24 — POST /api/auth/logout

Group: Account. Purpose: Thu hồi session hiện tại.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Clear auth when current session is invalidated; login again.

### E25 — POST /api/auth/logout-all

Group: Account. Purpose: Thu hồi tất cả session của mình.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Clear auth when current session is invalidated; login again.

### E26 — GET /api/accounts/me/permissions

Group: Account. Purpose: Đọc quyền/roles hiệu lực theo scope được chọn.

Bearer required: True. Permission: None. Scope: Explicit scopeType/scopeId; unauthorized scope may return empty effective permissions. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- scopeType: query, ScopeType, required=True, default=. Required supported scope enum.
- scopeId: query, string, required=False, default=. PLATFORM null; other scope requires nonempty UUID.

Request DTO: empty.
No body.

Success: HTTP 200, DTO EffectivePermissions.
```json
{"scopeType":"TENANT","scopeId":null,"roles":[{"code":"STAFF_VIEWER","type":"CUSTOM"}],"permissions":["\u003c\u003e"],"mfaVerified":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E27 — GET /api/accounts/me

Group: Account. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 200, DTO AccountProfile.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerifiedAt":null,"createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E28 — PATCH /api/accounts/me

Group: Account. Purpose: Cập nhật các field trong request DTO của resource.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: UpdateProfileRequest.
```json
{"displayName":"Demo User","phone":null}
```

Validation: displayName: Required; trim, 1–150. phone: Optional/null; trim, blank becomes null; max 30. 

Success: HTTP 200, DTO AccountProfile.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","email":"user@example.test","displayName":"Demo User","phone":null,"status":"ACTIVE","emailVerifiedAt":null,"createdAt":"2030-01-01T00:00:00Z","updatedAt":"2030-01-01T00:00:00Z"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E29 — POST /api/accounts/me/change-password

Group: Account. Purpose: Thực hiện action được đặt tên trong path, theo permission và state của resource.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: ChangePasswordRequest.
```json
{"currentPassword":"BizConnect@2026","newPassword":"BizConnect@2026"}
```

Validation: currentPassword: Correct current credential; max 128, never trim. newPassword: Required; canonical password policy 10–128, ASCII A–Z/a–z/0–9 plus non-whitespace special character. 

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Clear auth when current session is invalidated; login again.

### E30 — GET /api/accounts/me/sessions

Group: Account. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- page: query, integer, required=False, default=1. Default 1, range 1–100000.
- pageSize: query, integer, required=False, default=20. Default 20, range 1–100.

Request DTO: empty.
No body.

Success: HTTP 200, DTO SessionView[].
```json
{"sessionId":"11111111-1111-4111-8111-111111111111","deviceId":null,"deviceName":null,"platform":null,"browser":null,"ipAddress":null,"createdAt":"2030-01-01T00:00:00Z","lastSeenAt":"2030-01-01T00:00:00Z","idleExpiresAt":"2030-01-01T00:00:00Z","absoluteExpiresAt":"2030-01-01T00:00:00Z","mfaVerified":true,"revokedAt":null,"isCurrent":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E31 — DELETE /api/accounts/me/sessions/{id}

Group: Account. Purpose: Thu hồi resource/session/device/factor được chỉ định.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: empty.
No body.

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E32 — GET /api/accounts/me/devices

Group: Account. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- page: query, integer, required=False, default=1. Default 1, range 1–100000.
- pageSize: query, integer, required=False, default=20. Default 20, range 1–100.

Request DTO: empty.
No body.

Success: HTTP 200, DTO DeviceView[].
```json
{"deviceId":"11111111-1111-4111-8111-111111111111","deviceName":null,"platform":null,"browser":null,"firstSeenAt":"2030-01-01T00:00:00Z","lastSeenAt":"2030-01-01T00:00:00Z","revokedAt":null}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E33 — DELETE /api/accounts/me/devices/{id}

Group: Account. Purpose: Thu hồi resource/session/device/factor được chỉ định.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: empty.
No body.

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E34 — POST /api/auth/mfa/verify

Group: MFA. Purpose: Hoàn tất login bằng challenge và OTP.

Bearer required: False. Permission: None. Scope: Purpose-bound MFA challenge. MFA: Challenge + OTP/recovery; challenge is not Bearer.

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaChallengeRequest.
```json
{"challengeToken":"\u003cchallengeToken\u003e","code":"\u003ccurrent-6-digit-OTP\u003e"}
```

Validation: challengeToken: Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. code: Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. 

Success: HTTP 200, DTO TokenPair.
```json
{"accessToken":"\u003caccessToken\u003e","refreshToken":"\u003crefreshToken\u003e","tokenType":"Bearer","accessTokenExpiresAt":"2030-01-01T00:00:00Z","refreshTokenExpiresAt":"2030-01-01T00:00:00Z","sessionId":"11111111-1111-4111-8111-111111111111"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E35 — POST /api/auth/mfa/recovery

Group: MFA. Purpose: Hoàn tất login bằng recovery code một lần.

Bearer required: False. Permission: None. Scope: Purpose-bound MFA challenge. MFA: Challenge + OTP/recovery; challenge is not Bearer.

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaRecoveryRequest.
```json
{"challengeToken":"\u003cchallengeToken\u003e","recoveryCode":"\u003crecoveryCode\u003e"}
```

Validation: challengeToken: Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. recoveryCode: Max 128; trim outside, remove hyphens, uppercase; exactly 32 hex digits after normalization; single-use. 

Success: HTTP 200, DTO TokenPair.
```json
{"accessToken":"\u003caccessToken\u003e","refreshToken":"\u003crefreshToken\u003e","tokenType":"Bearer","accessTokenExpiresAt":"2030-01-01T00:00:00Z","refreshTokenExpiresAt":"2030-01-01T00:00:00Z","sessionId":"11111111-1111-4111-8111-111111111111"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E36 — POST /api/auth/mfa/enroll/totp/setup

Group: MFA. Purpose: Tạo TOTP setup bằng mandatory enrollment challenge.

Bearer required: False. Permission: None. Scope: Purpose-bound MFA challenge. MFA: MFA_ENROLLMENT_REQUIRED challenge.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=NO, role alone; TENANT STAFF=NO, role alone; COMPANY STAFF=NO, role alone. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaEnrollRequest.
```json
{"challengeToken":"\u003cchallengeToken\u003e"}
```

Validation: challengeToken: Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. 

Success: HTTP 200, DTO MfaSetupResult.
```json
{"factorId":"11111111-1111-4111-8111-111111111111","manualKey":"\u003cmanualKey\u003e","otpauthUri":"\u003cotpauthUri\u003e","issuer":"BizConnect","accountName":"user@example.test","digits":6,"period":30}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E37 — POST /api/auth/mfa/enroll/totp/confirm

Group: MFA. Purpose: Hoàn tất mandatory enrollment, trả tokens và recoveryCodes.

Bearer required: False. Permission: None. Scope: Purpose-bound MFA challenge. MFA: MFA_ENROLLMENT_REQUIRED challenge.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=NO, role alone; TENANT STAFF=NO, role alone; COMPANY STAFF=NO, role alone. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaEnrollConfirmRequest.
```json
{"challengeToken":"\u003cchallengeToken\u003e","factorId":"11111111-1111-4111-8111-111111111111","code":"\u003ccurrent-6-digit-OTP\u003e"}
```

Validation: challengeToken: Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. factorId: UUID of pending factor owned by account; setup expires after 15 minutes. code: Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. 

Success: HTTP 200, DTO MfaEnrollmentResult.
```json
{"tokens":{"accessToken":"\u003caccessToken\u003e","refreshToken":"\u003crefreshToken\u003e","tokenType":"Bearer","accessTokenExpiresAt":"2030-01-01T00:00:00Z","refreshTokenExpiresAt":"2030-01-01T00:00:00Z","sessionId":"11111111-1111-4111-8111-111111111111"},"recoveryCodes":["\u003c\u003e"]}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E38 — GET /api/accounts/me/mfa

Group: MFA. Purpose: Đọc enabled, factor verification time, recovery count và mandatory policy.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 200, DTO MfaStatus.
```json
{"enabled":true,"factorType":null,"verifiedAt":null,"recoveryCodesRemaining":1,"requiredByPolicy":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E39 — POST /api/accounts/me/mfa/totp/setup

Group: MFA. Purpose: Khởi tạo voluntary TOTP setup sau kiểm password.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaPasswordRequest.
```json
{"currentPassword":"BizConnect@2026"}
```

Validation: currentPassword: Correct current credential; max 128, never trim. 

Success: HTTP 200, DTO MfaSetupResult.
```json
{"factorId":"11111111-1111-4111-8111-111111111111","manualKey":"\u003cmanualKey\u003e","otpauthUri":"\u003cotpauthUri\u003e","issuer":"BizConnect","accountName":"user@example.test","digits":6,"period":30}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E40 — POST /api/accounts/me/mfa/totp/confirm

Group: MFA. Purpose: Kích hoạt voluntary TOTP, thu hồi session, trả recovery codes.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaConfirmRequest.
```json
{"factorId":"11111111-1111-4111-8111-111111111111","code":"\u003ccurrent-6-digit-OTP\u003e"}
```

Validation: factorId: UUID of pending factor owned by account; setup expires after 15 minutes. code: Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. 

Success: HTTP 200, DTO MfaRecoveryResult.
```json
{"recoveryCodes":["\u003c\u003e"],"requiresReauthentication":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E41 — POST /api/accounts/me/mfa/totp/reset

Group: MFA. Purpose: Tạo factor thay thế với recent MFA và password.

Bearer required: True. Permission: None. Scope: Own account. MFA: Recent MFA within 10 minutes; currentPassword when present; disable prohibited by mandatory policy.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaPasswordRequest.
```json
{"currentPassword":"BizConnect@2026"}
```

Validation: currentPassword: Correct current credential; max 128, never trim. 

Success: HTTP 200, DTO MfaSetupResult.
```json
{"factorId":"11111111-1111-4111-8111-111111111111","manualKey":"\u003cmanualKey\u003e","otpauthUri":"\u003cotpauthUri\u003e","issuer":"BizConnect","accountName":"user@example.test","digits":6,"period":30}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E42 — POST /api/accounts/me/mfa/totp/reset/confirm

Group: MFA. Purpose: Kích hoạt factor thay thế và buộc login lại.

Bearer required: True. Permission: None. Scope: Own account. MFA: Recent MFA within 10 minutes; currentPassword when present; disable prohibited by mandatory policy.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaConfirmRequest.
```json
{"factorId":"11111111-1111-4111-8111-111111111111","code":"\u003ccurrent-6-digit-OTP\u003e"}
```

Validation: factorId: UUID of pending factor owned by account; setup expires after 15 minutes. code: Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. 

Success: HTTP 200, DTO MfaRecoveryResult.
```json
{"recoveryCodes":["\u003c\u003e"],"requiresReauthentication":true}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E43 — POST /api/accounts/me/mfa/recovery-codes/regenerate

Group: MFA. Purpose: Thay toàn bộ recovery codes, vô hiệu codes cũ.

Bearer required: True. Permission: None. Scope: Own account. MFA: Recent MFA within 10 minutes; currentPassword when present; disable prohibited by mandatory policy.

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaPasswordRequest.
```json
{"currentPassword":"BizConnect@2026"}
```

Validation: currentPassword: Correct current credential; max 128, never trim. 

Success: HTTP 200, DTO MfaRecoveryResult.
```json
{"recoveryCodes":["\u003c\u003e"],"requiresReauthentication":false}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E44 — POST /api/accounts/me/mfa/reverify

Group: MFA. Purpose: Làm mới recent MFA bằng OTP chưa dùng.

Bearer required: True. Permission: None. Scope: Own account. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaCodeRequest.
```json
{"code":"\u003ccurrent-6-digit-OTP\u003e"}
```

Validation: code: Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. 

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E45 — DELETE /api/accounts/me/mfa/totp

Group: MFA. Purpose: Tắt voluntary MFA và thu hồi session, không cho mandatory policy.

Bearer required: True. Permission: None. Scope: Own account. MFA: Recent MFA within 10 minutes; currentPassword when present; disable prohibited by mandatory policy.

Role applicability: SUPER_ADMIN=NO; ASSOCIATION_ADMIN=NO; BUSINESS_OWNER=YES; TENANT STAFF=YES; COMPANY STAFF=YES. Web=YES; Mobile=YES, BUSINESS_OWNER.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: MfaPasswordRequest.
```json
{"currentPassword":"BizConnect@2026"}
```

Validation: currentPassword: Correct current credential; max 128, never trim. 

Success: HTTP 204, DTO empty.
Empty body; do not call response.json().

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. Wrong/replayed OTP => 401 MFA_INVALID_CODE/MFA_CODE_REPLAYED; expired challenge => MFA_CHALLENGE_INVALID; mandatory disable => 403 MFA_REQUIRED_BY_POLICY. 

Next step / save: Keep challengeToken/factorId only for current flow; show manualKey/otpauthUri/recoveryCodes once, never log. Enrollment returns tokens; requiresReauthentication=true means clear auth and login again.

### E46 — GET /api/permissions

Group: RBAC. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.permissions.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- scopeType: query, ScopeType, required=True, default=. Required supported scope enum.
- scopeId: query, string, required=False, default=. PLATFORM null; other scope requires nonempty UUID.

Request DTO: empty.
No body.

Success: HTTP 200, DTO PermissionView[].
```json
{"code":"iam.roles.read","name":"Staff viewer","description":null,"serviceName":"\u003cserviceName\u003e","isCustomAssignable":true,"allowedScopes":["TENANT"],"status":"ACTIVE"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E47 — POST /api/role-assignments

Group: RBAC. Purpose: Thực hiện action được đặt tên trong path, theo permission và state của resource.

Bearer required: True. Permission: iam.role_assignments.manage + iam.roles.read; delegation checks. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: GrantRoleRequest.
```json
{"accountId":"11111111-1111-4111-8111-111111111111","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","effectiveFrom":null,"expiresAt":null}
```

Validation: accountId: Target account UUID; grants require ACTIVE verified account. roleId: Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. targetScopeType: TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. targetScopeId: Nonempty UUID, exact authorized target. effectiveFrom: Optional ISO timestamp; null means now; converted to UTC. expiresAt: Optional for assignment; if supplied must be after effectiveFrom and now. 

Success: HTTP 201, DTO AssignmentView.
```json
{"assignmentId":"11111111-1111-4111-8111-111111111111","accountId":"11111111-1111-4111-8111-111111111111","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","effectiveFrom":"2030-01-01T00:00:00Z","expiresAt":null,"revokedAt":null,"revokedByAccountId":null,"revokeReason":null,"grantSourceType":"MANUAL","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E48 — GET /api/role-assignments

Group: RBAC. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.role_assignments.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- scopeType: query, ScopeType, required=True, default=. Required supported scope enum.
- scopeId: query, string, required=False, default=. PLATFORM null; other scope requires nonempty UUID.
- accountId: query, string, required=False, default=. Target account UUID; grants require ACTIVE verified account.
- roleId: query, string, required=False, default=. Existing ACTIVE CUSTOM role in authorized scope for grants/invitations.
- status: query, RoleAssignmentStatus, required=False, default=. Defined enum only.
- page: query, integer, required=False, default=1. Default 1, range 1–100000.
- pageSize: query, integer, required=False, default=20. Default 20, range 1–100.

Request DTO: empty.
No body.

Success: HTTP 200, DTO AssignmentViewPage.
```json
{"items":[{"assignmentId":"11111111-1111-4111-8111-111111111111","accountId":"11111111-1111-4111-8111-111111111111","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","effectiveFrom":"2030-01-01T00:00:00Z","expiresAt":null,"revokedAt":null,"revokedByAccountId":null,"revokeReason":null,"grantSourceType":"MANUAL","version":1}],"pageNumber":1,"pageSize":1,"total":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E49 — POST /api/role-assignments/{id}/revoke

Group: RBAC. Purpose: Thu hồi CUSTOM assignment, quyền mất hiệu lực ngay.

Bearer required: True. Permission: iam.role_assignments.manage + iam.roles.read; delegation checks. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: RevokeRoleRequest.
```json
{"version":1,"reason":null}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. reason: Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. 

Success: HTTP 200, DTO AssignmentView.
```json
{"assignmentId":"11111111-1111-4111-8111-111111111111","accountId":"11111111-1111-4111-8111-111111111111","roleId":"11111111-1111-4111-8111-111111111111","targetScopeType":"TENANT","targetScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","effectiveFrom":"2030-01-01T00:00:00Z","expiresAt":null,"revokedAt":null,"revokedByAccountId":null,"revokeReason":null,"grantSourceType":"MANUAL","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E50 — POST /api/roles

Group: RBAC. Purpose: Thực hiện action được đặt tên trong path, theo permission và state của resource.

Bearer required: True. Permission: iam.roles.manage. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: CreateRoleRequest.
```json
{"code":"STAFF_VIEWER","name":"Staff viewer","description":null,"ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111"}
```

Validation: code: Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. name: Role name trim 1–150; device name optional max 150. description: Optional/null; max 2000 before trim. ownerScopeType: CUSTOM create: TENANT or COMPANY. Read may use PLATFORM. ownerScopeId: Required nonempty UUID for TENANT/COMPANY; PLATFORM must be null. 

Success: HTTP 201, DTO RoleView.
```json
{"roleId":"11111111-1111-4111-8111-111111111111","code":"STAFF_VIEWER","name":"Staff viewer","description":null,"roleType":"CUSTOM","ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E51 — GET /api/roles

Group: RBAC. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.roles.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- ownerScopeType: query, OwnerScopeType, required=True, default=. CUSTOM create: TENANT or COMPANY. Read may use PLATFORM.
- ownerScopeId: query, string, required=False, default=. Required nonempty UUID for TENANT/COMPANY; PLATFORM must be null.
- page: query, integer, required=False, default=1. Default 1, range 1–100000.
- pageSize: query, integer, required=False, default=20. Default 20, range 1–100.

Request DTO: empty.
No body.

Success: HTTP 200, DTO RoleViewPage.
```json
{"items":[{"roleId":"11111111-1111-4111-8111-111111111111","code":"STAFF_VIEWER","name":"Staff viewer","description":null,"roleType":"CUSTOM","ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","version":1}],"pageNumber":1,"pageSize":1,"total":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E52 — GET /api/roles/{id}

Group: RBAC. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.roles.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: empty.
No body.

Success: HTTP 200, DTO RoleView.
```json
{"roleId":"11111111-1111-4111-8111-111111111111","code":"STAFF_VIEWER","name":"Staff viewer","description":null,"roleType":"CUSTOM","ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E53 — PATCH /api/roles/{id}

Group: RBAC. Purpose: Cập nhật các field trong request DTO của resource.

Bearer required: True. Permission: iam.roles.manage + iam.roles.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: UpdateRoleRequest.
```json
{"version":1,"name":"Staff viewer","description":null}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. name: Role name trim 1–150; device name optional max 150. description: Optional/null; max 2000 before trim. 

Success: HTTP 200, DTO RoleView.
```json
{"roleId":"11111111-1111-4111-8111-111111111111","code":"STAFF_VIEWER","name":"Staff viewer","description":null,"roleType":"CUSTOM","ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E54 — POST /api/roles/{id}/deactivate

Group: RBAC. Purpose: Vô hiệu CUSTOM role và quyền hiệu lực.

Bearer required: True. Permission: iam.roles.manage + iam.roles.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: VersionRequest.
```json
{"version":1}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. 

Success: HTTP 200, DTO RoleView.
```json
{"roleId":"11111111-1111-4111-8111-111111111111","code":"STAFF_VIEWER","name":"Staff viewer","description":null,"roleType":"CUSTOM","ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E55 — POST /api/roles/{id}/activate

Group: RBAC. Purpose: Kích hoạt CUSTOM role và revalidate delegation.

Bearer required: True. Permission: iam.roles.manage + iam.roles.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: VersionRequest.
```json
{"version":1}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. 

Success: HTTP 200, DTO RoleView.
```json
{"roleId":"11111111-1111-4111-8111-111111111111","code":"STAFF_VIEWER","name":"Staff viewer","description":null,"roleType":"CUSTOM","ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E56 — GET /api/roles/{id}/permissions

Group: RBAC. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: True. Permission: iam.roles.read. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: empty.
No body.

Success: HTTP 200, DTO PermissionView[].
```json
{"code":"iam.roles.read","name":"Staff viewer","description":null,"serviceName":"\u003cserviceName\u003e","isCustomAssignable":true,"allowedScopes":["TENANT"],"status":"ACTIVE"}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E57 — PUT /api/roles/{id}/permissions

Group: RBAC. Purpose: Thay toàn bộ permission set của role.

Bearer required: True. Permission: iam.role_permissions.manage + iam.roles.read; every delegated permission. Scope: Role owner TENANT/COMPANY; assignment target TENANT/UNIT/COMPANY; PLATFORM only where read supports it.. MFA: SA/AA must complete MFA; any voluntarily enabled MFA applies at login..

Role applicability: SUPER_ADMIN=YES; ASSOCIATION_ADMIN=YES, scoped TENANT; BUSINESS_OWNER=YES, scoped COMPANY; TENANT STAFF=YES, if permission assigned in matching TENANT/UNIT; COMPANY STAFF=YES, if permission assigned in matching COMPANY. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
- id: path, string, required=True, default=. Resource UUID; malformed route UUID returns 404.

Request DTO: RolePermissionsRequest.
```json
{"version":1,"permissionCodes":["\u003c\u003e"]}
```

Validation: version: Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. permissionCodes: At most 100 distinct nonblank codes; ACTIVE, custom-assignable, possessed by actor in owner and target scope; empty list removes all. 

Success: HTTP 200, DTO RoleView.
```json
{"roleId":"11111111-1111-4111-8111-111111111111","code":"STAFF_VIEWER","name":"Staff viewer","description":null,"roleType":"CUSTOM","ownerScopeType":"TENANT","ownerScopeId":"11111111-1111-4111-8111-111111111111","status":"ACTIVE","version":1}
```

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E58 — GET /api/system/info

Group: Operations. Purpose: Đọc resource/list được chỉ định, trong phạm vi được phép.

Bearer required: False. Permission: None. Scope: None. MFA: None; login selects token or MFA challenge..

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 200, DTO empty.
Example: {"service":"IAM","status":"Running"}

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E59 — GET /health

Group: Operations. Purpose: Liveness tiến trình, không kiểm database.

Bearer required: False. Permission: None. Scope: None. MFA: None.

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 200, DTO empty.
text/plain: Healthy. /health/ready returns 503 Unhealthy on required dependency/schema failure; liveness does not test DB.

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E60 — GET /health/live

Group: Operations. Purpose: Liveness tiến trình, không kiểm database.

Bearer required: False. Permission: None. Scope: None. MFA: None.

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 200, DTO empty.
text/plain: Healthy. /health/ready returns 503 Unhealthy on required dependency/schema failure; liveness does not test DB.

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

### E61 — GET /health/ready

Group: Operations. Purpose: Kiểm database/schema/keys và required transport, 503 nếu không sẵn sàng.

Bearer required: False. Permission: None. Scope: None. MFA: None.

Role applicability: SUPER_ADMIN=ANONYMOUS; ASSOCIATION_ADMIN=ANONYMOUS; BUSINESS_OWNER=ANONYMOUS; TENANT STAFF=ANONYMOUS; COMPANY STAFF=ANONYMOUS. Web=YES; Mobile=NO.

Headers: Accept application/json (health: text/plain); Content-Type application/json for body; X-Correlation-ID optional; Authorization: Bearer <accessToken> when required.

Path/query:
None.

Request DTO: empty.
No body.

Success: HTTP 200, DTO empty.
text/plain: Healthy. /health/ready returns 503 Unhealthy on required dependency/schema failure; liveness does not test DB.

Useful negative checks: invalid JSON/unknown fields or query => 400; missing/invalid Bearer on protected route => 401; insufficient scope/permission/MFA => 403, hidden resource => 404; stale version or duplicate => 409 where applicable. 

Next step / save: Save returned resource ID and version for following operations; reload effective permissions after RBAC changes. Do not treat example IDs as existing data.

## DTO reference

All fields use camelCase. Response fields are always serialized; nullability below is from compiled DTO metadata. Request requiredness follows field rules; nullable version is still required by versioned mutation. Permission arrays default empty, null is rejected. No field absent from request DTO may be sent.

### AccountProfile

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| accountId | string uuid | False | Target account UUID; grants require ACTIVE verified account. |
| email | string  | False | Required; trim/lowercase, valid email, max 320, no CR/LF. |
| displayName | string  | False | Required; trim, 1–150. |
| phone | string  | True | Optional/null; trim, blank becomes null; max 30. |
| status | string  | False | Defined enum only. |
| emailVerifiedAt | string date-time | True | Response value: emailVerifiedAt. Secret-bearing token/seed/code fields must not be logged. |
| createdAt | string date-time | False | Response value: createdAt. Secret-bearing token/seed/code fields must not be logged. |
| updatedAt | string date-time | False | Response value: updatedAt. Secret-bearing token/seed/code fields must not be logged. |

### AdminAccountDetail

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| account | AdminAccountView  | False | Response value: account. Secret-bearing token/seed/code fields must not be logged. |
| failedLoginCount | integer int32 | False | Response value: failedLoginCount. Secret-bearing token/seed/code fields must not be logged. |
| lockedUntil | string date-time | True | Response value: lockedUntil. Secret-bearing token/seed/code fields must not be logged. |
| lastFailedLoginAt | string date-time | True | Response value: lastFailedLoginAt. Secret-bearing token/seed/code fields must not be logged. |
| lastMfaFailureAt | string date-time | True | Response value: lastMfaFailureAt. Secret-bearing token/seed/code fields must not be logged. |
| effectiveSystemRoles | string[]  | False | Response value: effectiveSystemRoles. Secret-bearing token/seed/code fields must not be logged. |

### AdminAccountView

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| accountId | string uuid | False | Target account UUID; grants require ACTIVE verified account. |
| email | string  | False | Required; trim/lowercase, valid email, max 320, no CR/LF. |
| displayName | string  | False | Required; trim, 1–150. |
| phone | string  | True | Optional/null; trim, blank becomes null; max 30. |
| status | string  | False | Defined enum only. |
| emailVerified | boolean  | False | Optional boolean. |
| creationSource | string  | False | SELF_REGISTRATION/INVITATION/BOOTSTRAP. |
| createdAt | string date-time | False | Response value: createdAt. Secret-bearing token/seed/code fields must not be logged. |
| updatedAt | string date-time | False | Response value: updatedAt. Secret-bearing token/seed/code fields must not be logged. |
| version | integer int64 | False | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |
| lastSuccessfulLoginAt | string date-time | True | Response value: lastSuccessfulLoginAt. Secret-bearing token/seed/code fields must not be logged. |
| mfaEnabled | boolean  | False | Response value: mfaEnabled. Secret-bearing token/seed/code fields must not be logged. |
| activeSessionCount | integer int32 | False | Response value: activeSessionCount. Secret-bearing token/seed/code fields must not be logged. |

### AdminAccountViewPage

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| items | AdminAccountView[]  | True | Response value: items. Secret-bearing token/seed/code fields must not be logged. |
| pageNumber | integer int32 | False | Response value: pageNumber. Secret-bearing token/seed/code fields must not be logged. |
| pageSize | integer int32 | False | Default 20, range 1–100. |
| total | integer int32 | False | Response value: total. Secret-bearing token/seed/code fields must not be logged. |

### AdminActionRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| version | integer int64 | True | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |
| reason | string  | False | Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. |

### AssignmentView

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| assignmentId | string uuid | False | Response value: assignmentId. Secret-bearing token/seed/code fields must not be logged. |
| accountId | string uuid | False | Target account UUID; grants require ACTIVE verified account. |
| roleId | string uuid | False | Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. |
| targetScopeType | ScopeType  | False | TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. |
| targetScopeId | string uuid | True | Nonempty UUID, exact authorized target. |
| status | string  | False | Defined enum only. |
| effectiveFrom | string date-time | False | Optional ISO timestamp; null means now; converted to UTC. |
| expiresAt | string date-time | True | Optional for assignment; if supplied must be after effectiveFrom and now. |
| revokedAt | string date-time | True | Response value: revokedAt. Secret-bearing token/seed/code fields must not be logged. |
| revokedByAccountId | string uuid | True | Response value: revokedByAccountId. Secret-bearing token/seed/code fields must not be logged. |
| revokeReason | string  | True | Response value: revokeReason. Secret-bearing token/seed/code fields must not be logged. |
| grantSourceType | string  | False | Response value: grantSourceType. Secret-bearing token/seed/code fields must not be logged. |
| version | integer int64 | False | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |

### AssignmentViewPage

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| items | AssignmentView[]  | True | Response value: items. Secret-bearing token/seed/code fields must not be logged. |
| pageNumber | integer int32 | False | Response value: pageNumber. Secret-bearing token/seed/code fields must not be logged. |
| pageSize | integer int32 | False | Default 20, range 1–100. |
| total | integer int32 | False | Response value: total. Secret-bearing token/seed/code fields must not be logged. |

### ChangePasswordRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| currentPassword | string  | False | Correct current credential; max 128, never trim. |
| newPassword | string  | False | Required; canonical password policy 10–128, ASCII A–Z/a–z/0–9 plus non-whitespace special character. |

### CreateInvitationRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| inviteeEmail | string  | False | Canonical email, max 320; required when creating invitation. |
| roleId | string uuid | False | Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. |
| targetScopeType | ScopeType  | False | TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. |
| targetScopeId | string uuid | False | Nonempty UUID, exact authorized target. |

### CreateRoleRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |
| name | string  | False | Role name trim 1–150; device name optional max 150. |
| description | string  | True | Optional/null; max 2000 before trim. |
| ownerScopeType | OwnerScopeType  | False | CUSTOM create: TENANT or COMPANY. Read may use PLATFORM. |
| ownerScopeId | string uuid | True | Required nonempty UUID for TENANT/COMPANY; PLATFORM must be null. |

### DeviceView

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| deviceId | string uuid | False | Response value: deviceId. Secret-bearing token/seed/code fields must not be logged. |
| deviceName | string  | True | Response value: deviceName. Secret-bearing token/seed/code fields must not be logged. |
| platform | string  | True | Optional max 50. |
| browser | string  | True | Optional max 80. |
| firstSeenAt | string date-time | False | Response value: firstSeenAt. Secret-bearing token/seed/code fields must not be logged. |
| lastSeenAt | string date-time | False | Response value: lastSeenAt. Secret-bearing token/seed/code fields must not be logged. |
| revokedAt | string date-time | True | Response value: revokedAt. Secret-bearing token/seed/code fields must not be logged. |

### EffectivePermissions

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| scopeType | ScopeType  | False | Required supported scope enum. |
| scopeId | string uuid | True | PLATFORM null; other scope requires nonempty UUID. |
| roles | EffectiveRole[]  | False | Response value: roles. Secret-bearing token/seed/code fields must not be logged. |
| permissions | string[]  | False | Response value: permissions. Secret-bearing token/seed/code fields must not be logged. |
| mfaVerified | boolean  | False | Response value: mfaVerified. Secret-bearing token/seed/code fields must not be logged. |

### EffectiveRole

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |
| type | string  | False | Response value: type. Secret-bearing token/seed/code fields must not be logged. |

### EmailRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| email | string  | False | Required; trim/lowercase, valid email, max 320, no CR/LF. |

### ForceRevokeResult

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| accountId | string uuid | False | Target account UUID; grants require ACTIVE verified account. |
| revokedSessionCount | integer int32 | False | Response value: revokedSessionCount. Secret-bearing token/seed/code fields must not be logged. |
| occurredAt | string date-time | False | Response value: occurredAt. Secret-bearing token/seed/code fields must not be logged. |

### GrantRoleRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| accountId | string uuid | False | Target account UUID; grants require ACTIVE verified account. |
| roleId | string uuid | False | Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. |
| targetScopeType | ScopeType  | False | TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. |
| targetScopeId | string uuid | True | Nonempty UUID, exact authorized target. |
| effectiveFrom | string date-time | True | Optional ISO timestamp; null means now; converted to UTC. |
| expiresAt | string date-time | True | Optional for assignment; if supplied must be after effectiveFrom and now. |

### InvitationAcceptance

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| invitationId | string uuid | False | Response value: invitationId. Secret-bearing token/seed/code fields must not be logged. |
| accountId | string uuid | False | Target account UUID; grants require ACTIVE verified account. |
| assignmentId | string uuid | False | Response value: assignmentId. Secret-bearing token/seed/code fields must not be logged. |
| accountCreated | boolean  | False | Response value: accountCreated. Secret-bearing token/seed/code fields must not be logged. |

### InvitationInspection

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| valid | boolean  | False | Response value: valid. Secret-bearing token/seed/code fields must not be logged. |
| inviteeEmail | string  | False | Canonical email, max 320; required when creating invitation. |
| role | InvitationRole  | False | Response value: role. Secret-bearing token/seed/code fields must not be logged. |
| targetScopeType | ScopeType  | False | TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. |
| targetScopeId | string uuid | False | Nonempty UUID, exact authorized target. |
| expiresAt | string date-time | False | Optional for assignment; if supplied must be after effectiveFrom and now. |
| accountExists | boolean  | False | Response value: accountExists. Secret-bearing token/seed/code fields must not be logged. |

### InvitationRole

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |
| name | string  | False | Role name trim 1–150; device name optional max 150. |

### InvitationTokenRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| token | string  | False | Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. |

### InvitationView

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| invitationId | string uuid | False | Response value: invitationId. Secret-bearing token/seed/code fields must not be logged. |
| inviterAccountId | string uuid | False | Response value: inviterAccountId. Secret-bearing token/seed/code fields must not be logged. |
| inviteeEmail | string  | False | Canonical email, max 320; required when creating invitation. |
| roleId | string uuid | False | Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. |
| targetScopeType | ScopeType  | False | TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. |
| targetScopeId | string uuid | False | Nonempty UUID, exact authorized target. |
| status | string  | False | Defined enum only. |
| expiresAt | string date-time | False | Optional for assignment; if supplied must be after effectiveFrom and now. |
| createdAt | string date-time | False | Response value: createdAt. Secret-bearing token/seed/code fields must not be logged. |
| acceptedByAccountId | string uuid | True | Response value: acceptedByAccountId. Secret-bearing token/seed/code fields must not be logged. |
| acceptedAt | string date-time | True | Response value: acceptedAt. Secret-bearing token/seed/code fields must not be logged. |
| cancelledAt | string date-time | True | Response value: cancelledAt. Secret-bearing token/seed/code fields must not be logged. |
| version | integer int64 | False | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |

### InvitationViewPage

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| items | InvitationView[]  | True | Response value: items. Secret-bearing token/seed/code fields must not be logged. |
| pageNumber | integer int32 | False | Response value: pageNumber. Secret-bearing token/seed/code fields must not be logged. |
| pageSize | integer int32 | False | Default 20, range 1–100. |
| total | integer int32 | False | Response value: total. Secret-bearing token/seed/code fields must not be logged. |

### LoginDevice

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| identifier | string  | True | Optional stable logical device identifier, max 512; stored hashed. |
| name | string  | True | Role name trim 1–150; device name optional max 150. |
| platform | string  | True | Optional max 50. |
| browser | string  | True | Optional max 80. |

### LoginRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| email | string  | False | Required; trim/lowercase, valid email, max 320, no CR/LF. |
| password | string  | False | New password: default 10–128, ASCII uppercase/lowercase/digit and non-whitespace special character; never trim. Login verifies existing credential. |
| device | LoginDevice  | True | Optional LoginDevice; absent identifier means no device record. |

### MfaChallengeRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| challengeToken | string  | False | Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |

### MfaChallengeResult

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| authenticationStatus | string  | False | Response value: authenticationStatus. Secret-bearing token/seed/code fields must not be logged. |
| mfaChallengeToken | string  | False | Response value: mfaChallengeToken. Secret-bearing token/seed/code fields must not be logged. |
| challengeExpiresAt | string date-time | False | Response value: challengeExpiresAt. Secret-bearing token/seed/code fields must not be logged. |
| availableMethods | string[]  | False | Response value: availableMethods. Secret-bearing token/seed/code fields must not be logged. |

### MfaCodeRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |

### MfaConfirmRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| factorId | string uuid | False | UUID of pending factor owned by account; setup expires after 15 minutes. |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |

### MfaEnrollConfirmRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| challengeToken | string  | False | Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. |
| factorId | string uuid | False | UUID of pending factor owned by account; setup expires after 15 minutes. |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |

### MfaEnrollRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| challengeToken | string  | False | Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. |

### MfaEnrollmentResult

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| tokens | TokenPair  | False | Response value: tokens. Secret-bearing token/seed/code fields must not be logged. |
| recoveryCodes | string[]  | False | Response value: recoveryCodes. Secret-bearing token/seed/code fields must not be logged. |

### MfaPasswordRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| currentPassword | string  | False | Correct current credential; max 128, never trim. |

### MfaRecoveryRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| challengeToken | string  | False | Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. |
| recoveryCode | string  | False | Max 128; trim outside, remove hyphens, uppercase; exactly 32 hex digits after normalization; single-use. |

### MfaRecoveryResult

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| recoveryCodes | string[]  | False | Response value: recoveryCodes. Secret-bearing token/seed/code fields must not be logged. |
| requiresReauthentication | boolean  | False | Response value: requiresReauthentication. Secret-bearing token/seed/code fields must not be logged. |

### MfaSetupResult

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| factorId | string uuid | False | UUID of pending factor owned by account; setup expires after 15 minutes. |
| manualKey | string  | False | Response value: manualKey. Secret-bearing token/seed/code fields must not be logged. |
| otpauthUri | string  | False | Response value: otpauthUri. Secret-bearing token/seed/code fields must not be logged. |
| issuer | string  | False | Response value: issuer. Secret-bearing token/seed/code fields must not be logged. |
| accountName | string  | False | Response value: accountName. Secret-bearing token/seed/code fields must not be logged. |
| digits | integer int32 | False | Response value: digits. Secret-bearing token/seed/code fields must not be logged. |
| period | integer int32 | False | Response value: period. Secret-bearing token/seed/code fields must not be logged. |

### MfaStatus

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| enabled | boolean  | False | Response value: enabled. Secret-bearing token/seed/code fields must not be logged. |
| factorType | string  | True | Response value: factorType. Secret-bearing token/seed/code fields must not be logged. |
| verifiedAt | string date-time | True | Response value: verifiedAt. Secret-bearing token/seed/code fields must not be logged. |
| recoveryCodesRemaining | integer int32 | False | Response value: recoveryCodesRemaining. Secret-bearing token/seed/code fields must not be logged. |
| requiredByPolicy | boolean  | False | Response value: requiredByPolicy. Secret-bearing token/seed/code fields must not be logged. |

### PermissionView

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |
| name | string  | False | Role name trim 1–150; device name optional max 150. |
| description | string  | True | Optional/null; max 2000 before trim. |
| serviceName | string  | False | Response value: serviceName. Secret-bearing token/seed/code fields must not be logged. |
| isCustomAssignable | boolean  | False | Response value: isCustomAssignable. Secret-bearing token/seed/code fields must not be logged. |
| allowedScopes | ScopeType[]  | False | Response value: allowedScopes. Secret-bearing token/seed/code fields must not be logged. |
| status | string  | False | Defined enum only. |

### RefreshRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| refreshToken | string  | False | Required; 43 Base64URL characters; rotation single-use, reuse revokes session. |

### RegisterInvitationRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| token | string  | False | Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. |
| password | string  | False | New password: default 10–128, ASCII uppercase/lowercase/digit and non-whitespace special character; never trim. Login verifies existing credential. |
| displayName | string  | False | Required; trim, 1–150. |
| phone | string  | True | Optional/null; trim, blank becomes null; max 30. |

### RegisterRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| email | string  | False | Required; trim/lowercase, valid email, max 320, no CR/LF. |
| password | string  | False | New password: default 10–128, ASCII uppercase/lowercase/digit and non-whitespace special character; never trim. Login verifies existing credential. |
| displayName | string  | False | Required; trim, 1–150. |
| phone | string  | True | Optional/null; trim, blank becomes null; max 30. |

### RegisteredAccount

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| accountId | string uuid | False | Target account UUID; grants require ACTIVE verified account. |
| email | string  | False | Required; trim/lowercase, valid email, max 320, no CR/LF. |
| displayName | string  | False | Required; trim, 1–150. |
| status | string  | False | Defined enum only. |

### ResetPasswordRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| token | string  | False | Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. |
| newPassword | string  | False | Required; canonical password policy 10–128, ASCII A–Z/a–z/0–9 plus non-whitespace special character. |

### RevokeRoleRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| version | integer int64 | True | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |
| reason | string  | True | Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. |

### RolePermissionsRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| version | integer int64 | True | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |
| permissionCodes | string[]  | False | At most 100 distinct nonblank codes; ACTIVE, custom-assignable, possessed by actor in owner and target scope; empty list removes all. |

### RoleView

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| roleId | string uuid | False | Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. |
| code | string  | False | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |
| name | string  | False | Role name trim 1–150; device name optional max 150. |
| description | string  | True | Optional/null; max 2000 before trim. |
| roleType | string  | False | Response value: roleType. Secret-bearing token/seed/code fields must not be logged. |
| ownerScopeType | OwnerScopeType  | False | CUSTOM create: TENANT or COMPANY. Read may use PLATFORM. |
| ownerScopeId | string uuid | True | Required nonempty UUID for TENANT/COMPANY; PLATFORM must be null. |
| status | string  | False | Defined enum only. |
| version | integer int64 | False | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |

### RoleViewPage

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| items | RoleView[]  | True | Response value: items. Secret-bearing token/seed/code fields must not be logged. |
| pageNumber | integer int32 | False | Response value: pageNumber. Secret-bearing token/seed/code fields must not be logged. |
| pageSize | integer int32 | False | Default 20, range 1–100. |
| total | integer int32 | False | Response value: total. Secret-bearing token/seed/code fields must not be logged. |

### SessionView

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| sessionId | string uuid | False | Response value: sessionId. Secret-bearing token/seed/code fields must not be logged. |
| deviceId | string uuid | True | Response value: deviceId. Secret-bearing token/seed/code fields must not be logged. |
| deviceName | string  | True | Response value: deviceName. Secret-bearing token/seed/code fields must not be logged. |
| platform | string  | True | Optional max 50. |
| browser | string  | True | Optional max 80. |
| ipAddress | string  | True | Response value: ipAddress. Secret-bearing token/seed/code fields must not be logged. |
| createdAt | string date-time | False | Response value: createdAt. Secret-bearing token/seed/code fields must not be logged. |
| lastSeenAt | string date-time | False | Response value: lastSeenAt. Secret-bearing token/seed/code fields must not be logged. |
| idleExpiresAt | string date-time | False | Response value: idleExpiresAt. Secret-bearing token/seed/code fields must not be logged. |
| absoluteExpiresAt | string date-time | False | Response value: absoluteExpiresAt. Secret-bearing token/seed/code fields must not be logged. |
| mfaVerified | boolean  | False | Response value: mfaVerified. Secret-bearing token/seed/code fields must not be logged. |
| revokedAt | string date-time | True | Response value: revokedAt. Secret-bearing token/seed/code fields must not be logged. |
| isCurrent | boolean  | False | Response value: isCurrent. Secret-bearing token/seed/code fields must not be logged. |

### TokenPair

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| accessToken | string  | False | Response value: accessToken. Secret-bearing token/seed/code fields must not be logged. |
| refreshToken | string  | False | Required; 43 Base64URL characters; rotation single-use, reuse revokes session. |
| tokenType | string  | False | Response value: tokenType. Secret-bearing token/seed/code fields must not be logged. |
| accessTokenExpiresAt | string date-time | False | Response value: accessTokenExpiresAt. Secret-bearing token/seed/code fields must not be logged. |
| refreshTokenExpiresAt | string date-time | False | Response value: refreshTokenExpiresAt. Secret-bearing token/seed/code fields must not be logged. |
| sessionId | string uuid | False | Response value: sessionId. Secret-bearing token/seed/code fields must not be logged. |

### UpdateProfileRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| displayName | string  | False | Required; trim, 1–150. |
| phone | string  | True | Optional/null; trim, blank becomes null; max 30. |

### UpdateRoleRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| version | integer int64 | True | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |
| name | string  | False | Role name trim 1–150; device name optional max 150. |
| description | string  | True | Optional/null; max 2000 before trim. |

### VerifyEmailRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| token | string  | False | Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. |

### VersionRequest

| Field | JSON type | Nullable | Rule / meaning |
| --- | --- | --- | --- |
| version | integer int64 | True | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |

## Enum reference

JsonStringEnumConverter writes strings. Send named values, not numeric values; unsupported enum values are rejected. Persistence enum values do not imply a public endpoint.

| Enum | Values |
| --- | --- |
| AccessInvitationStatus | PENDING,ACCEPTED,CANCELLED,EXPIRED |
| AccessInvitationTargetScopeType | TENANT,UNIT,COMPANY |
| AccountActionTokenPurpose | EMAIL_VERIFICATION,PASSWORD_RESET,INITIAL_PASSWORD_SETUP,EMAIL_CHANGE_CONFIRMATION |
| AccountCreationSource | SELF_REGISTRATION,INVITATION,BOOTSTRAP |
| AccountStatus | PENDING_VERIFICATION,ACTIVE,LOCKED,SUSPENDED,DEACTIVATED |
| InboxMessageStatus | PENDING,PROCESSED,FAILED |
| MfaFactorStatus | PENDING,ACTIVE,REVOKED |
| MfaFactorType | TOTP |
| OutboxMessageStatus | PENDING,PUBLISHED,FAILED |
| OwnerScopeType | PLATFORM,TENANT,COMPANY |
| PermissionStatus | ACTIVE,INACTIVE |
| RoleAssignmentStatus | ACTIVE,REVOKED,EXPIRED |
| RoleGrantSourceType | BOOTSTRAP,INVITATION,MANUAL,DOMAIN_EVENT |
| RoleStatus | ACTIVE,INACTIVE |
| RoleType | SYSTEM,CUSTOM |
| ScopeType | PLATFORM,TENANT,UNIT,COMPANY |

## Field validation reference

| Field | Rule |
| --- | --- |
| accountId | Target account UUID; grants require ACTIVE verified account. |
| browser | Optional max 80. |
| challengeToken | Required; signed MFA JWT, max 8192, correct purpose/audience; default lifetime 5 minutes. |
| code | Role: uppercase A–Z/0–9/underscore, 1–100, reserved SYSTEM codes forbidden. MFA: exactly 6 ASCII digits, unused time-step. |
| creationSource | SELF_REGISTRATION/INVITATION/BOOTSTRAP. |
| currentPassword | Correct current credential; max 128, never trim. |
| description | Optional/null; max 2000 before trim. |
| device | Optional LoginDevice; absent identifier means no device record. |
| displayName | Required; trim, 1–150. |
| effectiveFrom | Optional ISO timestamp; null means now; converted to UTC. |
| email | Required; trim/lowercase, valid email, max 320, no CR/LF. |
| emailVerified | Optional boolean. |
| expiresAt | Optional for assignment; if supplied must be after effectiveFrom and now. |
| factorId | UUID of pending factor owned by account; setup expires after 15 minutes. |
| identifier | Optional stable logical device identifier, max 512; stored hashed. |
| inviteeEmail | Canonical email, max 320; required when creating invitation. |
| name | Role name trim 1–150; device name optional max 150. |
| newPassword | Required; canonical password policy 10–128, ASCII A–Z/a–z/0–9 plus non-whitespace special character. |
| ownerScopeId | Required nonempty UUID for TENANT/COMPANY; PLATFORM must be null. |
| ownerScopeType | CUSTOM create: TENANT or COMPANY. Read may use PLATFORM. |
| page | Default 1, range 1–100000. |
| pageSize | Default 20, range 1–100. |
| password | New password: default 10–128, ASCII uppercase/lowercase/digit and non-whitespace special character; never trim. Login verifies existing credential. |
| permissionCodes | At most 100 distinct nonblank codes; ACTIVE, custom-assignable, possessed by actor in owner and target scope; empty list removes all. |
| phone | Optional/null; trim, blank becomes null; max 30. |
| platform | Optional max 50. |
| reason | Admin: required nonblank; assignment revoke: optional. Max 500, no control characters. |
| recoveryCode | Max 128; trim outside, remove hyphens, uppercase; exactly 32 hex digits after normalization; single-use. |
| refreshToken | Required; 43 Base64URL characters; rotation single-use, reuse revokes session. |
| roleId | Existing ACTIVE CUSTOM role in authorized scope for grants/invitations. |
| scopeId | PLATFORM null; other scope requires nonempty UUID. |
| scopeType | Required supported scope enum. |
| search | Optional trim/lowercase, max 320. |
| status | Defined enum only. |
| targetScopeId | Nonempty UUID, exact authorized target. |
| targetScopeType | TENANT/UNIT/COMPANY compatible with role owner; invitation forbids PLATFORM. |
| token | Required; 43 Base64URL characters; correct purpose, unexpired and unconsumed. |
| version | Nonnegative version read from resource; required for versioned mutation. Force session revoke does not use version. |
