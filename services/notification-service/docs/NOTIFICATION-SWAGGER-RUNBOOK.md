# Notification Development runbook

Từ `services/notification-service`, cấp `ConnectionStrings__DefaultConnection` bên ngoài kiểm tra trust rồi chạy profile HTTPS:

```powershell
dotnet dev-certs https --check --trust
# If missing/untrusted, developer runs dotnet dev-certs https --trust.
dotnet run --project src/BizConnect.Notification.API --no-build --launch-profile https
```

Swagger: `https://localhost:5700/swagger/index.html`; JSON: `https://localhost:5700/swagger/v1/swagger.json`. Docker HTTPS host5700/container8081 khi có external PFX; internal HTTP8080. Không chạy local và Docker cùng lúc trên5700. Nếu chưa build/migrate, dùng sequence bên dưới.

Sequence này là hướng dẫn manual, không phải evidence human UAT. SMTP và Notification-side HTTP adapters đã triển khai; IAM caller adapter là external dependency, không thuộc branch này; **external SMTP BLOCKED — CREDENTIAL NOT SUPPLIED**, mailbox NOT VERIFIED và **frontend route BLOCKED / NOT FOUND IN REPOSITORY**. Automated evidence nằm trong master source.

## Chuẩn bị và Working Values

Supply Notification DB connection, versioned master key và dedicated service credentials bằng environment/user-secrets/deployment secret store. Notification dùng notification_db/notification_user, không kết nối iam_db. IAM instance/identity/caller adapter được quản lý riêng; cần trusted HTTP origin và legitimate SUPER_ADMIN access token, không postgres admin. Không ghi secrets vào Markdown/source. Cấu hình certificate trust bình thường; không accept-all.

| Value | Nguồn chính xác |
| --- | --- |
| SUPER_ADMIN_ACCESS | accessToken từ IAM login/MFA; live SYSTEM SUPER_ADMIN @ PLATFORM |
| EMAIL_CONFIG_ID | configuration.emailConfigurationId từ GET |
| EMAIL_CONFIG_VERSION | version mới nhất sau mỗi mutation |
| PROVIDER_ID | PLATFORM_SMTP notificationProviderId (optional in PUT) |
| TEMPLATE_ID | notificationTemplateId từ templates |
| TEMPLATE_VERSION_ID | versions[].templateVersionId |
| TEMPLATE_VERSION | versionNo do server cấp; không gửi khi create |
| ACTIVE_TEMPLATE_VERSION_ID | Active version ID trong locale, hoặc null |
| CORRELATION_ID | Internal request correlationId, matching X-Correlation-ID; admin dùng traceId nếu response có |
| MASTER_KEY / SERVICE_CREDENTIAL / SMTP_CREDENTIAL | <NOTIFICATION_MASTER_KEY> / <IAM_NOTIFICATION_SERVICE_CREDENTIAL> / <SMTP_CREDENTIAL>, supplied privately |

External settings: ConnectionStrings__DefaultConnection, CredentialEncryption__CurrentKeyVersion, CredentialEncryption__Keys__<version>, IamIdentity__BaseUrl, InternalEmail__Credentials__<keyId>. IAM dùng NotificationDelivery__BaseUrl/KeyId/Credential/Locale và ActionLinks__PublicBaseUrl/VerifyEmailRoute/ResetPasswordRoute/AcceptStaffInvitationRoute. Giữ referenced old master keys; rotation overlap service keys, đổi IAM sang key mới rồi gỡ key cũ. Không invent frontend paths.

## Manual sequence

1. Start PostgreSQL hiện có, kiểm tra5432/application identities; không recreate public DB.
2. Cấp IamIdentity__BaseUrl của IAM được triển khai riêng (local HTTP5100 theo convention; HTTPS ngoài Development). Scaffold IAM trong branch này không chứa login/caller implementation; không build/copy IAM để chạy Notification tests.
3. Từ Notification service: restore/build, áp dụng ba migrations bằng application identity nếu cần, rồi start HTTPS5700. Không startup auto-migration.

```powershell
dotnet restore BizConnect.Notification.sln
dotnet tool restore
dotnet build BizConnect.Notification.sln --no-restore
dotnet ef database update --project src/BizConnect.Notification.Infrastructure --startup-project src/BizConnect.Notification.Infrastructure --no-build
dotnet dev-certs https --check --trust
# If missing/untrusted, developer runs dotnet dev-certs https --trust.
dotnet run --project src/BizConnect.Notification.API --no-build --launch-profile https
```

4. Mở https://localhost:5700/swagger/index.html và https://localhost:5700/swagger/v1/swagger.json. GET https://localhost:5700/health, https://localhost:5700/health/live, https://localhost:5700/health/ready của Notification; live không SMTP/DB, ready cần schema/DB. Notification SystemInfo trả SMTP_TRANSPORT_IMPLEMENTED và externalSmtpVerification=NOT_VERIFIED.
5. Login IAM bằng account SUPER_ADMIN hợp lệ.
6. Hoàn thành MFA theo challenge IAM trả về; không bỏ qua enrollment/challenge.
7. Lấy accessToken, không copy vào report/log; vào Notification /swagger/index.html →Authorize bằng JWT.
8. GET /api/admin/email-configuration.401=invalid/missing identity/config URL,403=no authority,503=IAM dependency. Không X-Role/bypass.
9. GET /api/admin/email-configuration/providers, lưu PROVIDER_ID EMAIL; provider seed INACTIVE là bình thường.
10. GET current config/version; nếu absent dùng version=null khi PUT. Nhập actual host/port/security/auth/user/From/Reply-To và private SMTP credential qua product flow. **BLOCKED: SMTP CREDENTIAL NOT SUPPLIED** ở môi trường hiện tại; không coi example host là server verified.
11. Re-read GET: credentialConfigured=true nếu đã supplied; không password/ciphertext/key version. Metadata edit omit/null credential để preserve; empty/mask không hợp lệ.
12. POST /activate với current version: config ACTIVE/default và selected provider metadata enabled, không connect. POST /deactivate với returned version giữ dữ liệu. Stale version409; reload, không auto-merge credential.
13. POST /test không body: validate/connect/required TLS/auth/disconnect, không application email. Có thể test INACTIVE.10/account/minute/process;429 + Retry-After khi vượt. Actual real /test hiện **BLOCKED: SMTP CREDENTIAL NOT SUPPLIED**.
14. GET /api/admin/email-templates; chọn persisted code/locale cần dùng.
15. GET detail/history; POST /{templateId}/versions với locale/subjectTemplate/bodyTemplate và actual allowed variables;201 new inactive version, giữ server versionNo/ID.
16. POST /{templateId}/versions/{versionId}/activate với expectedActiveVersionId hiện tại hoặc null nếu chưa active;200, stale409. Invitation dùng inviterDisplayName/roleName, không fabricate associationName.
17. Re-read versions: one active per EMAIL/locale, old content và first activation timestamp giữ nguyên. Unknown/malformed/missing placeholder400.
18. Sau khi IAM caller adapter được triển khai riêng, actual SMTP/trusted service keys/frontend routes có sẵn: kiểm tra external producer cho verification/reset/Association Staff invitation theo contract. Không tuyên bố full IAM E2E từ branch này. Hiện mailbox flows **BLOCKED: SMTP CREDENTIAL NOT SUPPLIED**; browser action **BLOCKED: FRONTEND ACTION ROUTE**. Không Business Staff.
19. Inspect safe DeliveryAttempt IDs/status/error/time bằng notification_user; SENT=SMTP accepted, không inbox DELIVERED. Không query secret bytes/URLs/body. Internal endpoint hidden, không gọi từ browser hoặc tạo free-form relay.
20. Restart chỉ owned Notification process với cùng external master key; đọc config/history và /test khi prerequisites cho phép. Reseed không overwrite operator edits. Đổi ordinary DB host/port/sender/Reply-To/template có hiệu lực next operation, không rebuild/restart/migration.

Safe DB inspection:

```sql
SELECT email_configuration_id,status,is_default,version FROM public.email_configuration;
SELECT provider_code,channel,status FROM public.notification_provider;
SELECT template_version_id,notification_template_id,version_no,locale,is_active,activated_at
FROM public.notification_template_version;
SELECT delivery_attempt_id,channel,status,attempted_at,error_code FROM public.delivery_attempt;
```

Frontend action pages đọc token một lần, submit đúng IAM POST body, remove token-bearing URL khỏi history bằng history.replaceState khi có thể. Không analytics/full-URL logging. Ingress/APM phải exclude confidential bodies/redact headers; external infrastructure chưa verified.

## Automated release verification

Supply NOTIFICATION_TEST_DB_CONNECTION và ConnectionStrings__DefaultConnection ngoài source; chỉ notification_user/notification_db. Notification tests dùng real PostgreSQL owned schemas, controlled IAM HTTP responses/producer requests/SMTP, không cần IAM source/database hoặc Internet.

```powershell
dotnet restore BizConnect.Notification.sln
dotnet build BizConnect.Notification.sln --no-restore
dotnet test BizConnect.Notification.sln --no-build --logger trx --results-directory ../../.artifacts/notification-https-grpc-audit/final-tests
dotnet ef migrations has-pending-model-changes --project src/BizConnect.Notification.Infrastructure --startup-project src/BizConnect.Notification.Infrastructure --no-build
```

Harness cũ phụ thuộc IAM implementation đã gỡ; retained IamIdentityApiTests/InternalDeliveryApiTests kiểm chứng Notification HTTP boundary. Fresh results ở [master §6](testing/NOTIFICATION-TEST-REPORT-SOURCE.md#6-current-authoritative-result); lịch sử harness chỉ ở §7.

## Docker addressing

Cấp external NOTIFICATION_DB_PASSWORD và existing external database/network như trước. HTTPS cần thêm external NOTIFICATION_HTTPS_CERT_PATH (absolute PFX path) và NOTIFICATION_HTTPS_CERT_PASSWORD; không ghi actual values vào file/report, không export/fabricate certificate tự động. Chỉ tham khảo <NOTIFICATION_HTTPS_CERT_PATH> / <NOTIFICATION_HTTPS_CERT_PASSWORD>. PFX mounted read-only, app user cần read access.

Từ repository root, sau khi developer cấp certificate được browser/OS trust:

```powershell
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.external.yml -f deploy/docker-compose.notification-https.yml build notification-service
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.external.yml -f deploy/docker-compose.notification-https.yml up -d --no-deps notification-service
```

Chỉ start Notification, không tạo DB hoặc start IAM/service khác. HTTPS host5700:8081; internal HTTP8080, http://notification-service:8080. Canonical browser https://localhost:5700/swagger/index.html; host health https://localhost:5700/health. Container probe dùng http://localhost:8080/health; Dockerfile/Compose chưa khai báo HEALTHCHECK tự động. Gateway Docker dùng HTTP notification-service:8080; Gateway local dùng HTTPS localhost:5700. Conditional HTTPS redirection vẫn tắt cho internal HTTP, không tạo redirect loop.

Không có external PFX/password: bỏ HTTPS override để base Compose vẫn chạy HTTP8080 với mapping5700:8080; đó là HTTP fallback, không bằng chứng HTTPS. Current Docker HTTPS configuration CONFIGURED, runtime **BLOCKED — DEVELOPMENT CERTIFICATE NOT SUPPLIED**. Local Development certificate trong Windows store không tự xuất hiện trong container; không bypass validation. Fresh local HTTPS validation và fresh Docker internal HTTP results nằm ở master §6. Dừng owned local process trước khi Docker bind5700.

**Notification uses gRPC with IAM: NO.** Source/project/generated-package audit finds no gRPC packages, .proto, AddGrpc/MapGrpcService, GrpcChannel/CallInvoker or application/grpc configuration. Admin authority: HttpClient JSON GET `/api/accounts/me` and GET `/api/accounts/me/permissions?scopeType=PLATFORM`; inbound delivery: protected controller POST `/api/internal/email-deliveries`, hidden from Swagger. Both boundaries are REST/HTTP(S), not gRPC. HTTPS required outside Development by existing auth policy. IAM caller remains external; no IAM implementation, project reference or direct iam_db access.
